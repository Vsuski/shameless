using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Shameless.Application.Joueurs;
using Shameless.Infrastructure.Integrations.Opgg;

namespace Shameless.Tests.Integration;

/// <summary>Le vrai lecteur d'OP.GG sur un faux transport ; les textes suivent la forme relevée le 30 décembre 2026.</summary>
public class PeaksOpggServiceTests
{
    private const string EnTete =
        "class LolGetSummonerProfile: data\nclass Data: summoner\nclass Summoner: previous_season_tiers,current_season_high_tiers\n"
        + "class PreviousSeasonTier: season_id,rank_entries\nclass RankEntrie: game_type,high_rank_info\nclass HighRankInfo: tier,division,lp\nclass RankEntrie1: game_type\n\n";

    private sealed class FauxOpgg(string corps, HttpStatusCode statut = HttpStatusCode.OK) : HttpMessageHandler
    {
        public string? Demande { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Demande = await request.Content!.ReadAsStringAsync(ct);
            return new(statut) { Content = new StringContent(corps) };
        }
    }

    private static string Resultat(string texte) =>
        JsonSerializer.Serialize(new { jsonrpc = "2.0", id = 1, result = new { content = new[] { new { type = "text", text = texte } } } });

    private static Task<IReadOnlyList<PeakDeSaison>?> LireAsync(string corps, HttpStatusCode statut = HttpStatusCode.OK) =>
        new PeaksOpggService(new HttpClient(new FauxOpgg(corps, statut)), NullLogger<PeaksOpggService>.Instance).GetPeaksSoloQAsync("Un Joueur#EUW");

    [Fact]
    public async Task Lit_le_peak_solo_de_chaque_saison_connue_et_ignore_le_flex()
    {
        var peaks = await LireAsync(Resultat(EnTete
            + "LolGetSummonerProfile(Data(Summoner([PreviousSeasonTier(31,[RankEntrie(\"SOLORANKED\",HighRankInfo(\"EMERALD\",4,48)),RankEntrie(\"FLEXRANKED\",HighRankInfo(\"CHALLENGER\",1,900))]),"
            + "PreviousSeasonTier(29,[RankEntrie1(\"SOLORANKED\"),RankEntrie(\"FLEXRANKED\",HighRankInfo(\"MASTER\",1,10))]),"
            + "PreviousSeasonTier(27,[RankEntrie1(\"SOLORANKED\"),RankEntrie1(\"FLEXRANKED\")])],"
            + "PreviousSeasonTier(33,[RankEntrie(\"SOLORANKED\",HighRankInfo(\"MASTER\",1,118))]))))"));

        Assert.Equal([new("S25", "EMERALD", 4, 48), new("S26", "MASTER", null, 118)], peaks!);
    }

    [Fact]
    public async Task Une_saison_au_numero_inconnu_est_ignoree() =>
        Assert.Empty((await LireAsync(Resultat(EnTete + "LolGetSummonerProfile(Data(Summoner([],PreviousSeasonTier(35,[RankEntrie(\"SOLORANKED\",HighRankInfo(\"GOLD\",1,5))]))))")))!);

    [Fact]
    public async Task Un_joueur_introuvable_arrive_en_200_et_donne_null() =>
        Assert.Null(await LireAsync("""{"jsonrpc":"2.0","id":1,"error":{"code":-32600,"message":"Summoner not found"}}"""));

    [Fact]
    public async Task Un_ordre_des_champs_different_est_refuse_plutot_que_mal_lu() =>
        await Assert.ThrowsAsync<FormatException>(() => LireAsync(Resultat(EnTete.Replace("tier,division,lp", "tier,lp,division") + "LolGetSummonerProfile(Data(Summoner([])))")));

    [Fact]
    public async Task Une_autre_erreur_ou_une_panne_leve_une_exception()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => LireAsync("""{"jsonrpc":"2.0","id":1,"error":{"code":-32603,"message":"Internal"}}"""));
        await Assert.ThrowsAsync<HttpRequestException>(() => LireAsync("", HttpStatusCode.BadGateway));
        await Assert.ThrowsAsync<FormatException>(() => LireAsync("""{"jsonrpc":"2.0","id":1,"result":{"content":[]}}"""));
    }

    [Fact]
    public async Task Le_riot_id_est_envoye_en_deux_morceaux()
    {
        var opgg = new FauxOpgg("""{"error":{"message":"Summoner not found"}}""");
        await new PeaksOpggService(new HttpClient(opgg), NullLogger<PeaksOpggService>.Instance).GetPeaksSoloQAsync("Un Joueur#1234");

        var arguments = JsonDocument.Parse(opgg.Demande!).RootElement.GetProperty("params").GetProperty("arguments");
        Assert.Equal(("Un Joueur", "1234", "EUW"), (arguments.GetProperty("game_name").GetString(), arguments.GetProperty("tag_line").GetString(), arguments.GetProperty("region").GetString()));
    }
}
