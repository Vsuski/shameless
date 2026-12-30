using Shameless.Application.Services;

namespace Shameless.Api.Startup;

/// <summary>
/// Au démarrage, les Joueurs encore en placement reçoivent le cost de l'ADR 0034 (Peak, games déjà notées). La note se
/// calcule dans l'API : une migration SQL ne peut pas le faire. Un échec n'empêche pas l'API de démarrer.
/// </summary>
public sealed class RecalculDesPlacements(IServiceScopeFactory scopes, ILogger<RecalculDesPlacements> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<CostCalculationService>().RecalculerLesPlacementsAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Le cost des joueurs en placement n'a pas pu être recalculé.");
        }
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
