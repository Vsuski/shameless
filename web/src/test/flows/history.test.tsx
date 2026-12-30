import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { Schemas } from "@/api/client";
import { json, mockApi } from "@/test/api";
import { ORIGINE_VIDE, player, STATS_VIDES, user } from "@/test/fixtures";
import { corps } from "@/test/modifier-game";
import { renderApp } from "@/test/render";

const team = (premierId: number, ...prenoms: string[]): Schemas["GameHistoryParticipantDto"][] =>
  prenoms.map((prenom, i) => ({
    prenom,
    riotId: `${prenom}#EUW`,
    avatarUrl: null,
    rankTier: "GOLD",
    rankDivision: 2,
    cost: 3,
    playerId: premierId + i,
    championId: null,
    stats: null,
    performance: null,
    champsCorriges: [], details: null, place: null, badge: null, impact: null,
    ...ORIGINE_VIDE,
  }));

const game = (id: number, winner: "A" | "B" | null, teamASide: "blue" | "red"): Schemas["GameHistoryResponse"] => ({
  id,
  seriesId: 5,
  playedAt: "2026-10-03T20:30:00Z",
  modifieeParAdminLe: null,
  teamASide,
  teamBSide: teamASide === "blue" ? "red" : "blue",
  winner,
  riotMatchId: null,
  match: null,
  teamA: team(1, "Alice", "Bob"),
  teamB: team(3, "Chloé", "Dan"),
  dofd: [],
});

const october: Schemas["GameHistoryListResponse"] = {
  games: [
    {
      seriesId: 5,
      format: 3,
      playedAt: "2026-10-03T20:00:00Z",
      outcome: "Gagnee",
      winningTeam: "A",
      games: [game(11, "A", "blue"), game(12, "B", "red"), game(13, "A", "red")],
    },
    {
      seriesId: 6,
      format: 5,
      playedAt: "2026-10-03T22:00:00Z",
      outcome: "Interrompue",
      winningTeam: null,
      games: [{ ...game(14, "B", "blue"), seriesId: 6 }],
    },
  ],
};

afterEach(() => vi.useRealTimers());

describe("Historique", () => {
  it("montre le MVP de la soirée sur le champion de sa meilleure game, dans la bulle comme en tête", async () => {
    // Alice est MVP des games 11 et 13 : Orianna notée 81, Fizz notée 93. Dan ne l'est qu'une fois, mieux noté.
    const mvp = (g: Schemas["GameHistoryResponse"], id: number, championId: string, note: number) => {
      const marque = (p: Schemas["GameHistoryParticipantDto"]) =>
        p.playerId === id
          ? { ...p, championId, badge: "MeilleurePerf" as const, performance: { note, role: null, sourceDuRole: "Inconnu" as const, categories: [], adversaire: null, noteOrigine: null } }
          : p;
      return { ...g, teamA: g.teamA.map(marque), teamB: g.teamB.map(marque) };
    };
    const serie = october.games[0]!;
    mockApi({
      "GET /auth/me": user(),
      "GET /games/history/2026/10": {
        games: [{ ...serie, games: [mvp(game(11, "A", "blue"), 1, "Orianna", 81), mvp(game(12, "B", "red"), 4, "Zed", 97), mvp(game(13, "A", "red"), 1, "Fizz", 93)] }],
      },
    });
    const { container } = renderApp("/historique?annee=2026&mois=10");

    const bulle = await screen.findByRole("button", { name: /3 octobre, 3 games/ });
    expect(bulle.innerHTML).toContain("Fizz");
    expect(container.querySelector("header.scene img")).toHaveAttribute("src", expect.stringContaining("Fizz"));
    expect(screen.getByText("MVP, 2 fois")).toBeInTheDocument();
  });

  it("laisse un administrateur changer l'ordre des games d'une Série", async () => {
    const fetchMock = mockApi({
      "GET /auth/me": user({ isAdmin: true }),
      "GET /games/history/2026/10": { games: [october.games[0]!] },
      "PUT /series/5/ordre": {},
    });
    renderApp("/historique?annee=2026&mois=10");

    await userEvent.click(await screen.findByRole("button", { name: "Changer l'ordre" }));
    expect(screen.getByRole("button", { name: "Enregistrer" })).toBeDisabled();
    await userEvent.click(screen.getByRole("button", { name: "Monter la game 3" }));
    await userEvent.click(screen.getByRole("button", { name: "Monter la game 2" }));
    await userEvent.click(screen.getByRole("button", { name: "Enregistrer" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(JSON.parse(await corps(fetchMock, "PUT", "/series/5/ordre"))).toEqual({ games: [13, 11, 12] });
  });

  it("shows the series of the month with their teams, score and winners", async () => {
    mockApi({ "GET /auth/me": user(), "GET /games/history/2026/10": october });

    renderApp("/historique?annee=2026&mois=10");

    expect(await screen.findByRole("heading", { name: "Octobre 2026" })).toBeInTheDocument();
    const series = await screen.findByRole("article", { name: "Série BO3" });
    expect(within(series).getByLabelText("Score de la série")).toHaveTextContent("2 – 1");
    expect(within(series).getByText("Gagnée par l'Équipe A")).toBeInTheDocument();
    const interrompue = screen.getByRole("article", { name: "Série BO5" });
    expect(within(interrompue).getByText("Interrompue")).toBeInTheDocument();

    const games = within(series).getAllByRole("listitem");
    expect(games).toHaveLength(3);
    expect(within(games[0]!).getByText("Équipe A gagne")).toBeInTheDocument();
    expect(within(games[1]!).getByText("Équipe B gagne")).toBeInTheDocument();
    expect(within(games[2]!).getByText("Équipe A gagne")).toBeInTheDocument();
    expect(within(games[1]!).getByRole("group", { name: "Équipe A · Red side" })).toHaveTextContent("Alice");
    expect(within(games[1]!).getByRole("link", { name: /Game 2/ })).toHaveAttribute("href", "/games/12");
  });

  it("range chaque équipe Top, Jungle, Mid, ADC, Support d'après le rôle joué, avec son icône", async () => {
    const positions = ["Top", "Jungle", null, "Mid", "Support"] as const;
    const desordre = team(1, "Charles", "Fares", "Qao", "Thomas", "Zoubir").map((p, i) => ({
      ...p,
      stats: positions[i] ? { ...STATS_VIDES, position: positions[i] } : null,
    }));
    const unique: Schemas["GameHistoryListResponse"] = {
      games: [{ ...october.games[0]!, games: [{ ...game(11, "A", "blue"), teamA: desordre }] }],
    };
    mockApi({ "GET /auth/me": user(), "GET /games/history/2026/10": unique });

    renderApp("/historique?annee=2026&mois=10");

    const equipe = await screen.findByRole("group", { name: "Équipe A · Blue side" });
    const lignes = within(equipe).getAllByTestId("joueur-de-game");
    const noms = lignes.map((l) => ["Charles", "Fares", "Qao", "Thomas", "Zoubir"].find((n) => l.textContent?.endsWith(n)));
    expect(noms).toEqual(["Charles", "Fares", "Thomas", "Zoubir", "Qao"]);
    expect(within(lignes[2]!).getByRole("img", { name: "Mid" })).toBeInTheDocument();
    expect(within(lignes[4]!).queryByRole("img", { name: /^(Top|Jungle|Mid|ADC|Support)$/ })).not.toBeInTheDocument();
  });

  it("montre le champion joué avec son skin, et jamais le champion favori quand il est inconnu", async () => {
    const [alice, bob, chloe] = team(1, "Alice", "Bob", "Chloé");
    const teamA = [{ ...alice!, championId: "Zed", skin: 13 }, { ...bob!, championId: "Zed", skin: null }, { ...chloe!, championId: null }];
    mockApi({
      "GET /auth/me": user(),
      "GET /players": [player({ id: 3, prenom: "Chloé", championFavori: "Ahri" })],
      "GET /games/history/2026/10": { games: [{ ...october.games[0]!, games: [{ ...game(11, "A", "blue"), teamA }] }] },
    });

    renderApp("/historique?annee=2026&mois=10");

    const equipe = await screen.findByRole("group", { name: "Équipe A · Blue side" });
    const images = within(equipe).getAllByTestId("joueur-de-game").map((l) => l.querySelector("img.portrait")?.getAttribute("src"));
    expect(images).toEqual([expect.stringMatching(/Zed_13\.jpg$/), expect.stringMatching(/Zed_0\.jpg$/), undefined]);
  });

  it("laisse un admin compléter une Série interrompue avec plusieurs rapports, dans l'ordre joué", async () => {
    const fetch = mockApi({
      "GET /auth/me": user({ isAdmin: true, role: "Administrateur" }),
      "GET /games/history/2026/10": october,
      "POST /series/6/games-importees": json({}),
    });
    renderApp("/historique?annee=2026&mois=10");
    expect(within(await screen.findByRole("article", { name: "Série BO3" })).queryByRole("button", { name: "Ajouter des games" })).not.toBeInTheDocument();

    await userEvent.click(within(screen.getByRole("article", { name: "Série BO5" })).getByRole("button", { name: "Ajouter des games" }));
    const fichier = (nom: string, fin: number) => new File([JSON.stringify({ riotMatchId: nom, donnees: { endOfGameTimestamp: fin } })], `${nom}.json`);
    await userEvent.upload(screen.getByLabelText("Fichiers de rapport"), [fichier("EUW1_3", 3000), fichier("EUW1_2", 2000)]);
    await userEvent.click(screen.getByRole("button", { name: "Ajouter 2 games" }));

    const bilan = await screen.findByRole("list", { name: "Résultat de l'ajout" });
    expect(within(bilan).getAllByRole("listitem").map((l) => l.textContent)).toEqual(["EUW1_2.json : ajoutée", "EUW1_3.json : ajoutée"]);
    expect(fetch.mock.calls.filter(([r]) => r.url.endsWith("/series/6/games-importees"))).toHaveLength(2);
  });

  it("ouvre la game d'un clic n'importe où dans son bloc", async () => {
    mockApi({ "GET /auth/me": user(), "GET /games/history/2026/10": october });

    renderApp("/historique?annee=2026&mois=10");

    const series = await screen.findByRole("article", { name: "Série BO3" });
    const bloc = within(series).getAllByRole("listitem")[1]!;
    const lien = within(bloc).getByRole("link", { name: /Game 2/ });
    expect(within(bloc).getAllByRole("link")).toHaveLength(1);
    expect(lien).toHaveTextContent("Équipe B gagne");
    expect(lien).toHaveTextContent("Alice");

    await userEvent.click(within(lien).getByText("Dan"));

    await waitFor(() => expect(screen.queryByRole("heading", { name: "Octobre 2026" })).not.toBeInTheDocument());
  });

  it("rend le bloc de game atteignable au clavier", async () => {
    mockApi({ "GET /auth/me": user(), "GET /games/history/2026/10": october });

    renderApp("/historique?annee=2026&mois=10");

    const lien = await screen.findAllByRole("link", { name: /Game 1/ });
    lien[0]!.focus();
    expect(lien[0]).toHaveFocus();
  });

  it("montre LA GROSSE MERDE élue de chaque game", async () => {
    mockApi({
      "GET /auth/me": user(),
      "GET /games/history/2026/10": {
        games: [
          {
            seriesId: 5,
            format: 1,
            playedAt: "2026-10-03T20:00:00Z",
            outcome: "Gagnee",
            winningTeam: "A",
            games: [{ ...game(11, "A", "blue"), dofd: [4] }],
          },
        ],
      },
    });

    renderApp("/historique?annee=2026&mois=10");

    const equipeA = await screen.findByRole("group", { name: "Équipe A · Blue side" });
    expect(within(equipeA).queryByText("LA GROSSE MERDE")).not.toBeInTheDocument();
    const equipeB = screen.getByRole("group", { name: "Équipe B · Red side" });
    expect(within(equipeB).getByText("Dan").parentElement).toHaveTextContent("LA GROSSE MERDE");
  });

  it("navigates from month to month", async () => {
    const fetch = mockApi({
      "GET /auth/me": user(),
      "GET /games/history/2026/10": october,
      "GET /games/history/2026/9": { games: [] },
    });

    renderApp("/historique?annee=2026&mois=10");

    await userEvent.click(await screen.findByRole("link", { name: "Mois précédent" }));

    expect(await screen.findByRole("heading", { name: "Septembre 2026" })).toBeInTheDocument();
    expect(await screen.findByText("Aucune game ce mois-ci")).toBeInTheDocument();
    expect(fetch.mock.calls.some(([r]) => r.url.endsWith("/api/games/history/2026/9"))).toBe(true);
    expect(screen.getByRole("link", { name: "Mois suivant" })).toBeInTheDocument();
  });

  it("stops at the current month", async () => {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-10-18T12:00:00"));
    mockApi({ "GET /auth/me": user(), "GET /games/history/2026/10": october });

    renderApp("/historique?annee=2026&mois=10");

    await screen.findByRole("heading", { name: "Octobre 2026" });
    expect(screen.queryByRole("link", { name: "Mois suivant" })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Mois suivant" })).toBeDisabled();
    expect(screen.getByRole("link", { name: "Mois précédent" })).toBeInTheDocument();
  });

  it("marks the played days of the calendar with their number of games", async () => {
    mockApi({ "GET /auth/me": user(), "GET /games/history/2026/10": october });

    renderApp("/historique?annee=2026&mois=10");

    const calendrier = await screen.findByRole("group", { name: "Calendrier d'octobre 2026" });
    expect(within(calendrier).getByRole("button", { name: "3 octobre, 4 games" })).toHaveTextContent("4");
    expect(within(calendrier).queryByRole("button", { name: /^4 octobre/ })).not.toBeInTheDocument();
  });

  it("lists the series of the selected day with a link to each game", async () => {
    mockApi({
      "GET /auth/me": user(),
      "GET /games/history/2026/10": {
        games: [
          { ...october.games[0]!, games: [game(11, "A", "blue")] },
          {
            seriesId: 0,
            format: 1,
            playedAt: "2026-10-10T20:00:00Z",
            outcome: null,
            winningTeam: null,
            games: [{ ...game(20, "B", "blue"), seriesId: 0, playedAt: "2026-10-10T20:00:00Z" }],
          },
        ],
      },
    });

    renderApp("/historique?annee=2026&mois=10");

    // Par défaut : le dernier jour joué (le 10, game hors série).
    expect(await screen.findByRole("article", { name: "Games hors série" })).toBeInTheDocument();
    expect(screen.queryByRole("article", { name: "Série BO3" })).not.toBeInTheDocument();

    await userEvent.click(screen.getByRole("button", { name: "3 octobre, 1 game" }));

    const serie = await screen.findByRole("article", { name: "Série BO3" });
    expect(within(serie).getByRole("link", { name: /Game 1/ })).toHaveAttribute("href", "/games/11");
    expect(screen.queryByRole("article", { name: "Games hors série" })).not.toBeInTheDocument();
  });
});
