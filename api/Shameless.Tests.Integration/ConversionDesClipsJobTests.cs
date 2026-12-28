using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shameless.Application.Clips;
using Shameless.Infrastructure.Integrations.Clips;

namespace Shameless.Tests.Integration;

/// <summary>La version de lecture des clips (ADR 0014). Avec le vrai ffmpeg : les conversions sont passées sur une machine sans lui.</summary>
public sealed class ConversionDesClipsJobTests : IDisposable
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly string _dossier = Directory.CreateTempSubdirectory("clips-").FullName;
    private readonly IOptions<ClipsOptions> _options;

    public ConversionDesClipsJobTests() => _options = Options.Create(new ClipsOptions { StoragePath = _dossier });

    public void Dispose() => Directory.Delete(_dossier, recursive: true);

    private static async Task<string> LancerAsync(string programme, string arguments)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(programme, arguments) { RedirectStandardOutput = true })!;
            var sortie = await p.StandardOutput.ReadToEndAsync(Ct);
            await p.WaitForExitAsync(Ct);
            Assert.Equal(0, p.ExitCode);
            return sortie.Trim();
        }
        catch (Win32Exception)
        {
            Assert.Skip("ffmpeg n'est pas installé.");
            throw;
        }
    }

    private async Task<string> FilmerAsync(string nom, string codec)
    {
        await LancerAsync("ffmpeg", $"-v error -f lavfi -i testsrc=size=322x180:rate=30:duration=1 -f lavfi -i sine=duration=1 {codec} -c:a aac \"{Path.Combine(_dossier, nom)}\"");
        return nom;
    }

    private async Task ConvertirToutAsync()
    {
        var job = new ConversionDesClipsJob(_options, NullLogger<ConversionDesClipsJob>.Instance, TimeProvider.System);
        while (await job.ConvertirLeSuivantAsync(Ct)) { }
    }

    [Fact]
    public async Task Un_clip_hevc_est_servi_en_h264_avec_son_son_et_l_original_reste()
    {
        var clip = await FilmerAsync("a.mov", "-c:v libx265 -x265-params log-level=error -pix_fmt yuv420p10le -tag:v hvc1");

        await ConvertirToutAsync();

        var servi = new StockageDesClipsSurDisque(_options).Trouver(clip)!;
        Assert.EndsWith("a.mov.lecture.mp4", servi);
        Assert.Equal(["h264,yuv420p", "aac"], (await LancerAsync("ffprobe", $"-v error -show_entries stream=codec_name,pix_fmt -of csv=p=0 \"{servi}\"")).Split('\n'));
        Assert.Equal(2, Directory.GetFiles(_dossier).Length);
    }

    [Fact]
    public async Task Un_clip_deja_en_h264_est_servi_tel_quel()
    {
        var clip = await FilmerAsync("a.mp4", "-c:v libx264 -pix_fmt yuv420p");

        await ConvertirToutAsync();

        Assert.Equal(Path.Combine(_dossier, clip), new StockageDesClipsSurDisque(_options).Trouver(clip));
        Assert.Single(Directory.GetFiles(_dossier));
    }

    [Fact]
    public async Task Une_liste_de_lecture_deguisee_en_video_n_est_pas_suivie()
    {
        var secret = await FilmerAsync("secret.mp4", "-c:v libx265 -x265-params log-level=error");
        await File.WriteAllTextAsync(Path.Combine(_dossier, "piege.mp4"), $"ffconcat version 1.0\nfile {secret}\n", Ct);

        await ConvertirToutAsync();

        Assert.False(File.Exists(Path.Combine(_dossier, "piege.mp4.lecture.mp4")));
        Assert.True(File.Exists(Path.Combine(_dossier, "secret.mp4.lecture.mp4")));
    }

    [Fact]
    public async Task Supprimer_un_clip_supprime_aussi_sa_version_de_lecture()
    {
        await File.WriteAllTextAsync(Path.Combine(_dossier, "a.mp4"), "", Ct);
        await File.WriteAllTextAsync(Path.Combine(_dossier, "a.mp4.lecture.mp4"), "", Ct);

        new StockageDesClipsSurDisque(_options).Supprimer("a.mp4");

        Assert.Empty(Directory.GetFiles(_dossier));
    }
}
