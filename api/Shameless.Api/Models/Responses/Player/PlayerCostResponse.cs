using Shameless.Application.Cost;
using Shameless.Application.Entities;
using Shameless.Application.Services;

namespace Shameless.Api.Models.Responses.Player;

/// <summary>Le cost d'un Joueur pour le mois en cours (ADR 0035), au centième.</summary>
/// <param name="CostDeDepart">Son cost au début du mois.</param>
/// <param name="GamesTerminees">Ses Games terminées du mois, notées ou non.</param>
/// <param name="Winrate">Pourcentage de victoires du mois (0 à 100, au dixième), null sans Game.</param>
/// <param name="NoteMoyenne">Moyenne de ses notes du mois (au dixième), null sans Game notée.</param>
/// <param name="GamesNotees">Ses Games notées au total, tous mois confondus : le placement finit à <c>GamesDePlacement</c>.</param>
public sealed record PlayerCostResponse(
    int PlayerId,
    string Name,
    DateOnly Mois,
    decimal Cost,
    string Tier,
    decimal CostDeDepart,
    SourceDuCostDeDepart SourceDuCostDeDepart,
    int GamesTerminees,
    int Victoires,
    decimal? Winrate,
    decimal? NoteMoyenne,
    int GamesNotees,
    int GamesDePlacement)
{
    public static PlayerCostResponse From(CostDuMois cost)
    {
        var mois = cost.Mois;
        return new PlayerCostResponse(
            cost.Player.Id, cost.Player.Prenom, DateOnly.FromDateTime(mois.Month), mois.FinalCost,
            ReglesDuCost.TierDuCost(mois.FinalCost), mois.CostDeDepart ?? mois.FinalCost,
            mois.SourceDuCostDeDepart ?? SourceDuCostDeDepart.MoisPrecedent, mois.GamesPlayed, mois.Wins,
            mois.GamesPlayed == 0 ? null : Math.Round(100m * mois.Wins / mois.GamesPlayed, 1, MidpointRounding.AwayFromZero),
            mois.NoteMoyenne, cost.GamesNotees, ReglesDuCost.GamesDePlacement);
    }
}

/// <summary>L'historique de cost d'un Joueur, du plus ancien mois au plus récent.</summary>
public sealed record PlayerCostHistoryResponse(int PlayerId, IReadOnlyList<CostMensuelHistorique> Mois);

/// <summary>
/// Le cost d'un mois conservé dans PlayerMonthlyCost : cost final (en cours pour le mois actuel),
/// cost de départ (null pour un mois repris de l'ancienne application) et Games terminées.
/// </summary>
public sealed record CostMensuelHistorique(
    DateOnly Mois,
    decimal Cost,
    decimal? CostDeDepart,
    int GamesTerminees,
    int Victoires,
    decimal? NoteMoyenne)
{
    public static CostMensuelHistorique From(PlayerMonthlyCost mois) =>
        new(DateOnly.FromDateTime(mois.Month), mois.FinalCost, mois.CostDeDepart, mois.GamesPlayed, mois.Wins, mois.NoteMoyenne);
}