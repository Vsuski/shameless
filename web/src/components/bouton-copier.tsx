import { CheckIcon, type LucideIcon } from "lucide-react";
import { useState } from "react";
import { Button } from "@/components/ui/button";

/** Copie une valeur sans l'afficher : les liens et le code sont des secrets. */
export function BoutonCopier({ nom, valeur, icone: Icone }: { nom: string; valeur: string; icone: LucideIcon }) {
  const [copie, setCopie] = useState(false);
  const copier = async () => {
    await navigator.clipboard.writeText(valeur);
    setCopie(true);
    window.setTimeout(() => setCopie(false), 2000);
  };
  return (
    <Button variant="outline" size="sm" title={`Copier : ${nom}`} onClick={() => void copier()}>
      {copie ? <CheckIcon className="text-vert" /> : <Icone />}
      {copie ? "Copié" : nom}
    </Button>
  );
}
