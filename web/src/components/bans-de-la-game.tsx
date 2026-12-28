import { BanIcon } from "lucide-react";
import { $api } from "@/api/client";
import { useChampions } from "@/lib/draft-champions-queries";
import { cn } from "@/lib/utils";

/** Les bans d'une Équipe dans une game. Rien sans Draft de champions sur le site, ni si elle ne se lit pas. */
export function BansDeLEquipe({ gameId, equipe, className }: { gameId: number; equipe: string; className?: string }) {
  // Une game de test (id négatif) n'a pas de draft.
  const draft = $api.useQuery("get", "/games/{gameId}/draft-champions", { params: { path: { gameId } } }, { retry: false, enabled: gameId > 0 });
  const champions = useChampions();
  const bans = draft.data?.terminee ? draft.data.actions.filter((a) => a.action === "ban" && a.equipe === equipe) : [];
  if (bans.length === 0) return null;

  return (
    <div className={cn("flex items-center gap-2", className)}>
      <span className="flex items-center gap-1.5 text-sm text-doux">
        <BanIcon aria-hidden className="size-4" />
        Bans
      </span>
      <ol aria-label={`Bans de l'équipe ${equipe}`} className="flex gap-1.5">
        {bans.map((b) => {
          const champion = champions.data?.find((c) => c.id === b.championId);
          const nom = champion?.name ?? b.championId;
          return (
            <li key={b.numero} title={nom} className="draft-ban relative size-9 overflow-hidden bg-plan2">
              <img src={champion?.imageUrl} alt={`${nom} banni`} className="size-full brightness-90 grayscale" />
              <span className="draft-raie" />
            </li>
          );
        })}
      </ol>
    </div>
  );
}
