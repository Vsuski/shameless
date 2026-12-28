using System.Net;
using System.Net.Http.Json;
using Shameless.Tests.Integration.Infrastructure;

namespace Shameless.Tests.Integration;

/// <summary>Une game ou une Série rendue publique s'ouvre sans compte par son lien, jusqu'à ce qu'elle soit privée.</summary>
public class LiensPublicsTests(ApiFactory factory) : IntegrationTest(factory)
{
    [Fact]
    public async Task Le_lien_d_une_game_n_ouvre_qu_elle_et_meurt_quand_elle_redevient_privee()
    {
        var (_, game, autre) = await SerieDeDeuxGamesAsync();
        var admin = Factory.CreateAdminClient();
        var visiteur = Factory.CreateAnonymousClient();

        Assert.Equal(HttpStatusCode.Forbidden, (await Factory.CreateSignedInClient().PutAsync($"/games/{game}/lien-public", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Factory.CreateSignedInClient().GetAsync($"/games/{game}/lien-public", Ct)).StatusCode);
        var lien = await PublierAsync(admin, $"/games/{game}");
        Assert.Equal(lien, await PublierAsync(admin, $"/games/{game}"));

        Assert.Equal(game, (await ReadJsonAsync(await visiteur.GetAsync($"/partage/games/{lien}", Ct))).GetProperty("id").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await visiteur.GetAsync($"/partage/games/{lien}.{autre}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visiteur.GetAsync($"/partage/series/{lien}", Ct)).StatusCode);

        await ReadJsonAsync(await admin.DeleteAsync($"/games/{game}/lien-public", Ct));
        Assert.Equal(HttpStatusCode.NotFound, (await visiteur.GetAsync($"/partage/games/{lien}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Le_lien_d_une_Serie_ouvre_ses_games_et_aucune_autre()
    {
        var (serie, game, seconde) = await SerieDeDeuxGamesAsync();
        var admin = Factory.CreateAdminClient();
        var visiteur = Factory.CreateAnonymousClient();
        var lien = await PublierAsync(admin, $"/series/{serie}");

        var vue = await ReadJsonAsync(await visiteur.GetAsync($"/partage/series/{lien}", Ct));

        Assert.Equal([$"{lien}.{game}", $"{lien}.{seconde}"], vue.GetProperty("games").EnumerateArray().Select(g => g.GetString()));
        Assert.Equal(seconde, (await ReadJsonAsync(await visiteur.GetAsync($"/partage/games/{lien}.{seconde}", Ct))).GetProperty("id").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await visiteur.GetAsync($"/partage/games/{lien}.{seconde + 1000}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visiteur.GetAsync($"/partage/games/faux.{game}", Ct)).StatusCode);

        await ReadJsonAsync(await admin.DeleteAsync($"/series/{serie}/lien-public", Ct));
        Assert.Equal(HttpStatusCode.NotFound, (await visiteur.GetAsync($"/partage/games/{lien}.{game}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visiteur.GetAsync($"/partage/series/{lien}", Ct)).StatusCode);
    }

    private async Task<string> PublierAsync(HttpClient admin, string chemin) =>
        (await ReadJsonAsync(await admin.PutAsync($"{chemin}/lien-public", null, Ct))).GetProperty("lien").GetString()!;

    private async Task<(int Serie, int Premiere, int Seconde)> SerieDeDeuxGamesAsync()
    {
        var client = Factory.CreateSignedInClient();
        var serie = await CreateSerieAsync(client, format: 3);
        await ReadJsonAsync(await client.PostAsJsonAsync($"/series/{serie.SeriesId}/games-jouees", new { winner = "A" }, Ct));
        var lue = await ReadJsonAsync(await client.PostAsJsonAsync($"/series/{serie.SeriesId}/games-jouees", new { winner = "B" }, Ct));
        var ids = lue.GetProperty("games").EnumerateArray().Select(g => g.GetProperty("id").GetInt32()).ToList();
        return (serie.SeriesId, ids[0], ids[1]);
    }
}
