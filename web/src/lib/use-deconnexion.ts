import { useQueryClient } from "@tanstack/react-query";
import { useNavigate } from "@tanstack/react-router";
import { $api } from "@/api/client";
import { sessionQuery } from "@/lib/session";

/** Une fois la session terminée par l'API : vide le cache et renvoie à l'accueil. */
function useFinDeSession() {
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  return async () => {
    queryClient.removeQueries();
    queryClient.setQueryData(sessionQuery.queryKey, null);
    await navigate({ to: "/" });
  };
}

export const useDeconnexion = () => $api.useMutation("post", "/auth/logout", { onSuccess: useFinDeSession() });

/** Supprime le compte de la personne connectée ; ses games restent. */
export const useSuppressionDuCompte = () => $api.useMutation("delete", "/auth/me", { onSuccess: useFinDeSession() });
