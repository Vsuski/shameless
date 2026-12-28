using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Shameless.Tests.Integration.Infrastructure;

namespace Shameless.Tests.Integration;

/// <summary>Le numéro d'une game suit l'ordre où elle a été jouée, sauf si un Administrateur le change.</summary>
public class OrdreDesGamesTests(ApiFactory factory) : IntegrationTest(factory)
{
    [Fact]
    public async Task L_historique_numerote_dans_l_ordre_joue_et_un_admin_change_cet_ordre_partout()
    {
        var client = Factory.CreateSignedInClient();
        var admin = Factory.CreateAdminClient();
        var serie = (await CreateSerieAsync(client, format: 3)).SeriesId;
        JsonElement lue = default;
        foreach (var gagnant in new[] { "A", "B", "A" })
        {
            lue = await ReadJsonAsync(await client.PostAsJsonAsync($"/series/{serie}/games-jouees", new { winner = gagnant }, Ct));
            Factory.Clock.Advance(TimeSpan.FromMinutes(1));
        }
        var ids = Ids(lue);
        Assert.Equal(ids, await HistoriqueAsync(client));

        List<int> voulu = [ids[2], ids[0], ids[1]];
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/series/{serie}/ordre", new { games = voulu }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/series/{serie}/ordre", new { games = voulu.Take(2) }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/series/{serie}/ordre", new { games = new[] { ids[0], ids[0], ids[1] } }, Ct)).StatusCode);

        Assert.Equal(voulu, Ids(await ReadJsonAsync(await admin.PutAsJsonAsync($"/series/{serie}/ordre", new { games = voulu }, Ct))));

        Assert.Equal(voulu, Ids(await ReadJsonAsync(await client.GetAsync($"/series/{serie}", Ct))));
        Assert.Equal(voulu, await HistoriqueAsync(client));
        for (var i = 0; i < 3; i++)
            Assert.Equal(i + 1, (await ReadJsonAsync(await client.GetAsync($"/games/{voulu[i]}", Ct))).GetProperty("gameNumber").GetInt32());
    }

    private static List<int> Ids(JsonElement serie) =>
        serie.GetProperty("games").EnumerateArray().Select(g => g.GetProperty("id").GetInt32()).ToList();

    private async Task<List<int>> HistoriqueAsync(HttpClient client)
    {
        var jour = Factory.Clock.GetUtcNow().AddHours(-6);
        return Ids((await ReadJsonAsync(await client.GetAsync($"/games/history/{jour.Year}/{jour.Month}", Ct))).GetProperty("games")[0]);
    }
}
