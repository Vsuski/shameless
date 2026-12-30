/** Tiers de cost du plus haut au plus bas (CONTEXT.md : cost de 1 à 6, tiers D à SS). */
export const COST_TIERS = ["SS", "S", "A", "B", "C", "D"] as const;

export type CostTier = (typeof COST_TIERS)[number];

/** Un cost au dixième, comme il s'affiche partout ; l'API le donne au centième. Passe par des entiers : 1.45 donne 1.5. */
export const auDixieme = (cost: number) => Math.round(Math.round(cost * 100) / 10) / 10;

/** Un cost en points (« 2.5 pts »). */
export const points = (cost: number) => `${auDixieme(cost)} pts`;

/** Le tier du cost affiché, comme ReglesDuCost.TierDuCost : 2,45 s'affiche 2,5, donc B ; sans cost, le Joueur est en D. */
export function costTier(cost: number): CostTier {
  const rounded = Math.min(6, Math.max(1, Math.round(auDixieme(cost))));
  return COST_TIERS[6 - rounded]!;
}

/** Les tiers non vides, du SS au D ; dans un tier, le plus gros cost d'abord. */
export function groupByCostTier<P extends { prenom: string; currentCost: number }>(players: P[]) {
  const sorted = [...players].sort(
    (a, b) => b.currentCost - a.currentCost || a.prenom.localeCompare(b.prenom, "fr"),
  );
  return COST_TIERS.map((tier) => ({ tier, players: sorted.filter((p) => costTier(p.currentCost) === tier) })).filter(
    (group) => group.players.length > 0,
  );
}

/** Un cost à une décimale, à la française (« 4,5 »). */
export const costText = (cost: number) => auDixieme(cost).toFixed(1).replace(".", ",");

/**
 * L'évolution du cost depuis le mois précédent, prête à afficher ; null quand l'API ne la connaît
 * pas (aucun mois précédent). Le sens ne dépend que de la valeur arrondie au dixième.
 */
export function evolutionDuCost(evolution: number | null) {
  if (evolution === null) return null;
  const arrondie = Math.round(evolution * 10) / 10;
  const sens = arrondie > 0 ? "hausse" : arrondie < 0 ? "baisse" : "stable";
  const valeur = costText(Math.abs(arrondie));
  const signe = sens === "hausse" ? "▲" : sens === "baisse" ? "▼" : "=";
  const dit = sens === "hausse" ? `+${valeur}` : sens === "baisse" ? `-${valeur}` : "stable";
  return { sens, texte: `${signe} ${valeur}`, label: `Évolution du cost : ${dit}` } as const;
}

/** Un gain signé, au centième : une fois le cost stable, une game ne vaut que quelques centièmes (« +0,23 pt »). */
export function gainText(gain: number): string {
  const valeur = Math.abs(gain).toFixed(2).replace(".", ",");
  return gain === 0 ? "0 pt" : `${gain > 0 ? "+" : "−"}${valeur} pt`;
}

export const sensDuGain = (gain: number) => (gain > 0 ? "hausse" : gain < 0 ? "baisse" : "stable");

/** Le changement de tier dû à une game ; null si elle laisse le Joueur dans le même. */
export function changementDeTier({ costAvant, costApres }: { costAvant: number; costApres: number }) {
  const [avant, apres] = [costTier(costAvant), costTier(costApres)];
  return avant === apres ? null : { avant, apres, monte: costApres > costAvant };
}

/** Le bonus de série appliqué à un gain (« ×1,25 ») ; null sans bonus. */
export const bonusText = ({ multiplicateur }: { multiplicateur: number }) =>
  multiplicateur > 1 ? `×${String(multiplicateur).replace(".", ",")}` : null;

/** La série d'une game (« 3 victoires d'affilée »). */
export const serieText = (serie: number, victoire: boolean) => `${serie} ${victoire ? "victoires" : "défaites"} d'affilée`;
