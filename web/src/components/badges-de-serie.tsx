import type { Schemas } from "@/api/client";
import { Badge } from "@/components/ui/badge";

/** Les règles d'une Série à côté de son titre : Fearless, Blind pick. */
export function BadgesDeSerie({ series }: { series: Pick<Schemas["SeriesResponse"], "fearless" | "modeDeDraft"> }) {
  return (
    <>
      {series.fearless && <Badge variant="outline">Fearless</Badge>}
      {series.modeDeDraft === "BlindPick" && <Badge variant="outline">Blind pick</Badge>}
    </>
  );
}
