import { HistoryIcon, MaximizeIcon, MinimizeIcon, MinusIcon, PauseIcon, PlayIcon, PlusIcon, RepeatIcon, RotateCcwIcon, RotateCwIcon, SkipBackIcon, SkipForwardIcon, VideoIcon, XIcon } from "lucide-react";
import type { ReactNode } from "react";
import { PhotoDeChampion } from "@/components/replay/evenement";
import type { Scene3D } from "@/components/replay/scene-3d";
import { heure, type Lecteur, useInstant, VITESSES } from "@/lib/lecteur-de-replay";
import type { JoueurDeReplay } from "@/lib/replay";
import type { Moments } from "@/lib/use-moments";
import { cn } from "@/lib/utils";

/** Un bouton d'icône, avec son nom et sa touche au survol. */
export function Outil({ nom, touche, onClick, children, className, droite, actif, disabled }: {
  nom: string;
  touche?: string;
  onClick: () => void;
  children: ReactNode;
  className?: string;
  /** Au bord droit, la bulle part vers la gauche. */
  droite?: boolean;
  /** Pour un réglage : allumé ou éteint. */
  actif?: boolean;
  disabled?: boolean;
}) {
  return (
    <button type="button" aria-label={nom} aria-pressed={actif} disabled={disabled} onClick={onClick} className={cn("group/outil relative flex size-10 shrink-0 items-center justify-center rounded-lg text-zinc-300 transition-colors hover:bg-white/12 hover:text-white disabled:pointer-events-none disabled:opacity-35 [&_svg]:size-4.5", actif && "bg-white text-black hover:bg-zinc-200 hover:text-black", className)}>
      {children}
      <span aria-hidden className={cn("pointer-events-none absolute bottom-full z-50 mb-2 rounded-md bg-white px-2 py-1 text-xs font-semibold whitespace-nowrap text-black opacity-0 transition-opacity group-hover/outil:opacity-100 group-focus-visible/outil:opacity-100", droite ? "right-0" : "left-1/2 -translate-x-1/2")}>
        {nom}
        {touche && <kbd className="ml-1.5 rounded bg-black/12 px-1 font-sans">{touche}</kbd>}
      </span>
    </button>
  );
}

export const Trait = () => <span aria-hidden className="mx-1.5 h-5 w-px bg-white/15 max-sm:hidden" />;

/** Reculer ou avancer de dix secondes de jeu. */
function Saut({ lecteur, s }: { lecteur: Lecteur; s: 10 | -10 }) {
  return (
    <Outil nom={s < 0 ? "Reculer de 10 s" : "Avancer de 10 s"} touche={s < 0 ? "←" : "→"} onClick={() => lecteur.aller(lecteur.t + s * 1000)} className="[&_svg]:size-7">
      {s < 0 ? <RotateCcwIcon strokeWidth={1.6} /> : <RotateCwIcon strokeWidth={1.6} />}
      <span aria-hidden className="absolute inset-0 flex items-center justify-center pt-0.5 text-[9px] font-bold">10</span>
    </Outil>
  );
}

/** Lire, sauter de dix secondes, passer d'un moment à l'autre. */
export function Transport({ lecteur, moments, sansMoment }: { lecteur: Lecteur; moments: Moments; sansMoment: boolean }) {
  const enLecture = useInstant(lecteur, (l) => l.enLecture);
  return (
    <div className="flex items-center justify-center gap-1 max-sm:order-first max-sm:w-full">
      <span className="w-14 text-right text-sm font-semibold tabular-nums">{useInstant(lecteur, (l) => heure(l.t))}</span>
      <Outil nom="Moment précédent" touche="P" disabled={sansMoment} onClick={moments.precedent}><SkipBackIcon className="fill-current" /></Outil>
      <Saut lecteur={lecteur} s={-10} />
      <button type="button" aria-label={enLecture ? "Pause" : "Lecture"} title={`${enLecture ? "Pause" : "Lecture"} (Espace)`} onClick={() => (enLecture ? lecteur.arreter() : lecteur.lire())} className="mx-2 flex h-11 w-16 shrink-0 -skew-x-[7deg] items-center justify-center bg-white text-black transition-transform hover:scale-105 active:scale-95">
        <span className="skew-x-[7deg] [&_svg]:size-5.5 [&_svg]:fill-current">{enLecture ? <PauseIcon strokeWidth={0} /> : <PlayIcon strokeWidth={0} />}</span>
      </button>
      <Saut lecteur={lecteur} s={10} />
      <Outil nom="Moment suivant" touche="N" disabled={sansMoment} onClick={moments.suivant}><SkipForwardIcon className="fill-current" /></Outil>
      <span className="w-14 text-sm text-doux tabular-nums">{heure(lecteur.dureeMs)}</span>
    </div>
  );
}

/** Le rythme de la régie, ou une vitesse fixe. */
export function Vitesse({ lecteur, rythme, setRythme }: { lecteur: Lecteur; rythme: boolean; setRythme: (v: boolean) => void }) {
  const vitesse = useInstant(lecteur, (l) => l.vitesse);
  const choix = (nom: string, actif: boolean, aide: string, choisir: () => void) => (
    <button key={nom} type="button" aria-pressed={actif} title={aide} onClick={choisir} className={cn("h-10 border-b-2 px-1.5 text-sm font-semibold tabular-nums transition-colors", actif ? "border-white text-white" : "border-transparent text-doux hover:text-white")}>
      {nom}
    </button>
  );
  return (
    <div role="group" aria-label="Vitesse" className="flex">
      {choix("Auto", rythme, "Ralentit pendant l'action, accélère entre deux", () => setRythme(true))}
      {VITESSES.map((v) =>
        choix(`×${v}`, !rythme && vitesse === v, `Vitesse ×${v}`, () => {
          setRythme(false);
          lecteur.changerVitesse(v);
        }),
      )}
    </div>
  );
}

/** Revoir le dernier moment, une fois ou en boucle. */
export function Relecture({ moments: { boucle, boucler, revoir }, sansMoment }: { moments: Moments; sansMoment: boolean }) {
  return (
    <>
      <Outil nom="Revoir le moment" touche="R" disabled={sansMoment} onClick={revoir}><HistoryIcon /></Outil>
      <Outil nom={boucle ? `Arrêter la boucle : ${boucle.titre}` : "Moment en boucle"} touche="B" disabled={sansMoment} actif={!!boucle} onClick={boucler}><RepeatIcon /></Outil>
    </>
  );
}

export function BoutonPleinEcran({ plein, onBasculer }: { plein: boolean; onBasculer: () => void }) {
  return <Outil nom={plein ? "Quitter le plein écran" : "Plein écran"} touche="F" droite onClick={onBasculer}>{plein ? <MinimizeIcon /> : <MaximizeIcon />}</Outil>;
}

/** Tourner et zoomer ; rien sur la carte à plat, qui n'a pas de caméra. */
export function Camera({ scene, className }: { scene: Scene3D | null; className?: string }) {
  if (!scene) return null;
  return (
    <div role="group" aria-label="Caméra" className={cn("flex items-center", className)}>
      <Outil nom="Tourner à gauche" onClick={() => scene.tourner(-0.5)}><RotateCwIcon /></Outil>
      <Outil nom="Tourner à droite" onClick={() => scene.tourner(0.5)}><RotateCcwIcon /></Outil>
      <Outil nom="Dézoomer" onClick={() => scene.zoomer(1.35)}><MinusIcon /></Outil>
      <Outil nom="Zoomer" droite onClick={() => scene.zoomer(1 / 1.35)}><PlusIcon /></Outil>
    </div>
  );
}

/** Dit qui la caméra suit, ou propose de la rendre à l'action quand on l'a bougée soi-même. */
export function SuivreLAction({ suivi, enMain, onReprendre, onLacher, className }: { suivi?: JoueurDeReplay; enMain: boolean; onReprendre: () => void; onLacher: () => void; className?: string }) {
  if (enMain)
    return (
      <button type="button" onClick={onReprendre} className={cn("surgit flex min-h-10 items-center gap-2 rounded-lg bg-white px-4 text-sm font-semibold whitespace-nowrap text-black hover:bg-zinc-200", className)}>
        <VideoIcon className="size-4" />
        {suivi ? `Suivre ${suivi.prenom}` : "Suivre l'action"}
      </button>
    );
  if (!suivi) return null;
  return (
    <button type="button" onClick={onLacher} aria-label={`Ne plus suivre ${suivi.prenom}`} className={cn("surgit flex min-h-10 items-center gap-2 rounded-lg bg-black/85 pr-3 pl-1.5 text-sm font-semibold whitespace-nowrap ring-1 ring-white/25 hover:bg-plan2", className)}>
      <PhotoDeChampion joueur={suivi} className="size-7 rounded" />
      Caméra sur {suivi.prenom}
      <XIcon className="size-4 text-doux" />
    </button>
  );
}

const TOUCHES = [
  ["Espace", "Lecture ou pause"],
  ["← →", "Reculer ou avancer de 10 s"],
  ["P N", "Moment précédent ou suivant"],
  ["R", "Revoir le moment"],
  ["B", "Passer le moment en boucle"],
  ["F", "Plein écran"],
  ["Échap", "Quitter le plein écran"],
] as const;

export function Raccourcis() {
  return (
    <dl aria-label="Raccourcis clavier" className="surgit absolute right-3 bottom-full z-50 mb-3 grid w-80 grid-cols-[auto_1fr] items-center gap-x-4 gap-y-2.5 rounded-xl bg-plan2 p-4 text-sm shadow-[0_12px_40px_#000]">
      {TOUCHES.map(([touches, nom]) => (
        <div key={touches} className="contents">
          <dt className="flex gap-1">
            {touches.split(" ").map((x) => <kbd key={x} className="min-w-7 rounded-md bg-white px-1.5 py-0.5 text-center font-sans text-xs font-semibold text-black">{x}</kbd>)}
          </dt>
          <dd>{nom}</dd>
        </div>
      ))}
    </dl>
  );
}
