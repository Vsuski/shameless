using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Shameless.Application.Entities;
using Shameless.Application.Picker;
using Shameless.Tests.Integration.Infrastructure;
using static Shameless.Tests.Integration.Infrastructure.RapportsDeTest;

namespace Shameless.Tests.Integration;

/// <summary>
/// Avant la Draft de champions de chaque game : les Rôles de chaque Équipe, puis le Side (ADR 0030). L'organisateur les
/// règle depuis l'Écran de préparation ; chaque Capitaine règle les rôles de son Équipe, et le perdant de la game
/// précédente choisit son side, depuis son Lien capitaine.
/// </summary>
public class RolesEtSidesTests(ApiFactory factory) : IntegrationTest(factory)
{
    private static readonly string[] CinqRoles = ["Top", "Jungle", "Mid", "Adc", "Support"];

    private sealed record Serie(int Id, int[] TeamA, int[] TeamB, string LienA, string LienB, string LienSpectateur);

    /// <summary>Une Série dont les Capitaines ont rejoint ; <paramref name="avecRoles"/> : l'organisateur a donné les cinq rôles des deux Équipes.</summary>
    private async Task<Serie> PreparerAsync(HttpClient client, int format = 3, bool fearless = false, bool avecRoles = false)
    {
        var serie = await CreateSerieAsync(client, format, fearless);
        await RejoindreLesCapitainesAsync(client, serie.SeriesId);
        if (avecRoles)
        {
            await CinqRolesAsync(client, serie.SeriesId, serie.TeamA);
            await CinqRolesAsync(client, serie.SeriesId, serie.TeamB);
        }
        var liens = await ReadJsonAsync(await client.GetAsync($"/series/{serie.SeriesId}/liens", Ct));
        return new Serie(serie.SeriesId, serie.TeamA, serie.TeamB,
            liens.GetProperty("lienCapitaineA").GetString()!,
            liens.GetProperty("lienCapitaineB").GetString()!,
            liens.GetProperty("lienSpectateur").GetString()!);
    }

    private static string Url(string lien, string suite = "") => $"/liens/{Uri.EscapeDataString(lien)}{suite}";

    private Task<HttpResponseMessage> RoleParOrganisateurAsync(HttpClient client, int seriesId, int playerId, string role) =>
        client.PutAsJsonAsync($"/series/{seriesId}/roles/{playerId}", new { role }, Ct);

    private Task<HttpResponseMessage> RoleParLienAsync(string lien, int playerId, string role) =>
        Factory.CreateAnonymousClient().PutAsJsonAsync(Url(lien, $"/roles/{playerId}"), new { role }, Ct);

    private Task<HttpResponseMessage> SideParOrganisateurAsync(HttpClient client, int seriesId, string side) =>
        client.PutAsJsonAsync($"/series/{seriesId}/side", new { side }, Ct);

    private Task<HttpResponseMessage> SideParLienAsync(string lien, string side) =>
        Factory.CreateAnonymousClient().PutAsJsonAsync(Url(lien, "/side"), new { side }, Ct);

    private Task<HttpResponseMessage> PretAsync(string lien) =>
        Factory.CreateAnonymousClient().PutAsJsonAsync(Url(lien, "/pret"), new { pret = true }, Ct);

    private async Task<JsonElement> SerieAsync(HttpClient client, int id) =>
        await ReadJsonAsync(await client.GetAsync($"/series/{id}", Ct));

    private async Task<JsonElement> LienAsync(string lien) =>
        await ReadJsonAsync(await Factory.CreateAnonymousClient().GetAsync(Url(lien), Ct));

    private static string?[] Roles(JsonElement equipe) =>
        equipe.EnumerateArray().Select(j => j.GetProperty("role").ValueKind == JsonValueKind.Null ? null : j.GetProperty("role").GetString()).ToArray();

    /// <summary>L'organisateur donne les cinq rôles, dans l'ordre Top, Jungle, Mid, Adc, Support, à une Équipe.</summary>
    private async Task CinqRolesAsync(HttpClient client, int seriesId, int[] equipe)
    {
        for (var i = 0; i < 5; i++)
            await ReadJsonAsync(await RoleParOrganisateurAsync(client, seriesId, equipe[i], CinqRoles[i]));
    }

    [Fact]
    public async Task Les_roles_sont_pre_remplis_avec_le_role_principal_sans_autorole()
    {
        var client = Factory.CreateSignedInClient();
        var serie = await PreparerAsync(client);

        // Les joueurs de test jouent tous mid en SoloQ.
        Assert.All(Roles((await SerieAsync(client, serie.Id)).GetProperty("teamA")), r => Assert.Equal("Mid", r));
        Assert.All(Roles((await LienAsync(serie.LienSpectateur)).GetProperty("preparation").GetProperty("teamB")), r => Assert.Equal("Mid", r));
    }

    [Fact]
    public async Task L_organisateur_et_le_capitaine_modifient_les_roles_et_le_capitaine_seulement_ceux_de_son_equipe()
    {
        var client = Factory.CreateSignedInClient();
        var serie = await PreparerAsync(client);

        await ReadJsonAsync(await RoleParOrganisateurAsync(client, serie.Id, serie.TeamA[0], "Top"));
        var parLien = await ReadJsonAsync(await RoleParLienAsync(serie.LienA, serie.TeamA[1], "Jungle"));

        Assert.Equal(["Top", "Jungle", "Mid", "Mid", "Mid"], Roles(parLien.GetProperty("preparation").GetProperty("teamA")));
        Assert.Equal(["Top", "Jungle", "Mid", "Mid", "Mid"], Roles((await SerieAsync(client, serie.Id)).GetProperty("teamA")));
        await AssertRefusAsync(await RoleParLienAsync(serie.LienA, serie.TeamB[0], "Top"), HttpStatusCode.BadRequest, "ton Équipe");
        await AssertRefusAsync(await RoleParLienAsync(serie.LienSpectateur, serie.TeamA[0], "Top"), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Un_capitaine_n_est_pret_qu_avec_cinq_roles_distincts_et_un_side_choisi()
    {
        var client = Factory.CreateSignedInClient();
        var serie = await PreparerAsync(client);

        await AssertRefusAsync(await PretAsync(serie.LienA), HttpStatusCode.Conflict, "side");
        Assert.Contains("side", (await LienAsync(serie.LienA)).GetProperty("pretRefuse").GetString());

        await ReadJsonAsync(await SideParOrganisateurAsync(client, serie.Id, "red"));
        await AssertRefusAsync(await PretAsync(serie.LienA), HttpStatusCode.Conflict, "rôles");

        await CinqRolesAsync(client, serie.Id, serie.TeamA);
        Assert.Equal(JsonValueKind.Null, (await LienAsync(serie.LienA)).GetProperty("pretRefuse").ValueKind);
        (await PretAsync(serie.LienA)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Le_side_de_la_game_1_est_celui_choisi_par_l_organisateur_et_les_roles_sont_copies_sur_la_game()
    {
        var client = Factory.CreateSignedInClient();
        var serie = await PreparerAsync(client, avecRoles: true);

        var choisi = await ReadJsonAsync(await SideParOrganisateurAsync(client, serie.Id, "red"));
        Assert.Equal("red", choisi.GetProperty("preparation").GetProperty("sideEquipeA").GetString());
        Assert.Equal("red", (await LienAsync(serie.LienSpectateur)).GetProperty("preparation").GetProperty("sideEquipeA").GetString());
        (await PretAsync(serie.LienA)).EnsureSuccessStatusCode();
        (await PretAsync(serie.LienB)).EnsureSuccessStatusCode();

        var game = (await SerieAsync(client, serie.Id)).GetProperty("games")[0];
        Assert.Equal("red", game.GetProperty("teamASide").GetString());
        Assert.Equal(CinqRoles, Roles(game.GetProperty("teamA")));
        var draft = await ReadJsonAsync(await Factory.CreateAnonymousClient().GetAsync(Url(serie.LienSpectateur, "/draft-champions"), Ct));
        Assert.Equal(CinqRoles, Roles(draft.GetProperty("teamB")));
    }

    [Fact]
    public async Task Pile_ou_face_est_tire_et_enregistre_par_le_serveur()
    {
        var client = Factory.CreateSignedInClient();
        var serie = await PreparerAsync(client);

        Factory.Random.ImposerLeProchainTirage(1);
        var choisi = await ReadJsonAsync(await SideParOrganisateurAsync(client, serie.Id, "pile-ou-face"));
        Factory.Random.LibererLeTirage();

        Assert.Equal("red", choisi.GetProperty("preparation").GetProperty("sideEquipeA").GetString());
        Assert.Equal("red", (await SerieAsync(client, serie.Id)).GetProperty("preparation").GetProperty("sideEquipeA").GetString());
    }

    [Fact]
    public async Task Le_perdant_choisit_le_side_de_la_game_suivante_et_le_gagnant_ne_le_peut_pas()
    {
        var client = Factory.CreateSignedInClient();
        var serie = await PreparerAsync(client, avecRoles: true);
        await AssertRefusAsync(await SideParLienAsync(serie.LienA, "blue"), HttpStatusCode.Conflict, "organisateur");
        await PlayAndWinAsync(client, serie.Id, "A");

        var lien = await LienAsync(serie.LienB);
        Assert.Equal("B", lien.GetProperty("preparation").GetProperty("choixDuSide").GetString());
        Assert.Equal(JsonValueKind.Null, lien.GetProperty("preparation").GetProperty("sideEquipeA").ValueKind);
        await AssertRefusAsync(await SideParLienAsync(serie.LienA, "red"), HttpStatusCode.Conflict, "Équipe B");
        await AssertRefusAsync(await PretAsync(serie.LienA), HttpStatusCode.Conflict, "side");

        var choisi = await ReadJsonAsync(await SideParLienAsync(serie.LienB, "blue"));

        Assert.Equal("red", choisi.GetProperty("preparation").GetProperty("sideEquipeA").GetString());
        (await PretAsync(serie.LienA)).EnsureSuccessStatusCode();
        (await PretAsync(serie.LienB)).EnsureSuccessStatusCode();
        Assert.Equal("red", (await SerieAsync(client, serie.Id)).GetProperty("games")[1].GetProperty("teamASide").GetString());
    }

    [Fact]
    public async Task L_organisateur_peut_choisir_le_side_a_la_place_du_perdant()
    {
        var client = Factory.CreateSignedInClient();
        var serie = await PreparerAsync(client, avecRoles: true);
        await PlayAndWinAsync(client, serie.Id, "A");

        await ReadJsonAsync(await SideParOrganisateurAsync(client, serie.Id, "blue"));

        Assert.Equal("blue", (await LienAsync(serie.LienB)).GetProperty("preparation").GetProperty("sideEquipeA").GetString());
    }

    [Fact]
    public async Task Rien_ne_change_une_fois_la_draft_demarree()
    {
        var client = Factory.CreateSignedInClient();
        var serie = await PreparerAsync(client);
        await PlayGameAsync(client, serie.Id);

        await AssertRefusAsync(await RoleParOrganisateurAsync(client, serie.Id, serie.TeamA[0], "Support"), HttpStatusCode.Conflict);
        await AssertRefusAsync(await SideParOrganisateurAsync(client, serie.Id, "red"), HttpStatusCode.Conflict);
        Assert.Empty((await SerieAsync(client, serie.Id)).GetProperty("preparation").GetProperty("rolesModifiables").EnumerateArray());
    }

    [Fact]
    public async Task En_fearless_les_roles_sont_figes_apres_la_game_1_sinon_ils_changent_entre_les_games()
    {
        var client = Factory.CreateSignedInClient();
        var fearless = await PreparerAsync(client, fearless: true, avecRoles: true);
        await PlayAndWinAsync(client, fearless.Id, "A");

        await AssertRefusAsync(await RoleParOrganisateurAsync(client, fearless.Id, fearless.TeamA[0], "Support"),
            HttpStatusCode.Conflict, "Fearless");

        var client2 = Factory.CreateSignedInClient();
        await ReadJsonAsync(await client2.PostAsync($"/series/{fearless.Id}/stop", null, Ct));
        var normale = await ReadJsonAsync(await client2.PostAsJsonAsync("/series",
            new { teamA = fearless.TeamA, teamB = fearless.TeamB, format = 3, fearless = false }, Ct));
        var normaleId = normale.GetProperty("seriesId").GetInt32();
        await CinqRolesAsync(client2, normaleId, fearless.TeamA);
        await CinqRolesAsync(client2, normaleId, fearless.TeamB);
        await PlayAndWinAsync(client2, normaleId, "A");

        await ReadJsonAsync(await RoleParOrganisateurAsync(client2, normaleId, fearless.TeamA[0], "Support"));
    }

    [Fact]
    public async Task En_fearless_seule_l_equipe_aux_roles_incomplets_les_rouvre()
    {
        var client = Factory.CreateSignedInClient();
        var serie = await PreparerAsync(client, fearless: true, avecRoles: true);
        await PlayAndWinAsync(client, serie.Id, "A");
        await using (var db = Factory.CreateDbContext())
            await db.Set<SeriesPlayer>().Where(p => p.SeriesId == serie.Id && p.PlayerId == serie.TeamB[0])
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Role, (Role?)null), Ct);

        var preparation = (await SerieAsync(client, serie.Id)).GetProperty("preparation");
        Assert.Equal(["B"], preparation.GetProperty("rolesModifiables").EnumerateArray().Select(e => e.GetString()));
        await AssertRefusAsync(await RoleParOrganisateurAsync(client, serie.Id, serie.TeamA[0], "Support"),
            HttpStatusCode.Conflict, "Fearless");
        await ReadJsonAsync(await RoleParOrganisateurAsync(client, serie.Id, serie.TeamB[0], "Top"));
    }

    [Fact]
    public async Task En_blind_pick_le_refus_apres_le_lancement_parle_de_la_game_et_pas_d_une_draft()
    {
        var client = Factory.CreateSignedInClient();
        var created = await CreateSerieAsync(client, modeDeDraft: "BlindPick");
        await PlayGameAsync(client, created.SeriesId);

        foreach (var refus in new[]
                 {
                     await SideParOrganisateurAsync(client, created.SeriesId, "red"),
                     await RoleParOrganisateurAsync(client, created.SeriesId, created.TeamA[0], "Support")
                 })
        {
            Assert.Equal(HttpStatusCode.Conflict, refus.StatusCode);
            var detail = (await refus.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("detail").GetString();
            Assert.Contains("La game a démarré", detail);
            Assert.DoesNotContain("draft", detail);
        }
    }

    [Fact]
    public async Task Une_game_ajoutee_deja_jouee_garde_le_side_automatique_et_laisse_le_choix_a_la_prochaine()
    {
        var client = Factory.CreateSignedInClient();
        var serie = await PreparerAsync(client, avecRoles: true);
        await ReadJsonAsync(await SideParOrganisateurAsync(client, serie.Id, "red"));

        Factory.Random.ImposerLeProchainTirage(0);
        var apres = await ReadJsonAsync(await client.PostAsJsonAsync($"/series/{serie.Id}/games-jouees", new { winner = "A" }, Ct));
        Factory.Random.LibererLeTirage();

        Assert.Equal("blue", apres.GetProperty("games")[0].GetProperty("teamASide").GetString());
        Assert.Equal("red", apres.GetProperty("preparation").GetProperty("sideEquipeA").GetString());
    }

    [Fact]
    public async Task Changer_un_role_remet_pas_pret_le_capitaine_de_l_equipe()
    {
        var client = Factory.CreateSignedInClient();
        var serie = await PreparerAsync(client);
        await CinqRolesAsync(client, serie.Id, serie.TeamA);
        await ReadJsonAsync(await SideParOrganisateurAsync(client, serie.Id, "blue"));
        (await PretAsync(serie.LienA)).EnsureSuccessStatusCode();

        await ReadJsonAsync(await RoleParOrganisateurAsync(client, serie.Id, serie.TeamA[0], "Jungle"));

        Assert.False((await LienAsync(serie.LienA)).GetProperty("pret").GetBoolean());
    }

    [Fact]
    public async Task Changer_le_side_remet_pas_prets_les_capitaines_et_le_redonner_identique_ne_change_rien()
    {
        var client = Factory.CreateSignedInClient();
        var serie = await PreparerAsync(client);
        await CinqRolesAsync(client, serie.Id, serie.TeamA);
        await ReadJsonAsync(await SideParOrganisateurAsync(client, serie.Id, "blue"));
        (await PretAsync(serie.LienA)).EnsureSuccessStatusCode();

        await ReadJsonAsync(await SideParOrganisateurAsync(client, serie.Id, "blue"));
        Assert.True((await LienAsync(serie.LienA)).GetProperty("pret").GetBoolean());

        await ReadJsonAsync(await SideParOrganisateurAsync(client, serie.Id, "red"));
        Assert.False((await LienAsync(serie.LienA)).GetProperty("pret").GetBoolean());
    }

    [Theory]
    [InlineData(false, new[] { "Mid", "Jungle", "Top", "Adc", "Support" })]
    [InlineData(true, new[] { "Top", "Jungle", "Mid", "Adc", "Support" })]
    public async Task Sans_fearless_les_roles_de_la_game_suivante_reprennent_ceux_vus_par_le_Companion(bool fearless, string[] attendus)
    {
        var client = Factory.CreateSignedInClient();
        var serie = await PreparerAsync(client, fearless: fearless, avecRoles: true);
        await ReadJsonAsync(await SideParOrganisateurAsync(client, serie.Id, "blue"));
        (await PretAsync(serie.LienA)).EnsureSuccessStatusCode();
        (await PretAsync(serie.LienB)).EnsureSuccessStatusCode();

        // A1 (déclaré top) et A3 (déclaré mid) ont échangé pendant la game ; l'Équipe B a joué comme déclaré.
        string[] vus = ["MIDDLE", "JUNGLE", "TOP", "BOTTOM", "UTILITY", "TOP", "JUNGLE", "MIDDLE", "BOTTOM", "UTILITY"];
        await ReadJsonAsync(await EnvoyerRapportAsync(await CodeCompanionAsync(client, serie.Id), Rapport("EUW1_7300000002", "blue", "A",
            statsDe: i => new { kills = 3, deaths = 2, assists = 9, totalMinionsKilled = 40, teamPosition = vus[i] },
            donnees: new { gameDuration = 1800, gameMode = "CLASSIC", gameType = "CUSTOM_GAME" })));

        var apres = await SerieAsync(client, serie.Id);
        Assert.Equal(attendus, Roles(apres.GetProperty("teamA")));
        Assert.Equal(CinqRoles, Roles(apres.GetProperty("teamB")));
    }

    [Theory]
    [InlineData("MIDDLE", "Mid", "Partie")]
    [InlineData(null, "Support", "Declare")]
    public async Task La_position_vue_par_le_Companion_fait_foi_et_le_role_declare_la_remplace_quand_elle_manque(
        string? position, string role, string source)
    {
        var client = Factory.CreateSignedInClient();
        var serie = await PreparerAsync(client, avecRoles: true);
        await ReadJsonAsync(await SideParOrganisateurAsync(client, serie.Id, "blue"));
        (await PretAsync(serie.LienA)).EnsureSuccessStatusCode();
        (await PretAsync(serie.LienB)).EnsureSuccessStatusCode();

        // A5 a déclaré Support ; le Companion le voit mid (un swap pendant la game), ou ne donne pas de position.
        await ReadJsonAsync(await EnvoyerRapportAsync(await CodeCompanionAsync(client, serie.Id), Rapport("EUW1_7300000001", "blue", "A",
            statsDe: _ => new { kills = 3, deaths = 2, assists = 9, totalMinionsKilled = 40, teamPosition = position },
            donnees: new { gameDuration = 1800, gameMode = "CLASSIC", gameType = "CUSTOM_GAME" })));

        var fiche = await ReadJsonAsync(await client.GetAsync($"/players/{serie.TeamA[4]}/fiche", Ct));
        var performance = fiche.GetProperty("games")[0].GetProperty("performance");
        Assert.Equal(role, performance.GetProperty("role").GetString());
        Assert.Equal(source, performance.GetProperty("sourceDuRole").GetString());
    }
}
