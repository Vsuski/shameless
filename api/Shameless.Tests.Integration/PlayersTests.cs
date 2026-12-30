using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shameless.Application.Entities;
using Shameless.Application.Interfaces;
using Shameless.Application.Joueurs;
using Shameless.Tests.Integration.Infrastructure;

namespace Shameless.Tests.Integration;

public class PlayersTests(ApiFactory factory) : IntegrationTest(factory)
{
    [Fact]
    public async Task A_created_player_appears_in_the_player_list_with_their_riot_rank()
    {
        Factory.Riot.AddAccount("Faker#KR1", "CHALLENGER", "I", lp: 1200);
        var client = Factory.CreateSignedInClient();

        var created = await client.PostAsJsonAsync("/players", new { prenom = "Lee", riotId = "Faker#KR1" }, Ct);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);

        var players = await client.GetFromJsonAsync<JsonElement>("/players", Ct);
        var player = Assert.Single(players.EnumerateArray());
        Assert.Equal("Lee", player.GetProperty("prenom").GetString());
        Assert.Equal("Faker#KR1", player.GetProperty("riotId").GetString());
        Assert.Equal("CHALLENGER", player.GetProperty("rankTier").GetString());
        Assert.Equal(JsonValueKind.Null, player.GetProperty("rankDivision").ValueKind);
        Assert.Equal(1200, player.GetProperty("lp").GetInt32());
    }

    [Fact]
    public async Task A_signed_in_user_can_link_their_discord_account_to_a_player()
    {
        var client = Factory.CreateSignedInClient(discordId: "2001");
        var playerId = await CreatePlayerAsync(client, "Alice");

        var notLinked = await client.GetAsync("/players/me", Ct);
        Assert.Equal(HttpStatusCode.NotFound, notLinked.StatusCode);

        var link = await ReadJsonAsync(await client.PostAsJsonAsync("/players/link", new { playerId }, Ct));
        Assert.True(link.GetProperty("success").GetBoolean());

        var me = await ReadJsonAsync(await client.GetAsync("/players/me", Ct));
        Assert.Equal(playerId, me.GetProperty("id").GetInt32());
        Assert.Equal("Alice", me.GetProperty("prenom").GetString());
    }

    [Fact]
    public async Task A_linked_player_can_set_and_delete_their_own_peak()
    {
        var client = Factory.CreateSignedInClient(discordId: "2002");
        var playerId = await CreatePlayerAsync(client, "Bob");
        await ReadJsonAsync(await client.PostAsJsonAsync("/players/link", new { playerId }, Ct));

        await ReadJsonAsync(await client.PostAsJsonAsync("/players/peak",
            new { peakTier = "DIAMOND", peakDivision = 2, peakSeason = "S24", peakLp = 40 }, Ct));

        var me = await ReadJsonAsync(await client.GetAsync("/players/me", Ct));
        Assert.Equal("DIAMOND", me.GetProperty("peakTier").GetString());
        Assert.Equal(2, me.GetProperty("peakDivision").GetInt32());
        Assert.Equal("S24", me.GetProperty("peakSeason").GetString());
        Assert.Equal(40, me.GetProperty("peakLp").GetInt32());

        await ReadJsonAsync(await client.DeleteAsync("/players/peak", Ct));

        me = await ReadJsonAsync(await client.GetAsync("/players/me", Ct));
        Assert.Equal(JsonValueKind.Null, me.GetProperty("peakTier").ValueKind);
        Assert.Equal(0, me.GetProperty("peakLp").GetInt32());
    }

    [Fact]
    public async Task Delier_retire_seulement_l_association_et_on_peut_se_relier_ensuite()
    {
        var client = Factory.CreateSignedInClient(discordId: "2020");
        var playerId = await CreatePlayerAsync(client, "Fanny");
        await ReadJsonAsync(await client.PostAsJsonAsync("/players/link", new { playerId }, Ct));

        var unlink = await client.DeleteAsync("/players/link", Ct);

        Assert.Equal(HttpStatusCode.OK, unlink.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/players/me", Ct)).StatusCode);
        // Le Joueur et ses données restent ; l'Utilisateur reste connecté et peut se relier.
        var player = Assert.Single((await client.GetFromJsonAsync<JsonElement>("/players", Ct)).EnumerateArray());
        Assert.Equal("Fanny", player.GetProperty("prenom").GetString());
        Assert.True((await client.GetFromJsonAsync<JsonElement>("/auth/me", Ct)).GetProperty("valid").GetBoolean());

        var relink = await client.PostAsJsonAsync("/players/link", new { playerId }, Ct);
        Assert.Equal(HttpStatusCode.OK, relink.StatusCode);
        var me = await ReadJsonAsync(await client.GetAsync("/players/me", Ct));
        Assert.Equal(playerId, me.GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task Supprimer_son_compte_efface_l_utilisateur_sur_tous_ses_appareils_et_garde_le_joueur()
    {
        var client = Factory.CreateSignedInClient("6101", "parti");
        var autreAppareil = Factory.CreateSignedInClient("6101", "parti");
        var second = Factory.CreateSignedInClient("6102", "reste");
        var serie = await CreateSerieAsync(client, format: 1);
        var gameId = await PlayAndWinAsync(client, serie.SeriesId, "A");
        var playerId = serie.TeamA[0];
        await ReadJsonAsync(await client.PostAsJsonAsync("/players/link", new { playerId }, Ct));
        await ReadJsonAsync(await second.PostAsJsonAsync("/players/link", new { playerId }, Ct));

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/auth/me", Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/auth/me", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await autreAppareil.GetAsync("/auth/me", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await second.GetAsync($"/games/{gameId}", Ct)).StatusCode);
        await using var db = Factory.CreateDbContext();
        Assert.False(await db.Users.AnyAsync(u => u.DiscordId == 6101, Ct));
        var joueur = await db.Players.Include(p => p.User).SingleAsync(p => p.Id == playerId, Ct);
        Assert.Equal(6102, joueur.User!.DiscordId);
    }

    [Fact]
    public async Task Le_dernier_superadministrateur_ne_supprime_pas_son_compte()
    {
        var client = Factory.CreateSignedInClient("6103", "chef");
        await using (var db = Factory.CreateDbContext())
        {
            await db.Users.ExecuteUpdateAsync(s => s.SetProperty(u => u.Role, UserRole.Utilisateur), Ct);
            await db.Users.Where(u => u.DiscordId == 6103).ExecuteUpdateAsync(s => s.SetProperty(u => u.Role, UserRole.Superadministrateur), Ct);
        }

        await AssertRefusAsync(await client.DeleteAsync("/auth/me", Ct), HttpStatusCode.Conflict, "dernier Superadministrateur");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/auth/me", Ct)).StatusCode);

        await using (var db = Factory.CreateDbContext())
        {
            db.Users.Add(new User { DiscordId = 6104, Role = UserRole.Superadministrateur });
            await db.SaveChangesAsync(Ct);
        }
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/auth/me", Ct)).StatusCode);
    }

    [Fact]
    public async Task Delier_sans_joueur_lie_renvoie_404()
    {
        var client = Factory.CreateSignedInClient(discordId: "2021");

        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/players/link", Ct)).StatusCode);
    }

    [Fact]
    public async Task Delier_ne_touche_pas_au_joueur_lie_a_quelqu_un_d_autre()
    {
        var owner = Factory.CreateSignedInClient(discordId: "2022");
        var playerId = await CreatePlayerAsync(owner, "Gilles");
        await ReadJsonAsync(await owner.PostAsJsonAsync("/players/link", new { playerId }, Ct));
        var other = Factory.CreateSignedInClient(discordId: "2023");

        var response = await other.DeleteAsync("/players/link", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var me = await ReadJsonAsync(await owner.GetAsync("/players/me", Ct));
        Assert.Equal(playerId, me.GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task Delier_n_est_pas_une_action_d_administrateur_sur_les_autres()
    {
        var owner = Factory.CreateSignedInClient(discordId: "2024");
        var playerId = await CreatePlayerAsync(owner, "Hugo");
        await ReadJsonAsync(await owner.PostAsJsonAsync("/players/link", new { playerId }, Ct));
        var admin = Factory.CreateAdminClient();

        // Sans joueur lié lui-même, l'administrateur n'a rien à délier ; le lien de Hugo reste.
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync("/players/link", Ct)).StatusCode);
        var me = await ReadJsonAsync(await owner.GetAsync("/players/me", Ct));
        Assert.Equal(playerId, me.GetProperty("id").GetInt32());
    }

    private string SaisonCourante => SaisonsDePeak.Courante(Factory.Clock.GetUtcNow().Year);

    [Fact]
    public async Task Un_joueur_refuse_une_saison_de_peak_hors_de_S24_a_la_saison_courante()
    {
        var client = Factory.CreateSignedInClient(discordId: "2010");
        var playerId = await CreatePlayerAsync(client, "Dora");
        await ReadJsonAsync(await client.PostAsJsonAsync("/players/link", new { playerId }, Ct));
        var anneeSuivante = $"S{(Factory.Clock.GetUtcNow().Year + 1) % 100}";

        foreach (var saison in new[] { "S23", anneeSuivante, "S2025", "saison", null })
        {
            var reponse = await client.PostAsJsonAsync("/players/peak",
                new { peakTier = "GOLD", peakDivision = 1, peakSeason = saison, peakLp = 0 }, Ct);
            Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        }

        var me = await ReadJsonAsync(await client.GetAsync("/players/me", Ct));
        Assert.Equal(JsonValueKind.Null, me.GetProperty("peakTier").ValueKind);
    }

    [Fact]
    public async Task Un_joueur_accepte_les_saisons_de_S24_a_la_saison_courante()
    {
        var client = Factory.CreateSignedInClient(discordId: "2011");
        var playerId = await CreatePlayerAsync(client, "Eli");
        await ReadJsonAsync(await client.PostAsJsonAsync("/players/link", new { playerId }, Ct));

        foreach (var saison in new[] { "S24", SaisonCourante })
        {
            var reponse = await client.PostAsJsonAsync("/players/peak",
                new { peakTier = "PLATINUM", peakDivision = 3, peakSeason = saison, peakLp = 0 }, Ct);
            Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
            var me = await ReadJsonAsync(await client.GetAsync("/players/me", Ct));
            Assert.Equal(saison, me.GetProperty("peakSeason").GetString());
        }
    }

    [Fact]
    public async Task Le_rang_du_peak_n_est_pas_verifie()
    {
        var client = Factory.CreateSignedInClient(discordId: "2012");
        var playerId = await CreatePlayerAsync(client, "Flo"); // GOLD II
        await ReadJsonAsync(await client.PostAsJsonAsync("/players/link", new { playerId }, Ct));

        var reponse = await client.PostAsJsonAsync("/players/peak",
            new { peakTier = "CHALLENGER", peakDivision = (int?)null, peakSeason = "S24", peakLp = 2000 }, Ct);

        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
    }

    [Fact]
    public async Task Les_saisons_proposees_sont_exposees_a_tout_utilisateur_connecte()
    {
        var client = Factory.CreateSignedInClient(discordId: "2013");

        var saisons = await ReadJsonAsync(await client.GetAsync("/players/peak/saisons", Ct));

        Assert.Equal(SaisonCourante, saisons.GetProperty("courante").GetString());
        var liste = saisons.GetProperty("saisons").EnumerateArray().Select(s => s.GetString()).ToList();
        Assert.Equal("S24", liste.First());
        Assert.Equal(SaisonCourante, liste.Last());
    }

    [Fact]
    public async Task Un_admin_refuse_aussi_une_saison_invalide_pour_un_autre_joueur()
    {
        var admin = Factory.CreateAdminClient();
        var playerId = await CreatePlayerAsync(admin, "Gus");

        var reponse = await admin.PostAsJsonAsync($"/players/{playerId}/peak",
            new { peakTier = "GOLD", peakDivision = 1, peakSeason = "S10", peakLp = 0 }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
    }

    [Fact]
    public async Task The_cost_starts_from_the_current_soloq_rank_when_the_peak_is_old()
    {
        var client = Factory.CreateSignedInClient(discordId: "2003");
        var playerId = await CreatePlayerAsync(client, "Chloe", "GOLD", "II");
        await ReadJsonAsync(await client.PostAsJsonAsync("/players/link", new { playerId }, Ct));
        await ReadJsonAsync(await client.PostAsJsonAsync("/players/peak",
            new { peakTier = "DIAMOND", peakDivision = 2, peakSeason = "S24", peakLp = 0 }, Ct));

        var cost = await ReadJsonAsync(await client.GetAsync($"/players/{playerId}/cost", Ct));

        Assert.Equal("Chloe", cost.GetProperty("name").GetString());
        Assert.Equal(2.2m, cost.GetProperty("cost").GetDecimal());
        Assert.Equal("C", cost.GetProperty("tier").GetString());
        Assert.Equal("RangSoloQ", cost.GetProperty("sourceDuCostDeDepart").GetString());
        Assert.Equal(0, cost.GetProperty("gamesTerminees").GetInt32());
        Assert.Equal(5, cost.GetProperty("gamesDePlacement").GetInt32());
    }

    [Fact]
    public async Task A_player_can_be_read_by_id()
    {
        Factory.Riot.AddAccount("Caps#EUW", "MASTER", "I", lp: 300, mainRole: "MIDDLE");
        var client = Factory.CreateSignedInClient();
        var created = await ReadJsonAsync(await client.PostAsJsonAsync("/players", new { prenom = "Rasmus", riotId = "Caps#EUW" }, Ct));
        await CompleterLesJoueursAsync();

        var player = await ReadJsonAsync(await client.GetAsync($"/players/{created.GetProperty("id").GetInt32()}", Ct));

        Assert.Equal("Rasmus", player.GetProperty("prenom").GetString());
        Assert.Equal("Caps#EUW", player.GetProperty("riotId").GetString());
        Assert.Equal("MASTER", player.GetProperty("rankTier").GetString());
        Assert.Equal(300, player.GetProperty("lp").GetInt32());
        Assert.Equal("MIDDLE", player.GetProperty("mainRole").GetString());
        Assert.True(player.TryGetProperty("currentCost", out _));
    }

    [Fact]
    public async Task Ajouter_un_joueur_ne_demande_a_riot_que_son_compte_et_ses_rangs_puis_le_reste_arrive_apres()
    {
        Factory.Riot.AddAccount("Faker#KR1", "MASTER", "I", lp: 120, mainRole: "MIDDLE", champion: "Ahri", icone: 7);
        var client = Factory.CreateSignedInClient();

        var ajoute = await ReadJsonAsync(await client.PostAsJsonAsync("/players", new { prenom = " Lee ", riotId = " Faker#KR1 " }, Ct));

        Assert.Equal(2, Factory.Riot.Requetes.Count);
        Assert.Equal("Lee", ajoute.GetProperty("prenom").GetString());
        Assert.Equal("MASTER", ajoute.GetProperty("rankTier").GetString());
        Assert.Equal(4.8m, ajoute.GetProperty("currentCost").GetDecimal());
        var url = $"/players/{ajoute.GetProperty("id").GetInt32()}";
        Assert.Equal(JsonValueKind.Null, (await ReadJsonAsync(await client.GetAsync(url, Ct))).GetProperty("mainRole").ValueKind);

        await CompleterLesJoueursAsync();

        var complet = await ReadJsonAsync(await client.GetAsync(url, Ct));
        Assert.Equal("MIDDLE", complet.GetProperty("mainRole").GetString());
        Assert.Equal("Ahri", complet.GetProperty("championFavori").GetString());
        Assert.EndsWith("/7.jpg", complet.GetProperty("avatarUrl").GetString());
        Assert.Equal(4.8m, complet.GetProperty("currentCost").GetDecimal());
    }

    [Fact]
    public async Task Un_joueur_que_riot_ne_sait_pas_completer_n_est_essaye_qu_une_fois_et_ne_bloque_pas_les_autres()
    {
        var client = Factory.CreateSignedInClient();
        await CreatePlayerAsync(client, "Ancien");
        Factory.Riot.AddAccount("Panne#EUW", "GOLD", "II");
        Factory.Riot.RolesIndisponibles.Add("Panne#EUW");
        await ReadJsonAsync(await client.PostAsJsonAsync("/players", new { prenom = "Panne", riotId = "Panne#EUW" }, Ct));

        await CompleterLesJoueursAsync(); // aucun des deux n'a d'icône : sans la limite d'un essai, ceci ne finirait pas

        var roles = (await client.GetFromJsonAsync<JsonElement>("/players", Ct)).EnumerateArray()
            .ToDictionary(p => p.GetProperty("prenom").GetString()!, p => p.GetProperty("mainRole").GetString());
        Assert.Equal("MIDDLE", roles["Ancien"]);
        Assert.Null(roles["Panne"]);
    }

    [Fact]
    public async Task Riot_en_panne_ou_un_compte_deja_pris_n_ajoute_personne_et_dit_pourquoi()
    {
        var client = Factory.CreateSignedInClient();
        await CreatePlayerAsync(client, "Deja");

        var deja = await client.PostAsJsonAsync("/players", new { prenom = "Bis", riotId = "Deja#EUW" }, Ct);
        Assert.Equal(HttpStatusCode.Conflict, deja.StatusCode);
        var sansTag = await client.PostAsJsonAsync("/players", new { prenom = "Bis", riotId = "SansTag" }, Ct);
        Assert.Equal(HttpStatusCode.NotFound, sansTag.StatusCode);
        Factory.Riot.AddAccount("Neuf#EUW", "GOLD", "II");
        (Factory.Riot.RangsIndisponibles, Factory.Riot.StatutRangs) = (true, HttpStatusCode.Forbidden);
        var panne = await client.PostAsJsonAsync("/players", new { prenom = "Neuf", riotId = "Neuf#EUW" }, Ct);
        Assert.Equal(HttpStatusCode.BadGateway, panne.StatusCode);
        Assert.Contains("clé Riot refusée", (await panne.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("detail").GetString());

        Assert.Single((await client.GetFromJsonAsync<JsonElement>("/players", Ct)).EnumerateArray());
    }

    [Fact]
    public async Task Le_rafraichissement_des_rangs_efface_le_rang_d_une_file_ou_le_joueur_n_est_plus_classe()
    {
        var client = Factory.CreateSignedInClient();
        Factory.Riot.AddAccount("Duo#EUW", "GOLD", "II", lp: 40, flexTier: "SILVER", flexDivision: "I", flexLp: 10);
        var playerId = (await ReadJsonAsync(await client.PostAsJsonAsync("/players", new { prenom = "Duo", riotId = "Duo#EUW" }, Ct)))
            .GetProperty("id").GetInt32();

        // Riot répond : le joueur est toujours classé en SoloQ, plus en Flex.
        Factory.Riot.AddAccount("Duo#EUW", "PLATINUM", "IV", lp: 5);
        await RafraichirLesRangsAsync();

        var player = await ReadJsonAsync(await client.GetAsync($"/players/{playerId}", Ct));
        Assert.Equal(("PLATINUM", 4), (player.GetProperty("rankTier").GetString(), player.GetProperty("rankDivision").GetInt32()));
        Assert.Equal(JsonValueKind.Null, player.GetProperty("flexRankTier").ValueKind);
        Assert.Equal(JsonValueKind.Null, player.GetProperty("flexRankDivision").ValueKind);
        Assert.Equal(JsonValueKind.Null, player.GetProperty("flexLp").ValueKind);
    }

    [Fact]
    public async Task Sans_reponse_de_riot_le_rafraichissement_garde_les_derniers_rangs_connus()
    {
        var client = Factory.CreateSignedInClient();
        Factory.Riot.AddAccount("Duo#EUW", "GOLD", "II", lp: 40, flexTier: "SILVER", flexDivision: "I", flexLp: 10);
        var playerId = (await ReadJsonAsync(await client.PostAsJsonAsync("/players", new { prenom = "Duo", riotId = "Duo#EUW" }, Ct)))
            .GetProperty("id").GetInt32();

        Factory.Riot.RangsIndisponibles = true;
        await RafraichirLesRangsAsync();

        var player = await ReadJsonAsync(await client.GetAsync($"/players/{playerId}", Ct));
        Assert.Equal("GOLD", player.GetProperty("rankTier").GetString());
        Assert.Equal("SILVER", player.GetProperty("flexRankTier").GetString());
    }

    private async Task RafraichirLesRangsAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IPlayerService>().RefreshAllRanksAsync();
    }
}
