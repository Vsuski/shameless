import { useEffect, useState } from "react";
import type { Schemas } from "@/api/client";
import { ClipMiniature } from "@/components/clip-video";
import { cn } from "@/lib/utils";

/** Les clips d'une game, l'un après l'autre comme des stories ; un clic lit celui affiché. Le pointeur ou le focus arrête le défilé. */
export function DiaporamaDeClips({ clips, onClip }: { clips: Schemas["ClipDeLaListe"][]; onClip: (id: number) => void }) {
  const [tour, setTour] = useState(0);
  const [arrete, setArrete] = useState(false);
  const total = clips.length;
  const actuel = tour % total;
  const clip = clips[actuel]!;

  useEffect(() => {
    if (total < 2 || arrete || window.matchMedia?.("(prefers-reduced-motion: reduce)").matches) return;
    const defile = setInterval(() => setTour((t) => t + 1), 2500);
    return () => clearInterval(defile);
  }, [total, arrete]);

  return (
    <button
      type="button"
      aria-label={total > 1 ? `Lire le clip de ${clip.auteurNom}, ${actuel + 1} sur ${total}` : `Lire le clip de ${clip.auteurNom}`}
      onClick={() => onClip(clip.id)}
      onPointerEnter={() => setArrete(true)}
      onPointerLeave={() => setArrete(false)}
      onFocus={() => setArrete(true)}
      onBlur={() => setArrete(false)}
      className="scene relative min-h-28 overflow-hidden rounded-xl text-left"
    >
      {clips.map(
        (c, i) =>
          // Seuls le clip affiché et ses voisins chargent leur vidéo.
          [0, 1, total - 1].includes((i - actuel + total) % total) && (
            <ClipMiniature key={c.id} clipId={c.id} className={cn("absolute inset-0 size-full rounded-none transition-opacity duration-700", i !== actuel && "opacity-0")} />
          ),
      )}
      <span className="absolute inset-0 bg-linear-to-t from-black/90 via-black/10 to-black/40" />
      {total > 1 && (
        <span aria-hidden className="absolute inset-x-3 top-2.5 flex gap-1">
          {clips.map((c, i) => (
            <span key={c.id} className={cn("h-1 flex-1 rounded-full", i === actuel ? "bg-white" : "bg-white/35")} />
          ))}
        </span>
      )}
      <span className="absolute inset-x-3 bottom-2.5 flex items-baseline justify-between gap-2">
        <span className="truncate font-semibold">Clip de {clip.auteurNom}</span>
        {total > 1 && (
          <span className="chiffre shrink-0 text-sm">
            {actuel + 1}/{total}
          </span>
        )}
      </span>
    </button>
  );
}
