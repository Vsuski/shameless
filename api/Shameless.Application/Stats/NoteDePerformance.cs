using Shameless.Application.Picker;

namespace Shameless.Application.Stats;

/// <summary>Une stat notée : sa valeur dans la game et les points qu'elle rapporte (négatifs pour les morts).</summary>
/// <param name="Valeur">La valeur mesurée (ex. 7,2 CS/min, un écart d'or, 1 ou 0 pour le premier sang), arrondie à 2 décimales.</param>
/// <param name="Points">Ses points dans la note, à une décimale.</param>
public sealed record LigneDuScore(StatDuScore Stat, double Valeur, double Points);

/// <summary>Une catégorie du score : la somme des points de ses lignes, sa lettre et ses lignes.</summary>
/// <param name="Lettre">Sa place entre le pire et le meilleur possibles sur les lignes mesurées (S+ ≥ 90 %, S ≥ 80, A ≥ 70, B ≥ 55, C ≥ 40, sinon D).</param>
public sealed record ScoreDeCategorie(CategorieDuScore Categorie, double Points, LettreDImpact Lettre, IReadOnlyList<LigneDuScore> Lignes);

/// <summary>L'adversaire direct : le seul joueur de l'autre Équipe au même rôle, et son champion.</summary>
public sealed record AdversaireDirect(int PlayerId, string? ChampionId);

/// <summary>
/// La note Shameless de performance d'un Joueur pour une Game, façon DPM (ADR 0031) : la somme des points de ses
/// stats, rangées en cinq catégories, chacune avec sa lettre. Bornée de 0 à 100 même si la somme en sort, 50 pour
/// une game moyenne du rôle. Une stat absente est omise et les points des autres sont remis à l'échelle.
/// </summary>
/// <param name="Note">La note totale arrondie, celle du cost et des classements.</param>
/// <param name="Role">Le rôle selon lequel le Joueur est noté, null si inconnu (barème du mid, sans onglet de rôle).</param>
/// <param name="SourceDuRole">D'où vient ce rôle.</param>
/// <param name="Categories">Les catégories mesurées, dans l'ordre de <see cref="CategorieDuScore"/> ; vide pour une note corrigée sans stats.</param>
/// <param name="Adversaire">L'adversaire direct, null sans adversaire unique du même rôle.</param>
/// <param name="NoteOrigine">La note calculée sur les stats d'origine du Companion, avant toute correction ; null si rien n'est mesurable.</param>
public sealed record NoteDePerformance(
    int Note, Role? Role, SourceDuRole SourceDuRole, IReadOnlyList<ScoreDeCategorie> Categories,
    AdversaireDirect? Adversaire = null, int? NoteOrigine = null)
{
    /// <summary>
    /// La note d'un Joueur à partir de ses stats, de son rôle, des totaux et objectifs de son Équipe, de la durée de
    /// la game et des stats de son adversaire direct ; null si aucune stat notée n'est mesurable (le premier sang ou
    /// un vol seuls ne font pas une note).
    /// </summary>
    public static NoteDePerformance? Calculer(
        StatsDuParticipant stats, RoleJoue role, NotesDeLaGame.TotauxDEquipe equipe, int? dureeSecondes,
        ObjectifsDEquipe? objectifs = null, StatsDuParticipant? adversaire = null)
    {
        var mesures = MesurerLeScore(stats, equipe, dureeSecondes, objectifs, adversaire);
        var lignes = BaremesDuScore.Pour(role.Role).Where(l => mesures.ContainsKey(l.Stat)).ToList();
        var aGagner = lignes.Where(l => l.Echelle is not null && l.Points > 0).Sum(l => l.Points);
        if (aGagner == 0) return null;
        // Les stats absentes sont omises : celles qui restent se partagent 100 points de plus que ce que les morts retirent.
        var echelle = (100 - lignes.Where(l => l.Points < 0).Sum(l => l.Points)) / aGagner;

        var categories = lignes.GroupBy(l => l.Categorie).Select(groupe =>
        {
            var notees = groupe.Select(l => (Ligne: l, Points: Points(l, mesures[l.Stat], echelle))).ToList();
            double total = notees.Sum(n => n.Points);
            double pire = notees.Where(n => n.Ligne.Points < 0 && n.Ligne.Echelle is not null).Sum(n => n.Ligne.Points);
            double meilleur = notees.Where(n => n.Ligne.Points > 0 && n.Ligne.Echelle is not null).Sum(n => n.Ligne.Points * echelle);
            var part = meilleur > pire ? Math.Clamp(100 * (total - pire) / (meilleur - pire), 0, 100) : total > 0 ? 100 : 0;
            return (Total: total, Categorie: new ScoreDeCategorie(
                groupe.Key, Math.Round(total, 1), ImpactDuJoueur.Lettre(Arrondi(part)),
                notees.Select(n => new LigneDuScore(n.Ligne.Stat, Math.Round(mesures[n.Ligne.Stat], 2), Math.Round(n.Points, 1))).ToList()));
        }).ToList();

        return new NoteDePerformance(Math.Clamp(Arrondi(categories.Sum(c => c.Total)), 0, 100), role.Role, role.Source, categories.Select(c => c.Categorie).ToList());
    }

    /// <summary>Les points d'une ligne : une part de ses points selon l'échelle, ou un bonus par unité.</summary>
    private static double Points(LigneDeBareme ligne, double valeur, double echelle)
    {
        if (ligne.Echelle is not { } e) return ligne.Points * Math.Clamp(valeur, 0, BaremesDuScore.PlafondDuBonus);
        var score = Score(valeur, e) / 100;
        return ligne.Points < 0 ? ligne.Points * (1 - score) : ligne.Points * echelle * score;
    }

    /// <summary>La valeur de chaque stat du score mesurable ; une stat manque si une de ses données manque.</summary>
    private static Dictionary<StatDuScore, double> MesurerLeScore(
        StatsDuParticipant s, NotesDeLaGame.TotauxDEquipe equipe, int? dureeSecondes, ObjectifsDEquipe? objectifs, StatsDuParticipant? adversaire)
    {
        var m = new Dictionary<StatDuScore, double>();
        void Si(StatDuScore stat, double? valeur)
        {
            if (valeur is { } v) m[stat] = v;
        }
        double? Part(int? valeur, int? total) => valeur is { } v && total is > 0 ? Math.Min(1.0, (double)v / total.Value) : null;
        double? Ecart(int? moi, int? lui) => moi is { } a && lui is { } b ? a - b : null;

        Si(StatDuScore.Kills, s.Kills);
        Si(StatDuScore.Morts, s.Deaths);
        Si(StatDuScore.Assists, s.Assists);
        Si(StatDuScore.PremierSang, s.FirstBloodKill is { } fb ? fb ? 1 : 0 : null);
        if (adversaire is not null)
        {
            Si(StatDuScore.EcartDXp, Ecart(s.ChampExperience, adversaire.ChampExperience));
            Si(StatDuScore.EcartDOr, Ecart(s.GoldEarned, adversaire.GoldEarned));
            Si(StatDuScore.EcartDeVision, Ecart(s.VisionScore, adversaire.VisionScore));
            Si(StatDuScore.EcartDeCs, Ecart(FormulesDeStats.Cs(s), FormulesDeStats.Cs(adversaire)));
        }
        Si(StatDuScore.Dragons, objectifs?.DragonKills);
        Si(StatDuScore.Barons, objectifs?.BaronKills);
        Si(StatDuScore.Herauts, objectifs?.RiftHeraldKills);
        Si(StatDuScore.Larves, objectifs?.HordeKills);
        Si(StatDuScore.ObjectifsVoles, s.ObjectivesStolen);
        Si(StatDuScore.ParticipationAuxKills, s is { Kills: { } k, Assists: { } a } && equipe.Kills > 0
            ? Math.Min(1.0, FormulesDeStats.ParticipationAuxKills(k, a, equipe.Kills.Value)) : null);
        Si(StatDuScore.PartDesDegatsSubis, Part(s.DamageTaken, equipe.DegatsSubis));
        Si(StatDuScore.PartDesDegatsInfliges, Part(s.DamageToChampions, equipe.Degats));
        Si(StatDuScore.Tourelles, s.TurretKills);
        Si(StatDuScore.Niveau, s.ChampLevel);
        Si(StatDuScore.PlusGrandeSerie, s.LargestKillingSpree);
        Si(StatDuScore.DragonsTues, s.DragonKills);
        Si(StatDuScore.BaronsTues, s.BaronKills);
        Si(StatDuScore.BalisesDeControle, s.ControlWardsBought);

        if (dureeSecondes is not > 0) return m;
        var minutes = dureeSecondes.Value / 60.0;
        double? ParMinute(int? valeur) => valeur / minutes;
        Si(StatDuScore.CsParMinute, ParMinute(FormulesDeStats.Cs(s)));
        Si(StatDuScore.OrParMinute, ParMinute(s.GoldEarned));
        Si(StatDuScore.DegatsParMinute, ParMinute(s.DamageToChampions));
        Si(StatDuScore.VisionParMinute, ParMinute(s.VisionScore));
        Si(StatDuScore.DegatsAuxObjectifsParMinute, ParMinute(s.DamageToObjectives));
        Si(StatDuScore.DegatsSubisParMinute, ParMinute(s.DamageTaken));
        Si(StatDuScore.MonstresParMinute, ParMinute(s.NeutralMinionsKilled));
        Si(StatDuScore.BalisesPoseesParMinute, ParMinute(s.WardsPlaced));
        Si(StatDuScore.BalisesDetruitesParMinute, ParMinute(s.WardsKilled));
        Si(StatDuScore.SoinsEtBoucliersParMinute, ParMinute(s.TotalHeal + s.DamageShielded));
        Si(StatDuScore.ControleParMinute, ParMinute(s.TimeCcingOthers));
        return m;
    }

    /// <summary>La valeur de chaque critère de <see cref="ReferencesDeNote"/> (axes du face-à-face) ; un critère manque si une de ses stats, la durée ou les kills de l'Équipe manquent.</summary>
    internal static Dictionary<CritereDeNote, double> Mesurer(
        StatsDuParticipant s, int? killsDeLEquipe, int? degatsDeLEquipe, int? orDeLEquipe, int? dureeSecondes)
    {
        var mesures = new Dictionary<CritereDeNote, double>();
        if (s is { Kills: { } k, Deaths: { } d, Assists: { } a })
            mesures[CritereDeNote.Kda] = FormulesDeStats.Kda(k, d, a);
        if (s is { Kills: { } kills, Assists: { } assists } && killsDeLEquipe > 0)
            mesures[CritereDeNote.ParticipationAuxKills] = Math.Min(1.0, FormulesDeStats.ParticipationAuxKills(kills, assists, killsDeLEquipe.Value));
        if (s.Kills is { } faits && killsDeLEquipe > 0)
            mesures[CritereDeNote.PartDesKills] = Math.Min(1.0, (double)faits / killsDeLEquipe.Value);
        if (s.DamageToChampions is { } degatsFaits && degatsDeLEquipe > 0)
            mesures[CritereDeNote.PartDesDegats] = Math.Min(1.0, (double)degatsFaits / degatsDeLEquipe.Value);
        if (s.GoldEarned is { } orGagne && orDeLEquipe > 0)
            mesures[CritereDeNote.PartDeLOr] = Math.Min(1.0, (double)orGagne / orDeLEquipe.Value);

        if (dureeSecondes is not > 0) return mesures;
        var minutes = dureeSecondes.Value / 60.0;
        if (FormulesDeStats.Cs(s) is { } cs)
            mesures[CritereDeNote.CsParMinute] = cs / minutes;
        if (s.DamageToChampions is { } degats) mesures[CritereDeNote.DegatsParMinute] = degats / minutes;
        if (s.VisionScore is { } vision) mesures[CritereDeNote.VisionParMinute] = vision / minutes;
        if (s.DamageToObjectives is { } objectifs) mesures[CritereDeNote.ObjectifsParMinute] = objectifs / minutes;
        if (s.GoldEarned is { } or) mesures[CritereDeNote.OrParMinute] = or / minutes;
        return mesures;
    }

    /// <summary>0 jusqu'à Faible, 50 à Moyen, 100 dès Excellent ; linéaire entre deux références.</summary>
    /// <remarks>Quand Faible dépasse Excellent (critère où moins vaut mieux, ex. les morts par minute), l'échelle est inversée.</remarks>
    internal static double Score(double valeur, ReferenceDeCritere r)
    {
        if (r.Faible > r.Excellent)
            return Score(-valeur, new ReferenceDeCritere(-r.Faible, -r.Moyen, -r.Excellent));
        if (valeur <= r.Faible) return 0;
        if (valeur >= r.Excellent) return 100;
        return valeur < r.Moyen
            ? 50 * (valeur - r.Faible) / (r.Moyen - r.Faible)
            : 50 + 50 * (valeur - r.Moyen) / (r.Excellent - r.Moyen);
    }

    private static int Arrondi(double score) => (int)Math.Round(score, MidpointRounding.AwayFromZero);
}
