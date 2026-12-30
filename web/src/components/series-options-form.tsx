import { useNavigate } from "@tanstack/react-router";
import { CoinsIcon, SwordsIcon } from "lucide-react";
import { type FormEvent, useId, useState } from "react";
import { $api, type Schemas } from "@/api/client";
import { ErrorAlert } from "@/components/query-state";
import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import { Label } from "@/components/ui/label";
import { cn } from "@/lib/utils";

/** Les options d'une Série : son format, l'étiquette Fearless et son mode de draft (ADR 0032). */
export interface SeriesOptions {
  format: number;
  fearless: boolean;
  modeDeDraft: Schemas["ModeDeDraft"];
}

/** Le side de l'Équipe A pour la game 1, choisi à la création ; ensuite, le perdant choisit (ADR 0030). */
export type SideDeLaGame1 = "blue" | "red" | "pile-ou-face";

const sides = [
  { valeur: "pile-ou-face", label: "Pile ou face", pastille: "bg-white/15", coche: "" },
  { valeur: "blue", label: "A blue", pastille: "bg-bleu", coche: "has-checked:border-bleu has-checked:bg-bleu/25 has-checked:text-white" },
  { valeur: "red", label: "A red", pastille: "bg-rouge", coche: "has-checked:border-rouge has-checked:bg-rouge/25 has-checked:text-white" },
] as const;

const carte = "flex flex-col gap-2 rounded-xl border border-white/10 bg-plan/90 p-4";
const titreDeCarte = "mb-2 text-xs font-semibold tracking-wider text-doux uppercase";
const tuile =
  "flex cursor-pointer rounded-lg border border-white/10 text-doux transition-colors hover:border-white/40 hover:text-white has-checked:border-white has-checked:bg-white has-checked:text-black has-focus-visible:ring-2 has-focus-visible:ring-white";

/** Après la création : fixe le side de la game 1, puis ouvre l'Écran de préparation de la nouvelle Série. */
export function useOuvrirLaNouvelleSerie() {
  const navigate = useNavigate();
  const choisirSide = $api.useMutation("put", "/series/{id}/side");
  return async (seriesId: number, side: SideDeLaGame1) => {
    // Un échec ici ne perd rien : le side se choisit encore depuis la page de la Série.
    await choisirSide.mutateAsync({ params: { path: { id: seriesId } }, body: { side } }).catch(() => undefined);
    await navigate({ to: "/series/$seriesId/preparation", params: { seriesId: String(seriesId) } });
  };
}

const formats = [1, 2, 3, 5] as const;
const modes = [
  { valeur: "Tournament", label: "Tournament", aide: "Bans et picks sur le site avant chaque game" },
  { valeur: "BlindPick", label: "Blind pick", aide: "Pas de draft sur le site : chacun choisit son champion dans le client" },
] as const;

/** Le formulaire des options d'une nouvelle Série : validation du Picker et Revanche. */
export function SeriesOptionsForm({
  initial = { format: 3, fearless: false, modeDeDraft: "Tournament" },
  submitLabel,
  pending,
  error,
  onSubmit,
}: {
  initial?: SeriesOptions;
  submitLabel: string;
  pending: boolean;
  error: unknown;
  onSubmit: (options: SeriesOptions, side: SideDeLaGame1) => void;
}) {
  const id = useId();
  const [format, setFormat] = useState(String(initial.format));
  const [fearless, setFearless] = useState(initial.fearless);
  const [modeDeDraft, setModeDeDraft] = useState(initial.modeDeDraft);
  const [side, setSide] = useState<SideDeLaGame1>("pile-ou-face");

  function submit(event: FormEvent) {
    event.preventDefault();
    onSubmit({ format: Number(format), fearless, modeDeDraft }, side);
  }

  return (
    <form onSubmit={submit} className="flex flex-col gap-4">
      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-[auto_1.3fr_1.2fr_1fr]">
        <fieldset className={carte}>
          <legend className="sr-only">Format</legend>
          <span aria-hidden className={titreDeCarte}>Format</span>
          <div className="grid grid-cols-4 gap-1.5">
            {formats.map((f) => (
              <label key={f} className={cn(tuile, "flex-col items-center px-3 py-2")}>
                <input type="radio" name={`${id}-format`} value={f} checked={format === String(f)} onChange={() => setFormat(String(f))} className="sr-only" />
                <span className="titre text-2xl leading-none">BO{f}</span>
                <span aria-hidden className="mt-1 text-[11px] whitespace-nowrap opacity-70">{f <= 2 ? `${f} game${f > 1 ? "s" : ""}` : `${(f + 1) / 2} victoires`}</span>
              </label>
            ))}
          </div>
        </fieldset>
        <fieldset className={carte}>
          <legend className="sr-only">Mode de draft</legend>
          <span aria-hidden className={titreDeCarte}>Mode de draft</span>
          <div className="flex flex-col gap-1.5">
            {modes.map((m) => (
              <label key={m.valeur} className={cn(tuile, "flex-col px-3 py-2")}>
                <input type="radio" name={`${id}-mode`} value={m.valeur} checked={modeDeDraft === m.valeur} onChange={() => setModeDeDraft(m.valeur)} className="sr-only" />
                <span className="font-semibold">{m.label}</span>
                <span aria-hidden className="text-xs opacity-70">{m.aide}</span>
              </label>
            ))}
          </div>
        </fieldset>
        <fieldset className={carte}>
          <legend className="sr-only">Side de la game 1</legend>
          <span aria-hidden className={titreDeCarte}>Side de la game 1</span>
          <div className="grid grid-cols-3 gap-1.5">
            {sides.map((s) => (
              <label key={s.valeur} className={cn(tuile, "flex-col items-center justify-center gap-1 px-2 py-2 text-center", s.coche)}>
                <input type="radio" name={`${id}-side`} value={s.valeur} checked={side === s.valeur} onChange={() => setSide(s.valeur)} className="sr-only" />
                <span aria-hidden className={cn("grid size-6 place-items-center rounded-full", s.pastille)}>{s.valeur === "pile-ou-face" && <CoinsIcon className="size-4" />}</span>
                <span className="text-sm font-semibold">{s.label}</span>
              </label>
            ))}
          </div>
          <p className="mt-2 text-xs text-doux">Ensuite, le perdant de chaque game choisit.</p>
        </fieldset>
        <div className={cn(carte, "justify-between")}>
          <span aria-hidden className={titreDeCarte}>Option</span>
          <div className="flex min-h-11 items-center gap-3">
            <Checkbox id={`${id}-fearless`} checked={fearless} onCheckedChange={(v) => setFearless(v === true)} className="size-6" />
            <Label htmlFor={`${id}-fearless`} className="titre text-2xl">Fearless</Label>
          </div>
          <p className="text-xs text-doux">
            {modeDeDraft === "BlindPick" ? "En Blind pick : les rôles sont figés après la game 1." : "Un champion joué ne peut plus être repris dans la série."}
          </p>
        </div>
      </div>
      <Button type="submit" size="lg" disabled={pending} className="h-14 self-end px-10 text-lg">
        <SwordsIcon />
        {submitLabel}
      </Button>
      {error ? <ErrorAlert error={error} /> : null}
    </form>
  );
}
