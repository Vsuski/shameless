import { useEffect, useState } from "react";
import type { Lecteur } from "@/lib/lecteur-de-replay";
import { type Action, APRES, AVANT } from "@/lib/regie";

/** Une image avance d'au plus quatre secondes de jeu : plus loin que ça, on a cherché ailleurs. */
const SAUT = 5000;
/** Juste après le début d'un moment, « précédent » remonte à celui d'avant. */
const DEBUT = 8000;

/** Aller d'un moment clé à l'autre, revoir le dernier, ou le passer en boucle. */
export function useMoments(cles: Action[], choisir: (a: Action) => void, lecteur: Lecteur) {
  const [boucle, setBoucle] = useState<Action | null>(null);
  useEffect(() => {
    if (!boucle) return;
    const debut = Math.max(0, boucle.de - AVANT);
    // Un cran avant la fin de la game, où le lecteur s'arrête.
    const fin = Math.min(boucle.a + APRES, lecteur.dureeMs - 1);
    return lecteur.abonner(() => {
      if (lecteur.t < debut || lecteur.t > fin + SAUT) return setBoucle(null);
      if (lecteur.t < fin) return;
      lecteur.aller(debut);
      lecteur.lire();
    });
  }, [boucle, lecteur]);

  const dernier = () => cles.findLast((m) => m.de - AVANT <= lecteur.t) ?? cles[0];
  const aller = (m: Action | undefined) => m && choisir(m);
  return {
    boucle,
    suivant: () => aller(cles.find((m) => m.de - AVANT > lecteur.t + 500)),
    precedent() {
      const m = cles.findLast((x) => x.de - AVANT < lecteur.t - DEBUT);
      if (m) choisir(m);
      else lecteur.aller(0);
    },
    revoir: () => aller(dernier()),
    boucler() {
      const m = boucle ? undefined : dernier();
      setBoucle(m ?? null);
      if (!m) return;
      if (lecteur.t > m.a + APRES || lecteur.t < m.de - AVANT) choisir(m);
      lecteur.lire();
    },
  };
}
export type Moments = ReturnType<typeof useMoments>;
