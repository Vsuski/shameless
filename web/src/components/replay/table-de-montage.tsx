import { SwordsIcon } from "lucide-react";
import { type ReactNode, useEffect, useId, useLayoutEffect, useMemo, useRef, useState } from "react";
import { IconeDEvenement } from "@/components/replay/evenement";
import { type EcartDOr } from "@/lib/ecart-d-or";
import { millierLabel } from "@/lib/game";
import { heure, type Lecteur, useInstant } from "@/lib/lecteur-de-replay";
import { nomDeLaPrise } from "@/lib/objectifs";
import { type Action, AVANT } from "@/lib/regie";
import { type EvenementDeReplay, phraseDe, type Replay } from "@/lib/replay";
import { cn } from "@/lib/utils";

const fondDuCote = (side: string | null) => (side === "blue" ? "bg-bleu" : side === "red" ? "bg-rouge" : "bg-white");
const bordDuCote = (side: string | null) => (side === "blue" ? "border-bleu" : side === "red" ? "border-rouge" : "border-gris");
/** Pose un élément sur la ligne du temps. */
const poser = (left: string, width = "") => (v: HTMLElement | null) => {
  v?.style.setProperty("left", left);
  v?.style.setProperty("width", width);
};

/** La barre de temps native, invisible, par-dessus un dessin qui lit sa part écoulée dans `--t` ; l'heure visée s'affiche au survol. */
function Curseur({ lecteur, cles, className, children }: { lecteur: Lecteur; cles: Action[]; className?: string; children: ReactNode }) {
  const champ = useRef<HTMLInputElement>(null);
  const boite = useRef<HTMLDivElement>(null);
  const [vise, setVise] = useState<number | null>(null);
  const pres = vise === null ? undefined : cles.find((m) => vise > m.de - 12_000 && vise < m.a + 12_000);
  useLayoutEffect(() => {
    const dessiner = () => {
      champ.current!.value = String(lecteur.t);
      champ.current!.setAttribute("aria-valuetext", heure(lecteur.t));
      boite.current!.style.setProperty("--t", String(lecteur.t / lecteur.dureeMs));
    };
    dessiner();
    return lecteur.abonner(dessiner);
  }, [lecteur]);
  return (
    <div
      ref={boite}
      className={cn("absolute has-[:focus-visible]:outline-2", className)}
      onPointerLeave={() => setVise(null)}
      onPointerMove={(e) => {
        const r = e.currentTarget.getBoundingClientRect();
        setVise(Math.max(0, Math.min(1, (e.clientX - r.left) / r.width)) * lecteur.dureeMs);
      }}
    >
      <input ref={champ} type="range" min={0} max={lecteur.dureeMs} step={1000} defaultValue={0} aria-label="Moment de la game" onChange={(e) => lecteur.aller(Number(e.target.value))} className="absolute inset-0 z-10 size-full cursor-pointer opacity-0" />
      {children}
      {vise !== null && (
        <span ref={poser(`${(vise / lecteur.dureeMs) * 100}%`)} className="pointer-events-none absolute bottom-full z-30 mb-1 -translate-x-1/2 rounded bg-white px-1.5 py-0.5 text-xs font-semibold whitespace-nowrap text-black tabular-nums">
          {heure(vise)}
          {pres && <span className="ml-1.5 font-medium">{pres.titre}</span>}
        </span>
      )}
    </div>
  );
}

/** L'aire d'écart d'or, jusqu'à l'instant lu. L'échelle suit ce qu'on a déjà vu : elle n'annonce pas la suite. */
function AireDOr({ ecarts, lecteur, className }: { ecarts: EcartDOr[]; lecteur: Lecteur; className?: string }) {
  const max = useInstant(lecteur, ({ t }) => Math.max(1000, ...ecarts.slice(0, ecarts.findLastIndex((e) => e.t <= t) + 2).map((e) => Math.abs(e.v))));
  const id = useId();
  const fin = ecarts.at(-1);
  if (!fin) return null;
  const points = [...ecarts, { t: lecteur.dureeMs, v: fin.v }].map((e) => `${((e.t / lecteur.dureeMs) * 1000).toFixed(1)},${(50 - (e.v / max) * 44).toFixed(1)}`).join(" ");
  return (
    <div aria-hidden className={cn("pointer-events-none absolute inset-x-0 overflow-hidden", className)}>
      <span className="absolute inset-x-0 top-1/2 h-px bg-white/30" />
      <div className="absolute inset-0 [clip-path:inset(0_calc(100%_-_var(--t)*100%)_0_0)]">
        <svg viewBox="0 0 1000 100" preserveAspectRatio="none" className="size-full">
          {([[-100, "fill-bleu/55", "stroke-bleu"], [50, "fill-rouge/55", "stroke-rouge"]] as const).map(([y, aire, trait]) => (
            <g key={y} clipPath={`url(#${id}${y})`}>
              <clipPath id={`${id}${y}`}><rect y={y} width="1000" height="150" /></clipPath>
              <polygon points={`0,50 ${points} 1000,50`} className={aire} />
              <polyline points={points} vectorEffect="non-scaling-stroke" className={cn("fill-none", trait)} strokeWidth="2.5" />
            </g>
          ))}
        </svg>
      </div>
      <span className="absolute top-0.5 right-1 text-xs font-semibold text-bleu tabular-nums">+{millierLabel(max)}</span>
      <span className="absolute right-1 bottom-0.5 text-xs font-semibold text-rouge tabular-nums">+{millierLabel(max)}</span>
    </div>
  );
}

function Piste({ nom, children, className }: { nom: string; children?: ReactNode; className: string }) {
  return (
    <div className={cn("flex border-t border-trait", className)}>
      <span className="flex w-20 shrink-0 items-center px-2 text-xs font-semibold text-doux sm:w-28 sm:px-4 sm:text-sm">{nom}</span>
      <div className="relative min-w-0 flex-1">{children}</div>
    </div>
  );
}

/** Un repère cliquable, au-dessus de la barre de temps. */
function Repere({ nom, t, place, onClick, children, className }: { nom: string; t: number; place: (v: HTMLElement | null) => void; onClick: () => void; children: ReactNode; className?: string }) {
  return (
    <button ref={place} type="button" aria-label={`${nom}, ${heure(t)}`} onClick={onClick} className={cn("group absolute top-1/2 z-20 flex -translate-y-1/2 items-center justify-center hover:z-30", className)}>
      {children}
      <span aria-hidden className="pointer-events-none absolute bottom-full left-1/2 mb-1.5 hidden -translate-x-1/2 rounded-md bg-white px-2 py-1 text-xs font-semibold whitespace-nowrap text-black group-hover:block group-focus-visible:block">{nom}, {heure(t)}</span>
    </button>
  );
}

const LAME = "flex size-full -skew-x-[7deg] items-center justify-center";

/** Écarte des repères trop serrés, sans les sortir de la ligne. */
export function espacer(xs: number[], min: number, max: number) {
  const r = [...xs];
  for (let i = 0; i < r.length; i++) r[i] = Math.max(r[i]!, i ? r[i - 1]! + min : min / 2);
  for (let i = r.length - 1; i >= 0; i--) r[i] = Math.min(r[i]!, i < r.length - 1 ? r[i + 1]! - min : max - min / 2);
  return r;
}

/** Objectifs et bâtiments, les larves d'un même passage comptées une fois. */
const prisesDe = (evenements: EvenementDeReplay[]) =>
  evenements.filter((e, i) => e.type !== "kill" && !(e.detail === "grubs" && evenements.slice(0, i).some((x) => x.detail === "grubs" && e.t - x.t < 60_000)));

/** La game en trois pistes : kills, objectifs, écart d'or. Ce qui n'est pas encore arrivé reste gris, sans camp ni score. */
export function TableDeMontage({ replay, lecteur, actions, cles, ecarts, repere, onChoisir, className }: {
  replay: Replay;
  lecteur: Lecteur;
  actions: Action[];
  cles: Action[];
  ecarts: EcartDOr[];
  /** Le joueur suivi : ce qu'il n'a pas joué s'efface. */
  repere: number | null;
  onChoisir: (a: Action) => void;
  className?: string;
}) {
  const { evenements, dureeMs } = replay;
  const combats = useMemo(() => actions.filter((a) => a.kills.blue + a.kills.red > 0), [actions]);
  const prises = useMemo(() => prisesDe(evenements), [evenements]);
  const dernierVu = useInstant(lecteur, ({ t }) => evenements.findLast((e) => e.t <= t)?.t ?? -1);
  const ligne = useRef<HTMLDivElement>(null);
  const [largeur, setLargeur] = useState(1000);
  useEffect(() => {
    const tailles = new ResizeObserver(([e]) => setLargeur(e!.contentRect.width));
    tailles.observe(ligne.current!);
    return () => tailles.disconnect();
  }, []);
  const xs = espacer(prises.map((e) => (e.t / dureeMs) * largeur), Math.min(36, largeur / prises.length), largeur);
  const pct = (t: number) => `${(t / dureeMs) * 100}%`;
  const eteint = (liste: EvenementDeReplay[]) => repere !== null && !liste.some((e) => [e.tueur, e.victime, ...e.assistants].includes(repere)) && "opacity-25";
  return (
    <div className={cn("relative select-none", className)}>
      <Curseur lecteur={lecteur} cles={cles} className="inset-y-0 right-4 left-20 sm:left-28">
        <span aria-hidden className="pointer-events-none absolute inset-y-0 left-[calc(var(--t)*100%)] z-30 w-0.5 -translate-x-1/2 bg-white">
          <span className="absolute -top-0.5 left-1/2 size-3 -translate-x-1/2 -skew-x-[7deg] bg-white" />
        </span>
        <AireDOr ecarts={ecarts} lecteur={lecteur} className="bottom-0 h-16" />
      </Curseur>
      <div className="pointer-events-none relative pr-4 [&_button]:pointer-events-auto">
        <div aria-hidden className="relative ml-20 h-6 sm:ml-28">
          {Array.from({ length: Math.floor(dureeMs / 300_000) + 1 }, (_, i) => (
            <span key={i} ref={poser(pct(i * 300_000))} className="absolute top-1.5 pl-1 text-[11px] whitespace-nowrap text-doux tabular-nums">{i * 5} min</span>
          ))}
        </div>
        <Piste nom="Kills" className="h-11">
          {combats.map((a) => {
            const fini = a.a <= dernierVu;
            return (
              <Repere key={a.de} t={a.de} nom={fini ? `${a.titre}, ${a.kills.blue} à ${a.kills.red}` : a.titre} place={poser(pct(a.de), `max(min(28px, 3vw), ${pct(a.a - a.de)})`)} onClick={() => onChoisir(a)} className={cn("h-7", eteint(a.evenements))}>
                <span className={cn(LAME, fini ? cn("titre text-lg text-black max-sm:text-sm", fondDuCote(a.side)) : "bg-gris text-zinc-300")}>
                  <span className="skew-x-[7deg]">{fini ? <span className="block pt-0.5">{a.kills.blue + a.kills.red}</span> : <SwordsIcon className="size-4 max-sm:size-2.5" />}</span>
                </span>
              </Repere>
            );
          })}
        </Piste>
        <Piste nom="Objectifs" className="h-12">
          <div ref={ligne} className="absolute inset-0">
            {prises.map((e, i) => {
              const vu = e.t <= dernierVu;
              return (
                <Repere key={i} t={e.t} nom={vu ? phraseDe(e, replay.joueurs) : nomDeLaPrise({ ...e, element: null })} place={poser(`${xs[i]}px`)} onClick={() => lecteur.aller(e.t - AVANT / 2)} className={cn("size-8 -translate-x-1/2 max-sm:size-5", eteint([e]))}>
                  <span className={cn(LAME, vu ? cn("tampon border-b-3 bg-black", bordDuCote(e.side)) : "bg-gris")}>
                    <IconeDEvenement evenement={vu ? e : { ...e, element: null, side: "blue" }} className={cn("skew-x-[7deg]", vu ? "size-6 brightness-125 max-sm:size-4" : "size-5 brightness-200 grayscale max-sm:size-3.5")} />
                  </span>
                </Repere>
              );
            })}
          </div>
        </Piste>
        <Piste nom="Écart d'or" className="h-16" />
      </div>
    </div>
  );
}

/** Quand tout s'est effacé, il reste où on en est. */
export function LigneDeTemps({ lecteur, cles }: { lecteur: Lecteur; cles: Action[] }) {
  const finis = useInstant(lecteur, ({ t }) => cles.map((m) => (m.a <= t ? "1" : "0")).join(""));
  return (
    <Curseur lecteur={lecteur} cles={cles} className="inset-x-0 bottom-0 z-20 h-4">
      <span className="absolute inset-x-0 bottom-0 h-1 bg-white/20"><span className="block h-full w-[calc(var(--t)*100%)] bg-white" /></span>
      {cles.map((m, i) => <span key={m.de} ref={poser(`${(m.de / lecteur.dureeMs) * 100}%`)} className={cn("absolute bottom-0 h-2.5 w-1!", finis[i] === "1" ? fondDuCote(m.side) : "bg-doux")} />)}
    </Curseur>
  );
}
