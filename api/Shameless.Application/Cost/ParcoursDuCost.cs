using Shameless.Application.Entities;

namespace Shameless.Application.Cost;

/// <summary>Une Game terminée d'un Joueur : sa date de lancement, son résultat et sa note de performance (null sans stats).</summary>
public sealed record GameJouee(int Id, DateTime PlayedAt, bool Gagnee, int? Note)
{
    public DateOnly Mois => new(PlayedAt.Year, PlayedAt.Month, 1);
}

/// <summary>D'où vient le cost de départ d'un mois.</summary>
public enum SourceDuCostDeDepart
{
    /// <summary>Le cost final du dernier mois conservé dans l'historique.</summary>
    MoisPrecedent,

    /// <summary>Pas d'historique de cost : le Rang SoloQ, relevé par le Peak, sert d'indicateur initial (ADR 0035).</summary>
    RangSoloQ,

    /// <summary>Le cost fixé par un admin pour ce mois.</summary>
    FixeParAdmin
}

/// <summary>
/// Le cost d'un Joueur au fil de ses Games terminées (ADR 0035) : chaque Game notée le fait bouger, dans l'ordre
/// chronologique. Pur : l'historique est lu, jamais modifié.
/// </summary>
/// <param name="Cost">Le cost après la dernière Game.</param>
/// <param name="Gains">Un gain par Game notée, dans l'ordre.</param>
/// <param name="Mois">
/// Les mois de l'historique et ceux joués, dans l'ordre. Un mois repris de l'ancienne application en est absent : il garde
/// sa ligne.
/// </param>
public sealed record ParcoursDuCost(decimal Cost, IReadOnlyList<GainDeCost> Gains, IReadOnlyList<PlayerMonthlyCost> Mois)
{
    public bool EnPlacement => Gains.Count < ReglesDuCost.GamesDePlacement;

    /// <param name="costInitial">Le cost du Joueur avant toute Game.</param>
    /// <param name="historique">Ses mois enregistrés : seuls les costs fixés par un admin et les mois repris y sont lus.</param>
    /// <param name="games">Toutes ses Games terminées, dans n'importe quel ordre.</param>
    public static ParcoursDuCost Rejouer(
        int playerId, decimal costInitial, IReadOnlyCollection<PlayerMonthlyCost> historique, IEnumerable<GameJouee> games)
    {
        var parMois = games.OrderBy(g => g.PlayedAt).ThenBy(g => g.Id).ToLookup(g => g.Mois);
        var lignes = historique.ToDictionary(m => DateOnly.FromDateTime(m.Month));
        var cost = ReglesDuCost.Borner(costInitial);
        var gains = new List<GainDeCost>();
        var mois = new List<PlayerMonthlyCost>();
        var (serie, serieGagnee) = (0, false);
        var source = SourceDuCostDeDepart.RangSoloQ;

        foreach (var m in lignes.Keys.Concat(parMois.Select(g => g.Key)).Distinct().Order())
        {
            var ligne = lignes.GetValueOrDefault(m);
            var jouees = parMois[m].ToList();
            // Repris de l'ancienne application, sans Game à rejouer : on repart de son cost final.
            if (ligne is { CostDeDepart: null } && jouees.All(g => g.Note is null))
            {
                cost = ReglesDuCost.Borner(ligne.FinalCost);
                source = SourceDuCostDeDepart.MoisPrecedent;
                continue;
            }
            if (ligne is { SourceDuCostDeDepart: SourceDuCostDeDepart.FixeParAdmin, CostDeDepart: { } fixe })
            {
                cost = ReglesDuCost.Borner(fixe);
                source = SourceDuCostDeDepart.FixeParAdmin;
            }

            var depart = cost;
            foreach (var game in jouees)
            {
                if (game.Note is not { } note) continue;
                serie = serie > 0 && serieGagnee == game.Gagnee ? serie + 1 : 1;
                serieGagnee = game.Gagnee;
                var gain = GainDe(playerId, game.Id, gains.Count + 1, cost, note, game.Gagnee, serie);
                gains.Add(gain);
                cost = gain.CostApres;
            }

            mois.Add(new PlayerMonthlyCost
            {
                PlayerId = playerId,
                Month = m.ToDateTime(TimeOnly.MinValue),
                CostDeDepart = depart,
                SourceDuCostDeDepart = source,
                FinalCost = cost,
                GamesPlayed = jouees.Count,
                Wins = jouees.Count(g => g.Gagnee),
                NoteMoyenne = jouees.Average(g => (decimal?)g.Note) is { } moyenne
                    ? Math.Round(moyenne, 1, MidpointRounding.AwayFromZero)
                    : null
            });
            source = SourceDuCostDeDepart.MoisPrecedent;
        }
        return new ParcoursDuCost(cost, gains, mois);
    }

    private static GainDeCost GainDe(int playerId, int gameId, int numero, decimal costAvant, int note, bool gagnee, int serie)
    {
        var brut = ReglesDuCost.Gain(numero, costAvant, note, gagnee);
        var multiplicateur = ReglesDuCost.Multiplicateur(serie, gagnee, brut);
        return new GainDeCost
        {
            PlayerId = playerId,
            GameId = gameId,
            Numero = numero,
            Note = note,
            CostAvant = costAvant,
            GainSansBonus = Math.Round(brut, 2, MidpointRounding.AwayFromZero),
            Serie = serie,
            Multiplicateur = multiplicateur,
            CostApres = ReglesDuCost.Borner(costAvant + brut * multiplicateur)
        };
    }
}
