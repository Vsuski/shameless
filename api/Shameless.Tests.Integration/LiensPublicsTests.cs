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

    [Fact]
    public async Task Une_game_est_publique_au_depart_et_privee_un_visiteur_ne_la_voit_plus_nulle_part()
    {
        var (serie, game, autre) = await SerieDeDeuxGamesAsync();
        var admin = Factory.CreateAdminClient();
        var membre = Factory.CreateSignedInClient();
        var visiteur = Factory.CreateAnonymousClient();
        var mois = DateTime.UtcNow.AddHours(-6);
        var historique = $"/games/history/{mois.Year}/{mois.Month}";
        var joueur = (await ReadJsonAsync(await visiteur.GetAsync($"/series/{serie}", Ct))).GetProperty("teamA")[0].GetProperty("playerId").GetInt32();
        string[] routes = ["", "/replay", "/votes", "/pronostics", "/clips", "/draft-champions"];
        Assert.Equal(HttpStatusCode.OK, (await visiteur.GetAsync($"/games/{game}", Ct)).StatusCode);
        Assert.Contains($"\"id\":{game},", await visiteur.GetStringAsync(historique, Ct));
        Assert.False((await ReadJsonAsync(await admin.GetAsync($"/games/{game}/lien-public", Ct))).GetProperty("privee").GetBoolean());

        await ReadJsonAsync(await admin.DeleteAsync($"/games/{game}/lien-public", Ct));

        Assert.True((await ReadJsonAsync(await admin.GetAsync($"/games/{game}/lien-public", Ct))).GetProperty("privee").GetBoolean());
        foreach (var route in routes)
            Assert.Equal(HttpStatusCode.Unauthorized, (await visiteur.GetAsync($"/games/{game}{route}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await membre.GetAsync($"/games/{game}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await visiteur.GetAsync($"/games/{autre}", Ct)).StatusCode);
        foreach (var (liste, cle) in new[] { (historique, "id"), ($"/series/{serie}", "id"), ($"/players/{joueur}/fiche", "gameId") })
        {
            Assert.DoesNotContain($"\"{cle}\":{game},", await visiteur.GetStringAsync(liste, Ct));
            Assert.Contains($"\"{cle}\":{autre},", await visiteur.GetStringAsync(liste, Ct));
            Assert.Contains($"\"{cle}\":{game},", await membre.GetStringAsync(liste, Ct));
        }

        await PublierAsync(admin, $"/games/{game}");
        Assert.Equal(HttpStatusCode.OK, (await visiteur.GetAsync($"/games/{game}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Une_Serie_privee_cache_aussi_ses_games_meme_celles_qui_avaient_leur_lien()
    {
        var (serie, game, autre) = await SerieDeDeuxGamesAsync();
        var admin = Factory.CreateAdminClient();
        var visiteur = Factory.CreateAnonymousClient();
        var lien = await PublierAsync(admin, $"/games/{game}");

        await ReadJsonAsync(await admin.DeleteAsync($"/series/{serie}/lien-public", Ct));

        foreach (var route in new[] { $"/series/{serie}", $"/series/{serie}/pronostics", $"/games/{game}", $"/games/{autre}" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await visiteur.GetAsync(route, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visiteur.GetAsync($"/partage/games/{lien}", Ct)).StatusCode);
        Assert.DoesNotContain($"\"seriesId\":{serie}", await visiteur.GetStringAsync("/series/active", Ct));
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsync($"/games/{game}/lien-public", null, Ct)).StatusCode);

        await PublierAsync(admin, $"/series/{serie}");
        Assert.Equal(HttpStatusCode.OK, (await visiteur.GetAsync($"/games/{game}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Le_clip_d_une_game_privee_disparait_pour_un_visiteur()
    {
        var (_, game, _) = await SerieDeDeuxGamesAsync();
        var admin = Factory.CreateAdminClient();
        var visiteur = Factory.CreateAnonymousClient();
        var fichier = new ByteArrayContent([0x00, 0x00, 0x00, 0x18, 0x66, 0x74, 0x79, 0x70, 0x6d, 0x70, 0x34, 0x32]);
        fichier.Headers.ContentType = new("video/mp4");
        var depot = new MultipartFormDataContent
        {
            { new StringContent("1300000000000000001"), "messageId" }, { new StringContent("1300000000000000002"), "attachmentId" },
            { new StringContent("111111111111111111"), "auteurDiscordId" }, { new StringContent("Sam"), "auteurNom" },
            { new StringContent(DateTimeOffset.UtcNow.ToString("O")), "publieLe" }, { fichier, "fichier", "penta.mp4" }
        };
        var clip = (await ReadJsonAsync(await Factory.CreateBotClient().PostAsync("/bot/clips", depot, Ct))).GetProperty("clipId").GetInt32();
        await ReadJsonAsync(await admin.PutAsJsonAsync($"/clips/{clip}/game", new { gameId = game }, Ct));
        Assert.Equal(1, (await ReadJsonAsync(await visiteur.GetAsync("/clips", Ct))).GetProperty("total").GetInt32());

        await ReadJsonAsync(await admin.DeleteAsync($"/games/{game}/lien-public", Ct));

        Assert.Equal(0, (await ReadJsonAsync(await visiteur.GetAsync("/clips", Ct))).GetProperty("total").GetInt32());
        Assert.Equal(0, (await ReadJsonAsync(await visiteur.GetAsync("/clips/fond", Ct))).GetArrayLength());
        Assert.Equal(HttpStatusCode.Unauthorized, (await visiteur.GetAsync($"/clips/{clip}/fichier", Ct)).StatusCode);
        Assert.Equal(1, (await ReadJsonAsync(await admin.GetAsync("/clips", Ct))).GetProperty("total").GetInt32());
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
