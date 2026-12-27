using Shameless.Application.Companion;
using Shameless.Application.DTOs.Match;
using Shameless.Application.Entities;
using Shameless.Application.Interfaces;
using Shameless.Application.Stats;

namespace Shameless.Application.Services;

/// <summary>Une game de test dans la liste de l'Administration.</summary>
/// <param name="ChampionId">Le champion joué par le Joueur de la game (id Data Dragon) ; null sans Rapport.</param>
/// <param name="Publique">Elle a un lien public.</param>
public sealed record GameDeTestResume(
    int Id, DateTime LanceeLe, string Prenom, string Statut, int? DureeSecondes, string? ChampionId, bool Publique);

/// <summary>Où en est une game de test : le Companion de son Joueur est-il là, et le Rapport est-il arrivé ?</summary>
/// <param name="CompanionVuIlYASecondes">Le dernier signal du Companion avec le code de la game ; null s'il n'est pas connecté.</param>
/// <param name="LienPublic">Le secret du lien public ; null : la game est privée.</param>
public sealed record EtatDeGameDeTest(
    int Id, string Statut, string Prenom, string RiotId, int? CompanionVuIlYASecondes, string? LienPublic);

/// <summary>
/// Les games de test (Administration) : une custom contre des bots pour vérifier ce que le Companion récupère. Le
/// Companion du Joueur reçoit le code de la game à la place de celui de sa Série ; le Rapport est gardé à part et se lit
/// sur la même page qu'une game normale. Rien n'en sort : ni classement, ni stats, ni cost, ni bot.
/// </summary>
public sealed class GamesDeTestService(
    IGameDeTestRepository tests,
    IPlayerRepository players,
    IChampionCatalog champions,
    RapportsCompanionService rapports,
    PresenceCompanionService presence,
    TimeProvider clock)
{
    public const string EnAttente = "EnAttente";
    public const string Recue = "Recue";
    public const string Abandonnee = "Abandonnee";

    /// <summary>Le préfixe des PUUID donnés aux bots, qui partagent tous le même dans le client.</summary>
    private const string PrefixeBot = "bot-";

    /// <summary>
    /// Le numéro d'une game de test vu par le Companion et la présence : négatif, il ne désigne jamais une Série ni
    /// une game réelle.
    /// </summary>
    public static int NumeroCompanion(GameDeTest test) => -test.Id;

    public async Task<List<GameDeTestResume>> ListerAsync() =>
        (await tests.ListerAsync()).Select(Resume).ToList();

    /// <summary>Lance une game de test sur le Companion de ce Joueur ; celle qui attendait encore est abandonnée.</summary>
    public async Task<GameDeTest> LancerAsync(int playerId)
    {
        var maintenant = Maintenant();
        var test = new GameDeTest { PlayerId = playerId, LanceeLe = maintenant };
        await tests.LancerAsync(test, maintenant);
        return (await tests.GetAsync(test.Id))!;
    }

    public async Task<CommandResult<EtatDeGameDeTest>> EtatAsync(int id)
    {
        if (await tests.GetAsync(id) is not { } test)
            return CommandResult<EtatDeGameDeTest>.NotFound("Cette game de test n'existe pas.");
        var vu = presence.Connectes().FirstOrDefault(c => c.SeriesId == NumeroCompanion(test));
        return CommandResult<EtatDeGameDeTest>.Ok(new EtatDeGameDeTest(
            test.Id, Statut(test), test.Player.Prenom, test.Player.RiotId, vu == null ? null : (int)vu.VuIlYA.TotalSeconds, test.LienPublic));
    }

    public async Task<CommandResult<bool>> AbandonnerAsync(int id)
    {
        if (await tests.GetAsync(id) is not { } test)
            return CommandResult<bool>.NotFound("Cette game de test n'existe pas.");
        if (!test.EnAttente)
            return CommandResult<bool>.Conflict("Cette game de test n'attend plus rien.");
        test.AbandonneeLe = Maintenant();
        await tests.TrySaveChangesAsync();
        return CommandResult<bool>.Ok(true);
    }

    /// <summary>
    /// Rend la game publique, avec un nouveau lien, ou privée : son lien ne vaut alors plus rien. Déjà publique, elle
    /// garde son lien. Seule une game reçue se publie.
    /// </summary>
    public async Task<CommandResult<bool>> PublierAsync(int id, bool publique)
    {
        if (await tests.GetAsync(id) is not { } test)
            return CommandResult<bool>.NotFound("Cette game de test n'existe pas.");
        if (publique && test.RecueLe == null)
            return CommandResult<bool>.Conflict("Cette game de test n'a pas encore de Rapport : il n'y a rien à montrer.");
        test.LienPublic = publique ? test.LienPublic ?? SecretAleatoire.Nouveau() : null;
        await tests.TrySaveChangesAsync();
        return CommandResult<bool>.Ok(true);
    }

    /// <summary>L'id de la game de test de ce lien public ; null si le lien ne vaut rien.</summary>
    public async Task<int?> IdDuLienPublicAsync(string lien) => (await tests.GetByLienPublicAsync(lien))?.Id;

    /// <summary>
    /// La game de test d'un code Companion : en attente de son Rapport, ou l'ayant reçu si <paramref name="recueAdmise"/>
    /// (le renvoi du même Rapport, puis le replay). Null sinon.
    /// </summary>
    public async Task<GameDeTest?> ResoudreAsync(string code, bool recueAdmise)
    {
        if (string.IsNullOrEmpty(code) || await tests.GetByCodeAsync(code) is not { } test) return null;
        return test.EnAttente || (recueAdmise && test.RecueLe != null) ? test : null;
    }

    /// <summary>
    /// Garde le Rapport d'une game de test. Les bots partagent un PUUID (ou n'en ont pas) : chacun en reçoit un à lui
    /// avant la validation habituelle. Le même Rapport renvoyé ne change rien ; un autre est refusé.
    /// </summary>
    public async Task<CommandResult<GameDeTest>> RecevoirAsync(GameDeTest test, RapportDeGame rapport)
    {
        if (test.RecueLe != null)
            return test.RiotMatchId == rapport.RiotMatchId
                ? CommandResult<GameDeTest>.Ok(test)
                : CommandResult<GameDeTest>.Conflict("Cette game de test a déjà reçu son Rapport.");

        rapport = AvecUnPuuidParBot(rapport);
        if (rapport.Invalidite() is { } invalidite)
            return CommandResult<GameDeTest>.Invalid(invalidite);
        var convertis = await rapports.ConvertirLesChampionsAsync(rapport);
        if (!convertis.IsOk) return convertis.As<GameDeTest>();

        test.Recevoir(await rapports.AvecLesPuuidsDuSiteAsync(convertis.Value!), Maintenant());
        return await tests.TrySaveChangesAsync()
            ? CommandResult<GameDeTest>.Ok(test)
            : CommandResult<GameDeTest>.Conflict("Cette game de test vient de recevoir un Rapport.");
    }

    /// <summary>Garde le replay de la partie dont la game de test a reçu le Rapport ; un replay déjà reçu ne change rien.</summary>
    public async Task<CommandResult<bool>> RecevoirReplayAsync(GameDeTest test, string riotMatchId, ReplayDuCompanion replay)
    {
        if (test.RiotMatchId == null || test.RiotMatchId != riotMatchId)
            return CommandResult<bool>.NotFound("Cette game de test n'a pas reçu le Rapport de cette partie : envoyez-le d'abord.");
        if (replay.Invalidite() is { } invalidite)
            return CommandResult<bool>.Invalid(invalidite);
        if (test.Replay != null) return CommandResult<bool>.Ok(true);

        test.Replay = replay.ToJson();
        await tests.TrySaveChangesAsync();
        return CommandResult<bool>.Ok(true);
    }

    /// <summary>La page de la game de test, la même que celle d'une game ; null sans game ou sans Rapport.</summary>
    public async Task<GameRecapResponse?> GetRecapAsync(int id) =>
        await GameAsync(id) is { } game ? GameRecapResponse.From(game) : null;

    /// <summary>Le replay de la game de test ; null sans game, sans Rapport ou sans replay.</summary>
    public async Task<ReplayDeGameResponse?> GetReplayAsync(int id)
    {
        if (await tests.GetAsync(id) is not { Replay: { } replay } test || await GameAsync(test) is not { } game) return null;
        var parCle = (await champions.GetAllAsync()).ToDictionary(c => c.Key, c => c.Id);
        return ReplayDuCompanion.Lire(replay).Convertir(game, parCle);
    }

    private async Task<CustomGame?> GameAsync(int id) => await tests.GetAsync(id) is { } test ? await GameAsync(test) : null;

    /// <summary>
    /// La game de test comme une game terminée, en mémoire seulement : les Joueurs connus de l'Instance sont les vrais,
    /// chaque bot est un Joueur de passage (id négatif), nommé d'après son champion.
    /// </summary>
    private async Task<CustomGame?> GameAsync(GameDeTest test)
    {
        if (test.RapportRecu() is not { } rapport) return null;
        var connus = (await players.GetByPuuidsAsync(rapport.Joueurs.Select(j => j.Puuid).ToList()))
            .GroupBy(p => p.PUUID).ToDictionary(g => g.Key, g => g.First());
        var noms = (await champions.GetAllAsync()).ToDictionary(c => c.Id, c => c.Name);

        var game = new CustomGame
        {
            Id = -test.Id,
            PlayedAt = test.LanceeLe,
            CreatedAt = test.LanceeLe,
            CompletedAt = test.RecueLe,
            Status = GameStatuses.Completed,
            TeamASide = Sides.Blue,
            RiotMatchId = rapport.RiotMatchId,
            RiotMatchData = rapport.Donnees,
            Chronologie = rapport.Chronologie?.ToJson(),
        };
        var numero = 0;
        foreach (var joueur in rapport.Joueurs)
        {
            numero++;
            var player = connus.GetValueOrDefault(joueur.Puuid) ?? new Player
            {
                Id = -numero,
                PUUID = joueur.Puuid,
                Prenom = joueur.Puuid.StartsWith(PrefixeBot, StringComparison.Ordinal)
                    ? $"{noms.GetValueOrDefault(joueur.ChampionId, joueur.ChampionId)} (bot)"
                    : "Joueur inconnu",
                RiotId = "Bot",
            };
            game.Participants.Add(new CustomGameParticipant
            {
                Id = numero,
                CustomGameId = game.Id,
                CustomGame = game,
                PlayerId = player.Id,
                Player = player,
                Side = joueur.Side,
                ChampionId = joueur.ChampionId,
                RiotParticipantData = joueur.Stats,
            });
        }
        var gagnant = rapport.Joueurs.FirstOrDefault(j => j.Victoire)?.Side;
        game.WinningTeam = gagnant == null ? null : game.EquipeOn(gagnant);
        return game;
    }

    /// <summary>Un PUUID vide ou porté par plusieurs joueurs (les bots) devient « bot-N », propre à chacun.</summary>
    internal static RapportDeGame AvecUnPuuidParBot(RapportDeGame rapport)
    {
        var partages = rapport.Joueurs.GroupBy(j => j.Puuid).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        var numero = 0;
        var joueurs = rapport.Joueurs.Select(j =>
        {
            numero++;
            return string.IsNullOrWhiteSpace(j.Puuid) || partages.Contains(j.Puuid) ? j with { Puuid = $"{PrefixeBot}{numero}" } : j;
        }).ToList();

        // Un bot de la chronologie ne se distingue pas des autres : seuls les joueurs à PUUID propre y restent.
        var gardes = joueurs.Select(j => j.Puuid).ToHashSet();
        var points = rapport.Chronologie?.Points?
            .Select(p => p with { Joueurs = p.Joueurs?.Where(j => j.Puuid != null && gardes.Contains(j.Puuid)).ToList() })
            .ToList();
        var chronologie = points is null || points.Any(p => p.Joueurs is not { Count: > 0 })
            ? null
            : rapport.Chronologie! with { Points = points };
        return rapport with { Joueurs = joueurs, Chronologie = chronologie };
    }

    private GameDeTestResume Resume(GameDeTest test)
    {
        var rapport = test.RapportRecu();
        var joueur = rapport?.Joueurs.FirstOrDefault(j => j.Puuid == test.Player.PUUID);
        return new GameDeTestResume(test.Id, test.LanceeLe, test.Player.Prenom, Statut(test),
            DonneesDuMatch.Lire(rapport?.Donnees)?.DurationSeconds, joueur?.ChampionId, test.LienPublic != null);
    }

    private static string Statut(GameDeTest test) =>
        test.RecueLe != null ? Recue : test.AbandonneeLe != null ? Abandonnee : EnAttente;

    private DateTime Maintenant() => clock.GetUtcNow().UtcDateTime;
}
