import { Link } from "@tanstack/react-router";
import { useState } from "react";
import type { Schemas } from "@/api/client";
import { NoteCliquable } from "@/components/detail-du-score";
import { BadgeDeTitre } from "@/components/icones-de-jeu/badge-de-titre";
import { IconeRole } from "@/components/icones-de-jeu/icone-role";
import {
  IconeChampion,
  IconeObjet,
  IconeRune,
  IconeSort,
} from "@/components/icones-de-jeu/icones-catalogue";
import { dateHeureLabel, ilYALabel } from "@/lib/dates";
import { EtiquetteGameDePlacement } from "@/components/rank";
import { bonusText, changementDeTier, costText, gainText, sensDuGain, serieText } from "@/lib/cost";
import { decimalLabel } from "@/lib/fiche";
import { csParMinute, dureeLabel, ratioKda, titreDeBadge } from "@/lib/game";
import { PanneauDeGame } from "@/components/panneau-de-game";
import { costTierTexte } from "@/lib/tier-styles";
import { cn } from "@/lib/utils";

type Game = Schemas["GameDeLaFiche"];

export const COULEUR_DU_SENS = { hausse: "text-vert", baisse: "text-rouge", stable: "text-doux" };

const placeLabel = (place: number) => (place === 1 ? "1er" : `${place}e`);

/** La game a fait changer le Joueur de tier de cost : « ▲ A → S ». */
function ChangementDeTier({ cost }: { cost: Game["cost"] }) {
  const changement = cost && changementDeTier(cost);
  if (!changement) return null;
  const { avant, apres, monte } = changement;
  const dit = `${monte ? "Monte" : "Descend"} de ${avant} en ${apres}`;
  return (
    <span
      role="img"
      aria-label={dit}
      title={dit}
      className={cn(
        "my-0.5 flex w-fit items-center gap-1 rounded border px-1.5 py-0.5 text-sm font-bold whitespace-nowrap",
        monte ? "border-vert/60 bg-vert/15" : "border-rouge/60 bg-rouge/15",
      )}
    >
      <span className={cn("text-xs", monte ? "text-vert" : "text-rouge")}>{monte ? "▲" : "▼"}</span>
      <span className={costTierTexte[avant]}>{avant}</span>
      <span className="text-doux">→</span>
      <span className={costTierTexte[apres]}>{apres}</span>
    </span>
  );
}

/** Durée et ancienneté, les points gagnés ou perdus sur le cost, le résultat, puis le placement : ce que la ligne dit de la game avant son champion. */
function Contexte({ game: g }: { game: Game }) {
  return (
    <div className="flex w-24 shrink-0 flex-col gap-0.5 leading-tight">
      <span
        className="text-xs text-doux"
        title={dateHeureLabel(g.playedAt)}
      >
        {g.dureeSecondes != null && <>{dureeLabel(g.dureeSecondes)} </>}
        {ilYALabel(g.playedAt)}
      </span>
      {g.cost && (
        <span
          className={cn("text-base font-bold whitespace-nowrap", COULEUR_DU_SENS[sensDuGain(g.cost.gain)])}
          title="Points gagnés ou perdus sur le cost"
        >
          <span className="sr-only">Cost : </span>
          {gainText(g.cost.gain)}
        </span>
      )}
      <ChangementDeTier cost={g.cost} />
      {g.cost && bonusText(g.cost) && (
        <span className="text-xs font-semibold text-or" title={`Bonus : ${serieText(g.cost.serie, g.victoire)}`}>
          {g.cost.serie} d'affilée {bonusText(g.cost)}
        </span>
      )}
      <span
        className={cn(
          "font-semibold",
          g.victoire ? "text-vert" : "text-rouge",
        )}
      >
        {g.victoire ? "Victoire" : "Défaite"}
      </span>
      <EtiquetteGameDePlacement numero={g.cost?.numeroDePlacement} />
    </div>
  );
}

/** D'où viennent les points d'une game, dans son panneau déplié : la note face à la note attendue, le résultat, la série. */
function DetailDuGain({ game: g }: { game: Game }) {
  if (!g.cost)
    return <p className="px-4 pt-3 text-sm text-doux">Cost : pas de note de performance, la game ne l'a pas fait bouger.</p>;
  const { gain, gainSansBonus, costAvant, costApres, note, noteAttendue, serie } = g.cost;
  const bonus = bonusText(g.cost);
  return (
    <dl aria-label="Détail du gain de cost" className="flex flex-wrap gap-x-6 gap-y-1 px-4 pt-3 text-sm [&_dt]:text-doux [&>div]:flex [&>div]:gap-1.5">
      <div>
        <dt>Cost</dt>
        <dd className="font-semibold">
          {costText(costAvant)} → {costText(costApres)} <span className={COULEUR_DU_SENS[sensDuGain(gain)]}>({gainText(gain)})</span>
        </dd>
      </div>
      <div>
        <dt>Note</dt>
        <dd>
          {note} pour {decimalLabel(noteAttendue)} attendus
        </dd>
      </div>
      <div>
        <dt>Résultat</dt>
        <dd>{g.victoire ? "Victoire" : "Défaite"}</dd>
      </div>
      {bonus && (
        <div>
          <dt>Bonus</dt>
          <dd>
            <span className="font-semibold text-or">{bonus}</span> pour {serieText(serie, g.victoire)} ({gainText(gainSansBonus)} sans bonus)
          </dd>
        </div>
      )}
    </dl>
  );
}

/** Le portrait du champion et l'icône de son rôle. */
function Portrait({ game: g }: { game: Game }) {
  return (
    <div className="relative shrink-0">
      <IconeChampion
        championId={g.championId}
        className={cn(
          "size-14 rounded-lg border-2",
          g.victoire ? "border-vert" : "border-rouge",
        )}
      />
      {g.role && (
        <IconeRole
          role={g.role}
          className="absolute -bottom-1 -left-1 size-5 rounded bg-fond p-0.5"
        />
      )}
    </div>
  );
}

function Kda({ game: g }: { game: Game }) {
  const titre = titreDeBadge(g.badge);
  const v = (n: number | null | undefined) => (n == null ? "–" : String(n));
  return (
    <div className="flex min-w-24 shrink-0 flex-col items-center gap-1 leading-tight whitespace-nowrap">
      <span className="titre text-4xl whitespace-nowrap">
        {v(g.stats?.kills)}
        <span className="font-light text-doux"> / </span>
        <span className="text-rouge">{v(g.stats?.deaths)}</span>
        <span className="font-light text-doux"> / </span>
        {v(g.stats?.assists)}
      </span>
      <span className="flex flex-nowrap gap-1 whitespace-nowrap">
        {titre && <BadgeDeTitre titre={titre} />}
        {g.dofd && <BadgeDeTitre titre="DOFD" />}
      </span>
    </div>
  );
}

function Ratios({ game: g }: { game: Game }) {
  const kda = g.stats ? ratioKda(g.stats) : null;
  const cs = g.stats ? csParMinute(g.stats, g.dureeSecondes) : null;
  return (
    <div className="hidden w-20 shrink-0 flex-col text-xs leading-relaxed whitespace-nowrap text-zinc-300 @min-[36rem]:flex">
      {kda != null && (
        <span className="font-semibold">
          {decimalLabel(kda)} KDA
        </span>
      )}
      {cs != null && <span>{decimalLabel(cs)} CS/m</span>}
      {g.participationAuxKills != null && (
        <span>{decimalLabel(g.participationAuxKills, 0)} % KP</span>
      )}
    </div>
  );
}

/** Une boîte sombre : sorts et runes en 2×2, un séparateur, puis six objets (4 + 2) et la babiole ronde. */
function Equipement({ game: g }: { game: Game }) {
  const s = g.stats;
  const items = s?.items ?? [];
  return (
    <div className="hidden shrink-0 items-center gap-2 p-1.5 @min-[47rem]:flex">
      <div className="grid grid-cols-2 gap-0.5">
        <IconeSort
          sortId={s?.spell1Id}
          className="size-6 @min-[52rem]:size-8"
        />
        <IconeRune
          runeId={s?.perks?.[0]}
          className="size-6 rounded-full @min-[52rem]:size-8"
        />
        <IconeSort
          sortId={s?.spell2Id}
          className="size-6 @min-[52rem]:size-8"
        />
        <IconeRune
          runeId={s?.perkSubStyle}
          className="size-6 rounded-full @min-[52rem]:size-8"
        />
      </div>
      {s?.items && (
        <>
          <span aria-hidden className="h-10 w-px bg-border @min-[52rem]:h-14" />
          <div className="grid grid-cols-[repeat(4,1.25rem)] gap-0.5 @min-[52rem]:grid-cols-[repeat(4,1.75rem)]">
            <ul aria-label="Objets" className="contents">
              {Array.from({ length: 6 }, (_, i) => (
                <li key={i}>
                  <IconeObjet
                    objetId={items[i] ?? null}
                    className="size-5 @min-[52rem]:size-7"
                  />
                </li>
              ))}
            </ul>
            <IconeObjet
              objetId={items[6] ?? null}
              className="size-5 rounded-full @min-[52rem]:size-7"
            />
          </div>
        </>
      )}
    </div>
  );
}

function Adversaire({ championId }: { championId: string }) {
  return (
    <div className="hidden shrink-0 items-center gap-2 @min-[60rem]:flex">
      <span aria-hidden className="h-px w-3 bg-border" />
      <div className="relative">
        <IconeChampion
          championId={championId}
          className="size-14 rounded-lg opacity-90"
        />
        <span className="absolute -bottom-2 left-1/2 -translate-x-1/2 rounded border bg-background px-1.5 text-[10px] font-bold">
          VS
        </span>
      </div>
    </div>
  );
}

/** La note, hors du lien de la ligne : un clic ouvre la fenêtre du score. */
function Note({ game: g, prenom }: { game: Game; prenom: string }) {
  if (!g.performance)
    return <span className="flex shrink-0 items-center pr-3 text-doux">–</span>;
  return (
    <div className="flex shrink-0 items-center gap-2 pr-3 whitespace-nowrap">
      {g.place != null && (
        <span className="text-xs text-doux">
          {placeLabel(g.place)}
        </span>
      )}
      <NoteCliquable
        note={g.performance}
        prenom={prenom}
        championId={g.championId}
        className="size-11"
      />
    </div>
  );
}

const FOND = {
  victoire: "border-vert",
  defaite: "border-rouge",
} as const;

/**
 * Une game du profil public, en ligne dense : un clic ouvre la game, le chevron déplie son panneau (le récapitulatif des deux équipes).
 * Seul ce que l'API fournit s'affiche (ni LP ni or).
 */
export function LigneDeGame({ game: g, prenom }: { game: Game; prenom: string }) {
  const [depliee, setDepliee] = useState(false);
  return (
    <div
      className={cn(
        "@container overflow-hidden rounded-xl border-l-6 bg-plan",
        g.victoire ? FOND.victoire : FOND.defaite,
      )}
    >
      <div className="flex items-stretch">
        <Link
          to="/games/$gameId"
          params={{ gameId: String(g.gameId) }}
          aria-label={`Voir la game ${g.gameId}`}
          className="flex min-h-20 min-w-0 flex-wrap items-center gap-x-3 gap-y-2 flex-1 hover:bg-plan2 py-2 pr-3 pl-4 @min-[30rem]:flex-nowrap focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring"
        >
          <Contexte game={g} />
          {g.stats == null ? (
            <span className="flex flex-1 flex-col text-sm leading-tight">
              <span className="font-medium">Stats non saisies</span>
              <span className="text-xs text-doux">
                Une fois le Rapport importé, la ligne se remplit.
              </span>
            </span>
          ) : (
            <>
              <Portrait game={g} />
              <Kda game={g} />
              <Ratios game={g} />
              <Equipement game={g} />
              {g.adversaireChampionId && (
                <Adversaire championId={g.adversaireChampionId} />
              )}
            </>
          )}
        </Link>
        {g.stats != null && <Note game={g} prenom={prenom} />}
        <button
          type="button"
          aria-label={`${depliee ? "Replier" : "Déplier"} la game ${g.gameId}`}
          aria-expanded={depliee}
          onClick={() => setDepliee((d) => !d)}
          className={cn(
            "flex w-11 shrink-0 items-center justify-center text-doux hover:bg-plan2 hover:text-white focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-ring",
          )}
        >
          <svg
            viewBox="0 0 14 14"
            fill="none"
            stroke="currentColor"
            strokeWidth="1.6"
            strokeLinecap="round"
            aria-hidden
            className={cn(
              "size-4 transition-transform",
              depliee && "rotate-180",
            )}
          >
            <path d="M3 5l4 4 4-4" />
          </svg>
        </button>
      </div>
      {depliee && (
        <>
          <DetailDuGain game={g} />
          <PanneauDeGame gameId={g.gameId} />
        </>
      )}
    </div>
  );
}
