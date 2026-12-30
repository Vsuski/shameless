namespace Shameless.Application.Joueurs;

/// <summary>Le meilleur Rang SoloQ d'une saison (« S26 ») ; pas de division à partir de Master.</summary>
public sealed record PeakDeSaison(string Saison, string Tier, int? Division, int Lp)
{
    private static readonly string[] Tiers =
        ["IRON", "BRONZE", "SILVER", "GOLD", "PLATINUM", "EMERALD", "DIAMOND", "MASTER", "GRANDMASTER", "CHALLENGER"];

    /// <summary>Un rang lu ou enregistré ; null s'il manque ou n'est pas un rang (« UNRANKED »).</summary>
    public static PeakDeSaison? Lire(string? saison, string? tier, int? division, int? lp)
    {
        var connu = tier?.ToUpperInvariant();
        if (saison is null || connu is null || !Tiers.Contains(connu)) return null;
        var sansDivision = connu is "MASTER" or "GRANDMASTER" or "CHALLENGER";
        return new(saison, connu, sansDivision ? null : Math.Clamp(division ?? 4, 1, 4), lp ?? 0);
    }

    /// <summary>Vrai si ce rang est plus haut : tier, puis division, puis LP. La saison ne compte pas.</summary>
    public bool DepasseLe(PeakDeSaison autre) => Ordre.CompareTo(autre.Ordre) > 0;

    private (int, int, int) Ordre => (Array.IndexOf(Tiers, Tier), -(Division ?? 0), Lp);
}
