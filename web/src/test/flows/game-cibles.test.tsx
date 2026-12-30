import { cleanup, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { Schemas } from "@/api/client";
import { mockApi } from "@/test/api";
import { ORIGINE_VIDE, STATS_VIDES, user } from "@/test/fixtures";
import { renderApp } from "@/test/render";

type Participant = Schemas["GameHistoryParticipantDto"];

const participant = (
  playerId: number,
  prenom: string,
  place: number | null,
  overrides: Partial<Participant> = {},
): Participant => ({
  playerId,
  prenom,
  riotId: `${prenom}#EUW`,
  avatarUrl: null,
  rankTier: "GOLD",
  rankDivision: 2,
  cost: 3,
  championId: null,
  stats: { ...STATS_VIDES, kills: 1, deaths: 1, assists: 1, minionsKilled: 100, neutralMinionsKilled: 0, champLevel: 15, position: "Mid" },
  performance: place == null ? null : { note: 100 - place * 7, role: "Mid", sourceDuRole: "Partie", categories: [], adversaire: null, noteOrigine: null },
  champsCorriges: [],
  details: null,
  place,
  badge: null,
  impact: null,
  ...ORIGINE_VIDE,
  ...overrides,
});

/** Équipe A (rouge, perdante) : places 1, 3, 5, 7, 9 ; équipe B (bleue, gagnante) : places 2, 4, 6, 8, 10. */
const NOMS = ["Alice", "Bob", "Chloé", "Dan", "Eve", "Fred", "Gina", "Hugo", "Iris", "Jules"];
const recap = (overrides: Partial<Schemas["GameRecapResponse"]> = {}): Schemas["GameRecapResponse"] => ({
  id: 42,
  seriesId: null,
  gameNumber: 1,
  bestOf: 1,
  status: "completed",
  playedAt: "2026-10-16T20:30:00Z",
  completedAt: "2026-10-16T21:05:00Z",
  modifieeParAdminLe: null,
  teamASide: "red",
  teamBSide: "blue",
  winner: "B",
  teamAWins: 0,
  teamBWins: 1,
  seriesOutcome: "Gagnee",
  riotMatchId: "EUW1_1",
  match: { durationSeconds: 1800, gameMode: "CLASSIC", gameType: "CUSTOM_GAME", gameVersion: null },
  teamAObjectifs: null,
  teamBObjectifs: null, chronologie: null,
  teamA: [0, 2, 4, 6, 8].map((i) => participant(i + 1, NOMS[i]!, i + 1, i === 0 ? { badge: "Ace" } : {})),
  teamB: [1, 3, 5, 7, 9].map((i) => participant(i + 1, NOMS[i]!, i + 1, i === 1 ? { badge: "MeilleurePerf" } : {})),
  ...overrides,
});

const CATALOGUE = { version: "1", objets: [], sorts: [], arbres: [] };

async function ouvrirCibles(game = recap()) {
  mockApi({ "GET /auth/me": user(), "GET /games/42": game, "GET /catalogue": CATALOGUE });
  renderApp("/games/42");
  await userEvent.click(await screen.findByRole("tab", { name: "Performance" }));
}

const cible = () => screen.getByRole("group", { name: "Cibles" });

const anneau = (prenom: string) => {
  const pastille = within(cible()).getByRole("button", { name: new RegExp(prenom) });
  return Number(pastille.closest("[data-anneau]")!.getAttribute("data-anneau"));
};

describe("Vue en cibles", () => {
  beforeEach(() => localStorage.clear());

  it("met le meilleur de la game au centre et les moins bonnes notes vers l'extérieur", async () => {
    await ouvrirCibles();

    expect(anneau("Alice")).toBe(0);
    for (const prenom of ["Bob", "Chloé", "Dan"]) expect(anneau(prenom)).toBe(1);
    for (const prenom of ["Eve", "Fred", "Gina", "Hugo", "Iris", "Jules"]) expect(anneau(prenom)).toBe(2);
  });

  it("montre prénom, note, badges et couleur d'équipe de chaque joueur", async () => {
    await ouvrirCibles();

    const alice = within(cible()).getByRole("button", { name: /Alice/ });
    expect(alice).toHaveTextContent("93");
    expect(within(alice).getByText("ACE")).toBeInTheDocument();
    expect(alice).toHaveAttribute("data-equipe", "red");
    const bob = within(cible()).getByRole("button", { name: /Bob/ });
    expect(within(bob).getByText("MVP")).toBeInTheDocument();
    expect(bob).toHaveAttribute("data-equipe", "blue");
    const dan = within(cible()).getByRole("button", { name: /Dan/ });
    expect(within(dan).queryByText(/ACE|MVP/)).toBeNull();
  });

  it("explique les couleurs d'équipe et les badges MVP et ACE dans une légende", async () => {
    await ouvrirCibles();

    const legende = screen.getByRole("group", { name: "Légende" });
    expect(legende).toHaveTextContent(/Équipe bleue/);
    expect(legende).toHaveTextContent(/Équipe rouge/);
    expect(within(legende).getByText("MVP")).toBeInTheDocument();
    expect(legende).toHaveTextContent(/meilleure note des gagnants/i);
    expect(within(legende).getByText("ACE")).toBeInTheDocument();
    expect(legende).toHaveTextContent(/meilleure note des perdants/i);
  });

  it("montre le profil du meilleur, puis celui du joueur choisi, avec ses catégories, leurs lettres et leurs stats", async () => {
    const note: Schemas["NoteDePerformance"] = {
      note: 79,
      role: "Jungle",
      sourceDuRole: "Partie",
      adversaire: { playerId: 2, championId: null },
      noteOrigine: null,
      categories: [
        { categorie: "Role", lettre: "S", points: 12, lignes: [{ stat: "MonstresParMinute", valeur: 5.4, points: 12 }] },
        { categorie: "Global", lettre: "A", points: 30, lignes: [{ stat: "Kills", valeur: 7, points: 6.6 }, { stat: "Morts", valeur: 5, points: -4 }] },
        { categorie: "VsAdversaire", lettre: "D", points: 2, lignes: [{ stat: "EcartDXp", valeur: -1200, points: 2 }] },
      ],
    };
    const base = recap();
    await ouvrirCibles(recap({ teamA: base.teamA.map((p) => (p.prenom === "Chloé" ? { ...p, performance: note } : p)) }));
    expect(screen.getByRole("region", { name: "Performance de Alice" })).toHaveTextContent("Meilleure note de la game");

    await userEvent.click(within(cible()).getByRole("button", { name: /Chloé/ }));

    const profil = screen.getByRole("region", { name: "Performance de Chloé" });
    expect(profil).toHaveTextContent("3e note de la game");
    expect(within(profil).getAllByRole("tab").map((t) => t.textContent)).toEqual(["Global A", "Vs adversaire D", "Jungle S"]);
    const morts = within(profil).getByRole("row", { name: /Morts/ });
    expect(within(morts).getAllByRole("cell").map((c) => c.textContent)).toEqual(["Morts", "5", "-4,0"]);
    await userEvent.click(within(profil).getByRole("tab", { name: /Vs adversaire/ }));
    expect(within(profil).getByRole("row", { name: /Écart d'XP/ })).toHaveTextContent("-1 200");
    expect(within(profil).getByRole("link", { name: "Voir sa fiche" })).toHaveAttribute("href", "/joueurs/3");
  });

  it("affiche un message plutôt qu'une cible vide pour une game sans notes", async () => {
    await ouvrirCibles(
      recap({
        teamA: [participant(1, "Alice", null), participant(3, "Chloé", null)],
        teamB: [participant(2, "Bob", null), participant(4, "Dan", null)],
      }),
    );

    expect(screen.getByText(/pas de notes/i)).toBeInTheDocument();
    expect(screen.queryByRole("group", { name: "Cibles" })).not.toBeInTheDocument();
  });

  it("conserve le choix de la vue d'une visite à l'autre", async () => {
    await ouvrirCibles();
    cleanup();

    renderApp("/games/42");
    expect(await screen.findByRole("tab", { name: "Performance" })).toHaveAttribute("data-state", "active");
    expect(screen.getByRole("tab", { name: "Scores" })).toHaveAttribute("data-state", "inactive");
  });
});
