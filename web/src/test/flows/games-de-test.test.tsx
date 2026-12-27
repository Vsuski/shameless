import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { json, mockApi, problem } from "@/test/api";
import { user } from "@/test/fixtures";
import { base, recap } from "@/test/modifier-game";
import { renderApp } from "@/test/render";

const enAttente = { id: 5, statut: "EnAttente", prenom: "Thomas", riotId: "Thomas#EUW", companionVuIlYASecondes: null, lienPublic: null };

describe("Administration : games de test", () => {
  it("lance une game de test depuis l'onglet Tests et attend le Companion", async () => {
    const fetchMock = mockApi({
      ...base(),
      "GET /tests": [{ id: 4, lanceeLe: "2026-12-26T20:14:00Z", prenom: "Thomas", statut: "Recue", dureeSecondes: 1491, championId: "Ahri", publique: false }],
      "POST /tests": enAttente,
      "GET /tests/5": enAttente,
    });
    renderApp("/administration?onglet=tests");

    expect(await screen.findByText("Privée")).toBeInTheDocument();
    await userEvent.click(screen.getByRole("button", { name: "Nouvelle game de test" }));

    expect(await screen.findByRole("heading", { name: "En attente du Companion" })).toBeInTheDocument();
    expect(fetchMock.mock.calls.some(([r]) => r.method === "POST" && new URL(r.url).pathname === "/api/tests")).toBe(true);
  });

  it("dit quand le Companion est là", async () => {
    mockApi({ ...base(), "GET /tests/5": { ...enAttente, companionVuIlYASecondes: 3 } });
    renderApp("/tests/5");

    expect(await screen.findByRole("heading", { name: "Companion détecté" })).toBeInTheDocument();
    expect(screen.getByText(/vu il y a 3 s/)).toBeInTheDocument();
  });

  it("montre la game reçue sur la page d'une game, sans votes ni correction", async () => {
    mockApi({
      ...base(),
      "GET /tests/3": { ...enAttente, id: 3, statut: "Recue", companionVuIlYASecondes: 2 },
      "GET /tests/3/recap": recap({ id: -3, seriesId: null }),
    });
    renderApp("/tests/3");

    expect(await screen.findByRole("heading", { name: "Game de test #3" })).toBeInTheDocument();
    expect(screen.getByText(/ne compte nulle part/)).toBeInTheDocument();
    expect(screen.getByRole("tab", { name: /Replay/ })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Modifier la game" })).not.toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: /vote/i })).not.toBeInTheDocument();
  });

  it("se rend publique, donne un lien à copier, puis redevient privée", async () => {
    let lienPublic: string | null = null;
    mockApi({
      ...base(),
      "GET /tests/3": () => json({ ...enAttente, id: 3, statut: "Recue", lienPublic }),
      "GET /tests/3/recap": recap({ id: -3, seriesId: null }),
      "PUT /tests/3/lien-public": () => {
        lienPublic = "secret";
        return new Response(null, { status: 204 });
      },
      "DELETE /tests/3/lien-public": () => {
        lienPublic = null;
        return new Response(null, { status: 204 });
      },
    });
    const utilisateur = userEvent.setup();
    renderApp("/tests/3");

    await utilisateur.click(await screen.findByRole("button", { name: "Rendre publique" }));
    await utilisateur.click(await screen.findByRole("button", { name: "Copier le lien public" }));
    expect(await navigator.clipboard.readText()).toBe(`${window.location.origin}/partage/secret`);

    await utilisateur.click(screen.getByRole("button", { name: "Rendre privée" }));
    expect(await screen.findByRole("button", { name: "Rendre publique" })).toBeInTheDocument();
  });

  it("s'ouvre par son lien public sans compte, même sur un site privé, sans rien demander d'autre", async () => {
    const fetchMock = mockApi({
      ...base(),
      "GET /auth/me": problem(401),
      "GET /instance": { sitePublic: false, fondEnClips: false, theme: "Aucun" },
      "GET /players": problem(401),
      "GET /tests/publiques/secret/recap": recap({ id: -3, seriesId: null }),
    });
    const { router } = renderApp("/partage/secret");

    expect(await screen.findByRole("heading", { name: "Game de test #3" })).toBeInTheDocument();
    await userEvent.click(screen.getByRole("tab", { name: /Replay/ }));
    await waitFor(() =>
      expect(fetchMock.mock.calls.map(([q]) => new URL(q.url).pathname)).toContain("/api/tests/publiques/secret/replay"),
    );
    expect(router.state.location.pathname).toBe("/partage/secret");
    expect(fetchMock.mock.calls.some(([q]) => new URL(q.url).pathname === "/api/players")).toBe(false);
    expect(screen.queryByRole("button", { name: "Rendre privée" })).not.toBeInTheDocument();
  });

  it("dit qu'un lien ne vaut plus rien", async () => {
    mockApi({ ...base(), "GET /auth/me": user(), "GET /tests/publiques/mort/recap": problem(404, "Ce lien ne mène à aucune game : elle n'est plus publique.") });
    renderApp("/partage/mort");

    expect(await screen.findByText(/ne mène à aucune game/)).toBeInTheDocument();
  });
});
