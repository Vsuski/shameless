using Shameless.Application.Cost;
using Shameless.Application.Entities;

namespace Shameless.Tests.Unit;

public class ParcoursDuCostTests
{
    private static readonly DateTime Mars = new(2026, 3, 1, 20, 0, 0);
    private static readonly DateTime Avril = new(2026, 4, 1, 20, 0, 0);

    private static GameJouee Game(int id, bool gagnee, int? note, DateTime? debut = null) =>
        new(id, (debut ?? Mars).AddHours(id), gagnee, note);

    private static ParcoursDuCost Rejouer(decimal depart, IEnumerable<GameJouee> games, params PlayerMonthlyCost[] historique) =>
        ParcoursDuCost.Rejouer(1, depart, historique, games);

    [Fact]
    public void Chaque_game_part_du_cost_de_la_precedente_au_centieme()
    {
        var parcours = Rejouer(3m, [Game(1, true, 70), Game(2, false, 40)]);

        // 0,4 × 0,58 = 0,232 ; puis 0,3226 × (0,7 × (40 − 51,15) / 50 − 0,3) = −0,147.
        Assert.Equal([(3m, 3.23m, 0.23m), (3.23m, 3.08m, -0.15m)], parcours.Gains.Select(g => (g.CostAvant, g.CostApres, g.Gain)));
        Assert.Equal(3.08m, parcours.Cost);
        Assert.True(parcours.EnPlacement);
    }

    [Fact]
    public void L_ordre_est_celui_du_lancement_pas_celui_de_la_liste()
    {
        GameJouee[] games = [Game(1, true, 90), Game(2, false, 20), Game(3, true, 60)];
        Assert.Equal(Rejouer(3m, games).Cost, Rejouer(3m, games.Reverse()).Cost);
        Assert.Equal([1, 2, 3], Rejouer(3m, games.Reverse()).Gains.Select(g => g.GameId));
    }

    [Fact]
    public void Une_game_sans_note_ne_change_rien_ni_au_compte_ni_a_la_serie()
    {
        var avec = Rejouer(3m, [Game(1, true, 60), Game(2, false, null), Game(3, true, 60), Game(4, false, null), Game(5, true, 60)]);
        var sans = Rejouer(3m, [Game(1, true, 60), Game(3, true, 60), Game(5, true, 60)]);

        Assert.Equal(sans.Cost, avec.Cost);
        Assert.Equal([1, 2, 3], avec.Gains.Select(g => g.Numero));
        Assert.Equal(1.25m, avec.Gains[2].Multiplicateur);
        Assert.Equal((5, 3), (avec.Mois[0].GamesPlayed, avec.Mois[0].Wins));
    }

    [Fact]
    public void Une_serie_continue_d_un_mois_a_l_autre_et_s_arrete_au_premier_resultat_inverse()
    {
        var parcours = Rejouer(3m, [
            Game(1, true, 60), Game(2, true, 60), Game(1, true, 60, Avril), Game(2, true, 60, Avril), Game(3, true, 60, Avril),
            Game(4, false, 40, Avril), Game(5, false, 40, Avril), Game(6, false, 40, Avril)]);

        Assert.Equal([1, 2, 3, 4, 5, 1, 2, 3], parcours.Gains.Select(g => g.Serie));
        Assert.Equal([1m, 1m, 1.25m, 1.5m, 1.5m, 1m, 1m, 1.25m], parcours.Gains.Select(g => g.Multiplicateur));
    }

    [Fact]
    public void Le_bonus_multiplie_le_gain_et_se_voit_a_cote_du_gain_sans_bonus()
    {
        var troisieme = Rejouer(3m, [Game(1, true, 50), Game(2, true, 50), Game(3, true, 50)]).Gains[2];

        var brut = ReglesDuCost.Gain(3, troisieme.CostAvant, 50, true);
        Assert.Equal(Math.Round(brut, 2), troisieme.GainSansBonus);
        Assert.Equal(Math.Round(troisieme.CostAvant + brut * 1.25m, 2), troisieme.CostApres);
        Assert.True(troisieme.Gain > troisieme.GainSansBonus);
    }

    [Fact]
    public void Une_victoire_qui_fait_perdre_des_points_n_a_pas_de_bonus_mais_la_serie_continue()
    {
        var parcours = Rejouer(3m, [Game(1, true, 60), Game(2, true, 60), Game(3, true, 0), Game(4, true, 60)]);

        Assert.Equal((3, 1m), (parcours.Gains[2].Serie, parcours.Gains[2].Multiplicateur));
        Assert.True(parcours.Gains[2].Gain < 0);
        Assert.Equal((4, 1.5m), (parcours.Gains[3].Serie, parcours.Gains[3].Multiplicateur));
    }

    [Theory]
    [InlineData(5.9, true, 100, 6)]
    [InlineData(1.1, false, 0, 1)]
    public void Le_cost_reste_entre_1_et_6_et_le_gain_est_celui_vraiment_recu(double depart, bool gagnee, int note, double cost)
    {
        var gain = Rejouer((decimal)depart, [Game(1, gagnee, note)]).Gains.Single();
        Assert.Equal((decimal)cost, gain.CostApres);
        Assert.Equal((decimal)cost - (decimal)depart, gain.Gain);
    }

    [Fact]
    public void Le_placement_finit_a_la_cinquieme_game_notee()
    {
        var games = Enumerable.Range(1, 6).Select(i => Game(i, true, i == 2 ? null : 50)).ToList();
        Assert.True(Rejouer(3m, games.Take(5)).EnPlacement);

        var fini = Rejouer(3m, games.Append(Game(7, true, 50)));
        Assert.False(fini.EnPlacement);
        Assert.Equal([1, 2, 3, 4, 5, null], fini.Gains.Select(g => g.NumeroDePlacement));
    }

    [Fact]
    public void Un_cost_fixe_par_un_admin_est_la_base_a_partir_de_son_mois()
    {
        var parcours = Rejouer(2m, [Game(1, true, 80), Game(1, true, 50, Avril)],
            new PlayerMonthlyCost { Month = Avril.Date, CostDeDepart = 4m, SourceDuCostDeDepart = SourceDuCostDeDepart.FixeParAdmin });

        Assert.Equal((2m, 4m), (parcours.Gains[0].CostAvant, parcours.Gains[1].CostAvant));
        Assert.Equal(2, parcours.Gains[1].Numero); // le compte des games, lui, continue
        Assert.Equal((4m, SourceDuCostDeDepart.FixeParAdmin), (parcours.Mois[1].CostDeDepart, parcours.Mois[1].SourceDuCostDeDepart));
    }

    [Fact]
    public void Un_mois_repris_sans_game_notee_donne_son_cost_final()
    {
        var repris = new PlayerMonthlyCost { Month = Mars.Date, FinalCost = 4.2m };

        var parcours = Rejouer(2m, [Game(1, true, null), Game(1, true, 50, Avril)], repris);
        Assert.Equal(4.2m, Assert.Single(parcours.Gains).CostAvant);
        // Sa ligne n'est pas réécrite.
        Assert.Equal((Avril.Date, SourceDuCostDeDepart.MoisPrecedent),
            (Assert.Single(parcours.Mois).Month, parcours.Mois[0].SourceDuCostDeDepart));

        // Avec une game notée, le mois se rejoue.
        Assert.Equal(2m, Rejouer(2m, [Game(1, true, 50)], repris).Gains.Single().CostAvant);
    }

    [Fact]
    public void Chaque_mois_repart_du_cost_final_du_precedent()
    {
        var parcours = Rejouer(3m, [Game(1, true, 80), Game(2, false, 60), Game(1, true, 70, Avril)]);

        Assert.Equal((3m, SourceDuCostDeDepart.RangSoloQ, 70m), (parcours.Mois[0].CostDeDepart, parcours.Mois[0].SourceDuCostDeDepart, parcours.Mois[0].NoteMoyenne));
        Assert.Equal((parcours.Mois[0].FinalCost, SourceDuCostDeDepart.MoisPrecedent), (parcours.Mois[1].CostDeDepart, parcours.Mois[1].SourceDuCostDeDepart));
        Assert.Equal(parcours.Cost, parcours.Mois[1].FinalCost);
    }
}
