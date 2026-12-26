import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { mockApi } from "@/test/api";
import { base, recap } from "@/test/modifier-game";
import { renderApp } from "@/test/render";

const enAttente = { id: 5, statut: "EnAttente", prenom: "Thomas", riotId: "Thomas#EUW", companionVuIlYASecondes: null };

describe("Administration : games de test", () => {
  it("lance une game de test depuis l'onglet Tests et attend le Companion", async () => {
    const fetchMock = mockApi({
      ...base(),
      "GET /tests": [{ id: 4, lanceeLe: "2026-12-26T20:14:00Z", prenom: "Thomas", statut: "Recue", dureeSecondes: 1491, championId: "Ahri", victoire: true }],
      "POST /tests": enAttente,
      "GET /tests/5": enAttente,
    });
    renderApp("/administration?onglet=tests");

    expect(await screen.findByText("Victoire")).toBeInTheDocument();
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
});
