using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shameless.Api.Startup;
using Shameless.Tests.Integration.Infrastructure;
using static Shameless.Tests.Integration.Infrastructure.RapportsDeTest;

namespace Shameless.Tests.Integration;

/// <summary>Le Peak dans le cost de départ et le placement sur cinq games notées (ADR 0035). A1 est noté 79 à chaque game notée.</summary>
public class PlacementTests(ApiFactory factory) : IntegrationTest(factory)
{
    private static readonly DateTimeOffset Mars = new(2026, 3, 10, 20, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Avril = new(2026, 4, 7, 20, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("GOLD", "S26", 2.48)] // 0,7 × 2 + 0,3 × 3,6
    [InlineData("GOLD", "S25", 2.48)]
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

        Assert.Equal(2.48m, await CostActuelAsync(client, id));
    }

    [Fact]
    public async Task Le_peak_compte_jusqu_a_la_fin_du_placement_et_le_rang_est_fige_a_la_premiere_game()
    {
        var (client, admin) = Clients(Mars);
        var serie = await CreateSerieAsync(client, format: 5);
        var a1 = serie.TeamA[0];
        await JouerAsync(client, serie.SeriesId, "A");
        Assert.Equal(2.31m, await CostActuelAsync(client, a1));

        // Monté Challenger depuis : le départ garde Gold IV. Le peak, lui, compte encore, et la game est rejouée.
        await EnBaseAsync(db => db.Players.Where(p => p.Id == a1).ExecuteUpdateAsync(s => s.SetProperty(p => p.RankTier, "CHALLENGER"), Ct));
        await PeakAsync(admin, a1, "DIAMOND", "S26");
        Assert.Equal(2.48m, (await CostAsync(client, a1)).GetProperty("costDeDepart").GetDecimal());
        Assert.Equal(2.78m, await CostActuelAsync(client, a1));

        foreach (var gagnante in new[] { "A", "B", "B", "A" })
            await JouerAsync(client, serie.SeriesId, gagnante);
        Assert.Equal(3.19m, await CostActuelAsync(client, a1));

        await PeakAsync(admin, a1, "CHALLENGER", "S26");
        Assert.Equal(3.19m, await CostActuelAsync(client, a1));
    }

    [Fact]
    public async Task Sans_plus_aucune_game_notee_le_cost_de_depart_suit_a_nouveau_le_rang()
    {
        var (client, admin) = Clients(Mars);
        var serie = await CreateSerieAsync(client, format: 5);
        var a1 = serie.TeamA[0];
        var game = await JouerAsync(client, serie.SeriesId, "A");

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/games/{game}", Ct)).StatusCode);

        Assert.Equal(2m, await CostActuelAsync(client, a1));
        await PeakAsync(admin, a1, "DIAMOND", "S26");
        Assert.Equal(2.48m, await CostActuelAsync(client, a1));
    }

    [Fact]
    public async Task Une_game_sans_note_ne_compte_pas_dans_le_placement()
    {
        var (client, admin) = Clients(Mars);
        var serie = await CreateSerieAsync(client, format: 5);
        var a1 = serie.TeamA[0];
        await PlayAndWinAsync(client, serie.SeriesId, "A");

        Assert.Equal(2m, await CostActuelAsync(client, a1));
        Assert.Equal(0, (await CostAsync(client, a1)).GetProperty("gamesNotees").GetInt32());
        await PeakAsync(admin, a1, "DIAMOND", "S26"); // le rang n'est pas encore figé non plus
        Assert.Equal(2.48m, await CostActuelAsync(client, a1));

        var games = (await FicheAsync(client, a1)).GetProperty("games").EnumerateArray();
        Assert.Equal(JsonValueKind.Null, Assert.Single(games).GetProperty("cost").ValueKind);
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
    public async Task Le_cost_bouge_a_chaque_game_avec_un_bonus_de_serie_a_partir_de_la_troisieme()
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

        Assert.Equal([2.31m, 2.55m, 2.79m, 3.02m, 3.21m, 3.37m], costs);
        var gains = await GainsAsync(client, serie.TeamA[0]);
        Assert.Equal([1m, 1m, 1.25m, 1.5m, 1.5m, 1.5m], gains.Select(g => g.GetProperty("multiplicateur").GetDecimal()));
        Assert.Equal([1, 2, 3, 4, 5, null], gains.Select(NumeroDePlacement));
        Assert.Equal((0.19m, 0.24m), (gains[2].GetProperty("gainSansBonus").GetDecimal(), gains[2].GetProperty("gain").GetDecimal()));
    }

    [Fact]
    public async Task Corriger_ou_supprimer_une_ancienne_game_rejoue_les_suivantes()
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
        Assert.Equal([(2m, 2.52m, 3), (2.52m, 2.68m, 2)], await HistoriqueAsync(client, a1));
        Assert.False((await JoueurAsync(client, a1)).GetProperty("isPlacement").GetBoolean());

        // La première game de mars passe en victoire : la troisième devient la fin d'une série de trois.
        await ReadJsonAsync(await admin.PutAsJsonAsync($"/games/{premiere}/correction", new { winner = "A" }, Ct));
        Assert.Equal([(2m, 2.79m, 3), (2.79m, 2.95m, 2)], await HistoriqueAsync(client, a1));
        Assert.Equal(2.95m, await CostActuelAsync(client, a1));

        // Elle disparaît : quatre games, le placement reprend.
        await admin.DeleteAsync($"/games/{premiere}", Ct);
        Assert.Equal(2.75m, await CostActuelAsync(client, a1));
        Assert.True((await JoueurAsync(client, a1)).GetProperty("isPlacement").GetBoolean());
        Assert.Equal([1, 2, 3, 4], (await GainsAsync(client, a1)).Select(NumeroDePlacement));
    }

    [Fact]
    public async Task Une_game_ne_renote_pas_celles_d_avant()
    {
        var (client, _) = Clients(Mars);
        var serie = await CreateSerieAsync(client, format: 5);
        var a1 = serie.TeamA[0];
        var premiere = await JouerAsync(client, serie.SeriesId, "A");
        // Comme si le barème de la note avait changé depuis : la première game garde celle qui a servi.
        await EnBaseAsync(db => db.GainsDeCost.Where(g => g.PlayerId == a1 && g.GameId == premiere)
            .ExecuteUpdateAsync(s => s.SetProperty(g => g.Note, 45), Ct));
        Factory.Clock.SetUtcNow(Mars.AddHours(1));

        await JouerAsync(client, serie.SeriesId, "A");

        Assert.Equal([45, 79], (await GainsAsync(client, a1)).Select(g => g.GetProperty("note").GetInt32()));
    }

    [Fact]
    public async Task Un_cost_fixe_par_un_admin_devient_la_base_a_partir_de_son_mois()
    {
        var (client, admin) = Clients(Mars);
        var serie = await CreateSerieAsync(client, format: 5);
        var a1 = serie.TeamA[0];
        foreach (var gagnante in new[] { "A", "B", "B" })
            await JouerAsync(client, serie.SeriesId, gagnante);
        Factory.Clock.SetUtcNow(Avril);
        await ReadJsonAsync(await admin.PutAsJsonAsync($"/players/{a1}/cost", new { cost = 4m }, Ct));
        Assert.Equal(4m, await CostActuelAsync(client, a1));

        // Le compte des games ne repart pas : la game d'avril est la quatrième.
        await JouerAsync(client, serie.SeriesId, "A");
        Assert.Equal(4.14m, await CostActuelAsync(client, a1));
        await JouerAsync(client, serie.SeriesId, "A");
        Assert.Equal(4.25m, await CostActuelAsync(client, a1));
        Assert.False((await JoueurAsync(client, a1)).GetProperty("isPlacement").GetBoolean());
    }

    [Fact]
    public async Task La_fiche_detaille_le_gain_de_chaque_game()
    {
        var (client, _) = Clients(Mars);
        var serie = await CreateSerieAsync(client, format: 5);
        foreach (var gagnante in new[] { "A", "B" })
            await JouerAsync(client, serie.SeriesId, gagnante);
        Factory.Clock.SetUtcNow(Avril);
        await JouerAsync(client, serie.SeriesId, "A");

        var gains = await GainsAsync(client, serie.TeamA[0]);

        Assert.Equal([(2m, 2.31m, 0.31m), (2.31m, 2.36m, 0.05m), (2.36m, 2.56m, 0.20m)], gains.Select(g =>
            (g.GetProperty("costAvant").GetDecimal(), g.GetProperty("costApres").GetDecimal(), g.GetProperty("gain").GetDecimal())));
        Assert.Equal((79, 45m), (gains[0].GetProperty("note").GetInt32(), gains[0].GetProperty("noteAttendue").GetDecimal()));
    }

    [Fact]
    public async Task Au_deploiement_toutes_les_games_sont_rejouees_une_seule_fois()
    {
        var (client, admin) = Clients(Mars);
        var serie = await CreateSerieAsync(client, format: 5);
        int a1 = serie.TeamA[0], a2 = serie.TeamA[1], b1 = serie.TeamB[0], b2 = serie.TeamB[1];
        foreach (var gagnante in new[] { "A", "A", "B", "B", "A" })
            await JouerAsync(client, serie.SeriesId, gagnante);
        Factory.Clock.SetUtcNow(Avril);
        await ReadJsonAsync(await admin.PutAsJsonAsync($"/players/{b1}/cost", new { cost = 4m }, Ct));
        await JouerAsync(client, await RevancheAsync(client, serie.SeriesId), "A");
        await CommeAvantLaMigrationAsync();
        await EnBaseAsync(db => db.Players.Where(p => p.Id == a1).ExecuteUpdateAsync(s => s
            // Départ enregistré 2,5 : Gold IV (2) et ce peak. Le rang actuel a changé depuis.
            .SetProperty(p => p.RankTier, "CHALLENGER").SetProperty(p => p.PeakTier, "DIAMOND")
            .SetProperty(p => p.PeakDivision, 4).SetProperty(p => p.PeakSeason, "S26"), Ct));
        await EnBaseAsync(db => db.PlayerMonthlyCosts.Where(m => m.PlayerId == a1 && m.Month.Month == 3)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.CostDeDepart, 2.5m), Ct));
        // Février repris de l'ancienne application : aucune game en base, on repart de son cost final.
        await EnBaseAsync(db => db.PlayerMonthlyCosts.Add(new() { PlayerId = b2, Month = new DateTime(2026, 2, 1), FinalCost = 3.7m }).Context.SaveChangesAsync(Ct));
        // Retiré : rejoué aussi.
        await EnBaseAsync(db => db.Players.Where(p => p.Id == a2).ExecuteUpdateAsync(s => s.SetProperty(p => p.RetireLe, new DateTime(2026, 4, 7)), Ct));

        Assert.True(await RejeuAsync());

        Assert.Equal([(2.48m, 3.19m, 5), (3.19m, 3.29m, 1)], await HistoriqueAsync(client, a1));
        Assert.Equal([1, 2, 3, 4, 5, null], (await GainsAsync(client, a1)).Select(NumeroDePlacement));
        Assert.Equal(4m, (await HistoriqueAsync(client, b1))[1].Depart);
        var deB2 = await HistoriqueAsync(client, b2);
        Assert.Equal((3.7m, 0), (deB2[0].Cost, deB2[0].Games));
        Assert.Equal(3.7m, (await GainsAsync(client, b2))[0].GetProperty("costAvant").GetDecimal());
        await using (var db = Factory.CreateDbContext())
        {
            Assert.False(await db.Players.AnyAsync(p => p.CostARejouer, Ct));
            Assert.Equal(6, await db.GainsDeCost.CountAsync(g => g.PlayerId == a2, Ct));
            Assert.Equal("GOLD", (await db.Players.SingleAsync(p => p.Id == a1, Ct)).RangDeDepartTier);
            Assert.False(await db.EvenementsBot.AnyAsync(e => e.Type == Shameless.Application.Entities.TypeEvenementBot.CostTierChanged && e.OccurredAt > new DateTime(2026, 4, 8), Ct));
        }

        // Relancé, il ne touche plus à rien, même à une valeur modifiée depuis.
        await EnBaseAsync(db => db.Players.Where(p => p.Id == a1).ExecuteUpdateAsync(s => s.SetProperty(p => p.CurrentCost, 5m), Ct));
        Assert.True(await RejeuAsync());
        Assert.Equal(5m, await CostActuelAsync(client, a1));
    }

    [Fact]
    public async Task Une_game_terminee_avant_le_rejeu_du_joueur_rejoue_tout_sans_l_annoncer()
    {
        var (client, _) = Clients(Mars);
        var serie = await CreateSerieAsync(client, format: 5);
        var a1 = serie.TeamA[0];
        await JouerAsync(client, serie.SeriesId, "A");
        await JouerAsync(client, serie.SeriesId, "A");
        await CommeAvantLaMigrationAsync();

        await JouerAsync(client, serie.SeriesId, "A");

        Assert.Equal(2.79m, await CostActuelAsync(client, a1));
        Assert.Equal(3, (await GainsAsync(client, a1)).Count);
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
            .Select(m => (m.GetProperty("costDeDepart") is { ValueKind: JsonValueKind.Number } depart ? depart.GetDecimal() : 0m, m.GetProperty("cost").GetDecimal(), m.GetProperty("gamesTerminees").GetInt32()))
            .ToList();

    private async Task EnBaseAsync(Func<Shameless.Infrastructure.Data.AppDbContext, Task> ecrire)
    {
        await using var db = Factory.CreateDbContext();
        await ecrire(db);
    }

    private static async Task<JsonElement> FicheAsync(HttpClient client, int playerId) =>
        await ReadJsonAsync(await client.GetAsync($"/players/{playerId}/fiche", Ct));

    /// <summary>Le gain de chaque game notée, de la plus ancienne à la plus récente.</summary>
    private static async Task<List<JsonElement>> GainsAsync(HttpClient client, int playerId) =>
        (await FicheAsync(client, playerId)).GetProperty("games").EnumerateArray().Reverse()
            .Select(g => g.GetProperty("cost")).Where(c => c.ValueKind != JsonValueKind.Null).ToList();

    private static int? NumeroDePlacement(JsonElement gain) =>
        gain.GetProperty("numeroDePlacement") is { ValueKind: JsonValueKind.Number } n ? n.GetInt32() : null;

    /// <summary>L'état que laisse la migration : aucun gain, des costs de l'ancienne règle, tous les Joueurs marqués.</summary>
    private async Task CommeAvantLaMigrationAsync()
    {
        await EnBaseAsync(db => db.GainsDeCost.ExecuteDeleteAsync(Ct));
        await EnBaseAsync(db => db.PlayerMonthlyCosts.ExecuteUpdateAsync(s => s.SetProperty(m => m.FinalCost, 2.9m), Ct));
        await EnBaseAsync(db => db.Players.ExecuteUpdateAsync(s => s
            .SetProperty(p => p.CostARejouer, true).SetProperty(p => p.CurrentCost, 2.9m).SetProperty(p => p.CostDeDepart, (decimal?)null)
            .SetProperty(p => p.RangDeDepartTier, (string?)null).SetProperty(p => p.RangDeDepartDivision, (int?)null), Ct));
    }

    private Task<bool> RejeuAsync() =>
        Factory.Services.GetServices<IHostedService>().OfType<RejeuDesCosts>().Single().RejouerAsync(Ct);
}
