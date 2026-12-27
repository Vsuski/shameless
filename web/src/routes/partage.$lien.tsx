import { createFileRoute } from "@tanstack/react-router";
import { $api } from "@/api/client";
import { Page } from "@/components/page";
import { ErrorAlert, LoadingRows } from "@/components/query-state";
import { RecitDeGame } from "@/components/recit-de-game";

/** Une game de test publique, ouverte à tous par son lien, même sur un site privé. */
export const Route = createFileRoute("/partage/$lien")({ component: GamePartagee });

function GamePartagee() {
  const { lien } = Route.useParams();
  const recap = $api.useQuery("get", "/tests/publiques/{lien}/recap", { params: { path: { lien } } });
  if (recap.isPending) return <Page><LoadingRows /></Page>;
  if (recap.isError) return <Page><ErrorAlert error={recap.error} /></Page>;
  // L'API donne à une game de test l'opposé de son numéro.
  return <RecitDeGame game={recap.data} testId={-recap.data.id} lien={lien} />;
}
