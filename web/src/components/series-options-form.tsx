import { useNavigate } from "@tanstack/react-router";
import { SwordsIcon } from "lucide-react";
import { type FormEvent, useId, useState } from "react";
import { $api, type Schemas } from "@/api/client";
import { ErrorAlert } from "@/components/query-state";
import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import { Label } from "@/components/ui/label";

/** Les options d'une Série : son format, l'étiquette Fearless et son mode de draft (ADR 0032). */
export interface SeriesOptions {
  format: number;
  fearless: boolean;
  modeDeDraft: Schemas["ModeDeDraft"];
}

/** Le side de l'Équipe A pour la game 1, choisi à la création ; ensuite, le perdant choisit (ADR 0030). */
export type SideDeLaGame1 = "blue" | "red" | "pile-ou-face";

const sides = [
  { valeur: "pile-ou-face", label: "Pile ou face" },
  { valeur: "blue", label: "A blue" },
  { valeur: "red", label: "A red" },
] as const;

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
      <div className="flex flex-wrap items-center justify-between gap-4 rounded-xl bg-plan p-4">
        <div className="flex flex-wrap items-center gap-x-6 gap-y-3">
          <fieldset>
            <legend className="sr-only">Format</legend>
            <div className="flex flex-wrap gap-1">
              {formats.map((f) => (
                <label key={f} className="seg flex cursor-pointer items-center has-checked:bg-white has-checked:font-semibold has-checked:text-black has-focus-visible:ring-2 has-focus-visible:ring-white">
                  <input
                    type="radio"
                    name={`${id}-format`}
                    value={f}
                    checked={format === String(f)}
                    onChange={() => setFormat(String(f))}
                    className="sr-only"
                  />
                  BO{f}
                </label>
              ))}
            </div>
          </fieldset>
          <fieldset>
            <legend className="sr-only">Mode de draft</legend>
            <div className="flex flex-wrap gap-1">
              {modes.map((m) => (
                <label key={m.valeur} title={m.aide} className="seg flex cursor-pointer items-center has-checked:bg-white has-checked:font-semibold has-checked:text-black has-focus-visible:ring-2 has-focus-visible:ring-white">
                  <input
                    type="radio"
                    name={`${id}-mode`}
                    value={m.valeur}
                    checked={modeDeDraft === m.valeur}
                    onChange={() => setModeDeDraft(m.valeur)}
                    className="sr-only"
                  />
                  {m.label}
                </label>
              ))}
            </div>
          </fieldset>
          <fieldset className="flex flex-wrap items-center gap-2">
            <legend className="sr-only">Side de la game 1</legend>
            <span aria-hidden className="text-doux">Side game 1</span>
            <div className="flex flex-wrap gap-1">
              {sides.map((s) => (
                <label key={s.valeur} className="seg flex cursor-pointer items-center has-checked:bg-white has-checked:font-semibold has-checked:text-black has-focus-visible:ring-2 has-focus-visible:ring-white">
                  <input
                    type="radio"
                    name={`${id}-side`}
                    value={s.valeur}
                    checked={side === s.valeur}
                    onChange={() => setSide(s.valeur)}
                    className="sr-only"
                  />
                  {s.label}
                </label>
              ))}
            </div>
          </fieldset>
          <div className="flex min-h-11 items-center gap-2" title={modeDeDraft === "BlindPick" ? "En Blind pick : les rôles sont figés après la game 1" : "Un champion joué ne peut plus être repris dans la série"}>
            <Checkbox id={`${id}-fearless`} checked={fearless} onCheckedChange={(v) => setFearless(v === true)} className="size-5" />
            <Label htmlFor={`${id}-fearless`} className="text-[15px]">Fearless</Label>
          </div>
        </div>
        <Button type="submit" size="lg" disabled={pending}>
          <SwordsIcon />
          {submitLabel}
        </Button>
      </div>
      {error ? <ErrorAlert error={error} /> : null}
    </form>
  );
}
