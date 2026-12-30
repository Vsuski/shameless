using Shameless.Application.Interfaces;
using Shameless.Application.Joueurs;

namespace Shameless.Tests.Integration.Infrastructure;

/// <summary>Faux OP.GG : les peaks déclarés par le test ; un compte non déclaré est inconnu.</summary>
public sealed class FakeOpgg : IPeaksOpgg
{
    public Dictionary<string, PeakDeSaison[]> Peaks { get; } = [];
    public bool EnPanne { get; set; }
    public int Appels { get; private set; }

    public Task<IReadOnlyList<PeakDeSaison>?> GetPeaksSoloQAsync(string riotId)
    {
        Appels++;
        if (EnPanne) throw new HttpRequestException("OP.GG en panne");
        return Task.FromResult<IReadOnlyList<PeakDeSaison>?>(Peaks.GetValueOrDefault(riotId));
    }

    public void Reset()
    {
        Peaks.Clear();
        EnPanne = false;
        Appels = 0;
    }
}
