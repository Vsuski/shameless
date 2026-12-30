namespace Shameless.Application.Cost;

/// <summary>Une Game terminée du mois pour un Joueur : son résultat et sa note de performance (null sans stats).</summary>
public sealed record GameDuMois(bool Gagnee, int? Note);

/// <summary>D'où vient le cost de départ d'un mois.</summary>
public enum SourceDuCostDeDepart
{
    /// <summary>Le cost final du dernier mois conservé dans l'historique.</summary>
    MoisPrecedent,

    /// <summary>Pas d'historique de cost : le Rang SoloQ, relevé par le Peak, sert d'indicateur initial (ADR 0034).</summary>
    RangSoloQ,

    /// <summary>Le cost fixé par un admin pour ce mois.</summary>
    FixeParAdmin
}

/// <summary>Le cost d'un Joueur au début d'un mois, et sa provenance.</summary>
public sealed record CostDeDepart(decimal Cost, SourceDuCostDeDepart Source)
{
    public static CostDeDepart DuMoisPrecedent(decimal costFinal) => new(costFinal, SourceDuCostDeDepart.MoisPrecedent);

    public static CostDeDepart FixeParAdmin(decimal cost) => new(cost, SourceDuCostDeDepart.FixeParAdmin);

    /// <summary>Le cost de départ d'un Joueur sans historique (<see cref="ReglesDuCost.CostInitial"/>).</summary>
    public static CostDeDepart SansHistorique(decimal costInitial) => new(costInitial, SourceDuCostDeDepart.RangSoloQ);
}

/// <summary>Ce que des Games font gagner ou perdre au cost, avant arrondi.</summary>
internal readonly record struct Variation(decimal Performance, decimal Resultats)
{
    public decimal Total => Performance + Resultats;

    /// <summary>En placement : dès la première Game notée, avec une amplitude qui grandit jusqu'à la cinquième Game.</summary>
    public static Variation DuPlacement(IReadOnlyCollection<GameDuMois> games) =>
        De(games, ReglesDuCost.VariationMaximaleDuPlacement
            * Math.Min(games.Count, ReglesDuCost.GamesDePlacement) / ReglesDuCost.GamesDePlacement);

    /// <summary>Après le placement : à partir de cinq Games dans le mois.</summary>
    public static Variation DuMois(IReadOnlyCollection<GameDuMois> games) =>
        games.Count >= ReglesDuCost.GamesMinimum ? De(games, ReglesDuCost.VariationMaximale) : default;

    /// <summary>70 % note moyenne, 30 % winrate. Sans aucune note, le winrate seul ne fait pas évoluer le cost (ADR 0012).</summary>
    private static Variation De(IReadOnlyCollection<GameDuMois> games, decimal amplitude)
    {
        if (games.Average(g => (decimal?)g.Note) is not { } note) return default;
        var winrate = (decimal)games.Count(g => g.Gagnee) / games.Count;
        return new(
            amplitude * ReglesDuCost.PoidsPerformance * Ecart(note, ReglesDuCost.NoteNeutre),
            amplitude * ReglesDuCost.PoidsResultats * Ecart(winrate, ReglesDuCost.WinrateNeutre));
    }

    /// <summary>L'écart à la neutralité, entre −1 et 1.</summary>
    private static decimal Ecart(decimal valeur, decimal neutre) => Math.Clamp((valeur - neutre) / neutre, -1m, 1m);
}

/// <summary>
/// Le cost d'un Joueur pour un mois (ADR 0012), calculé depuis son cost de départ et ses Games
/// terminées du mois, avec le détail du calcul.
/// </summary>
/// <param name="Cost">Le cost du mois, de 1 à 6 au dixième.</param>
/// <param name="Evolue">
/// Vrai si les Games du mois comptent dans le cost : dès la première notée en placement, ensuite à partir de
/// <see cref="ReglesDuCost.GamesMinimum"/> Games terminées dont au moins une notée.
/// </param>
/// <param name="Winrate">Pourcentage de victoires (0 à 100, au dixième), null sans Game.</param>
/// <param name="NoteMoyenne">Moyenne des notes de performance (au dixième), null sans Game notée.</param>
/// <param name="GamesNotees">Nombre de Games ayant une note de performance.</param>
/// <param name="AjustementPerformance">Part de la variation due à la note moyenne (au centième).</param>
/// <param name="AjustementResultats">Part de la variation due au winrate (au centième).</param>
public sealed record CostMensuel(
    decimal Cost,
    CostDeDepart Depart,
    int GamesTerminees,
    int Victoires,
    decimal? Winrate,
    int GamesNotees,
    decimal? NoteMoyenne,
    bool Evolue,
    decimal AjustementPerformance,
    decimal AjustementResultats)
{
    /// <summary>Le cost d'un mois joué après le placement : ±1 au plus, à partir de cinq Games.</summary>
    public static CostMensuel Calculer(CostDeDepart depart, IReadOnlyCollection<GameDuMois> games)
    {
        var variation = Variation.DuMois(games);
        return Assembler(depart, games, ReglesDuCost.Borner(depart.Cost + variation.Total), variation, Compte(games));
    }

    /// <summary>
    /// Le cost d'un mois joué en placement, en tout ou partie (ADR 0034). Le placement se calcule d'un bloc depuis son
    /// cost de base ; le cost obtenu sert ensuite de base à la règle mensuelle, sur les seules Games jouées après.
    /// </summary>
    /// <param name="depart">Le cost au début du mois.</param>
    /// <param name="costDeBase">Le cost d'où part le placement.</param>
    /// <param name="avant">Les Games de placement des mois précédents.</param>
    /// <param name="placement">Les Games de placement du mois.</param>
    /// <param name="apres">Les Games du mois jouées une fois le placement fini.</param>
    public static CostMensuel CalculerEnPlacement(
        CostDeDepart depart, decimal costDeBase, IReadOnlyCollection<GameDuMois> avant,
        IReadOnlyCollection<GameDuMois> placement, IReadOnlyCollection<GameDuMois> apres)
    {
        List<GameDuMois> toutes = [.. avant, .. placement];
        var dejaComptee = Variation.DuPlacement(avant);
        var duPlacement = Variation.DuPlacement(toutes);
        var duMois = Variation.DuMois(apres);
        var cost = ReglesDuCost.Borner(ReglesDuCost.Borner(costDeBase + duPlacement.Total) + duMois.Total);

        return Assembler(depart, [.. placement, .. apres], cost,
            new Variation(
                duPlacement.Performance - dejaComptee.Performance + duMois.Performance,
                duPlacement.Resultats - dejaComptee.Resultats + duMois.Resultats),
            (placement.Count > 0 && toutes.Any(g => g.Note is not null)) || Compte(apres));
    }

    private static bool Compte(IReadOnlyCollection<GameDuMois> games) =>
        games.Count >= ReglesDuCost.GamesMinimum && games.Any(g => g.Note is not null);

    private static CostMensuel Assembler(
        CostDeDepart depart, IReadOnlyCollection<GameDuMois> games, decimal cost, Variation variation, bool evolue)
    {
        var victoires = games.Count(g => g.Gagnee);
        var noteMoyenne = games.Average(g => (decimal?)g.Note);
        return new CostMensuel(
            cost, depart, games.Count, victoires,
            games.Count == 0 ? null : Arrondi(100m * victoires / games.Count, 1),
            games.Count(g => g.Note is not null),
            noteMoyenne is null ? null : Arrondi(noteMoyenne.Value, 1),
            evolue, Arrondi(variation.Performance, 2), Arrondi(variation.Resultats, 2));
    }

    private static decimal Arrondi(decimal valeur, int decimales) =>
        Math.Round(valeur, decimales, MidpointRounding.AwayFromZero);
}
