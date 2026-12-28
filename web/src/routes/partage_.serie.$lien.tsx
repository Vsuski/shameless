import { createFileRoute } from "@tanstack/react-router";
import { useState } from "react";
import { $api } from "@/api/client";
import { GamePublique } from "@/components/game-publique";
import { Page } from "@/components/page";
import { ErrorAlert, LoadingRows } from "@/components/query-state";
import { Button } from "@/components/ui/button";
import { outcomeLabel } from "@/lib/series";

/** Une Série publique, ouverte à tous par son lien : son score, puis une game à la fois. */
export const Route = createFileRoute("/partage_/serie/$lien")({ component: SeriePartagee });

function SeriePartagee() {
  const { lien } = Route.useParams();
  const serie = $api.useQuery("get", "/partage/series/{lien}", { params: { path: { lien } } });
  const [choisie, setChoisie] = useState(0);
  if (serie.isPending) return <Page><LoadingRows /></Page>;
  if (serie.isError) return <Page><ErrorAlert error={serie.error} /></Page>;

  const { format, teamAWins, teamBWins, games } = serie.data;
  const game = games[choisie];
  return (
    <>
      <div className="mx-auto flex w-full max-w-7xl flex-wrap items-end justify-between gap-4 px-3 py-6 sm:px-6">
        <div>
          <h1 className="titre text-5xl">Série BO{format}, {teamAWins} – {teamBWins}</h1>
          <p className="mt-1 text-doux">{outcomeLabel(serie.data)}</p>
        </div>
        <nav aria-label="Games de la série" className="flex flex-wrap gap-2">
          {games.map((g, i) => (
            <Button key={g} variant={i === choisie ? "default" : "outline"} aria-pressed={i === choisie} onClick={() => setChoisie(i)}>
              Game {i + 1}
            </Button>
          ))}
        </nav>
      </div>
      {game ? <GamePublique key={game} lien={game} /> : <Page><p className="text-doux">Aucune game terminée pour l'instant.</p></Page>}
    </>
  );
}
