import { createFileRoute } from "@tanstack/react-router";
import { $api } from "@/api/client";
import { Page } from "@/components/page";
import { ErrorAlert, LoadingRows } from "@/components/query-state";
import { RecitDeGame } from "@/components/recit-de-game";

/** La page d'une Game : c'est le lien de récap posté par le bot Discord. */
export const Route = createFileRoute("/_connecte/games/$gameId")({
  component: GamePage,
});

function GamePage() {
  const { gameId } = Route.useParams();
  const game = $api.useQuery("get", "/games/{id}", { params: { path: { id: Number(gameId) } } });

  if (game.isPending) return <Page><LoadingRows /></Page>;
  if (game.isError) return <Page><ErrorAlert error={game.error} /></Page>;
  return <RecitDeGame key={gameId} game={game.data} />;
}
