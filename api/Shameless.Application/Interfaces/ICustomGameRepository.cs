using Shameless.Application.Entities;

namespace Shameless.Application.Interfaces;

public interface ICustomGameRepository
{
    /// <summary>Ajoute la game (avec ses participants) ; effectif au prochain enregistrement.</summary>
    void Add(CustomGame game);

    Task<CustomGame?> GetByIdAsync(int id);

    Task<bool> ExisteAsync(int id);

    /// <summary>La game est privée, ou sa Série l'est. Faux si elle n'existe pas.</summary>
    Task<bool> EstPriveeAsync(int id);

    /// <summary>Les ids des games lancées (<c>PlayedAt</c>) dans l'intervalle [debut, fin] (UTC).</summary>
    Task<List<int>> GetIdsLanceesEntreAsync(DateTime debut, DateTime fin);

    /// <summary>
    /// Les games lancées (<c>PlayedAt</c>) dans l'intervalle [debut, fin] (UTC), avec leur Série et ses
    /// games, leurs participants et leur joueur, de la plus récente à la plus ancienne.
    /// </summary>
    Task<List<CustomGame>> GetLanceesEntreAsync(DateTime debut, DateTime fin);
    Task<CustomGame?> GetByIdWithParticipantsAsync(int id);

    /// <summary>
    /// La game, de quoi la raconter : ses participants avec leur joueur et leur compte
    /// Discord lié, sa Série avec ses games et sa composition (rôles de l'Autorole) ; null si inconnue.
    /// </summary>
    Task<CustomGame?> GetRecitAsync(int id);

    /// <summary>Un rapport du Companion mis en revue, avec sa game ; null s'il n'existe pas.</summary>
    Task<RapportCompanion?> GetRapportAsync(int id);

    /// <summary>
    /// Le rapport du Companion gardé pour cet identifiant Riot (en revue, accepté ou rejeté), avec sa
    /// game et sa Série, tel qu'enregistré en base, ou null.
    /// </summary>
    Task<RapportCompanion?> GetRapportByRiotMatchIdAsync(string riotMatchId);

    /// <summary>
    /// La game rattachée à cet identifiant Riot, avec sa Série, telle qu'enregistrée en base (sans
    /// les changements non enregistrés de la commande en cours), ou null.
    /// </summary>
    Task<CustomGame?> GetByRiotMatchIdAsync(string riotMatchId);

    /// <summary>La game de ce lien public, avec sa Série, ou null.</summary>
    Task<CustomGame?> GetByLienPublicAsync(string lien);

    /// <summary>Enregistre ce replay ; sans effet si sa partie Riot en a déjà un, même reçu simultanément.</summary>
    Task AjouterReplayAsync(ReplayDeGame replay);

    /// <summary>Le JSON brut du replay de cette partie Riot, ou null.</summary>
    Task<string?> GetContenuDuReplayAsync(string riotMatchId);
    Task<List<CustomGame>> GetByMonthAsync(DateTime month);

    /// <summary>Toutes les participations aux games terminées, avec leur game (y compris les Séries interrompues).</summary>
    Task<List<CustomGameParticipant>> GetCompletedParticipationsAsync();

    /// <summary>
    /// Les games terminées auxquelles le joueur a participé (y compris celles d'une Série interrompue),
    /// avec leurs participants, leurs joueurs et les joueurs de leur Série (rôle de l'Autorole).
    /// <paramref name="depuis"/> : seulement celles lancées à partir de cette date.
    /// </summary>
    Task<List<CustomGame>> GetCompletedGamesOfPlayerAsync(int playerId, DateTime? depuis = null);

    /// <summary>Le résultat de chaque game terminée du joueur, sans ses stats.</summary>
    Task<List<ResultatDuJoueur>> GetResultatsDuJoueurAsync(int playerId);

    /// <summary>
    /// Toutes les games terminées (y compris celles d'une Série interrompue), avec leurs participants et
    /// leurs joueurs : de quoi calculer les résultats de leurs votes.
    /// </summary>
    Task<List<CustomGame>> GetCompletedGamesWithPlayersAsync();

    /// <summary>
    /// Toutes les games terminées, réduites à ce que demandent les notes de performance de leurs participants
    /// (<see cref="Stats.NotesDeLaGame"/>) : sans la chronologie, trop lourde pour toute la liste.
    /// </summary>
    Task<List<CustomGame>> GetCompletedGamesPourLesNotesAsync();

    /// <summary>Une empreinte qui change dès que ce que lit <see cref="GetCompletedGamesPourLesNotesAsync"/> change en base.</summary>
    Task<string> GetEmpreinteDesNotesAsync();

    /// <summary>
    /// Enregistre les changements en une transaction. Renvoie false si une commande simultanée a
    /// modifié une game ou sa Série entre-temps : rien n'est enregistré.
    /// </summary>
    Task<bool> TrySaveChangesAsync();

    Task<List<CustomGame>> GetPendingAsync();
    /// <summary>Les games terminées jouées dans [debut, fin[ (UTC), de la plus récente à la plus ancienne.</summary>
    Task<List<CustomGame>> GetTermineesEntreAsync(DateTime debut, DateTime fin);
    Task<List<CustomGame>> GetBySeriesIdAsync(int seriesId);

    /// <summary>Marque la game pour suppression, avec ses participants ; effectif au prochain SaveChangesAsync.</summary>
    void Remove(CustomGame game);
}

/// <summary>Le résultat d'une game terminée pour un joueur.</summary>
public sealed record ResultatDuJoueur(int GameId, DateTime PlayedAt, bool Gagnee);
