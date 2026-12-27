using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Shameless.Tests.Integration.Infrastructure;
using static Shameless.Tests.Integration.Infrastructure.RapportsDeTest;

namespace Shameless.Tests.Integration;

/// <summary>
/// Une soirée comme en vrai : les PUUID du client LoL ne sont jamais ceux du site, un joueur est sur un second
/// compte, une game se joue sans draft. Rien de tout cela ne bloque la Série.
/// </summary>
public class GamesReellesTests(ApiFactory factory) : IntegrationTest(factory)
{
    [Fact]
    public async Task Les_joueurs_sont_reconnus_par_leur_riotid_et_gardent_leurs_stats()
    {
        var client = Factory.CreateSignedInClient();
        var (serie, gameId, code) = await GameAsync(client);

        var recu = await ReadJsonAsync(await EnvoyerRapportAsync(code, Rapport("EUW1_8900000001", "blue", "A", puuidsDuClient: true)));

        Assert.Equal("Accepte", recu.GetProperty("statut").GetString());
        var lue = await SerieAsync(client, serie.SeriesId);
        Assert.Equal(1, lue.GetProperty("teamAWins").GetInt32());
        var game = lue.GetProperty("games").EnumerateArray().Single(g => g.GetProperty("id").GetInt32() == gameId);
        Assert.Equal(10, game.GetProperty("championsJoues").GetArrayLength());
    }

    [Theory]
    [InlineData(2, "Accepte")]
    [InlineData(3, "EnRevue")]
    public async Task Jusqu_a_deux_joueurs_inattendus_la_game_se_termine_seule(int inattendus, string statut)
    {
        var client = Factory.CreateSignedInClient();
        var (_, _, code) = await GameAsync(client);
        var equipeA = Enumerable.Range(1, 5).Select(i => i <= inattendus ? $"Smurf{i}" : $"A{i}").ToArray();

        var recu = await ReadJsonAsync(await EnvoyerRapportAsync(code,
            Rapport("EUW1_8900000002", "blue", "B", equipeA: equipeA, puuidsDuClient: true)));

        Assert.Equal(statut, recu.GetProperty("statut").GetString());
    }

    [Fact]
    public async Task Une_game_deja_jouee_s_ajoute_sans_draft_et_son_rapport_s_importe_ensuite_quel_que_soit_le_side()
    {
        var client = Factory.CreateSignedInClient();
        var serie = await CreateSerieAsync(client, format: 3);

        var apres = await ReadJsonAsync(await client.PostAsJsonAsync($"/series/{serie.SeriesId}/games-jouees", new { winner = "B" }, Ct));

        Assert.Equal(1, apres.GetProperty("teamBWins").GetInt32());
        var game = Assert.Single(apres.GetProperty("games").EnumerateArray());
        Assert.Equal("completed", game.GetProperty("status").GetString());
        var autreSide = game.GetProperty("teamASide").GetString()!.ToLowerInvariant() == "blue" ? "red" : "blue";
        var import = await Factory.CreateAdminClient().PostAsJsonAsync($"/games/{game.GetProperty("id").GetInt32()}/import-rapport",
            Rapport("EUW1_8900000003", autreSide, "B", puuidsDuClient: true), Ct);
        Assert.Equal(HttpStatusCode.OK, import.StatusCode);

        var fin = await ReadJsonAsync(await client.PostAsJsonAsync($"/series/{serie.SeriesId}/games-jouees", new { winner = "B" }, Ct));
        Assert.Equal("Gagnee", fin.GetProperty("outcome").GetString());
        await AssertRefusAsync(await client.PostAsJsonAsync($"/series/{serie.SeriesId}/games-jouees", new { winner = "A" }, Ct), HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Une_game_deja_ouverte_ne_se_double_pas()
    {
        var client = Factory.CreateSignedInClient();
        var (serie, _, _) = await GameAsync(client);

        await AssertRefusAsync(await client.PostAsJsonAsync($"/series/{serie.SeriesId}/games-jouees", new { winner = "A" }, Ct), HttpStatusCode.Conflict);
    }

    private async Task<(CreatedSerie Serie, int GameId, string Code)> GameAsync(HttpClient client)
    {
        var serie = await CreateSerieAsync(client, format: 3);
        var gameId = await PlayGameAsync(client, serie.SeriesId, teamASide: "blue");
        return (serie, gameId, await CodeCompanionAsync(client, serie.SeriesId));
    }

    private async Task<JsonElement> SerieAsync(HttpClient client, int seriesId) =>
        await ReadJsonAsync(await client.GetAsync($"/series/{seriesId}", Ct));
}
