using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shameless.Application.Services;
using Shameless.Infrastructure.Migrations;
using Shameless.Tests.Integration.Infrastructure;
using static Shameless.Tests.Integration.Infrastructure.RapportsDeTest;

namespace Shameless.Tests.Integration;

/// <summary>Le Peak dans le cost de départ et le placement sur cinq games (ADR 0034). A1 est noté 79 à chaque game notée.</summary>
public class PlacementTests(ApiFactory factory) : IntegrationTest(factory)
{
    private static readonly DateTimeOffset Mars = new(2026, 3, 10, 20, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Avril = new(2026, 4, 7, 20, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("GOLD", "S26", 2.5)] // 0,7 × 2 + 0,3 × 3,6 = 2,48
    [InlineData("GOLD", "S25", 2.5)]
    [InlineData("GOLD", "S24", 2.0)]
    [InlineData("MASTER", "S26", 4.8)] // un peak plus bas ne fait pas baisser
    [InlineData(null, "S26", 3.1)]     // non classé : 3,6 − 0,5
    [InlineData(null, "S24", 3.1)]
    public async Task Changer_le_peak_met_a_jour_le_cost_tant_qu_aucune_game_n_est_terminee(string? tier, string saison, double attendu)
    {
        var (client, admin) = Clients(Mars);
        var id = await CreatePlayerAsync(client, "Chloe", tier ?? "GOLD");
        if (tier is null)
            await EnBaseAsync(db => db.Players.ExecuteUpdateAsync(s => s
                .SetProperty(p => p.RankTier, (string?)null).SetProperty(p => p.RankDivision, (int?)null).SetProperty(p => p.CurrentCost, 1m), Ct));
        var sansPeak = await CostActuelAsync(client, id);

        await PeakAsync(admin, id, "DIAMOND", saison);

        Assert.Equal((decimal)attendu, await CostActuelAsync(client, id));
        Assert.Equal((decimal)attendu, (await CostAsync(client, id)).GetProperty("costDeDepart").GetDecimal());

        await ReadJsonAsync(await admin.DeleteAsync($"/players/{id}/peak", Ct));
        Assert.Equal(sansPeak, await CostActuelAsync(client, id));
    }

    [Fact]
    public async Task Le_joueur_qui_change_son_propre_peak_met_aussi_son_cost_a_jour()
    {
        var client = Factory.CreateSignedInClient(discordId: "2003");
        var id = await CreatePlayerAsync(client, "Chloe");
        await ReadJsonAsync(await client.PostAsJsonAsync("/players/link", new { playerId = id }, Ct));

        await ReadJsonAsync(await client.PostAsJsonAsync("/players/peak",
            new { peakTier = "DIAMOND", peakDivision = 4, peakSeason = $"S{Factory.Clock.GetUtcNow().Year % 100}", peakLp = 0 }, Ct));

        Assert.Equal(2.5m, await CostActuelAsync(client, id));
    }

    [Fact]
    public async Task Le_cost_de_depart_est_fige_a_la_premiere_game_terminee_et_se_libere_si_elle_est_supprimee()
    {
        var (client, admin) = Clients(Mars);
        var serie = await CreateSerieAsync(client, format: 5);
        var a1 = serie.TeamA[0];
        await PeakAsync(admin, a1, "DIAMOND", "S26");
        await PlayGameAsync(client, serie.SeriesId);
        await PeakAsync(admin, a1, "MASTER", "S26"); // game lancée, pas terminée : 1,4 + 1,44 = 2,84
        Assert.Equal(2.8m, await CostActuelAsync(client, a1));

        var game = await TerminerAsync(client, serie.SeriesId, "A");
        var apres = await CostActuelAsync(client, a1);
        await PeakAsync(admin, a1, "CHALLENGER", "S26");

        Assert.Equal(3.1m, apres); // 2,8 + 0,4 × 0,706
        Assert.Equal(3.1m, await CostActuelAsync(client, a1));
        Assert.Equal(2.8m, (await CostAsync(client, a1)).GetProperty("costDeDepart").GetDecimal());

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/games/{game}", Ct)).StatusCode);
        Assert.Equal(3.2m, await CostActuelAsync(client, a1)); // 0,7 × 2 + 0,3 × 6
        await PeakAsync(admin, a1, "DIAMOND", "S26");
        Assert.Equal(2.5m, await CostActuelAsync(client, a1));
    }

    [Fact]
    public async Task Changer_le_peak_ne_touche_pas_un_cost_fixe_par_un_admin()
    {
        var (client, admin) = Clients(Mars);
        var id = await CreatePlayerAsync(client, "Chloe");
        await ReadJsonAsync(await admin.PutAsJsonAsync($"/players/{id}/cost", new { cost = 4m }, Ct));

        await PeakAsync(admin, id, "CHALLENGER", "S26");

        Assert.Equal(4m, await CostActuelAsync(client, id));
    }

    [Fact]
    public async Task Le_cost_bouge_des_la_premiere_game_et_ne_saute_pas_a_la_sixieme()
    {
        var (client, _) = Clients(Mars);
        var serie = await CreateSerieAsync(client, format: 5);
        var costs = new List<decimal>();
        var seriesId = serie.SeriesId;
        for (var i = 0; i < 6; i++)
        {
            if (i is 3 or 5) seriesId = await RevancheAsync(client, seriesId);
            await JouerAsync(client, seriesId, "A");
            costs.Add(await CostActuelAsync(client, serie.TeamA[0]));
            Assert.Equal(i < 4, (await JoueurAsync(client, serie.TeamA[0])).GetProperty("isPlacement").GetBoolean());
        }

        // 0,706 (note 79, 100 % de victoires) × 0,4, 0,8, 1,2, 1,6 puis 2.
        Assert.Equal([2.3m, 2.6m, 2.8m, 3.1m, 3.4m, 3.4m], costs);
    }

    [Fact]
    public async Task Un_placement_a_cheval_sur_deux_mois_se_calcule_d_un_bloc_et_suit_la_correction_d_une_ancienne_game()
    {
        var (client, admin) = Clients(Mars);
        var serie = await CreateSerieAsync(client, format: 5);
        var a1 = serie.TeamA[0];
        var premiere = await JouerAsync(client, serie.SeriesId, "B");
        await JouerAsync(client, serie.SeriesId, "A");
        await JouerAsync(client, serie.SeriesId, "A");
        Factory.Clock.SetUtcNow(Avril);
        await JouerAsync(client, serie.SeriesId, "B");
        await JouerAsync(client, serie.SeriesId, "A");

        // Le même cost qu'en un seul mois : 2 + 2 × (0,406 + 0,06) = 2,932.
        Assert.Equal(2.9m, await CostActuelAsync(client, a1));
        Assert.Equal([(2m, 2.6m, 3), (2.6m, 2.9m, 2)], await HistoriqueAsync(client, a1));
        Assert.False((await JoueurAsync(client, a1)).GetProperty("isPlacement").GetBoolean());

        // La première game de mars passe en victoire : 4 sur 5, 2 + 2 × (0,406 + 0,18) = 3,172.
        await ReadJsonAsync(await admin.PutAsJsonAsync($"/games/{premiere}/correction", new { winner = "A" }, Ct));
        Assert.Equal([(2m, 2.8m, 3), (2.8m, 3.2m, 2)], await HistoriqueAsync(client, a1));
        Assert.Equal(3.2m, await CostActuelAsync(client, a1));

        // Elle disparaît : quatre games, 3 victoires, le placement reprend. 2 + 1,6 × (0,406 + 0,15) = 2,89.
        await admin.DeleteAsync($"/games/{premiere}", Ct);
        Assert.Equal(2.9m, await CostActuelAsync(client, a1));
        Assert.True((await JoueurAsync(client, a1)).GetProperty("isPlacement").GetBoolean());
    }

    [Fact]
    public async Task Un_cost_fixe_par_un_admin_pendant_le_placement_devient_sa_base()
    {
        var (client, admin) = Clients(Mars);
        var serie = await CreateSerieAsync(client, format: 5);
        var a1 = serie.TeamA[0];
        foreach (var gagnante in new[] { "A", "B", "B" })
            await JouerAsync(client, serie.SeriesId, gagnante);
        Factory.Clock.SetUtcNow(Avril);
        await ReadJsonAsync(await admin.PutAsJsonAsync($"/players/{a1}/cost", new { cost = 4m }, Ct));
        Assert.Equal(4m, await CostActuelAsync(client, a1));

        // Seule la game d'avril compte dans le calcul : 4 + 0,4 × 0,706.
        await JouerAsync(client, serie.SeriesId, "A");
        Assert.Equal(4.3m, await CostActuelAsync(client, a1));

        // Le compteur, lui, ne repart pas : cinquième game au total, le placement finit.
        await JouerAsync(client, serie.SeriesId, "A");
        Assert.Equal(4.6m, await CostActuelAsync(client, a1));
        Assert.False((await JoueurAsync(client, a1)).GetProperty("isPlacement").GetBoolean());
    }

    [Fact]
    public async Task La_fiche_donne_les_points_gagnes_ou_perdus_a_chaque_game()
    {
        var (client, _) = Clients(Mars);
        var serie = await CreateSerieAsync(client, format: 5);
        foreach (var gagnante in new[] { "A", "B" })
            await JouerAsync(client, serie.SeriesId, gagnante);
        Factory.Clock.SetUtcNow(Avril);
        await JouerAsync(client, serie.SeriesId, "A");

        var fiche = await ReadJsonAsync(await client.GetAsync($"/players/{serie.TeamA[0]}/fiche", Ct));
        var variations = fiche.GetProperty("games").EnumerateArray().Select(g => g.GetProperty("variationDuCost").GetDecimal()).Reverse().ToList();

        // 2 → 2,3 (0,28) → 2,3 (0,325) → 2,6 (1,2 × 0,506 = 0,607).
        Assert.Equal([0.3m, 0m, 0.3m], variations);
        Assert.Equal([3, 2, 1], fiche.GetProperty("games").EnumerateArray().Select(g => g.GetProperty("numeroDePlacement").GetInt32()));
        Assert.Equal(await CostActuelAsync(client, serie.TeamA[0]), 2m + variations.Sum());
    }

    [Fact]
    public async Task Un_placement_fini_avant_la_nouvelle_regle_garde_son_cost_meme_apres_une_correction()
    {
        var (client, admin) = Clients(Mars);
        var serie = await CreateSerieAsync(client, format: 5);
        var a1 = serie.TeamA[0];
        var games = new List<int>();
        foreach (var gagnante in new[] { "A", "A", "B", "B", "A" })
            games.Add(await JouerAsync(client, serie.SeriesId, gagnante));
        // L'état que laisse la migration : placé à ±1, 2 + 0,466 = 2,5.
        await EnBaseAsync(db => db.Players.Where(p => p.Id == a1).ExecuteUpdateAsync(s => s
            .SetProperty(p => p.PlacementAncienneRegle, true).SetProperty(p => p.CurrentCost, 2.5m), Ct));
        await EnBaseAsync(db => db.PlayerMonthlyCosts.Where(m => m.PlayerId == a1)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.FinalCost, 2.5m), Ct));

        await RecalculerLesPlacementsAsync();
        Assert.Equal(2.5m, await CostActuelAsync(client, a1));

        await ReadJsonAsync(await admin.PutAsJsonAsync($"/games/{games[2]}/correction", new { winner = "A" }, Ct));
        Assert.Equal(2.6m, await CostActuelAsync(client, a1)); // 2 + 0,586, à ±1

        await admin.DeleteAsync($"/games/{games[4]}", Ct);
        Assert.False((await JoueurAsync(client, a1)).GetProperty("isPlacement").GetBoolean());
    }

    [Fact]
    public async Task Au_demarrage_les_joueurs_encore_en_placement_recoivent_leur_nouveau_cost()
    {
        var (client, _) = Clients(Mars);
        var serie = await CreateSerieAsync(client, format: 5);
        var a1 = serie.TeamA[0];
        var sansGame = await CreatePlayerAsync(client, "Chloe");
        await JouerAsync(client, serie.SeriesId, "A");
        await JouerAsync(client, serie.SeriesId, "A");
        Factory.Clock.SetUtcNow(Avril);
        await JouerAsync(client, serie.SeriesId, "A");
        // L'état d'avant : rien n'a bougé sous cinq games dans le mois, le peak ne comptait pas.
        await EnBaseAsync(db => db.Players.ExecuteUpdateAsync(s => s.SetProperty(p => p.CurrentCost, 2m), Ct));
        await EnBaseAsync(db => db.PlayerMonthlyCosts.ExecuteUpdateAsync(s => s.SetProperty(m => m.FinalCost, 2m).SetProperty(m => m.CostDeDepart, 2m), Ct));
        await EnBaseAsync(db => db.Players.Where(p => p.Id == sansGame).ExecuteUpdateAsync(s => s
            .SetProperty(p => p.PeakTier, "DIAMOND").SetProperty(p => p.PeakDivision, 4).SetProperty(p => p.PeakSeason, "S25"), Ct));

        for (var i = 0; i < 2; i++) // relancé, il ne change plus rien
        {
            await RecalculerLesPlacementsAsync();
            Assert.Equal([(2m, 2.6m, 2), (2.6m, 2.8m, 1)], await HistoriqueAsync(client, a1));
            Assert.Equal(2.8m, await CostActuelAsync(client, a1));
            Assert.Equal(2.5m, await CostActuelAsync(client, sansGame));
        }
    }

    [Fact]
    public async Task La_migration_fait_passer_les_joueurs_deja_places_a_la_nouvelle_regle_peak_compris()
    {
        var (client, admin) = Clients(Mars);
        var serie = await CreateSerieAsync(client, format: 5);
        int a1 = serie.TeamA[0], b1 = serie.TeamB[0];
        foreach (var gagnante in new[] { "A", "A", "B", "B", "A" })
            await JouerAsync(client, serie.SeriesId, gagnante);
        // Placés à ±1 avant l'ADR 0034 : 2 + 0,466 = 2,5.
        await EnBaseAsync(db => db.Players.ExecuteUpdateAsync(s => s
            .SetProperty(p => p.PlacementAncienneRegle, true).SetProperty(p => p.CurrentCost, 2.5m), Ct));
        await EnBaseAsync(db => db.PlayerMonthlyCosts.ExecuteUpdateAsync(s => s.SetProperty(m => m.FinalCost, 2.5m), Ct));
        await PeakAsync(admin, a1, "DIAMOND", "S26");
        Factory.Clock.SetUtcNow(Avril);
        await ReadJsonAsync(await admin.PutAsJsonAsync($"/players/{b1}/cost", new { cost = 4m }, Ct));
        await JouerAsync(client, await RevancheAsync(client, serie.SeriesId), "A");
        Assert.Equal(2.5m, await CostActuelAsync(client, a1));

        await EnBaseAsync(db => db.Database.ExecuteSqlRawAsync(RecalculDesJoueursPlaces.Requete, Ct));
        await RecalculerLesPlacementsAsync();

        // Départ 2,5 avec le peak, puis 2 × 0,466.
        Assert.Equal([(2.5m, 3.4m, 5), (3.4m, 3.4m, 1)], await HistoriqueAsync(client, a1));
        Assert.Equal(3.4m, await CostActuelAsync(client, a1));
        Assert.Equal(4m, await CostActuelAsync(client, b1)); // fixé par un admin
        await using var db = Factory.CreateDbContext();
        Assert.False(await db.Players.AnyAsync(p => p.IsPlacement || p.PlacementAncienneRegle, Ct));
    }

    private int _rapports;

    /// <summary>Les sessions sont ouvertes avant de déplacer l'horloge : elles expireraient.</summary>
    private (HttpClient Client, HttpClient Admin) Clients(DateTimeOffset date)
    {
        var clients = (Factory.CreateSignedInClient(), Factory.CreateAdminClient());
        Factory.Clock.SetUtcNow(date);
        return clients;
    }

    private async Task<int> JouerAsync(HttpClient client, int seriesId, string gagnante)
    {
        await PlayGameAsync(client, seriesId, teamASide: "blue");
        return await TerminerAsync(client, seriesId, gagnante);
    }

    /// <summary>Termine la game en attente par un rapport noté ; renvoie son id.</summary>
    private async Task<int> TerminerAsync(HttpClient client, int seriesId, string gagnante)
    {
        var code = await CodeCompanionAsync(client, seriesId);
        await ReadJsonAsync(await EnvoyerRapportAsync(code, Rapport($"EUW1_9672{_rapports++:D5}", "blue", gagnante,
            statsDe: CostMensuelTests.StatsNotees, donnees: new { gameMode = "CLASSIC" })));
        return (await ReadJsonAsync(await client.GetAsync($"/series/{seriesId}", Ct))).GetProperty("games")
            .EnumerateArray().Max(g => g.GetProperty("id").GetInt32());
    }

    private async Task<int> RevancheAsync(HttpClient client, int seriesId) =>
        (await ReadJsonAsync(await client.PostAsJsonAsync($"/series/{seriesId}/rematch", new { format = 3, fearless = false }, Ct)))
            .GetProperty("seriesId").GetInt32();

    private static async Task PeakAsync(HttpClient admin, int playerId, string tier, string saison) =>
        await ReadJsonAsync(await admin.PostAsJsonAsync($"/players/{playerId}/peak",
            new { peakTier = tier, peakDivision = 4, peakSeason = saison, peakLp = 0 }, Ct));

    private static async Task<JsonElement> JoueurAsync(HttpClient client, int playerId) =>
        await ReadJsonAsync(await client.GetAsync($"/players/{playerId}", Ct));

    private static async Task<decimal> CostActuelAsync(HttpClient client, int playerId) =>
        (await JoueurAsync(client, playerId)).GetProperty("currentCost").GetDecimal();

    private static async Task<JsonElement> CostAsync(HttpClient client, int playerId) =>
        await ReadJsonAsync(await client.GetAsync($"/players/{playerId}/cost", Ct));

    private static async Task<List<(decimal Depart, decimal Cost, int Games)>> HistoriqueAsync(HttpClient client, int playerId) =>
        (await ReadJsonAsync(await client.GetAsync($"/players/{playerId}/cost/historique", Ct))).GetProperty("mois").EnumerateArray()
            .Select(m => (m.GetProperty("costDeDepart").GetDecimal(), m.GetProperty("cost").GetDecimal(), m.GetProperty("gamesTerminees").GetInt32()))
            .ToList();

    private async Task EnBaseAsync(Func<Shameless.Infrastructure.Data.AppDbContext, Task> ecrire)
    {
        await using var db = Factory.CreateDbContext();
        await ecrire(db);
    }

    private async Task RecalculerLesPlacementsAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<CostCalculationService>().RecalculerLesPlacementsAsync();
    }
}
