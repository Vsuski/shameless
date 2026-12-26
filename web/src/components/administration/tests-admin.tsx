import { useNavigate } from "@tanstack/react-router";
import { PlayIcon } from "lucide-react";
import { $api } from "@/api/client";
import { IconeChampion } from "@/components/icones-de-jeu/icones-catalogue";
import { ErrorAlert, LoadingRows } from "@/components/query-state";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { dateHeureLabel } from "@/lib/dates";
import { dureeLabel } from "@/lib/game";

const ISSUE = { EnAttente: "En attente", Abandonnee: "Abandonnée" } as Record<string, string>;

/** L'onglet Tests : une custom contre des bots pour vérifier ce que le Companion récupère, et l'historique de ces games. */
export function TestsAdmin() {
  const navigate = useNavigate();
  const tests = $api.useQuery("get", "/tests");
  const lancer = $api.useMutation("post", "/tests", {
    onSuccess: (test) => void navigate({ to: "/tests/$testId", params: { testId: String(test.id) } }),
  });
  const ouvrir = (id: number) => void navigate({ to: "/tests/$testId", params: { testId: String(id) } });

  return (
    <div className="flex flex-col gap-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <p className="max-w-xl text-doux">
          Une custom contre des bots pour vérifier que le Companion récupère bien tout. Rien ne compte : ni classement, ni stats, ni cost, ni
          bot Discord.
        </p>
        <Button onClick={() => lancer.mutate({})} disabled={lancer.isPending}>
          <PlayIcon /> Nouvelle game de test
        </Button>
      </div>
      {lancer.isError && <ErrorAlert error={lancer.error} />}
      {tests.isPending ? (
        <LoadingRows />
      ) : tests.isError ? (
        <ErrorAlert error={tests.error} />
      ) : tests.data.length === 0 ? (
        <p className="text-doux">Aucune game de test pour l'instant.</p>
      ) : (
        <ul aria-label="Games de test" className="flex flex-col divide-y rounded-lg border">
          {tests.data.map((t) => (
            <li key={t.id}>
              <button
                type="button"
                onClick={() => ouvrir(t.id)}
                disabled={t.statut === "Abandonnee"}
                className="flex w-full items-center gap-4 p-3 text-left hover:bg-muted/50 disabled:opacity-60"
              >
                <span className="chiffre w-8 text-doux">#{t.id}</span>
                {t.championId ? <IconeChampion championId={t.championId} className="size-10 rounded-md" /> : <span className="size-10 rounded-md bg-muted" />}
                <span className="flex-1">
                  <span className="block font-semibold">{dateHeureLabel(t.lanceeLe)}</span>
                  <span className="text-sm text-doux">Lancée par {t.prenom}</span>
                </span>
                <span className="chiffre w-16 text-right">{t.dureeSecondes != null ? dureeLabel(t.dureeSecondes) : "–"}</span>
                <Badge variant={t.statut === "Recue" ? "secondary" : "outline"}>
                  {t.statut === "Recue" ? (t.victoire ? "Victoire" : "Défaite") : ISSUE[t.statut]}
                </Badge>
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
