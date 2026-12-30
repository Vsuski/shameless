import { screen, within } from "@testing-library/react";
import type { Schemas } from "@/api/client";
import { DraftChampionsOrganisateur } from "@/components/draft-champions-organisateur";
import { DraftParLien } from "@/components/draft-champions-view";
import { mockApi } from "@/test/api";
import { renderComponent } from "@/test/render";

const champion = (id: string, name = id): Schemas["ChampionResponse"] => ({
  id,
  key: id,
  name,
  imageUrl: `https://ddragon.test/${id}.png`,
  voies: [],
});

const champions = [champion("Ahri"), champion("Garen"), champion("LeeSin", "Lee Sin"), champion("Zed")];

const tours: Schemas["TourDraftResponse"][] = Array.from({ length: 20 }, (_, i) => ({
  numero: i + 1,
  action: i < 6 || (i >= 12 && i < 16) ? "ban" : "pick",
  side: i % 2 === 0 ? "blue" : "red",
  equipe: i % 2 === 0 ? "A" : "B",
}));

const draft = (championsDejaJoues: string[] | null): Schemas["DraftChampionsResponse"] => ({
  gameId: 12,
  seriesId: 5,
  fearless: championsDejaJoues !== null,
  equipeBlue: "A",
  equipeRed: "B",
  terminee: false,
  tourCourant: {
    numero: 1,
    action: "ban",
    side: "blue",
    equipe: "A",
    commenceLe: new Date().toISOString(),
    echeance: new Date(Date.now() + 60_000).toISOString(),
  },
  tours,
  actions: [],
  teamA: [],
  teamB: [],
  capitaineA: null,
  capitaineB: null,
  championsDejaJoues,
  resetDemande: null,
  pause: null,
  repriseDemandee: null,
  pauseDemandee: null,
  pauseDisponibleA: true,
  pauseDisponibleB: true,
  championsPlusBannissablesA: [],
  championsPlusBannissablesB: [],
});

const series = { seriesId: 5, capitaineA: 1, capitaineB: 6 } as Schemas["SeriesResponse"];

function mockDraft(body: Schemas["DraftChampionsResponse"]) {
  mockApi({
    "GET /champions": champions,
    "GET /liens/lien-a": { seriesId: 5, portee: "Capitaine", equipe: "A" },
    "GET /liens/lien-a/draft-champions": body,
    "GET /liens/lien-spec": { seriesId: 5, portee: "Spectateur", equipe: null },
    "GET /liens/lien-spec/draft-champions": body,
    "GET /games/12/draft-champions": body,
  });
}

const vues = [
  ["organisateur", () => <DraftChampionsOrganisateur series={series} gameId={12} />],
] as const;

describe("Fearless dans la Draft de champions", () => {
  it.each([
    ["capitaine", "lien-a", "Capitaine"],
    ["spectateur", "lien-spec", "Spectateur"],
  ] as const)("la vue %s marque dans la grille les champions déjà joués", async (_, lien, portee) => {
    mockDraft(draft(["Garen", "LeeSin"]));

    renderComponent(<DraftParLien lien={lien} portee={portee} />);

    expect(await screen.findByRole("button", { name: /Garen.*déjà joué dans la Série/ })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: /Lee Sin.*déjà joué dans la Série/ })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: /Ahri/ })).not.toHaveAccessibleName(/déjà joué/);
  });

  it.each(vues)("la vue %s liste les champions déjà joués dans la Série", async (_, vue) => {
    mockDraft(draft(["Garen", "LeeSin"]));

    renderComponent(vue());

    const liste = await screen.findByRole("list", { name: "Champions déjà joués (Fearless)" });
    expect(await within(liste).findByText("Garen")).toBeInTheDocument();
    expect(within(liste).getByText("Lee Sin")).toBeInTheDocument();
    expect(within(liste).queryByText("Ahri")).not.toBeInTheDocument();
  });

  it.each(vues)("sans Fearless, la vue %s n'affiche aucune liste", async (_, vue) => {
    mockDraft(draft(null));

    renderComponent(vue());

    expect(await screen.findByLabelText("Tour courant")).toBeInTheDocument();
    expect(screen.queryByRole("list", { name: "Champions déjà joués (Fearless)" })).not.toBeInTheDocument();
  });

  it("au tour de ban, un champion déjà joué est grisé : le bannir serait un ban perdu", async () => {
    mockDraft(draft(["Garen"]));

    renderComponent(<DraftParLien lien="lien-a" portee="Capitaine" />);

    expect(await screen.findByRole("button", { name: /Garen.*déjà joué/ })).toBeDisabled();
    expect(screen.getByRole("button", { name: "Ahri" })).toBeEnabled();
  });

  it("au tour de pick, un champion déjà joué reste signalé et sélectionnable", async () => {
    const auPick = draft(["Garen"]);
    mockDraft({ ...auPick, tourCourant: { ...auPick.tourCourant!, numero: 7, action: "pick" } });

    renderComponent(<DraftParLien lien="lien-a" portee="Capitaine" />);

    expect(await screen.findByRole("button", { name: /Garen.*déjà joué/ })).toBeEnabled();
  });
});

describe("Seuil anti-OTP dans la Draft de champions", () => {
  const avecSeuil = (tourCourant: Partial<Schemas["TourCourantResponse"]>): Schemas["DraftChampionsResponse"] => {
    const base = draft(null);
    return {
      ...base,
      tourCourant: { ...base.tourCourant!, ...tourCourant },
      championsPlusBannissablesA: ["Garen"],
      championsPlusBannissablesB: ["Zed"],
    };
  };

  it("au tour de ban de son Équipe, le capitaine voit grisés les champions qu'elle ne peut plus bannir", async () => {
    mockDraft(avecSeuil({}));

    renderComponent(<DraftParLien lien="lien-a" portee="Capitaine" />);

    expect(await screen.findByRole("button", { name: /Garen.*plus bannissable/ })).toBeDisabled();
    expect(screen.getByRole("button", { name: "Zed" })).toBeEnabled();
    expect(screen.getByRole("button", { name: "Ahri" })).toBeEnabled();
  });

  it("le marquage suit l'Équipe du tour", async () => {
    mockDraft(avecSeuil({ numero: 2, side: "red", equipe: "B" }));

    renderComponent(<DraftParLien lien="lien-spec" portee="Spectateur" />);

    expect(await screen.findByRole("button", { name: /Zed.*plus bannissable/ })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Garen" })).not.toHaveAccessibleName(/plus bannissable/);
  });

  it("au tour de pick, un champion plus bannissable reste pickable sans mention", async () => {
    mockDraft(avecSeuil({ numero: 7, action: "pick" }));

    renderComponent(<DraftParLien lien="lien-a" portee="Capitaine" />);

    expect(await screen.findByRole("button", { name: "Garen" })).toBeEnabled();
  });
});
