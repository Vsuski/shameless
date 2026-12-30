using Shameless.Application.Entities;

namespace Shameless.Application.DTOs.Match;

/// <summary>
/// La préparation de la prochaine game d'une Série (ADR 0030) : son mode de draft (ADR 0032), les deux Équipes avec leurs rôles déclarés, le Side de
/// l'Équipe A ("blue" | "red", null tant que personne ne l'a choisi), l'Équipe qui le choisit (la perdante de la game
/// précédente ; null pour la première game, choisie par l'organisateur), et ce qui peut encore changer : le side, et les
/// Équipes ("A", "B") dont les rôles changent encore. <c>NumeroDeGame</c> : le numéro de cette game dans la Série ;
/// <c>SerieEnCours</c> : faux une fois la Série terminée, quand il n'y a plus de prochaine game.
/// </summary>
public sealed record PreparationDeLaGame(
    int NumeroDeGame,
    bool SerieEnCours,
    ModeDeDraft ModeDeDraft,
    string? SideEquipeA,
    string? ChoixDuSide,
    bool SideModifiable,
    List<string> RolesModifiables,
    List<GameParticipantDto> TeamA,
    List<GameParticipantDto> TeamB)
{
    /// <summary>Demande les joueurs, les games et les liens de la Série chargés.</summary>
    public static PreparationDeLaGame De(BestOfSeries series) => new(
        // La game en attente (draft en cours) est déjà comptée dans les games de la Série.
        series.GameEnAttente != null ? series.Games.Count : series.Games.Count + 1,
        series.IsEnCours,
        series.ModeDeDraft,
        series.SideEquipeA,
        series.EquipeQuiChoisitLeSide,
        series.SideModifiable,
        new[] { Equipes.A, Equipes.B }.Where(series.RolesModifiables).ToList(),
        Equipe(series, Equipes.A),
        Equipe(series, Equipes.B));

    internal static List<GameParticipantDto> Equipe(BestOfSeries series, string equipe) =>
        series.PlayersOf(equipe).OrderBy(p => p.Id).Select(p => GameParticipantDto.From(p.Player, p.Role)).ToList();
}

/// <summary>
/// Ce que voit un lien de la Série : le « prêt » de son Capitaine et de l'adversaire, s'il peut encore se déclarer prêt
/// (<c>PretPossible</c> : Série en cours et game pas encore lancée), pourquoi il ne le peut pas encore
/// (<c>PretRefuse</c> : side non choisi, rôles incomplets ; null sinon), et la préparation de la prochaine game. Faux et
/// null pour un Lien spectateur, qui voit la préparation.
/// </summary>
public sealed record EtatDuPret(bool Pret, bool AdversairePret, bool PretPossible, string? PretRefuse, PreparationDeLaGame? Preparation)
{
    public static readonly EtatDuPret Aucun = new(false, false, false, null, null);

    /// <summary>Pour le Lien capitaine de l'Équipe, ou un Lien spectateur (<paramref name="equipe"/> null).</summary>
    public static EtatDuPret De(BestOfSeries series, string? equipe)
    {
        var preparation = PreparationDeLaGame.De(series);
        if (equipe == null) return Aucun with { Preparation = preparation };
        var possible = series.IsEnCours && !series.GameLancee;
        return new(
            series.LienCapitaine(equipe).EstPret,
            series.LienCapitaine(Equipes.Other(equipe)).EstPret,
            possible,
            possible ? series.RefusDuPret(equipe) : null,
            preparation);
    }
}
