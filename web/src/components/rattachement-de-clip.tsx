import { useQueryClient } from "@tanstack/react-query";
import { SearchIcon } from "lucide-react";
import { useId, useState, type FormEvent } from "react";
import { $api, type Schemas } from "@/api/client";
import { IconeChampion } from "@/components/icones-de-jeu/icones-catalogue";
import { ErrorAlert } from "@/components/query-state";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Skeleton } from "@/components/ui/skeleton";
import { soireeLabel } from "@/lib/clips";
import { useChampions } from "@/lib/draft-champions-queries";
import { jourDeSoiree } from "@/lib/history";
import { cn } from "@/lib/utils";

type Candidate = Schemas["GameCandidateDuClip"];
type Clip = Schemas["ClipResponse"];

/** Au-delà, la liste se cherche. */
const GAMES_SANS_RECHERCHE = 5;

const heure = (iso: string) => new Date(iso).toLocaleTimeString("fr-FR", { hour: "2-digit", minute: "2-digit" });
/** Pour chercher sans tenir compte de la casse ni des accents : « Léa » se trouve en tapant « lea ». */
const normaliser = (texte: string) => texte.normalize("NFD").replace(/\p{Diacritic}/gu, "").toLowerCase();

/** « Série #54 · BO3 · 2-1 », ou « Hors Série » pour une game legacy. */
const libelleDeSerie = (game: Candidate) =>
  game.seriesId == null
    ? "Hors Série"
    : [`Série #${game.seriesId}`, game.bestOf != null && `BO${game.bestOf}`, game.scoreEquipeA != null && `${game.scoreEquipeA}-${game.scoreEquipeB}`]
        .filter(Boolean)
        .join(" · ");

/** Pourquoi la game est la plus probable : « finie 2 min avant le clip », ou en cours à sa publication. */
const raisonDuProbable = (game: Candidate, clip: Clip) => {
  if (game.finieLe == null || game.finieLe > clip.publieLe) return "en cours quand le clip a été publié";
  const minutes = Math.round((Date.parse(clip.publieLe) - Date.parse(game.finieLe)) / 60_000);
  return `finie ${minutes} min avant le clip`;
};

/** Les games par soirée, puis par Série, dans l'ordre reçu (de la plus récente à la plus ancienne). */
function grouper(games: Candidate[]) {
  const soirees = new Map<string, Map<string, Candidate[]>>();
  for (const game of games) {
    const jour = jourDeSoiree(new Date(game.lanceeLe)).toLocaleDateString("sv-SE");
    const series = soirees.get(jour) ?? new Map<string, Candidate[]>();
    const serie = libelleDeSerie(game);
    series.set(serie, [...(series.get(serie) ?? []), game]);
    soirees.set(jour, series);
  }
  return [...soirees.entries()].map(([jour, series]) => ({ jour, series: [...series.entries()] }));
}

/**
 * Après un changement de rattachement : la liste des clips sans Game et les clips de chaque Game se
 * relisent, pour que la page d'une Game reflète aussitôt l'association courante.
 */
export function useRelireLesClips() {
  const queryClient = useQueryClient();
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: ["get", "/clips"] }),
      queryClient.invalidateQueries({ queryKey: ["get", "/clips/sans-game"] }),
      queryClient.invalidateQueries({ queryKey: ["get", "/clips/fond"] }),
      queryClient.invalidateQueries({ queryKey: ["get", "/games/{gameId}/clips"] }),
    ]);
}

/**
 * Rattache un clip à la main (ADR 0014) : une des Games lancées la veille ou le jour de sa publication,
 * la plus probable en avant, ou une Game donnée par son numéro. On choisit, puis on valide. Sert à
 * rattacher un clip sans Game comme à corriger une Game fausse.
 */
export function RattacherClip({
  clip,
  sauf,
  onRattache,
}: {
  clip: Clip;
  sauf?: number;
  /** Appelé une fois le clip rattaché et les listes relues. */
  onRattache?: () => void;
}) {
  const relire = useRelireLesClips();
  const candidates = $api.useQuery("get", "/clips/{id}/games-candidates", { params: { path: { id: clip.id } } });
  const champions = useChampions();
  const rattacher = $api.useMutation("put", "/clips/{id}/game", {
    onSuccess: async () => {
      await relire();
      onRattache?.();
    },
  });
  const [choisie, setChoisie] = useState<number | null>(null);
  const [recherche, setRecherche] = useState("");
  const [saisirLeNumero, setSaisirLeNumero] = useState(false);
  const [numero, setNumero] = useState("");
  const champ = useId();

  const proposees = candidates.data?.filter((g) => g.gameId !== sauf) ?? [];
  const avecNumero = saisirLeNumero || (candidates.isSuccess && proposees.length === 0);
  const numeroSaisi = Number(numero.trim());
  const gameId = choisie ?? (Number.isInteger(numeroSaisi) && numeroSaisi > 0 ? numeroSaisi : null);

  const q = normaliser(recherche.trim());
  const nomDuChampion = (id: string | null | undefined) => (id ? (champions.data?.find((c) => c.id === id)?.name ?? id) : "");
  const correspond = (game: Candidate) =>
    [
      libelleDeSerie(game),
      `game ${game.gameNumber}`,
      String(game.gameId),
      ...game.joueurs.flatMap((j) => [j.prenom, j.championId ?? "", nomDuChampion(j.championId)]),
    ].some((texte) => normaliser(texte).includes(q));
  const probable = q ? undefined : proposees.find((g) => g.plusProbable);
  const listees = proposees.filter((g) => g !== probable && (!q || correspond(g)));

  const choisir = (id: number) => {
    setChoisie(id);
    setNumero("");
  };
  const onSubmit = (event: FormEvent) => {
    event.preventDefault();
    if (gameId != null) rattacher.mutate({ params: { path: { id: clip.id } }, body: { gameId } });
  };
  const ligne = (game: Candidate) => (
    <LigneDeGame key={game.gameId} game={game} auteur={clip.auteurNom} nomDuChampion={nomDuChampion}
      choisie={choisie === game.gameId} probable={game === probable} onChoisir={() => choisir(game.gameId)} />
  );

  return (
    <form onSubmit={onSubmit} className="flex min-w-0 flex-col gap-3">
      {candidates.isPending ? (
        <Skeleton className="h-12 w-full" />
      ) : candidates.isError ? (
        <ErrorAlert error={candidates.error} />
      ) : proposees.length === 0 ? (
        <p className="py-4 text-center text-sm text-doux">
          Aucune game lancée la veille ou le jour de ce clip. Saisis son n° ci-dessous.
        </p>
      ) : (
        <>
          {probable && (
            <section aria-labelledby={`${champ}-probable`} className="rounded-xl border border-or/45 bg-or/8 p-3">
              <h3 id={`${champ}-probable`} className="mb-2 text-xs font-semibold tracking-wide text-or uppercase">
                ★ Le plus probable · {raisonDuProbable(probable, clip)}
              </h3>
              {ligne(probable)}
            </section>
          )}
          {proposees.length > GAMES_SANS_RECHERCHE && (
            <div className="relative">
              <SearchIcon aria-hidden className="absolute top-1/2 left-3 size-4 -translate-y-1/2 text-doux" />
              <Input
                type="search"
                aria-label="Chercher une game"
                placeholder="Joueur, champion ou n° de game…"
                value={recherche}
                onChange={(event) => setRecherche(event.target.value)}
                className="pl-9"
              />
            </div>
          )}
          <div className="max-h-[45dvh] overflow-y-auto">
            {listees.length === 0 && q ? (
              <p className="py-4 text-center text-sm text-doux">Aucune game ne correspond.</p>
            ) : (
              grouper(listees).map(({ jour, series }, i) => {
                const nombre = series.reduce((total, [, games]) => total + games.length, 0);
                return (
                  // La plus récente soirée seule dépliée ; une recherche les déplie toutes.
                  <details key={`${jour}-${q !== ""}`} open={i === 0 || q !== ""} className="group border-t border-trait first:border-t-0">
                    <summary className="flex cursor-pointer list-none items-center gap-2 rounded-md px-2 py-2.5 text-xs font-semibold tracking-wide text-doux uppercase focus-visible:ring-2 focus-visible:ring-white focus-visible:outline-none [&::-webkit-details-marker]:hidden">
                      <span aria-hidden className="transition-transform group-open:rotate-90">›</span>
                      {soireeLabel(jour)}
                      <span className="ml-auto font-medium tracking-normal normal-case">
                        {nombre} game{nombre > 1 ? "s" : ""}
                      </span>
                    </summary>
                    {series.map(([serie, games]) => (
                      <div key={serie} role="group" aria-label={serie}>
                        <p className="px-2 pt-1 pb-0.5 text-xs text-doux">{serie}</p>
                        {games.map(ligne)}
                      </div>
                    ))}
                  </details>
                );
              })
            )}
          </div>
        </>
      )}
      <div className="flex flex-wrap items-end gap-3 border-t border-trait pt-3">
        {avecNumero ? (
          <div className="flex flex-col gap-1">
            <Label htmlFor={champ} className="text-xs">
              N° de game
            </Label>
            <Input
              id={champ}
              inputMode="numeric"
              placeholder="ex. 187"
              autoFocus={saisirLeNumero}
              value={numero}
              onChange={(event) => {
                setNumero(event.target.value);
                setChoisie(null);
              }}
              className="min-h-9 w-28"
            />
          </div>
        ) : (
          <Button type="button" variant="link" size="sm" className="px-0 text-doux" onClick={() => setSaisirLeNumero(true)}>
            Pas dans la liste ? Saisir un n° de game
          </Button>
        )}
        <Button type="submit" className="ml-auto" disabled={rattacher.isPending || gameId == null}>
          {gameId == null ? "Rattacher" : `Rattacher à la game n° ${gameId}`}
        </Button>
      </div>
      {rattacher.isError && <ErrorAlert error={rattacher.error} />}
    </form>
  );
}

/** Une game proposée : le champion de l'auteur, son résultat, les heures de début et de fin, son n°. */
function LigneDeGame({
  game,
  auteur,
  nomDuChampion,
  choisie,
  probable,
  onChoisir,
}: {
  game: Candidate;
  auteur: string;
  nomDuChampion: (id: string | null | undefined) => string;
  choisie: boolean;
  probable: boolean;
  onChoisir: () => void;
}) {
  const partie = !game.auteurJouait
    ? `${auteur} ne jouait pas`
    : game.championDeLAuteur
      ? `${auteur} en ${nomDuChampion(game.championDeLAuteur)}`
      : `${auteur} jouait`;
  return (
    <button
      type="button"
      data-game={game.gameId}
      aria-pressed={choisie}
      onClick={onChoisir}
      className={cn(
        "grid w-full grid-cols-[2.25rem_1fr_auto_auto] items-center gap-2.5 rounded-lg border border-transparent p-2 text-left hover:bg-plan2 focus-visible:ring-2 focus-visible:ring-white focus-visible:outline-none",
        choisie && "border-white bg-plan2",
      )}
    >
      <span aria-hidden>
        {game.auteurJouait ? (
          <IconeChampion championId={game.championDeLAuteur} className="size-9 rounded-lg" />
        ) : (
          <span className="grid size-9 place-items-center rounded-lg border border-trait bg-plan2 text-xs text-doux">—</span>
        )}
      </span>
      <span className="min-w-0">
        <span className="font-semibold">Game {game.gameNumber}</span>{" "}
        <span className="text-xs text-doux">
          · {partie} · n° {game.gameId}
        </span>
      </span>
      {game.auteurAGagne == null ? (
        <Badge variant="secondary" className="rounded-full">
          {game.auteurJouait ? "En cours" : "Spectateur"}
        </Badge>
      ) : (
        <Badge className={cn("rounded-full", game.auteurAGagne ? "bg-vert/15 text-vert" : "bg-rouge/15 text-rouge")}>
          {game.auteurAGagne ? "Victoire" : "Défaite"}
        </Badge>
      )}
      <span className={cn("text-right text-xs text-doux tabular-nums", probable && "text-or")}>
        {heure(game.lanceeLe)} – {game.finieLe ? heure(game.finieLe) : "…"}
      </span>
    </button>
  );
}

/** Retire le clip de sa Game : il revient parmi les clips à rattacher. */
export function RetirerClip({ clip, onRetire }: { clip: Schemas["ClipResponse"]; onRetire?: () => void }) {
  const relire = useRelireLesClips();
  const retirer = $api.useMutation("delete", "/clips/{id}/game", {
    onSuccess: async () => {
      await relire();
      onRetire?.();
    },
  });

  return (
    <>
      <Button
        size="sm"
        variant="ghost"
        disabled={retirer.isPending}
        onClick={() => retirer.mutate({ params: { path: { id: clip.id } } })}
      >
        Retirer de la Game
      </Button>
      {retirer.isError && <ErrorAlert error={retirer.error} />}
    </>
  );
}
