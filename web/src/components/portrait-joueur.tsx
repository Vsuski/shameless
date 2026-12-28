import { useState } from "react";
import { fondDesInitiales, initiales } from "@/components/avatar-joueur";
import { portraitUrl, splashUrl } from "@/lib/images-de-champion";
import { useJoueurs } from "@/lib/use-joueurs";
import { cn } from "@/lib/utils";

/**
 * L'image d'un Joueur, qui remplit son cadre : l'illustration de son champion (celui de la game, sinon son plus
 * joué), à défaut sa photo, à défaut ses initiales. `champion={null}`, le champion inconnu d'une game : ses initiales, jamais un champion qu'il n'a pas joué. En grand, sa bannière choisie passe devant son plus joué. Décorative : le nom est toujours écrit à côté.
 */
export function PortraitJoueur({
  playerId,
  prenom,
  champion,
  skin,
  large = false,
  className,
}: {
  playerId?: number;
  prenom: string;
  champion?: string | null;
  /** Le skin joué dans la game, null s'il est inconnu (tenue de base) ; absent hors d'une game. */
  skin?: number | null;
  /** L'illustration en largeur, pour un grand cadre. */
  large?: boolean;
  className?: string;
}) {
  const joueur = useJoueurs().get(playerId ?? -1);
  const [enEchec, setEnEchec] = useState<string[]>([]);
  const id = champion ?? joueur?.championFavori;
  const image = large ? splashUrl : portraitUrl;
  const urls =
    champion === null
      ? []
      : [large && !champion && joueur?.banniereUrl, id && image(id, skin === null ? 0 : skin), id && skin && image(id, 0), joueur?.avatarUrl];
  const url = urls.find((u): u is string => !!u && !enEchec.includes(u));

  if (!url) {
    return (
      <span aria-hidden className={cn("portrait flex items-center justify-center bg-plan2", fondDesInitiales(prenom), className)}>
        <span className="titre text-5xl text-white/40">{initiales(prenom)}</span>
      </span>
    );
  }
  return (
    <img
      src={url}
      alt=""
      loading="lazy"
      onError={() => setEnEchec((l) => [...l, url])}
      // Une photo de profil est trop petite pour un grand cadre : floue, elle ne donne que sa couleur.
      className={cn("portrait", large && url === joueur?.avatarUrl && "scale-125 blur-2xl", className)}
    />
  );
}
