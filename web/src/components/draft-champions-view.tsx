import { useQueryClient } from "@tanstack/react-query";
import { HistoryIcon, PauseIcon, PlayIcon, RotateCcwIcon, Volume2Icon, VolumeXIcon } from "lucide-react";
import { type ReactNode, useEffect, useMemo, useState } from "react";
import { $api, type Schemas } from "@/api/client";
import { Marque } from "@/components/app-shell";
import { FondDuClient, Particules, Revelation } from "@/components/draft-champions-effets";
import { BoutonDuChat, ChatDeLaDraft, useChatDeLaDraft } from "@/components/draft-champions-chat";
import { VotesDeLaDraft, voteEnCours } from "@/components/draft-champions-votes";
import { IconeRole, type Role } from "@/components/icones-de-jeu/icone-role";
import { ErrorAlert, LoadingRows } from "@/components/query-state";
import { TeamCard } from "@/components/team-card";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import {
  championsPris,
  filtrerChampions,
  formaterDecompte,
  libelleTour,
  peutJouer,
  secondesRestantes,
  type TourDeLaDraft,
  toursDeLaDraft,
  type Voie,
  VOIES,
} from "@/lib/draft-champions";
import { POLLING_DRAFT_MS, useChampions } from "@/lib/draft-champions-queries";
import { bruit, useSonsDeLaDraft } from "@/lib/draft-sons";
import { portraitUrl, splashUrl } from "@/lib/images-de-champion";
import { problemStatus } from "@/lib/problem";
import { cn } from "@/lib/utils";

type Draft = Schemas["DraftChampionsResponse"];
type Champion = Schemas["ChampionResponse"];
type Portee = Schemas["PorteeLien"];

/** Revalidation du lien : un lien renouvelé est refusé dès le prochain appel. */
const POLLING_LIEN_MS = 5000;

/**
 * La Draft de champions ouverte par un lien d'accès (ADR 0010), sans connexion. Un Lien capitaine
 * permet de bannir et de choisir les champions de son Équipe quand c'est son tour ; en lecture seule
 * sinon. Suit la dernière Draft de la Série : la game suivante remplace la précédente dès son ouverture.
 */
export function DraftParLien({
  lien,
  portee,
}: {
  lien: string;
  portee: Portee;
}) {
  const path = { params: { path: { lien } } };
  const acces = $api.useQuery("get", "/liens/{lien}", path, {
    refetchInterval: POLLING_LIEN_MS,
    retry: false,
  });
  const draft = $api.useQuery("get", "/liens/{lien}/draft-champions", path, {
    refetchInterval: POLLING_DRAFT_MS,
    retry: false,
    enabled: acces.isSuccess,
  });
  const champions = useChampions();
  const queryClient = useQueryClient();
  const jouer = $api.useMutation(
    "post",
    "/liens/{lien}/draft-champions/actions",
    {
      onSuccess: (data) =>
        queryClient.setQueryData(
          ["get", "/liens/{lien}/draft-champions", path],
          data,
        ),
      onSettled: () =>
        queryClient.invalidateQueries({
          queryKey: ["get", "/liens/{lien}/draft-champions"],
        }),
    },
  );

  const rafraichir = () => {
    queryClient.invalidateQueries({
      queryKey: ["get", "/liens/{lien}/draft-champions"],
    });
    queryClient.invalidateQueries({ queryKey: ["get", "/liens/{lien}"] });
  };
  const demanderReset = $api.useMutation(
    "post",
    "/liens/{lien}/draft-champions/reset",
    { onSettled: rafraichir },
  );
  const repondreReset = $api.useMutation(
    "post",
    "/liens/{lien}/draft-champions/reset/reponse",
    {
      onSettled: rafraichir,
    },
  );

  const surEtat = {
    onSuccess: (data: Draft) => queryClient.setQueryData(["get", "/liens/{lien}/draft-champions", path], data),
    onSettled: () =>
      queryClient.invalidateQueries({
        queryKey: ["get", "/liens/{lien}/draft-champions"],
      }),
  };
  const pause = $api.useMutation("post", "/liens/{lien}/draft-champions/pause", surEtat);
  const acceptationPause = $api.useMutation("post", "/liens/{lien}/draft-champions/pause/acceptation", surEtat);
  const refusPause = $api.useMutation("post", "/liens/{lien}/draft-champions/pause/refus", surEtat);
  const reprise = $api.useMutation("post", "/liens/{lien}/draft-champions/reprise", surEtat);
  const acceptation = $api.useMutation("post", "/liens/{lien}/draft-champions/reprise/acceptation", surEtat);
  const refus = $api.useMutation("post", "/liens/{lien}/draft-champions/reprise/refus", surEtat);

  const pret = $api.useMutation("put", "/liens/{lien}/pret", {
    onSuccess: (data) =>
      queryClient.setQueryData(["get", "/liens/{lien}", path], data),
  });

  const draftOuverte =
    draft.isError && problemStatus(draft.error) === 404
      ? null
      : draft.data;
  const equipeDuLien =
    portee === "Capitaine" && acces.data?.portee === "Capitaine"
      ? acces.data.equipe
      : null;
  const sons = useSonsDeLaDraft(draftOuverte, equipeDuLien);
  const maintenant = useMaintenant(1000);
  const chat = useChatDeLaDraft(lien, draftOuverte != null && !draftOuverte.terminee);

  if (acces.isError)
    return <Attente titre="Draft">{problemStatus(acces.error) === 404 ? <LienInvalide /> : <ErrorAlert error={acces.error} />}</Attente>;
  if (acces.isPending || draft.isPending) return <Attente titre="Draft"><LoadingRows /></Attente>;

  // Un Lien spectateur sur la page capitaine ne donne aucune action.
  const equipe = equipeDuLien;
  const badge = equipe ? `Tu es le capitaine de l'Équipe ${equipe}` : "En direct · lecture seule";

  // « Prêt » vaut pour chaque game de la Série : tant qu'elle est en cours et qu'aucune draft n'est ouverte
  // (la première, après un Reset, ou la suivante une fois la game terminée), le Capitaine peut se déclarer prêt.
  const pretCapitaine = equipe && acces.data.pretPossible && (
    <PretDuCapitaine
      pret={acces.data.pret}
      adversairePret={acces.data.adversairePret}
      enCours={pret.isPending}
      erreur={pret.isError ? pret.error : null}
      onChange={(valeur) => pret.mutate({ ...path, body: { pret: valeur } })}
    />
  );
  const son = <BoutonSon coupe={sons.coupe} basculer={sons.basculer} />;

  if (!draftOuverte) {
    return problemStatus(draft.error) === 404 ? (
      <Attente titre={equipe ? "Prêt pour la draft ?" : "Ça va commencer"} badge={badge} actions={son}>
        {draft.data && (
          <p role="status" className="surgit">
            <strong className="block">Draft remise à zéro</strong>
            Les bans, les picks et le chrono sont effacés.
          </p>
        )}
        <p>La Draft de champions n'est pas encore ouverte : elle démarre toute seule quand les deux Capitaines sont prêts.</p>
        {pretCapitaine}
      </Attente>
    ) : (
      <Attente titre="Draft" badge={badge}>
        <ErrorAlert error={draft.error} />
      </Attente>
    );
  }

  const enDirect = !draftOuverte.terminee;
  const reponses = [repondreReset, acceptationPause, refusPause, acceptation, refus];
  const demandes = [demanderReset, pause, reprise];
  const vote = voteEnCours(draftOuverte);
  const demande = {
    equipe,
    enCours: (vote !== null && Date.parse(vote.expireLe) > maintenant) || demandes.some((d) => d.isPending),
    erreur: demandes.find((d) => d.isError)?.error,
    onReset: () => demanderReset.mutate(path),
    onPause: () => pause.mutate(path),
    onReprise: () => reprise.mutate(path),
  };

  return (
    <DraftChampionsView
      key={draftOuverte.gameId}
      plein
      avecChat={enDirect && chat.ouvert}
      draft={draftOuverte}
      champions={champions.data ?? []}
      equipe={equipe}
      spectateur={equipe === null}
      jeu={
        equipe && peutJouer(draftOuverte, equipe)
          ? {
              pending: jouer.isPending,
              error: jouer.isError ? jouer.error : null,
              onJouer: (tour, championId) => jouer.mutate({ ...path, body: { tour, championId } }),
            }
          : null
      }
      fin={pretCapitaine}
      entete={
        <header className="relative z-10 flex flex-wrap items-center justify-between gap-3 px-4 py-2">
          <div className="flex items-center gap-4">
            <Marque />
            <p>
              <span className="block font-semibold">
                Série {draftOuverte.seriesId} · Game {draftOuverte.gameId}
                {draftOuverte.fearless && " · Fearless"}
              </span>
              <span className="text-sm text-zinc-300">{badge}</span>
            </p>
          </div>
          <div className="flex flex-wrap items-center gap-1">
            {equipe && enDirect && !draftOuverte.pause && <DemandesDuCapitaine draft={draftOuverte} demande={{ ...demande, equipe }} />}
            {son}
            {enDirect && !chat.ouvert && <BoutonDuChat chat={chat} />}
          </div>
        </header>
      }
      arret={
        <>
          {draftOuverte.pause && <EnPause draft={draftOuverte} pause={draftOuverte.pause} demande={equipe ? demande : null} />}
          <VotesDeLaDraft
            draft={draftOuverte}
            equipe={equipe}
            enCours={reponses.some((r) => r.isPending)}
            erreur={reponses.find((r) => r.isError)?.error}
            onRepondre={(genre, accepte) => {
              if (genre === "reset") repondreReset.mutate({ ...path, body: { accepte } });
              else if (genre === "pause") (accepte ? acceptationPause : refusPause).mutate(path);
              else (accepte ? acceptation : refus).mutate(path);
            }}
          />
          {enDirect && chat.ouvert && <ChatDeLaDraft lien={lien} chat={chat} equipeBlue={draftOuverte.equipeBlue} />}
        </>
      }
    >
      {demande.erreur != null && !draftOuverte.pause && <ErrorAlert error={demande.erreur} />}
      {champions.isError && <ErrorAlert error={champions.error} />}
    </DraftChampionsView>
  );
}

/** La page d'un lien tant que la draft n'est pas ouverte : ce qu'on attend, et « Je suis prêt » pour un Capitaine. */
function Attente({ titre, badge, actions, children }: { titre: string; badge?: string; actions?: ReactNode; children: ReactNode }) {
  return (
    <div className="draft client relative flex min-h-screen flex-col overflow-hidden">
      <FondDuClient />
      <header className="relative flex items-center justify-between px-4 py-2">
        <Marque />
        {actions}
      </header>
      <div className="relative mx-auto flex w-full max-w-3xl flex-1 flex-col items-center justify-center gap-5 px-4 pb-24 text-center text-lg">
        {badge && <p className="text-zinc-300">{badge}</p>}
        <h1 className="surgit text-[clamp(46px,7vw,104px)] leading-none">{titre}</h1>
        {children}
      </div>
    </div>
  );
}

/** « Je suis prêt » : le Capitaine se met prêt, et peut se raviser tant que l'autre ne l'est pas. */
function PretDuCapitaine({
  pret,
  adversairePret,
  enCours,
  erreur,
  onChange,
}: {
  pret: boolean;
  adversairePret: boolean;
  enCours: boolean;
  erreur: unknown;
  onChange: (pret: boolean) => void;
}) {
  return (
    <div className="flex flex-col items-center gap-3">
      <Button size="lg" variant={pret ? "outline" : "default"} className={pret ? undefined : "verrou"} disabled={enCours} onClick={() => { bruit("verrou"); onChange(!pret); }}>
        {pret ? "Je ne suis plus prêt" : "Je suis prêt"}
      </Button>
      <p role="status" className={adversairePret ? "text-vert" : "text-zinc-300"}>
        {adversairePret ? "L'autre Capitaine est prêt." : "L'autre Capitaine n'est pas encore prêt."}
      </p>
      {erreur != null && <ErrorAlert error={erreur} />}
    </div>
  );
}

interface Demande {
  equipe: string | null;
  /** Une demande attend sa réponse ou part : une seule à la fois. */
  enCours: boolean;
  erreur: unknown;
  onReset: () => void;
  onPause: () => void;
  onReprise: () => void;
}

/** Les demandes d'un Capitaine pendant la draft : une pause (une fois par Équipe) ou un Reset, avec l'accord de l'autre. */
function DemandesDuCapitaine({ draft, demande }: { draft: Draft; demande: Demande }) {
  const disponible = demande.equipe === "A" ? draft.pauseDisponibleA : draft.pauseDisponibleB;
  if (demande.enCours) return null;
  return (
    <>
      {disponible && (
        <Button variant="ghost" aria-label="Mettre en pause" onClick={demande.onPause}>
          <PauseIcon />
          Pause
        </Button>
      )}
      <Button variant="ghost" aria-label="Demander un Reset de la draft" onClick={demande.onReset}>
        <RotateCcwIcon />
        Reset
      </Button>
    </>
  );
}

function BoutonSon({ coupe, basculer }: { coupe: boolean; basculer: () => void }) {
  const Icone = coupe ? VolumeXIcon : Volume2Icon;
  const nom = coupe ? "Remettre le son" : "Couper le son";
  return (
    <Button variant="ghost" size="icon" aria-label={nom} title={nom} onClick={basculer}>
      <Icone className="size-5" />
    </Button>
  );
}

function LienInvalide() {
  return (
    <div role="alert" className="flex flex-col gap-2">
      <strong>Ce lien n'est pas valide</strong>
      <p>
        Il est inconnu, a été renouvelé par l'organisateur, ou le Lien spectateur n'est pas encore disponible. Demande le lien à jour à
        l'organisateur.
      </p>
    </div>
  );
}

/** Jouer le tour courant : le capitaine par son lien, ou l'organisateur à sa place une fois l'échéance atteinte. */
export interface JeuDuTour {
  pending: boolean;
  error: unknown;
  onJouer: (tour: number, championId: string) => void;
}

/** L'instant courant, rafraîchi régulièrement : temps restant et échéance du tour. */
export function useMaintenant(intervalleMs = 250): number {
  const [maintenant, setMaintenant] = useState(() => Date.now());
  useEffect(() => {
    const id = setInterval(() => setMaintenant(Date.now()), intervalleMs);
    return () => clearInterval(id);
  }, [intervalleMs]);
  return maintenant;
}

/**
 * La Draft de champions d'une game : le tour courant et son chrono, les bans et les picks de chaque côté et, avec un
 * `jeu`, le choix du champion. `plein` : la page entière d'un lien ; sinon, un cadre dans une page.
 */
export function DraftChampionsView({
  draft,
  champions,
  equipe,
  jeu,
  consigne,
  avecEquipes = true,
  spectateur = false,
  plein = false,
  avecChat = false,
  entete,
  arret,
  fin,
  children,
}: {
  draft: Draft;
  champions: Champion[];
  /** L'Équipe du Lien capitaine ; null pour le spectateur et l'organisateur. */
  equipe: string | null;
  /** Le tour courant peut être joué ici ; null en lecture seule. */
  jeu: JeuDuTour | null;
  /** Remplace la consigne du tour courant (« Au tour de l'Équipe A »). */
  consigne?: string;
  /** Affiche les Équipes et leurs rôles quand la Draft est terminée. */
  avecEquipes?: boolean;
  /** Vue en lecture seule du lien public : le tour annoncé en grand, sans grille de champions. */
  spectateur?: boolean;
  plein?: boolean;
  /** Le chat est ouvert à droite : la draft lui laisse sa place. */
  avecChat?: boolean;
  entete?: ReactNode;
  /** Ce qui reste en couleur quand la draft est en pause : la fenêtre de pause, les votes, le chat. */
  arret?: ReactNode;
  /** Sous la draft terminée : « Je suis prêt » pour la game suivante. */
  fin?: ReactNode;
  children?: ReactNode;
}) {
  const parId = useMemo(() => new Map(champions.map((c) => [c.id, c])), [champions]);
  const tours = toursDeLaDraft(draft);
  const tour = draft.terminee ? null : draft.tourCourant;
  // Le champion sélectionné ne vaut que pour le tour où on l'a cliqué.
  const [selection, setSelection] = useState<{ tour: number; id: string } | null>(null);
  const choisi = jeu && selection?.tour === tour?.numero ? selection!.id : null;
  const grille = tour !== null && (jeu !== null || equipe !== null);
  // Seuls les champions verrouillés sous nos yeux sont révélés : pas ceux d'avant l'ouverture de la page.
  const dernier = tours.findLast((t) => t.championId) ?? null;
  const [depart] = useState(dernier?.numero ?? 0);
  const neuf = plein && dernier && dernier.numero > depart ? dernier : null;
  const nom = (id: string) => parId.get(id)?.name ?? id;

  return (
    <div
      className={cn(
        "draft client relative flex flex-col overflow-hidden",
        plein ? "plein" : "rounded-xl",
        avecChat && "avec-chat",
        draft.pause && "fige",
        jeu && "a-moi",
        tour?.action === "ban" && "ban-en-cours",
      )}
    >
      <FondDuClient />
      {entete}
      {children && <div className="relative z-10 flex flex-col gap-2 px-4">{children}</div>}
      {plein && draft.terminee ? (
        <FinDeDraft draft={draft} tours={tours} parId={parId} suite={fin} />
      ) : (
        <div className={cn("plateau", neuf?.action === "ban" && (neuf.numero % 2 ? "secousse" : "secousse-bis"))}>
          <EtatDuTour draft={draft} equipe={equipe} consigne={consigne} spectateur={spectateur} sonore={plein} />
          {(["blue", "red"] as const).map((side) => (
            <CoteDraft key={side} side={side} draft={draft} tours={tours} parId={parId} choisi={choisi} />
          ))}
          <section aria-label="Champions" className="centre">
            {grille ? (
              <ChoixChampion
                key={tour.numero}
                draft={draft}
                champions={champions}
                jeu={jeu}
                choisi={choisi}
                onChoisir={(id) => setSelection({ tour: tour.numero, id })}
              />
            ) : (
              <Suivi tours={tours} parId={parId} />
            )}
          </section>
          {draft.championsDejaJoues && draft.championsDejaJoues.length > 0 && (
            <section className="deja-joues">
              <h2>Fearless</h2>
              <p>Déjà joués dans la série</p>
              <ul aria-label="Champions déjà joués (Fearless)">
                {draft.championsDejaJoues.map((id) => (
                  <li key={id} title={nom(id)}>
                    {parId.has(id) && <img src={parId.get(id)!.imageUrl} alt="" />}
                    <span className={cn(parId.has(id) && "sr-only")}>{nom(id)}</span>
                  </li>
                ))}
              </ul>
            </section>
          )}
        </div>
      )}
      {avecEquipes && draft.terminee && (draft.teamA.length > 0 || draft.teamB.length > 0) && (
        <div className="relative z-10 mx-auto grid w-full max-w-7xl gap-x-10 gap-y-4 px-4 pb-20 md:grid-cols-2">
          <TeamCard equipe="A" players={draft.teamA} capitaine={draft.capitaineA} />
          <TeamCard equipe="B" players={draft.teamB} capitaine={draft.capitaineB} />
        </div>
      )}
      {neuf && <Revelation tour={neuf} nom={nom(neuf.championId!)} par={campDe(draft, neuf.side).nom} />}
      {plein && <Particules tour={neuf} />}
      {arret && <div className="arret contents">{arret}</div>}
    </div>
  );
}

/** L'Équipe qui joue ce side, son nom affiché (celui de son Capitaine) et ses autres joueurs. */
function campDe(draft: Draft, side: string) {
  const equipe = side === "blue" ? draft.equipeBlue : draft.equipeRed;
  const [joueurs, capitaineId] = equipe === "A" ? [draft.teamA, draft.capitaineA] : [draft.teamB, draft.capitaineB];
  const capitaine = joueurs.find((p) => p.playerId === capitaineId)?.prenom;
  return { equipe, nom: capitaine ?? `Équipe ${equipe}`, capitaine, autres: joueurs.filter((p) => p.playerId !== capitaineId).map((p) => p.prenom) };
}

/** La page d'un lien une fois la draft finie : les deux compositions, et ce qu'il reste à faire. */
function FinDeDraft({ draft, tours, parId, suite }: { draft: Draft; tours: TourDeLaDraft[]; parId: Map<string, Champion>; suite: ReactNode }) {
  const composition = (side: "blue" | "red") => (
    <section role="group" aria-label={`Équipe ${campDe(draft, side).equipe}, ${side} side`} className={cn("composition", side)}>
      <h2>{campDe(draft, side).nom}</h2>
      <ol aria-label="Picks">
        {tours
          .filter((t) => t.side === side && t.action === "pick" && t.championId)
          .map((t) => (
            <li key={t.numero}>
              <img src={portraitUrl(t.championId!)} alt="" />
              <b>{parId.get(t.championId!)?.name ?? t.championId}</b>
            </li>
          ))}
      </ol>
      <Bans side={side} tours={tours} parId={parId} />
    </section>
  );
  return (
    <div className="fin-de-draft">
      <p role="status">Draft terminée</p>
      <h1>À vous de jouer</h1>
      <div className="affrontement">
        {composition("blue")}
        <span aria-hidden className="vs">VS</span>
        {composition("red")}
      </div>
      <div className="suite">
        <section>
          <h2>Lancez la game</h2>
          <p>Créez la partie personnalisée dans LoL, avec le Companion ouvert sur au moins un PC. Le résultat arrivera tout seul sur le site.</p>
        </section>
        <section>
          <h2>Cette page peut être fermée</h2>
          <p>Garde juste ton lien : c'est le même pour la game suivante de la série.</p>
          <a href="/" className="verrou">Retour sur Shameless</a>
        </section>
      </div>
      {suite}
    </div>
  );
}

/** Le tour en grand et son chrono, dont la barre se vide vers le centre. `sonore` : les dix dernières secondes s'entendent. */
function EtatDuTour({
  draft,
  equipe,
  consigne,
  spectateur,
  sonore,
}: {
  draft: Draft;
  equipe: string | null;
  consigne?: string;
  spectateur: boolean;
  sonore: boolean;
}) {
  const maintenant = useMaintenant();
  const tour = draft.tourCourant;
  // En pause, l'échéance n'avance plus : le temps gelé est dans la fenêtre de pause.
  const secondes = !tour ? 0 : draft.pause ? Math.ceil(draft.pause.tempsRestantTourMs / 1000) : secondesRestantes(tour, maintenant);
  const presse = secondes <= 10;
  const tic = sonore && !draft.pause && presse && secondes > 0;
  useEffect(() => {
    if (tic) bruit(secondes <= 5 ? "chrono-5" : "chrono-10");
  }, [tic, secondes]);

  if (draft.terminee || !tour) {
    return (
      <div role="status" className="etat">
        <h1>Draft terminée</h1>
      </div>
    );
  }

  const aToi = equipe !== null && tour.equipe === equipe;
  const ban = tour.action === "ban";
  const reste = Math.min(DUREE_TOUR_S, secondes);
  return (
    <div className={cn("etat", presse && "presse")}>
      <p aria-label="Tour courant" className="phase">
        {ban ? "Phase de bans" : "Phase de picks"} · tour {tour.numero}/{draft.tours.length} · {libelleTour(draft.tours, tour.numero)}
      </p>
      <h1>{aToi ? `À toi de ${ban ? "bannir" : "choisir"}` : `L'Équipe ${tour.equipe} ${ban ? "bannit" : "choisit"}`}</h1>
      <p aria-label="Temps restant" className="temps">
        {secondes}
        <span className="sr-only"> s</span>
      </p>
      <svg aria-hidden viewBox={`0 0 ${DUREE_TOUR_S} 1`} preserveAspectRatio="none" className="chrono">
        <rect x={(DUREE_TOUR_S - reste) / 2} width={reste} height="1" />
      </svg>
      {!draft.pause && !spectateur && (
        <p className="consigne">{consigne ?? (aToi ? `Équipe ${tour.equipe}, c'est ton tour` : `Au tour de l'Équipe ${tour.equipe}`)}</p>
      )}
    </div>
  );
}

/** Un tour dure 60 s côté API : la longueur de la barre pleine. */
const DUREE_TOUR_S = 60;

/** La draft est en pause : le temps du tour est gelé, la reprise automatique approche. Laisse passer les clics vers le chat. */
function EnPause({ draft, pause, demande }: { draft: Draft; pause: NonNullable<Draft["pause"]>; demande: Demande | null }) {
  const reprise = Math.max(0, Math.ceil((Date.parse(pause.finLe) - useMaintenant()) / 1000));
  return (
    <div className="croise pointer-events-none fixed inset-0 z-30 flex items-center justify-center p-4">
      <section
        aria-labelledby="draft-en-pause"
        className="surgit pointer-events-auto flex w-full max-w-md flex-col items-center gap-5 rounded-2xl bg-plan p-7 text-center shadow-2xl"
      >
        <h2 id="draft-en-pause" className="titre text-6xl">
          Draft en pause
        </h2>
        <div className="flex flex-col gap-1 text-zinc-300">
          <p>
            Demandée par l'Équipe {pause.parEquipe}. Il reste{" "}
            <span aria-label="Temps restant du tour" className="chiffre font-semibold text-white">
              {Math.ceil(pause.tempsRestantTourMs / 1000)} s
            </span>{" "}
            à l'Équipe {draft.tourCourant?.equipe}.
          </p>
          <p>
            Reprise automatique dans{" "}
            <span aria-label="Reprise automatique dans" className="chiffre font-semibold text-white">
              {formaterDecompte(reprise)}
            </span>
          </p>
        </div>
        {demande && (
          <div className="flex w-full flex-col gap-2">
            {!demande.enCours && (
              <>
                <Button size="lg" onClick={demande.onReprise}>
                  <PlayIcon />
                  Demander la reprise
                </Button>
                <Button variant="outline" aria-label="Demander un Reset de la draft" onClick={demande.onReset}>
                  <RotateCcwIcon />
                  Demander un reset
                </Button>
              </>
            )}
            {demande.erreur != null && <ErrorAlert error={demande.erreur} />}
            <p className="text-sm text-zinc-300">L'autre capitaine doit être d'accord.</p>
          </div>
        )}
      </section>
    </div>
  );
}

function Bans({ side, tours, parId }: { side: "blue" | "red"; tours: TourDeLaDraft[]; parId: Map<string, Champion> }) {
  const nom = (id: string) => parId.get(id)?.name ?? id;
  return (
    <ol aria-label="Bans" className={cn("bans", side)}>
      {tours
        .filter((t) => t.side === side && t.action === "ban")
        .map((t) => (
          <li
            key={t.numero}
            data-tour={t.numero}
            title={t.championId ? `${t.libelle} : ${nom(t.championId)}` : t.libelle}
            className={cn(t.championId && "plein", t.courant && "courant")}
          >
            {t.championId && <img src={parId.get(t.championId)?.imageUrl} alt={`${nom(t.championId)} banni`} className="tampon" />}
          </li>
        ))}
    </ol>
  );
}

/** Les bans et les picks d'un côté, sous le nom de son Capitaine. */
function CoteDraft({
  side,
  draft,
  tours,
  parId,
  choisi,
}: {
  side: "blue" | "red";
  draft: Draft;
  tours: TourDeLaDraft[];
  parId: Map<string, Champion>;
  choisi: string | null;
}) {
  const { equipe, nom: camp, capitaine, autres } = campDe(draft, side);
  return (
    <section role="group" aria-label={`Équipe ${equipe}, ${side} side`} className="contents">
      <Bans side={side} tours={tours} parId={parId} />
      <div className={cn("colonne", side)}>
        <h2>{camp}</h2>
        {capitaine && <p>{autres.length > 0 ? autres.join(" · ") : `Équipe ${equipe}`}</p>}
        <ol aria-label="Picks" className="picks">
          {tours
            .filter((t) => t.side === side && t.action === "pick")
            .map((t) => {
              const vu = t.championId ?? (t.courant ? choisi : null);
              return (
                <li
                  key={t.numero}
                  data-tour={t.numero}
                  title={t.libelle}
                  className={cn(t.championId ? "plein" : vu && "intention", t.courant && "courant")}
                >
                  {vu && <span className="vue"><img key={vu} src={splashUrl(vu)} alt="" /></span>}
                  {t.championId && <span className="eclair" />}
                  <b>{vu && (parId.get(vu)?.name ?? vu)}</b>
                </li>
              );
            })}
        </ol>
      </div>
    </section>
  );
}

/** Sans rien à jouer ici : les vingt tours dans l'ordre. */
function Suivi({ tours, parId }: { tours: TourDeLaDraft[]; parId: Map<string, Champion> }) {
  const nom = (id: string) => parId.get(id)?.name ?? id;
  return (
    <ol aria-label="Ordre Tournament" className="ordre">
      {tours.map((t) => (
        <li
          key={t.numero}
          aria-current={t.courant ? "step" : undefined}
          title={`${t.numero}. ${t.libelle}${t.championId ? ` : ${nom(t.championId)}` : ""}`}
          className={cn(t.side, t.action, t.courant && "courant")}
        >
          {t.championId ? <img src={parId.get(t.championId)?.imageUrl} alt={nom(t.championId)} /> : <span>{t.action === "ban" ? "Ban" : "Pick"}</span>}
        </li>
      ))}
    </ol>
  );
}

const roleDeLaVoie: Record<Voie, Role> = { top: "Top", jungle: "Jungle", mid: "Mid", adc: "Adc", support: "Support" };

/** Le champion du tour courant, choisi parmi ceux encore disponibles. */
function ChoixChampion({
  draft,
  champions,
  jeu,
  choisi,
  onChoisir,
}: {
  draft: Draft;
  champions: Champion[];
  jeu: JeuDuTour | null;
  choisi: string | null;
  onChoisir: (id: string) => void;
}) {
  const tour = draft.tourCourant!;
  const [recherche, setRecherche] = useState("");
  const [voie, setVoie] = useState<Voie | null>(null);
  const pris = championsPris(draft.actions);
  const dejaJoues = new Set(draft.championsDejaJoues ?? []);
  const verbe = tour.action === "ban" ? "Bannir" : "Choisir";
  const nomChoisi = champions.find((c) => c.id === choisi)?.name;
  const jouable = jeu !== null && choisi !== null && !pris.has(choisi) && !jeu.pending;
  const valider = () => {
    if (!jouable) return;
    bruit("verrou");
    jeu.onJouer(tour.numero, choisi);
  };

  return (
    <>
      <div className="filtres">
        <Input
          type="search"
          aria-label="Rechercher un champion"
          placeholder="Rechercher un champion"
          value={recherche}
          onChange={(e) => setRecherche(e.target.value)}
          className="min-w-40 flex-1"
        />
        <div role="group" aria-label="Filtrer par voie" className="flex gap-1">
          {[{ id: null, libelle: "Tous" }, ...VOIES].map((v) => (
            <button
              key={v.libelle}
              type="button"
              aria-pressed={voie === v.id}
              title={v.libelle}
              onClick={() => {
                bruit("filtre");
                setVoie(v.id);
              }}
              className="voie"
            >
              {v.id && (
                <span aria-hidden>
                  <IconeRole role={roleDeLaVoie[v.id]} className="size-6" />
                </span>
              )}
              <span className={v.id ? "sr-only" : "text-sm"}>{v.libelle}</span>
            </button>
          ))}
        </div>
      </div>
      {jeu?.error != null && <ErrorAlert error={jeu.error} />}
      <ul className="grille">
        {filtrerChampions(champions, recherche, voie).map((c) => {
          const indisponible = pris.has(c.id);
          const dejaJoue = dejaJoues.has(c.id);
          return (
            <li key={c.id}>
              <button
                type="button"
                title={c.name}
                disabled={indisponible || !jeu}
                aria-pressed={choisi === c.id}
                onPointerEnter={() => jeu && !indisponible && bruit("survol")}
                onClick={() => {
                  bruit("clic");
                  onChoisir(c.id);
                }}
                onDoubleClick={valider}
                className={cn(indisponible && "pris", dejaJoue && "deja")}
              >
                <img src={c.imageUrl} alt="" loading="lazy" />
                <span className="sr-only">{c.name}</span>
                {dejaJoue && (
                  <span className="joue">
                    <HistoryIcon aria-hidden className="size-3" />
                    <span>Joué</span>
                  </span>
                )}
                {dejaJoue && <span className="sr-only">(déjà joué dans la Série)</span>}
                {indisponible && <span className="sr-only">(indisponible)</span>}
              </button>
            </li>
          );
        })}
      </ul>
      {jeu && (
        <Button size="lg" className="verrou" disabled={!jouable} onPointerEnter={() => jouable && bruit("survol-verrou")} onClick={valider}>
          {nomChoisi ? `${verbe} ${nomChoisi}` : verbe}
        </Button>
      )}
    </>
  );
}
