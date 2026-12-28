using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shameless.Application.Clips;

namespace Shameless.Infrastructure.Integrations.Clips;

/// <summary>
/// Donne à chaque clip en HEVC, AV1 ou 10 bits une version de lecture en H.264, posée à côté de l'original
/// (<see cref="StockageDesClipsSurDisque.VersionDeLecture"/>) : sans accélération matérielle, un navigateur ne lit pas ces
/// formats, ou trop lentement. Le dossier est relu en continu : les clips déjà là et ceux d'un arrêt en cours sont repris.
/// </summary>
public sealed class ConversionDesClipsJob(IOptions<ClipsOptions> options, ILogger<ConversionDesClipsJob> logger, TimeProvider clock) : BackgroundService
{
    private static readonly TimeSpan Verification = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan DureeMax = TimeSpan.FromHours(1);

    /// <summary>Ce que tout navigateur décode sans carte graphique, d'après ffprobe (codec, puis format des pixels).</summary>
    private static readonly string[] Lisibles = ["h264,yuv420p", "h264,yuvj420p", "vp8,yuv420p", "vp9,yuv420p"];

    // shortcut: un seul essai par démarrage ; un clip que ffmpeg ne lit pas est retenté au suivant.
    private readonly HashSet<string> _vus = [];

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            await Task.Delay(Verification, clock, ct);
            try
            {
                while (await ConvertirLeSuivantAsync(ct)) { }
            }
            catch (Win32Exception ex)
            {
                logger.LogWarning(ex, "ffmpeg est absent : les clips sont servis tels que déposés");
                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                logger.LogError(ex, "ConversionDesClipsJob failed");
            }
        }
    }

    /// <summary>Examine le clip le plus récent pas encore vu, et le convertit au besoin ; faux s'il n'y en a plus.</summary>
    public async Task<bool> ConvertirLeSuivantAsync(CancellationToken ct)
    {
        var dossier = new DirectoryInfo(Path.GetFullPath(options.Value.StoragePath));
        if (!dossier.Exists) return false;
        var original = dossier.EnumerateFiles()
            .Where(f => ClipsOptions.Formats.Values.Contains(f.Extension) && !StockageDesClipsSurDisque.EstVersionDeLecture(f.Name) && !_vus.Contains(f.Name))
            .MaxBy(f => f.LastWriteTimeUtc);
        if (original is null) return false;

        _vus.Add(original.Name);
        var sortie = StockageDesClipsSurDisque.VersionDeLecture(original.FullName);
        if (File.Exists(sortie)) return true;

        // Le format est imposé : deviné, un fichier déguisé en vidéo (liste de lecture) ferait lire d'autres fichiers du serveur.
        string[] entree = ["-f", original.Extension == ".webm" ? "matroska" : "mov", "-i", original.FullName];
        var format = await LancerAsync("ffprobe", ["-v", "error", "-select_streams", "v:0", "-show_entries", "stream=codec_name,pix_fmt", "-of", "csv=p=0", .. entree], ct);
        if (format is null || Lisibles.Contains(format.Trim())) return true;

        var temporaire = sortie + ".part";
        try
        {
            // Deux fils et une vidéo à la fois : le site doit rester fluide sur un petit serveur.
            // shortcut: une vidéo HDR (iPhone) garde des couleurs ternes ; ajouter un tonemap si quelqu'un s'en plaint.
            var converti = await LancerAsync("ffmpeg",
                ["-nostdin", "-v", "error", "-y", "-threads", "2", .. entree, "-map", "0:v:0", "-map", "0:a:0?",
                 "-vf", "scale=-2:'min(1080,trunc(ih/2)*2)',format=yuv420p", "-c:v", "libx264", "-preset", "veryfast", "-crf", "21", "-threads", "2",
                 "-c:a", "aac", "-b:a", "160k", "-movflags", "+faststart", "-f", "mp4", temporaire], ct);
            // Supprimé pendant sa conversion : ne pas laisser de copie orpheline.
            if (converti is null || !File.Exists(original.FullName)) return true;
            File.Move(temporaire, sortie);
            logger.LogInformation("Clip {Fichier} converti en H.264 (il était en {Format})", original.Name, format.Trim());
        }
        finally
        {
            File.Delete(temporaire);
        }
        return true;
    }

    /// <summary>La sortie du programme ; null, et une ligne de journal, s'il échoue.</summary>
    private async Task<string?> LancerAsync(string programme, string[] arguments, CancellationToken ct)
    {
        using var processus = Process.Start(new ProcessStartInfo(programme, arguments) { RedirectStandardOutput = true, RedirectStandardError = true })!;
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limite.CancelAfter(DureeMax);
        try
        {
            var sortie = processus.StandardOutput.ReadToEndAsync(limite.Token);
            var erreurs = processus.StandardError.ReadToEndAsync(limite.Token);
            await Task.WhenAll(sortie, erreurs, processus.WaitForExitAsync(limite.Token));
            if (processus.ExitCode == 0) return await sortie;
            logger.LogWarning("{Programme} a échoué : {Erreurs}", programme, await erreurs);
            return null;
        }
        catch (OperationCanceledException)
        {
            processus.Kill();
            throw;
        }
    }
}
