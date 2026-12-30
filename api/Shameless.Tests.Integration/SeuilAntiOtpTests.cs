using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Shameless.Tests.Integration.Infrastructure;

namespace Shameless.Tests.Integration;

/// <summary>
/// Seuil anti-OTP (ADR 0033) : dans une Série, une Équipe ne bannit pas un même champion plus de N fois (BO2 1, BO3 2,
/// BO5 3). La draft expose les champions plus bannissables de chaque Équipe et l'API refuse leur ban.
/// </summary>
public class SeuilAntiOtpTests(ApiFactory factory) : IntegrationTest(factory)
{
    private async Task<HttpResponseMessage> JouerAsync(string lien, int tour, string championId) =>
        await Factory.CreateAnonymousClient().PostAsJsonAsync(
            $"/liens/{Uri.EscapeDataString(lien)}/draft-champions/actions", new { tour, championId }, Ct);

    private static string[] Liste(JsonElement draft, string propriete) =>
        draft.GetProperty(propriete).EnumerateArray().Select(c => c.GetString()!).ToArray();

    [Fact]
    public async Task En_BO2_une_equipe_ne_rebannit_pas_un_champion_deja_banni_mais_l_autre_equipe_le_peut()
    {
        var client = Factory.CreateSignedInClient();
        var serie = await CreateSerieAsync(client, format: 2);
        // Game 1 : l'Équipe A, en blue, bannit Ahri au tour 1.
        var premiere = await PlayGameAsync(client, serie.SeriesId, "blue");
        await JouerLaDraftAsync(client, serie.SeriesId, premiere, jusquau: 1);
        await ReadJsonAsync(await client.PutAsJsonAsync($"/games/{premiere}/result", new { winner = "A" }, Ct));

        // Game 2 : les Sides alternent, l'Équipe B est en blue (tours 1, 3), l'Équipe A en red (tour 2).
        var deuxieme = await PlayGameAsync(client, serie.SeriesId, "red");
        var liens = await ReadJsonAsync(await client.GetAsync($"/series/{serie.SeriesId}/liens", Ct));
        var lienA = liens.GetProperty("lienCapitaineA").GetString()!;
        var lienB = liens.GetProperty("lienCapitaineB").GetString()!;

        var draft = await ReadJsonAsync(await client.GetAsync($"/games/{deuxieme}/draft-champions", Ct));
        Assert.Equal(["Ahri"], Liste(draft, "championsPlusBannissablesA"));
        Assert.Empty(Liste(draft, "championsPlusBannissablesB"));

        Assert.Equal(HttpStatusCode.OK, (await JouerAsync(lienB, 1, "Garen")).StatusCode);
        await AssertRefusAsync(await JouerAsync(lienA, 2, "Ahri"), HttpStatusCode.Conflict, "plus bannissable");
        Assert.Equal(HttpStatusCode.OK, (await JouerAsync(lienA, 2, "Zed")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await JouerAsync(lienB, 3, "Ahri")).StatusCode);
    }

    [Fact]
    public async Task Un_champion_plus_bannissable_reste_pickable()
    {
        var client = Factory.CreateSignedInClient();
        var serie = await CreateSerieAsync(client, format: 2);
        var premiere = await PlayGameAsync(client, serie.SeriesId, "blue");
        await JouerLaDraftAsync(client, serie.SeriesId, premiere, jusquau: 1);
        await ReadJsonAsync(await client.PutAsJsonAsync($"/games/{premiere}/result", new { winner = "A" }, Ct));
        await PlayGameAsync(client, serie.SeriesId, "red");
        var liens = await ReadJsonAsync(await client.GetAsync($"/series/{serie.SeriesId}/liens", Ct));
        var lienA = liens.GetProperty("lienCapitaineA").GetString()!;
        var lienB = liens.GetProperty("lienCapitaineB").GetString()!;

        // L'Équipe B est en blue (tours impairs jusqu'au 7, pick blue), l'Équipe A en red ; le tour 8 est un pick red.
        string[] tours = ["Garen", "Zed", "LeeSin", "Jinx", "Thresh", "Annie", "Ashe"];
        for (var tour = 1; tour <= tours.Length; tour++)
            Assert.Equal(HttpStatusCode.OK, (await JouerAsync(tour % 2 == 1 ? lienB : lienA, tour, tours[tour - 1])).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await JouerAsync(lienA, 8, "Ahri")).StatusCode);
    }
}
