namespace Shameless.Application.Cost;

/// <summary>
/// Les seuils, poids et bornes du cost mensuel : le seul endroit où ils sont fixés (ADR 0012).
/// </summary>
public static class ReglesDuCost
{
    /// <summary>Nombre de Games terminées dans le mois à partir duquel le cost évolue.</summary>
    public const int GamesMinimum = 5;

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
    /// Le cost de départ d'un Rang SoloQ, division comprise (1 = I ; absente : IV). Platinum et Emerald sont en B,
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
}
