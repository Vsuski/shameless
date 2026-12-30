using Shameless.Application.Entities;
using Shameless.Application.Picker;

namespace Shameless.Application.Stats;

/// <summary>
/// Les notes de performance des participants d'une Game, à partir de ses données brutes du Companion.
/// Point d'entrée des stats, de la fiche Joueur et du cost mensuel pour obtenir la note d'un Joueur.
/// </summary>
/// <remarks>
/// Pour le rôle de repli de l'Autorole, la game doit être chargée avec <c>Series.Players</c> ; sinon
/// le rôle principal du Joueur (<c>Participants.Player</c>) sert de repli.
/// </remarks>
public static class NotesDeLaGame
{
    /// <summary>La note de chaque participant, par PlayerId ; null pour un participant sans stats ou sans stat mesurable.</summary>
    public static IReadOnlyDictionary<int, NoteDePerformance?> Calculer(CustomGame game)
    {
        var stats = game.Participants.ToDictionary(p => p.PlayerId, ValeursEffectives.Stats);
        return Calculer(game, stats, TotauxParSide(game, stats), DureeDe(game));
    }

    /// <summary>Les notes à partir de stats et totaux d'Équipe déjà lus (une seule lecture du JSON par participant).</summary>
    internal static IReadOnlyDictionary<int, NoteDePerformance?> Calculer(
        CustomGame game, IReadOnlyDictionary<int, StatsDuParticipant?> stats,
        IReadOnlyDictionary<string, TotauxDEquipe> totaux, int? dureeSecondes)
    {
        var calculees = Noter(game, stats, totaux, dureeSecondes);
        // La note sur les stats d'origine, pour l'afficher à côté d'une valeur corrigée : une correction change aussi
        // les totaux de l'Équipe et les écarts de l'adversaire, d'où toute la game recalculée.
        var origines = game.Participants.Any(ValeursEffectives.StatsCorrigees)
            ? Origines(game, dureeSecondes)
            : calculees;

        return game.Participants.ToDictionary(p => p.PlayerId, p =>
        {
            var calculee = calculees[p.PlayerId];
            var origine = origines[p.PlayerId]?.Note;
            // Une note corrigée par un admin remplace la note calculée (sans catégories si rien n'était mesurable).
            if (ValeursEffectives.NoteCorrigee(p) is { } corrigee)
            {
                var role = RoleJoueDe(game, p, stats[p.PlayerId]);
                return (calculee ?? new NoteDePerformance(corrigee, role.Role, role.Source, [])) with { Note = corrigee, NoteOrigine = origine };
            }
            return calculee is null ? null : calculee with { NoteOrigine = origine };
        });
    }

    /// <summary>La note d'un Joueur pour la Game, null s'il n'y a pas joué ou n'a pas de note.</summary>
    public static NoteDePerformance? DuJoueur(CustomGame game, int playerId) => Calculer(game).GetValueOrDefault(playerId);

    private static Dictionary<int, NoteDePerformance?> Origines(CustomGame game, int? dureeSecondes)
    {
        var brutes = game.Participants.ToDictionary(p => p.PlayerId, ValeursEffectives.StatsOrigine);
        return Noter(game, brutes, TotauxParSide(game, brutes), dureeSecondes);
    }

    /// <summary>Les notes calculées sur ces stats, avec l'adversaire direct de chacun ; sans correction de note.</summary>
    private static Dictionary<int, NoteDePerformance?> Noter(
        CustomGame game, IReadOnlyDictionary<int, StatsDuParticipant?> stats, IReadOnlyDictionary<string, TotauxDEquipe> totaux, int? dureeSecondes)
    {
        var roles = game.Participants.ToDictionary(p => p.PlayerId, p => RoleJoueDe(game, p, stats[p.PlayerId]));
        var objectifs = totaux.Keys.ToDictionary(side => side, side => ObjectifsDEquipe.Lire(game.RiotMatchData, side));
        return game.Participants.ToDictionary(p => p.PlayerId, p =>
        {
            if (stats[p.PlayerId] is not { } s) return null;
            var adversaire = AdversaireDe(game, p, roles);
            var note = NoteDePerformance.Calculer(s, roles[p.PlayerId], totaux[p.Side], dureeSecondes, objectifs[p.Side],
                adversaire is null ? null : stats[adversaire.PlayerId]);
            return adversaire is null || note is null ? note : note with { Adversaire = new AdversaireDirect(adversaire.PlayerId, ValeursEffectives.Champion(adversaire)) };
        });
    }

    /// <summary>L'adversaire direct : le seul participant de l'autre Équipe qui joue le même rôle ; null sinon ou sans rôle.</summary>
    private static CustomGameParticipant? AdversaireDe(CustomGame game, CustomGameParticipant participant, IReadOnlyDictionary<int, RoleJoue> roles)
    {
        if (roles[participant.PlayerId].Role is not { } role) return null;
        var adversaires = game.Participants.Where(o => o.Side != participant.Side && roles[o.PlayerId].Role == role).ToList();
        return adversaires.Count == 1 ? adversaires[0] : null;
    }

    /// <summary>
    /// Le rôle joué par le participant : rôle déclaré, sinon position de la partie, sinon rôle de la composition de la
    /// Série, sinon rôle principal.
    /// </summary>
    internal static RoleJoue RoleJoueDe(CustomGame game, CustomGameParticipant participant, StatsDuParticipant? stats) =>
        RoleJoue.Determiner(participant.Role, stats?.Position, RoleDeLaCompositionDe(game, participant.PlayerId),
            Autorole.RolePrincipal(participant.Player.MainRole));

    /// <summary>La durée de la game envoyée par le Companion, null sans données.</summary>
    internal static int? DureeDe(CustomGame game) => DonneesDuMatch.Lire(game.RiotMatchData)?.DurationSeconds;

    /// <summary>
    /// Ce que l'Équipe d'un Side a fait dans la game, base des critères relatifs de la note et des parts de la page.
    /// Un seul calcul pour les deux : <see cref="EquipeDe"/>.
    /// </summary>
    /// <param name="Kills">La somme des kills connus de ses participants, null si aucun n'est connu.</param>
    /// <param name="Degats">Les dégâts aux champions de toute l'Équipe, null si un participant n'a pas cette stat.</param>
    /// <param name="Or">L'or gagné par toute l'Équipe, null si un participant n'a pas cette stat.</param>
    /// <param name="DegatsSubis">Les dégâts subis par toute l'Équipe, null si un participant n'a pas cette stat.</param>
    public sealed record TotauxDEquipe(int? Kills, int? Degats, int? Or, int? DegatsSubis = null);

    /// <summary>Les totaux d'une Équipe à partir des stats de ses participants ; dégâts et or demandent celles de tous (une part sur un total partiel serait gonflée).</summary>
    internal static TotauxDEquipe EquipeDe(IReadOnlyCollection<StatsDuParticipant?> stats)
    {
        int? Total(Func<StatsDuParticipant, int?> stat) =>
            stats.All(s => s is not null && stat(s) is not null) ? stats.Sum(s => stat(s!)!.Value) : null;
        var kills = stats.Select(s => s?.Kills).ToList();
        return new TotauxDEquipe(
            kills.Any(k => k is not null) ? kills.Sum(k => k ?? 0) : null,
            Total(s => s.DamageToChampions), Total(s => s.GoldEarned), Total(s => s.DamageTaken));
    }

    /// <summary>Les totaux de chaque Side, sur les stats effectives déjà lues.</summary>
    internal static Dictionary<string, TotauxDEquipe> TotauxParSide(CustomGame game, IReadOnlyDictionary<int, StatsDuParticipant?> stats) =>
        game.Participants.Select(p => p.Side).Distinct().ToDictionary(
            side => side,
            side => EquipeDe(game.Participants.Where(p => p.Side == side).Select(p => stats[p.PlayerId]).ToList()));

    /// <summary>
    /// Le rôle du Joueur dans la composition courante de la Série : Autorole, rôle principal ou rôle choisi depuis (ADR 0030),
    /// pas forcément celui de cette game. Null sans rôle (ou sans <c>Series.Players</c> chargé).
    /// </summary>
    internal static Role? RoleDeLaCompositionDe(CustomGame game, int playerId) =>
        game.Series?.Players.FirstOrDefault(p => p.PlayerId == playerId)?.Role;
}
