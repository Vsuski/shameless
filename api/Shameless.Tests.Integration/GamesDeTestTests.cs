using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Shameless.Tests.Integration.Infrastructure;
using static Shameless.Tests.Integration.Infrastructure.RapportsDeTest;

namespace Shameless.Tests.Integration;

/// <summary>
/// Les games de test de l'Administration : une custom contre des bots, jouée avec le Companion de l'Administrateur.
/// Le Companion reçoit leur code comme celui d'une Série ; le Rapport, bots compris, se lit sur la page d'une game et
/// ne compte nulle part.
/// </summary>
public class GamesDeTestTests(ApiFactory factory) : IntegrationTest(factory)
{
    private const string Partie = "EUW1_7299999999";
    private static readonly string[] Bleus = ["Thomas", "Bot", "Bot", "Bot", "Bot"];
    private static readonly string[] Rouges = ["Bot", "Bot", "Bot", "Bot", "Bot"];

    private static readonly string Secret = new('s', 43);
    private static readonly string Defi = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.UTF8.GetBytes(Secret)));

    /// <summary>Le Companion connecté avec le Discord de l'Administrateur.</summary>
    private async Task<HttpClient> CompanionAsync()
    {
        var page = await Factory.CreateAdminClient().GetAsync($"/auth/companion?port=50123&defi={Defi}&etat={new string('e', 43)}", Ct);
        var billet = QueryHelpers.ParseQuery(page.Headers.Location!.Query)["billet"].ToString();
        var jeton = (await ReadJsonAsync(await Factory.CreateAnonymousClient().PostAsJsonAsync("/companion/jeton", new { billet, secret = Secret }, Ct)))
            .GetProperty("jeton").GetString();
        var companion = Factory.CreateAnonymousClient();
        companion.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jeton);
        return companion;
    }

    private async Task<string?> CodeDuCompanionAsync(HttpClient companion) =>
        (await ReadJsonAsync(await companion.PostAsJsonAsync("/companion/moi", new { puuid = "puuid-Thomas#EUW" }, Ct)))
            .GetProperty("code").GetString();

    [Fact]
    public async Task Une_game_contre_des_bots_va_du_companion_a_la_page_de_game_sans_rien_compter()
    {
        var admin = Factory.CreateAdminClient();
        var thomas = await CreatePlayerAsync(admin, "Thomas");

        await AssertRefusAsync(await admin.PostAsync("/tests", null, Ct), HttpStatusCode.Conflict, "relié à aucun Joueur");
        await LierADiscordAsync(thomas, TestSession.AdminDiscordId);

        var lancee = await ReadJsonAsync(await admin.PostAsync("/tests", null, Ct));
        var id = lancee.GetProperty("id").GetInt32();
        Assert.Equal("EnAttente", lancee.GetProperty("statut").GetString());
        Assert.Equal(JsonValueKind.Null, lancee.GetProperty("companionVuIlYASecondes").ValueKind);

        // Le Companion trouve la game de test tout seul, comme une Série.
        var companion = await CompanionAsync();
        var code = await CodeDuCompanionAsync(companion);
        Assert.NotNull(code);
        var serie = await ReadJsonAsync(await Factory.CreateAnonymousClient().GetAsync($"/companion/{code}", Ct));
        Assert.Equal(-id, serie.GetProperty("seriesId").GetInt32());

        var presence = await Factory.CreateAnonymousClient().PostAsJsonAsync($"/companion/{code}/presence", new { puuid = "puuid-Thomas#EUW" }, Ct);
        Assert.Equal(HttpStatusCode.NoContent, presence.StatusCode);
        Assert.NotEqual(JsonValueKind.Null, (await ReadJsonAsync(await admin.GetAsync($"/tests/{id}", Ct))).GetProperty("companionVuIlYASecondes").ValueKind);

        // Neuf bots qui partagent un PUUID : un rapport de Série serait refusé.
        var rapport = Rapport(Partie, "blue", "A", equipeA: Bleus, equipeB: Rouges);
        var recu = await ReadJsonAsync(await EnvoyerRapportAsync(code!, rapport));
        Assert.Equal("Accepte", recu.GetProperty("statut").GetString());
        Assert.Equal("Accepte", (await ReadJsonAsync(await EnvoyerRapportAsync(code!, rapport))).GetProperty("statut").GetString());
        Assert.Null(await CodeDuCompanionAsync(companion));

        var replay = await Factory.CreateAnonymousClient().PostAsJsonAsync($"/companion/{code}/replays", Replay(), Ct);
        Assert.Equal(HttpStatusCode.NoContent, replay.StatusCode);

        var page = await ReadJsonAsync(await admin.GetAsync($"/tests/{id}/recap", Ct));
        Assert.Equal(-id, page.GetProperty("id").GetInt32());
        Assert.Equal("A", page.GetProperty("winner").GetString());
        var equipeA = page.GetProperty("teamA").EnumerateArray().ToList();
        Assert.Equal(5, equipeA.Count);
        Assert.Equal(5, page.GetProperty("teamB").GetArrayLength());
        Assert.Contains(equipeA, p => p.GetProperty("prenom").GetString() == "Thomas" && p.GetProperty("playerId").GetInt32() == thomas);
        Assert.Contains(equipeA, p => p.GetProperty("prenom").GetString() == "Lee Sin (bot)" && p.GetProperty("championId").GetString() == "LeeSin");
        Assert.NotEqual(JsonValueKind.Null, equipeA[0].GetProperty("stats").ValueKind);

        var lecture = await ReadJsonAsync(await admin.GetAsync($"/tests/{id}/replay", Ct));
        Assert.Equal(10, lecture.GetProperty("joueurs").GetArrayLength());

        var liste = await ReadJsonAsync(await admin.GetAsync("/tests", Ct));
        var resume = Assert.Single(liste.EnumerateArray());
        Assert.Equal("Recue", resume.GetProperty("statut").GetString());
        Assert.Equal("Garen", resume.GetProperty("championId").GetString());
        Assert.False(resume.GetProperty("publique").GetBoolean());

        // Privée au départ ; publique, son lien l'ouvre sans compte ; privée de nouveau, le lien est mort.
        var visiteur = Factory.CreateAnonymousClient();
        async Task<string?> LienAsync() => (await ReadJsonAsync(await admin.GetAsync($"/tests/{id}", Ct))).GetProperty("lienPublic").GetString();
        Assert.Null(await LienAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync($"/tests/{id}/lien-public", null, Ct)).StatusCode);
        var lien = await LienAsync();
        Assert.NotNull(lien);
        Assert.NotEqual(code, lien);
        await admin.PutAsync($"/tests/{id}/lien-public", null, Ct);
        Assert.Equal(lien, await LienAsync());
        Assert.Equal(-id, (await ReadJsonAsync(await visiteur.GetAsync($"/tests/publiques/{lien}/recap", Ct))).GetProperty("id").GetInt32());
        Assert.Equal(HttpStatusCode.OK, (await visiteur.GetAsync($"/tests/publiques/{lien}/replay", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visiteur.GetAsync($"/tests/{id}/recap", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visiteur.GetAsync($"/companion/{lien}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Factory.CreateSignedInClient().DeleteAsync($"/tests/{id}/lien-public", Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/tests/{id}/lien-public", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visiteur.GetAsync($"/tests/publiques/{lien}/recap", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visiteur.GetAsync($"/tests/publiques/{lien}/replay", Ct)).StatusCode);
        await admin.PutAsync($"/tests/{id}/lien-public", null, Ct);
        Assert.NotEqual(lien, await LienAsync());

        // Rien ne compte : aucune game, aucune Série.
        await using var db = Factory.CreateDbContext();
        Assert.Empty(db.CustomGames);
        Assert.Empty(db.BestOfSeries);
    }

    [Fact]
    public async Task Relancer_abandonne_la_game_qui_attendait_et_son_code_ne_vaut_plus_rien()
    {
        var admin = Factory.CreateAdminClient();
        await LierADiscordAsync(await CreatePlayerAsync(admin, "Thomas"), TestSession.AdminDiscordId);
        var premiere = (await ReadJsonAsync(await admin.PostAsync("/tests", null, Ct))).GetProperty("id").GetInt32();
        string ancien;
        await using (var db = Factory.CreateDbContext())
            ancien = db.GamesDeTest.Single().CodeCompanion;

        await AssertRefusAsync(await admin.PutAsync($"/tests/{premiere}/lien-public", null, Ct), HttpStatusCode.Conflict, "pas encore de Rapport");
        await admin.PostAsync("/tests", null, Ct);

        Assert.Equal("Abandonnee", (await ReadJsonAsync(await admin.GetAsync($"/tests/{premiere}", Ct))).GetProperty("statut").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await Factory.CreateAnonymousClient().GetAsync($"/companion/{ancien}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/tests/{premiere}/recap", Ct)).StatusCode);
    }

    [Fact]
    public async Task Seul_un_administrateur_voit_les_games_de_test() =>
        Assert.Equal(HttpStatusCode.Forbidden, (await Factory.CreateSignedInClient().GetAsync("/tests", Ct)).StatusCode);

    /// <summary>Une timeline d'une frame, participants dans l'ordre du rapport : Thomas, puis les bots.</summary>
    private static object Replay()
    {
        var champions = ChampionsA.Concat(ChampionsB).ToArray();
        return new
        {
            riotMatchId = Partie,
            timeline = new
            {
                frames = new object[]
                {
                    new
                    {
                        timestamp = 60000,
                        participantFrames = new Dictionary<string, object>
                        {
                            ["1"] = new { participantId = 1, position = new { x = 1000, y = 1000 }, totalGold = 600, minionsKilled = 4, jungleMinionsKilled = 0 }
                        },
                        events = Array.Empty<object>()
                    }
                }
            },
            participantIdentities = champions.Select((_, i) => new
            {
                participantId = i + 1,
                player = new { puuid = i == 0 ? "puuid-Thomas#EUW" : "puuid-Bot#EUW" }
            }),
            participants = champions.Select((c, i) => new { participantId = i + 1, teamId = i < 5 ? 100 : 200, championId = IdClient(c) })
        };
    }
}
