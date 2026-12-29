import { $api, type Schemas } from "@/api/client";
import { ErrorAlert, LoadingRows } from "@/components/query-state";
import { GROSSE_MERDE } from "@/components/grosse-merde";
import { cn } from "@/lib/utils";

type Pronostic = Schemas["PronosticEvalue"];

/** Le nom affiché d'un Spectateur : son nom Discord, sinon la fin de son ID Discord. */
const nomDe = (p: Pronostic) => p.pronostiqueurNom ?? `Spectateur ${p.pronostiqueurDiscordId.slice(-4)}`;

/**
 * Les pronostics des Spectateurs sur une Game, déposés dans Discord avant son lancement : chaque choix
 * est juste, raté ou en attente de son résultat. Ni points ni classement : listés par nom.
 */
export function PronosticsDeLaGame({ gameId }: { gameId: number }) {
  const pronostics = $api.useQuery("get", "/games/{id}/pronostics", { params: { path: { id: gameId } } });

  return (
    <section aria-labelledby="pronostics-titre" className="flex flex-col gap-3">
      <h2 id="pronostics-titre" className="titre text-3xl">
        Pronostics
      </h2>
      {pronostics.isPending ? (
        <LoadingRows />
      ) : pronostics.isError ? (
        <ErrorAlert error={pronostics.error} />
      ) : pronostics.data.pronostics.length === 0 ? (
        <p className="text-doux">Aucun pronostic pour cette Game.</p>
      ) : (
        <ul className="flex flex-col gap-4">
          {pronostics.data.pronostics.map((p) => (
            <li key={p.pronostiqueurDiscordId}>
              <div role="group" aria-label={`Pronostic de ${nomDe(p)}`}>
                <h3 className="font-semibold">{nomDe(p)}</h3>
                <ul className="flex flex-col gap-1">
                  {p.equipeGagnante && (
                    <Choix label={`Vainqueur : Équipe ${p.equipeGagnante.equipe}`} correct={p.equipeGagnante.correct} />
                  )}
                  {p.dofd && <Choix label={`${GROSSE_MERDE} : ${p.dofd.prenom}`} correct={p.dofd.correct} />}
                </ul>
              </div>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}

function Choix({ label, correct }: { label: string; correct: boolean | null }) {
  return (
    <li className="flex items-baseline justify-between gap-2 text-zinc-300">
      <span>{label}</span>
      <span className={cn("shrink-0", correct === null ? "text-doux" : correct ? "text-vert" : "text-rouge")}>
        {correct === null ? "En attente" : correct ? "Juste" : "Raté"}
      </span>
    </li>
  );
}

/** Relu toutes les 10 s : les pronostics arrivent de Discord pendant que la draft se prépare. */
const POLLING_PRONOSTICS_MS = 10_000;

/**
 * Les pronostics déjà déposés sur la prochaine game d'une Série : qui a parié quoi, visible de tous avant même le
 * début de la game. Rien tant que personne n'a parié.
 */
export function PronosticsEnCours({ seriesId }: { seriesId: number }) {
  const pronostics = $api.useQuery(
    "get",
    "/series/{id}/pronostics",
    { params: { path: { id: seriesId } } },
    { refetchInterval: POLLING_PRONOSTICS_MS },
  );
  const data = pronostics.data;
  if (!data?.gameNumber || data.pronostics.length === 0) return null;

  return (
    <section aria-labelledby="pronostics-en-cours" className="flex flex-col gap-3 rounded-xl bg-plan p-5">
      <h2 id="pronostics-en-cours" className="titre text-3xl">
        Pronostics de la game {data.gameNumber}
      </h2>
      <ul className="grid gap-x-8 gap-y-3 sm:grid-cols-2 lg:grid-cols-3">
        {data.pronostics.map((p) => (
          <li key={p.pronostiqueurDiscordId} role="group" aria-label={`Pronostic de ${nomDe(p)}`}>
            <h3 className="font-semibold">{nomDe(p)}</h3>
            <p className="text-zinc-300">
              {[p.equipeGagnante && `Vainqueur : Équipe ${p.equipeGagnante.equipe}`, p.dofd && `${GROSSE_MERDE} : ${p.dofd.prenom}`]
                .filter(Boolean)
                .join(" · ")}
            </p>
          </li>
        ))}
      </ul>
    </section>
  );
}
