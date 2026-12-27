import { ecartsDOr } from "@/lib/ecart-d-or";
import { replayInvente } from "@/test/replay-invente";

it("l'écart d'or est positif quand les bleus mènent, et vide sans relevé", () => {
  const mesures = [[1, 900], [2, 600], [6, 1000], [7, 200]].map(([joueur, or]) => ({ t: 60_000, joueur: joueur!, or: or!, cs: 0, niveau: 1 }));
  expect(ecartsDOr({ joueurs: replayInvente.joueurs, mesures })).toEqual([{ t: 60_000, v: 300 }]);
  expect(ecartsDOr({ joueurs: replayInvente.joueurs, mesures: [] })).toEqual([]);
});
