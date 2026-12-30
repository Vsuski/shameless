using Shameless.Application.Picker;

namespace Shameless.Application.Stats;

/// <summary>D'où vient le rôle retenu pour noter un Joueur sur une Game.</summary>
public enum SourceDuRole
{
    /// <summary>Le rôle déclaré pour la game avant sa draft (ADR 0030).</summary>
    Declare,

    /// <summary>La position donnée par les stats de la partie (Companion).</summary>
    Partie,

    /// <summary>
    /// Le rôle du Joueur dans la composition courante de la Série (Autorole, rôle principal ou rôle choisi depuis) : le
    /// repli des games sans rôle déclaré, celles d'avant l'ADR 0030.
    /// </summary>
    Composition,

    /// <summary>Le rôle principal du Joueur en SoloQ.</summary>
    RolePrincipal,

    /// <summary>Aucun rôle connu : la note utilise le profil polyvalent.</summary>
    Inconnue
}

/// <summary>Le rôle selon lequel un Joueur est noté pour une Game, et sa source.</summary>
public sealed record RoleJoue(Role? Role, SourceDuRole Source)
{
    /// <summary>
    /// Le premier rôle connu, dans l'ordre : rôle déclaré pour la game, position de la partie, rôle de la composition de
    /// la Série, rôle principal SoloQ.
    /// </summary>
    public static RoleJoue Determiner(Role? roleDeclare, Role? positionDeLaPartie = null, Role? roleDeLaComposition = null, Role? rolePrincipal = null) =>
        roleDeclare is { } declare ? new(declare, SourceDuRole.Declare)
        : positionDeLaPartie is { } partie ? new(partie, SourceDuRole.Partie)
        : roleDeLaComposition is { } composition ? new(composition, SourceDuRole.Composition)
        : rolePrincipal is { } principal ? new(principal, SourceDuRole.RolePrincipal)
        : new(null, SourceDuRole.Inconnue);
}
