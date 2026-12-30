using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Shameless.Tests.Integration.Infrastructure;

namespace Shameless.Tests.Integration;

/// <summary>
/// Mode Blind pick (ADR 0032) : pas de Draft de champions sur le site. Rôles, side, puis la game démarre quand les deux
/// Capitaines sont prêts ; chacun choisit son champion dans le client LoL.
/// </summary>
public class BlindPickTests(ApiFactory factory) : IntegrationTest(factory)
{
    private static string Url(string lien, string suite = "") => $"/liens/{Uri.EscapeDataString(lien)}{suite}";

    private async Task<JsonElement> SerieAsync(HttpClient client, int id) =>
        await ReadJsonAsync(await client.GetAsync($"/series/{id}", Ct));

    private async Task<(string A, string B)> LiensAsync(HttpClient client, int id)
    {
        var liens = await ReadJsonAsync(await client.GetAsync($"/series/{id}/liens", Ct));
        return (liens.GetProperty("lienCapitaineA").GetString()!, liens.GetProperty("lienCapitaineB").GetString()!);
    }

    [Fact]
    public async Task Le_mode_de_draft_est_tournament_par_defaut()
    {
        var client = Factory.CreateSignedInClient();
        var serie = await CreateSerieAsync(client);

        Assert.Equal("Tournament", (await SerieAsync(client, serie.SeriesId)).GetProperty("modeDeDraft").GetString());
    }

    [Fact]
    public async Task En_blind_pick_la_game_demarre_aux_deux_prets_sans_draft_de_champions()
    {
        var client = Factory.CreateSignedInClient();
        var serie = await CreateSerieAsync(client, modeDeDraft: "BlindPick");
        Assert.Equal("BlindPick", (await SerieAsync(client, serie.SeriesId)).GetProperty("modeDeDraft").GetString());

        var gameId = await PlayGameAsync(client, serie.SeriesId);

        var game = (await SerieAsync(client, serie.SeriesId)).GetProperty("games")[0];
        Assert.Equal(gameId, game.GetProperty("id").GetInt32());
        Assert.NotEqual(JsonValueKind.Null, game.GetProperty("startedAt").ValueKind);
        await AssertRefusAsync(await client.GetAsync($"/games/{gameId}/draft-champions", Ct), HttpStatusCode.NotFound);

        // La game est lancée : plus de « prêt » possible jusqu'à son résultat.
        var (lienA, _) = await LiensAsync(client, serie.SeriesId);
        var lien = await ReadJsonAsync(await Factory.CreateAnonymousClient().GetAsync(Url(lienA), Ct));
        Assert.False(lien.GetProperty("pretPossible").GetBoolean());
        Assert.Equal("BlindPick", lien.GetProperty("preparation").GetProperty("modeDeDraft").GetString());
        await AssertRefusAsync(
            await Factory.CreateAnonymousClient().PutAsJsonAsync(Url(lienA, "/pret"), new { pret = false }, Ct),
            HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task En_blind_pick_la_game_suivante_se_relance_aux_deux_prets()
    {
        var client = Factory.CreateSignedInClient();
        var serie = await CreateSerieAsync(client, modeDeDraft: "BlindPick");

        await PlayAndWinAsync(client, serie.SeriesId, "A");
        await PlayGameAsync(client, serie.SeriesId);

        var games = (await SerieAsync(client, serie.SeriesId)).GetProperty("games");
        Assert.Equal(2, games.GetArrayLength());
        Assert.Equal("pending", games[1].GetProperty("status").GetString());
    }

    [Fact]
    public async Task La_revanche_choisit_son_mode_de_draft()
    {
        var client = Factory.CreateSignedInClient();
        var serie = await CreateSerieAsync(client, format: 1);
        await PlayAndWinAsync(client, serie.SeriesId, "A");

        var revanche = await ReadJsonAsync(await client.PostAsJsonAsync(
            $"/series/{serie.SeriesId}/rematch", new { format = 1, modeDeDraft = "BlindPick" }, Ct));

        Assert.Equal("BlindPick", (await SerieAsync(client, revanche.GetProperty("seriesId").GetInt32())).GetProperty("modeDeDraft").GetString());
    }
}
