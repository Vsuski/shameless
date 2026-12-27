using Shameless.Application.Entities;

namespace Shameless.Application.Interfaces;

public interface IGameDeTestRepository
{
    /// <summary>Les games de test, la plus récente d'abord, avec leur Joueur.</summary>
    Task<List<GameDeTest>> ListerAsync();

    /// <summary>La game de test, avec son Joueur.</summary>
    Task<GameDeTest?> GetAsync(int id);

    Task<GameDeTest?> GetByCodeAsync(string code);

    /// <summary>La game de test publique de ce lien, avec son Joueur.</summary>
    Task<GameDeTest?> GetByLienPublicAsync(string lien);

    /// <summary>Le code de la game de test qui attend son Rapport sur le Companion de ce Joueur, ou null.</summary>
    Task<string?> GetCodeEnAttenteDuJoueurAsync(int playerId);

    /// <summary>Abandonne les games de test qui attendent encore, puis ajoute celle-ci.</summary>
    Task LancerAsync(GameDeTest test, DateTime maintenant);

    Task<bool> TrySaveChangesAsync();
}
