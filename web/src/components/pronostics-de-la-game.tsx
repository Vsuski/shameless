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
        <ul className="grid grid-cols-2 gap-2">
          {pronostics.data.pronostics.map((p) => {
            const choix = [p.equipeGagnante, p.dofd].filter((c) => c !== null);
            const evalue = choix.every((c) => c.correct !== null);
            const justes = choix.filter((c) => c.correct).length;
            return (
              <li key={p.pronostiqueurDiscordId} role="group" aria-label={`Pronostic de ${nomDe(p)}`} className="flex min-w-0 flex-col gap-1.5 rounded-xl border border-white/10 bg-plan2 p-2.5">
                <div className="flex items-center gap-2">
                  {p.pronostiqueurAvatarUrl && <img src={p.pronostiqueurAvatarUrl} alt="" className="size-6 shrink-0 rounded-full" />}
                  <h3 className="min-w-0 flex-1 truncate text-sm font-semibold">{nomDe(p)}</h3>
                  {evalue && (
                    <span className={cn("rounded-full px-1.5 text-[11px] font-semibold", justes ? "bg-vert/15 text-vert" : "bg-rouge/15 text-rouge")}>
                      {justes}/{choix.length}
                    </span>
                  )}
                </div>
                <ul className="flex flex-col gap-1">
                  {p.equipeGagnante && <Choix icone="🏆" label={`Équipe ${p.equipeGagnante.equipe}`} sens="Vainqueur" correct={p.equipeGagnante.correct} />}
                  {p.dofd && <Choix icone="💩" label={p.dofd.prenom} sens={GROSSE_MERDE} correct={p.dofd.correct} />}
                </ul>
              </li>
            );
          })}
        </ul>
      )}
    </section>
  );
}

/** Un choix : son icône (le sens est lu par les lecteurs d'écran), puis juste ✓, raté ✗ ou en attente. */
function Choix({ icone, label, sens, correct }: { icone: string; label: string; sens: string; correct: boolean | null }) {
  return (
    <li className="flex items-center justify-between gap-2 text-xs text-zinc-300">
      <span className="min-w-0 truncate">
        <span aria-hidden>{icone} </span>
        <span className="sr-only">{sens} : </span>
        {label}
      </span>
      {correct === null ? (
        <span className="shrink-0 text-doux">En attente</span>
      ) : (
        <span className={cn("grid size-5 shrink-0 place-items-center rounded-md text-xs font-bold text-black", correct ? "bg-vert" : "bg-rouge")}>
          <span aria-hidden>{correct ? "✓" : "✗"}</span>
          <span className="sr-only">{correct ? "Juste" : "Raté"}</span>
        </span>
      )}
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
