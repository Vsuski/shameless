import { ChartGanttIcon, PinIcon } from "lucide-react";
import { useEffect, useLayoutEffect, useMemo, useRef, useState } from "react";
import { Ailleurs } from "@/components/replay/ailleurs";
import { Annonces, Entree, FilDesKills, SautProbable } from "@/components/replay/annonces";
import { CarteEnRelief } from "@/components/replay/carte-en-relief";
import { BoutonPleinEcran, Camera, Outil, Raccourcis, Relecture, SuivreLAction, Trait, Transport, Vitesse } from "@/components/replay/commandes";
import { Compteur, EquipeVive } from "@/components/replay/equipe-vive";
import { texteDuCote } from "@/components/replay/issue-de-moment";
import { MenuAffichage } from "@/components/replay/menu-affichage";
import { ObjectifsDeCamp } from "@/components/replay/objectifs-de-camp";
import "@/components/replay/replay.css";
import type { Scene3D } from "@/components/replay/scene-3d";
import { LigneDeTemps, TableDeMontage } from "@/components/replay/table-de-montage";
import { useAffichage } from "@/lib/affichage-du-replay";
import { type EcartDOr, ecartsDOr, useEcartDOr } from "@/lib/ecart-d-or";
import { millierLabel } from "@/lib/game";
import { heure, type Lecteur, useInstant, useLecteur } from "@/lib/lecteur-de-replay";
import { type Cote, killsDuCote, type Moment, type Replay } from "@/lib/replay";
import { BATIMENTS, chutes, etatDuBatiment } from "@/lib/replay-effets";
import { sautsDuReplay } from "@/lib/sauts";
import { type Cadre, useConduite } from "@/lib/use-conduite";
import { useLargeur } from "@/lib/use-largeur";
import { useMoments } from "@/lib/use-moments";
import { usePleinEcran } from "@/lib/use-plein-ecran";
import { useRegie, useRythme } from "@/lib/use-regie";
import { useReveil } from "@/lib/use-reveil";
import { cn } from "@/lib/utils";

const CADRE: Cadre = { distance: 0.42, elevation: 0.74, balayage: 0.7, audela: 0 };
/** Quand les panneaux recouvrent le bas de l'image, l'action remonte au-dessus d'eux. */
const CADRE_REMONTE: Cadre = { ...CADRE, audela: -0.08 };
const repliDe = (moment: Moment | null) => (moment?.centre ? { centre: moment.centre, zoom: 1.6 } : undefined);
const LANES = ["haut", "milieu", "bas"];

/** Les inhibiteurs à terre. Leur retour n'est pas dans la timeline : cinq minutes, c'est une estimation. */
function InhibiteursATerre({ replay, lecteur, className }: { replay: Replay; lecteur: Lecteur; className: string }) {
  const tombes = useMemo(() => {
    const instants = chutes(replay.evenements);
    return BATIMENTS.flatMap((b, i) => (b.type === "inhibiteur" ? [{ b, tombeA: instants[i]! }] : [])).map((x, i) => ({ ...x, lane: LANES[i % 3]! }));
  }, [replay]);
  const restes = useInstant(lecteur, ({ t }) =>
    tombes.map(({ b, tombeA }) => {
      const { debout, depuis } = etatDuBatiment(b, tombeA, t);
      return debout ? 0 : Math.ceil((300_000 - depuis!) / 60_000);
    }).join(),
  ).split(",");
  if (restes.every((r) => r === "0")) return null;
  return (
    <p className={cn("pointer-events-none absolute z-10 flex max-w-[45%] flex-wrap gap-x-2 text-xs text-doux [text-shadow:0_0_6px_#000,0_0_2px_#000] sm:text-sm", className)}>
      Retour estimé des inhibiteurs :
      {tombes.map(({ b, lane }, i) => (restes[i] === "0" ? null : <span key={i}><span className={texteDuCote(b.side)}>{lane}</span> {restes[i]} min</span>))}
    </p>
  );
}

function Kills({ replay, lecteur, side, className }: { replay: Replay; lecteur: Lecteur; side: Cote; className?: string }) {
  return <Compteur valeur={useInstant(lecteur, ({ t }) => killsDuCote(replay.evenements, side, t))} className={cn(texteDuCote(side), className)} />;
}

/** Qui mène à l'or, et de combien ; rien sans relevé. */
function Or({ ecarts, lecteur, className }: { ecarts: EcartDOr[]; lecteur: Lecteur; className?: string }) {
  const ecart = useEcartDOr(ecarts, lecteur);
  if (ecart === null) return null;
  if (Math.abs(ecart) < 100) return <span className={cn("font-semibold text-doux", className)}>Or à égalité</span>;
  return (
    <span className={cn("font-semibold whitespace-nowrap tabular-nums", texteDuCote(ecart > 0 ? "blue" : "red"), className)}>
      <span className="sr-only">{ecart > 0 ? "Avance des bleus : " : "Avance des rouges : "}</span>+{millierLabel(Math.abs(ecart))} d'or
    </span>
  );
}

/** Le score en haut du plein écran, avec ce que chaque équipe a pris. */
function ScoreEnHaut({ replay, lecteur, ecarts }: { replay: Replay; lecteur: Lecteur; ecarts: EcartDOr[] }) {
  return (
    <header className="pointer-events-none absolute inset-x-0 top-0 z-20 flex items-start justify-center gap-5 bg-linear-to-b from-black/85 to-transparent px-4 pt-4 pb-12">
      <div className="flex flex-1 justify-end pt-1 max-sm:hidden"><ObjectifsDeCamp replay={replay} lecteur={lecteur} side="blue" /></div>
      <div className="text-center">
        <p className="titre flex items-center gap-4 pt-1 text-6xl">
          <span className="sr-only">Kills, bleus puis rouges : </span>
          <Kills replay={replay} lecteur={lecteur} side="blue" className="min-w-14 text-right" />
          <span className="min-w-20 text-3xl tabular-nums">{useInstant(lecteur, (l) => heure(l.t))}</span>
          <Kills replay={replay} lecteur={lecteur} side="red" className="min-w-14 text-left" />
        </p>
        <Or ecarts={ecarts} lecteur={lecteur} className="text-sm" />
      </div>
      <div className="flex flex-1 pt-1 max-sm:hidden"><ObjectifsDeCamp replay={replay} lecteur={lecteur} side="red" /></div>
    </header>
  );
}

/** Les touches du replay ; lecture et sauts de dix secondes sont celles du lecteur. */
function useTouches(actions: Record<string, () => void>) {
  const vives = useRef(actions);
  useLayoutEffect(() => {
    vives.current = actions;
  });
  useEffect(() => {
    const surTouche = (e: KeyboardEvent) => {
      const cible = e.target instanceof Element ? e.target : null;
      // Dans un menu ou une fenêtre, les lettres et Échap ont déjà leur rôle.
      if (e.repeat || e.altKey || e.ctrlKey || e.metaKey || cible?.closest("input:not([type=range]), textarea, select, [role=menu], [role=dialog]")) return;
      vives.current[e.key.toLowerCase()]?.();
    };
    window.addEventListener("keydown", surTouche);
    return () => window.removeEventListener("keydown", surTouche);
  }, []);
}

/** Le replay d'une game : la carte entre les deux équipes, la table de montage dessous. En plein écran, tout s'efface quand on regarde. */
export default function ReplayFaille({ replay, teleporteurs }: {
  replay: Replay;
  /** Qui a le sort Téléportation, par numéro ; null si ses sorts sont inconnus. */
  teleporteurs: Partial<Record<number, boolean | null>>;
}) {
  const sauts = useMemo(() => sautsDuReplay(replay, teleporteurs), [replay, teleporteurs]);
  const ecarts = useMemo(() => ecartsDOr(replay), [replay]);
  const lecteur = useLecteur(replay, 10);
  const regie = useRegie(replay, lecteur);
  const { principale, cles } = regie;
  const moments = useMoments(cles, regie.choisir, lecteur);
  const sansMoment = cles.length === 0;
  const [rythme, setRythme] = useRythme(lecteur, regie.a);
  const affichage = useAffichage();
  const { jour, trainees, teleportations, buissons, noms, annonces, vignette } = affichage;
  const reglages = useMemo(() => ({ jour, trainees, teleportations, buissons, noms }), [jour, trainees, teleportations, buissons, noms]);
  const large = useLargeur() >= 1024;

  const [plein, basculerPleinEcran] = usePleinEcran();
  const [eveille, reveiller] = useReveil(lecteur);
  const [surPanneau, setSurPanneau] = useState(false);
  const [epingle, setEpingle] = useState(false);
  const [pistes, setPistes] = useState(true);
  const [aide, setAide] = useState(false);
  const visible = !plein || eveille || surPanneau || epingle || aide;
  const pistesVisibles = !plein || pistes;

  const [scene, setScene] = useState<Scene3D | null>(null);
  const [enMain, setEnMain] = useState(false);
  const [repere, setRepere] = useState<number | null>(null);
  const conduite = useConduite(replay, regie.a, plein && visible ? CADRE_REMONTE : CADRE, repere);
  const reprendre = () => {
    setEnMain(false);
    scene?.viser(null);
  };
  /** La caméra suit ce joueur ; le choisir encore la rend à l'action. */
  const suivre = (joueur: number | null) => {
    setRepere(joueur === repere ? null : joueur);
    reprendre();
  };

  useTouches({
    n: moments.suivant,
    p: moments.precedent,
    r: moments.revoir,
    b: moments.boucler,
    f: basculerPleinEcran,
    "?": () => setAide(!aide),
    escape: () => {
      if (aide) setAide(false);
      else if (plein) basculerPleinEcran();
    },
  });

  const tenir = { onPointerEnter: () => setSurPanneau(true), onPointerLeave: () => setSurPanneau(false) };
  const effacable = cn("transition-[opacity,translate] duration-300", !visible && "pointer-events-none opacity-0");
  const equipe = (side: Cote) => (
    <div
      {...tenir}
      inert={!visible}
      className={plein ? cn(effacable, "absolute top-24 z-20 flex h-91 w-52 overflow-hidden rounded-lg max-lg:hidden", side === "blue" ? "left-4" : "right-4", !visible && (side === "blue" ? "-translate-x-6" : "translate-x-6")) : "flex min-h-0"}
    >
      <EquipeVive replay={replay} lecteur={lecteur} side={side} repere={repere} onSuivre={suivre} />
    </div>
  );
  return (
    <div onPointerMove={reveiller} onPointerDown={reveiller} onKeyDown={reveiller} className={cn(plein ? "fixed inset-0 z-50 bg-black" : "relative mx-[calc(50%-50vw)] flex w-screen flex-col gap-px overflow-x-clip bg-trait lg:h-[max(37.5rem,100dvh-8.5rem)]", !visible && "cursor-none")}>
      <div className={plein ? "contents" : "grid min-h-0 flex-1 gap-px lg:grid-cols-[17rem_1fr_17rem]"}>
        {equipe("blue")}
        <div className={plein ? "absolute inset-0" : "relative h-[90vw] max-lg:order-first lg:h-auto lg:min-h-0"}>
          <CarteEnRelief replay={replay} lecteur={lecteur} repere={repere} conduite={conduite} reglages={reglages} regie={regie.a} sauts={sauts} scene={scene} surScene={setScene} enMain={enMain} surPriseEnMain={() => setEnMain(true)} cadrageDeRepli={repliDe(principale)} className="h-full">
            <InhibiteursATerre replay={replay} lecteur={lecteur} className={plein ? "top-24 left-3 lg:left-60" : "top-3 left-3"} />
            {annonces && <div className={cn("pointer-events-none absolute inset-0", plein && "top-24")}><Entree replay={replay} lecteur={lecteur} /></div>}
            {vignette && <Ailleurs replay={replay} lecteur={lecteur} action={regie.autre} onSuivre={regie.suivre} className={plein ? "top-36 right-3 lg:right-60" : "top-14 left-3"} />}
            {annonces && !plein && <div className="pointer-events-none absolute top-3 right-3 z-10"><FilDesKills replay={replay} lecteur={lecteur} /></div>}
            {annonces && plein && (
              <div className={cn("pointer-events-none absolute inset-x-0 z-10 transition-[bottom] duration-300", !visible ? "bottom-8" : pistes ? "bottom-68 max-lg:bottom-80" : "bottom-24 max-lg:bottom-36")}>
                {teleportations && <div className="flex justify-center pb-2"><SautProbable replay={replay} lecteur={lecteur} sauts={sauts} /></div>}
                <Annonces replay={replay} lecteur={lecteur} a={regie.a} principale={principale} compact={large} />
              </div>
            )}
            {replay.trajetsEstimes && !plein && <p className="pointer-events-none absolute bottom-7 left-3 z-10 max-w-[45%] text-xs text-doux [text-shadow:0_0_6px_#000,0_0_2px_#000]">Trajets estimés à partir d'un relevé par minute</p>}
            <SuivreLAction suivi={replay.joueurs.find((j) => j.joueur === repere)} enMain={enMain} onReprendre={reprendre} onLacher={() => suivre(null)} className={cn("absolute left-1/2 z-20 -translate-x-1/2", plein ? "top-28" : "bottom-3")} />
            {!plein && <Camera scene={scene} className="absolute right-3 bottom-3 z-20 rounded-lg bg-black/70 max-sm:hidden" />}
          </CarteEnRelief>
        </div>
        {equipe("red")}
      </div>
      {plein && <ScoreEnHaut replay={replay} lecteur={lecteur} ecarts={ecarts} />}
      {!visible && <LigneDeTemps lecteur={lecteur} cles={cles} />}
      <div {...tenir} inert={!visible} className={plein ? cn(effacable, "absolute inset-x-0 bottom-0 z-30 bg-black/80 lg:inset-x-4 lg:bottom-4 lg:rounded-xl lg:shadow-[0_12px_50px_#000]", !visible && "translate-y-6") : "contents"}>
        <div className={cn("relative z-40 flex flex-wrap items-center justify-center gap-x-4 gap-y-1 px-3 py-2 sm:px-4 xl:grid xl:grid-cols-[1fr_auto_1fr]", !plein && "bg-black")}>
          {plein ? (
            <div className="flex items-center gap-4 max-sm:hidden">
              <Camera scene={scene} className="max-lg:hidden" />
              <Outil nom={pistes ? "Cacher les pistes" : "Montrer les pistes"} actif={pistes} onClick={() => setPistes(!pistes)}><ChartGanttIcon /></Outil>
            </div>
          ) : (
            <div className="flex min-w-0 items-center gap-4">
              <p className="titre flex items-center gap-2.5 pt-1 text-5xl">
                <span className="sr-only">Kills, bleus puis rouges : </span>
                <Kills replay={replay} lecteur={lecteur} side="blue" />
                <span aria-hidden className="h-8 w-0.5 rotate-[7deg] bg-gris" />
                <Kills replay={replay} lecteur={lecteur} side="red" />
              </p>
              <div className="min-w-0 text-sm leading-5">
                <Or ecarts={ecarts} lecteur={lecteur} className="block" />
                <span className="block truncate text-doux">{principale?.titre ?? "Entre deux moments"}</span>
              </div>
            </div>
          )}
          <Transport lecteur={lecteur} moments={moments} sansMoment={sansMoment} />
          <div className="flex items-center xl:justify-end">
            <Vitesse lecteur={lecteur} rythme={rythme} setRythme={setRythme} />
            <Trait />
            <Relecture moments={moments} sansMoment={sansMoment} />
            <Trait />
            <MenuAffichage affichage={affichage} onAide={() => setAide(!aide)} />
            {plein && <Outil nom={epingle ? "Laisser les panneaux s'effacer" : "Garder les panneaux"} droite actif={epingle} onClick={() => setEpingle(!epingle)} className="max-sm:hidden"><PinIcon /></Outil>}
            <BoutonPleinEcran plein={plein} onBasculer={basculerPleinEcran} />
          </div>
          {aide && <Raccourcis />}
        </div>
        {pistesVisibles && <TableDeMontage replay={replay} lecteur={lecteur} actions={regie.actions} cles={cles} ecarts={ecarts} repere={repere} onChoisir={regie.choisir} className={plein ? "lg:rounded-b-xl" : "bg-plan"} />}
      </div>
    </div>
  );
}
