import { createFileRoute } from "@tanstack/react-router";
import { GamePublique } from "@/components/game-publique";

/** Une game publique, ouverte à tous par son lien, même sur un site privé. */
export const Route = createFileRoute("/partage_/game/$lien")({ component: Partagee });

function Partagee() {
  return <GamePublique lien={Route.useParams().lien} />;
}
