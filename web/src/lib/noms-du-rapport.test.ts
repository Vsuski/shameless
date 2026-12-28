import { equipesDe, nommer, proposer, type Rapport, sansNoms } from "@/lib/noms-du-rapport";
import { NOMS_A, NOMS_B, equipe } from "@/test/modifier-game";

const POSTES = ["TOP", "JUNGLE", "MIDDLE", "BOTTOM", "UTILITY"];
const rapport = {
  riotMatchId: "EUW1_1",
  donnees: {},
  chronologie: null,
  joueurs: ["blue", "red"].flatMap((side) =>
    POSTES.map((teamPosition, i) => ({ puuid: `${side}-${i}`, side, championId: 1, victoire: side === "red", stats: { teamPosition }, riotId: null })),
  ),
} as unknown as Rapport;
const sansStats = (debut: number, noms: string[]) => equipe(debut, noms).map((p) => ({ ...p, stats: null }));
const equipes = equipesDe({ teamA: sansStats(1, NOMS_A), teamB: sansStats(11, NOMS_B) });

describe("Un rapport sans pseudos", () => {
  it("propose le Side gagnant à l'Équipe gagnante, dans l'ordre des voies, puis nomme les joueurs", () => {
    expect(sansNoms(rapport)).toBe(true);
    const choix = proposer(rapport, equipes, "A");
    expect(choix["red-0"]).toBe(1);
    expect(choix["blue-4"]).toBe(15);

    const nomme = nommer(rapport, choix, equipes);
    expect(sansNoms(nomme)).toBe(false);
    expect(nomme.joueurs[0]!.riotId).toBe("Farid#EUW");
  });

  it("préfère la voie connue du joueur, et ne propose rien sans vainqueur", () => {
    const alice = { ...equipes.A[0]!, role: "Support" };
    expect(proposer(rapport, { ...equipes, A: [alice, ...equipes.A.slice(1)] }, "A")["red-4"]).toBe(1);
    expect(proposer(rapport, equipes, null)).toEqual({});
  });
});
