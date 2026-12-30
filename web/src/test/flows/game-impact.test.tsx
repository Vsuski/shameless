import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { Schemas } from "@/api/client";
import { mockApi } from "@/test/api";
import { ORIGINE_VIDE, STATS_VIDES, user } from "@/test/fixtures";
import { renderApp } from "@/test/render";

type Impact = Schemas["ImpactDuJoueur"];
type Participant = Schemas["GameHistoryParticipantDto"];

type Note = Schemas["NoteDePerformance"];

const noteDAlice: Note = {
  note: 74,
  role: "Mid",
  sourceDuRole: "Partie",
  adversaire: { playerId: 2, championId: null },
  noteOrigine: null,
  categories: [
    {
      categorie: "Global",
      lettre: "A",
      points: 34.4,
      lignes: [
        { stat: "Kills", valeur: 7, points: 6.6 },
        { stat: "Morts", valeur: 4, points: -3.3 },
        { stat: "OrParMinute", valeur: 412, points: 13.2 },
        { stat: "PremierSang", valeur: 1, points: 3 },
      ],
    },
    { categorie: "VsAdversaire", lettre: "A", points: 14.4, lignes: [{ stat: "EcartDeCs", valeur: 24, points: 14.4 }] },
    { categorie: "Objectifs", lettre: "C", points: 4, lignes: [{ stat: "DegatsAuxObjectifsParMinute", valeur: 350, points: 4 }] },
    { categorie: "Equipe", lettre: "C", points: 5, lignes: [{ stat: "PartDesDegatsInfliges", valeur: 0.29, points: 5 }] },
    { categorie: "Role", lettre: "S+", points: 9, lignes: [{ stat: "Tourelles", valeur: 3, points: 9 }] },
  ],
};

const impactDAlice: Impact = {
  faceAFace: {
    adversaireId: 2,
    role: "Mid",
    axes: [
      { axe: "Survie", score: 72, scoreAdversaire: 55, ecart: 17 },
      { axe: "Utilite", score: 48, scoreAdversaire: 60, ecart: -12 },
    ],
    axesGagnes: 1,
    axesPerdus: 1,
  },
};

const participant = (playerId: number, prenom: string, overrides: Partial<Participant> = {}): Participant => ({
  playerId,
  prenom,
  riotId: `${prenom}#EUW`,
  avatarUrl: null,
  rankTier: "GOLD",
  rankDivision: 2,
  cost: 3,
  championId: null,
  stats: { ...STATS_VIDES, kills: 7, deaths: 2, assists: 9, position: "Mid" },
  performance: { note: 74, role: "Mid", sourceDuRole: "Partie", categories: [], adversaire: null, noteOrigine: null },
  champsCorriges: [],
  details: null,
  place: null,
  badge: null,
  impact: null,
  ...ORIGINE_VIDE,
  ...overrides,
});

const recap = (equipeA: Participant[], equipeB: Participant[]): Schemas["GameRecapResponse"] => ({
  id: 42,
  seriesId: null,
  gameNumber: 1,
  bestOf: 1,
  status: "completed",
  playedAt: "2026-10-16T20:30:00Z",
  completedAt: "2026-10-16T21:05:00Z",
  modifieeParAdminLe: null,
  teamASide: "blue",
  teamBSide: "red",
  winner: "A",
  teamAWins: 1,
  teamBWins: 0,
  seriesOutcome: "Gagnee",
  riotMatchId: "EUW1_1",
  match: { durationSeconds: 1800, gameMode: "CLASSIC", gameType: "CUSTOM_GAME", gameVersion: null },
  teamAObjectifs: null,
  teamBObjectifs: null,
  chronologie: null,
  teamA: equipeA,
  teamB: equipeB,
});

const ligne = (prenom: string) => screen.getByRole("listitem", { name: prenom });

function ouvrirApp(game: Schemas["GameRecapResponse"]) {
  mockApi({ "GET /auth/me": user(), "GET /games/42": game });
  return renderApp("/games/42");
}

async function ouvrirImpactDAlice() {
  await screen.findByRole("list", { name: "Équipe A · Blue side" });
  await userEvent.click(within(ligne("Alice")).getByText("7"));
  return screen.findByRole("region", { name: "La note de Alice" });
}

async function ouvrirLeScoreDAlice() {
  await screen.findByRole("list", { name: "Équipe A · Blue side" });
  await userEvent.click(within(ligne("Alice")).getByRole("button", { name: /Le détail de la note de Alice/ }));
  return screen.findByRole("dialog", { name: "Le score de Alice" });
}

const jeu = () =>
  recap(
    [participant(1, "Alice", { impact: impactDAlice, performance: noteDAlice })],
    [participant(2, "Bob", { stats: { ...STATS_VIDES, position: "Mid" } })],
  );

describe("Panneau Impact", () => {
  it("s'ouvre au clic sur la ligne du joueur sans quitter la page, avec son en-tête et sa note", async () => {
    const { router } = ouvrirApp(jeu());

    const panneau = await ouvrirImpactDAlice();

    expect(router.state.location.pathname).toBe("/games/42");
    expect(within(panneau).getByRole("img", { name: "Note 74 sur 100" })).toBeInTheDocument();
    expect(within(panneau).getByRole("link", { name: "Voir sa fiche" })).toHaveAttribute("href", "/joueurs/1");
  });

  it("ne mène au profil que par le pseudo, sans ouvrir l'Impact", async () => {
    const { router } = ouvrirApp(jeu());
    await screen.findByRole("list", { name: "Équipe A · Blue side" });

    await userEvent.click(within(ligne("Alice")).getByRole("link", { name: "Alice" }));

    expect(router.state.location.pathname).toBe("/joueurs/1");
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("ouvre la fenêtre du score au clavier depuis la note, et la referme avec Échap", async () => {
    ouvrirApp(jeu());
    await screen.findByRole("list", { name: "Équipe A · Blue side" });
    const note = within(ligne("Alice")).getByRole("button", { name: /Le détail de la note de Alice/ });

    note.focus();
    await userEvent.keyboard("{Enter}");
    const fenetre = await screen.findByRole("dialog", { name: "Le score de Alice" });
    expect(within(fenetre).getByRole("img", { name: "Note 74 sur 100" })).toBeInTheDocument();

    await userEvent.keyboard("{Escape}");
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(note).toHaveFocus();
  });

  it("Entrée sur le pseudo suit le lien au lieu d'ouvrir l'Impact", async () => {
    const { router } = ouvrirApp(jeu());
    await screen.findByRole("list", { name: "Équipe A · Blue side" });

    within(ligne("Alice")).getByRole("link", { name: "Alice" }).focus();
    await userEvent.keyboard("{Enter}");

    expect(router.state.location.pathname).toBe("/joueurs/1");
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("montre dans l'onglet Global la lettre, les points et le tableau stat, valeur, points", async () => {
    ouvrirApp(jeu());
    const panneau = await ouvrirLeScoreDAlice();

    expect(within(panneau).getAllByRole("tab").map((t) => t.textContent)).toEqual([
      "Global A",
      "Vs adversaire A",
      "Objectifs C",
      "Équipe C",
      "Mid S+",
    ]);
    expect(within(panneau).getByRole("tab", { name: /Global/ })).toHaveAttribute("aria-selected", "true");
    expect(within(panneau).getByText("+34,4 points")).toBeInTheDocument();
    expect(within(panneau).getByLabelText("Lettre A")).toBeInTheDocument();
    const tableau = within(panneau).getByRole("table");
    expect(within(tableau).getAllByRole("columnheader").map((c) => c.textContent)).toEqual([
      "Stat",
      "Valeur",
      "Points",
    ]);
    const morts = within(tableau).getByRole("row", { name: /Morts/ });
    expect(within(morts).getAllByRole("cell").map((c) => c.textContent)).toEqual(["Morts", "4", "-3,3"]);
    const premierSang = within(tableau).getByRole("row", { name: /Premier sang/ });
    expect(within(premierSang).getAllByRole("cell").map((c) => c.textContent)).toEqual(["Premier sang", "oui", "+3,0"]);
  });

  it("change de groupe d'onglet en onglet, le rôle donnant le nom du dernier", async () => {
    ouvrirApp(jeu());
    const panneau = await ouvrirLeScoreDAlice();

    await userEvent.click(within(panneau).getByRole("tab", { name: /Vs adversaire/ }));
    expect(within(panneau).getByRole("row", { name: /Écart de CS/ })).toHaveTextContent("+24");
    expect(within(panneau).queryByRole("row", { name: /Morts/ })).not.toBeInTheDocument();

    await userEvent.click(within(panneau).getByRole("tab", { name: /Mid/ }));
    expect(within(panneau).getByRole("row", { name: /Tourelles/ })).toHaveTextContent("3");
    expect(within(panneau).getByLabelText("Lettre S+")).toBeInTheDocument();
  });

  it("masque l'onglet d'un groupe absent", async () => {
    const sansRole: Note = { ...noteDAlice, categories: noteDAlice.categories.filter((c) => c.categorie !== "Role") };
    ouvrirApp(recap([participant(1, "Alice", { impact: impactDAlice, performance: sansRole })], []));
    const panneau = await ouvrirLeScoreDAlice();

    expect(within(panneau).queryByRole("tab", { name: /Mid/ })).not.toBeInTheDocument();
    expect(within(panneau).getAllByRole("tab")).toHaveLength(4);
  });

  it("montre le face-à-face avec l'adversaire, son score et ses écarts, axe par axe", async () => {
    ouvrirApp(jeu());
    await ouvrirLeScoreDAlice();

    const face = within(await screen.findByRole("region", { name: "Face-à-face" }));
    expect(face.getByText("Alice (Mid) contre Bob (Mid)")).toBeInTheDocument();
    expect(face.getByText("1 – 1")).toBeInTheDocument();
    const survie = face.getByRole("listitem", { name: "Survie" });
    expect(survie).toHaveTextContent("72 (+17)");
    expect(within(survie).getByRole("progressbar", { name: "Alice : 72" })).toHaveAttribute("value", "72");
    expect(within(survie).getByRole("progressbar", { name: "Bob : 55" })).toHaveAttribute("value", "55");
    expect(face.getByRole("listitem", { name: "Utilité" })).toHaveTextContent("48 (-12)");
    expect(face.queryByRole("listitem", { name: "Vision" })).not.toBeInTheDocument();
  });

  it("n'invente pas de face-à-face quand l'API n'en donne pas", async () => {
    const sans: Impact = { ...impactDAlice, faceAFace: null };
    ouvrirApp(recap([participant(1, "Alice", { impact: sans })], []));
    await ouvrirLeScoreDAlice();

    expect(screen.queryByRole("region", { name: "Face-à-face" })).not.toBeInTheDocument();
  });

  it("n'ouvre aucun panneau pour un joueur sans impact", async () => {
    const { router } = ouvrirApp(jeu());
    await screen.findByRole("list", { name: "Équipe B · Red side" });

    await userEvent.click(within(ligne("Bob")).getByText("Gold II"));

    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(router.state.location.pathname).toBe("/games/42");
    expect(within(ligne("Bob")).getByRole("link", { name: "Bob" })).toHaveAttribute("href", "/joueurs/2");
  });
});
