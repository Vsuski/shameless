using Shameless.Application.Cost;

namespace Shameless.Tests.Unit;

public class ReglesDuCostTests
{
    [Theory]
    [InlineData(1, 0.40)]
    [InlineData(5, 0.1788)]
    [InlineData(10, 0.0869)]
    [InlineData(20, 0.0530)]
    [InlineData(200, 0.05)]
    public void L_amplitude_baisse_avec_les_games_notees_sans_passer_sous_0_05(int numero, double attendue) =>
        Assert.Equal((decimal)attendue, Math.Round(ReglesDuCost.Amplitude(numero), 4));

    [Theory]
    [InlineData(1, 40)]
    [InlineData(3, 50)]
    [InlineData(4.5, 57.5)]
    [InlineData(6, 65)]
    public void La_note_attendue_monte_avec_le_cost(double cost, double note) =>
        Assert.Equal((decimal)note, ReglesDuCost.NoteAttendue((decimal)cost));

    [Theory]
    [InlineData(70, true, 0.232)] // 0,4 × (0,7 × 20 / 50 + 0,3)
    [InlineData(70, false, -0.008)]
    [InlineData(50, true, 0.12)]
    [InlineData(100, false, 0.16)]
    [InlineData(0, true, -0.16)]
    [InlineData(130, true, 0.4)] // l'écart de note est borné
    [InlineData(-20, false, -0.4)]
    public void Le_gain_pese_70_pour_cent_la_note_et_30_pour_cent_le_resultat(int note, bool gagnee, double gain) =>
        Assert.Equal((decimal)gain, ReglesDuCost.Gain(1, 3m, note, gagnee));

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(3, 1.25)]
    [InlineData(4, 1.5)]
    [InlineData(12, 1.5)]
    public void Le_bonus_de_serie_commence_a_la_troisieme_et_plafonne_a_la_quatrieme(int serie, double multiplicateur)
    {
        Assert.Equal((decimal)multiplicateur, ReglesDuCost.Multiplicateur(serie, gagnee: true, 0.1m));
        Assert.Equal((decimal)multiplicateur, ReglesDuCost.Multiplicateur(serie, gagnee: false, -0.1m));
        // Un gain contraire à la série n'est jamais multiplié.
        Assert.Equal(1m, ReglesDuCost.Multiplicateur(serie, gagnee: true, -0.1m));
        Assert.Equal(1m, ReglesDuCost.Multiplicateur(serie, gagnee: false, 0.1m));
    }

    [Theory]
    [InlineData(2.44, "C")]
    [InlineData(2.45, "B")] // affiché 2,5
    [InlineData(3.49, "A")] // affiché 3,5
    [InlineData(1, "D")]
    [InlineData(5.45, "SS")]
    public void Le_tier_est_celui_du_cost_affiche(double cost, string tier) =>
        Assert.Equal(tier, ReglesDuCost.TierDuCost((decimal)cost));

    [Theory]
    [InlineData("GOLD", 4, null, null, true, 2.0)]
    [InlineData("GOLD", 4, "DIAMOND", 4, true, 2.48)] // 0,7 × 2 + 0,3 × 3,6
    [InlineData("GOLD", 4, "DIAMOND", 4, false, 2.0)] // peak ancien
    [InlineData("DIAMOND", 4, "GOLD", 4, true, 3.6)] // jamais à la baisse
    [InlineData(null, null, "DIAMOND", 4, false, 3.1)]
    [InlineData(null, null, "BRONZE", 4, true, 1)] // 0,6, minimum 1
    [InlineData(null, null, null, null, false, 1)]
    public void Le_cost_de_depart_vient_du_rang_releve_par_le_peak(
        string? tier, int? division, string? peakTier, int? peakDivision, bool recent, double cost) =>
        Assert.Equal((decimal)cost, ReglesDuCost.CostInitial(tier, division, peakTier, peakDivision, recent));

    [Fact]
    public void Le_rang_se_retrouve_depuis_un_cost_de_depart_enregistre_au_dixieme()
    {
        // Le rang actuel d'abord : 2,48 était enregistré 2,5.
        Assert.Equal(("GOLD", 4), ReglesDuCost.RangDuCostEnregistre(2.5m, "GOLD", 4, "DIAMOND", 4, true));
        // Monté Emerald depuis : le cost de départ venait de Gold IV.
        Assert.Equal(("GOLD", 4), ReglesDuCost.RangDuCostEnregistre(2.0m, "EMERALD", 1, null, null, false));
        // Un peak déclaré après la première game.
        Assert.Equal(("GOLD", 4), ReglesDuCost.RangDuCostEnregistre(2.0m, "GOLD", 4, "CHALLENGER", null, true));
        Assert.Equal((null, null), ReglesDuCost.RangDuCostEnregistre(1m, "GOLD", 4, null, null, false));
        Assert.Null(ReglesDuCost.RangDuCostEnregistre(4.5m, "GOLD", 4, null, null, false));
    }
}
