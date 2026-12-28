import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { json, mockApi } from "@/test/api";
import { base, recap } from "@/test/modifier-game";
import { renderApp } from "@/test/render";

describe("Liens publics", () => {
  it("laisse un admin rendre une game publique, et pas les autres", async () => {
    const geste = userEvent.setup();
    let lien: string | null = null;
    const fetch = mockApi({
      ...base(),
      "GET /games/42/lien-public": () => json({ lien }),
      "PUT /games/42/lien-public": () => json({ lien: (lien = "secret") }),
    });
    renderApp("/games/42");
    await screen.findByRole("button", { name: "Modifier la game" });
    await geste.click(await screen.findByRole("button", { name: "Rendre publique" }));
    await geste.click(await screen.findByRole("button", { name: "Copier le lien public" }));
    expect(await navigator.clipboard.readText()).toBe(`${window.location.origin}/partage/game/secret`);
    expect(screen.getByRole("button", { name: "Rendre privée" })).toBeInTheDocument();
    expect(fetch.mock.calls.some(([r]) => r.method === "PUT")).toBe(true);
  });

  it("ouvre une Série publique sans compte, une game à la fois, sans rien pour modifier", async () => {
    const fetch = mockApi({
      "GET /auth/me": json({}, 401),
      "GET /partage/series/secret": { format: 3, outcome: "Gagnee", winningTeam: "B", teamAWins: 1, teamBWins: 2, games: ["secret.1", "secret.2"] },
      "GET /partage/games/secret.1": recap({ id: 1, gameNumber: 1 }),
      "GET /partage/games/secret.2": recap({ id: 2, gameNumber: 2 }),
    });
    renderApp("/partage/serie/secret");

    expect(await screen.findByRole("heading", { name: "Série BO3, 1 – 2" })).toBeInTheDocument();
    expect(await screen.findByRole("heading", { name: "Game 1" })).toBeInTheDocument();
    await userEvent.click(within(screen.getByRole("navigation", { name: "Games de la série" })).getByRole("button", { name: "Game 2" }));
    expect(await screen.findByRole("heading", { name: "Game 2" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /Modifier la game|Rendre/ })).not.toBeInTheDocument();
    expect(fetch.mock.calls.map(([r]) => new URL(r.url).pathname).filter((p) => /pronostics|clips|lien-public/.test(p))).toEqual([]);
  });
});
