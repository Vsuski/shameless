import { useQueryClient } from "@tanstack/react-query";
import { ChevronsDownIcon, MessageSquareIcon, SendIcon } from "lucide-react";
import { type FormEvent, useEffect, useRef, useState } from "react";
import { $api } from "@/api/client";
import { AvatarJoueur } from "@/components/avatar-joueur";
import { ErrorAlert } from "@/components/query-state";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { POLLING_DRAFT_MS } from "@/lib/draft-champions-queries";
import { ding } from "@/lib/draft-sons";
import { cn } from "@/lib/utils";

/** Longueur maximale d'un message, la même que côté API. */
const LONGUEUR_MAX = 300;

const CLE_SPECTATEUR = "shameless:spectateur-id";
const CLE_CHAT_OUVERT = "shameless:chat-ouvert";

const EMOTES_DE_LOL = "https://raw.communitydragon.org/latest/plugins/rcp-be-lol-game-data/global/default/assets/loadouts/summoneremotes";
/** Les emotes de LoL : un message fait d'un seul code (« :coeur: ») s'affiche en image. */
const EMOTES: Record<string, { nom: string; image: string }> = {
  ":coeur:": { nom: "Poro amoureux", image: "events/snowdown/event_snowdown_poro_love_inventory.png" },
  ":bravo:": { nom: "Poro content", image: "flairs/poro_happy_cheers_inventory.png" },
  ":nargue:": { nom: "Poro insolent", image: "flairs/poro_happy_taunt_inventory.png" },
  ":triste:": { nom: "Amumu triste", image: "events/snowdown/event_snowdown_amumu_sad_inventory.png" },
  ":rire:": { nom: "Rire maléfique", image: "esports/digital_esports/em_laughs_in_evil_inventory.png" },
  ":penta:": { nom: "Poro Pentakill", image: "events/mayhem/5205_pentakill_poro_inventory.accessories_16_21.png" },
};

let idEnMemoire: string | null = null;

/**
 * Le jeton qui garde le pseudo « Spectateur N » d'un spectateur sans connexion d'un message à l'autre.
 * Conservé dans le navigateur ; en mémoire seulement si le stockage est indisponible.
 */
export function spectateurId(): string {
  try {
    const existant = localStorage.getItem(CLE_SPECTATEUR);
    if (existant) return existant;
    const nouveau = crypto.randomUUID();
    localStorage.setItem(CLE_SPECTATEUR, nouveau);
    return nouveau;
  } catch {
    return (idEnMemoire ??= crypto.randomUUID());
  }
}

/** Ouvert d'office seulement là où il tient à côté de la draft ; ensuite, le dernier choix fait. */
function ouvertAuDepart(): boolean {
  const large = window.innerWidth >= 1024;
  try {
    return (localStorage.getItem(CLE_CHAT_OUVERT) ?? (large ? "oui" : "non")) === "oui";
  } catch {
    return large;
  }
}

/**
 * Le chat de la draft : ses messages, relus régulièrement, et son volet ouvert ou rabattu. Un message d'un autre fait
 * sonner ; volet rabattu, il compte comme non lu. `actif` : la draft est ouverte et pas terminée.
 */
export function useChatDeLaDraft(lien: string, actif: boolean) {
  const [ouvert, setOuvert] = useState(ouvertAuDepart);
  const messages = $api.useQuery(
    "get",
    "/liens/{lien}/draft-champions/messages",
    { params: { path: { lien } } },
    { refetchInterval: POLLING_DRAFT_MS, retry: false, enabled: actif },
  );
  const liste = messages.data?.messages ?? [];
  const total = messages.data ? liste.length : null;
  // Les messages déjà là à l'arrivée ne sont ni sonnés ni comptés.
  const [lus, setLus] = useState<number | null>(null);
  if (total !== null && (lus === null || lus > total || (ouvert && lus !== total))) setLus(total);

  const entendus = useRef<number | null>(null);
  const ecrits = useRef(0);
  useEffect(() => {
    if (total === null) return;
    const nouveaux = entendus.current === null ? 0 : total - entendus.current;
    if (nouveaux > ecrits.current) ding();
    if (nouveaux !== 0) ecrits.current = Math.max(0, ecrits.current - Math.max(0, nouveaux));
    entendus.current = total;
  }, [total]);

  return {
    liste,
    ouvert,
    nonLus: ouvert || total === null || lus === null ? 0 : total - lus,
    /** À appeler quand on écrit soi-même : ce message-là ne sonne pas. */
    noterEcrit: () => void ecrits.current++,
    basculer: () => {
      try {
        localStorage.setItem(CLE_CHAT_OUVERT, ouvert ? "non" : "oui");
      } catch {
        // Sans stockage, le choix vaut pour cette page.
      }
      setOuvert(!ouvert);
    },
  };
}

type Chat = ReturnType<typeof useChatDeLaDraft>;

/** Le bouton de l'en-tête quand le chat est rabattu, avec le nombre de messages non lus. */
export function BoutonDuChat({ chat: { nonLus, basculer } }: { chat: Chat }) {
  return (
    <Button variant="ghost" aria-expanded={false} aria-label={nonLus ? `Ouvrir le chat, ${nonLus} non lus` : "Ouvrir le chat"} onClick={basculer}>
      <span key={nonLus} className={cn("relative", nonLus > 0 && "sonne mr-1.5")}>
        <MessageSquareIcon className="size-5" />
        {nonLus > 0 && (
          <span className="tampon absolute -top-2.5 -right-2.5 flex h-5 min-w-5 items-center justify-center rounded-full bg-rouge px-1 text-xs font-bold text-black">
            {nonLus > 9 ? "9+" : nonLus}
          </span>
        )}
      </span>
      <span className="hidden sm:inline">Chat</span>
    </Button>
  );
}

/** Le chat : sous la colonne bleue sur un grand écran, comme dans le client LoL ; un volet en bas sinon. */
export function ChatDeLaDraft({ lien, chat, equipeBlue }: { lien: string; chat: Chat; equipeBlue?: string }) {
  const { liste, basculer, noterEcrit } = chat;
  const queryClient = useQueryClient();
  const [texte, setTexte] = useState("");
  const fil = useRef<HTMLUListElement>(null);
  const ecrire = $api.useMutation("post", "/liens/{lien}/draft-champions/messages", {
    onSuccess: (_, { body }) => {
      noterEcrit();
      if (!(body.contenu! in EMOTES)) setTexte("");
    },
    onSettled: () => queryClient.invalidateQueries({ queryKey: ["get", "/liens/{lien}/draft-champions/messages"] }),
  });

  useEffect(() => {
    if (fil.current) fil.current.scrollTop = fil.current.scrollHeight;
  }, [liste.length]);

  const dire = (contenu: string) => ecrire.mutate({ params: { path: { lien } }, body: { contenu, spectateurId: spectateurId() } });
  const envoyer = (e: FormEvent) => {
    e.preventDefault();
    if (texte.trim()) dire(texte.trim());
  };

  return (
    <section
      aria-label="Chat"
      className="chat z-40 flex flex-col"
    >
      <div className="flex items-center justify-between pl-3">
        <h2>Chat</h2>
        <Button variant="ghost" size="icon" aria-label="Rabattre le chat" title="Rabattre le chat" aria-expanded onClick={basculer}>
          <ChevronsDownIcon className="size-5" />
        </Button>
      </div>
      <ul ref={fil} role="log" aria-label="Messages" tabIndex={0} className="flex min-h-0 flex-1 flex-col gap-1.5 overflow-y-auto px-3 py-1">
        {liste.length === 0 && <li className="mt-auto text-doux">Aucun message.</li>}
        {liste.map((m, i) => (
          <li key={m.id} className={cn("message flex items-start gap-2 text-sm leading-snug", i === 0 && "mt-auto")}>
            <AvatarJoueur prenom={m.auteur} avatarUrl={m.avatarUrl} className="size-6 text-xs" />
            <div className="min-w-0 pt-0.5 wrap-anywhere">
              <strong className={cn("mr-1.5 font-semibold", !m.equipe ? "spectateur" : equipeBlue && (m.equipe === equipeBlue ? "blue" : "red"))}>{m.auteur}</strong>
              {EMOTES[m.contenu] ? (
                <img src={`${EMOTES_DE_LOL}/${EMOTES[m.contenu]!.image}`} alt={EMOTES[m.contenu]!.nom} className="tampon block size-[74px] object-contain" />
              ) : (
                <span>{m.contenu}</span>
              )}
            </div>
          </li>
        ))}
      </ul>
      {ecrire.isError && (
        <div className="px-3">
          <ErrorAlert error={ecrire.error} />
        </div>
      )}
      <div role="group" aria-label="Emotes" className="flex justify-between px-3">
        {Object.entries(EMOTES).map(([code, { nom, image }]) => (
          <button key={code} type="button" title={nom} aria-label={nom} disabled={ecrire.isPending} onClick={() => dire(code)} className="size-10 transition-transform hover:-translate-y-0.5 hover:scale-125">
            <img src={`${EMOTES_DE_LOL}/${image}`} alt="" className="size-full object-contain" />
          </button>
        ))}
      </div>
      <form onSubmit={envoyer} className="flex gap-2 p-2">
        <Input
          aria-label="Message"
          placeholder="Écrire à tous"
          value={texte}
          maxLength={LONGUEUR_MAX}
          onChange={(e) => setTexte(e.target.value)}
          className="min-w-0 flex-1"
        />
        <Button type="submit" size="icon" aria-label="Envoyer" disabled={ecrire.isPending || !texte.trim()}>
          <SendIcon />
        </Button>
      </form>
    </section>
  );
}
