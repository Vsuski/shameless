import { MoonIcon, SlidersHorizontalIcon, SunIcon } from "lucide-react";
import { DropdownMenu, DropdownMenuCheckboxItem, DropdownMenuContent, DropdownMenuItem, DropdownMenuSeparator, DropdownMenuTrigger } from "@/components/ui/dropdown-menu";
import { type Affichage, changerAffichage } from "@/lib/affichage-du-replay";

const CHOIX = [
  ["annonces", "Annonces"],
  ["vignette", "Vignette « ailleurs »"],
  ["trainees", "Traînées"],
  ["teleportations", "Téléportations"],
  ["noms", "Noms sur la carte"],
  ["buissons", "Buissons"],
] as const;

/** Le jour ou la nuit, ce qu'on veut voir du replay, et les raccourcis. */
export function MenuAffichage({ affichage, onAide }: { affichage: Affichage; onAide: () => void }) {
  return (
    <DropdownMenu modal={false}>
      <DropdownMenuTrigger asChild>
        <button type="button" aria-label="Affichage" title="Affichage" className="flex size-10 shrink-0 items-center justify-center rounded-lg text-zinc-300 hover:bg-white/12 hover:text-white">
          <SlidersHorizontalIcon className="size-4.5" />
        </button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end" className="max-h-(--radix-dropdown-menu-content-available-height) w-60 overflow-y-auto">
        <DropdownMenuItem onSelect={() => changerAffichage({ jour: !affichage.jour })} className="min-h-10">
          {affichage.jour ? <MoonIcon /> : <SunIcon />}
          {affichage.jour ? "Passer à la nuit" : "Passer au jour"}
        </DropdownMenuItem>
        <DropdownMenuSeparator />
        {CHOIX.map(([cle, nom]) => (
          // Le menu reste ouvert : on règle souvent plusieurs choses d'affilée.
          <DropdownMenuCheckboxItem key={cle} checked={affichage[cle]} onSelect={(e) => e.preventDefault()} onCheckedChange={(coche) => changerAffichage({ [cle]: coche })} className="min-h-10">
            {nom}
          </DropdownMenuCheckboxItem>
        ))}
        <DropdownMenuSeparator />
        <DropdownMenuItem onSelect={onAide} className="min-h-10">
          Raccourcis clavier
          <kbd className="ml-auto rounded bg-white/15 px-1.5 font-sans text-xs">?</kbd>
        </DropdownMenuItem>
      </DropdownMenuContent>
    </DropdownMenu>
  );
}
