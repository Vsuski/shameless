namespace Shameless.Application.Joueurs;

/// <summary>
/// Les saisons qu'on peut choisir pour un Peak : de S24 (2024) à la saison courante, qui suit l'année civile
/// (S26 en 2026). Seule la plage est contrôlée, jamais le rang lui-même.
/// </summary>
public static class SaisonsDePeak
{
    public const int AnneePremiereSaison = 2024;

    public static string Courante(int annee) => Libelle(annee);

    public static IReadOnlyList<string> Jusqua(int annee) =>
        Enumerable.Range(AnneePremiereSaison, Math.Max(0, annee - AnneePremiereSaison + 1)).Select(Libelle).ToList();

    public static bool EstValide(string? saison, int anneeCourante) =>
        saison is not null && Jusqua(anneeCourante).Contains(saison);

    /// <summary>Vrai pour la saison courante ou la précédente : le Peak compte alors dans le cost de départ d'un Joueur classé (ADR 0035).</summary>
    public static bool EstRecente(string? saison, int anneeCourante) =>
        saison is not null && (saison == Libelle(anneeCourante) || saison == Libelle(anneeCourante - 1));

    /// <summary>
    /// La saison d'un rang lu maintenant ; null jusqu'au 14 janvier : la saison de LoL change dans ces jours-là, pas le
    /// 1er, et un rang de S26 passerait pour S27.
    /// </summary>
    public static string? DuRangActuel(DateTimeOffset maintenant) =>
        maintenant is { Month: 1, Day: < 15 } ? null : Courante(maintenant.Year);

    private static string Libelle(int annee) => $"S{annee % 100:00}";
}
