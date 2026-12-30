namespace Shameless.Application.Cost;

/// <summary>
/// Les seuils, poids et bornes du cost : le seul endroit où ils sont fixés (ADR 0035).
/// </summary>
public static class ReglesDuCost
{
    /// <summary>Bornes de l'échelle du cost (tiers D à SS).</summary>
    public const decimal CostMinimum = 1m;
    public const decimal CostMaximum = 6m;

    /// <summary>Nombre de Games notées qui finit le placement.</summary>
    public const int GamesDePlacement = 5;

    /// <summary>Part du Peak récent dans le cost de départ d'un Joueur classé ; le reste vient du rang.</summary>
    public const decimal PoidsDuPeak = 0.3m;

    /// <summary>Ce que perd le cost du Peak quand le Joueur n'est pas classé.</summary>
    public const decimal DecoteDuPeakSansRang = 0.5m;

    /// <summary>Le gain maximal d'une Game (hors bonus de série) d'un Joueur qui en a déjà beaucoup.</summary>
    public const decimal AmplitudeStable = 0.05m;

    /// <summary>Ce qui s'y ajoute à la première Game notée, et s'efface ensuite.</summary>
    public const decimal AmplitudeDesDebuts = 0.35m;

    /// <summary>Nombre de Games notées en plus qui divise <see cref="AmplitudeDesDebuts"/> par e.</summary>
    public const double GamesDeStabilisation = 4;

    /// <summary>Part de la note de performance dans le gain : plus que le résultat.</summary>
    public const decimal PoidsPerformance = 0.7m;

    /// <summary>Part du résultat (victoire ou défaite) dans le gain.</summary>
    public const decimal PoidsResultat = 0.3m;

    /// <summary>La note attendue d'un Joueur au cost <see cref="CostDeReference"/> (« moyenne pour le rôle », ADR 0011).</summary>
    public const decimal NoteDeReference = 50m;
    public const decimal CostDeReference = 3m;

    /// <summary>Points de note attendus en plus par point de cost au-dessus de la référence (en moins au-dessous).</summary>
    public const decimal NoteParPointDeCost = 5m;

    /// <summary>L'écart entre la note et la note attendue qui donne tout le gain de performance.</summary>
    public const decimal EcartDeNoteMaximal = 50m;

    /// <summary>Le bonus d'une série de victoires ou de défaites : à partir de la troisième, puis de la quatrième d'affilée.</summary>
    public const int SerieBonus = 3;
    public const decimal MultiplicateurDeSerie = 1.25m;
    public const int SerieBonusMaximal = 4;
    public const decimal MultiplicateurDeSerieMaximal = 1.5m;

    private static readonly string[] Tiers = ["D", "C", "B", "A", "S", "SS"];

    /// <summary>
    /// Le tier (D à SS) d'un cost, arrondi au dixième, puis à l'unité, comme le front : un tier commence à x,45, donc 2,45
    /// vaut B.
    /// </summary>
    public static string TierDuCost(decimal cost) =>
        Tiers[(int)Math.Clamp(Math.Round(AuDixieme(cost), MidpointRounding.AwayFromZero), CostMinimum, CostMaximum) - 1];

    /// <summary>Un cost au dixième, pour trouver son tier ; il est stocké et affiché au centième.</summary>
    public static decimal AuDixieme(decimal cost) => Math.Round(cost, 1, MidpointRounding.AwayFromZero);

    /// <summary>K : le gain maximal de la n-ième Game notée du Joueur, 0,40 à la première, puis de plus en plus près de 0,05.</summary>
    public static decimal Amplitude(int numero) =>
        AmplitudeStable + AmplitudeDesDebuts * (decimal)Math.Exp(-(numero - 1) / GamesDeStabilisation);

    /// <summary>La note qui ne fait ni monter ni descendre un Joueur à ce cost : 50 à 3, 60 à 5.</summary>
    public static decimal NoteAttendue(decimal cost) => NoteDeReference + NoteParPointDeCost * (cost - CostDeReference);

    /// <summary>Le gain d'une Game notée, avant bonus de série, bornes et arrondi.</summary>
    public static decimal Gain(int numero, decimal costAvant, int note, bool gagnee) =>
        Amplitude(numero) * (
            PoidsPerformance * Math.Clamp((note - NoteAttendue(costAvant)) / EcartDeNoteMaximal, -1m, 1m)
            + (gagnee ? PoidsResultat : -PoidsResultat));

    /// <summary>
    /// Ce qui multiplie un gain à la n-ième victoire (ou défaite) d'affilée. Un gain contraire à la série, comme des
    /// points perdus malgré une victoire, n'est pas multiplié.
    /// </summary>
    public static decimal Multiplicateur(int serie, bool gagnee, decimal gain) =>
        gagnee ? (gain > 0 ? DeLaSerie(serie) : 1m) : (gain < 0 ? DeLaSerie(serie) : 1m);

    private static decimal DeLaSerie(int serie) =>
        serie >= SerieBonusMaximal ? MultiplicateurDeSerieMaximal : serie >= SerieBonus ? MultiplicateurDeSerie : 1m;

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
    /// Le cost de départ d'un Joueur sans historique (ADR 0035) : son Rang SoloQ, relevé par son Peak. Un Peak de la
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

    private static readonly (string? Tier, int? Division)[] Rangs =
    [
        (null, null),
        .. new[] { "IRON", "BRONZE", "SILVER", "GOLD", "PLATINUM", "EMERALD", "DIAMOND" }
            .SelectMany(t => new[] { 4, 3, 2, 1 }.Select(d => ((string?)t, (int?)d))),
        ("MASTER", null), ("GRANDMASTER", null), ("CHALLENGER", null)
    ];

    /// <summary>
    /// Le rang d'où vient un cost de départ enregistré au dixième avant l'ADR 0035, qui ne gardait pas le rang : le rang
    /// actuel s'il le redonne, sinon le premier qui le redonne, avec le Peak ou sans (il a pu être déclaré après). Null si
    /// aucun ne convient.
    /// </summary>
    public static (string? Tier, int? Division)? RangDuCostEnregistre(
        decimal cost, string? tier, int? division, string? peakTier, int? peakDivision, bool peakRecent)
    {
        bool AvecPeak((string? Tier, int? Division) r) =>
            AuDixieme(CostInitial(r.Tier, r.Division, peakTier, peakDivision, peakRecent)) == cost;
        bool SansPeak((string? Tier, int? Division) r) => CostDuRang(r.Tier, r.Division) == cost;

        if (AvecPeak((tier, division)) || SansPeak((tier, division))) return (tier, division);
        foreach (var r in Rangs.Where(AvecPeak)) return r;
        foreach (var r in Rangs.Where(SansPeak)) return r;
        return null;
    }

    /// <summary>Un cost au centième, entre 1 et 6.</summary>
    public static decimal Borner(decimal cost) =>
        Math.Clamp(Math.Round(cost, 2, MidpointRounding.AwayFromZero), CostMinimum, CostMaximum);

    private static bool EstClasse(string? tier) => tier?.ToUpperInvariant() is
        "IRON" or "BRONZE" or "SILVER" or "GOLD" or "PLATINUM" or "EMERALD" or "DIAMOND" or "MASTER" or "GRANDMASTER" or "CHALLENGER";
}
