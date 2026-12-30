using Shameless.Application.Cost;

namespace Shameless.Application.Entities;

/// <summary>
/// Ce qu'une Game notée a fait gagner ou perdre au cost d'un Joueur (ADR 0035). Une Game sans note n'en a pas. Réécrit
/// quand une correction rejoue le cost du Joueur.
/// </summary>
public class GainDeCost
{
    public int PlayerId { get; set; }
    public int GameId { get; set; }

    /// <summary>Son rang parmi les Games notées du Joueur, à partir de 1 (n dans la formule).</summary>
    public int Numero { get; set; }

    /// <summary>La note de performance qui a servi. Une Game rejouée sans avoir été corrigée la garde.</summary>
    public int Note { get; set; }

    public decimal CostAvant { get; set; }
    public decimal CostApres { get; set; }

    /// <summary>Le gain de la formule, au centième, avant le bonus de série et les bornes du cost.</summary>
    public decimal GainSansBonus { get; set; }

    /// <summary>Le nombre de victoires, ou de défaites, d'affilée du Joueur, cette Game comprise.</summary>
    public int Serie { get; set; }

    /// <summary>Le bonus de série appliqué au gain : 1 sans bonus, puis 1,25 et 1,5.</summary>
    public decimal Multiplicateur { get; set; }

    /// <summary>Les points gagnés ou perdus, bonus compris.</summary>
    public decimal Gain => CostApres - CostAvant;

    public int? NumeroDePlacement => Numero <= ReglesDuCost.GamesDePlacement ? Numero : null;

    public Player Player { get; set; } = null!;
    public CustomGame Game { get; set; } = null!;
}
