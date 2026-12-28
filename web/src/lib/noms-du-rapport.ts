import type { Schemas } from "@/api/client";
import { roleJoue } from "@/lib/game";

export type Rapport = Schemas["RapportDeGameRequest"];
export type JoueurDuRapport = Schemas["JoueurDuRapportRequest"];
interface Participant {
  playerId: number;
  prenom: string;
  riotId: string;
  /** Sa voie, si on la connaît. */
  role?: string | null;
}
export type DeuxEquipes = Record<"A" | "B", Participant[]>;

const avecVoie = (p: Schemas["GameHistoryParticipantDto"]): Participant => ({ ...p, role: p.details?.role ?? roleJoue(p) });
export const equipesDe = (game: { teamA: Schemas["GameHistoryParticipantDto"][]; teamB: Schemas["GameHistoryParticipantDto"][] }): DeuxEquipes => ({
  A: game.teamA.map(avecVoie),
  B: game.teamB.map(avecVoie),
});

/** Un Companion d'avant la v0.1.59 n'écrivait pas les pseudos : le site ne sait pas qui est qui tant qu'on ne le lui a pas dit une fois. */
export const sansNoms = (rapport: Rapport) =>
  Array.isArray(rapport.joueurs) && rapport.joueurs.length === 10 && rapport.joueurs.some((j) => !j.riotId) && new Set(rapport.joueurs.map((j) => j.puuid)).size === 10;

const VOIES = ["Top", "Jungle", "Mid", "Adc", "Support"];
const ORDRE: Record<string, number> = { TOP: 0, JUNGLE: 1, MIDDLE: 2, BOTTOM: 3, UTILITY: 4 };
export const voieDe = (j: JoueurDuRapport) => VOIES[ORDRE[String((j.stats as { teamPosition?: string } | null)?.teamPosition)] ?? -1];

/**
 * Une première idée de qui est qui (puuid → playerId), à vérifier par l'Administrateur : chaque Side va à l'Équipe qui a
 * le même résultat, puis chacun à sa voie, à défaut dans l'ordre de l'Équipe. Sans vainqueur connu, rien n'est proposé.
 */
export function proposer(rapport: Rapport, equipes: DeuxEquipes, gagnant: string | null): Record<string, number> {
  if (gagnant !== "A" && gagnant !== "B") return {};
  const proposition: Record<string, number> = {};
  for (const victoire of [true, false]) {
    const equipe = equipes[victoire ? gagnant : gagnant === "A" ? "B" : "A"];
    const joueurs = rapport.joueurs.filter((j) => j.victoire === victoire);
    const libres = [...equipe];
    const prendre = (j: JoueurDuRapport, choix: Participant | undefined) => {
      if (!choix) return;
      proposition[j.puuid] = choix.playerId;
      libres.splice(libres.indexOf(choix), 1);
    };
    for (const j of joueurs) prendre(j, libres.find((p) => p.role != null && p.role === voieDe(j)));
    for (const j of joueurs) if (!(j.puuid in proposition)) prendre(j, libres[0]);
  }
  return proposition;
}

/** Le rapport où chaque joueur associé porte le pseudo de son Joueur. */
export function nommer(rapport: Rapport, choix: Record<string, number>, equipes: DeuxEquipes): Rapport {
  const tous = [...equipes.A, ...equipes.B];
  return { ...rapport, joueurs: rapport.joueurs.map((j) => ({ ...j, riotId: tous.find((p) => p.playerId === choix[j.puuid])?.riotId ?? j.riotId ?? null })) };
}
