import { lazy, Suspense, useEffect, useMemo, useRef } from "react";
import { $api, type Schemas } from "@/api/client";
import { ErrorAlert } from "@/components/query-state";
import { Skeleton } from "@/components/ui/skeleton";
import { reduireLesAnimations } from "@/lib/anime";
import { problemStatus } from "@/lib/problem";

// Le lecteur, et la 3D avec lui, ne se télécharge qu'à l'ouverture de l'onglet.
const ReplayFaille = lazy(() => import("@/components/replay/replay-faille"));

/** Le numéro du sort Téléportation chez Riot. */
const TELEPORTATION = 12;

function EnChargement() {
  return (
    <div role="status" className="flex flex-col gap-4">
      <span className="sr-only">Chargement du replay</span>
      <Skeleton className="h-[90vw] w-full lg:h-[max(37.5rem,100dvh-8.5rem)]" />
    </div>
  );
}

function SansReplay({ children }: { children: string }) {
  return (
    <div className="rounded-xl bg-plan px-6 py-14 text-center">
      <h2 className="titre text-4xl">Pas de replay pour cette game</h2>
      <p className="mx-auto mt-4 max-w-prose text-zinc-300">{children}</p>
    </div>
  );
}

interface Source {
  game: Schemas["GameRecapResponse"];
  testId?: number;
  /** Le lien public de la game : le visiteur n'a pas d'autre accès. */
  lien?: string;
}

/** L'onglet Replay, amené sous la barre d'onglets : la carte remplit l'écran, elle serait sinon cachée sous le grand en-tête. */
export function OngletReplay({ game, testId, lien }: Source) {
  const haut = useRef<HTMLDivElement>(null);
  // Entre accolades : selon le navigateur, scrollIntoView renvoie une promesse, que React prendrait pour un nettoyage.
  useEffect(() => {
    void haut.current?.scrollIntoView?.({ behavior: reduireLesAnimations() ? "auto" : "smooth" });
  }, []);
  return (
    <div ref={haut} className="scroll-mt-34">
      <Contenu game={game} testId={testId} lien={lien} />
    </div>
  );
}

/** Les dix joueurs sur la carte, du début à la fin, ou pourquoi il n'y a rien à rejouer. */
function Contenu({ game, testId, lien }: Source) {
  const options = { retry: false, staleTime: Infinity } as const;
  const deLaGame = $api.useQuery("get", "/games/{id}/replay", { params: { path: { id: game.id } } }, { ...options, enabled: testId == null && lien == null });
  const duTest = $api.useQuery("get", "/tests/{id}/replay", { params: { path: { id: testId ?? 0 } } }, { ...options, enabled: testId != null && lien == null });
  const duLien = $api.useQuery("get", "/tests/publiques/{lien}/replay", { params: { path: { lien: lien ?? "" } } }, { ...options, enabled: testId != null && lien != null });
  const publique = $api.useQuery("get", "/partage/games/{lien}/replay", { params: { path: { lien: lien ?? "" } } }, { ...options, enabled: testId == null && lien != null });
  const { data: replay, error, isPending, refetch } = lien != null ? (testId != null ? duLien : publique) : testId != null ? duTest : deLaGame;
  const teleporteurs = useMemo(() => {
    const participants = [...game.teamA, ...game.teamB];
    return Object.fromEntries(
      (replay?.joueurs ?? []).map(({ joueur, playerId }) => {
        const { spell1Id, spell2Id } = participants.find((p) => p.playerId === playerId)?.details ?? {};
        return [joueur, spell1Id == null || spell2Id == null ? null : [spell1Id, spell2Id].includes(TELEPORTATION)];
      }),
    );
  }, [game, replay]);

  if (isPending) return <EnChargement />;
  if (!replay)
    return problemStatus(error) === 404 ? (
      <SansReplay>Le Companion l'enregistre à la fin d'une game. Cette game a été jouée avant, saisie à la main, ou envoyée par un Companion trop ancien.</SansReplay>
    ) : (
      <ErrorAlert error={error} onRetry={() => void refetch()} />
    );
  if (replay.positions.length === 0 || replay.dureeMs === 0) return <SansReplay>Le Companion n'a reçu aucune position : la game s'est sans doute arrêtée trop tôt.</SansReplay>;
  return (
    <Suspense fallback={<EnChargement />}>
      <ReplayFaille replay={replay} teleporteurs={teleporteurs} />
    </Suspense>
  );
}
