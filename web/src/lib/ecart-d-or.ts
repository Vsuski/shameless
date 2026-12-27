import { type Lecteur, useInstant } from "@/lib/lecteur-de-replay";
import type { Replay } from "@/lib/replay";

export interface EcartDOr {
  t: number;
  /** Positif quand les bleus mènent. */
  v: number;
}

/** L'écart d'or entre les deux équipes, relevé par relevé. */
export function ecartsDOr({ joueurs, mesures }: Pick<Replay, "joueurs" | "mesures">): EcartDOr[] {
  const bleus = new Set(joueurs.filter((j) => j.side === "blue").map((j) => j.joueur));
  const sommes = new Map<number, number>();
  for (const m of mesures) sommes.set(m.t, (sommes.get(m.t) ?? 0) + (bleus.has(m.joueur) ? 1 : -1) * (m.or ?? 0));
  return [...sommes].map(([t, v]) => ({ t, v })).sort((a, b) => a.t - b.t);
}

/** L'écart au dernier relevé ; null avant le premier. */
export const useEcartDOr = (ecarts: EcartDOr[], lecteur: Lecteur) => useInstant(lecteur, ({ t }) => ecarts.findLast((e) => e.t <= t)?.v ?? null);
