using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shameless.Application.Entities;
using Shameless.Application.Picker;
using Shameless.Application.BackgroundJobs;

namespace Shameless.Tests.Integration.Infrastructure;

/// <summary>Chaque test part d'une base vide.</summary>
public abstract class IntegrationTest(ApiFactory factory) : IAsyncLifetime
{
    protected ApiFactory Factory { get; } = factory;

    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await Factory.ResetAsync();

    /// <summary>
    /// Une seule Série en cours par Soirée : pour tester deux Séries simultanées (concurrence, données d'avant la règle),
    /// la Série <paramref name="seriesId"/> sort de sa Soirée le temps que <paramref name="creer"/> crée l'autre.
    /// </summary>
    protected async Task<T> AvecUneAutreSerieEnCoursAsync<T>(int seriesId, Func<Task<T>> creer)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Shameless.Infrastructure.Data.AppDbContext>();
        var serie = db.BestOfSeries.Where(s => s.Id == seriesId);
        var soiree = await serie.Select(s => s.SoireeId).SingleAsync(Ct);
        await serie.ExecuteUpdateAsync(u => u.SetProperty(s => s.SoireeId, (int?)null), Ct);
        try { return await creer(); }
        finally { await serie.ExecuteUpdateAsync(u => u.SetProperty(s => s.SoireeId, soiree), Ct); }
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    protected async Task<int> CreatePlayerAsync(HttpClient client, string prenom, string tier = "GOLD", string division = "IV")
    {
        var riotId = $"{prenom}#EUW";
        Factory.Riot.AddAccount(riotId, tier, division);
        var response = await client.PostAsJsonAsync("/players", new { prenom, riotId }, Ct);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        return body.GetProperty("id").GetInt32();
    }

    protected async Task<int[]> CreatePlayersAsync(HttpClient client, params string[] prenoms)
    {
        var ids = new List<int>();
        foreach (var prenom in prenoms)
            ids.Add(await CreatePlayerAsync(client, prenom));
        return ids.ToArray();
    }

    /// <summary>Fait le travail du job : lit chez Riot le rôle, le champion et l'icône des joueurs ajoutés.</summary>
    protected async Task CompleterLesJoueursAsync()
    {
        var job = ActivatorUtilities.CreateInstance<CompletionDesJoueursJob>(Factory.Services);
        while (await job.CompleterLeSuivantAsync()) { }
    }

    /// <summary>L'Utilisateur Discord <paramref name="discordId"/> se connecte et se lie à ce joueur.</summary>
    protected async Task LierADiscordAsync(int playerId, string discordId) =>
        await ReadJsonAsync(await Factory.CreateSignedInClient(discordId)
            .PostAsJsonAsync("/players/link", new { playerId }, Ct));

    /// <summary>Passe le site en privé (ADR 0027) : sans session, plus aucune lecture.</summary>
    protected async Task FermerLeSiteAsync() =>
        await ReadJsonAsync(await Factory.CreateAdminClient().PutAsJsonAsync("/administration/reglages", new { sitePublic = false }, Ct));

    /// <summary>Ouvre une Soirée et renvoie son id.</summary>
    protected async Task<int> OpenSoireeAsync(HttpClient client)
    {
        var soiree = await ReadJsonAsync(await client.PostAsync("/soirees", null, Ct));
        return soiree.GetProperty("id").GetInt32();
    }

    /// <summary>
    /// Ouvre une Soirée si besoin, enregistre dix joueurs (A1…A5, B1…B5) et crée une Série entre
    /// l'Équipe A (A1…A5) et l'Équipe B (B1…B5).
    /// </summary>
    protected async Task<CreatedSerie> CreateSerieAsync(HttpClient client, int format = 3, bool fearless = false, string modeDeDraft = "Tournament")
    {
        var open = await ReadJsonAsync(await client.GetAsync("/soirees/open", Ct));
        if (open.GetProperty("soiree").ValueKind == JsonValueKind.Null)
            await OpenSoireeAsync(client);

        var ids = await CreatePlayersAsync(client, "A1", "A2", "A3", "A4", "A5", "B1", "B2", "B3", "B4", "B5");
        await CompleterLesJoueursAsync();
        int[] teamA = ids[..5], teamB = ids[5..];
        var serie = await ReadJsonAsync(await client.PostAsJsonAsync("/series",
            new { teamA, teamB, format, fearless, modeDeDraft }, Ct));
        return new CreatedSerie(serie.GetProperty("seriesId").GetInt32(), teamA, teamB);
    }

    /// <summary>
    /// Lance la prochaine game de la Série (les deux Capitaines prêts) et renvoie son id ; sa Draft de champions est ouverte. Le Side est automatique : pour la
    /// première game, <paramref name="teamASide"/> impose le résultat du pile ou face (null laisse le
    /// hasard de la graine) ; les suivantes alternent et ignorent ce paramètre.
    /// </summary>
    protected async Task<int> PlayGameAsync(HttpClient client, int seriesId, string? teamASide = "blue")
    {
        await RejoindreLesCapitainesAsync(client, seriesId);
        if (teamASide != null)
            Factory.Random.ImposerLeProchainTirage(teamASide == "blue" ? 0 : 1);
        await SeMettreTousPretsAsync(client, seriesId);
        Factory.Random.LibererLeTirage();
        var games = (await ReadJsonAsync(await client.GetAsync($"/series/{seriesId}", Ct))).GetProperty("games");
        return games[games.GetArrayLength() - 1].GetProperty("id").GetInt32();
    }

    /// <summary>
    /// Les deux Capitaines se mettent « prêts » : la Game est créée et sa Draft de champions s'ouvre
    /// (c'est le seul moyen de lancer une game, la première comme les suivantes). L'organisateur a d'abord préparé la game
    /// (<see cref="PreparerLaGameAsync"/>). Les games ainsi lancées n'ont pas de rôle déclaré, comme celles d'avant
    /// l'ADR 0030 : leur note suit la position du rapport, ce que ces scénarios attendent ; les rôles posés pour l'occasion
    /// sont retirés de la Série (une Autorole reste). RolesEtSidesTests couvre le rôle déclaré.
    /// </summary>
    protected async Task SeMettreTousPretsAsync(HttpClient client, int seriesId)
    {
        var rolesPoses = await PreparerLaGameAsync(client, seriesId);
        var liens = await ReadJsonAsync(await client.GetAsync($"/series/{seriesId}/liens", Ct));
        foreach (var nom in new[] { "lienCapitaineA", "lienCapitaineB" })
            (await Factory.CreateAnonymousClient().PutAsJsonAsync(
                $"/liens/{Uri.EscapeDataString(liens.GetProperty(nom).GetString()!)}/pret", new { pret = true }, Ct))
                .EnsureSuccessStatusCode();

        await using var db = Factory.CreateDbContext();
        await db.Set<CustomGameParticipant>().Where(p => p.CustomGame.SeriesId == seriesId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Role, (Role?)null), Ct);
        if (rolesPoses)
            await db.Set<SeriesPlayer>().Where(p => p.SeriesId == seriesId)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Role, (Role?)null), Ct);
    }

    /// <summary>
    /// L'organisateur prépare la prochaine game comme l'ancien side automatique (ADR 0030) : les cinq rôles de chaque Équipe
    /// quand ils ne sont pas complets (Top, Jungle, Mid, Adc, Support dans l'ordre de la composition), puis le side s'il n'est
    /// pas choisi : pile ou face pour la première game (le tirage imposé s'y applique), l'inverse de la précédente ensuite.
    /// Vrai s'il a dû poser des rôles.
    /// </summary>
    protected async Task<bool> PreparerLaGameAsync(HttpClient client, int seriesId)
    {
        var rolesPoses = false;
        string[] roles = ["Top", "Jungle", "Mid", "Adc", "Support"];
        var serie = await ReadJsonAsync(await client.GetAsync($"/series/{seriesId}", Ct));
        var preparation = serie.GetProperty("preparation");
        var modifiables = preparation.GetProperty("rolesModifiables").EnumerateArray().Select(e => e.GetString()).ToList();
        foreach (var equipe in new[] { "A", "B" })
        {
            var joueurs = serie.GetProperty($"team{equipe}").EnumerateArray().ToList();
            var actuels = joueurs.Select(j => j.GetProperty("role").ToString()).ToList();
            if (!modifiables.Contains(equipe) || actuels.Order().SequenceEqual(roles.Order())) continue;
            rolesPoses = true;
            for (var i = 0; i < joueurs.Count; i++)
                await ReadJsonAsync(await client.PutAsJsonAsync(
                    $"/series/{seriesId}/roles/{joueurs[i].GetProperty("playerId").GetInt32()}", new { role = roles[i] }, Ct));
        }

        if (preparation.GetProperty("sideEquipeA").ValueKind != JsonValueKind.Null || serie.GetProperty("outcome").GetString() != "EnCours")
            return rolesPoses;
        var games = serie.GetProperty("games");
        var side = games.GetArrayLength() == 0 ? "pile-ou-face"
            : games[games.GetArrayLength() - 1].GetProperty("teamASide").GetString() == "blue" ? "red" : "blue";
        await ReadJsonAsync(await client.PutAsJsonAsync($"/series/{seriesId}/side", new { side }, Ct));
        return rolesPoses;
    }

    /// <summary>Les deux Capitaines ouvrent leur Lien capitaine : la draft peut être lancée (ADR 0017).</summary>
    protected async Task RejoindreLesCapitainesAsync(HttpClient client, int seriesId)
    {
        await DesignerLesCapitainesAbsentsAsync(client, seriesId);
        var liens = await ReadJsonAsync(await client.GetAsync($"/series/{seriesId}/liens", Ct));
        foreach (var nom in new[] { "lienCapitaineA", "lienCapitaineB" })
            (await Factory.CreateAnonymousClient()
                .GetAsync($"/liens/{Uri.EscapeDataString(liens.GetProperty(nom).GetString()!)}", Ct)).EnsureSuccessStatusCode();
    }

    /// <summary>Désigne le premier joueur de chaque Équipe comme Capitaine, quand elle n'en a pas encore.</summary>
    protected async Task DesignerLesCapitainesAbsentsAsync(HttpClient client, int seriesId)
    {
        var serie = await ReadJsonAsync(await client.GetAsync($"/series/{seriesId}", Ct));
        foreach (var equipe in new[] { "A", "B" })
            if (serie.GetProperty($"capitaine{equipe}").ValueKind == JsonValueKind.Null)
                await ReadJsonAsync(await client.PutAsJsonAsync($"/series/{seriesId}/capitaines/{equipe}",
                    new
                    {
                        designation = "Manuel",
                        playerId = serie.GetProperty($"team{equipe}")[0].GetProperty("playerId").GetInt32()
                    }, Ct));
    }

    /// <summary>Lance la prochaine game de la Série et saisit l'Équipe gagnante.</summary>
    protected async Task<int> PlayAndWinAsync(HttpClient client, int seriesId, string winner, string? teamASide = "blue")
    {
        var gameId = await PlayGameAsync(client, seriesId, teamASide);
        await ReadJsonAsync(await client.PutAsJsonAsync($"/games/{gameId}/result", new { winner }, Ct));
        return gameId;
    }

    protected static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    /// <summary>Le code Companion de la Série, lu par l'organisateur connecté.</summary>
    protected async Task<string> CodeCompanionAsync(HttpClient client, int seriesId) =>
        (await ReadJsonAsync(await client.GetAsync($"/series/{seriesId}/code-companion", Ct)))
            .GetProperty("code").GetString()!;

    protected static readonly string[] VingtChampions =
    [
        "Ahri", "Garen", "LeeSin", "Jinx", "Thresh", "Annie", "Ashe", "Braum", "Darius", "Ezreal",
        "Fiora", "Galio", "Irelia", "Janna", "Karma", "Lulu", "Malphite", "Nami", "Orianna", "Pyke"
    ];

    /// <summary>
    /// Les capitaines jouent les tours de la Draft de champions de la game en attente, du tour courant au
    /// tour <paramref name="jusquau"/> (le dernier par défaut). La fin de la draft est le Début de la Game
    /// (ADR 0017).
    /// </summary>
    protected async Task JouerLaDraftAsync(HttpClient client, int seriesId, int gameId, int jusquau = 20)
    {
        var liens = await ReadJsonAsync(await client.GetAsync($"/series/{seriesId}/liens", Ct));
        while (true)
        {
            var etat = await ReadJsonAsync(await client.GetAsync($"/games/{gameId}/draft-champions", Ct));
            if (etat.GetProperty("tourCourant").ValueKind == JsonValueKind.Null) return;
            var tour = etat.GetProperty("tourCourant");
            var numero = tour.GetProperty("numero").GetInt32();
            if (numero > jusquau) return;
            var lien = liens.GetProperty($"lienCapitaine{tour.GetProperty("equipe").GetString()}").GetString()!;
            await ReadJsonAsync(await Factory.CreateAnonymousClient().PostAsJsonAsync(
                $"/liens/{Uri.EscapeDataString(lien)}/draft-champions/actions",
                new { tour = numero, championId = VingtChampions[numero - 1] }, Ct));
        }
    }

    /// <summary>Le Companion, sans connexion, envoie un rapport de fin de game avec ce code.</summary>
    protected async Task<HttpResponseMessage> EnvoyerRapportAsync(string code, object rapport) =>
        await Factory.CreateAnonymousClient().PostAsJsonAsync(
            $"/companion/{Uri.EscapeDataString(code)}/rapports", rapport, Ct);

    /// <summary>Un refus de l'API : ce statut, en problem+json avec un détail lisible.</summary>
    protected static async Task AssertRefusAsync(HttpResponseMessage response, HttpStatusCode status, string message = "")
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var detail = (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("detail").GetString();
        Assert.False(string.IsNullOrWhiteSpace(detail));
        Assert.Contains(message, detail);
    }
}

public sealed record CreatedSerie(int SeriesId, int[] TeamA, int[] TeamB);
