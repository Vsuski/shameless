import type { CostTier } from "@/lib/cost";
import { normalizeTier, rankLabel, roleLabel } from "@/lib/ranks";
import { soloQTierClasses } from "@/lib/tier-styles";
import { cn } from "@/lib/utils";

export function RankIcon({ tier, className }: { tier: string | null; className?: string }) {
  return <img src={`/ranks/${normalizeTier(tier).toLowerCase()}.svg`} alt="" className={cn("size-5", className)} />;
}

/** Rang SoloQ (ou peak) avec l'icône et la couleur de son tier. */
export function RankBadge({
  tier,
  division,
  lp,
  className,
}: {
  tier: string | null;
  division: number | null;
  lp: number | null;
  className?: string;
}) {
  return (
    <span
      className={cn(
        "inline-flex items-center gap-1.5 rounded-md border px-2 py-0.5 text-xs font-semibold",
        soloQTierClasses[normalizeTier(tier)],
        className,
      )}
    >
      <RankIcon tier={tier} className="size-4" />
      {rankLabel(tier, division, lp)}
    </span>
  );
}

/** Le poro d'un tier de cost. C, B et A ne diffèrent que par la couleur : toujours écrire la lettre à côté. */
export function LogoDuCost({ tier, className }: { tier: CostTier; className: string }) {
  return <img src={`/cost/${tier.toLowerCase()}.webp`} alt="" className={cn("shrink-0", className)} />;
}

const ETIQUETTE_PLACEMENT =
  "inline-block shrink-0 rounded border border-or/60 bg-black/70 px-1.5 py-0.5 font-sans text-[11px] leading-none font-semibold tracking-normal whitespace-nowrap text-[#f2c14e] normal-case";

/** Sur une game de la fiche : elle compte dans le placement. Au-delà de 5 (aucune game notée avant), sans le compte. */
export function EtiquetteGameDePlacement({ numero }: { numero: number | null | undefined }) {
  if (numero == null) return null;
  return (
    <span title="Game de placement : elle compte dans les 5 games qui fixent le cost" className={cn(ETIQUETTE_PLACEMENT, "self-start")}>
      Placement{numero <= 5 && ` ${numero}/5`}
    </span>
  );
}

/** À côté du cost d'un Joueur : il n'est pas encore définitif. Rien une fois le placement fini. */
export function EtiquettePlacement({ joueur, className }: { joueur: { isPlacement?: boolean }; className?: string }) {
  if (!joueur.isPlacement) return null;
  return (
    <span
      title="Cost provisoire : le placement finit après 5 games au total, dont une avec les stats du Companion"
      className={cn(ETIQUETTE_PLACEMENT, className)}
    >
      Placement
    </span>
  );
}

export function RoleIcon({ role, className }: { role: string | null; className?: string }) {
  const label = roleLabel(role);
  if (!label || !role) return null;
  return <img src={`/roles/${role.toLowerCase()}.png`} alt={label} title={label} className={cn("size-4 opacity-70", className)} />;
}
