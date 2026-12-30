import { useCallback, useEffect, useRef, useSyncExternalStore } from "react";
import type { Schemas } from "@/api/client";

type Draft = Schemas["DraftChampionsResponse"];

/**
 * Les effets sonores du champ select de LoL, sans musique ni voix. Des fichiers de Riot : servis par CommunityDragon,
 * jamais copiés dans le dépôt (licence MIT). Un fichier absent se tait, la draft continue.
 */
const CDRAGON = "https://raw.communitydragon.org/latest/plugins";
const urlDuSon = (fichier: string) => `${CDRAGON}/rcp-fe-lol-champ-select/global/default/sounds/sfx-${fichier}.ogg`;
/** Le son propre à un champion (ses sorts, pas sa voix), par sa clé Data Dragon. */
const urlDuChampion = (cle: string) => `${CDRAGON}/rcp-be-lol-game-data/global/default/v1/champion-sfx-audios/${cle}.ogg`;
/** Le retard, en secondes, laisse finir le son et le bandeau du champion verrouillé. */
const SONS = {
  debut: ["cs-draft-10ban-intro", 0.6, 0],
  "phase-ban": ["cs-draft-ban-ring-intro", 0.5, 1.5],
  "phase-pick": ["cs-draft-pick-intro", 0.55, 1.5],
  "tour-ban": ["cs-draft-notif-yourban", 0.6, 0.9],
  "tour-pick": ["cs-draft-notif-yourpick", 0.6, 0.9],
  "ban-a-nous": ["cs-draft-10ban-ally-ban", 0.7, 0],
  "ban-adverse": ["cs-draft-10ban-enemy-ban", 0.7, 0],
  "pick-blue": ["cs-draft-left-pick-single", 0.65, 0],
  "pick-red": ["cs-draft-right-pick-single", 0.65, 0],
  fin: ["cs-draft-10ban-team-bans-locked", 0.7, 0.5],
  "chrono-10": ["cs-timer-tick-small", 0.5, 0],
  "chrono-5": ["cs-timer-tick", 0.6, 0],
  survol: ["uikit-grid-hover", 0.18, 0],
  clic: ["uikit-grid-click", 0.45, 0],
  filtre: ["uikit-generic-click-small", 0.4, 0],
  "survol-verrou": ["cs-lockin-button-hover", 0.35, 0],
  verrou: ["cs-lockin-button-click", 0.7, 0],
} satisfies Record<string, [fichier: string, volume: number, retard: number]>;

export type Son = keyof typeof SONS;

/** Le lecteur audio : remplaçable dans les tests. */
export interface LecteurDeSons {
  jouer: (son: Son) => void;
}

let audio: AudioContext | null = null;
let sortie: AudioNode | null = null;
const tampons = new Map<string, Promise<AudioBuffer | null>>();

/** Télécharge et décode un son d'avance : il part ensuite sans retard. */
async function charger(url: string): Promise<AudioBuffer | null> {
  if (typeof AudioContext === "undefined") return null;
  const contexte = (audio ??= new AudioContext());
  let tampon = tampons.get(url);
  if (!tampon) {
    tampon = fetch(url)
      .then((r) => (r.ok ? r.arrayBuffer() : Promise.reject(new Error(url))))
      .then((octets) => contexte.decodeAudioData(octets))
      .catch(() => {
        tampons.delete(url);
        return null;
      });
    tampons.set(url, tampon);
  }
  return tampon;
}

/** Au-delà, le son arriverait après le moment qu'il accompagne : il se tait. */
const TROP_TARD_MS = 1500;

async function lancer(url: string, volume: number, retard: number) {
  const demande = performance.now();
  const son = await charger(url);
  if (!son || !audio || performance.now() - demande > TROP_TARD_MS) return;
  await audio.resume();
  if (!sortie) {
    // Plusieurs sons à la fois, sans saturer.
    sortie = audio.createDynamicsCompressor();
    sortie.connect(audio.destination);
  }
  const source = audio.createBufferSource();
  const gain = audio.createGain();
  source.buffer = son;
  gain.gain.value = volume * lireVolume();
  source.connect(gain).connect(sortie);
  source.start(audio.currentTime + retard);
}

const lecteurDuNavigateur: LecteurDeSons = {
  jouer: (son) => {
    const [fichier, volume, retard] = SONS[son];
    lancer(urlDuSon(fichier), volume, retard).catch(() => {}); // Lecture refusée : la draft continue en silence.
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

/** Charge le son d'un champion dès qu'on le vise, pour qu'il parte au verrouillage. */
export function preparerChampion(cle: string) {
  if (!lireCoupe()) void charger(urlDuChampion(cle));
}

export function sonDuChampion(cle: string) {
  if (!lireCoupe() && navigator.userActivation?.hasBeenActive) lancer(urlDuChampion(cle), 0.55, 0.25).catch(() => {});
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

const CLE_VOLUME = "shameless.son.volume";
/** Le volume par défaut : la moitié de celui des fichiers, jugé trop fort. */
export const VOLUME_PAR_DEFAUT = 0.5;
let volumeEnMemoire = VOLUME_PAR_DEFAUT;

/** Le volume des sons du site, de 0 à 1, retenu sur l'appareil. */
const lireVolume = () => {
  try {
    const lu = Number(localStorage.getItem(CLE_VOLUME) ?? Number.NaN);
    return Number.isFinite(lu) ? Math.min(1, Math.max(0, lu)) : volumeEnMemoire;
  } catch {
    return volumeEnMemoire;
  }
};

/** Le volume des sons du site, de 0 à 1 : un seul réglage, retenu sur l'appareil. */
export function useVolume() {
  const volume = useSyncExternalStore((prevenir) => {
    abonnes.add(prevenir);
    return () => abonnes.delete(prevenir);
  }, lireVolume);
  const regler = useCallback((suivant: number) => {
    volumeEnMemoire = Math.min(1, Math.max(0, suivant));
    try {
      localStorage.setItem(CLE_VOLUME, String(volumeEnMemoire));
    } catch {
      // Stockage indisponible : `volumeEnMemoire` suffit.
    }
    abonnes.forEach((prevenir) => prevenir());
  }, []);
  return { volume, regler };
}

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
        volume.gain.linearRampToValueAtTime(0.09 * lireVolume(), debut + 0.012);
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
    if (!coupe) Object.values(SONS).forEach(([fichier]) => void charger(urlDuSon(fichier)));
  }, [coupe]);

  useEffect(() => {
    if (draft === undefined) return;
    const sons = sonsDeLaTransition(precedent.current, draft, equipe);
    precedent.current = draft;
    if (!actif.current || coupe) return;
    sons.forEach((son) => lecteur.jouer(son));
  }, [draft, equipe, coupe]);

  return { coupe, basculer };
}
