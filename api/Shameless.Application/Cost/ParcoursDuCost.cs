using Shameless.Application.Entities;

namespace Shameless.Application.Cost;

/// <summary>Une Game terminée d'un Joueur, à sa date de lancement.</summary>
public sealed record GameJouee(int Id, DateTime PlayedAt, GameDuMois Resultat)
{
    public DateOnly Mois => new(PlayedAt.Year, PlayedAt.Month, 1);
}

/// <summary>L'effet d'une Game sur le cost du Joueur.</summary>
/// <param name="Variation">Les points gagnés ou perdus quand elle s'est terminée.</param>
/// <param name="NumeroDePlacement">Son rang parmi les Games de placement (à partir de 1), null hors placement.</param>
public sealed record EffetSurLeCost(decimal Variation, int? NumeroDePlacement);

/// <summary>
/// Le cost d'un Joueur au fil de ses Games terminées (ADR 0034) : le placement sur ses cinq premières, puis la règle
/// mensuelle. Sans accès à la base : l'historique est lu, jamais modifié.
/// </summary>
public sealed class ParcoursDuCost
{
    private readonly IReadOnlyCollection<PlayerMonthlyCost> _historique;
    private readonly decimal _costInitial;
    private readonly bool _sansPlacement;
    private readonly List<GameJouee> _games;

    /// <param name="historique">Les mois enregistrés du Joueur.</param>
    /// <param name="costInitial">Son cost de départ sans historique.</param>
    /// <param name="games">Ses Games terminées ; celles du mois calculé suffisent avec <paramref name="sansPlacement"/>.</param>
    /// <param name="sansPlacement">Vrai si le placement ne concerne aucun des mois calculés.</param>
    public ParcoursDuCost(
        IReadOnlyCollection<PlayerMonthlyCost> historique, decimal costInitial, IEnumerable<GameJouee> games, bool sansPlacement)
    {
        _historique = historique;
        _costInitial = costInitial;
        _sansPlacement = sansPlacement;
        _games = games.OrderBy(g => g.PlayedAt).ThenBy(g => g.Id).ToList();
    }

    public bool EnPlacement => !_sansPlacement && !PlacementDe(_games).Fini;

    /// <summary>Le cost du mois, avec toutes ses Games.</summary>
    public CostMensuel DuMois(DateOnly mois) => Calculer(mois, _games.Where(g => g.Mois <= mois).ToList());

    /// <summary>
    /// L'effet de chaque Game sur le cost, par id. Une Game d'un mois sans cost calculé (repris de l'ancienne application)
    /// est absente.
    /// </summary>
    public IReadOnlyDictionary<int, EffetSurLeCost> EffetsParGame()
    {
        var effets = new Dictionary<int, EffetSurLeCost>();
        var gamesDePlacement = _sansPlacement ? 0 : PlacementDe(_games).Nombre;
        foreach (var mois in _games.Select(g => g.Mois).Distinct())
        {
            if (!_historique.Any(m => MoisDe(m) == mois && m.CostDeDepart is not null)) continue;

            var jouees = _games.Where(g => g.Mois < mois).ToList();
            var avant = Calculer(mois, jouees).Cost;
            foreach (var game in _games.Where(g => g.Mois == mois))
            {
                jouees.Add(game);
                var apres = Calculer(mois, jouees).Cost;
                // jouees contient toutes les Games jusqu'à celle-ci : son compte est le rang de la Game.
                effets[game.Id] = new EffetSurLeCost(apres - avant, jouees.Count <= gamesDePlacement ? jouees.Count : null);
                avant = apres;
            }
        }
        return effets;
    }

    /// <summary>Les Games du placement : les premières, jusqu'à en avoir cinq dont une notée.</summary>
    private static (int Nombre, bool Fini) PlacementDe(IReadOnlyList<GameJouee> games)
    {
        var premiereNotee = games.TakeWhile(g => g.Resultat.Note is null).Count() + 1;
        var fin = Math.Max(ReglesDuCost.GamesDePlacement, premiereNotee);
        return games.Count >= fin ? (fin, true) : (games.Count, false);
    }

    private CostMensuel Calculer(DateOnly mois, IReadOnlyList<GameJouee> jouees)
    {
        var duMois = Resultats(jouees.Where(g => g.Mois == mois));
        if (_sansPlacement) return CostMensuel.Calculer(Depart(mois, _costInitial), duMois);

        var (nombre, fini) = PlacementDe(jouees);
        var (costDeBase, depuis) = Base(mois);
        var placement = jouees.Take(nombre).Where(g => g.Mois >= depuis).ToList();
        var avant = Resultats(placement.Where(g => g.Mois < mois));
        var depart = Depart(mois, ReglesDuCost.Borner(costDeBase + Variation.DuPlacement(avant).Total));

        return fini && jouees[nombre - 1].Mois < mois
            ? CostMensuel.Calculer(depart, duMois)
            : CostMensuel.CalculerEnPlacement(depart, costDeBase, avant,
                Resultats(placement.Where(g => g.Mois == mois)),
                Resultats(jouees.Skip(nombre).Where(g => g.Mois == mois)));
    }

    /// <summary>
    /// D'où part le placement vu de ce mois, et le premier mois dont les Games comptent : le dernier cost fixé par un
    /// admin (il juge déjà les mois d'avant), le cost final repris de l'ancienne application, sinon le cost initial.
    /// </summary>
    private (decimal Cost, DateOnly Depuis) Base(DateOnly mois)
    {
        var ancre = _historique
            .Where(m => (EstFixe(m) && MoisDe(m) <= mois) || (m.CostDeDepart is null && MoisDe(m) < mois))
            .MaxBy(m => m.Month);
        return ancre switch
        {
            null => (_costInitial, DateOnly.MinValue),
            { CostDeDepart: { } fixe } => (fixe, MoisDe(ancre)),
            _ => (ancre.FinalCost, MoisDe(ancre).AddMonths(1)),
        };
    }

    /// <summary>
    /// Le cost au début du mois : celui fixé par un admin pour ce mois ; sinon le cost final du dernier mois enregistré
    /// avant celui-ci ; sinon le cost sans historique.
    /// </summary>
    private CostDeDepart Depart(DateOnly mois, decimal sansHistorique)
    {
        if (_historique.FirstOrDefault(m => MoisDe(m) == mois && EstFixe(m)) is { } duMois)
            return CostDeDepart.FixeParAdmin(duMois.CostDeDepart!.Value);

        return _historique.Where(m => MoisDe(m) < mois).MaxBy(m => m.Month) is { } precedent
            ? CostDeDepart.DuMoisPrecedent(precedent.FinalCost)
            : CostDeDepart.SansHistorique(sansHistorique);
    }

    private static List<GameDuMois> Resultats(IEnumerable<GameJouee> games) => games.Select(g => g.Resultat).ToList();

    private static bool EstFixe(PlayerMonthlyCost m) => m is { SourceDuCostDeDepart: SourceDuCostDeDepart.FixeParAdmin, CostDeDepart: not null };

    private static DateOnly MoisDe(PlayerMonthlyCost m) => DateOnly.FromDateTime(m.Month);
}
