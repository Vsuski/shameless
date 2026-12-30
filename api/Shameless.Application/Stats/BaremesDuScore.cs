using Shameless.Application.Picker;

namespace Shameless.Application.Stats;

/// <summary>Les cinq catégories du score façon DPM (ADR 0031), chacune avec sa lettre.</summary>
public enum CategorieDuScore
{
    /// <summary>Kills, morts, assists, CS, or, dégâts et vision par minute, premier sang.</summary>
    Global,

    /// <summary>Les écarts avec l'adversaire direct : XP, or, vision et CS ; absente sans adversaire.</summary>
    VsAdversaire,

    /// <summary>Dragons, barons, hérauts et larves de l'Équipe, dégâts aux objectifs et vols.</summary>
    Objectifs,

    /// <summary>Participation aux kills, parts des dégâts subis et infligés de l'Équipe.</summary>
    Equipe,

    /// <summary>Les stats propres au rôle joué ; absente si le rôle est inconnu.</summary>
    Role
}

/// <summary>Une stat notée par le score façon DPM. Chacune appartient à une seule catégorie.</summary>
public enum StatDuScore
{
    Kills,

    /// <summary>Les morts : seule stat qui retire des points.</summary>
    Morts,

    Assists,
    CsParMinute,
    OrParMinute,
    DegatsParMinute,
    VisionParMinute,

    /// <summary>Premier sang : valeur 1 ou 0, bonus.</summary>
    PremierSang,

    /// <summary>XP du Joueur moins celle de son adversaire direct.</summary>
    EcartDXp,

    /// <summary>Or gagné moins celui de l'adversaire.</summary>
    EcartDOr,

    /// <summary>Score de vision moins celui de l'adversaire.</summary>
    EcartDeVision,

    /// <summary>CS en fin de game moins celui de l'adversaire (pas l'écart maximal : la chronologie n'est pas lue).</summary>
    EcartDeCs,

    /// <summary>Dragons pris par l'Équipe.</summary>
    Dragons,

    /// <summary>Barons pris par l'Équipe.</summary>
    Barons,

    /// <summary>Hérauts pris par l'Équipe.</summary>
    Herauts,

    /// <summary>Larves du Néant prises par l'Équipe.</summary>
    Larves,

    DegatsAuxObjectifsParMinute,

    /// <summary>Monstres épiques volés par le Joueur : bonus.</summary>
    ObjectifsVoles,

    /// <summary>(kills + assists) / kills de l'Équipe, entre 0 et 1.</summary>
    ParticipationAuxKills,

    /// <summary>Part des dégâts subis par l'Équipe, entre 0 et 1.</summary>
    PartDesDegatsSubis,

    /// <summary>Part des dégâts aux champions de l'Équipe, entre 0 et 1.</summary>
    PartDesDegatsInfliges,

    /// <summary>Tourelles détruites par le Joueur.</summary>
    Tourelles,

    DegatsSubisParMinute,

    /// <summary>Niveau atteint.</summary>
    Niveau,

    /// <summary>Plus longue série de kills sans mourir.</summary>
    PlusGrandeSerie,

    /// <summary>Dragons achevés par le Joueur.</summary>
    DragonsTues,

    /// <summary>Barons achevés par le Joueur.</summary>
    BaronsTues,

    /// <summary>Monstres neutres tués par minute.</summary>
    MonstresParMinute,

    BalisesPoseesParMinute,
    BalisesDetruitesParMinute,

    /// <summary>Balises de contrôle achetées.</summary>
    BalisesDeControle,

    /// <summary>(Soins + boucliers posés sur les alliés) par minute.</summary>
    SoinsEtBoucliersParMinute,

    /// <summary>Secondes de contrôle infligé par minute.</summary>
    ControleParMinute
}

/// <summary>
/// Une ligne du barème d'un rôle. <paramref name="Points"/> : ce que rapporte la stat à l'Excellent de son
/// <paramref name="Echelle"/> (la moitié à Moyen, rien à Faible) ; négatif pour les morts, qui retirent jusqu'à
/// ce montant. Sans échelle, c'est un bonus : <paramref name="Points"/> par unité, au plus
/// <see cref="BaremesDuScore.PlafondDuBonus"/> unités.
/// </summary>
internal sealed record LigneDeBareme(StatDuScore Stat, double Points, ReferenceDeCritere? Echelle)
{
    public CategorieDuScore Categorie => BaremesDuScore.CategorieDe(Stat);
}

/// <summary>
/// Les barèmes du score façon DPM, par rôle (ADR 0031) : le seul endroit où ils sont fixés. Un rôle complet a
/// 110 points à gagner et 10 à perdre (les morts) : à Moyen partout, 55 − 5 = 50, la note neutre du cost.
/// </summary>
/// <remarks>
/// Les échelles des stats déjà notées par l'ADR 0011 (CS, or, dégâts, vision et dégâts aux objectifs par minute,
/// participation aux kills, part des dégâts) reprennent <see cref="ReferencesDeNote"/>, celles des soins et du
/// contrôle <see cref="ReferencesDImpact"/>. Toutes les autres sont des ordres de grandeur choisis à la main,
/// à calibrer comme le reste (outil <c>tools/note-calage</c>).
/// </remarks>
internal static class BaremesDuScore
{
    public const int PlafondDuBonus = 2;

    private static LigneDeBareme L(StatDuScore stat, double points, double faible, double moyen, double excellent) =>
        new(stat, points, new ReferenceDeCritere(faible, moyen, excellent));

    private static LigneDeBareme L(StatDuScore stat, double points, ReferenceDeCritere echelle) => new(stat, points, echelle);

    private static LigneDeBareme Bonus(StatDuScore stat, double points) => new(stat, points, null);

    public static CategorieDuScore CategorieDe(StatDuScore stat) => stat switch
    {
        <= StatDuScore.PremierSang => CategorieDuScore.Global,
        <= StatDuScore.EcartDeCs => CategorieDuScore.VsAdversaire,
        <= StatDuScore.ObjectifsVoles => CategorieDuScore.Objectifs,
        <= StatDuScore.PartDesDegatsInfliges => CategorieDuScore.Equipe,
        _ => CategorieDuScore.Role
    };

    /// <summary>Points de chaque catégorie, dans l'ordre de leurs lignes : (Global, Vs adversaire, Objectifs, Équipe).</summary>
    private sealed record Repartition(
        double Kills, double Assists, double Cs, double Or, double Degats, double Vision,
        double XpVs, double OrVs, double VisionVs, double CsVs,
        double Dragons, double Barons, double Herauts, double Larves, double DegatsObjectifs,
        double Kp, double Subis, double Infliges);

    private static readonly Repartition ParDefaut = new(8, 5, 7, 8, 8, 4, 6, 6, 3, 5, 4, 3, 2, 2, 4, 8, 4, 8);

    // La jungle pèse les objectifs deux fois plus (30 points au lieu de 15).
    private static readonly Repartition DeLaJungle = new(7, 6, 5, 7, 5, 5, 5, 5, 3, 2, 8, 6, 4, 4, 8, 8, 3, 4);

    private static readonly Repartition DuSupport = new(3, 10, 0, 5, 5, 12, 6, 5, 7, 2, 4, 3, 2, 2, 4, 10, 4, 6);

    private static List<LigneDeBareme> Commun(
        Role? role, Repartition p, (double F, double M, double E) kills, (double F, double M, double E) morts,
        (double F, double M, double E) assists, (double F, double M, double E) subis)
    {
        var r = ReferencesDeNote.Pour(role).Criteres;
        var lignes = new List<LigneDeBareme>
        {
            L(StatDuScore.Kills, p.Kills, kills.F, kills.M, kills.E),
            L(StatDuScore.Morts, -10, morts.F, morts.M, morts.E),
            L(StatDuScore.Assists, p.Assists, assists.F, assists.M, assists.E),
        };
        if (p.Cs > 0) lignes.Add(L(StatDuScore.CsParMinute, p.Cs, r[CritereDeNote.CsParMinute]));
        lignes.AddRange(
        [
            L(StatDuScore.OrParMinute, p.Or, r[CritereDeNote.OrParMinute]),
            L(StatDuScore.DegatsParMinute, p.Degats, r[CritereDeNote.DegatsParMinute]),
            L(StatDuScore.VisionParMinute, p.Vision, r[CritereDeNote.VisionParMinute]),
            Bonus(StatDuScore.PremierSang, 3),
            L(StatDuScore.EcartDXp, p.XpVs, -2500, 0, 2500),
            L(StatDuScore.EcartDOr, p.OrVs, -3000, 0, 3000),
            L(StatDuScore.EcartDeVision, p.VisionVs, -25, 0, 25),
            L(StatDuScore.EcartDeCs, p.CsVs, -60, 0, 60),
            L(StatDuScore.Dragons, p.Dragons, 0, 2, 4),
            L(StatDuScore.Barons, p.Barons, 0, 0.5, 1.5),
            L(StatDuScore.Herauts, p.Herauts, 0, 0.5, 1),
            L(StatDuScore.Larves, p.Larves, 0, 1.5, 3),
            L(StatDuScore.DegatsAuxObjectifsParMinute, p.DegatsObjectifs, r[CritereDeNote.ObjectifsParMinute]),
            Bonus(StatDuScore.ObjectifsVoles, 3),
            L(StatDuScore.ParticipationAuxKills, p.Kp, r[CritereDeNote.ParticipationAuxKills]),
            L(StatDuScore.PartDesDegatsSubis, p.Subis, subis.F, subis.M, subis.E),
            L(StatDuScore.PartDesDegatsInfliges, p.Infliges, r[CritereDeNote.PartDesDegats]),
        ]);
        return lignes;
    }

    private static readonly IReadOnlyList<LigneDeBareme> Top =
    [
        .. Commun(Role.Top, ParDefaut, kills: (1, 4, 8), morts: (9, 5, 2), assists: (2, 6, 11), subis: (0.19, 0.25, 0.31)),
        L(StatDuScore.Tourelles, 6, 0, 1, 3),
        L(StatDuScore.DegatsSubisParMinute, 5, 600, 900, 1300),
        L(StatDuScore.Niveau, 4, 13, 15, 17),
    ];

    private static readonly IReadOnlyList<LigneDeBareme> Jungle =
    [
        .. Commun(Role.Jungle, DeLaJungle, kills: (1, 5, 9), morts: (9, 5, 2), assists: (4, 9, 15), subis: (0.17, 0.23, 0.29)),
        L(StatDuScore.DragonsTues, 6, 0, 2, 4),
        L(StatDuScore.BaronsTues, 4, 0, 0.6, 1.2),
        L(StatDuScore.MonstresParMinute, 5, 3.5, 5, 6.5),
    ];

    private static readonly IReadOnlyList<LigneDeBareme> Mid =
    [
        .. Commun(Role.Mid, ParDefaut, kills: (2, 6, 10), morts: (9, 5, 2), assists: (3, 7, 12), subis: (0.12, 0.18, 0.24)),
        L(StatDuScore.Tourelles, 5, 0, 1, 2.5),
        L(StatDuScore.Niveau, 5, 13, 15.5, 17.5),
        L(StatDuScore.PlusGrandeSerie, 5, 0, 3, 7),
    ];

    private static readonly IReadOnlyList<LigneDeBareme> Adc =
    [
        .. Commun(Role.Adc, ParDefaut, kills: (2, 7, 11), morts: (9, 5, 2), assists: (3, 7, 12), subis: (0.09, 0.15, 0.21)),
        L(StatDuScore.Tourelles, 6, 0, 1.5, 3.5),
        L(StatDuScore.Niveau, 4, 12.5, 15, 17),
        L(StatDuScore.PlusGrandeSerie, 5, 0, 3, 7),
    ];

    private static readonly IReadOnlyList<LigneDeBareme> Support =
    [
        .. Commun(Role.Support, DuSupport, kills: (0, 1.5, 4), morts: (10, 6, 3), assists: (6, 12, 19), subis: (0.11, 0.17, 0.23)),
        L(StatDuScore.BalisesPoseesParMinute, 5, 0.6, 1.1, 1.6),
        L(StatDuScore.BalisesDetruitesParMinute, 4, 0.1, 0.3, 0.5),
        L(StatDuScore.BalisesDeControle, 4, 1, 4, 8),
        L(StatDuScore.SoinsEtBoucliersParMinute, 4, ReferencesDImpact.Pour(Role.Support)[MesureDAxe.SoinsEtBouclierParMinute]),
        L(StatDuScore.ControleParMinute, 3, ReferencesDImpact.Pour(Role.Support)[MesureDAxe.ControleParMinute]),
    ];

    /// <summary>Rôle inconnu : le barème du mid, sans onglet de rôle.</summary>
    private static readonly IReadOnlyList<LigneDeBareme> Polyvalent = Mid.Where(l => l.Categorie != CategorieDuScore.Role).ToList();

    /// <summary>Le barème d'un rôle (null = rôle inconnu), dans l'ordre des catégories puis des lignes.</summary>
    public static IReadOnlyList<LigneDeBareme> Pour(Role? role) => role switch
    {
        Role.Top => Top,
        Role.Jungle => Jungle,
        Role.Mid => Mid,
        Role.Adc => Adc,
        Role.Support => Support,
        _ => Polyvalent
    };
}
