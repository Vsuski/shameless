using Shameless.Application.Bot;
using Shameless.Application.Cost;
using Shameless.Application.Entities;
using Shameless.Application.Interfaces;
using Shameless.Application.Joueurs;
using Shameless.Application.Stats;

namespace Shameless.Application.Services;

/// <summary>Le cost d'un Joueur pour un mois.</summary>
/// <param name="Mois">Sa ligne, enregistrée ou, sans Game ce mois-là, ouverte sur son cost actuel.</param>
/// <param name="GamesNotees">Toutes ses Games notées, tous mois confondus : celles du placement et de la formule.</param>
public sealed record CostDuMois(Player Player, PlayerMonthlyCost Mois, int GamesNotees);

/// <summary>
/// Le cost des Joueurs (ADR 0035) : chaque Game notée terminée le fait bouger. Il enregistre le gain de chaque Game
/// (<see cref="GainDeCost"/>) et le cost de chaque mois (<see cref="PlayerMonthlyCost"/>). Le calcul lui-même est
/// <see cref="ParcoursDuCost"/>.
/// </summary>
public class CostCalculationService
{
    private readonly ICustomGameRepository _gameRepo;
    private readonly IPlayerRepository _playerRepo;
    private readonly IPlayerMonthlyCostRepository _monthlyCostRepo;
    private readonly IGainDeCostRepository _gains;
    private readonly EvenementsBot _evenements;
    private readonly TimeProvider _clock;

    public CostCalculationService(
        ICustomGameRepository gameRepo,
        IPlayerRepository playerRepo,
        IPlayerMonthlyCostRepository monthlyCostRepo,
        IGainDeCostRepository gains,
        EvenementsBot evenements,
        TimeProvider clock)
    {
        _gameRepo = gameRepo;
        _playerRepo = playerRepo;
        _monthlyCostRepo = monthlyCostRepo;
        _gains = gains;
        _evenements = evenements;
        _clock = clock;
    }

    /// <summary>
    /// Une Game est terminée, ou a reçu ses stats : met à jour le cost de chacun de ses participants. Le bot annonce ceux
    /// qu'elle fait changer de tier ; une correction, un cost fixé par un admin ou le rejeu du démarrage n'annoncent rien.
    /// </summary>
    public async Task RecalculateCosts(int gameId)
    {
        var game = await _gameRepo.GetByIdWithParticipantsAsync(gameId);
        if (game == null) return;

        foreach (var playerId in game.Participants.Select(p => p.PlayerId).ToList())
            await RejouerAsync(playerId, game.PlayedAt, annoncerPourLaGame: game.Id);
    }

    /// <summary>Une Game lancée à cette date a été corrigée ou supprimée : rejoue le cost du Joueur à partir d'elle.</summary>
    public Task RecalculatePlayerCost(int playerId, DateTime depuis) => RejouerAsync(playerId, depuis);

    /// <summary>
    /// Un admin fixe le cost du Joueur : il devient le cost de départ du mois en cours, que les Games du mois font
    /// ensuite bouger, et dont repartent les mois suivants. Renvoie le cost actuel du Joueur, ou null si le Joueur
    /// n'existe pas.
    /// </summary>
    public async Task<decimal?> FixerCostAsync(int playerId, decimal cost) =>
        (await RejouerAsync(playerId, costFixe: cost))?.CurrentCost;

    /// <summary>Le Peak a changé : le cost de départ suit jusqu'à la fin du placement ; ensuite il est figé.</summary>
    public async Task ActualiserLePeakAsync(int playerId)
    {
        if (await _playerRepo.GetByIdAsync(playerId) is { IsPlacement: true }) await RejouerAsync(playerId, peakModifie: true);
    }

    /// <summary>Le Rang SoloQ a été relu : le cost de départ suit jusqu'à la première Game notée ; ensuite le rang est figé.</summary>
    public async Task ActualiserLeRangAsync(int playerId)
    {
        if (await _playerRepo.GetByIdAsync(playerId) is { IsPlacement: true, CostDeDepart: null }) await RejouerAsync(playerId);
    }

    /// <summary>Les Joueurs que la migration a marqués et dont les Games n'ont pas encore été rejouées avec l'ADR 0035.</summary>
    public Task<List<int>> JoueursARejouerAsync() => _gains.GetJoueursARejouerAsync();

    /// <summary>Rejoue une seule fois toutes les Games d'un Joueur marqué ; sans effet s'il ne l'est plus.</summary>
    public Task RejouerToutesLesGamesAsync(int playerId) => RejouerAsync(playerId, seulementSiMarque: true);

    /// <summary>Le cost du Joueur pour le mois en cours ; null si le Joueur n'existe pas.</summary>
    public async Task<CostDuMois?> CostDuMoisEnCoursAsync(int playerId)
    {
        var player = await _playerRepo.GetByIdAsync(playerId);
        if (player == null) return null;

        var maintenant = _clock.GetUtcNow();
        var mois = new DateTime(maintenant.Year, maintenant.Month, 1);
        var historique = await _monthlyCostRepo.GetByPlayerAsync(playerId);
        var ligne = historique.FirstOrDefault(m => m.Month == mois) ?? new PlayerMonthlyCost
        {
            PlayerId = playerId,
            Month = mois,
            CostDeDepart = player.CurrentCost,
            SourceDuCostDeDepart = historique.Count > 0 ? SourceDuCostDeDepart.MoisPrecedent : SourceDuCostDeDepart.RangSoloQ,
            FinalCost = player.CurrentCost
        };
        return new CostDuMois(player, ligne, (await _gains.GetByPlayerAsync(playerId)).Count);
    }

    /// <summary>Le gain de chaque Game notée du Joueur, par id de Game.</summary>
    public async Task<IReadOnlyDictionary<int, GainDeCost>> GainsParGameAsync(int playerId) =>
        (await _gains.GetByPlayerAsync(playerId)).ToDictionary(g => g.GameId);

    /// <summary>L'historique de cost du Joueur, du plus ancien mois au plus récent ; null si le Joueur n'existe pas.</summary>
    public async Task<List<PlayerMonthlyCost>?> HistoriqueAsync(int playerId) =>
        await _playerRepo.GetByIdAsync(playerId) == null ? null : await _monthlyCostRepo.GetByPlayerAsync(playerId);

    /// <summary>
    /// Rejoue le cost du Joueur et enregistre ses gains, ses mois et son cost actuel, d'un seul tenant. Les notes sont
    /// relues à partir de <paramref name="notesDepuis"/> ; avant, celles déjà enregistrées servent, pour qu'une Game ne
    /// change rien à celles qui la précèdent. Un Joueur encore marqué voit toutes ses notes lues.
    /// </summary>
    private Task<Player?> RejouerAsync(
        int playerId, DateTime? notesDepuis = null, int? annoncerPourLaGame = null, decimal? costFixe = null,
        bool peakModifie = false, bool seulementSiMarque = false) =>
        _gains.EnVerrouillantAsync(playerId, async player =>
        {
            if (seulementSiMarque && !player.CostARejouer) return;
            if (player.CostARejouer) notesDepuis = DateTime.MinValue;

            var historique = await _monthlyCostRepo.GetByPlayerAsync(playerId);
            if (costFixe is { } cost) FixerLeMoisEnCours(playerId, historique, cost);

            var games = await GamesAsync(playerId, notesDepuis);
            var parcours = ParcoursDuCost.Rejouer(playerId, CostDeDepart(player, historique, games, peakModifie), historique, games);

            foreach (var mois in parcours.Mois) await _monthlyCostRepo.UpsertAsync(mois);
            await _gains.RemplacerAsync(playerId, parcours.Gains);

            if (annoncerPourLaGame is { } gameId && !player.CostARejouer)
                _evenements.CostRecalcule(gameId, playerId, player.CurrentCost, parcours.Cost);
            player.CurrentCost = parcours.Cost;
            player.IsPlacement = parcours.EnPlacement;
            player.CostARejouer = false;
            await _playerRepo.UpdateAsync(player);
        });

    private void FixerLeMoisEnCours(int playerId, List<PlayerMonthlyCost> historique, decimal cost)
    {
        var maintenant = _clock.GetUtcNow();
        var mois = new DateTime(maintenant.Year, maintenant.Month, 1);
        historique.RemoveAll(m => m.Month == mois);
        historique.Add(new PlayerMonthlyCost
        {
            PlayerId = playerId, Month = mois, CostDeDepart = cost, SourceDuCostDeDepart = SourceDuCostDeDepart.FixeParAdmin
        });
    }

    /// <summary>Les Games terminées du Joueur, notées par le barème à partir de <paramref name="notesDepuis"/>.</summary>
    private async Task<List<GameJouee>> GamesAsync(int playerId, DateTime? notesDepuis)
    {
        var enregistrees = (await _gains.GetByPlayerAsync(playerId)).ToDictionary(g => g.GameId, g => (int?)g.Note);
        var relues = notesDepuis is { } depuis
            ? (await _gameRepo.GetCompletedGamesOfPlayerAsync(playerId, depuis))
                .ToDictionary(g => g.Id, g => NotesDeLaGame.DuJoueur(g, playerId)?.Note)
            : [];
        return (await _gameRepo.GetResultatsDuJoueurAsync(playerId))
            .Select(r => new GameJouee(r.GameId, r.PlayedAt, r.Gagnee,
                relues.TryGetValue(r.GameId, out var note) ? note : enregistrees.GetValueOrDefault(r.GameId)))
            .ToList();
    }

    /// <summary>
    /// Le cost avant toute Game, gardé sur le Joueur avec le rang d'où il vient dès sa première Game notée. Sans plus
    /// aucune Game notée (supprimées), il suit à nouveau le rang actuel.
    /// </summary>
    private decimal CostDeDepart(Player player, List<PlayerMonthlyCost> historique, List<GameJouee> games, bool peakModifie)
    {
        if (games.All(g => g.Note is null))
        {
            (player.CostDeDepart, player.RangDeDepartTier, player.RangDeDepartDivision) = (null, null, null);
            return CostInitial(player, player.RankTier, player.RankDivision);
        }

        if (player.CostDeDepart is null)
        {
            (player.RangDeDepartTier, player.RangDeDepartDivision) = (player.RankTier, player.RankDivision);
            // Avant l'ADR 0035, seul le cost de départ était gardé : on y retrouve le rang.
            if (player.CostARejouer && CostDeDepartEnregistre(historique) is { } enregistre)
            {
                if (ReglesDuCost.RangDuCostEnregistre(enregistre, player.RankTier, player.RankDivision,
                        player.PeakTier, player.PeakDivision, PeakRecent(player)) is not { } rang)
                    return (player.CostDeDepart = enregistre).Value;
                (player.RangDeDepartTier, player.RangDeDepartDivision) = rang;
            }
            player.CostDeDepart = CostInitial(player, player.RangDeDepartTier, player.RangDeDepartDivision);
        }
        else if (peakModifie && player.IsPlacement)
        {
            player.CostDeDepart = CostInitial(player, player.RangDeDepartTier, player.RangDeDepartDivision);
        }
        return player.CostDeDepart.Value;
    }

    private static decimal? CostDeDepartEnregistre(List<PlayerMonthlyCost> historique) =>
        historique.Any(m => m.GamesPlayed > 0)
            ? historique.Where(m => m.SourceDuCostDeDepart == SourceDuCostDeDepart.RangSoloQ).MinBy(m => m.Month)?.CostDeDepart
            : null;

    private decimal CostInitial(Player player, string? tier, int? division) =>
        ReglesDuCost.CostInitial(tier, division, player.PeakTier, player.PeakDivision, PeakRecent(player));

    private bool PeakRecent(Player player) => SaisonsDePeak.EstRecente(player.PeakSeason, _clock.GetUtcNow().Year);
}
