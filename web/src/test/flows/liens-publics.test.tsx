import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { json, mockApi } from "@/test/api";
import { base, recap } from "@/test/modifier-game";
import { renderApp } from "@/test/render";

describe("Liens publics", () => {
  it("copie l'adresse d'une game publique au départ, et laisse un admin la rendre privée puis publique", async () => {
    const geste = userEvent.setup();
    let etat: { lien: string | null; privee: boolean } = { lien: null, privee: false };
    mockApi({
      ...base(),
      "GET /instance": { sitePublic: true, fondEnClips: true, theme: "Aucun" },
      "GET /games/42/lien-public": () => json(etat),
      "DELETE /games/42/lien-public": () => json((etat = { lien: null, privee: true })),
      "PUT /games/42/lien-public": () => json((etat = { lien: "secret", privee: false })),
    });
    renderApp("/games/42");
    await geste.click(await screen.findByRole("button", { name: "Copier le lien public" }));
    expect(await navigator.clipboard.readText()).toBe(`${window.location.origin}/games/42`);

    await geste.click(screen.getByRole("button", { name: "Rendre privée" }));
    await geste.click(await screen.findByRole("button", { name: "Rendre publique" }));
    expect(await screen.findByRole("button", { name: "Rendre privée" })).toBeInTheDocument();
    await geste.click(screen.getByRole("button", { name: "Copier le lien public" }));
    expect(await navigator.clipboard.readText()).toBe(`${window.location.origin}/partage/game/secret`);
  });

  it("propose de créer un lien sans compte quand le site est privé", async () => {
    mockApi({
      ...base(),
      "GET /instance": { sitePublic: false, fondEnClips: true, theme: "Aucun" },
      "GET /games/42/lien-public": { lien: null, privee: false },
    });
    renderApp("/games/42");
    expect(await screen.findByRole("button", { name: "Créer un lien public" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Copier le lien public" })).not.toBeInTheDocument();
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
