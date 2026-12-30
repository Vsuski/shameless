using Shameless.Application.Cost;
using Shameless.Application.Entities;
using Shameless.Application.Joueurs;

namespace Shameless.Tests.Unit;

/// <summary>Le Peak dans le cost de départ, puis le placement sur cinq games (ADR 0034).</summary>
public class ParcoursDuCostTests
{
    private static readonly DateOnly Mars = new(2026, 3, 1);
    private static readonly DateOnly Avril = new(2026, 4, 1);

    [Theory]
    [InlineData("GOLD", 4, "DIAMOND", 4, true, 2.5)]        // 0,7 × 2 + 0,3 × 3,6 = 2,48
    [InlineData("GOLD", 4, "DIAMOND", 4, false, 2.0)]       // peak trop ancien : le rang seul
    [InlineData("GOLD", 4, null, null, true, 2.0)]          // sans peak
    [InlineData("GOLD", 4, "UNRANKED", null, true, 2.0)]
    [InlineData("DIAMOND", 1, "GOLD", 4, true, 4.2)]        // un peak plus bas ne fait pas baisser
    [InlineData("CHALLENGER", null, "CHALLENGER", null, true, 6.0)]
    [InlineData("IRON", 1, "BRONZE", 4, true, 1.0)]         // 1,03 ; Iron est classé
    [InlineData("IRON", 1, "GOLD", 4, false, 1.0)]
    [InlineData(null, null, "DIAMOND", 4, true, 3.1)]       // non classé : peak − 0,5
    [InlineData("UNRANKED", null, "DIAMOND", 4, false, 3.1)] // même ancien
    [InlineData(null, null, "BRONZE", 4, true, 1.0)]        // plancher à 1
    [InlineData(null, null, null, null, false, 1.0)]
    public void Le_cost_de_depart_tient_compte_du_peak(
        string? tier, int? division, string? peakTier, int? peakDivision, bool recent, double attendu)
    {
        Assert.Equal((decimal)attendu, ReglesDuCost.CostInitial(tier, division, peakTier, peakDivision, recent));
    }

    [Theory]
    [InlineData("S26", true)]
    [InlineData("S25", true)]
    [InlineData("S24", false)]
    [InlineData(null, false)]
    public void Un_peak_est_recent_s_il_date_de_la_saison_courante_ou_precedente(string? saison, bool attendu)
    {
        Assert.Equal(attendu, SaisonsDePeak.EstRecente(saison, 2026));
    }

    [Theory]
    [InlineData(1, 3.4, 2.6)]
    [InlineData(2, 3.8, 2.2)]
    [InlineData(3, 4.2, 1.8)]
    [InlineData(4, 4.6, 1.4)]
    [InlineData(5, 5.0, 1.0)]
    [InlineData(6, 5.0, 1.0)] // pas de saut : la 6e game n'est que la première du mois après le placement
    public void L_amplitude_du_placement_grandit_jusqu_a_deux_points_dans_les_deux_sens(int games, double hausse, double baisse)
    {
        Assert.Equal((decimal)hausse, Parcours(3m, Serie(Mars, games, true, 100)).DuMois(Mars).Cost);
        Assert.Equal((decimal)baisse, Parcours(3m, Serie(Mars, games, false, 0)).DuMois(Mars).Cost);
        Assert.Equal(games < 5, Parcours(3m, Serie(Mars, games, true, 100)).EnPlacement);
    }

    [Fact]
    public void Le_placement_garde_70_pourcent_de_note_et_30_pourcent_de_winrate()
    {
        var cost = Parcours(3m, Serie(Mars, 5, false, 80)).DuMois(Mars);

        // 2 × 0,7 × 30 / 50 = +0,84 ; 2 × 0,3 × −1 = −0,6.
        Assert.Equal(0.84m, cost.AjustementPerformance);
        Assert.Equal(-0.6m, cost.AjustementResultats);
        Assert.Equal(3.2m, cost.Cost);
        Assert.True(cost.Evolue);
    }

    [Fact]
    public void Sans_note_le_placement_continue_et_le_cost_ne_bouge_pas_jusqu_a_la_premiere_game_notee()
    {
        var sansNote = Serie(Mars, 6, true, null);
        Assert.True(Parcours(3m, sansNote).EnPlacement);
        Assert.Equal(3m, Parcours(3m, sansNote).DuMois(Mars).Cost);

        var avecNote = Parcours(3m, [.. sansNote, Game(7, Mars, true, 50)]);
        Assert.False(avecNote.EnPlacement);
        Assert.Equal(3.6m, avecNote.DuMois(Mars).Cost); // 100 % de victoires : 2 × 0,3
    }

    [Fact]
    public void Apres_le_placement_la_regle_mensuelle_ne_compte_que_les_games_suivantes()
    {
        var placement = Serie(Mars, 5, true, 75); // 2 × (0,35 + 0,3) = 1,3
        GameJouee[] suite = [.. Enumerable.Range(6, 5).Select(id => Game(id, Mars, false, 0))];

        Assert.Equal(4.3m, Parcours(3m, placement).DuMois(Mars).Cost);
        Assert.Equal(4.3m, Parcours(3m, [.. placement, .. suite.Take(4)]).DuMois(Mars).Cost);
        Assert.Equal(3.3m, Parcours(3m, [.. placement, .. suite]).DuMois(Mars).Cost); // −1 depuis 4,3
    }

    [Fact]
    public void Un_placement_a_cheval_sur_deux_mois_donne_le_meme_cost_qu_en_un_seul()
    {
        GameJouee[] games = [Game(1, Mars, true, 80), Game(2, Mars, false, 40), Game(3, Mars, true, 90), Game(4, Avril, false, 65), Game(5, Avril, true, 70)];
        var enUnMois = Parcours(3m, games.Select(g => g with { PlayedAt = Jour(Mars, g.Id) })).DuMois(Mars);

        // Note moyenne 69, 60 % de victoires : 3 + 0,532 + 0,12 = 3,652.
        Assert.Equal(3.7m, enUnMois.Cost);

        // Mars seul : note moyenne 70, 2 victoires sur 3, amplitude 1,2 : 3 + 0,336 + 0,12 = 3,456.
        var mars = Parcours(3m, games).DuMois(Mars);
        Assert.Equal(3.5m, mars.Cost);

        PlayerMonthlyCost[] historique = [Mois(Mars, 3m, SourceDuCostDeDepart.RangSoloQ, mars.Cost)];
        var avril = new ParcoursDuCost(historique, 3m, games, sansPlacement: false).DuMois(Avril);
        Assert.Equal(enUnMois.Cost, avril.Cost);
        Assert.Equal(mars.Cost, avril.Depart.Cost);
    }

    [Fact]
    public void Un_cost_fixe_par_un_admin_devient_la_base_du_placement()
    {
        PlayerMonthlyCost[] fixe = [Mois(Avril, 4m, SourceDuCostDeDepart.FixeParAdmin, 4m)];
        GameJouee[] games = [.. Serie(Mars, 3, true, 100), Game(4, Avril, true, 100), Game(5, Avril, true, 100)];
        var parcours = new ParcoursDuCost(fixe, 2m, games, sansPlacement: false);

        // Les games de mars, déjà jugées par l'admin, ne comptent plus : deux games, amplitude 0,8.
        Assert.Equal(4.8m, parcours.DuMois(Avril).Cost);
        Assert.Equal(SourceDuCostDeDepart.FixeParAdmin, parcours.DuMois(Avril).Depart.Source);
        Assert.False(parcours.EnPlacement); // cinq games au total
    }

    [Fact]
    public void Un_placement_fini_avec_l_ancienne_regle_garde_la_regle_mensuelle()
    {
        var parcours = new ParcoursDuCost([], 3m, Serie(Mars, 5, true, 100), sansPlacement: true);

        Assert.Equal(4m, parcours.DuMois(Mars).Cost); // ±1, pas ±2
        Assert.False(parcours.EnPlacement);
    }

    [Fact]
    public void La_variation_de_chaque_game_s_additionne_jusqu_au_cost()
    {
        GameJouee[] games = [Game(1, Mars, true, 100), Game(2, Mars, false, 0), Game(3, Mars, true, null), Game(4, Mars, true, 75), Game(5, Mars, true, 75), Game(6, Mars, true, 100)];
        var parcours = Parcours(3m, games);
        var effets = parcours.EffetsParGame();

        Assert.Equal(0.4m, effets[1].Variation);
        Assert.Equal(-0.4m, effets[2].Variation);
        Assert.Equal(0m, effets[6].Variation); // après le placement, rien avant la 5e game du mois
        Assert.Equal(parcours.DuMois(Mars).Cost - 3m, effets.Values.Sum(e => e.Variation));
    }

    [Fact]
    public void Les_games_de_placement_sont_numerotees_les_suivantes_non()
    {
        int?[] Numeros(ParcoursDuCost parcours) => parcours.EffetsParGame().OrderBy(e => e.Key).Select(e => e.Value.NumeroDePlacement).ToArray();

        Assert.Equal([1, 2], Numeros(Parcours(3m, Serie(Mars, 2, true, 100))));
        Assert.Equal([1, 2, 3, 4, 5, null, null], Numeros(Parcours(3m, Serie(Mars, 7, true, 100))));
        // Sans note, le placement dure jusqu'à la première game notée.
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, null],
            Numeros(Parcours(3m, [.. Serie(Mars, 6, true, null), Game(7, Mars, true, 50), Game(8, Mars, true, 50)])));
    }

    [Fact]
    public void Une_game_d_un_mois_sans_cost_calcule_n_a_pas_de_variation()
    {
        Assert.Empty(new ParcoursDuCost([], 3m, Serie(Mars, 2, true, 100), sansPlacement: false).EffetsParGame());
    }

    private static ParcoursDuCost Parcours(decimal costInitial, IEnumerable<GameJouee> games) =>
        new([Mois(Mars, costInitial, SourceDuCostDeDepart.RangSoloQ, costInitial)], costInitial, games, sansPlacement: false);

    private static PlayerMonthlyCost Mois(DateOnly mois, decimal depart, SourceDuCostDeDepart source, decimal final) =>
        new() { Month = mois.ToDateTime(TimeOnly.MinValue), CostDeDepart = depart, SourceDuCostDeDepart = source, FinalCost = final };

    private static GameJouee[] Serie(DateOnly mois, int nombre, bool gagnee, int? note) =>
        [.. Enumerable.Range(1, nombre).Select(id => Game(id, mois, gagnee, note))];

    private static GameJouee Game(int id, DateOnly mois, bool gagnee, int? note) => new(id, Jour(mois, id), new GameDuMois(gagnee, note));

    private static DateTime Jour(DateOnly mois, int jour) => mois.AddDays(jour).ToDateTime(TimeOnly.MinValue);
}
