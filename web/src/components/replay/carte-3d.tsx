import { type ReactNode, useEffect, useLayoutEffect, useRef } from "react";
import type { ReglagesVifs } from "@/components/replay/faille-3d";
import { creerScene, type Scene3D, type Vue } from "@/components/replay/scene-3d";
import { type Lecteur, usePistes } from "@/lib/lecteur-de-replay";
import type { Regie } from "@/lib/regie";
import type { Replay } from "@/lib/replay";
import type { Saut } from "@/lib/sauts";
import { cn } from "@/lib/utils";

/** Où la caméra devrait être à l'instant t ; null pour la vue de départ. Quand `coupe` change, elle y saute au lieu de voyager. */
export type Conduite = (t: number, depart: Vue) => (Partial<Vue> & { coupe?: number }) | null;

export interface PropsDeCarte3D {
  replay: Replay;
  lecteur: Lecteur;
  repere?: number | null;
  /** La caméra suit cette conduite tant que personne ne la prend en main. */
  conduite?: Conduite;
  /** La scène une fois construite, pour en commander la caméra ; null tant qu'elle ne l'est pas. */
  scene: Scene3D | null;
  surScene: (scene: Scene3D | null) => void;
  /** Quelqu'un a pris la caméra en main : elle ne suit plus sa conduite. */
  enMain: boolean;
  surPriseEnMain: () => void;
  /** Ce qui se règle sans reconstruire la carte. */
  reglages?: ReglagesVifs;
  regie?: (t: number) => Regie;
  /** Les sauts à animer. Un nouveau tableau reconstruit la scène. */
  sauts: Saut[][];
  onEchec: () => void;
  className?: string;
  children?: ReactNode;
}

/** La Faille en 3D. Les couches passées en enfants se posent dessus. */
export default function Carte3D({ replay, lecteur, repere = null, conduite, scene, surScene, enMain, surPriseEnMain, reglages, regie, sauts, onEchec, className, children }: PropsDeCarte3D) {
  const boite = useRef<HTMLDivElement>(null);
  const pistes = usePistes(replay);

  // Ces fonctions changent à chaque rendu, la scène ne doit pas être reconstruite pour autant.
  const surEchec = useRef(onEchec);
  const regieVive = useRef(regie);
  const surPrise = useRef(surPriseEnMain);
  useLayoutEffect(() => {
    surEchec.current = onEchec;
    regieVive.current = regie;
    surPrise.current = surPriseEnMain;
  });

  useEffect(() => {
    let annule = false;
    let creee: Scene3D | undefined;
    creerScene({
      conteneur: boite.current!,
      replay,
      pistes,
      lecteur,
      regie: (t) => regieVive.current?.(t) ?? { principale: null, autres: [] },
      sauts,
      surPriseEnMain: () => surPrise.current(),
      surPerte: () => surEchec.current(),
      annule: () => annule,
    }).then(
      (s) => {
        if (!s) return;
        if (annule) return s.detruire();
        creee = s;
        surScene(s);
      },
      () => !annule && surEchec.current(),
    );
    return () => {
      annule = true;
      creee?.detruire();
      surScene(null);
    };
  }, [replay, pistes, lecteur, sauts, surScene]);

  useEffect(() => scene?.reperer(repere), [scene, repere]);
  useEffect(() => void (reglages && scene?.regler(reglages)), [scene, reglages]);

  useEffect(() => {
    if (!scene || !conduite || enMain) return;
    let coupe: number | undefined;
    const suivre = () => {
      const { coupe: nouvelle, ...vue } = conduite(lecteur.t, scene.depart) ?? {};
      scene.viser(vue, nouvelle !== coupe);
      coupe = nouvelle;
    };
    suivre();
    return lecteur.abonner(suivre);
  }, [scene, conduite, enMain, lecteur]);

  return (
    <div ref={boite} role="group" aria-label="La carte de la game en relief, avec la place estimée des dix joueurs" className={cn("scene relative overflow-hidden bg-fond", className)}>
      {!scene && <p role="status" className="absolute inset-0 flex items-center justify-center text-doux">Construction de la carte…</p>}
      {children}
    </div>
  );
}
