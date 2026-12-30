import { useQueryClient } from "@tanstack/react-query";
import { $api, type Schemas } from "@/api/client";
import { IconeRole } from "@/components/icones-de-jeu/icone-role";
import { ErrorAlert } from "@/components/query-state";
import { Button } from "@/components/ui/button";
import { autreSide, sideLabel } from "@/lib/series";

type Preparation = Schemas["PreparationDeLaGame"];
type Role = NonNullable<Schemas["Role"]>;
type Equipe = "A" | "B";

const ROLES: Role[] = ["Top", "Jungle", "Mid", "Adc", "Support"];

/** Un side proposé : son libellé et ce qui part à l'API ("blue" | "red" | "pile-ou-face"). */
interface ChoixDeSide {
  label: string;
  side: "blue" | "red" | "pile-ou-face";
}

/** Ceux de l'organisateur : le side de l'Équipe A, ou le tirage par le serveur. */
const CHOIX_DE_L_ORGANISATEUR: ChoixDeSide[] = [
  { label: "Équipe A blue", side: "blue" },
  { label: "Équipe A red", side: "red" },
  { label: "Pile ou face", side: "pile-ou-face" },
];

/** Ceux du Capitaine qui a perdu : le side de son Équipe. */
const CHOIX_DU_CAPITAINE: ChoixDeSide[] = [
  { label: "Blue side", side: "blue" },
  { label: "Red side", side: "red" },
];

/**
 * Avant la Draft de champions de chaque game (ADR 0030) : le Side, puis les Rôles des deux Équipes. Chacun ne modifie
 * que ce qui lui revient : l'organisateur tout, un Capitaine les rôles de son Équipe et le side si elle a perdu, un
 * spectateur rien.
 */
export function RolesEtSide({
  preparation,
  modifiables,
  choixDuSide,
  vu,
  enCours,
  erreur,
  onRole,
  onSide,
}: {
  preparation: Preparation;
  /** Les Équipes dont on change les rôles ici. */
  modifiables: Equipe[];
  /** Les sides qu'on peut choisir ici, aucun sinon. */
  choixDuSide: ChoixDeSide[];
  /** Le Capitaine qui regarde : « ton équipe » plutôt que son nom d'Équipe. */
  vu?: Equipe | null;
  enCours: boolean;
  erreur: unknown;
  onRole: (playerId: number, role: Role) => void;
  onSide: (side: ChoixDeSide["side"]) => void;
}) {
  const side = preparation.sideEquipeA;
  const choix = preparation.choixDuSide;
  const consigne = side
    ? `Équipe A : ${sideLabel(side)} · Équipe B : ${sideLabel(autreSide(side))}`
    : choix == null
      ? "Pas encore choisi : l'organisateur choisit le side de la première game."
      : choix === vu
        ? "Ton équipe a perdu la game précédente : choisis ton side."
        : `L'Équipe ${choix} a perdu la game précédente : elle choisit son side.`;
  return (
    <div className="flex w-full flex-col gap-4 text-left text-base">
      <section aria-labelledby="side-de-la-game" className="flex flex-col gap-2 rounded-xl bg-plan p-4">
        <h2 id="side-de-la-game" className="titre text-3xl">
          Side
        </h2>
        <p role="status">{consigne}</p>
        {preparation.sideModifiable && choixDuSide.length > 0 && (
          <div className="flex flex-wrap gap-2">
            {choixDuSide.map((c) => (
              <Button key={c.side} variant="outline" disabled={enCours} onClick={() => onSide(c.side)}>
                {c.label}
              </Button>
            ))}
          </div>
        )}
      </section>
      <section aria-labelledby="roles-de-la-game" className="flex flex-col gap-2 rounded-xl bg-plan p-4">
        <h2 id="roles-de-la-game" className="titre text-3xl">
          Rôles
        </h2>
        <div className="grid gap-4 sm:grid-cols-2">
          {(["A", "B"] as const).map((equipe) => {
            const joueurs = equipe === "A" ? preparation.teamA : preparation.teamB;
            const modifiable = preparation.rolesModifiables.includes(equipe) && modifiables.includes(equipe);
            const roles = joueurs.map((j) => j.role).filter((r) => r != null);
            const incomplets = joueurs.length > 0 && new Set(roles).size !== 5;
            return (
              <div key={equipe} className="flex flex-col gap-1.5">
                <h3 className="font-semibold">Équipe {equipe}</h3>
                <ul className="flex flex-col gap-1">
                  {joueurs.map((j) => (
                    <li key={j.playerId} className="flex items-center gap-2">
                      {j.role ? <IconeRole role={j.role} className="size-5" decoratif={modifiable} /> : <span className="size-5" />}
                      <span className="flex-1 truncate">{j.prenom}</span>
                      {modifiable && (
                        <select
                          aria-label={`Rôle de ${j.prenom}`}
                          className="champ-saisie"
                          value={j.role ?? ""}
                          disabled={enCours}
                          onChange={(e) => onRole(j.playerId, e.target.value as Role)}
                        >
                          {j.role == null && <option value="">Rôle ?</option>}
                          {ROLES.map((r) => (
                            <option key={r} value={r}>
                              {r}
                            </option>
                          ))}
                        </select>
                      )}
                    </li>
                  ))}
                </ul>
                {modifiable && incomplets && <p className="text-sm text-or">Il faut les cinq rôles, chacun à un joueur.</p>}
              </div>
            );
          })}
        </div>
        {preparation.rolesModifiables.length === 0 && <p className="text-sm text-doux">Rôles figés pour cette game.</p>}
      </section>
      {erreur != null && <ErrorAlert error={erreur} />}
    </div>
  );
}

/** Rôles et side pour l'organisateur connecté : il règle tout, pour la game 1 comme à la place du perdant. */
export function RolesEtSideDeLOrganisateur({ series }: { series: Schemas["SeriesResponse"] }) {
  const queryClient = useQueryClient();
  const params = { params: { path: { id: series.seriesId } } };
  const surSerie = {
    onSuccess: (data: Schemas["SeriesResponse"]) => queryClient.setQueryData(["get", "/series/{id}", params], data),
    onSettled: () => queryClient.invalidateQueries({ queryKey: ["get", "/series/{id}"] }),
  };
  const role = $api.useMutation("put", "/series/{id}/roles/{playerId}", surSerie);
  const side = $api.useMutation("put", "/series/{id}/side", surSerie);
  return (
    <RolesEtSide
      preparation={series.preparation}
      modifiables={["A", "B"]}
      // Après la game 1, l'organisateur choisit à la place du perdant : pas de tirage.
      choixDuSide={series.preparation?.choixDuSide ? CHOIX_DE_L_ORGANISATEUR.filter((c) => c.side !== "pile-ou-face") : CHOIX_DE_L_ORGANISATEUR}
      enCours={role.isPending || side.isPending}
      erreur={role.error ?? side.error}
      onRole={(playerId, r) => role.mutate({ params: { path: { id: series.seriesId, playerId } }, body: { role: r } })}
      onSide={(s) => side.mutate({ ...params, body: { side: s } })}
    />
  );
}

/** Rôles et side vus par un lien : le Capitaine règle les rôles de son Équipe et, s'il a perdu, son side. */
export function RolesEtSideDuLien({ lien, acces }: { lien: string; acces: Schemas["AccesParLienResponse"] }) {
  const queryClient = useQueryClient();
  const path = { params: { path: { lien } } };
  const surLien = {
    onSuccess: (data: Schemas["AccesParLienResponse"]) => queryClient.setQueryData(["get", "/liens/{lien}", path], data),
  };
  const role = $api.useMutation("put", "/liens/{lien}/roles/{playerId}", surLien);
  const side = $api.useMutation("put", "/liens/{lien}/side", surLien);
  if (!acces.preparation) return null;
  const equipe = acces.portee === "Capitaine" ? (acces.equipe as Equipe | null) : null;
  return (
    <RolesEtSide
      preparation={acces.preparation}
      modifiables={equipe ? [equipe] : []}
      choixDuSide={equipe && acces.preparation.choixDuSide === equipe ? CHOIX_DU_CAPITAINE : []}
      vu={equipe}
      enCours={role.isPending || side.isPending}
      erreur={role.error ?? side.error}
      onRole={(playerId, r) => role.mutate({ params: { path: { lien, playerId } }, body: { role: r } })}
      onSide={(s) => side.mutate({ ...path, body: { side: s } })}
    />
  );
}
