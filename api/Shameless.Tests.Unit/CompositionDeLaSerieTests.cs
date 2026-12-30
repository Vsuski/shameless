using Shameless.Application.Entities;

namespace Shameless.Tests.Unit;

public class CompositionDeLaSerieTests
{
    [Fact]
    public void Les_joueurs_d_une_equipe_gardent_l_ordre_de_sa_composition_quel_que_soit_celui_de_la_base()
    {
        var serie = new BestOfSeries
        {
            Players =
            [
                new SeriesPlayer { Id = 3, PlayerId = 30, Equipe = Equipes.A },
                new SeriesPlayer { Id = 2, PlayerId = 20, Equipe = Equipes.B },
                new SeriesPlayer { Id = 1, PlayerId = 10, Equipe = Equipes.A }
            ]
        };

        Assert.Equal([10, 30], serie.PlayersOf(Equipes.A).Select(p => p.PlayerId));
    }
}
