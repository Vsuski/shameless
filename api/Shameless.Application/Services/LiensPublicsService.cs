using System.Globalization;
using Shameless.Application.Entities;
using Shameless.Application.Interfaces;

namespace Shameless.Application.Services;

/// <summary>Une Série ouverte par son lien public. <paramref name="Games"/> : le lien de chacune de ses games terminées, dans l'ordre.</summary>
public sealed record SeriePublique(
    int Format, SeriesOutcome Outcome, string? WinningTeam, int TeamAWins, int TeamBWins, IReadOnlyList<string> Games);

/// <summary>
/// Ce qui est public ou privé. Une game est publique au départ : sur un site public, tout le monde la voit ; privée, il
/// faut un compte. Son lien public l'ouvre en plus sans compte sur un site privé. Le lien
/// d'une Série ouvre aussi ses games, celles ajoutées plus tard comprises, sous « lienDeLaSérie.idDeLaGame ».
/// </summary>
public sealed class LiensPublicsService(ICustomGameRepository games, IBestOfSeriesRepository series)
{
    /// <summary>Le lien actuel de la game, null sans lien, et si elle est privée (elle ou sa Série).</summary>
    public async Task<(string? Lien, bool Privee)> DeLaGameAsync(int id) =>
        ((await games.GetByIdAsync(id))?.LienPublic, await games.EstPriveeAsync(id));

    public async Task<(string? Lien, bool Privee)> DeLaSerieAsync(int id) =>
        await series.GetByIdAsync(id) is { } serie ? (serie.LienPublic, serie.Privee) : (null, false);

    /// <summary>Rend la game publique ou privée : son ancien lien ne vaut alors plus rien. Déjà publique, elle garde son lien.</summary>
    public async Task<CommandResult<string?>> PublierGameAsync(int id, bool publique)
    {
        if (await games.GetByIdAsync(id) is not { } game)
            return CommandResult<string?>.NotFound("Cette game n'existe pas.");
        if (publique && game.Status != GameStatuses.Completed)
            return CommandResult<string?>.Conflict("Cette game n'est pas terminée : il n'y a rien à montrer.");
        if (publique && game.SeriesId is { } serieId && (await series.GetByIdAsync(serieId))?.Privee == true)
            return CommandResult<string?>.Conflict("Sa Série est privée : rends d'abord la Série publique.");
        game.Privee = !publique;
        game.LienPublic = publique ? game.LienPublic ?? SecretAleatoire.Nouveau() : null;
        return await games.TrySaveChangesAsync() ? CommandResult<string?>.Ok(game.LienPublic) : Modifiee();
    }

    public async Task<CommandResult<string?>> PublierSerieAsync(int id, bool publique)
    {
        if (await series.GetByIdAsync(id) is not { } serie)
            return CommandResult<string?>.NotFound("Cette Série n'existe pas.");
        serie.Privee = !publique;
        serie.LienPublic = publique ? serie.LienPublic ?? SecretAleatoire.Nouveau() : null;
        serie.Touch();
        return await series.TrySaveChangesAsync() ? CommandResult<string?>.Ok(serie.LienPublic) : Modifiee();
    }

    /// <summary>L'id de la game terminée que ce lien ouvre, le sien ou celui de sa Série ; null si le lien ne vaut rien.</summary>
    public async Task<int?> GameAsync(string lien)
    {
        var point = lien.IndexOf('.');
        if (point < 0)
            return await games.GetByLienPublicAsync(lien) is { Status: GameStatuses.Completed, EstPrivee: false } game ? game.Id : null;

        return int.TryParse(lien.AsSpan(point + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            && await series.GetByLienPublicAsync(lien[..point]) is { } serie
            && serie.Games.Any(g => g.Id == id && g.Status == GameStatuses.Completed && !g.Privee)
                ? id
                : null;
    }

    public async Task<SeriePublique?> SerieAsync(string lien) =>
        await series.GetByLienPublicAsync(lien) is { } s
            ? new SeriePublique(s.Format, s.Outcome, s.WinningTeam, s.TeamAWins, s.TeamBWins,
                s.Games.Where(g => g.Status == GameStatuses.Completed && !g.Privee).Select(g => $"{lien}.{g.Id}").ToList())
            : null;

    private static CommandResult<string?> Modifiee() =>
        CommandResult<string?>.Conflict("Modifiée entre-temps par une autre commande : recharge et réessaie.");
}
