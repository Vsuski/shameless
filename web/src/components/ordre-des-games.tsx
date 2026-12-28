import { useQuery, useQueryClient } from "@tanstack/react-query";
import { ArrowDownIcon, ArrowUpDownIcon, ArrowUpIcon } from "lucide-react";
import { useState } from "react";
import { $api, type Schemas } from "@/api/client";
import { ErrorAlert } from "@/components/query-state";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { dureeLabel } from "@/lib/game";
import { sessionQuery } from "@/lib/session";

type Game = Schemas["GameHistoryResponse"];

/** Changer le numéro des games d'une Série : Administrateurs, à partir de deux games. */
export function OrdreDesGames({ seriesId, games }: { seriesId: number; games: Game[] }) {
  const session = useQuery(sessionQuery);
  const queryClient = useQueryClient();
  const [ordre, setOrdre] = useState<Game[] | null>(null);
  const enregistrer = $api.useMutation("put", "/series/{id}/ordre", {
    onSuccess: async () => {
      await queryClient.invalidateQueries();
      setOrdre(null);
    },
  });
  if (session.data?.isAdmin !== true || games.length < 2) return null;

  const echanger = (i: number, j: number) => setOrdre((o) => o!.map((g, k) => (k === i ? o![j]! : k === j ? o![i]! : g)));

  return (
    <>
      <Button variant="outline" size="sm" onClick={() => { enregistrer.reset(); setOrdre(games); }}>
        <ArrowUpDownIcon />
        Changer l'ordre
      </Button>
      {ordre && (
        <Dialog open onOpenChange={(o) => !o && !enregistrer.isPending && setOrdre(null)}>
          <DialogContent>
            <DialogHeader>
              <DialogTitle>Changer l'ordre des games</DialogTitle>
              <DialogDescription>La première de la liste devient la Game 1. Les scores et les stats ne changent pas.</DialogDescription>
            </DialogHeader>
            <ol className="flex flex-col gap-2">
              {ordre.map((g, i) => {
                const mvp = [...g.teamA, ...g.teamB].find((p) => p.badge === "MeilleurePerf");
                const heure = new Date(g.playedAt).toLocaleTimeString("fr-FR", { hour: "2-digit", minute: "2-digit" });
                const infos = [heure, g.match?.durationSeconds != null && dureeLabel(g.match.durationSeconds), g.winner && `Équipe ${g.winner} gagne`, mvp && `MVP ${mvp.prenom}`];
                return (
                  <li key={g.id} className="flex items-center gap-2 rounded-lg bg-plan2 px-3 py-2">
                    <span className="min-w-0 flex-1">
                      <span className="titre block text-2xl">Game {i + 1}</span>
                      <span className="block text-sm text-doux">{infos.filter(Boolean).join(" · ")}</span>
                    </span>
                    <Button variant="ghost" size="icon" aria-label={`Monter la game ${i + 1}`} disabled={i === 0} onClick={() => echanger(i, i - 1)}>
                      <ArrowUpIcon />
                    </Button>
                    <Button variant="ghost" size="icon" aria-label={`Descendre la game ${i + 1}`} disabled={i === ordre.length - 1} onClick={() => echanger(i, i + 1)}>
                      <ArrowDownIcon />
                    </Button>
                  </li>
                );
              })}
            </ol>
            {enregistrer.isError && <ErrorAlert error={enregistrer.error} />}
            <DialogFooter>
              <Button variant="ghost" disabled={enregistrer.isPending} onClick={() => setOrdre(null)}>Annuler</Button>
              <Button
                disabled={enregistrer.isPending || ordre.every((g, i) => g === games[i])}
                onClick={() => enregistrer.mutate({ params: { path: { id: seriesId } }, body: { games: ordre.map((g) => g.id) } })}
              >
                Enregistrer
              </Button>
            </DialogFooter>
          </DialogContent>
        </Dialog>
      )}
    </>
  );
}
