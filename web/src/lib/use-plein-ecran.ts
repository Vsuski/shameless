import { useEffect, useState } from "react";

/**
 * Le plein écran d'un élément posé en `fixed` sur toute la fenêtre. C'est la page entière qui passe en plein écran :
 * les menus, posés sur body, restent visibles. Sans plein écran natif (iPhone), l'élément recouvre quand même la fenêtre.
 */
export function usePleinEcran() {
  const [plein, setPlein] = useState(false);
  const basculer = () => {
    if (!plein) document.documentElement.requestFullscreen?.().catch(() => {});
    setPlein(!plein);
  };
  useEffect(() => {
    if (!plein) return;
    const surChangement = () => {
      if (!document.fullscreenElement) setPlein(false);
    };
    document.addEventListener("fullscreenchange", surChangement);
    document.documentElement.classList.add("overflow-hidden");
    return () => {
      document.removeEventListener("fullscreenchange", surChangement);
      document.documentElement.classList.remove("overflow-hidden");
      if (document.fullscreenElement) void document.exitFullscreen();
    };
  }, [plein]);
  return [plein, basculer] as const;
}
