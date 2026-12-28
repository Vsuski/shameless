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
    public async Task Une_Serie_interrompue_se_complete_avec_les_rapports_puis_n_en_prend_plus()
    {
        var client = Factory.CreateSignedInClient();
        var admin = Factory.CreateAdminClient();
        var serie = await CreateSerieAsync(client, format: 3);
        await ReadJsonAsync(await client.PostAsJsonAsync($"/series/{serie.SeriesId}/games-jouees", new { winner = "A" }, Ct));
        await ReadJsonAsync(await client.PostAsync($"/series/{serie.SeriesId}/stop", null, Ct));
        Factory.Clock.Advance(TimeSpan.FromHours(2));
        var fin = Factory.Clock.GetUtcNow().AddMinutes(-60);
        object Fichier(string partie, string gagnante, string[]? equipeA = null) => Rapport(partie, "red", gagnante, equipeA: equipeA, puuidsDuClient: true,
            donnees: new { gameLength = 1800, endOfGameTimestamp = fin.ToUnixTimeMilliseconds() });
        Task<HttpResponseMessage> AjouterAsync(object fichier, HttpClient? qui = null) =>
            (qui ?? admin).PostAsJsonAsync($"/series/{serie.SeriesId}/games-importees", fichier, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, (await AjouterAsync(Fichier("EUW1_8900000010", "B"), client)).StatusCode);
        await AssertRefusAsync(await AjouterAsync(Fichier("EUW1_8900000010", "B", ["X1", "X2", "X3", "A4", "A5"])), HttpStatusCode.Conflict);

        await ReadJsonAsync(await AjouterAsync(Fichier("EUW1_8900000010", "B")));
        var apres = await SerieAsync(client, serie.SeriesId);
        Assert.Equal("Interrompue", apres.GetProperty("outcome").GetString());
        Assert.Equal(1, apres.GetProperty("teamBWins").GetInt32());
        var ajoutee = apres.GetProperty("games").EnumerateArray().Last();
        Assert.Equal(10, ajoutee.GetProperty("championsJoues").GetArrayLength());
        var game = await ReadJsonAsync(await client.GetAsync($"/games/{ajoutee.GetProperty("id").GetInt32()}", Ct));
        Assert.Equal(fin.UtcDateTime.AddMinutes(-30), game.GetProperty("playedAt").GetDateTime(), TimeSpan.FromSeconds(1));
        await AssertRefusAsync(await AjouterAsync(Fichier("EUW1_8900000010", "B")), HttpStatusCode.Conflict);

        await ReadJsonAsync(await AjouterAsync(Fichier("EUW1_8900000011", "B")));
        var finale = await SerieAsync(client, serie.SeriesId);
        Assert.Equal("Gagnee", finale.GetProperty("outcome").GetString());
        Assert.Equal("B", finale.GetProperty("winningTeam").GetString());
        await AssertRefusAsync(await AjouterAsync(Fichier("EUW1_8900000012", "A")), HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Un_rapport_nomme_apprend_les_PUUID_du_client_et_les_suivants_se_passent_de_noms()
    {
        var client = Factory.CreateSignedInClient();
        var admin = Factory.CreateAdminClient();
        var serie = await CreateSerieAsync(client, format: 3);
        static System.Text.Json.Nodes.JsonNode SansNoms(object rapport)
        {
            var json = JsonSerializer.SerializeToNode(rapport)!;
            foreach (var joueur in json["joueurs"]!.AsArray()) joueur!["riotId"] = null;
            return json;
        }
        Task<HttpResponseMessage> AjouterAsync(object fichier) => admin.PostAsJsonAsync($"/series/{serie.SeriesId}/games-importees", fichier, Ct);

        await AssertRefusAsync(await AjouterAsync(SansNoms(Rapport("EUW1_8900000020", "blue", "A", puuidsDuClient: true))), HttpStatusCode.Conflict);
        await ReadJsonAsync(await AjouterAsync(Rapport("EUW1_8900000020", "blue", "A", puuidsDuClient: true)));
        var seconde = await ReadJsonAsync(await AjouterAsync(SansNoms(Rapport("EUW1_8900000021", "red", "B", puuidsDuClient: true))));

        Assert.Equal("B", seconde.GetProperty("winner").GetString());
        Assert.All(seconde.GetProperty("teamA").EnumerateArray(), p => Assert.NotEqual(JsonValueKind.Null, p.GetProperty("championId").ValueKind));
    }

    [Fact]
    public async Task Un_rapport_en_retard_complete_sa_game_saisie_a_la_main_et_jamais_la_suivante()
    {
        var client = Factory.CreateSignedInClient();
        var (serie, premiere, code) = await GameAsync(client);
        Factory.Clock.Advance(TimeSpan.FromMinutes(30));
        var finDeLaPremiere = Factory.Clock.GetUtcNow();
        Factory.Clock.Advance(TimeSpan.FromMinutes(2));
        await ReadJsonAsync(await client.PutAsJsonAsync($"/games/{premiere}/result", new { winner = "A" }, Ct));
        Factory.Clock.Advance(TimeSpan.FromMinutes(5));
        var seconde = await PlayGameAsync(client, serie.SeriesId, teamASide: "blue");
        object Fichier(string partie, string gagnante, DateTimeOffset fin) => Rapport(partie, "blue", gagnante, puuidsDuClient: true,
            donnees: new { gameLength = 1700, endOfGameTimestamp = fin.ToUnixTimeMilliseconds() });
        async Task<JsonElement> GameLueAsync(int id) => (await SerieAsync(client, serie.SeriesId)).GetProperty("games").EnumerateArray()
            .Single(g => g.GetProperty("id").GetInt32() == id);

        await AssertRefusAsync(await EnvoyerRapportAsync(code, Fichier("EUW1_8900000030", "B", finDeLaPremiere)), HttpStatusCode.Conflict);
        Assert.Equal("pending", (await GameLueAsync(seconde)).GetProperty("status").GetString());

        Assert.Equal("Accepte", (await ReadJsonAsync(await EnvoyerRapportAsync(code, Fichier("EUW1_8900000031", "A", finDeLaPremiere)))).GetProperty("statut").GetString());
        Assert.Equal("EUW1_8900000031", (await GameLueAsync(premiere)).GetProperty("riotMatchId").GetString());
        Assert.Equal("pending", (await GameLueAsync(seconde)).GetProperty("status").GetString());

        Factory.Clock.Advance(TimeSpan.FromMinutes(40));
        await ReadJsonAsync(await EnvoyerRapportAsync(code, Fichier("EUW1_8900000032", "B", Factory.Clock.GetUtcNow())));
        Assert.Equal("EUW1_8900000032", (await GameLueAsync(seconde)).GetProperty("riotMatchId").GetString());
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
