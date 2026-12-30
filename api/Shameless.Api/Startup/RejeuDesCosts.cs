using Shameless.Application.Services;

namespace Shameless.Api.Startup;

/// <summary>
/// Au premier démarrage après l'ADR 0035, rejoue une fois toutes les Games de chaque Joueur avec la règle game par game.
/// La note se calcule dans l'API : une migration SQL ne peut pas le faire. Chaque Joueur est rejoué dans sa transaction,
/// qui retire sa marque (<c>cost_a_rejouer</c>) : relancé, il ne refait que ceux qui manquent. Si la migration n'est pas
/// encore passée ou si un Joueur échoue, l'API démarre quand même et il réessaie.
/// </summary>
public sealed class RejeuDesCosts(IServiceScopeFactory scopes, TimeProvider clock, ILogger<RejeuDesCosts> logger) : BackgroundService
{
    private static readonly TimeSpan Reprise = TimeSpan.FromSeconds(30);

    /// <summary>Le premier essai se fait avant que l'API réponde : personne ne voit de costs à moitié rejoués.</summary>
    public override async Task StartAsync(CancellationToken ct)
    {
        _fini = await RejouerAsync(ct);
        await base.StartAsync(ct);
    }

    private bool _fini;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!_fini)
        {
            await Task.Delay(Reprise, clock, ct);
            _fini = await RejouerAsync(ct);
        }
    }

    /// <summary>Rejoue les Joueurs marqués ; faux s'il en reste.</summary>
    public async Task<bool> RejouerAsync(CancellationToken ct)
    {
        List<int> joueurs;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            joueurs = await scope.ServiceProvider.GetRequiredService<CostCalculationService>().JoueursARejouerAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Les costs à rejouer n'ont pas pu être lus : nouvel essai dans {Delai}.", Reprise);
            return false;
        }

        var echecs = 0;
        foreach (var playerId in joueurs)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<CostCalculationService>().RejouerToutesLesGamesAsync(playerId);
            }
            catch (Exception ex)
            {
                echecs++;
                logger.LogError(ex, "Le cost du joueur {PlayerId} n'a pas pu être rejoué : nouvel essai dans {Delai}.", playerId, Reprise);
            }
        }
        if (joueurs.Count > 0) logger.LogInformation("Costs rejoués : {Faits} joueurs, {Echecs} échecs.", joueurs.Count - echecs, echecs);
        return echecs == 0;
    }
}
