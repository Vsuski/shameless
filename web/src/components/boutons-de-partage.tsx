import { useQuery, useQueryClient } from "@tanstack/react-query";
import { GlobeIcon, LinkIcon, LockIcon } from "lucide-react";
import { $api } from "@/api/client";
import { BoutonCopier } from "@/components/bouton-copier";
import { ErrorAlert } from "@/components/query-state";
import { Button } from "@/components/ui/button";
import { instanceQuery } from "@/lib/instance";
import { lienPublicUrl } from "@/lib/liens";
import { sessionQuery } from "@/lib/session";

/** Publique ou privée, pour les Administrateurs. Publique au départ ; privée, une game ou une Série ne se voit plus sans compte. */
export function BoutonsDePartage({ type, id }: { type: "games" | "series"; id: number }) {
  const session = useQuery(sessionQuery);
  const instance = useQuery(instanceQuery);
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

  const { lien, privee } = actuel.data;
  const enCours = publier.isPending || retirer.isPending;
  const erreur = publier.error ?? retirer.error;
  // Sur un site public, l'adresse de la page suffit ; sur un site privé, il faut un lien qui ouvre sans compte.
  const adresse = lien !== null ? lienPublicUrl(type === "games" ? "game" : "serie", lien)
    : instance.data?.sitePublic ? `${window.location.origin}/${type}/${id}` : null;
  return (
    <span className="flex flex-wrap items-center gap-2">
      {privee ? (
        <Button variant="outline" size="sm" disabled={enCours} title="Privée : il faut un compte pour la voir. La rendre visible par tous." onClick={() => publier.mutate(params)}>
          <GlobeIcon /> Rendre publique
        </Button>
      ) : (
        <>
          {adresse !== null ? (
            <BoutonCopier nom="Copier le lien public" valeur={adresse} icone={LinkIcon} />
          ) : (
            <Button variant="outline" size="sm" disabled={enCours} title="Crée un lien que tout le monde peut ouvrir, sans compte" onClick={() => publier.mutate(params)}>
              <LinkIcon /> Créer un lien public
            </Button>
          )}
          <Button variant="outline" size="sm" disabled={enCours} title="Il faudra un compte pour la voir, et son lien public ne marchera plus" onClick={() => retirer.mutate(params)}>
            <LockIcon /> Rendre privée
          </Button>
        </>
      )}
      {erreur != null && <ErrorAlert error={erreur} />}
    </span>
  );
}
