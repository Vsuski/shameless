import { useQuery, useQueryClient } from "@tanstack/react-query";
import { GlobeIcon, LinkIcon, LockIcon } from "lucide-react";
import { $api } from "@/api/client";
import { BoutonCopier } from "@/components/bouton-copier";
import { ErrorAlert } from "@/components/query-state";
import { Button } from "@/components/ui/button";
import { lienPublicUrl } from "@/lib/liens";
import { sessionQuery } from "@/lib/session";

/** Le lien public d'une game ou d'une Série, pour les Administrateurs : qui l'a la voit sans compte, jusqu'à ce qu'elle redevienne privée. */
export function BoutonsDePartage({ type, id }: { type: "games" | "series"; id: number }) {
  const session = useQuery(sessionQuery);
  const queryClient = useQueryClient();
  const admin = session.data?.isAdmin === true && id > 0;
  // Les deux routes ont le même contrat.
  const chemin = `/${type}/{id}/lien-public` as "/games/{id}/lien-public";
  const params = { params: { path: { id } } };
  const actuel = $api.useQuery("get", chemin, params, { enabled: admin });
  const apres = { onSuccess: () => queryClient.invalidateQueries({ queryKey: ["get", chemin] }) };
  const publier = $api.useMutation("put", chemin, apres);
  const retirer = $api.useMutation("delete", chemin, apres);
  if (!admin || !actuel.data) return null;

  const { lien } = actuel.data;
  const enCours = publier.isPending || retirer.isPending;
  const erreur = publier.error ?? retirer.error;
  return (
    <span className="flex flex-wrap items-center gap-2">
      {lien === null ? (
        <Button variant="outline" size="sm" disabled={enCours} title="Crée un lien que tout le monde peut ouvrir, sans compte" onClick={() => publier.mutate(params)}>
          <GlobeIcon /> Rendre publique
        </Button>
      ) : (
        <>
          <BoutonCopier nom="Copier le lien public" valeur={lienPublicUrl(type === "games" ? "game" : "serie", lien)} icone={LinkIcon} />
          <Button variant="outline" size="sm" disabled={enCours} title="Le lien ne marchera plus" onClick={() => retirer.mutate(params)}>
            <LockIcon /> Rendre privée
          </Button>
        </>
      )}
      {erreur != null && <ErrorAlert error={erreur} />}
    </span>
  );
}
