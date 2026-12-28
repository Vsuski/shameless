import { useQuery, useQueryClient } from "@tanstack/react-query";
import { FilePlusIcon } from "lucide-react";
import { useState } from "react";
import { $api, type Schemas } from "@/api/client";
import { NommerLesJoueurs } from "@/components/nommer-les-joueurs";
import { ErrorAlert } from "@/components/query-state";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { type DeuxEquipes, type Rapport, sansNoms } from "@/lib/noms-du-rapport";
import { sessionQuery } from "@/lib/session";

type Lu = { nom: string; rapport: Rapport };
type Resultat = { nom: string; erreur?: unknown };

const finDe = (rapport: Rapport) => Number((rapport.donnees as { endOfGameTimestamp?: number } | null)?.endOfGameTimestamp ?? 0);
const ecartsDe = (erreur: unknown) => (erreur as { ecarts?: string[] } | null | undefined)?.ecarts ?? [];

/** Compléter une Série avec les Fichiers de Rapport des games jouées sans le site : Administrateurs, Série incomplète. */
export function AjouterDesGames({ seriesId, outcome, equipes }: { seriesId: number; outcome: Schemas["SeriesOutcome"] | null; equipes: DeuxEquipes }) {
  const session = useQuery(sessionQuery);
  const queryClient = useQueryClient();
  const ajouter = $api.useMutation("post", "/series/{id}/games-importees");
  const [ouvert, setOuvert] = useState(false);
  const [fichiers, setFichiers] = useState<File[]>([]);
  const [resultats, setResultats] = useState<Resultat[]>([]);
  // Les fichiers qui attendent encore : le premier n'a pas de pseudos et le site ne reconnaît pas ses joueurs.
  const [aNommer, setANommer] = useState<Lu[]>([]);
  const [enCours, setEnCours] = useState(false);
  // La Série devenue complète garde la fenêtre ouverte : ses résultats restent lisibles.
  const incomplete = outcome === "EnCours" || outcome === "Interrompue";
  if (session.data?.isAdmin !== true || seriesId === 0 || (!incomplete && !ouvert)) return null;

  const envoyer = async (lus: Lu[], bilan: Resultat[]) => {
    setEnCours(true);
    setANommer([]);
    for (const [i, { nom, rapport }] of lus.entries()) {
      try {
        await ajouter.mutateAsync({ params: { path: { id: seriesId } }, body: rapport });
        bilan.push({ nom });
      } catch (erreur) {
        if (ecartsDe(erreur).length > 0 && sansNoms(rapport)) {
          setANommer(lus.slice(i));
          break;
        }
        bilan.push({ nom, erreur });
      }
    }
    setResultats([...bilan]);
    setEnCours(false);
    await queryClient.invalidateQueries();
  };
  const lancer = async () => {
    setEnCours(true);
    const lus: Lu[] = [];
    const bilan: Resultat[] = [];
    for (const f of fichiers) {
      try {
        const rapport = JSON.parse(await f.text()) as Rapport | null;
        if (!rapport?.riotMatchId) throw new Error();
        lus.push({ nom: f.name, rapport });
      } catch {
        bilan.push({ nom: f.name, erreur: { status: 400, detail: "Ce n'est pas un fichier de rapport." } });
      }
    }
    // Dans l'ordre où elles ont été jouées : c'est lui qui numérote les games.
    await envoyer(lus.sort((a, b) => finDe(a.rapport) - finDe(b.rapport)), bilan);
  };
  const vider = () => {
    setFichiers([]);
    setResultats([]);
    setANommer([]);
  };
  const fermer = () => {
    setOuvert(false);
    vider();
  };
  const attente = aNommer[0];

  return (
    <>
      <Button variant="outline" size="sm" onClick={() => setOuvert(true)}>
        <FilePlusIcon />
        Ajouter des games
      </Button>
      {ouvert && (
        <Dialog open onOpenChange={(o) => !o && !enCours && fermer()}>
          <DialogContent className="max-h-[90vh] overflow-y-auto sm:max-w-3xl">
            <DialogHeader>
              <DialogTitle>Ajouter des games</DialogTitle>
              <DialogDescription>
                Choisis les fichiers de rapport du Companion, un par game. Le vainqueur, les champions, les stats et l'heure viennent du fichier.
              </DialogDescription>
            </DialogHeader>
            <Input
              type="file"
              multiple
              accept=".json,application/json"
              aria-label="Fichiers de rapport"
              disabled={enCours}
              onChange={(e) => {
                vider();
                setFichiers([...(e.target.files ?? [])]);
              }}
            />
            {resultats.length > 0 && (
              <ul aria-label="Résultat de l'ajout" className="flex flex-col gap-2 text-sm">
                {resultats.map(({ nom, erreur }) => (
                  <li key={nom} className="flex flex-col gap-1 wrap-anywhere">
                    <span className={erreur ? "text-rouge" : "text-vert"}>{nom} : {erreur ? "refusé" : "ajoutée"}</span>
                    {!!erreur && <ErrorAlert error={erreur} />}
                    {ecartsDe(erreur).map((e) => <span key={e} className="text-doux">{e}</span>)}
                  </li>
                ))}
              </ul>
            )}
            {attente && (
              <>
                <p className="text-sm text-doux wrap-anywhere">{attente.nom}</p>
                <NommerLesJoueurs
                  key={attente.nom}
                  rapport={attente.rapport}
                  equipes={equipes}
                  gagnant={null}
                  enCours={enCours}
                  onNommer={(rapport) => void envoyer([{ ...attente, rapport }, ...aNommer.slice(1)], resultats)}
                />
              </>
            )}
            <DialogFooter>
              <Button variant="ghost" disabled={enCours} onClick={fermer}>Fermer</Button>
              <Button disabled={fichiers.length === 0 || enCours || !!attente || resultats.length > 0} onClick={() => void lancer()}>
                {fichiers.length > 1 ? `Ajouter ${fichiers.length} games` : "Ajouter la game"}
              </Button>
            </DialogFooter>
          </DialogContent>
        </Dialog>
      )}
    </>
  );
}
