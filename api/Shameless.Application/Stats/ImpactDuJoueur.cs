using System.Text.Json.Serialization;
using Shameless.Application.Picker;

namespace Shameless.Application.Stats;

/// <summary>La lettre d'une catégorie du score (ADR 0031) : S+ ≥ 90, S ≥ 80, A ≥ 70, B ≥ 55, C ≥ 40, sinon D.</summary>
public enum LettreDImpact
{
    [JsonStringEnumMemberName("S+")] SPlus,
    S,
    A,
    B,
    C,
    D
}

/// <summary>Les six axes du face-à-face.</summary>
public enum AxeDImpact
{
    Survie,
    Utilite,
    Combat,
    Objectifs,
    Vision,
    Economie
}

/// <summary>Un axe mesuré pour le Joueur et pour son adversaire ; <paramref name="Ecart"/> = score − score de l'adversaire.</summary>
public sealed record AxeDeFaceAFace(AxeDImpact Axe, int Score, int ScoreAdversaire, int Ecart);

/// <summary>Le face-à-face avec l'adversaire du même rôle : ses axes mesurés des deux côtés, et le décompte des axes gagnés et perdus (une égalité ne compte pour aucun).</summary>
public sealed record FaceAFace(int AdversaireId, Role? Role, IReadOnlyList<AxeDeFaceAFace> Axes, int AxesGagnes, int AxesPerdus);

/// <summary>
/// Le face-à-face d'un Joueur pour une Game, contre son adversaire direct (ADR 0011). Les catégories du score
/// sont dans sa note (<see cref="NoteDePerformance.Categories"/>).
/// </summary>
/// <param name="FaceAFace">Null sans adversaire unique du même rôle, ou sans axe mesuré des deux côtés.</param>
public sealed record ImpactDuJoueur(FaceAFace? FaceAFace)
{
    public static LettreDImpact Lettre(int score) => score switch
    {
        >= 90 => LettreDImpact.SPlus,
        >= 80 => LettreDImpact.S,
        >= 70 => LettreDImpact.A,
        >= 55 => LettreDImpact.B,
        >= 40 => LettreDImpact.C,
        _ => LettreDImpact.D
    };
}
