import { TrophyIcon } from "lucide-react";
import { $api, type Schemas } from "@/api/client";
import { ErrorAlert } from "@/components/query-state";
import { Button } from "@/components/ui/button";

/** Une game jouée sans passer par la draft du site : on dit qui a gagné, le rapport s'importe plus tard, ou jamais. */
export function GameDejaJouee({ series, onAjoutee }: { series: Schemas["SeriesResponse"]; onAjoutee: () => unknown }) {
  const ajouter = $api.useMutation("post", "/series/{id}/games-jouees", { onSuccess: onAjoutee });
  const numero = series.games.length + 1;
  return (
    <div role="group" aria-label={`Game ${numero} déjà jouée`} className="flex flex-col gap-2">
      <p>
        <strong>Game {numero} déjà jouée ?</strong> Dis qui a gagné, sans draft. Le rapport pourra être importé plus tard, ou jamais.
      </p>
      <div className="flex flex-wrap gap-2">
        {(["A", "B"] as const).map((winner) => (
          <Button
            key={winner}
            variant="outline"
            disabled={ajouter.isPending}
            onClick={() => ajouter.mutate({ params: { path: { id: series.seriesId } }, body: { winner } })}
          >
            <TrophyIcon />
            Victoire Équipe {winner}
          </Button>
        ))}
      </div>
      {ajouter.isError && <ErrorAlert error={ajouter.error} />}
    </div>
  );
}
