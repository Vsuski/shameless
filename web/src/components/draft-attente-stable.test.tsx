import { screen } from "@testing-library/react";
import { DraftParLien } from "@/components/draft-champions-view";
import { mockApi, problem } from "@/test/api";
import { preparation } from "@/test/fixtures";
import { renderComponent } from "@/test/render";

describe("Attente d'une draft par un lien", () => {
  it("ne repasse pas par l'écran de chargement à chaque lecture de la draft encore fermée", async () => {
    // La draft n'est pas encore ouverte : l'API répond 404, en prenant son temps comme un vrai serveur.
    mockApi({
      "GET /liens/lien-a/draft-champions": () => new Promise((r) => setTimeout(() => r(problem(404, "Aucune Draft de champions n'est ouverte dans cette Série.")), 300)),
      "GET /champions": [], "GET /liens/lien-a": { seriesId: 5, portee: "Capitaine", equipe: "A", pretPossible: true, pret: false, adversairePret: false },
    });
    renderComponent(<DraftParLien lien="lien-a" portee="Capitaine" />);
    await screen.findByRole("heading", { name: "Prêt pour la draft ?" });

    const titres: string[] = [];
    const fin = Date.now() + 4000;
    while (Date.now() < fin) {
      titres.push(screen.queryByRole("heading", { level: 1 })?.textContent ?? screen.queryAllByRole("heading")[0]?.textContent ?? "");
      await new Promise((r) => setTimeout(r, 50));
    }
    expect(titres.filter((t) => t === "Draft")).toEqual([]);
  }, 10_000);

  it("dit à quelle game de la Série on en est", async () => {
    mockApi({
      "GET /champions": [],
      "GET /liens/lien-a": { seriesId: 5, portee: "Capitaine", equipe: "A", pretPossible: true, pret: false, adversairePret: false, preparation: preparation({ numeroDeGame: 2 }) },
      "GET /liens/lien-a/draft-champions": problem(404),
    });
    renderComponent(<DraftParLien lien="lien-a" portee="Capitaine" />);

    expect(await screen.findByText("Game 2")).toBeInTheDocument();
  });

  it("dit que la Série est terminée plutôt que « Game lancée » une fois la dernière game jouée", async () => {
    mockApi({
      "GET /champions": [],
      "GET /liens/lien-a": {
        seriesId: 5, portee: "Capitaine", equipe: "A", pretPossible: false, pret: false, adversairePret: false,
        preparation: preparation({ modeDeDraft: "BlindPick", serieEnCours: false, sideModifiable: false, numeroDeGame: 3 }),
      },
      "GET /liens/lien-a/draft-champions": problem(404),
    });
    renderComponent(<DraftParLien lien="lien-a" portee="Capitaine" />);

    expect(await screen.findByRole("heading", { name: "Série terminée" })).toBeInTheDocument();
    expect(screen.queryByText("Game 3")).not.toBeInTheDocument();
  });
});
