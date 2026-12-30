using Shameless.Application.Bot;
using Shameless.Application.Entities;
using Shameless.Application.Interfaces;
using Shameless.Application.Pronostics;
using Shameless.Application.Votes;
using Shameless.Application.Discord;

namespace Shameless.Application.Services;

/// <summary>
/// Les pronostics des Spectateurs (déposés par le bot, ADR 0013) : sur la prochaine Game d'une Série
/// en cours, tant que sa partie n'a pas commencé — le Début de la Game (fin de la Draft de champions, ADR 0017)
/// verrouille les pronostics, et non son lancement dans la Série.
/// Tout membre du serveur choisit, chacun facultatif, l'Équipe gagnante et le DOFD parmi la composition
/// courante, Joueurs de la Série compris (ADR 0029). Ni points ni classement.
/// </summary>
public sealed class PronosticsService
{
    private const int LongueurMaxNom = 100;

    private readonly IPronosticsRepository _pronostics;
    private readonly ICustomGameRepository _games;
    private readonly VotesService _votes;
    private readonly TimeProvider _clock;

    public PronosticsService(IPronosticsRepository pronostics, ICustomGameRepository games, VotesService votes, TimeProvider clock)
    {
        _pronostics = pronostics;
        _games = games;
        _votes = votes;
        _clock = clock;
    }

    /// <summary>
    /// Ce que le bot propose de pronostiquer pour la Série : la prochaine Game si les pronostics sont
    /// ouverts, et la composition courante des deux Équipes. Null si la Série n'existe pas.
    /// </summary>
    public async Task<PronosticsDeLaSerie?> GetOuvertsAsync(int seriesId)
    {
        if (await _pronostics.GetSerieAsync(seriesId) is not { } series) return null;
        List<JoueurDuBot> Equipe(string equipe) => JoueurDuBot.Equipe(series.PlayersOf(equipe).Select(p => (p.Id, p.Player)));
        return new PronosticsDeLaSerie(series.Id, series.Format, ProchaineGameOuverte(series), Equipe(Equipes.A), Equipe(Equipes.B));
    }

    /// <summary>
    /// Dépose (ou remplace) le pronostic d'un Spectateur sur la Game <paramref name="gameNumber"/> de la
    /// Série ; deux choix null le retirent.
    /// </summary>
    public async Task<CommandResult<PronosticDuSpectateur>> PronostiquerAsync(
        int seriesId, string pronostiqueurDiscordId, string? pronostiqueurNom, int gameNumber,
        string? equipeGagnante, int? dofdPlayerId, string? pronostiqueurAvatarUrl = null)
    {
        if (await _pronostics.GetSerieAsync(seriesId) is not { } series)
            return CommandResult<PronosticDuSpectateur>.NotFound("Cette Série n'existe pas.");
        if (!series.IsEnCours)
            return CommandResult<PronosticDuSpectateur>.Conflict("Cette Série est terminée : plus de pronostic possible.");

        var prochaine = ProchaineGameOuverte(series);
        if (prochaine is null || gameNumber < prochaine)
            return CommandResult<PronosticDuSpectateur>.Conflict("Cette game est lancée : ses pronostics sont verrouillés.");
        if (gameNumber != prochaine)
            return CommandResult<PronosticDuSpectateur>.Invalid($"On ne pronostique que la prochaine game de la Série (game {prochaine}).");

        if (DiscordId.Lire(pronostiqueurDiscordId)?.Valeur is not { } pronostiqueur)
            return CommandResult<PronosticDuSpectateur>.Invalid($"« {pronostiqueurDiscordId} » n'est pas un ID Discord.");

        if (equipeGagnante != null && !Equipes.IsValid(equipeGagnante))
            return CommandResult<PronosticDuSpectateur>.Invalid("L'Équipe gagnante est « A » ou « B ».");
        var choix = new ChoixDesTitres(dofdPlayerId);
        if (choix.TitreHorsDe(series.Players.Select(p => p.PlayerId)) is { } horsDeLaSerie)
            return CommandResult<PronosticDuSpectateur>.Invalid($"La {horsDeLaSerie} pronostiquée doit être l'un des dix Joueurs de la Série.");

        var nom = string.IsNullOrWhiteSpace(pronostiqueurNom) ? null : pronostiqueurNom.Trim();
        if (nom is { Length: > LongueurMaxNom }) nom = nom[..LongueurMaxNom];

        Depot.RemplacerOuRetirer(
            await _pronostics.GetAsync(seriesId, gameNumber, pronostiqueur),
            vide: equipeGagnante is null && choix.Aucun,
            creer: () => new Pronostic { SeriesId = seriesId, NumeroDansLaSerie = gameNumber, PronostiqueurDiscordId = pronostiqueur },
            ajouter: _pronostics.Add,
            retirer: _pronostics.Remove,
            remplir: pronostic =>
            {
                pronostic.PronostiqueurNom = nom;
                pronostic.PronostiqueurAvatarUrl = AvatarDiscord.Valide(pronostiqueurAvatarUrl);
                pronostic.EquipeGagnante = equipeGagnante;
                pronostic.DofdPlayerId = dofdPlayerId;
                pronostic.PronostiqueLe = _clock.GetUtcNow().UtcDateTime;
            });

        if (!await _pronostics.TrySaveChangesAsync())
            return CommandResult<PronosticDuSpectateur>.Conflict("Ce pronostic a changé entre-temps : réessayez.");
        return CommandResult<PronosticDuSpectateur>.Ok(new PronosticDuSpectateur(
            seriesId, gameNumber, pronostiqueurDiscordId, nom, equipeGagnante, dofdPlayerId));
    }

    /// <summary>
    /// Les pronostics déjà déposés sur la prochaine Game de la Série, nominatifs et visibles de tous dès leur
    /// dépôt (ADR 0029). Null si la Série n'existe pas ; aucun pronostic si elle n'a plus de Game ouverte.
    /// </summary>
    public async Task<PronosticsEnCours?> GetEnCoursAsync(int seriesId)
    {
        if (await _pronostics.GetSerieAsync(seriesId) is not { } series) return null;
        if (ProchaineGameOuverte(series) is not { } numero) return new PronosticsEnCours(seriesId, null, []);
        var pronostics = (await _pronostics.GetDeLaGameAsync(seriesId, numero))
            .Select(p => new PronosticEvalue(
                DiscordId.Texte(p.PronostiqueurDiscordId),
                p.PronostiqueurNom,
                p.EquipeGagnante is { } equipe ? new EquipePronostiquee(equipe, null) : null,
                p.DofdPlayerId is { } id ? new JoueurPronostique(id, p.Dofd?.Prenom ?? "", null, p.Dofd?.AvatarUrl) : null,
                p.PronostiqueurAvatarUrl))
            .OrderBy(p => p.PronostiqueurNom ?? "", StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.PronostiqueurDiscordId, StringComparer.Ordinal)
            .ToList();
        return new PronosticsEnCours(seriesId, numero, pronostics);
    }

    /// <summary>Les pronostics évalués d'une Game, null si elle n'existe pas.</summary>
    public async Task<PronosticsDeLaGame?> GetDeLaGameAsync(int gameId)
    {
        if (await _games.GetRecitAsync(gameId) is not { } game) return null;
        var votes = (await _votes.GetResultatsAsync(gameId))!;
        var pronostics = game.SeriesId is { } seriesId
            ? await _pronostics.GetDeLaGameAsync(seriesId, game.RangDeLancement)
            : [];
        return PronosticsDeLaGame.Evaluer(game, pronostics, votes);
    }

    /// <summary>
    /// Le numéro de la Game ouverte aux pronostics si la Série est en cours : la prochaine, ou la game en
    /// attente tant que sa partie n'a pas commencé (draft en cours). Sinon null.
    /// </summary>
    private static int? ProchaineGameOuverte(BestOfSeries series)
    {
        if (!series.IsEnCours) return null;
        var enAttente = series.Games.SingleOrDefault(g => g.Status == GameStatuses.Pending);
        if (enAttente == null) return series.Games.Count + 1;
        return enAttente.StartedAt == null ? series.Games.Count : null;
    }
}

/// <summary>Les pronostics déposés sur la prochaine Game d'une Série, pas encore évalués.</summary>
/// <param name="GameNumber">La Game pronostiquée, null si la Série n'en a plus d'ouverte.</param>
public sealed record PronosticsEnCours(int SeriesId, int? GameNumber, List<PronosticEvalue> Pronostics);

/// <summary>Les pronostics ouverts d'une Série, pour le bot.</summary>
/// <param name="BestOf">Le format de la Série (1, 2, 3 ou 5).</param>
/// <param name="GameNumber">La prochaine Game, ouverte aux pronostics ; null s'ils sont verrouillés (game lancée) ou la Série terminée.</param>
/// <param name="TeamA">La composition courante de l'Équipe A, celle de la prochaine Game.</param>
/// <param name="TeamB">La composition courante de l'Équipe B.</param>
public sealed record PronosticsDeLaSerie(int SeriesId, int BestOf, int? GameNumber, List<JoueurDuBot> TeamA, List<JoueurDuBot> TeamB);

/// <summary>Le pronostic déposé par un Spectateur ; un choix null n'a pas été fait.</summary>
public sealed record PronosticDuSpectateur(
    int SeriesId,
    int GameNumber,
    string PronostiqueurDiscordId,
    string? PronostiqueurNom,
    string? EquipeGagnante,
    int? DofdPlayerId);
