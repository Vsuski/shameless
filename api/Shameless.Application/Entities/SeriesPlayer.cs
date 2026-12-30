using Shameless.Application.Picker;

namespace Shameless.Application.Entities;

/// <summary>Un joueur de la composition courante d'une Équipe dans une Série.</summary>
public class SeriesPlayer
{
    public int Id { get; set; }
    public int SeriesId { get; set; }
    public int PlayerId { get; set; }
    public string Equipe { get; set; } = Equipes.A; // "A" | "B"

    /// <summary>
    /// Le rôle déclaré du joueur (ADR 0030) : pré-rempli par l'Autorole du Picker, sinon par son rôle principal, puis modifiable
    /// par l'organisateur et le Capitaine de l'Équipe entre deux games. Null sans rôle.
    /// </summary>
    public Role? Role { get; set; }

    /// <summary>
    /// Le joueur est le Capitaine de son Équipe : il mène sa Draft de champions. Au plus un par Équipe ;
    /// repris de la Draft du Picker, sinon désigné par l'organisateur.
    /// </summary>
    public bool Capitaine { get; set; }

    public BestOfSeries Series { get; set; } = null!;
    public Player Player { get; set; } = null!;
}
