using System.Net;
using System.Net.Http.Json;
using Shameless.Tests.Integration.Infrastructure;

namespace Shameless.Tests.Integration;

/// <summary>Une Soirée n'a qu'une Série en cours à la fois : la suivante se crée une fois celle-ci terminée.</summary>
public class UneSerieALaFoisTests(ApiFactory factory) : IntegrationTest(factory)
{
    [Fact]
    public async Task Une_deuxieme_serie_est_refusee_tant_que_la_premiere_est_en_cours_puis_acceptee_une_fois_arretee()
    {
        var client = Factory.CreateSignedInClient();
        var serie = await CreateSerieAsync(client, format: 3);
        var nouvelle = new { teamA = serie.TeamA, teamB = serie.TeamB, format = 3 };

        await AssertRefusAsync(await client.PostAsJsonAsync("/series", nouvelle, Ct), HttpStatusCode.Conflict, "déjà en cours");

        await ReadJsonAsync(await client.PostAsync($"/series/{serie.SeriesId}/stop", null, Ct));
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/series", nouvelle, Ct)).StatusCode);
    }
}
