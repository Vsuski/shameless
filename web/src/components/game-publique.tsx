import { $api } from "@/api/client";
import { Page } from "@/components/page";
import { ErrorAlert, LoadingRows } from "@/components/query-state";
import { RecitDeGame } from "@/components/recit-de-game";

/** La page d'une game lue par son lien public, ou par celui de sa Série. */
export function GamePublique({ lien }: { lien: string }) {
  const game = $api.useQuery("get", "/partage/games/{lien}", { params: { path: { lien } } });
  if (game.isPending) return <Page><LoadingRows /></Page>;
  if (game.isError) return <Page><ErrorAlert error={game.error} /></Page>;
  return <RecitDeGame game={game.data} lien={lien} />;
}
