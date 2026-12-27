import { useQuery } from "@tanstack/react-query";
import { useMemo } from "react";
import { $api, type Schemas } from "@/api/client";
import { instanceQuery } from "@/lib/instance";
import { useConnecte } from "@/lib/session";

/** Tous les Joueurs par id : de quoi donner un visage (champion favori, photo) à un joueur d'une Équipe ou d'un classement. */
export function useJoueurs(): ReadonlyMap<number, Schemas["PlayerDto"]> {
  // Une page ouverte par un lien, sur un site privé : la liste serait refusée, et le visiteur renvoyé à la connexion.
  const connecte = useConnecte();
  const enabled = !!useQuery(instanceQuery).data?.sitePublic || connecte;
  const { data } = $api.useQuery("get", "/players", undefined, { staleTime: 60_000, enabled });
  return useMemo(() => new Map((data ?? []).map((p) => [p.id, p])), [data]);
}
