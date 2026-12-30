using Shameless.Application.Bot;
using Shameless.Application.Cost;
using Shameless.Application.Entities;
using Shameless.Application.Interfaces;
using Shameless.Application.Joueurs;
using Shameless.Application.Stats;

namespace Shameless.Application.Services;

/// <summary>Le cost d'un Joueur pour un mois, avec le détail du calcul.</summary>
public sealed record CostDuMois(Player Player, DateOnly Mois, CostMensuel Calcul);

/// <summary>
/// Le cost des Joueurs (ADR 0012 et 0034) : recalculé après chaque Game terminée et conservé, mois
/// par mois, dans <see cref="PlayerMonthlyCost"/>. Le calcul lui-même est <see cref="ParcoursDuCost"/>.
/// </summary>
public class CostCalculationService
{
    private readonly ICustomGameRepository _gameRepo;
    private readonly IPlayerRepository _playerRepo;
    private readonly IPlayerMonthlyCostRepository _monthlyCostRepo;
    private readonly EvenementsBot _evenements;
    private readonly TimeProvider _clock;

    public CostCalculationService(
        ICustomGameRepository gameRepo,
        IPlayerRepository playerRepo,
        IPlayerMonthlyCostRepository monthlyCostRepo,
        EvenementsBot evenements,
        TimeProvider clock)
    {
        _gameRepo = gameRepo;
        _playerRepo = playerRepo;
        _monthlyCostRepo = monthlyCostRepo;
        _evenements = evenements;
        _clock = clock;
    }

    /// <summary>
    /// Recalcule le cost du mois de la game (sa date de lancement) pour chacun de ses participants. Le bot annonce ceux
    /// qu'elle fait changer de tier ; une correction, un cost fixé par un admin ou un recalcul au démarrage n'annoncent rien.
    /// </summary>
    public async Task RecalculateCosts(int gameId)
    {
        var game = await _gameRepo.GetByIdWithParticipantsAsync(gameId);
        if (game == null) return;

        var mois = DateOnly.FromDateTime(game.PlayedAt);
        foreach (var playerId in game.Participants.Select(p => p.PlayerId).ToList())
            await RecalculerAsync(playerId, mois, game.Id);
    }

    /// <summary>
    /// Recalcule et enregistre le cost du Joueur pour ce mois, puis celui de chaque mois suivant déjà
    /// enregistré, qui repart du cost final du mois précédent. Un placement en cours est repris depuis son
    /// premier mois. Le cost actuel du Joueur est celui de son mois le plus récent.
    /// </summary>
    public Task RecalculatePlayerCost(int playerId, DateOnly month) => RecalculerAsync(playerId, month, annoncerPourLaGame: null);

    private async Task RecalculerAsync(int playerId, DateOnly month, int? annoncerPourLaGame)
    {
        var player = await _playerRepo.GetByIdAsync(playerId);
        if (player == null) return;

        var historique = await _monthlyCostRepo.GetByPlayerAsync(playerId);
        await RecalculerDepuisAsync(player, historique, PremierJour(month), annoncerPourLaGame);
    }

    /// <summary>
    /// Un admin fixe le cost du Joueur : il devient le cost de départ du mois en cours, que les Games
    /// du mois ajustent ensuite comme les autres, et dont repartent les mois suivants. Renvoie le cost
    /// actuel du Joueur, ou null si le Joueur n'existe pas.
    /// </summary>
    public async Task<decimal?> FixerCostAsync(int playerId, decimal cost)
    {
        var player = await _playerRepo.GetByIdAsync(playerId);
        if (player == null) return null;

        var historique = await _monthlyCostRepo.GetByPlayerAsync(playerId);
        var mois = PremierJour(DateOnly.FromDateTime(_clock.GetUtcNow().UtcDateTime));
        var ligne = LigneDuMois(player.Id, historique, mois);
        ligne.CostDeDepart = cost;
        ligne.SourceDuCostDeDepart = SourceDuCostDeDepart.FixeParAdmin;

        await RecalculerDepuisAsync(player, historique, mois);
        return player.CurrentCost;
    }

    /// <summary>
    /// Le cost du Joueur pour le mois (par défaut le mois en cours), calculé depuis ses games terminées ;
    /// null si le Joueur n'existe pas.
    /// </summary>
    public async Task<CostDuMois?> CalculatePlayerCostPreview(int playerId, DateOnly? month = null)
    {
        var player = await _playerRepo.GetByIdAsync(playerId);
        if (player == null) return null;

        var mois = PremierJour(month ?? DateOnly.FromDateTime(_clock.GetUtcNow().UtcDateTime));
        var historique = await _monthlyCostRepo.GetByPlayerAsync(playerId);
        return new CostDuMois(player, mois, (await ParcoursAsync(player, historique, [mois])).DuMois(mois));
    }

    /// <summary>
    /// Le Peak a changé : tant qu'aucune Game n'est terminée, le cost de départ suit. Ensuite il est figé, et un cost
    /// fixé par un admin ou repris de l'ancienne application ne bouge jamais ici.
    /// </summary>
    public async Task ActualiserCostInitialAsync(int playerId)
    {
        var player = await _playerRepo.GetByIdAsync(playerId);
        if (player is not { PlacementAncienneRegle: false }) return;
        if ((await _gameRepo.GetCompletedGamesOfPlayerAsync(playerId)).Count > 0) return;

        var historique = await _monthlyCostRepo.GetByPlayerAsync(playerId);
        if (historique.Any(m => m.CostDeDepart is null || m.SourceDuCostDeDepart == SourceDuCostDeDepart.FixeParAdmin)) return;

        if (historique.Count > 0)
        {
            // Des mois sans plus aucune Game (toutes supprimées) : ils repartent du nouveau cost initial.
            await RecalculerDepuisAsync(player, historique, MoisDe(historique[0]));
            return;
        }
        player.CurrentCost = CostInitial(player);
        await _playerRepo.UpdateAsync(player);
    }

    /// <summary>
    /// Applique les règles du placement aux Joueurs qui y sont encore : au démarrage, pour ceux d'avant l'ADR 0034.
    /// Relancé, il redonne le même résultat. Un Joueur au placement fini n'est pas touché.
    /// </summary>
    public async Task RecalculerLesPlacementsAsync()
    {
        foreach (var player in (await _playerRepo.GetAllEntitiesAsync()).Where(p => p.IsPlacement))
        {
            var games = GamesDe(player.Id, await _gameRepo.GetCompletedGamesOfPlayerAsync(player.Id));
            var historique = await _monthlyCostRepo.GetByPlayerAsync(player.Id);
            var mois = MoisDuPlacement(historique, games);
            if (games.Count == 0)
                await ActualiserCostInitialAsync(player.Id);
            else if (mois.Count > 0)
                await RecalculerDepuisAsync(player, historique, mois[0]);
        }
    }

    /// <summary>
    /// Ce que chaque Game terminée du Joueur a fait gagner ou perdre à son cost, par id de Game. <paramref name="games"/>
    /// : toutes ses Games terminées, chargées pour la note de performance.
    /// </summary>
    public async Task<IReadOnlyDictionary<int, EffetSurLeCost>> EffetsParGameAsync(Player player, IEnumerable<CustomGame> games)
    {
        var historique = await _monthlyCostRepo.GetByPlayerAsync(player.Id);
        var jouees = GamesDe(player.Id, games);
        return new ParcoursDuCost(historique, CostDeBase(player, historique, jouees), jouees, player.PlacementAncienneRegle)
            .EffetsParGame();
    }

    /// <summary>L'historique de cost du Joueur, du plus ancien mois au plus récent ; null si le Joueur n'existe pas.</summary>
    public async Task<List<PlayerMonthlyCost>?> HistoriqueAsync(int playerId) =>
        await _playerRepo.GetByIdAsync(playerId) == null ? null : await _monthlyCostRepo.GetByPlayerAsync(playerId);

    /// <summary>
    /// Recalcule et enregistre ce mois puis, en cascade, chaque mois suivant de l'historique ; le
    /// dernier recalculé est le plus récent : c'est le cost actuel du Joueur. Avec <paramref name="annoncerPourLaGame"/>,
    /// un changement de tier part au bot, enregistré avec le nouveau cost.
    /// </summary>
    private async Task RecalculerDepuisAsync(Player player, List<PlayerMonthlyCost> historique, DateOnly depuis, int? annoncerPourLaGame = null)
    {
        var aRecalculer = historique.Select(MoisDe).Where(m => m > depuis).Append(depuis);
        if (player.IsPlacement)
            aRecalculer = aRecalculer.Concat(MoisDuPlacement(
                historique, GamesDe(player.Id, await _gameRepo.GetCompletedGamesOfPlayerAsync(player.Id))));
        var mois = aRecalculer.Distinct().Order().ToList();

        var parcours = await ParcoursAsync(player, historique, mois);
        CostMensuel? cost = null;
        foreach (var m in mois)
        {
            // Le parcours lit l'historique : chaque mois enregistré ici sert de départ au suivant.
            cost = parcours.DuMois(m);
            var ligne = LigneDuMois(player.Id, historique, m);
            ligne.FinalCost = cost.Cost;
            ligne.CostDeDepart = cost.Depart.Cost;
            ligne.SourceDuCostDeDepart = cost.Depart.Source;
            ligne.NoteMoyenne = cost.NoteMoyenne;
            ligne.GamesPlayed = cost.GamesTerminees;
            ligne.Wins = cost.Victoires;
            await _monthlyCostRepo.UpsertAsync(ligne);
        }

        if (annoncerPourLaGame is { } gameId)
            _evenements.CostRecalcule(gameId, player.Id, player.CurrentCost, cost!.Cost);
        player.CurrentCost = cost!.Cost;
        player.IsPlacement = parcours.EnPlacement;
        await _playerRepo.UpdateAsync(player);
    }

    /// <summary>La ligne du mois dans l'historique, ajoutée si elle n'y est pas encore.</summary>
    private static PlayerMonthlyCost LigneDuMois(int playerId, List<PlayerMonthlyCost> historique, DateOnly mois)
    {
        var ligne = historique.FirstOrDefault(m => MoisDe(m) == mois);
        if (ligne is not null) return ligne;

        ligne = new PlayerMonthlyCost { PlayerId = playerId, Month = mois.ToDateTime(TimeOnly.MinValue) };
        historique.Add(ligne);
        return ligne;
    }

    /// <summary>
    /// De quoi calculer ces mois : seulement leurs Games si le placement est fini avant eux, sinon toutes celles du Joueur.
    /// </summary>
    private async Task<ParcoursDuCost> ParcoursAsync(Player player, List<PlayerMonthlyCost> historique, IReadOnlyList<DateOnly> mois)
    {
        if (player.PlacementAncienneRegle || (!player.IsPlacement && PlacementFiniAvant(historique, mois[0])))
        {
            var games = new List<GameJouee>();
            foreach (var m in mois)
                games.AddRange(GamesDe(player.Id, await _gameRepo.GetCompletedGamesOfPlayerForMonthAsync(player.Id, m.ToDateTime(TimeOnly.MinValue))));
            return new ParcoursDuCost(historique, CostDeBase(player, historique, games), games, sansPlacement: true);
        }

        var toutes = GamesDe(player.Id, await _gameRepo.GetCompletedGamesOfPlayerAsync(player.Id));
        return new ParcoursDuCost(historique, CostDeBase(player, historique, toutes), toutes, sansPlacement: false);
    }

    private static bool PlacementFiniAvant(List<PlayerMonthlyCost> historique, DateOnly mois)
    {
        var avant = historique.Where(m => MoisDe(m) < mois).ToList();
        return avant.Sum(m => m.GamesPlayed) >= ReglesDuCost.GamesDePlacement && avant.Any(m => m.NoteMoyenne is not null);
    }

    /// <summary>
    /// Les mois qu'un placement en cours recalcule : ceux déjà enregistrés, et ceux joués depuis la première Game notée
    /// qui n'auraient pas de ligne. Les mois repris de l'ancienne application, et ceux d'avant, ne bougent pas.
    /// </summary>
    private static List<DateOnly> MoisDuPlacement(List<PlayerMonthlyCost> historique, List<GameJouee> games)
    {
        var repris = historique.Where(m => m.CostDeDepart is null).Select(MoisDe).DefaultIfEmpty(DateOnly.MinValue).Max();
        var joues = games.OrderBy(g => g.PlayedAt).SkipWhile(g => g.Resultat.Note is null).Select(g => g.Mois);
        return historique.Select(MoisDe).Concat(joues).Where(m => m > repris).Distinct().Order().ToList();
    }

    /// <summary>Le cost sans historique : figé dans le premier mois joué, sinon lu sur le rang actuel et le Peak.</summary>
    private decimal CostDeBase(Player player, List<PlayerMonthlyCost> historique, List<GameJouee> games)
    {
        var fige = games.Count > 0 && historique.Any(m => m.GamesPlayed > 0)
            ? historique.Where(m => m.SourceDuCostDeDepart == SourceDuCostDeDepart.RangSoloQ).MinBy(m => m.Month)?.CostDeDepart
            : null;
        return fige ?? CostInitial(player);
    }

    private decimal CostInitial(Player player) => ReglesDuCost.CostInitial(
        player.RankTier, player.RankDivision, player.PeakTier, player.PeakDivision,
        SaisonsDePeak.EstRecente(player.PeakSeason, _clock.GetUtcNow().Year));

    private static List<GameJouee> GamesDe(int playerId, IEnumerable<CustomGame> games) => games
        .Select(g => new GameJouee(g.Id, g.PlayedAt, new GameDuMois(
            g.Participants.Single(p => p.PlayerId == playerId).HasWon,
            NotesDeLaGame.DuJoueur(g, playerId)?.Note)))
        .ToList();

    private static DateOnly MoisDe(PlayerMonthlyCost ligne) => DateOnly.FromDateTime(ligne.Month);

    private static DateOnly PremierJour(DateOnly date) => new(date.Year, date.Month, 1);
}
