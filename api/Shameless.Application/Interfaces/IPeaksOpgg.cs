using Shameless.Application.Joueurs;

namespace Shameless.Application.Interfaces;

/// <summary>Les peaks de SoloQ vus par OP.GG : l'API Riot ne donne que le rang actuel (ADR 0036).</summary>
public interface IPeaksOpgg
{
    /// <summary>
    /// Un peak par saison connue, vide si le compte n'en a pas ; null si OP.GG ne connaît pas le compte. Lève une
    /// exception quand OP.GG échoue ou répond dans un format inconnu.
    /// </summary>
    Task<IReadOnlyList<PeakDeSaison>?> GetPeaksSoloQAsync(string riotId);
}
