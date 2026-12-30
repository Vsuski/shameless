import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { Schemas } from "@/api/client";
import { json, mockApi } from "@/test/api";
import { preparation, user } from "@/test/fixtures";
import { renderApp } from "@/test/render";

type Participant = Schemas["GameParticipantDto"];

const participant = (playerId: number, prenom: string): Participant => ({
  playerId,
  prenom,
  riotId: `${prenom}#EUW`,
  avatarUrl: null,
  isPlacement: false,
  rankTier: null,
  rankDivision: null,
  cost: 3,
  role: null,
});

const equipeA = [participant(1, "Aldric"), participant(2, "Kuro")];
const equipeB = [participant(3, "Mina"), participant(4, "Elio")];

const serie = (overrides: Partial<Schemas["SeriesResponse"]> = {}): Schemas["SeriesResponse"] => ({
  seriesId: 11,
  soireeId: 7,
  format: 3,
  fearless: true,
  modeDeDraft: "Tournament",
  outcome: "EnCours",
  winningTeam: null,
  teamAWins: 1,
  teamBWins: 0,
  teamA: equipeA,
  teamB: equipeB,
  capitaineA: null,
  capitaineB: null,
  games: [
    {
      id: 21,
      status: "completed",
      teamASide: "blue",
      teamBSide: "red",
      winner: "A",
      teamA: equipeA,
      teamB: equipeB,
      riotMatchId: null,
      championsJoues: [],
      rapportEnRevue: null,
      startedAt: null,
    },
    {
      id: 22,
      status: "pending",
      teamASide: "red",
      teamBSide: "blue",
      winner: null,
      teamA: equipeA,
      teamB: equipeB,
      riotMatchId: null,
      championsJoues: [],
      rapportEnRevue: null,
      startedAt: null,
    },
  ],
  preparation: preparation(),
  ...overrides,
});

const soireeOuverte = (picker: Schemas["PickerResponse"] | null = null): Schemas["OpenSoireeResponse"] => ({
  soiree: { id: 7, status: "Open", openedAt: "2026-10-16T19:04:00Z", closedAt: null, picker },
});

const pickerEnDraft: Schemas["PickerResponse"] = {
  players: Array.from({ length: 10 }, (_, i) => participant(i + 1, `J${i + 1}`)),
  methode: "Draft",
  variante: null,
  teamA: equipeA,
  teamB: [participant(3, "Mina")],
  teamACost: 6,
  teamBCost: 3,
  ecartCost: 3,
  canValidate: false,
  capitaineA: 1,
  capitaineB: 3,
  premierPick: "A",
  picks: [],
  equipeAuTrait: "B",
};

describe("Soirée", () => {
  it("offers a big button to open a Soirée when none is open", async () => {
    const fetch = mockApi({
      "GET /auth/me": user(),
      "GET /soirees/open": { soiree: null },
      "POST /soirees": json(soireeOuverte().soiree),
    });
    renderApp("/soiree");

    await userEvent.click(await screen.findByRole("button", { name: "Ouvrir une soirée" }));

    expect(fetch.mock.calls.some(([r]) => r.method === "POST" && r.url.endsWith("/api/soirees"))).toBe(true);
  });

  it("shows the current Série face to face with its score and a link to its game", async () => {
    mockApi({
      "GET /auth/me": user(),
      "GET /soirees/open": soireeOuverte(),
      "GET /soirees/7/series": { series: [serie()] },
    });
    renderApp("/soiree");

    const face = await screen.findByRole("region", { name: "Série en cours" });
    expect(within(face).getByText("Série 1")).toBeInTheDocument();
    expect(within(face).getByText("Game 2 en cours")).toBeInTheDocument();
    expect(within(face).getByText("BO3")).toBeInTheDocument();
    expect(within(face).getByText("Fearless")).toBeInTheDocument();
    expect(within(face).getByText("Aldric")).toBeInTheDocument();
    expect(within(face).getByText("Elio")).toBeInTheDocument();
    expect(within(face).getByLabelText("Score de la série")).toHaveTextContent("1 – 0");
    expect(within(face).getByRole("link", { name: "Voir la game 2" })).toHaveAttribute("href", "/games/22");
  });

  it("shows who bet what on the next game, before it starts", async () => {
    mockApi({
      "GET /auth/me": user(),
      "GET /soirees/open": soireeOuverte(),
      "GET /soirees/7/series": { series: [serie()] },
      "GET /series/11/pronostics": {
        seriesId: 11,
        gameNumber: 2,
        pronostics: [
          {
            pronostiqueurDiscordId: "900000000000000001",
            pronostiqueurNom: "Kiki",
            pronostiqueurAvatarUrl: null,
            equipeGagnante: { equipe: "A", correct: null },
            dofd: { playerId: 4, prenom: "Elio", correct: null, avatarUrl: null },
          },
        ],
      },
    });
    renderApp("/soiree");

    const kiki = await screen.findByRole("group", { name: "Pronostic de Kiki" });
    expect(kiki).toHaveTextContent("Vainqueur : Équipe A · LA GROSSE MERDE : Elio");
    expect(screen.getByRole("heading", { name: "Pronostics de la game 2" })).toBeInTheDocument();
  });

  it("keeps every link of the running Série at hand, even during a game", async () => {
    mockApi({
      "GET /auth/me": user(),
      "GET /soirees/open": soireeOuverte(),
      "GET /soirees/7/series": { series: [serie()] },
      "GET /series/11/liens": {
        seriesId: 11,
        lienCapitaineA: "secret-a",
        lienCapitaineB: "secret-b",
        lienSpectateur: "secret-spectateur",
        dmA: { etat: "en_cours", capitaine: "Aldric" },
        dmB: { etat: "en_cours", capitaine: "Mina" },
        capitaineARejointLe: null,
        capitaineBRejointLe: null,
        capitaineAPretLe: null,
        capitaineBPretLe: null,
      },
    });
    renderApp("/soiree");

    const liens = await screen.findByRole("region", { name: "Liens de la série" });
    const origine = window.location.origin;
    expect(await within(liens).findByLabelText("Lien capitaine de l'Équipe A")).toHaveValue(`${origine}/draft/capitaine/secret-a`);
    expect(within(liens).getByLabelText("Lien capitaine de l'Équipe B")).toHaveValue(`${origine}/draft/capitaine/secret-b`);
    expect(within(liens).getByLabelText("Lien spectateur")).toHaveValue(`${origine}/draft/spectateur/secret-spectateur`);
    expect(within(liens).getByRole("heading", { name: "Companion" })).toBeInTheDocument();
  });

  it("resumes the Picker and says how far it got", async () => {
    mockApi({
      "GET /auth/me": user(),
      "GET /soirees/open": soireeOuverte(pickerEnDraft),
      "GET /soirees/7/series": { series: [] },
    });
    renderApp("/soiree");

    expect(await screen.findByText("Déjà commencé : Draft, 3 joueurs sur 10 choisis.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Reprendre les équipes" })).toHaveAttribute("href", "/soiree/picker");
  });

  it("lists the unfolding of the Séries", async () => {
    mockApi({
      "GET /auth/me": user(),
      "GET /soirees/open": soireeOuverte(),
      "GET /soirees/7/series": {
        series: [serie({ seriesId: 10, format: 1, outcome: "Gagnee", winningTeam: "A", games: [] }), serie()],
      },
    });
    renderApp("/soiree");

    const deroule = await screen.findByRole("list", { name: "Déroulé de la soirée" });
    expect(within(deroule).getAllByRole("listitem").map((li) => li.textContent)).toEqual([
      expect.stringContaining("Série 1BO1, "),
      expect.stringContaining("Série 2BO3, "),
    ]);
  });

  it("closes the Soirée only after confirmation", async () => {
    const fetch = mockApi({
      "GET /auth/me": user(),
      "GET /soirees/open": soireeOuverte(),
      "GET /soirees/7/series": { series: [] },
      "POST /soirees/7/close": json({}),
    });
    const confirm = vi.fn();
    vi.stubGlobal("confirm", confirm);
    renderApp("/soiree");
    const fermer = () => fetch.mock.calls.filter(([r]) => r.url.endsWith("/soirees/7/close"));

    await userEvent.click(await screen.findByRole("button", { name: "Fermer la soirée" }));
    const fenetre = await screen.findByRole("dialog", { name: "Fermer la soirée ?" });
    expect(within(fenetre).getByText(/Aucune série n'est en cours/)).toBeInTheDocument();
    await userEvent.click(within(fenetre).getByRole("button", { name: "Annuler" }));
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(fermer()).toHaveLength(0);

    await userEvent.click(screen.getByRole("button", { name: "Fermer la soirée" }));
    await userEvent.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Fermer la soirée" }));
    await vi.waitFor(() => expect(fermer()).toHaveLength(1));
    expect(confirm).not.toHaveBeenCalled();
  });

  it("stops the running Série before closing the Soirée", async () => {
    const fetch = mockApi({
      "GET /auth/me": user(),
      "GET /soirees/open": soireeOuverte(),
      "GET /soirees/7/series": { series: [serie({ seriesId: 3, games: [] })] },
      "POST /series/3/stop": json({ arret: "Annulee" }),
      "POST /soirees/7/close": json({}),
    });
    renderApp("/soiree");

    await userEvent.click(await screen.findByRole("button", { name: "Fermer la soirée" }));
    const fenetre = await screen.findByRole("dialog", { name: "Fermer la soirée ?" });
    expect(within(fenetre).getByText(/elle sera effacée/)).toBeInTheDocument();
    await userEvent.click(within(fenetre).getByRole("button", { name: "Fermer la soirée" }));

    const envois = () => fetch.mock.calls.filter(([r]) => r.method === "POST").map(([r]) => new URL(r.url).pathname);
    await vi.waitFor(() => expect(envois()).toHaveLength(2));
    expect(envois()[0]).toMatch(/series\/3\/stop$/);
    expect(envois()[1]).toMatch(/soirees\/7\/close$/);
  });

  it("shows a dedicated screen when the Soirée closed by itself during a Picker", async () => {
    const fetch = mockApi({
      "GET /auth/me": user(),
      "GET /soirees/open": { soiree: null },
      "POST /soirees": json(soireeOuverte().soiree),
    });
    renderApp("/soiree/picker");

    expect(await screen.findByRole("heading", { name: "La soirée s'est fermée" })).toBeInTheDocument();
    await userEvent.click(screen.getByRole("button", { name: "Ouvrir une nouvelle soirée" }));

    expect(fetch.mock.calls.some(([r]) => r.method === "POST" && r.url.endsWith("/api/soirees"))).toBe(true);
  });
});
