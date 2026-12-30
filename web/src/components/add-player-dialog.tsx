import { useQueryClient } from "@tanstack/react-query";
import { useNavigate } from "@tanstack/react-router";
import { CheckIcon, Loader2Icon } from "lucide-react";
import { useEffect, useEffectEvent, useState, type FormEvent, type ReactNode } from "react";
import { $api, type Schemas } from "@/api/client";
import { ErrorAlert } from "@/components/query-state";
import { EtiquettePlacement, LogoDuCost, RankBadge } from "@/components/rank";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { COST_TIERS, costText, costTier } from "@/lib/cost";
import { cn } from "@/lib/utils";

/** Le temps de voir le rang et le cost trouvés avant de passer à la suite. */
const LECTURE_MS = 2200;
/** Quand relire le Joueur : son peak, son rôle, son champion et sa photo arrivent après l'ajout, lus en arrière-plan. */
const RELECTURES_MS = [35_000, 70_000];

/** Ajout d'un Joueur : prénom et RiotId, puis ce que l'API fait pendant qu'elle le fait. */
export function AddPlayerDialog({
  open,
  onOpenChange,
  onAjoute,
}: {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  /** Que faire du nouveau Joueur ; par défaut, ouvrir sa fiche. */
  onAjoute?: (playerId: number) => void;
}) {
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <AddPlayerForm onFermer={() => onOpenChange(false)} onAjoute={onAjoute} />
      </DialogContent>
    </Dialog>
  );
}

function AddPlayerForm({ onFermer, onAjoute }: { onFermer: () => void; onAjoute?: (playerId: number) => void }) {
  const [prenom, setPrenom] = useState("");
  const [riotId, setRiotId] = useState("");
  const navigate = useNavigate();
  const queryClient = useQueryClient();

  const save = $api.useMutation("post", "/players", {
    onSuccess: () => {
      const relire = () => {
        for (const url of ["/players", "/players/{playerId}", "/players/{playerId}/fiche"]) void queryClient.invalidateQueries({ queryKey: ["get", url] });
      };
      relire();
      for (const delai of RELECTURES_MS) setTimeout(relire, delai);
    },
  });

  // Fenêtre fermée entre-temps : le Joueur est ajouté quand même, sans changer de page.
  const ajoute = save.data;
  const continuer = useEffectEvent((id: number) => {
    onFermer();
    if (onAjoute) onAjoute(id);
    else void navigate({ to: "/joueurs/$playerId", params: { playerId: String(id) } });
  });
  useEffect(() => {
    if (!ajoute) return;
    const minuteur = setTimeout(() => continuer(ajoute.id), LECTURE_MS);
    return () => clearTimeout(minuteur);
  }, [ajoute]);

  function onSubmit(event: FormEvent) {
    event.preventDefault();
    save.mutate({ body: { prenom: prenom.trim(), riotId: riotId.trim() } });
  }

  if (save.isPending || ajoute) return <AjoutEnCours prenom={prenom.trim()} riotId={riotId.trim()} ajoute={ajoute} />;

  return (
    <>
      <DialogHeader>
        <DialogTitle>Ajouter un joueur</DialogTitle>
        <DialogDescription>Son rang SoloQ donne son cost de départ, son peak pourra le relever.</DialogDescription>
      </DialogHeader>
      <form onSubmit={onSubmit} className="flex flex-col gap-4">
        <div className="flex flex-col gap-2">
          <Label htmlFor="prenom">Prénom</Label>
          <Input id="prenom" value={prenom} onChange={(e) => setPrenom(e.target.value)} required />
        </div>
        <div className="flex flex-col gap-2">
          <Label htmlFor="riotId">RiotId</Label>
          <Input id="riotId" placeholder="Pseudo#TAG" value={riotId} onChange={(e) => setRiotId(e.target.value)} required />
        </div>
        {save.isError && <ErrorAlert error={save.error} />}
        <DialogFooter>
          <Button type="button" variant="outline" onClick={onFermer}>
            Annuler
          </Button>
          <Button type="submit" disabled={!prenom.trim() || !riotId.trim()}>
            Ajouter {prenom.trim()}
          </Button>
        </DialogFooter>
      </form>
    </>
  );
}

/** Les six poros du cost cherchent, puis celui du nouveau Joueur sort du rang. */
function AjoutEnCours({ prenom, riotId, ajoute }: { prenom: string; riotId: string; ajoute?: Schemas["PlayerResponse"] }) {
  const tier = ajoute && costTier(ajoute.currentCost);
  return (
    <>
      <DialogHeader>
        <DialogTitle>{ajoute ? `${prenom} est dans la liste` : `Ajout de ${prenom}`}</DialogTitle>
        <DialogDescription role="status">
          {ajoute ? "Son peak, son rôle, son champion et sa photo arrivent dans la minute." : `On cherche ${riotId} chez Riot, quelques secondes…`}
        </DialogDescription>
      </DialogHeader>
      <div aria-hidden className={cn("flex h-24 items-end justify-center gap-1.5 sm:gap-3", !tier && "poros-cherchent")}>
        {COST_TIERS.toReversed().map((t) => (
          <span key={t} className={cn("transition-all duration-500", tier && t !== tier && "opacity-20 grayscale")}>
            <LogoDuCost tier={t} className={cn("size-11 transition-all duration-500 sm:size-14", t === tier && "posee size-20 sm:size-24")} />
          </span>
        ))}
      </div>
      <ol className="etapes-ajout flex flex-col gap-2">
        <Etape titre="Compte Riot et rang" etat={ajoute ? "fait" : "enCours"}>
          {ajoute && <RankBadge tier={ajoute.rankTier} division={ajoute.rankDivision} lp={ajoute.lp} />}
        </Etape>
        <Etape titre="Calcul de son cost" etat={ajoute ? "fait" : "aVenir"}>
          {ajoute && (
            <span className="flex items-center gap-2 font-semibold">
              {tier} · {costText(ajoute.currentCost)}
              <EtiquettePlacement joueur={ajoute} />
            </span>
          )}
        </Etape>
        <Etape titre="Ajout à la liste des joueurs" etat={ajoute ? "fait" : "aVenir"} />
      </ol>
    </>
  );
}

function Etape({ titre, etat, children }: { titre: string; etat: "fait" | "enCours" | "aVenir"; children?: ReactNode }) {
  return (
    <li className={cn("flex min-h-11 items-center gap-3 rounded-lg bg-plan px-3.5 text-sm transition-opacity duration-500", etat === "aVenir" && "opacity-45")}>
      <span className="grid size-5 shrink-0 place-items-center">
        {etat === "fait" ? (
          <CheckIcon className="tampon size-5 text-emerald-400" />
        ) : etat === "enCours" ? (
          <Loader2Icon className="size-5 animate-spin" />
        ) : (
          <span className="size-2 rounded-full bg-gris" />
        )}
      </span>
      <span className="flex-1">{titre}</span>
      {children && <span className="surgit">{children}</span>}
    </li>
  );
}
