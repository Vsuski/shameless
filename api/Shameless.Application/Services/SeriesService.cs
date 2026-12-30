using Microsoft.Extensions.Options;
using Shameless.Application.Bot;
using Shameless.Application.ChampionDraft;
using Shameless.Application.DTOs.Match;
using Shameless.Application.Entities;
using Shameless.Application.Interfaces;
using Shameless.Application.Stats;
using Shameless.Application.Votes;
using Shameless.Application.Picker;

namespace Shameless.Application.Services;

/// <summary>
/// Les commandes d'une Série : la créer dans la Soirée ouverte, lancer sa prochaine game (Side
/// automatique), saisir le résultat d'une game jusqu'à l'issue de la Série.
/// </summary>
public sealed class SeriesService
{
    private const string ModifieeEntreTemps =
        "Cette Série vient d'être modifiée par une autre commande : rechargez-la et réessayez.";

    private readonly IBestOfSeriesRepository _series;
    private readonly ICustomGameRepository _games;
    private readonly ISoireeRepository _soirees;
    private readonly IPlayerRepository _players;
    private readonly CostCalculationService _costs;
    private readonly TimeProvider _clock;
    private readonly IRandomSource _random;
    private readonly EvenementsBot _evenements;
    private readonly IOptions<VotesOptions> _votes;

    public SeriesService(
        IBestOfSeriesRepository series,
        ICustomGameRepository games,
        ISoireeRepository soirees,
        IPlayerRepository players,
        CostCalculationService costs,
        TimeProvider clock,
        IRandomSource random,
        EvenementsBot evenements,
        IOptions<VotesOptions> votes)
    {
        _votes = votes;
        _random = random;
        _evenements = evenements;
        _series = series;
        _games = games;
        _soirees = soirees;
        _players = players;
        _costs = costs;
        _clock = clock;
    }

    /// <summary>
    /// Crée une Série en cours dans la Soirée ouverte, entre deux Équipes de cinq joueurs distincts.
    /// Sert aussi à la Revanche.
    /// </summary>
    public async Task<CommandResult<BestOfSeries>> CreateAsync(
        IReadOnlyCollection<int> teamA,
        IReadOnlyCollection<int> teamB,
        int format,
        bool fearless,
        ModeDeDraft modeDeDraft = ModeDeDraft.Tournament)
    {
        var prepared = await PrepareAsync(teamA, teamB, format, fearless, modeDeDraft: modeDeDraft);
        if (!prepared.IsOk) return prepared;

        return await _series.TrySaveChangesAsync()
            ? prepared
            : CommandResult<BestOfSeries>.Conflict("La Série n'a pas pu être créée : réessayez.");
    }

    /// <summary>
    /// Prépare la création d'une Série (voir <see cref="CreateAsync"/>) sans l'enregistrer : l'appelant
    /// l'enregistre avec ses propres changements, en une transaction (validation du Picker).
    /// </summary>
    public async Task<CommandResult<BestOfSeries>> PrepareAsync(
        IReadOnlyCollection<int> teamA,
        IReadOnlyCollection<int> teamB,
        int format,
        bool fearless,
        IReadOnlyDictionary<int, Role>? roles = null,
        Capitaines? capitaines = null,
        ModeDeDraft modeDeDraft = ModeDeDraft.Tournament)
    {
        if (!BestOfSeries.IsValidFormat(format))
            return CommandResult<BestOfSeries>.Invalid("Le format d'une Série est BO1, BO2, BO3 ou BO5.");
        if (teamA.Count != Equipes.PlayersPerTeam || teamB.Count != Equipes.PlayersPerTeam)
            return CommandResult<BestOfSeries>.Invalid("Chaque Équipe compte exactement cinq joueurs.");

        var ids = teamA.Concat(teamB).ToList();
        if (ids.Distinct().Count() != ids.Count)
            return CommandResult<BestOfSeries>.Invalid("Les dix joueurs d'une Série sont tous distincts.");
        var joueurs = (await _players.GetByIdsAsync(ids)).Where(p => p.RetireLe is null).ToDictionary(p => p.Id);
        if (joueurs.Count != ids.Count)
            return CommandResult<BestOfSeries>.Invalid("Un des joueurs n'existe pas ou a été retiré.");

        var soiree = await _soirees.GetOpenAsync();
        if (soiree == null)
            return CommandResult<BestOfSeries>.Conflict("Aucune Soirée n'est ouverte : ouvrez-en une pour créer une Série.");
        // Une seule Série à la fois dans une Soirée : la suivante se crée une fois celle-ci terminée.
        if ((await _series.GetEnCoursWithGamesAsync()).Any(s => s.SoireeId == soiree.Id))
            return CommandResult<BestOfSeries>.Conflict("Une Série est déjà en cours dans la Soirée : terminez-la avant d'en créer une autre.");

        var series = new BestOfSeries
        {
            PlayedAt = _clock.GetUtcNow().UtcDateTime,
            Format = format,
            Fearless = fearless,
            ModeDeDraft = modeDeDraft,
            Outcome = SeriesOutcome.EnCours,
            SoireeId = soiree.Id,
            Players = teamA.Select(id => NewPlayer(id, Equipes.A, capitaines?.CapitaineA))
                .Concat(teamB.Select(id => NewPlayer(id, Equipes.B, capitaines?.CapitaineB)))
                .ToList(),
            Liens = [LienAcces.Capitaine(Equipes.A), LienAcces.Capitaine(Equipes.B), LienAcces.Spectateur()]
        };
        _series.Add(series);
        _evenements.TeamsFormed(series);
        _evenements.LiensEnvoyes(series);
        return CommandResult<BestOfSeries>.Ok(series);

        SeriesPlayer NewPlayer(int playerId, string equipe, int? capitaine) => new()
        {
            PlayerId = playerId,
            Equipe = equipe,
            // Le rôle déclaré (ADR 0030) part de l'Autorole, sinon du rôle principal du Joueur.
            Role = roles != null && roles.TryGetValue(playerId, out var role) ? role : Autorole.RolePrincipal(joueurs[playerId].MainRole),
            Capitaine = playerId == capitaine
        };
    }

    /// <summary>
    /// La prochaine game de la Série, avec sa composition courante, ses rôles déclarés et <paramref name="side"/>, le Side
    /// choisi (ADR 0030). Une game créée hors du « prêt » (game ajoutée déjà jouée, rapport sans game) garde le side
    /// automatique : pile ou face pour la première, l'inverse de la précédente ensuite ; le Rapport le corrige. Le side
    /// choisi reste alors à la prochaine game. Ajoutée au contexte, non enregistrée.
    /// </summary>
    internal CustomGame NouvelleGame(BestOfSeries series, string? side = null)
    {
        side ??= Sides.ProchainDeLEquipeA(series.Games.LastOrDefault()?.TeamASide, _random);

        var now = _clock.GetUtcNow().UtcDateTime;
        var game = new CustomGame
        {
            PlayedAt = now,
            CreatedAt = now,
            SeriesId = series.Id,
            TeamASide = side,
            Status = GameStatuses.Pending,
            // Triés : l'ordre des participants (leur Id) est l'ordre de composition de l'Équipe, et la base
            // ne garantit aucun ordre sans tri.
            Participants = series.Players
                .OrderBy(p => p.Id)
                .Select(p => new CustomGameParticipant
                {
                    PlayerId = p.PlayerId,
                    Side = p.Equipe == Equipes.A ? side : Sides.Other(side),
                    Role = p.Role
                })
                .ToList()
        };
        _games.Add(game);
        return game;
    }

    /// <summary>
    /// Un Capitaine se met « prêt » pour la game à venir, ou se remet « pas prêt » (le Lien capitaine fait
    /// foi de son Équipe). Il doit avoir rejoint et être le Capitaine de son Équipe. Quand les deux
    /// Capitaines sont prêts, la Game est créée et sa Draft de champions ouverte dans la même
    /// transaction : aucun autre clic. Refusé une fois la game créée.
    /// </summary>
    public async Task<CommandResult<EtatDuPret>> DefinirPretAsync(string secret, bool pret)
    {
        var lien = await _series.GetLienAsync(secret);
        if (lien is not { Portee: PorteeLien.Capitaine, Equipe: { } equipe })
            return CommandResult<EtatDuPret>.NotFound("Ce lien n'est pas un Lien capitaine.");

        var series = await _series.GetWithGamesAsync(lien.SeriesId);
        if (series == null)
            return CommandResult<EtatDuPret>.NotFound("Cette Série n'existe pas.");
        if (!series.IsEnCours)
            return CommandResult<EtatDuPret>.Conflict("Cette Série est terminée : plus personne n'a à être prêt.");
        if (series.GameLancee)
            return CommandResult<EtatDuPret>.Conflict(series.ModeDeDraft == ModeDeDraft.BlindPick
                ? "La game a déjà démarré : on ne change plus d'avis."
                : "La draft a déjà démarré : on ne change plus d'avis.");

        lien = series.LienCapitaine(equipe);
        if (pret)
        {
            if (lien.RejointLe == null)
                return CommandResult<EtatDuPret>.Conflict("Ouvre ton Lien capitaine pour rejoindre la Série avant d'être prêt.");
            if (series.CapitaineOf(equipe) == null)
                return CommandResult<EtatDuPret>.Conflict("Ton Équipe n'a pas de Capitaine : l'organisateur le désigne dans le Picker.");
            if (series.RefusDuPret(equipe) is { } refus)
                return CommandResult<EtatDuPret>.Conflict(refus);
        }

        var maintenant = _clock.MaintenantUtc();
        lien.DefinirPret(pret, maintenant);
        if (series.CapitainesSontPrets)
        {
            // Les deux Capitaines sont là : la Game et sa Draft de champions démarrent ensemble.
            // Après un Reset accepté, la Game est restée : on lui rouvre sa draft au lieu d'en créer une autre.
            var game = series.Games.LastOrDefault(g => g.Status == GameStatuses.Pending);
            if (game?.RapportEnRevue != null)
                return CommandResult<EtatDuPret>.Conflict(
                    "Le rapport de la game en attente est en revue : la Draft de champions attend la décision de l'organisateur.");
            if (game == null)
            {
                game = NouvelleGame(series, series.SideEquipeAProchaineGame);
                series.SideEquipeAProchaineGame = null;
            }
            if (series.ModeDeDraft == ModeDeDraft.BlindPick)
            {
                // Blind pick (ADR 0032) : pas de draft, la partie démarre tout de suite (pronostics clos).
                game.StartedAt = maintenant;
                _evenements.GameStarted(game);
            }
            else
                game.DraftChampions = new DraftChampions
                {
                    TourCommenceLe = maintenant
                };
        }

        return await EnregistrerAsync(series, equipe);
    }

    /// <summary>
    /// L'organisateur choisit le Side de l'Équipe A pour la prochaine game : "blue", "red", ou "pile-ou-face" (le serveur
    /// tire et enregistre). Il choisit la première game, et peut choisir à la place du perdant pour les suivantes.
    /// </summary>
    public async Task<CommandResult<SeriesResponse>> ChoisirSideAsync(int seriesId, string choix)
    {
        if (choix is not (Sides.Blue or Sides.Red or PileOuFace))
            return CommandResult<SeriesResponse>.Invalid("Le side se choisit : « blue », « red » ou « pile-ou-face ».");
        var series = await _series.GetWithGamesAsync(seriesId);
        if (series == null)
            return CommandResult<SeriesResponse>.NotFound("Cette Série n'existe pas.");
        if (RefusDuSide(series) is { } refus)
            return CommandResult<SeriesResponse>.Conflict(refus);

        ChangerLeSide(series, choix == PileOuFace ? Sides.ProchainDeLEquipeA(null, _random) : choix);
        return await EnregistrerAsync(series);
    }

    /// <summary>
    /// Par son Lien capitaine, le Capitaine de l'Équipe qui a perdu la game précédente choisit son Side ("blue" | "red")
    /// pour la suivante. Le Side de la première game est choisi par l'organisateur.
    /// </summary>
    public async Task<CommandResult<EtatDuPret>> ChoisirSideParLienAsync(string secret, string side)
    {
        if (side is not (Sides.Blue or Sides.Red))
            return CommandResult<EtatDuPret>.Invalid("Le side se choisit : « blue » ou « red ».");
        if (await SerieDuCapitaineAsync(secret) is not var (series, equipe))
            return CommandResult<EtatDuPret>.NotFound("Ce lien n'est pas un Lien capitaine.");
        if (RefusDuSide(series) is { } refus)
            return CommandResult<EtatDuPret>.Conflict(refus);
        if (series.EquipeQuiChoisitLeSide is not { } choix)
            return CommandResult<EtatDuPret>.Conflict("Le side de la première game est choisi par l'organisateur.");
        if (choix != equipe)
            return CommandResult<EtatDuPret>.Conflict($"C'est l'Équipe {choix}, qui a perdu la game précédente, qui choisit son side.");

        ChangerLeSide(series, equipe == Equipes.A ? side : Sides.Other(side));
        return await EnregistrerAsync(series, equipe);
    }

    /// <summary>Un side qui change remet les deux Capitaines « pas prêts » : ils s'étaient déclarés prêts pour l'autre.</summary>
    private static void ChangerLeSide(BestOfSeries series, string sideEquipeA)
    {
        if (series.SideEquipeAProchaineGame == sideEquipeA) return;
        series.SideEquipeAProchaineGame = sideEquipeA;
        series.RemettrePasPrets();
    }

    /// <summary>L'organisateur change le rôle déclaré d'un joueur de la composition courante, dans l'une ou l'autre Équipe.</summary>
    public async Task<CommandResult<SeriesResponse>> ChoisirRoleAsync(int seriesId, int playerId, Role role)
    {
        var series = await _series.GetWithGamesAsync(seriesId);
        if (series == null)
            return CommandResult<SeriesResponse>.NotFound("Cette Série n'existe pas.");
        var refus = ChangerLeRole(series, playerId, role, equipe: null);
        return refus ?? await EnregistrerAsync(series);
    }

    /// <summary>Par son Lien capitaine, le Capitaine change le rôle déclaré d'un joueur de son Équipe.</summary>
    public async Task<CommandResult<EtatDuPret>> ChoisirRoleParLienAsync(string secret, int playerId, Role role)
    {
        if (await SerieDuCapitaineAsync(secret) is not var (series, equipe))
            return CommandResult<EtatDuPret>.NotFound("Ce lien n'est pas un Lien capitaine.");
        if (ChangerLeRole(series, playerId, role, equipe) is { } refus)
            return refus.As<EtatDuPret>();
        return await EnregistrerAsync(series, equipe);
    }

    private const string PileOuFace = "pile-ou-face";

    private static string? RefusDuSide(BestOfSeries series) =>
        !series.IsEnCours ? "Cette Série est terminée : plus de side à choisir."
        : !series.SideModifiable ? $"{Demarree(series)} : son side ne change plus."
        : null;

    /// <summary>Ce qui a démarré pour la game en attente : sa draft, ou en Blind pick (pas de draft) la partie.</summary>
    private static string Demarree(BestOfSeries series) =>
        series.ModeDeDraft == ModeDeDraft.BlindPick ? "La game a démarré" : "La draft de la game a démarré";

    /// <summary>
    /// Change le rôle du joueur, ou dit pourquoi c'est refusé ; <paramref name="equipe"/> limite à l'Équipe d'un Capitaine.
    /// Le Capitaine de l'Équipe se remet « pas prêt » : il confirme les nouveaux rôles.
    /// </summary>
    private static CommandResult<SeriesResponse>? ChangerLeRole(BestOfSeries series, int playerId, Role role, string? equipe)
    {
        if (!Enum.IsDefined(role))
            return CommandResult<SeriesResponse>.Invalid("Le rôle est Top, Jungle, Mid, Adc ou Support.");
        var joueur = series.Players.SingleOrDefault(p => p.PlayerId == playerId && (equipe == null || p.Equipe == equipe));
        if (joueur == null)
            return CommandResult<SeriesResponse>.Invalid(equipe == null
                ? "Ce joueur n'est pas dans cette Série."
                : "Ce joueur n'est pas dans ton Équipe : tu ne changes que les rôles de ton Équipe.");
        if (!series.IsEnCours)
            return CommandResult<SeriesResponse>.Conflict("Cette Série est terminée : ses rôles ne changent plus.");
        if (!series.RolesModifiables(joueur.Equipe))
            return CommandResult<SeriesResponse>.Conflict(series.SideModifiable
                ? "Série Fearless : les rôles sont figés après la game 1."
                : $"{Demarree(series)} : les rôles ne changent plus avant la game suivante.");

        if (joueur.Role != role) series.LienCapitaine(joueur.Equipe).PretLe = null;
        joueur.Role = role;
        return null;
    }

    /// <summary>La Série et l'Équipe d'un Lien capitaine, null pour un autre lien.</summary>
    private async Task<(BestOfSeries Series, string Equipe)?> SerieDuCapitaineAsync(string secret)
    {
        var lien = await _series.GetLienAsync(secret);
        if (lien is not { Portee: PorteeLien.Capitaine, Equipe: { } equipe }) return null;
        return await _series.GetWithGamesAsync(lien.SeriesId) is { } series ? (series, equipe) : null;
    }

    private async Task<CommandResult<SeriesResponse>> EnregistrerAsync(BestOfSeries series)
    {
        series.Touch();
        if (!await _series.TrySaveChangesAsync())
            return CommandResult<SeriesResponse>.Conflict(ModifieeEntreTemps);
        return CommandResult<SeriesResponse>.Ok(await ToResponseAsync(series));
    }

    /// <summary>Enregistre la Série et renvoie ce que voit le Lien capitaine de l'Équipe.</summary>
    private async Task<CommandResult<EtatDuPret>> EnregistrerAsync(BestOfSeries series, string equipe)
    {
        series.Touch();
        if (!await _series.TrySaveChangesAsync())
            return CommandResult<EtatDuPret>.Conflict(ModifieeEntreTemps);
        return CommandResult<EtatDuPret>.Ok(EtatDuPret.De(series, equipe));
    }

    /// <summary>
    /// Saisit l'Équipe gagnante d'une game en attente, met à jour le score et l'issue de sa Série,
    /// puis recalcule le cost des joueurs.
    /// </summary>
    public async Task<CommandResult<CustomGame>> RecordResultAsync(int gameId, string winningTeam)
    {
        if (!Equipes.IsValid(winningTeam))
            return CommandResult<CustomGame>.Invalid("Le vainqueur d'une game est une Équipe : « A » ou « B ».");

        var game = await _games.GetByIdWithParticipantsAsync(gameId);
        if (game == null)
            return CommandResult<CustomGame>.NotFound("Cette game n'existe pas.");
        if (game.Status == GameStatuses.Completed)
            return CommandResult<CustomGame>.Conflict("Le résultat de cette game est déjà saisi.");

        var series = game.SeriesId == null ? null : await _series.GetWithGamesAsync(game.SeriesId.Value);
        if (series is { IsEnCours: false })
            return CommandResult<CustomGame>.Conflict("Cette Série est terminée : son score ne change plus.");
        if (game.RapportEnRevue != null)
            return CommandResult<CustomGame>.Conflict(
                "Un rapport du Companion de cette game est en revue : acceptez-le ou rejetez-le avant de saisir le résultat.");

        return await TerminerAsync(game, series, winningTeam);
    }

    /// <summary>
    /// Une game jouée sans passer par la Draft de champions : créée et terminée d'un coup avec son Équipe gagnante.
    /// Son Rapport s'importe plus tard, ou jamais. Une game déjà ouverte se termine par <see cref="RecordResultAsync"/>.
    /// </summary>
    public async Task<CommandResult<CustomGame>> AjouterGameJoueeAsync(int seriesId, string winningTeam)
    {
        if (!Equipes.IsValid(winningTeam))
            return CommandResult<CustomGame>.Invalid("Le vainqueur d'une game est une Équipe : « A » ou « B ».");

        var series = await _series.GetWithGamesAsync(seriesId);
        if (series == null)
            return CommandResult<CustomGame>.NotFound("Cette Série n'existe pas.");
        if (!series.IsEnCours)
            return CommandResult<CustomGame>.Conflict("Cette Série est terminée : son score ne change plus.");
        if (series.Games.Any(g => g.Status == GameStatuses.Pending))
            return CommandResult<CustomGame>.Conflict("Une game de cette Série est déjà ouverte : saisis son résultat.");

        return await TerminerAsync(NouvelleGame(series), series, winningTeam);
    }

    /// <summary>
    /// Termine une game en attente avec son Équipe gagnante, que le résultat vienne d'une saisie
    /// manuelle ou d'un rapport du Companion : score et issue de la Série recalculés, puis cost des
    /// joueurs. Les vérifications (game en attente, Série en cours) sont faites par l'appelant.
    /// </summary>
    public async Task<CommandResult<CustomGame>> TerminerAsync(CustomGame game, BestOfSeries? series, string winningTeam)
    {
        game.WinningTeam = winningTeam;
        game.Status = GameStatuses.Completed;
        game.CompletedAt = _clock.MaintenantUtc();
        game.VotesFermentLe = game.CompletedAt + _votes.Value.Duree;
        if (game.StartedAt == null)
        {
            // Résultat avant la fin de la draft : la partie a forcément commencé. Le bot reçoit toujours les deux
            // événements, game_started d'abord ; un début déjà donné n'est jamais écrasé ni ré-émis.
            game.StartedAt = game.CompletedAt;
            _evenements.GameStarted(game);
        }
        series?.ApplyResults(series.Games);
        if (series is { Fearless: false }) ReprendreLesRolesJoues(series, game);
        series?.RemettrePasPrets();
        series?.Touch();
        _evenements.GameCompleted(game);
        if (!await _games.TrySaveChangesAsync())
            return CommandResult<CustomGame>.Conflict("Le résultat de cette game vient d'être saisi par une autre commande.");

        await _costs.RecalculateCosts(game.Id);

        return CommandResult<CustomGame>.Ok(game);
    }

    /// <summary>
    /// Termine après coup une game retrouvée par son rapport (ADR 0020), à ses vraies heures : la Série, même
    /// interrompue, finit si cette game la décide. Le bot n'annonce rien, la partie est passée ; les votes s'ouvrent maintenant.
    /// </summary>
    internal async Task<CommandResult<CustomGame>> TerminerApresCoupAsync(
        CustomGame game, BestOfSeries series, string winningTeam, DateTime debut, DateTime fin)
    {
        game.WinningTeam = winningTeam;
        game.Status = GameStatuses.Completed;
        game.PlayedAt = debut;
        game.StartedAt = debut;
        game.CompletedAt = fin;
        game.VotesFermentLe = _clock.MaintenantUtc() + _votes.Value.Duree;
        series.ApplyResults(series.Games);
        series.RemettrePasPrets();
        series.Touch();
        if (!await _games.TrySaveChangesAsync())
            return CommandResult<CustomGame>.Conflict(ModifieeEntreTemps);

        await _costs.RecalculateCosts(game.Id);
        return CommandResult<CustomGame>.Ok(game);
    }

    /// <summary>
    /// Sans Fearless, les rôles de la game suivante partent de ceux que le Companion a vus (un swap pendant la game compte),
    /// pour chaque Équipe dont il a vu les cinq rôles, tous différents ; sinon ils restent tels quels, à corriger à la main.
    /// </summary>
    private static void ReprendreLesRolesJoues(BestOfSeries series, CustomGame game)
    {
        foreach (var cote in game.Participants.GroupBy(p => p.Side))
        {
            var vus = cote.Select(p => (p.PlayerId, Role: ValeursEffectives.Stats(p)?.Position)).ToList();
            if (vus.Count != 5 || vus.Any(v => v.Role is null) || vus.Select(v => v.Role).Distinct().Count() != 5) continue;
            foreach (var (playerId, role) in vus)
                if (series.Players.SingleOrDefault(sp => sp.PlayerId == playerId) is { } joueur)
                    joueur.Role = role;
        }
    }

    /// <summary>
    /// Arrête une Série en cours (ADR 0009). Sans game terminée, elle est annulée : effacée avec ses
    /// games en attente. Sinon elle est interrompue : elle se termine sans vainqueur, ses games en
    /// attente sont supprimées et ses games terminées restent et comptent. Aucun cost n'est recalculé :
    /// aucune game terminée n'est effacée.
    /// </summary>
    public async Task<CommandResult<ArretSerie>> StopAsync(int seriesId)
    {
        var series = await _series.GetWithGamesAsync(seriesId);
        if (series == null)
            return CommandResult<ArretSerie>.NotFound("Cette Série n'existe pas.");
        if (!series.IsEnCours)
            return CommandResult<ArretSerie>.Conflict("Cette Série est terminée : elle ne peut plus être arrêtée.");

        var pending = series.Games.Where(g => g.Status != GameStatuses.Completed).ToList();
        foreach (var game in pending)
            _games.Remove(game);

        var arret = series.Games.Count == pending.Count ? ArretSerie.Annulee : ArretSerie.Interrompue;
        if (arret == ArretSerie.Annulee)
            _series.Remove(series);
        else
            series.Outcome = SeriesOutcome.Interrompue;

        series.Touch();
        if (!await _series.TrySaveChangesAsync())
            return CommandResult<ArretSerie>.Conflict(ModifieeEntreTemps);
        return CommandResult<ArretSerie>.Ok(arret);
    }

    /// <summary>
    /// Remplace, entre deux games d'une Série en cours, un joueur d'une Équipe par un joueur qui
    /// n'est pas dans la Série. Seule la composition courante change : elle s'applique à la
    /// prochaine game, les games déjà lancées gardent leurs participants et le score ne bouge pas.
    /// Refusé tant qu'une game attend son résultat : on n'est alors pas « entre deux games ».
    /// </summary>
    public async Task<CommandResult<SeriesResponse>> ReplacePlayerAsync(int seriesId, int replacedPlayerId, int replacementPlayerId)
    {
        var series = await _series.GetWithGamesAsync(seriesId);
        if (series == null)
            return CommandResult<SeriesResponse>.NotFound("Cette Série n'existe pas.");
        if (!series.IsEnCours)
            return CommandResult<SeriesResponse>.Conflict("Cette Série est terminée : sa composition ne change plus.");
        if (series.Games.Any(g => g.Status == GameStatuses.Pending))
            return CommandResult<SeriesResponse>.Conflict(
                "Une game de cette Série attend son résultat : le remplacement se fait entre deux games.");

        var replaced = series.Players.SingleOrDefault(p => p.PlayerId == replacedPlayerId);
        if (replaced == null)
            return CommandResult<SeriesResponse>.Invalid("Le joueur remplacé n'est pas dans cette Série.");
        if (series.Players.Any(p => p.PlayerId == replacementPlayerId))
            return CommandResult<SeriesResponse>.Conflict("Le remplaçant est déjà dans cette Série.");
        var replacement = await _players.GetByIdAsync(replacementPlayerId);
        if (replacement is not { RetireLe: null })
            return CommandResult<SeriesResponse>.Invalid("Le remplaçant n'existe pas ou a été retiré.");

        series.Remplacer(replaced, replacement);
        series.Touch();
        if (!await _series.TrySaveChangesAsync())
            return CommandResult<SeriesResponse>.Conflict(ModifieeEntreTemps);

        return CommandResult<SeriesResponse>.Ok(await ToResponseAsync(series));
    }

    /// <summary>
    /// Désigne le Capitaine d'une Équipe d'une Série en cours, parmi sa composition courante : le joueur
    /// choisi (<see cref="DesignationCapitaine.Manuel"/>), un joueur au hasard, ou le plus gros cost de
    /// l'Équipe (à cost égal, l'ordre de la composition départage). Remplace le capitaine précédent.
    /// </summary>
    public async Task<CommandResult<SeriesResponse>> DesignerCapitaineAsync(
        int seriesId, string equipe, DesignationCapitaine designation, int? playerId)
    {
        if (!Equipes.IsValid(equipe))
            return CommandResult<SeriesResponse>.Invalid("Le capitaine est désigné pour l'Équipe A ou l'Équipe B.");

        var series = await _series.GetWithGamesAsync(seriesId);
        if (series == null)
            return CommandResult<SeriesResponse>.NotFound("Cette Série n'existe pas.");
        if (!series.IsEnCours)
            return CommandResult<SeriesResponse>.Conflict("Cette Série est terminée : ses capitaines ne changent plus.");

        if (!Enum.IsDefined(designation))
            return CommandResult<SeriesResponse>.Invalid("Désignation du capitaine inconnue.");

        var joueurs = series.PlayersOf(equipe).OrderBy(p => p.Id).ToList();
        var designe = DesignationDesCapitaines.Designer(
            designation, joueurs.Select(p => new PickerPlayer(p.PlayerId, p.Player.CurrentCost)).ToList(), playerId, _random);
        if (designe == null)
            return CommandResult<SeriesResponse>.Invalid($"Le capitaine fait partie de l'Équipe {equipe}.");

        series.DesignerCapitaine(joueurs.Single(p => p.PlayerId == designe));
        series.Touch();
        if (!await _series.TrySaveChangesAsync())
            return CommandResult<SeriesResponse>.Conflict(ModifieeEntreTemps);

        return CommandResult<SeriesResponse>.Ok(await ToResponseAsync(series));
    }

    /// <summary>
    /// Lance la Revanche d'une Série : une nouvelle Série dans la même Soirée, entre les mêmes
    /// Équipes dans leur dernière composition (Remplacements compris), sans repasser par le Picker.
    /// Le format, l'option Fearless et le mode de draft sont choisis pour la Revanche.
    /// </summary>
    public async Task<CommandResult<BestOfSeries>> CreateRevancheAsync(
        int seriesId,
        int format,
        bool fearless,
        ModeDeDraft modeDeDraft = ModeDeDraft.Tournament)
    {
        var series = await _series.GetWithGamesAsync(seriesId);
        if (series == null)
            return CommandResult<BestOfSeries>.NotFound("Cette Série n'existe pas.");
        if (series.IsEnCours)
            return CommandResult<BestOfSeries>.Conflict("Cette Série est en cours : la Revanche se lance une fois la Série terminée.");

        var soiree = await _soirees.GetOpenAsync();
        if (soiree == null || soiree.Id != series.SoireeId)
            return CommandResult<BestOfSeries>.Conflict("La Soirée de cette Série est fermée : la Revanche n'est plus possible.");

        return await CreateAsync(
            series.PlayersOf(Equipes.A).Select(p => p.PlayerId).ToList(),
            series.PlayersOf(Equipes.B).Select(p => p.PlayerId).ToList(),
            format,
            fearless,
            modeDeDraft);
    }

    public async Task<SeriesResponse?> GetAsync(int seriesId, bool visiteur = false)
    {
        var series = await _series.GetWithGamesAsync(seriesId);
        return series == null ? null : await ToResponseAsync(series, visiteur);
    }

    /// <summary>
    /// Change l'ordre, donc le numéro, des games terminées d'une Série. <paramref name="games"/> les donne toutes, une
    /// fois chacune, de la première à la dernière ; une game en cours reste après elles.
    /// </summary>
    public async Task<CommandResult<SeriesResponse>> OrdonnerAsync(int seriesId, IReadOnlyList<int> games)
    {
        if (await _series.GetWithGamesAsync(seriesId) is not { } series)
            return CommandResult<SeriesResponse>.NotFound("Cette Série n'existe pas.");
        var terminees = series.Games.Where(g => g.Status == GameStatuses.Completed).ToDictionary(g => g.Id);
        if (games.Count != terminees.Count || !terminees.Keys.ToHashSet().SetEquals(games))
            return CommandResult<SeriesResponse>.Invalid("L'ordre doit contenir chaque game terminée de la Série, une seule fois.");

        for (var i = 0; i < games.Count; i++) terminees[games[i]].Ordre = i + 1;
        series.Touch();
        if (!await _series.TrySaveChangesAsync())
            return CommandResult<SeriesResponse>.Conflict("La Série vient d'être modifiée par une autre commande : recharge et réessaie.");
        return CommandResult<SeriesResponse>.Ok((await GetAsync(seriesId))!);
    }

    /// <summary>Les Séries en cours, de la plus ancienne à la plus récente.</summary>
    public async Task<List<SeriesResponse>> GetEnCoursAsync(bool visiteur = false) =>
        await ToResponsesAsync(await _series.GetEnCoursWithGamesAsync(), visiteur);

    /// <summary>Les Séries d'une Soirée avec leur issue, de la plus ancienne à la plus récente.</summary>
    public async Task<List<SeriesResponse>> GetOfSoireeAsync(int soireeId, bool visiteur = false) =>
        await ToResponsesAsync(await _series.GetBySoireeWithGamesAsync(soireeId), visiteur);

    private async Task<SeriesResponse> ToResponseAsync(BestOfSeries series, bool visiteur = false) =>
        (await ToResponsesAsync([series], visiteur)).Single();

    /// <summary>
    /// Les Séries lues ; les joueurs détectés inattendus de leurs rapports en revue sont reconnus par
    /// leur PUUID quand ils sont enregistrés dans Shameless. Un visiteur ne reçoit ni les games privées, ni les Séries privées des listes.
    /// </summary>
    private async Task<List<SeriesResponse>> ToResponsesAsync(IReadOnlyCollection<BestOfSeries> series, bool visiteur = false)
    {
        if (visiteur) series = series.Where(s => !s.Privee).ToList();
        var puuids = series.SelectMany(s => s.Games)
            .Select(g => g.RapportEnRevue)
            .OfType<RapportCompanion>()
            .SelectMany(r => r.Rapport().Joueurs.Select(j => j.Puuid))
            .Distinct()
            .ToList();
        var joueursConnus = puuids.Count == 0
            ? new Dictionary<string, Player>()
            : (await _players.GetByPuuidsAsync(puuids)).GroupBy(p => p.PUUID).ToDictionary(g => g.Key, g => g.First());
        return series.Select(s => ToResponse(s, joueursConnus, visiteur)).ToList();
    }

    /// <summary>La Série lue, avec les rôles déclarés de sa composition et la préparation de la prochaine game.</summary>
    private static SeriesResponse ToResponse(BestOfSeries series, IReadOnlyDictionary<string, Player> joueursConnus, bool visiteur) => new(
        SeriesId: series.Id,
        SoireeId: series.SoireeId,
        Format: series.Format,
        Fearless: series.Fearless,
        ModeDeDraft: series.ModeDeDraft,
        Outcome: series.Outcome,
        WinningTeam: series.WinningTeam,
        TeamAWins: series.TeamAWins,
        TeamBWins: series.TeamBWins,
        TeamA: series.PlayersOf(Equipes.A).Select(p => GameParticipantDto.From(p.Player, p.Role)).ToList(),
        TeamB: series.PlayersOf(Equipes.B).Select(p => GameParticipantDto.From(p.Player, p.Role)).ToList(),
        CapitaineA: series.CapitaineOf(Equipes.A),
        CapitaineB: series.CapitaineOf(Equipes.B),
        Games: series.Games.DansLOrdre().Where(g => !visiteur || !g.Privee).Select(g => SeriesGameResponse.From(g, joueursConnus)).ToList(),
        Preparation: PreparationDeLaGame.De(series));
}
