import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { Schemas } from "@/api/client";
import { DraftParLien } from "@/components/draft-champions-view";
import { json, mockApi } from "@/test/api";
import { preparation } from "@/test/fixtures";
import { renderComponent } from "@/test/render";

const champion = (id: string, name = id): Schemas["ChampionResponse"] => ({
  id,
  key: id,
  name,
  imageUrl: `https://ddragon.test/${id}.png`,
  voies: [],
});

const champions = [champion("Ahri"), champion("Garen"), champion("Jinx"), champion("Zed")];

const tours: Schemas["TourDraftResponse"][] = Array.from({ length: 20 }, (_, i) => ({
  numero: i + 1,
  action: i < 6 || (i >= 12 && i < 16) ? "ban" : "pick",
  side: i % 2 === 0 ? "blue" : "red",
  equipe: i % 2 === 0 ? "A" : "B",
}));

const draft: Schemas["DraftChampionsResponse"] = {
  gameId: 12,
  seriesId: 5,
  fearless: true,
  equipeBlue: "A",
  equipeRed: "B",
  terminee: false,
  tourCourant: {
    numero: 2,
    action: "ban",
    side: "red",
    equipe: "B",
    commenceLe: new Date().toISOString(),
    echeance: new Date(Date.now() + 60_000).toISOString(),
  },
  tours,
  actions: [{ numero: 1, championId: "Zed" } as Schemas["ActionDraftResponse"]],
  teamA: [],
  teamB: [],
  capitaineA: null,
  capitaineB: null,
  championsDejaJoues: ["Jinx"],
  resetDemande: null,
  pause: null,
  repriseDemandee: null,
  pauseDemandee: null,
  pauseDisponibleA: true,
  pauseDisponibleB: true,
  championsPlusBannissablesA: [],
  championsPlusBannissablesB: [],
};

function mock() {
  mockApi({
    "GET /champions": champions,
    "GET /liens/lien-a": { seriesId: 5, portee: "Capitaine", equipe: "A", pret: false, adversairePret: false, pretPossible: false },
    "GET /liens/lien-a/draft-champions": draft,
    "GET /liens/lien-b": { seriesId: 5, portee: "Capitaine", equipe: "B", pret: false, adversairePret: false, pretPossible: false },
    "GET /liens/lien-b/draft-champions": draft,
    "GET /liens/lien-spec": { seriesId: 5, portee: "Spectateur", equipe: null, pret: false, adversairePret: false, pretPossible: false },
    "GET /liens/lien-spec/draft-champions": draft,
  });
}

describe("Draft de champions par lien", () => {
  it("annonce « À toi de bannir » au capitaine dont c'est le tour", async () => {
    mock();
    renderComponent(<DraftParLien lien="lien-b" portee="Capitaine" />);

    expect(await screen.findByText("À toi de bannir")).toBeInTheDocument();
    expect(screen.getByText(/Tu es le capitaine de l'Équipe B/)).toBeInTheDocument();
  });

  it("montre la grille, désactivée, au capitaine qui attend son tour, avec les champions Fearless marqués", async () => {
    mock();
    renderComponent(<DraftParLien lien="lien-a" portee="Capitaine" />);

    expect(await screen.findByText(/Au tour de l'Équipe B/)).toBeInTheDocument();
    const jinx = await screen.findByRole("button", { name: /Jinx/ });
    expect(jinx).toBeDisabled();
    expect(within(jinx).getByText("Joué")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /^Bannir/ })).not.toBeInTheDocument();
  });

  it("le spectateur suit la draft en lecture seule : il parcourt la grille et cherche, sans rien choisir", async () => {
    mock();
    renderComponent(<DraftParLien lien="lien-spec" portee="Spectateur" />);

    expect(await screen.findByText("L'Équipe B bannit")).toBeInTheDocument();
    expect(screen.getByText(/En direct · lecture seule/)).toBeInTheDocument();
    expect(await screen.findByRole("button", { name: /Jinx/ })).toBeDisabled();
    await userEvent.type(screen.getByRole("searchbox", { name: "Rechercher un champion" }), "jin");
    expect(screen.getByRole("button", { name: /Jinx/ })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /^(Bannir|Choisir)/ })).not.toBeInTheDocument();
  });
});

describe("Joueurs dans la draft", () => {
  it("liste les joueurs de chaque Équipe, rangés par rôle, pendant toute la draft", async () => {
    const joueur = (playerId: number, prenom: string, role: Schemas["Role"]): Schemas["GameParticipantDto"] => ({
      playerId, prenom, role, riotId: `${prenom}#EUW`, rankTier: null, rankDivision: null, cost: null, avatarUrl: null, isPlacement: false,
    });
    mockApi({
      "GET /champions": champions,
      "GET /liens/lien-spec": { seriesId: 5, portee: "Spectateur", equipe: null, pret: false, adversairePret: false, pretPossible: false },
      "GET /liens/lien-spec/draft-champions": { ...draft, teamA: [joueur(1, "Mia", "Support"), joueur(2, "Léo", "Top")], teamB: [joueur(3, "Kim", "Mid")] },
    });
    renderComponent(<DraftParLien lien="lien-spec" portee="Spectateur" />);

    const equipeA = await screen.findByRole("list", { name: "Joueurs de l'Équipe A" });
    expect(within(equipeA).getAllByRole("listitem").map((li) => li.textContent)).toEqual(["Léo", "Mia"]);
    expect(within(screen.getByRole("list", { name: "Joueurs de l'Équipe B" })).getByText("Kim")).toBeInTheDocument();
  });
});

describe("Fin de la draft", () => {
  it("dit de lancer la game, que la page peut être fermée, et ramène au site", async () => {
    mockApi({
      "GET /champions": champions,
      "GET /liens/lien-spec": { seriesId: 5, portee: "Spectateur", equipe: null, pret: false, adversairePret: false, pretPossible: false },
      "GET /liens/lien-spec/draft-champions": { ...draft, terminee: true, tourCourant: null },
    });
    renderComponent(<DraftParLien lien="lien-spec" portee="Spectateur" />);

    expect(await screen.findByRole("heading", { name: "À vous de jouer" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Lancez la game" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Cette page peut être fermée" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Retour sur Shameless" })).toHaveAttribute("href", "/");
  });
});

describe("Prêt du Capitaine", () => {
  const attente = (acces: Partial<Schemas["AccesParLienResponse"]> = {}) => ({
    "GET /champions": champions,
    "GET /liens/lien-a": { seriesId: 5, portee: "Capitaine", equipe: "A", pret: false, adversairePret: false, pretPossible: true, ...acces },
    "GET /liens/lien-a/draft-champions": json({ status: 404 }, 404),
    "GET /liens/lien-spec": { seriesId: 5, portee: "Spectateur", equipe: null, pret: false, adversairePret: false, pretPossible: false },
    "GET /liens/lien-spec/draft-champions": json({ status: 404 }, 404),
  });

  const joueur = (playerId: number, prenom: string, role: Schemas["Role"] | null): Schemas["GameParticipantDto"] => ({
    playerId, prenom, riotId: `${prenom}#EUW`, avatarUrl: null, isPlacement: false, rankTier: null, rankDivision: null, cost: 3, role,
  });
  const prepa = (overrides: Partial<Schemas["PreparationDeLaGame"]> = {}) =>
    preparation({ teamA: [joueur(1, "Aldric", "Mid"), joueur(2, "Kuro", "Mid")], teamB: [joueur(3, "Mina", "Top")], ...overrides });

  it("laisse le Capitaine changer les rôles de son Équipe seulement", async () => {
    let envoye: unknown;
    mockApi({
      ...attente({ preparation: prepa() }),
      "PUT /liens/lien-a/roles/2": async (request: Request) => {
        envoye = await request.json();
        return json({ seriesId: 5, portee: "Capitaine", equipe: "A", pret: false, adversairePret: false, pretPossible: true, pretRefuse: null, preparation: prepa() });
      },
    });
    renderComponent(<DraftParLien lien="lien-a" portee="Capitaine" />);

    await userEvent.selectOptions(await screen.findByRole("combobox", { name: "Rôle de Kuro" }), "Jungle");

    expect(envoye).toEqual({ role: "Jungle" });
    expect(screen.queryByRole("combobox", { name: "Rôle de Mina" })).not.toBeInTheDocument();
    expect(screen.getByText("Mina")).toBeInTheDocument();
  });

  it("dit pourquoi le Capitaine ne peut pas encore être prêt", async () => {
    mockApi(attente({ preparation: prepa(), pretRefuse: "L'Équipe A n'a pas encore ses cinq rôles." }));
    renderComponent(<DraftParLien lien="lien-a" portee="Capitaine" />);

    expect(await screen.findByRole("button", { name: "Je suis prêt" })).toBeDisabled();
    expect(screen.getByText("L'Équipe A n'a pas encore ses cinq rôles.")).toBeInTheDocument();
  });

  it("fait choisir son side au Capitaine de l'Équipe qui a perdu", async () => {
    let envoye: unknown;
    mockApi({
      ...attente({ preparation: prepa({ choixDuSide: "A" }) }),
      "PUT /liens/lien-a/side": async (request: Request) => {
        envoye = await request.json();
        return json({ seriesId: 5, portee: "Capitaine", equipe: "A", pret: false, adversairePret: false, pretPossible: true, pretRefuse: null,
          preparation: prepa({ choixDuSide: "A", sideEquipeA: "blue" }) });
      },
    });
    renderComponent(<DraftParLien lien="lien-a" portee="Capitaine" />);

    const side = await screen.findByRole("region", { name: "Side" });
    expect(within(side).getByRole("status")).toHaveTextContent("Ton équipe a perdu la game précédente : choisis ton side.");
    await userEvent.click(within(side).getByRole("button", { name: "Blue side" }));

    expect(envoye).toEqual({ side: "blue" });
    expect(await within(side).findByText("Équipe A : Blue side · Équipe B : Red side")).toBeInTheDocument();
  });

  it("ne propose pas le side au gagnant, et le spectateur voit le side choisi", async () => {
    mockApi({
      ...attente({ preparation: prepa({ choixDuSide: "B" }) }),
      "GET /liens/lien-spec": { seriesId: 5, portee: "Spectateur", equipe: null, pret: false, adversairePret: false, pretPossible: false,
        pretRefuse: null, preparation: prepa({ sideEquipeA: "red" }) },
    });
    const { unmount } = renderComponent(<DraftParLien lien="lien-a" portee="Capitaine" />);
    const side = await screen.findByRole("region", { name: "Side" });
    expect(within(side).getByRole("status")).toHaveTextContent("L'Équipe B a perdu la game précédente : elle choisit son side.");
    expect(within(side).queryByRole("button")).not.toBeInTheDocument();
    unmount();

    renderComponent(<DraftParLien lien="lien-spec" portee="Spectateur" />);
    expect(await screen.findByText("Équipe A : Red side · Équipe B : Blue side")).toBeInTheDocument();
    expect(screen.queryByRole("combobox")).not.toBeInTheDocument();
  });

  it("propose « Je suis prêt » avant le début de la draft, et envoie le prêt", async () => {
    let envoye: unknown;
    mockApi({
      ...attente(),
      "PUT /liens/lien-a/pret": async (request: Request) => {
        envoye = await request.json();
        return json({ seriesId: 5, portee: "Capitaine", equipe: "A", pret: true, adversairePret: false, pretPossible: true });
      },
    });
    renderComponent(<DraftParLien lien="lien-a" portee="Capitaine" />);

    await userEvent.click(await screen.findByRole("button", { name: "Je suis prêt" }));

    expect(await screen.findByRole("button", { name: "Je ne suis plus prêt" })).toBeInTheDocument();
    expect(envoye).toEqual({ pret: true });
    expect(screen.getByText("L'autre Capitaine n'est pas encore prêt.")).toBeInTheDocument();
  });

  it("laisse se remettre « pas prêt » tant que l'autre Capitaine ne l'est pas", async () => {
    let envoye: unknown;
    mockApi({
      ...attente({ pret: true }),
      "PUT /liens/lien-a/pret": async (request: Request) => {
        envoye = await request.json();
        return json({ seriesId: 5, portee: "Capitaine", equipe: "A", pret: false, adversairePret: false, pretPossible: true });
      },
    });
    renderComponent(<DraftParLien lien="lien-a" portee="Capitaine" />);

    await userEvent.click(await screen.findByRole("button", { name: "Je ne suis plus prêt" }));

    expect(await screen.findByRole("button", { name: "Je suis prêt" })).toBeInTheDocument();
    expect(envoye).toEqual({ pret: false });
  });

  it("dit quand l'autre Capitaine est prêt", async () => {
    mockApi(attente({ adversairePret: true }));
    renderComponent(<DraftParLien lien="lien-a" portee="Capitaine" />);

    expect(await screen.findByText("L'autre Capitaine est prêt.")).toBeInTheDocument();
  });

  it("propose « Je suis prêt » pour la game suivante quand la draft précédente est terminée et la Série en cours", async () => {
    mockApi({
      "GET /champions": champions,
      "GET /liens/lien-a": { seriesId: 5, portee: "Capitaine", equipe: "A", pret: false, adversairePret: false, pretPossible: true },
      "GET /liens/lien-a/draft-champions": { ...draft, terminee: true, tourCourant: null },
    });
    renderComponent(<DraftParLien lien="lien-a" portee="Capitaine" />);

    expect(await screen.findByRole("button", { name: "Je suis prêt" })).toBeInTheDocument();
  });

  it("n'offre pas « Je suis prêt » pendant la draft ni quand la Série est terminée", async () => {
    mockApi({
      "GET /champions": champions,
      "GET /liens/lien-a": { seriesId: 5, portee: "Capitaine", equipe: "A", pret: false, adversairePret: false, pretPossible: false },
      "GET /liens/lien-a/draft-champions": { ...draft, terminee: true, tourCourant: null },
    });
    renderComponent(<DraftParLien lien="lien-a" portee="Capitaine" />);

    expect(await screen.findByText(/Série 5/)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /prêt/ })).not.toBeInTheDocument();
  });

  it("n'offre aucun bouton au spectateur", async () => {
    mockApi(attente());
    renderComponent(<DraftParLien lien="lien-spec" portee="Spectateur" />);

    expect(await screen.findByText(/La Draft de champions n'est pas encore ouverte/)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /prêt/ })).not.toBeInTheDocument();
  });
});

describe("Blind pick", () => {
  const lienA = (acces: Partial<Schemas["AccesParLienResponse"]>) => ({
    "GET /champions": champions,
    "GET /liens/lien-a": {
      seriesId: 5, portee: "Capitaine", equipe: "A", pret: false, adversairePret: false, pretPossible: true,
      preparation: preparation({ modeDeDraft: "BlindPick", sideEquipeA: "blue" }), ...acces,
    },
    "GET /liens/lien-a/draft-champions": json({ status: 404 }, 404),
  });

  it("annonce une game sans draft sur le site, qui démarre quand les deux Capitaines sont prêts", async () => {
    mockApi(lienA({}));
    renderComponent(<DraftParLien lien="lien-a" portee="Capitaine" />);

    expect(await screen.findByRole("heading", { name: "Prêt pour la game ?" })).toBeInTheDocument();
    expect(screen.getByText(/Blind pick : pas de draft sur le site/)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Je suis prêt" })).toBeInTheDocument();
  });

  it("dit de choisir son champion dans le client une fois la game lancée", async () => {
    mockApi(lienA({ pret: true, adversairePret: true, pretPossible: false, preparation: preparation({ modeDeDraft: "BlindPick", sideEquipeA: "blue", sideModifiable: false, rolesModifiables: false }) }));
    renderComponent(<DraftParLien lien="lien-a" portee="Capitaine" />);

    expect(await screen.findByText(/La game est lancée : choisis ton champion dans le client LoL/)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /prêt/ })).not.toBeInTheDocument();
  });
});
