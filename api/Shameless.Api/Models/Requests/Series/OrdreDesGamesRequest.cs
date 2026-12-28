namespace Shameless.Api.Models.Requests.Series;

/// <param name="Games">Les ids de toutes les games terminées de la Série, de la première à la dernière.</param>
public sealed record OrdreDesGamesRequest(IReadOnlyList<int> Games);
