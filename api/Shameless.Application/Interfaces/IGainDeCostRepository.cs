using Shameless.Application.Entities;

namespace Shameless.Application.Interfaces;

public interface IGainDeCostRepository
{
    /// <summary>Le gain de chaque Game notée du Joueur, dans l'ordre où elles ont été jouées.</summary>
    Task<List<GainDeCost>> GetByPlayerAsync(int playerId);

    /// <summary>Enregistre ces gains à la place de tous ceux du Joueur.</summary>
    Task RemplacerAsync(int playerId, IReadOnlyCollection<GainDeCost> gains);

    /// <summary>Les Joueurs, retirés compris, dont les Games restent à rejouer (<see cref="Player.CostARejouer"/>).</summary>
    Task<List<int>> GetJoueursARejouerAsync();

    /// <summary>
    /// Exécute <paramref name="action"/> dans une transaction qui verrouille le Joueur, relu juste avant : deux Games
    /// terminées en même temps mettent son cost à jour l'une après l'autre. Renvoie le Joueur, null s'il n'existe pas.
    /// </summary>
    Task<Player?> EnVerrouillantAsync(int playerId, Func<Player, Task> action);
}
