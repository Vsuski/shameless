namespace Shameless.Application.Cost;

/// <summary>
/// Les seuils, poids et bornes du cost : le seul endroit où ils sont fixés (ADR 0012 et 0034).
/// </summary>
public static class ReglesDuCost
{
    /// <summary>Après le placement, nombre de Games terminées dans le mois à partir duquel le cost évolue.</summary>
    public const int GamesMinimum = 5;

    /// <summary>Nombre de Games terminées au total, dont une notée, qui finit le placement.</summary>
    public const int GamesDePlacement = 5;

    /// <summary>Variation maximale du cost sur tout le placement, atteinte à la cinquième Game.</summary>
    public const decimal VariationMaximaleDuPlacement = 2m;

    /// <summary>Part du Peak récent dans le cost de départ d'un Joueur classé ; le reste vient du rang actuel.</summary>
    public const decimal PoidsDuPeak = 0.3m;

    /// <summary>Ce que perd le cost du Peak quand le Joueur n'est pas classé.</summary>
    public const decimal DecoteDuPeakSansRang = 0.5m;

    /// <summary>Bornes de l'échelle du cost (tiers D à SS).</summary>
    public const decimal CostMinimum = 1m;
    public const decimal CostMaximum = 6m;

    /// <summary>
    /// Variation maximale du cost sur un mois, par rapport au cost de départ : atteinte avec une note
    /// moyenne de 100 et 100 % de victoires (ou 0 et 0 %).
    /// </summary>
    public const decimal VariationMaximale = 1m;

    /// <summary>Part de la performance individuelle dans la variation : plus que les résultats.</summary>
    public const decimal PoidsPerformance = 0.7m;

    /// <summary>Part des résultats du mois (winrate) dans la variation.</summary>
    public const decimal PoidsResultats = 0.3m;

    /// <summary>La note d'une game « moyenne pour le rôle » (ADR 0011) : ni bonus ni malus.</summary>
    public const decimal NoteNeutre = 50m;

    /// <summary>Le winrate qui ne fait ni monter ni descendre le cost.</summary>
    public const decimal WinrateNeutre = 0.5m;

    private static readonly string[] Tiers = ["D", "C", "B", "A", "S", "SS"];

    /// <summary>Le tier (D à SS) d'un cost, arrondi à l'unité comme le front : 2,5 → B.</summary>
    public static string TierDuCost(decimal cost) =>
        Tiers[(int)Math.Clamp(Math.Round(cost, MidpointRounding.AwayFromZero), CostMinimum, CostMaximum) - 1];

    /// <summary>
    /// Le cost d'un Rang SoloQ (ou d'un Peak), division comprise (1 = I ; absente : IV). Platinum et Emerald sont en B,
    /// Diamond seul en A. Non classé : 1. Affiché aussi dans le tutoriel du site.
    /// </summary>
    public static decimal CostDuRang(string? tier, int? division)
    {
        var divisionsAuDessusDeIV = 4 - Math.Clamp(division ?? 4, 1, 4);
        return tier?.ToUpperInvariant() switch
        {
            "BRONZE" => 1.1m + 0.1m * divisionsAuDessusDeIV,
            "SILVER" => 1.5m + 0.1m * divisionsAuDessusDeIV,
            "GOLD" => 2.0m + 0.1m * divisionsAuDessusDeIV,
            "PLATINUM" => 2.5m + 0.1m * divisionsAuDessusDeIV,
            "EMERALD" => 3.0m + 0.1m * divisionsAuDessusDeIV,
            "DIAMOND" => 3.6m + 0.2m * divisionsAuDessusDeIV,
            "MASTER" => 4.8m,
            "GRANDMASTER" => 5.5m,
            "CHALLENGER" => CostMaximum,
            _ => CostMinimum
        };
    }

    /// <summary>
    /// Le cost de départ d'un Joueur sans historique (ADR 0034) : son Rang SoloQ, relevé par son Peak. Un Peak de la
    /// saison courante ou précédente compte pour 30 % ; plus ancien, il ne compte que si le Joueur n'est pas classé.
    /// Le Peak ne fait jamais baisser le cost.
    /// </summary>
    public static decimal CostInitial(string? tier, int? division, string? peakTier, int? peakDivision, bool peakRecent)
    {
        var rang = CostDuRang(tier, division);
        if (!EstClasse(peakTier)) return rang;

        var peak = CostDuRang(peakTier, peakDivision);
        var avecPeak = !EstClasse(tier) ? peak - DecoteDuPeakSansRang
            : peakRecent ? (1 - PoidsDuPeak) * rang + PoidsDuPeak * peak
            : rang;
        return Math.Max(rang, Borner(avecPeak));
    }

    /// <summary>Un cost au dixième, entre 1 et 6.</summary>
    public static decimal Borner(decimal cost) =>
        Math.Clamp(Math.Round(cost, 1, MidpointRounding.AwayFromZero), CostMinimum, CostMaximum);

    private static bool EstClasse(string? tier) => tier?.ToUpperInvariant() is
        "IRON" or "BRONZE" or "SILVER" or "GOLD" or "PLATINUM" or "EMERALD" or "DIAMOND" or "MASTER" or "GRANDMASTER" or "CHALLENGER";
}
