import { useCallback, useEffect, useRef, useSyncExternalStore } from "react";
import type { Schemas } from "@/api/client";

type Draft = Schemas["DraftChampionsResponse"];

/**
 * Les effets sonores du champ select de LoL, sans musique ni voix. Des fichiers de Riot : servis par CommunityDragon,
 * jamais copiés dans le dépôt (licence MIT). Un fichier absent se tait, la draft continue.
 */
const SONS = "https://raw.communitydragon.org/latest/plugins/rcp-fe-lol-champ-select/global/default/sounds";
const FICHIERS = {
  debut: "cs-draft-10ban-intro",
  "phase-ban": "cs-draft-ban-ring-intro",
  "phase-pick": "cs-draft-pick-intro",
  "tour-ban": "cs-draft-notif-yourban",
  "tour-pick": "cs-draft-notif-yourpick",
  "ban-a-nous": "cs-draft-ban-your-team",
  "ban-adverse": "cs-draft-ban-enemy-team",
  "pick-blue": "cs-draft-left-pick-single",
  "pick-red": "cs-draft-right-pick-single",
  fin: "cs-draft-10ban-team-bans-locked",
  "chrono-10": "cs-timer-tick-small",
  "chrono-5": "cs-timer-tick",
  survol: "uikit-grid-hover",
  clic: "uikit-grid-click",
  filtre: "uikit-generic-click-small",
  "survol-verrou": "cs-lockin-button-hover",
  verrou: "cs-lockin-button-click",
} as const;

export type Son = keyof typeof FICHIERS;

/** Le lecteur audio : remplaçable dans les tests. */
export interface LecteurDeSons {
  jouer: (son: Son) => void;
}

const lecteurDuNavigateur: LecteurDeSons = {
  jouer: (son) => {
    try {
      const audio = new Audio(`${SONS}/sfx-${FICHIERS[son]}.ogg`);
      audio.volume = 0.5;
      void audio.play().catch(() => {});
    } catch {
      // Lecture refusée : la draft continue en silence.
    }
  },
};

let lecteur = lecteurDuNavigateur;

/** Remplace le lecteur (tests) ; null revient à celui du navigateur. */
export function definirLecteurDeSons(nouveau: LecteurDeSons | null) {
  lecteur = nouveau ?? lecteurDuNavigateur;
}

/** Un son de l'interface, tout de suite ; rien si le son est coupé, ni avant le premier clic sur la page. */
export function bruit(son: Son) {
  if (!lireCoupe() && navigator.userActivation?.hasBeenActive) lecteur.jouer(son);
}

/**
 * Les sons à jouer quand la draft passe de `avant` à `apres`. `avant` vaut undefined avant la première
 * lecture (arrivée en cours de draft : silence) et null tant que la draft n'est pas ouverte (son de début).
 * « À ton tour » ne concerne que le Capitaine de l'Équipe dont c'est le tour.
 */
export function sonsDeLaTransition(avant: Draft | null | undefined, apres: Draft | null, equipe: string | null): Son[] {
  if (avant === undefined || apres === null) return [];
  const sons: Son[] = [];
  const numero = apres.actions.length;
  if (avant === null) sons.push("debut");
  else if (numero > avant.actions.length) {
    const joue = apres.tours[numero - 1];
    if (joue?.action === "ban") sons.push(equipe !== null && joue.equipe !== equipe ? "ban-adverse" : "ban-a-nous");
    else if (joue) sons.push(joue.side === "blue" ? "pick-blue" : "pick-red");
  }
  const tour = apres.tourCourant;
  const precedent = avant?.tourCourant;
  if (tour && precedent && tour.action !== precedent.action) sons.push(tour.action === "ban" ? "phase-ban" : "phase-pick");
  if (tour && equipe !== null && tour.equipe === equipe && tour.numero !== precedent?.numero) sons.push(tour.action === "ban" ? "tour-ban" : "tour-pick");
  if (avant && !avant.terminee && apres.terminee) sons.push("fin");
  return sons;
}

const CLE_SON_COUPE = "shameless.draft.son-coupe";
const abonnes = new Set<() => void>();
/** Le choix vaut pour la page seule quand le stockage est indisponible. */
let coupeEnMemoire = false;

const lireCoupe = () => {
  try {
    return localStorage.getItem(CLE_SON_COUPE) === "1";
  } catch {
    return coupeEnMemoire;
  }
};

/** Les sons du site, coupés ou non : un seul réglage, retenu sur l'appareil. */
export function useSonCoupe() {
  const coupe = useSyncExternalStore((prevenir) => {
    abonnes.add(prevenir);
    return () => abonnes.delete(prevenir);
  }, lireCoupe);
  const basculer = useCallback(() => {
    const suivant = !lireCoupe();
    coupeEnMemoire = suivant;
    try {
      localStorage.setItem(CLE_SON_COUPE, suivant ? "1" : "0");
    } catch {
      // Stockage indisponible : `coupeEnMemoire` suffit.
    }
    abonnes.forEach((prevenir) => prevenir());
  }, []);
  return { coupe, basculer };
}

let audio: AudioContext | null = null;

/** Deux notes courtes pour un message reçu. Rien avant le premier clic : le navigateur les jouerait plus tard, d'un coup. */
export function ding(): void {
  if (lireCoupe() || typeof AudioContext === "undefined" || !navigator.userActivation?.hasBeenActive) return;
  audio ??= new AudioContext();
  const contexte = audio;
  void contexte
    .resume()
    .then(() =>
      [784, 1175].forEach((frequence, i) => {
        const note = contexte.createOscillator();
        const volume = contexte.createGain();
        const debut = contexte.currentTime + i * 0.09;
        note.frequency.value = frequence;
        volume.gain.setValueAtTime(0, debut);
        volume.gain.linearRampToValueAtTime(0.09, debut + 0.012);
        volume.gain.exponentialRampToValueAtTime(0.0001, debut + 0.28);
        note.connect(volume).connect(contexte.destination);
        note.start(debut);
        note.stop(debut + 0.3);
      }),
    )
    .catch(() => {});
}

/**
 * Joue les sons de la draft. `draft` : undefined tant que non chargée, null si non ouverte. Rien ne se joue
 * avant une première action de l'utilisateur sur la page (règle des navigateurs) ni quand le son est coupé ;
 * le choix de couper est retenu sur l'appareil.
 */
export function useSonsDeLaDraft(draft: Draft | null | undefined, equipe: string | null) {
  const { coupe, basculer } = useSonCoupe();
  const actif = useRef(false);
  const precedent = useRef<Draft | null | undefined>(undefined);

  useEffect(() => {
    const activer = () => {
      actif.current = true;
    };
    const evenements = ["pointerdown", "keydown", "touchstart"] as const;
    evenements.forEach((e) => document.addEventListener(e, activer, true));
    return () => evenements.forEach((e) => document.removeEventListener(e, activer, true));
  }, []);

  useEffect(() => {
    if (draft === undefined) return;
    const sons = sonsDeLaTransition(precedent.current, draft, equipe);
    precedent.current = draft;
    if (!actif.current || coupe) return;
    sons.forEach((son) => lecteur.jouer(son));
  }, [draft, equipe, coupe]);

  return { coupe, basculer };
}
