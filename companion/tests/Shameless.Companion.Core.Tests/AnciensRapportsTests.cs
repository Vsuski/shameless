using System.Text.Json.Nodes;

namespace Shameless.Companion.Core.Tests;

public class AnciensRapportsTests : IDisposable
{
    private readonly string _dossier = Directory.CreateTempSubdirectory("anciens-rapports").FullName;
    private readonly ClientLolSimule _client = new();

    public void Dispose() => Directory.Delete(_dossier, recursive: true);

    [Fact]
    public async Task Un_ancien_rapport_recoit_les_riotid_de_l_historique_meme_s_il_repond_tard_et_garde_le_reste()
    {
        var chemin = Path.Combine(_dossier, "rapport-EUW1_100.json");
        await File.WriteAllTextAsync(chemin, """{"riotMatchId":"EUW1_100","donnees":{"mapId":11},"joueurs":[{"puuid":"p1","side":"blue","stats":{"kills":3}},{"puuid":"bot","side":"red"}]}""", TestContext.Current.CancellationToken);
        _client.Reponses["/lol-match-history/v1/games/100"] =
        [
            new(404, "{}"),
            new(200, """{"participantIdentities":[{"player":{"puuid":"p1","gameName":"Été","tagLine":"EUW"}},{"player":{"puuid":"bot","gameName":"","tagLine":""}}]}"""),
        ];

        await new AnciensRapports([_dossier], _client, new JournalEnMemoire(), (_, _) => Task.CompletedTask).CompleterAsync(TestContext.Current.CancellationToken);

        var rapport = JsonNode.Parse(await File.ReadAllTextAsync(chemin, TestContext.Current.CancellationToken))!;
        Assert.Equal("Été#EUW", (string?)rapport["joueurs"]![0]!["riotId"]);
        Assert.Null(rapport["joueurs"]![1]!["riotId"]);
        Assert.Equal(3, (int)rapport["joueurs"]![0]!["stats"]!["kills"]!);
        Assert.Equal(11, (int)rapport["donnees"]!["mapId"]!);
        Assert.Single(Directory.GetFiles(_dossier));
    }

    [Fact]
    public async Task Un_rapport_sans_replay_le_recoit_quand_le_client_l_a_encore()
    {
        var chemin = Path.Combine(_dossier, "rapport-EUW1_100.json");
        await File.WriteAllTextAsync(chemin, """{"riotMatchId":"EUW1_100","joueurs":[{"puuid":"p1","riotId":"Été#EUW"}]}""", TestContext.Current.CancellationToken);
        _client.Reponses["/lol-match-history/v1/game-timelines/100"] = [new(200, """{"frames":[{"timestamp":0}]}""")];
        _client.Reponses["/lol-match-history/v1/games/100"] =
            [new(200, """{"participantIdentities":[{"participantId":1,"player":{"puuid":"p1","accountId":7}}],"participants":[{"participantId":1,"teamId":100,"championId":64}]}""")];

        await new AnciensRapports([_dossier], _client, new JournalEnMemoire(), (_, _) => Task.CompletedTask).CompleterAsync(TestContext.Current.CancellationToken);

        var rapport = JsonNode.Parse(await File.ReadAllTextAsync(chemin, TestContext.Current.CancellationToken))!;
        Assert.Equal("Été#EUW", (string?)rapport["joueurs"]![0]!["riotId"]);
        Assert.Equal("""{"timeline":{"frames":[{"timestamp":0}]},"participantIdentities":[{"participantId":1,"player":{"puuid":"p1"}}],"participants":[{"participantId":1,"teamId":100,"championId":64}]}""",
            rapport["replay"]!.ToJsonString());
    }
}
