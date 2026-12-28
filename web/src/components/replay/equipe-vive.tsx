import type { ReactNode } from "react";
import { millierLabel } from "@/lib/game";
import { splashUrl } from "@/lib/images-de-champion";
import { type Lecteur, useAttente, useBilan, usePistes } from "@/lib/lecteur-de-replay";
import type { Cote, JoueurDeReplay, Replay, Troncon } from "@/lib/replay";
import { cn } from "@/lib/utils";

/** Un nombre qui claque quand il change. */
export function Compteur({ valeur, className }: { valeur: ReactNode; className?: string }) {
  return (
    <span key={String(valeur)} className={cn("tampon inline-block tabular-nums", className)}>
      {valeur}
    </span>
  );
}

/** La lame d'un joueur : son champion en grand, éteint avec son compte à rebours quand il est mort. */
function Lame({ replay, lecteur, joueur, piste, suivi, onSuivre }: { replay: Replay; lecteur: Lecteur; joueur: JoueurDeReplay; piste: Troncon[]; suivi: boolean; onSuivre: () => void }) {
  const bilan = useBilan(replay, joueur.joueur, lecteur);
  const attente = useAttente(piste, lecteur);
  const mort = attente > 0;
  const rouge = joueur.side === "red";
  return (
    <li className="flex min-h-0 min-w-0 flex-1">
      <button type="button" aria-pressed={suivi} title="Suivre avec la caméra" onClick={onSuivre} className={cn("group relative w-full overflow-hidden bg-black text-left max-lg:h-24", rouge && "text-right")}>
        {joueur.championId && <img src={splashUrl(joueur.championId, joueur.skin ?? 0)} alt="" className={cn("absolute inset-0 size-full object-cover object-[50%_22%] transition-[scale,filter,opacity] duration-500 group-hover:scale-108", mort ? "opacity-40 grayscale" : "opacity-80")} />}
        <span className={cn("absolute inset-0 from-black/90 via-black/45 to-transparent", rouge ? "bg-linear-to-l" : "bg-linear-to-r")} />
        <span className={cn("absolute inset-y-0 w-1.5", rouge ? "right-0 bg-rouge" : "left-0 bg-bleu", suivi && "w-3 bg-white")} />
        {mort && (
          <span className={cn("titre absolute top-1/2 z-10 -translate-y-1/2 pt-1 text-5xl max-lg:inset-x-0 max-lg:top-7 max-lg:text-center max-lg:text-3xl", rouge ? "lg:left-4" : "lg:right-4")}>
            <span className="sr-only">Mort, retour dans </span>
            {attente}
          </span>
        )}
        <span className={cn("absolute bottom-1.5 max-lg:inset-x-2", rouge ? "right-4" : "left-4")}>
          <span className="titre block truncate text-xl lg:text-3xl">{joueur.prenom}</span>
          <span className="block text-sm font-semibold tabular-nums">
            <span className="sr-only">Kills, morts, assists : </span>
            <Compteur valeur={bilan.kills} />/<Compteur valeur={bilan.morts} />/<Compteur valeur={bilan.assists} />
            <span className="ml-2 font-normal text-zinc-300 max-lg:hidden"><span className="sr-only">Or : </span>{millierLabel(bilan.or)}</span>
          </span>
        </span>
      </button>
    </li>
  );
}

/** Une équipe à côté de la carte : en colonne sur ordinateur, en ligne sur téléphone. */
export function EquipeVive({ replay, lecteur, side, repere, onSuivre }: { replay: Replay; lecteur: Lecteur; side: Cote; repere: number | null; onSuivre: (joueur: number) => void }) {
  const pistes = usePistes(replay);
  return (
    <ul aria-label={side === "blue" ? "Équipe bleue" : "Équipe rouge"} className="flex min-h-0 min-w-0 flex-1 gap-px lg:flex-col">
      {replay.joueurs.map((j, i) => (j.side === side ? <Lame key={j.joueur} replay={replay} lecteur={lecteur} joueur={j} piste={pistes[i]!} suivi={repere === j.joueur} onSuivre={() => onSuivre(j.joueur)} /> : null))}
    </ul>
  );
}
