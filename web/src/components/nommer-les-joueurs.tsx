import { useState } from "react";
import { Button } from "@/components/ui/button";
import { useChampions } from "@/lib/draft-champions-queries";
import { type DeuxEquipes, type JoueurDuRapport, nommer, proposer, type Rapport, voieDe } from "@/lib/noms-du-rapport";
import { sideLabel } from "@/lib/series";
import { sideTextClass } from "@/lib/tier-styles";
import { cn } from "@/lib/utils";

const kda = ({ stats }: JoueurDuRapport) => {
  const s = stats as Record<string, unknown> | null;
  return [s?.CHAMPIONS_KILLED ?? s?.kills, s?.NUM_DEATHS ?? s?.deaths, s?.ASSISTS ?? s?.assists].map((n) => String(n ?? "–")).join(" / ");
};

/** Un fichier sans pseudos : l'Administrateur dit une fois qui a joué quel champion. Le site le retient pour les fichiers suivants. */
export function NommerLesJoueurs({
  rapport,
  equipes,
  gagnant,
  enCours,
  onNommer,
}: {
  rapport: Rapport;
  equipes: DeuxEquipes;
  /** L'Équipe gagnante si on la connaît : elle permet de proposer qui est qui. */
  gagnant: string | null;
  enCours: boolean;
  onNommer: (rapport: Rapport) => void;
}) {
  const champions = useChampions();
  const [choix, setChoix] = useState(() => proposer(rapport, equipes, gagnant));
  const choisis = Object.values(choix);
  const complet = choisis.length === rapport.joueurs.length && new Set(choisis).size === choisis.length;

  return (
    <div role="group" aria-label="Qui a joué quoi" className="flex flex-col gap-3">
      <p>
        <strong>Qui a joué quoi ?</strong> Ce fichier vient d'un ancien Companion, il n'a pas les pseudos.
        {choisis.length > 0 && " Voici une proposition d'après le vainqueur et les voies : vérifie-la."} Le site s'en souviendra pour les fichiers suivants.
      </p>
      <div className="grid gap-4 sm:grid-cols-2">
        {["blue", "red"].map((side) => {
          const joueurs = rapport.joueurs.filter((j) => j.side === side);
          return (
            <div key={side} className="flex flex-col gap-2">
              <h3 className={cn("font-semibold", sideTextClass(side))}>
                {sideLabel(side)}, {joueurs[0]?.victoire ? "victoire" : "défaite"}
              </h3>
              {joueurs.map((j) => {
                const champion = champions.data?.find((c) => c.key === String(j.championId));
                const nom = champion?.name ?? `Champion ${j.championId}`;
                const double = choix[j.puuid] != null && choisis.filter((id) => id === choix[j.puuid]).length > 1;
                return (
                  <label key={j.puuid} className="flex items-center gap-2">
                    {champion && <img src={champion.imageUrl} alt="" className="size-10 shrink-0 rounded-md" />}
                    <span className="w-28 shrink-0 text-sm leading-tight">
                      <span className="block truncate font-medium">{nom}</span>
                      <span className="text-doux">{[voieDe(j), kda(j)].filter(Boolean).join(" · ")}</span>
                    </span>
                    <select
                      aria-label={`Joueur de ${nom}`}
                      className={cn("champ-saisie w-full min-w-0", double && "text-rouge")}
                      value={choix[j.puuid] ?? ""}
                      onChange={(e) => setChoix({ ...choix, [j.puuid]: Number(e.target.value) })}
                    >
                      <option value="" disabled>Choisir</option>
                      {(["A", "B"] as const).map((equipe) => (
                        <optgroup key={equipe} label={`Équipe ${equipe}`}>
                          {equipes[equipe].map((p) => <option key={p.playerId} value={p.playerId}>{p.prenom}</option>)}
                        </optgroup>
                      ))}
                    </select>
                  </label>
                );
              })}
            </div>
          );
        })}
      </div>
      <Button className="self-start" disabled={!complet || enCours} title={complet ? undefined : "Chaque joueur doit être choisi une seule fois"} onClick={() => onNommer(nommer(rapport, choix, equipes))}>
        C'est bon, importer
      </Button>
    </div>
  );
}
