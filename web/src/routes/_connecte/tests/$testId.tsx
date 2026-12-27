import { useQueryClient } from "@tanstack/react-query";
import { createFileRoute, Link } from "@tanstack/react-router";
import { CheckIcon, FlaskConicalIcon, GlobeIcon, LinkIcon, LoaderCircleIcon, LockIcon, MonitorIcon, XIcon } from "lucide-react";
import type { ReactNode } from "react";
import { $api } from "@/api/client";
import { BoutonCopier } from "@/components/bouton-copier";
import { Page } from "@/components/page";
import { ErrorAlert, LoadingRows } from "@/components/query-state";
import { RecitDeGame } from "@/components/recit-de-game";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { lienDePartageUrl } from "@/lib/liens";
import { exigerSession } from "@/lib/session";
import { cn } from "@/lib/utils";

/** Le temps de voir le Companion arriver et la game finir, sans marteler l'API. */
const POLLING_MS = 3_000;

/** Une game de test : l'attente du Companion, puis la même page qu'une game, une fois le Rapport reçu. */
export const Route = createFileRoute("/_connecte/tests/$testId")({
  beforeLoad: exigerSession,
  component: PageDeTest,
});

function PageDeTest() {
  const { user } = Route.useRouteContext();
  const id = Number(Route.useParams().testId);
  if (!user.isAdmin)
    return (
      <Page>
        <Alert variant="destructive">
          <AlertDescription>Les games de test sont réservées aux administrateurs de l'Instance.</AlertDescription>
        </Alert>
      </Page>
    );
  return <GameDeTest key={id} id={id} />;
}

function GameDeTest({ id }: { id: number }) {
  const params = { params: { path: { id } } };
  const etat = $api.useQuery("get", "/tests/{id}", params, {
    refetchInterval: (q) => (q.state.data?.statut === "EnAttente" ? POLLING_MS : false),
  });
  const recue = etat.data?.statut === "Recue";
  const recap = $api.useQuery("get", "/tests/{id}/recap", params, { enabled: recue });

  if (etat.isPending || (recue && recap.isPending)) return <Page><LoadingRows /></Page>;
  if (etat.isError) return <Page><ErrorAlert error={etat.error} /></Page>;
  if (recap.isError) return <Page><ErrorAlert error={recap.error} /></Page>;

  const bandeau = (
    <div className="mx-auto w-full max-w-7xl px-3 pt-6 sm:px-6">
      <div className="flex flex-wrap items-center justify-between gap-3 rounded-lg border border-or/50 bg-or/10 p-3">
        <span className="flex items-center gap-2 font-semibold">
          <FlaskConicalIcon aria-hidden className="size-5 text-or" /> Game de test #{id} : ne compte nulle part
        </span>
        <div className="flex flex-wrap gap-2">
          {recue && <Partage id={id} lien={etat.data.lienPublic} />}
          <Button variant="outline" asChild>
            <Link to="/administration" search={{ onglet: "tests" }}>
              Retour aux tests
            </Link>
          </Button>
        </div>
      </div>
    </div>
  );

  if (recap.data)
    return (
      <>
        {bandeau}
        <RecitDeGame game={recap.data} testId={id} />
      </>
    );
  return (
    <>
      {bandeau}
      <Page>
        {etat.data.statut === "Abandonnee" ? (
          <p className="text-doux">Cette game de test a été abandonnée avant d'avoir reçu son Rapport.</p>
        ) : (
          <Attente id={id} prenom={etat.data.riotId} vuIlYA={etat.data.companionVuIlYASecondes} />
        )}
      </Page>
    </>
  );
}

/** Privée au départ. Publique, la game a un lien que tout le monde peut ouvrir ; la rendre privée tue ce lien. */
function Partage({ id, lien }: { id: number; lien: string | null }) {
  const queryClient = useQueryClient();
  const apres = {
    onSuccess: () =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: ["get", "/tests/{id}"] }),
        queryClient.invalidateQueries({ queryKey: ["get", "/tests"] }),
      ]),
  };
  const publier = $api.useMutation("put", "/tests/{id}/lien-public", apres);
  const retirer = $api.useMutation("delete", "/tests/{id}/lien-public", apres);
  const params = { params: { path: { id } } };
  const enCours = publier.isPending || retirer.isPending;
  const erreur = publier.error ?? retirer.error;
  return (
    <>
      {lien === null ? (
        <Button variant="outline" disabled={enCours} title="Crée un lien que tout le monde peut ouvrir, sans compte" onClick={() => publier.mutate(params)}>
          <GlobeIcon /> Rendre publique
        </Button>
      ) : (
        <>
          <BoutonCopier nom="Copier le lien public" valeur={lienDePartageUrl(lien)} icone={LinkIcon} />
          <Button variant="outline" disabled={enCours} title="Le lien ne marchera plus" onClick={() => retirer.mutate(params)}>
            <LockIcon /> Rendre privée
          </Button>
        </>
      )}
      {erreur != null && <ErrorAlert error={erreur} />}
    </>
  );
}

function Attente({ id, prenom, vuIlYA }: { id: number; prenom: string; vuIlYA: number | null }) {
  const queryClient = useQueryClient();
  const abandonner = $api.useMutation("post", "/tests/{id}/abandon", {
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ["get", "/tests/{id}"] }),
  });
  const detecte = vuIlYA != null;
  return (
    <div
      className={cn(
        "mx-auto flex w-full max-w-xl flex-col items-center gap-6 rounded-xl border p-8 text-center",
        detecte && "border-emerald-500/50",
      )}
    >
      {detecte ? <CheckIcon aria-hidden className="size-12 text-emerald-400" /> : <MonitorIcon aria-hidden className="size-12 animate-pulse text-or" />}
      <div>
        <h1 className="titre text-4xl">{detecte ? "Companion détecté" : "En attente du Companion"}</h1>
        <p className="mt-2 text-doux">
          {detecte ? (
            <>
              <span className="font-semibold text-foreground">{prenom}</span>, vu il y a {vuIlYA} s.
            </>
          ) : (
            "Ouvre le Companion sur ton PC, connecté avec Discord. Il trouve la game de test tout seul."
          )}
        </p>
      </div>
      <ol className="flex flex-col gap-2 text-left">
        <Etape fait={detecte} enCours={!detecte}>
          Companion connecté
        </Etape>
        <Etape enCours={detecte}>Lance une custom 5v5 sur la Faille, remplis avec des bots, joue jusqu'au Nexus</Etape>
        <Etape>Fin de game : Rapport reçu</Etape>
      </ol>
      {detecte && <p className="text-sm text-doux">Cette page passe aux résultats toute seule à la fin de la game.</p>}
      {abandonner.isError && <ErrorAlert error={abandonner.error} />}
      <Button variant="ghost" onClick={() => abandonner.mutate({ params: { path: { id } } })} disabled={abandonner.isPending}>
        <XIcon /> Abandonner
      </Button>
    </div>
  );
}

function Etape({ fait, enCours, children }: { fait?: boolean; enCours?: boolean; children: ReactNode }) {
  return (
    <li className={cn("flex items-center gap-3", !fait && !enCours && "text-doux")}>
      {fait ? (
        <CheckIcon aria-label="Fait" className="size-5 text-emerald-400" />
      ) : enCours ? (
        <LoaderCircleIcon aria-label="En cours" className="size-5 animate-spin text-or" />
      ) : (
        <span aria-hidden className="size-5 rounded-full border" />
      )}
      {children}
    </li>
  );
}
