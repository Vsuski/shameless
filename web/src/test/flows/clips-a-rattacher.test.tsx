import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { Schemas } from "@/api/client";
import { json, mockApi, problem } from "@/test/api";
import { user } from "@/test/fixtures";
import { renderApp } from "@/test/render";

type Clip = Schemas["ClipDeLaListe"];

const game = (gameId: number, gameNumber: number, overrides: Partial<Schemas["GameDeLaListeDeClips"]> = {}): Schemas["GameDeLaListeDeClips"] => ({
  gameId,
  seriesId: 5,
  gameNumber,
  bestOf: 3,
  lanceeLe: "2026-10-17T12:00:00Z",
  scoreA: 1,
  scoreB: 0,
  ...overrides,
});

const clip = (id: number, overrides: Partial<Clip> = {}): Clip => ({
  id,
  gameId: null,
  rattachement: null,
  auteurNom: "Sam",
  auteurDiscordId: "111111111111111111",
  publieLe: "2026-10-17T13:30:00Z",
  nomFichier: "pentakill.mp4",
  contentType: "video/mp4",
  taille: 12_000_000,
  masqueDuFond: false,
  game: null,
  ...overrides,
});

const rattache = (id: number, g: Schemas["GameDeLaListeDeClips"], overrides: Partial<Clip> = {}) =>
  clip(id, { gameId: g.gameId, rattachement: "automatique", game: g, ...overrides });

const candidate = (
  gameId: number,
  gameNumber: number,
  lanceeLe: string,
  overrides: Partial<Schemas["GameCandidateDuClip"]> = {},
): Schemas["GameCandidateDuClip"] => ({
  gameId,
  seriesId: 5,
  gameNumber,
  bestOf: 3,
  lanceeLe,
  finieLe: null,
  scoreEquipeA: 1,
  scoreEquipeB: 1,
  auteurJouait: false,
  championDeLAuteur: null,
  auteurAGagne: null,
  plusProbable: false,
  joueurs: [],
  ...overrides,
});

/** Répond à GET /clips selon le filtre sansGame, comme l'API. */
const liste = (clips: () => Clip[]) => (request: Request) => {
  const sansGame = new URL(request.url).searchParams.get("sansGame");
  const items = clips().filter((c) => (sansGame == null ? true : (c.gameId == null) === (sansGame === "true")));
  return json({ items, total: items.length, page: 1, taille: 50 });
};

describe("Onglet Clips", () => {
  it("importe des vidéos de l'appareil, puis montre où les rattacher ; un refus dit quel fichier et pourquoi", async () => {
    const clips: Clip[] = [];
    // jsdom ne sait pas relire un formulaire envoyé : on regarde ce qui y est mis.
    const ajouts = vi.spyOn(FormData.prototype, "append");
    let envois = 0;
    mockApi({
      "GET /auth/me": user(),
      "GET /clips": liste(() => clips),
      "POST /clips": () => {
        if (++envois === 1) return problem(413, "Un clip ne dépasse pas 500 Mo.");
        clips.push(clip(90 + envois, { nomFichier: "penta.mp4" }));
        return json(clips.at(-1), 201);
      },
    });
    renderApp("/clips?vue=tous");
    const video = (nom: string) => new File(["x"], nom, { type: "video/mp4", lastModified: Date.parse("2026-10-17T20:00:00Z") });

    await userEvent.upload(await screen.findByLabelText("Vidéos à importer"), [video("lourd.mp4"), video("penta.mp4")]);

    expect(await screen.findByText("1 clip non importé")).toBeInTheDocument();
    expect(screen.getByText("lourd.mp4")).toBeInTheDocument();
    expect(screen.getByText("Un clip ne dépasse pas 500 Mo.")).toBeInTheDocument();
    expect(ajouts.mock.calls.slice(2)).toEqual([["fichier", expect.objectContaining({ name: "penta.mp4" })], ["filmeLe", "2026-10-17T20:00:00.000Z"]]);
    await userEvent.keyboard("{Escape}");

    await userEvent.upload(screen.getByLabelText("Vidéos à importer"), [video("penta.mp4")]);
    expect(await screen.findByRole("heading", { name: /À rattacher · 2 clips/ })).toBeInTheDocument();
  });

  it("range les clips par soirée puis par game avec son score, et met les clips sans game à rattacher en tête", async () => {
    const g1 = game(41, 1, { lanceeLe: "2026-10-16T12:00:00Z", scoreA: 0, scoreB: 1 });
    const g2 = game(42, 2);
    mockApi({
      "GET /auth/me": user(),
      "GET /clips": liste(() => [
        clip(7, { nomFichier: "orphelin.mp4", auteurNom: "Elio" }),
        rattache(1, g2, { nomFichier: "baron.mp4" }),
        rattache(2, g1, { nomFichier: "dragon.mp4" }),
      ]),
    });

    renderApp("/clips?vue=soiree");

    const aRattacher = await screen.findByRole("region", { name: /À rattacher/ });
    expect(within(aRattacher).getByRole("button", { name: "Lire le clip orphelin.mp4" })).toBeInTheDocument();
    const soiree17 = await screen.findByRole("region", { name: /17 octobre/ });
    const game2 = within(soiree17).getByRole("group", { name: "Série 5 · Game 2" });
    expect(within(game2).getByText("1 — 0")).toBeInTheDocument();
    expect(within(game2).getByRole("button", { name: "Lire le clip baron.mp4" })).toBeInTheDocument();
    const soiree16 = screen.getByRole("region", { name: /16 octobre/ });
    const game1 = within(soiree16).getByRole("group", { name: "Série 5 · Game 1" });
    expect(within(game1).getByText("0 — 1")).toBeInTheDocument();
    expect(aRattacher.compareDocumentPosition(soiree17) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("lit un clip dans une fenêtre, avec précédent, suivant et l'ouverture de sa game", async () => {
    const g2 = game(42, 2);
    mockApi({
      "GET /auth/me": user(),
      "GET /clips": liste(() => [
        rattache(1, g2, { nomFichier: "premier.mp4", auteurNom: "Mina" }),
        rattache(2, g2, { nomFichier: "second.mp4", auteurNom: "Léa" }),
      ]),
    });

    renderApp("/clips?vue=soiree");
    await userEvent.click(await screen.findByRole("button", { name: "Lire le clip premier.mp4" }));

    const lecteur = await screen.findByRole("dialog", { name: /^Clip de/ });
    expect(within(lecteur).getByText("Clip de Mina")).toBeInTheDocument();
    expect(lecteur.querySelector("video")).toHaveAttribute("src", "/api/clips/1/fichier");
    expect(within(lecteur).getByRole("link", { name: "Ouvrir la game" })).toHaveAttribute("href", "/games/42");

    await userEvent.click(within(lecteur).getByRole("button", { name: "Clip suivant" }));
    expect(within(lecteur).getByText("Clip de Léa")).toBeInTheDocument();
    expect(lecteur.querySelector("video")).toHaveAttribute("src", "/api/clips/2/fichier");
    expect(within(lecteur).getByRole("button", { name: "Clip suivant" })).toBeDisabled();

    await userEvent.click(within(lecteur).getByRole("button", { name: "Clip précédent" }));
    expect(within(lecteur).getByText("Clip de Mina")).toBeInTheDocument();
  });

  it("retire un clip de sa game depuis le lecteur : il passe dans À rattacher", async () => {
    let clips = [rattache(1, game(42, 2), { nomFichier: "baron.mp4" })];
    const api = mockApi({
      "GET /auth/me": user(),
      "GET /clips": liste(() => clips),
      "DELETE /clips/1/game": () => {
        clips = [clip(1, { nomFichier: "baron.mp4" })];
        return json(clips[0]);
      },
    });

    renderApp("/clips?vue=soiree");
    await userEvent.click(await screen.findByRole("button", { name: "Lire le clip baron.mp4" }));
    await userEvent.click(await screen.findByRole("button", { name: /Retirer de la game/i }));

    await vi.waitFor(() => expect(api.mock.calls.some(([r]) => r.method === "DELETE")).toBe(true));
    expect(await screen.findByRole("region", { name: /À rattacher/ })).toBeInTheDocument();
  });

  it("change la game d'un clip depuis le lecteur", async () => {
    let clips = [rattache(1, game(42, 2), { nomFichier: "baron.mp4" })];
    const api = mockApi({
      "GET /auth/me": user(),
      "GET /clips": liste(() => clips),
      "GET /clips/1/games-candidates": [candidate(43, 3, "2026-10-17T13:00:00Z")],
      "PUT /clips/1/game": async (request) => {
        const { gameId } = (await request.clone().json()) as { gameId: number };
        clips = [rattache(1, game(gameId, 3), { nomFichier: "baron.mp4", rattachement: "manuel" })];
        return json(clips[0]);
      },
    });

    renderApp("/clips?vue=soiree");
    await userEvent.click(await screen.findByRole("button", { name: "Lire le clip baron.mp4" }));
    await userEvent.click(await screen.findByRole("button", { name: "Changer de game" }));
    const fenetre = await screen.findByRole("dialog", { name: "À quelle game ce clip appartient-il ?" });
    await userEvent.click(await within(fenetre).findByRole("button", { name: /^Game 3/ }));
    await userEvent.click(within(fenetre).getByRole("button", { name: "Rattacher à la game n° 43" }));

    await vi.waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    const put = api.mock.calls.map(([r]) => r).find((r) => r.method === "PUT");
    expect(await put?.clone().json()).toEqual({ gameId: 43 });
  });

  it("met en avant la game la plus probable : on la choisit, puis on valide", async () => {
    let clips = [clip(7)];
    const api = mockApi({
      "GET /auth/me": user(),
      "GET /clips": liste(() => clips),
      "GET /clips/7/games-candidates": [
        candidate(43, 2, "2026-10-17T12:40:00Z", {
          finieLe: "2026-10-17T13:28:00Z",
          plusProbable: true,
          auteurJouait: true,
          championDeLAuteur: "Ahri",
          auteurAGagne: false,
        }),
        candidate(42, 1, "2026-10-17T12:00:00Z", { finieLe: "2026-10-17T12:35:00Z", auteurJouait: true, auteurAGagne: true }),
      ],
      "PUT /clips/7/game": async (request) => {
        const { gameId } = (await request.clone().json()) as { gameId: number };
        clips = [rattache(7, game(gameId, 2), { rattachement: "manuel" })];
        return json(clips[0]);
      },
    });

    renderApp("/clips?vue=soiree");
    await userEvent.click(await screen.findByRole("button", { name: "Rattacher pentakill.mp4" }));
    const fenetre = await screen.findByRole("dialog", { name: "À quelle game ce clip appartient-il ?" });

    const probable = await within(fenetre).findByRole("region", { name: /Le plus probable/ });
    expect(within(probable).getByText(/finie 2 min avant le clip/)).toBeInTheDocument();
    const ligne = within(probable).getByRole("button", { name: /^Game 2/ });
    expect(within(ligne).getByText(/Sam en Ahri/)).toBeInTheDocument();
    expect(within(ligne).getByText("Défaite")).toBeInTheDocument();
    expect(within(fenetre).getByRole("button", { name: /^Game 1/ })).toHaveTextContent("Victoire");
    expect(within(fenetre).getByRole("searchbox", { name: "Chercher une game" })).toBeInTheDocument();
    const valider = within(fenetre).getByRole("button", { name: "Rattacher" });
    expect(valider).toBeDisabled();

    await userEvent.click(ligne);
    expect(ligne).toHaveAttribute("aria-pressed", "true");
    expect(api.mock.calls.some(([r]) => r.method === "PUT")).toBe(false);
    await userEvent.click(within(fenetre).getByRole("button", { name: "Rattacher à la game n° 43" }));

    expect(await screen.findByText(/Tout est rattaché/)).toBeInTheDocument();
    const put = api.mock.calls.map(([r]) => r).find((r) => r.method === "PUT");
    expect(put?.url).toMatch(/\/api\/clips\/7\/game$/);
    expect(await put?.clone().json()).toEqual({ gameId: 43 });
  });

  it("range les games par soirée puis par Série, seule la plus récente soirée dépliée", async () => {
    mockApi({
      "GET /auth/me": user(),
      "GET /clips": liste(() => [clip(7)]),
      "GET /clips/7/games-candidates": [
        candidate(43, 1, "2026-10-17T12:40:00Z", { seriesId: 6, bestOf: 1, scoreEquipeA: 1, scoreEquipeB: 0 }),
        candidate(42, 2, "2026-10-16T20:00:00Z", { scoreEquipeA: 2, scoreEquipeB: 0 }),
      ],
    });

    renderApp("/clips?vue=soiree");
    await userEvent.click(await screen.findByRole("button", { name: "Rattacher pentakill.mp4" }));
    const fenetre = await screen.findByRole("dialog", { name: "À quelle game ce clip appartient-il ?" });

    const recente = (await within(fenetre).findByText(/Soirée du 17 octobre/)).closest("details");
    const veille = within(fenetre).getByText(/Soirée du 16 octobre/).closest("details");
    expect(recente).toHaveAttribute("open");
    expect(veille).not.toHaveAttribute("open");
    expect(within(recente as HTMLElement).getByText("Série #6 · BO1 · 1-0")).toBeInTheDocument();
    expect(within(veille as HTMLElement).getByText("Série #5 · BO3 · 2-0")).toBeInTheDocument();
  });

  it("cherche par joueur de la game, par champion ou par n° de game", async () => {
    const joueurs = (prenom: string, championId: string) => [
      { prenom, championId },
      { prenom: "Elio", championId: "Garen" },
    ];
    mockApi({
      "GET /auth/me": user(),
      "GET /clips": liste(() => [clip(7)]),
      "GET /clips/7/games-candidates": [
        candidate(46, 6, "2026-10-17T13:00:00Z", { joueurs: joueurs("Thomas", "Jinx") }),
        candidate(45, 5, "2026-10-17T12:50:00Z", { joueurs: joueurs("Mina", "Lux") }),
        candidate(44, 4, "2026-10-17T12:40:00Z", { joueurs: joueurs("Thomas", "Thresh") }),
        candidate(43, 3, "2026-10-17T12:30:00Z", { joueurs: joueurs("Léa", "Ahri") }),
        candidate(42, 2, "2026-10-17T12:20:00Z", { joueurs: joueurs("Léa", "Ahri") }),
        candidate(41, 1, "2026-10-17T12:10:00Z", { joueurs: joueurs("Léa", "Ahri") }),
      ],
    });

    renderApp("/clips?vue=soiree");
    await userEvent.click(await screen.findByRole("button", { name: "Rattacher pentakill.mp4" }));
    const fenetre = await screen.findByRole("dialog", { name: "À quelle game ce clip appartient-il ?" });
    const chercher = await within(fenetre).findByRole("searchbox", { name: "Chercher une game" });
    const games = () => within(fenetre).queryAllByRole("button", { name: /^Game \d/ }).map((b) => b.getAttribute("data-game"));

    await userEvent.type(chercher, "thomas");
    expect(games()).toEqual(["46", "44"]);

    await userEvent.clear(chercher);
    await userEvent.type(chercher, "lux");
    expect(games()).toEqual(["45"]);

    await userEvent.clear(chercher);
    await userEvent.type(chercher, "lea");
    expect(games()).toEqual(["43", "42", "41"]);

    await userEvent.clear(chercher);
    await userEvent.type(chercher, "42");
    expect(games()).toEqual(["42"]);

    await userEvent.clear(chercher);
    await userEvent.type(chercher, "personne");
    expect(within(fenetre).getByText("Aucune game ne correspond.")).toBeInTheDocument();
  });

  it("rattache à une game donnée par son n°, derrière « Pas dans la liste ? »", async () => {
    mockApi({
      "GET /auth/me": user(),
      "GET /clips": liste(() => [clip(7)]),
      "GET /clips/7/games-candidates": [candidate(43, 2, "2026-10-17T12:40:00Z")],
    });

    renderApp("/clips?vue=soiree");
    await userEvent.click(await screen.findByRole("button", { name: "Rattacher pentakill.mp4" }));
    const fenetre = await screen.findByRole("dialog", { name: "À quelle game ce clip appartient-il ?" });
    await within(fenetre).findByRole("button", { name: /^Game 2/ });
    expect(within(fenetre).queryByLabelText("N° de game")).not.toBeInTheDocument();

    await userEvent.click(within(fenetre).getByRole("button", { name: /Pas dans la liste/ }));
    expect(within(fenetre).getByLabelText("N° de game")).toHaveFocus();
    await userEvent.keyboard("12");

    expect(within(fenetre).getByRole("button", { name: "Rattacher à la game n° 12" })).toBeEnabled();
  });

  it("sans game proposée, ouvre d'office le n° de game et rattache", async () => {
    let clips = [clip(7)];
    const api = mockApi({
      "GET /auth/me": user(),
      "GET /clips": liste(() => clips),
      "GET /clips/7/games-candidates": [],
      "PUT /clips/7/game": () => {
        clips = [rattache(7, game(12, 1), { rattachement: "manuel" })];
        return json(clips[0]);
      },
    });

    renderApp("/clips?vue=soiree");
    await userEvent.click(await screen.findByRole("button", { name: "Rattacher pentakill.mp4" }));
    const fenetre = await screen.findByRole("dialog", { name: "À quelle game ce clip appartient-il ?" });
    expect(await within(fenetre).findByText(/Aucune game lancée la veille ou le jour de ce clip/)).toBeInTheDocument();
    await userEvent.type(within(fenetre).getByLabelText("N° de game"), "12");
    await userEvent.click(within(fenetre).getByRole("button", { name: "Rattacher à la game n° 12" }));

    await vi.waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    const put = api.mock.calls.map(([r]) => r).find((r) => r.method === "PUT");
    expect(await put?.clone().json()).toEqual({ gameId: 12 });
  });

  it("dit quand il n'y a aucun clip, avec le mode d'emploi", async () => {
    mockApi({ "GET /auth/me": user(), "GET /clips": liste(() => []) });

    renderApp("/clips?vue=soiree");

    expect(await screen.findByText("Aucun clip pour l'instant")).toBeInTheDocument();
    expect(screen.getByText(/#clips/)).toBeInTheDocument();
    expect(screen.queryByText(/Tout est rattaché/)).not.toBeInTheDocument();
  });

  it("dit quand tout est rattaché", async () => {
    mockApi({ "GET /auth/me": user(), "GET /clips": liste(() => [rattache(1, game(42, 2))]) });

    renderApp("/clips?vue=soiree");

    expect(await screen.findByText("Tout est rattaché")).toBeInTheDocument();
    expect(screen.queryByRole("region", { name: /À rattacher/ })).not.toBeInTheDocument();
    expect(screen.queryByText("Aucun clip pour l'instant")).not.toBeInTheDocument();
  });

  it("s'ouvre depuis les Soirées", async () => {
    mockApi({ "GET /auth/me": user(), "GET /clips": liste(() => []) });

    renderApp("/historique");

    expect(await screen.findByRole("link", { name: "Tous les clips" })).toHaveAttribute("href", "/clips");
  });
});
