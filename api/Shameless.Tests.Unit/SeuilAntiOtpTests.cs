using Shameless.Application.Entities;

namespace Shameless.Tests.Unit;

/// <summary>Seuil anti-OTP (ADR 0033) : une Équipe ne bannit pas un même champion plus de N fois dans une Série.</summary>
public class SeuilAntiOtpTests
{
    // Tours de ban de l'ordre Tournament : 1, 3, 5, 14, 16 côté blue ; 2, 4, 6, 13, 15 côté red.

    /// <summary>Une Série de ce format dont chaque game précédente a vu l'Équipe A (blue) bannir Ahri au tour 1 et l'Équipe B (red) Zed au tour 2.</summary>
    private static DraftChampions DraftApres(int format, int gamesPrecedentes)
    {
        var series = new BestOfSeries { Format = format };
        for (var i = 1; i <= gamesPrecedentes; i++)
        {
            var precedente = new CustomGame { Id = i, Series = series, TeamASide = Sides.Blue, Status = GameStatuses.Completed };
            precedente.DraftChampions = new DraftChampions
            {
                GameId = i,
                Game = precedente,
                Actions = [new() { Numero = 1, ChampionId = "Ahri" }, new() { Numero = 2, ChampionId = "Zed" }]
            };
            series.Games.Add(precedente);
        }
        var game = new CustomGame { Id = gamesPrecedentes + 1, Series = series };
        series.Games.Add(game);
        return game.DraftChampions = new DraftChampions { GameId = game.Id, Game = game };
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    [InlineData(5, 3)]
    public void Le_champion_n_est_plus_bannissable_une_fois_le_seuil_atteint(int format, int seuil)
    {
        Assert.Empty(DraftApres(format, seuil - 1).ChampionsPlusBannissables(Equipes.A));
        Assert.Equal(["Ahri"], DraftApres(format, seuil).ChampionsPlusBannissables(Equipes.A));
    }

    [Fact]
    public void Le_compteur_est_par_equipe()
    {
        var draft = DraftApres(3, 2);

        Assert.Equal(["Ahri"], draft.ChampionsPlusBannissables(Equipes.A));
        Assert.Equal(["Zed"], draft.ChampionsPlusBannissables(Equipes.B));
    }

    [Fact]
    public void Le_compteur_suit_l_equipe_quand_elle_change_de_side()
    {
        var draft = DraftApres(3, 2);
        // L'Équipe A passe red en game 2 : son ban du tour 1 de game 2 revient à l'Équipe B.
        draft.Game.Series!.Games.Single(g => g.Id == 2).TeamASide = Sides.Red;

        Assert.Empty(draft.ChampionsPlusBannissables(Equipes.A));
        Assert.Empty(draft.ChampionsPlusBannissables(Equipes.B));
    }

    [Fact]
    public void Les_picks_ne_comptent_pas()
    {
        var draft = DraftApres(2, 0);
        var precedente = new CustomGame { Id = 0, Series = draft.Game.Series, TeamASide = Sides.Blue };
        precedente.DraftChampions = new DraftChampions { Game = precedente, Actions = [new() { Numero = 7, ChampionId = "Ahri" }] };
        draft.Game.Series!.Games.Add(precedente);

        Assert.Empty(draft.ChampionsPlusBannissables(Equipes.A));
    }
}
