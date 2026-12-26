using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Shameless.Application.Interfaces;
using Shameless.Application.Riot;

namespace Shameless.Application.BackgroundJobs;

/// <summary>
/// Lit après coup ce que l'ajout d'un Joueur ne fait pas attendre : son rôle, son champion et son icône, une
/// vingtaine d'appels à Riot. Les Joueurs à compléter se relisent en base (sans icône) : un redémarrage n'en perd pas.
/// </summary>
public sealed class CompletionDesJoueursJob(IServiceProvider services, ILogger<CompletionDesJoueursJob> logger, TimeProvider clock) : BackgroundService
{
    private static readonly TimeSpan Verification = TimeSpan.FromSeconds(5);

    /// <summary>Entre deux Joueurs : la moitié de la limite Riot (100 appels en 2 min) reste libre pour les ajouts suivants.</summary>
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(20);

    // shortcut: un seul essai par démarrage, l'actualisation automatique relit ensuite l'icône et, le lundi, le rôle
    private readonly HashSet<int> _essayes = [];

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var complete = false;
            try
            {
                var riot = services.GetRequiredService<ActualisationRiot>();
                complete = riot.Disponible && !riot.Etat().EnCours && await CompleterLeSuivantAsync();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "CompletionDesJoueursJob failed");
            }
            await Task.Delay(complete ? Pause : Verification, clock, ct);
        }
    }

    /// <summary>Complète le Joueur ajouté le plus récemment ; faux s'il n'y en a plus.</summary>
    public async Task<bool> CompleterLeSuivantAsync()
    {
        using var scope = services.CreateScope();
        var ids = await scope.ServiceProvider.GetRequiredService<IPlayerRepository>().GetIdsSansIconeAsync();
        if (ids.Where(id => !_essayes.Contains(id)).Cast<int?>().FirstOrDefault() is not { } playerId) return false;

        _essayes.Add(playerId);
        await scope.ServiceProvider.GetRequiredService<IPlayerService>().CompleterAsync(playerId);
        return true;
    }
}
