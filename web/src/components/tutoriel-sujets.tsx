import { ChevronDownIcon } from "lucide-react";
import type { ReactNode } from "react";
import { Badge } from "@/components/ui/badge";
import { costTier } from "@/lib/cost";
import { LIEN_DE_RIFT_VOICE, LIEN_DU_COMPANION } from "@/lib/liens";
import { costTierTexte } from "@/lib/tier-styles";
import { cn } from "@/lib/utils";

/**
 * Un sujet du Tutoriel. Pour en ajouter un, ajouter une entrée à `sujets` (en bas de ce fichier) :
 * la page, l'étiquette « En test » et la mise en page sont déjà prises en charge.
 */
export interface Sujet {
  id: string;
  titre: string;
  /** Affiche l'étiquette « En test » : utilisable, mais pas encore éprouvé en vrai. */
  enTest?: boolean;
  corps: ReactNode;
}

/** Les trois blocs d'un sujet : à quoi ça sert, pourquoi, comment ça marche. */
export function TroisBlocs({ aQuoiCaSert, pourquoi, comment }: { aQuoiCaSert: ReactNode; pourquoi: ReactNode; comment: ReactNode }) {
  const blocs = [
    ["À quoi ça sert", aQuoiCaSert],
    ["Pourquoi", pourquoi],
    ["Comment ça marche", comment],
  ] as const;
  return (
    <div className="flex flex-col gap-4">
      {blocs.map(([titre, texte]) => (
        <div key={titre}>
          <h3 className="font-semibold">{titre}</h3>
          <div className="mt-1 max-w-prose text-zinc-300">{texte}</div>
        </div>
      ))}
    </div>
  );
}

/** Un sujet replié : le titre reste visible, le détail s'ouvre au clic. */
export function SujetDuTutoriel({ sujet }: { sujet: Sujet }) {
  const titreId = `tutoriel-${sujet.id}`;
  return (
    <section aria-labelledby={titreId} id={sujet.id}>
      <details className="group rounded-xl bg-plan open:pb-5">
        <summary className="flex min-h-16 cursor-pointer list-none items-center gap-3 px-5 [&::-webkit-details-marker]:hidden">
          <h2 id={titreId} className="titre flex-1 text-3xl">
            {sujet.titre}
          </h2>
          {sujet.enTest && <Badge variant="secondary">En test</Badge>}
          <ChevronDownIcon aria-hidden className="size-5 text-doux transition-transform group-open:rotate-180" />
        </summary>
        <div className="px-5">{sujet.corps}</div>
      </details>
    </section>
  );
}

const roles: [string, string][] = [
  ["Joueur", "Une personne qui joue les customs, identifiée par son compte Riot. Elle peut lier son compte Discord pour retrouver ses stats."],
  ["Capitaine", "Le joueur qui mène une Équipe dans la Draft et dans la Draft de champions, avec son Lien capitaine."],
  ["Organisateur", "Celui qui ouvre la Soirée, crée la Série et la pilote jusqu'au bout."],
  ["Administrateur", "Un Utilisateur qui corrige les games, fixe les costs et les peaks, et gère les clips."],
  ["Spectateur", "Un membre du serveur Discord qui regarde sans jouer : il fait des pronostics et vote pour LA GROSSE MERDE."],
];

/** Le barème de l'API (ReglesDuCost.CostDuRang) : ce que vaut un rang SoloQ ou un peak, de la division IV à la I. */
const COST_DE_DEPART: [rangs: string, bas: number, haut?: number][] = [
  ["Non classé, Iron", 1],
  ["Bronze", 1.1, 1.4],
  ["Silver", 1.5, 1.8],
  ["Gold", 2, 2.3],
  ["Platinum", 2.5, 2.8],
  ["Emerald", 3, 3.3],
  ["Diamond", 3.6, 4.2],
  ["Master", 4.8],
  ["Grandmaster", 5.5],
  ["Challenger", 6],
];

/** Ce que vaut au plus la énième game notée, hors bonus de série (ReglesDuCost.Amplitude). */
const GAIN_MAXIMAL: [game: string, points: string][] = [
  ["1re game", "0,40"],
  ["5e game", "0,18"],
  ["10e game", "0,09"],
  ["20e game et après", "0,05"],
];

const nombre = (n: number) => String(n).replace(".", ",");

/** Les sujets, dans l'ordre d'affichage. */
export const sujets: Sujet[] = [
  {
    id: "qui-est-quoi",
    titre: "Qui est quoi",
    corps: (
      <dl className="grid gap-x-10 gap-y-4 sm:grid-cols-2">
        {roles.map(([role, definition]) => (
          <div key={role}>
            <dt className="font-semibold">{role}</dt>
            <dd className="text-zinc-300">{definition}</dd>
          </div>
        ))}
      </dl>
    ),
  },
  {
    id: "cost",
    titre: "Comment est calculé le cost ?",
    corps: (
      <div className="flex max-w-prose flex-col gap-4 text-zinc-300">
        <p>Le cost va de 1 (D) à 6 (SS). Il part de ton rang SoloQ et de ton peak, puis chaque custom notée le fait bouger tout de suite : à la hausse si tu joues mieux que ce qu'on attend de ton cost, à la baisse sinon.</p>
        <div>
          <h3 className="font-semibold text-foreground">Ton cost de départ</h3>
          <p className="mt-1">Chaque rang a une valeur et un tier de cost. Plus ta division est haute, plus la valeur monte :</p>
          <dl className="mt-2 flex max-w-xs flex-col gap-1">
            {COST_DE_DEPART.map(([rangs, bas, haut]) => (
              <div key={rangs} className="flex justify-between gap-4">
                <dt>{rangs}</dt>
                <dd className="flex gap-3 font-semibold text-foreground">
                  {haut ? `${nombre(bas)} à ${nombre(haut)}` : nombre(bas)}
                  <span className={cn("w-6 text-right", costTierTexte[costTier(bas)])}>{costTier(bas)}</span>
                </dd>
              </div>
            ))}
          </dl>
          <p className="mt-2">Ton peak peut le relever, jamais le baisser :</p>
          <ul className="mt-1 flex list-disc flex-col gap-1 pl-5">
            <li>Peak de cette saison ou de la précédente : 70 % de ton rang actuel et 30 % de ton peak.</li>
            <li>Peak plus ancien, ou pas de peak : ton rang actuel seul.</li>
            <li>Non classé avec un peak, même ancien : la valeur du peak moins 0,5, sans descendre sous 1.</li>
            <li>Non classé sans peak : 1.</li>
          </ul>
          <p className="mt-2">Ton rang est figé à ta première game notée. Il n'y a pas de remise à zéro : le cost continue d'un mois à l'autre. Un administrateur peut aussi le fixer à la main ; les games du mois s'y ajoutent.</p>
        </div>
        <div>
          <h3 className="font-semibold text-foreground">Ce qui le fait bouger</h3>
          <ul className="mt-1 flex list-disc flex-col gap-1 pl-5">
            <li>Ta note, sur 100 : 70 % du gain. On la compare à la note attendue pour ton cost : 50 à 3 de cost, et 5 de plus par point de cost (60 à 5, 40 à 1).</li>
            <li>Le résultat : 30 % du gain. Une victoire ajoute, une défaite retire.</li>
          </ul>
          <p className="mt-2">Bien jouer compte donc plus que gagner : une victoire avec une très mauvaise note peut te faire perdre des points, et une défaite avec une très bonne note t'en faire gagner. La note regarde entre autres le KDA, les CS, les dégâts, l'or et la vision, selon ton rôle.</p>
          <p className="mt-2">Une game sans les stats du Companion n'a pas de note : elle ne change rien et ne compte pas.</p>
        </div>
        <div>
          <h3 className="font-semibold text-foreground">De moins en moins fort avec les games</h3>
          <p className="mt-1">Tes premières games te placent vite, puis le cost se stabilise. Voici ce qu'une game peut te faire gagner ou perdre au plus, selon le nombre de games notées que tu as jouées :</p>
          <dl className="mt-2 flex max-w-xs flex-col gap-1">
            {GAIN_MAXIMAL.map(([game, points]) => (
              <div key={game} className="flex justify-between gap-4">
                <dt>{game}</dt>
                <dd className="font-semibold text-foreground">{points} point</dd>
              </div>
            ))}
          </dl>
        </div>
        <div>
          <h3 className="font-semibold text-foreground">Le placement : tes 5 premières games notées</h3>
          <p className="mt-1">L'étiquette « Placement » dit que ton cost est provisoire. Tant qu'elle est là, tu peux encore changer ton peak et ton cost suit. Après la cinquième, il est figé.</p>
        </div>
        <div>
          <h3 className="font-semibold text-foreground">Les victoires ou défaites d'affilée</h3>
          <p className="mt-1">À la 3e victoire ou défaite d'affilée, les points sont multipliés par 1,25. À partir de la 4e, par 1,5, et ça ne monte pas plus haut.</p>
          <p className="mt-2">Le bonus ne joue que dans le sens de la série : il augmente les points gagnés pendant une série de victoires, et les points perdus pendant une série de défaites. La série continue d'une soirée à l'autre et s'arrête au premier résultat inverse. Une game sans note ne compte pas dedans.</p>
        </div>
        <div>
          <h3 className="font-semibold text-foreground">Où le voir</h3>
          <p className="mt-1">Ta fiche montre ton cost et ce qu'il te manque pour le tier suivant. Chaque game notée montre les points gagnés ou perdus. Déplie-la pour le détail : ta note, la note attendue et le bonus. Une game qui te fait changer de tier l'affiche aussi, par exemple « ▲ A → S ».</p>
        </div>
        <div>
          <h3 className="font-semibold text-foreground">Un exemple</h3>
          <p className="mt-1">Tu es Gold IV (2) avec un peak Diamond IV cette saison (3,6) : 70 % de 2 + 30 % de 3,6 = 2,48.</p>
          <p className="mt-2">Première game, victoire avec 70 de note, pour 47,4 attendus : 0,40 × (0,7 × 22,6 / 50 + 0,3) = +0,25. Tu passes à 2,73.</p>
          <p className="mt-2">La même game, au même cost, après 20 games notées : +0,03. Si c'est ta 4e victoire d'affilée : +0,05.</p>
        </div>
      </div>
    ),
  },
  {
    id: "lancer-une-game",
    titre: "Lancer une game",
    corps: (
      <TroisBlocs
        aQuoiCaSert="Passer des équipes formées à une game en cours : les Capitaines draftent les champions, puis la game démarre toute seule."
        pourquoi="Les Capitaines mènent leur Équipe sans passer par l'organisateur, et personne n'a de bouton à presser pour lancer la partie."
        comment="L'organisateur forme les équipes et désigne un Capitaine par Équipe dans le Picker (étape « Capitaines »). Avant chaque draft, il y a les rôles puis le side. Les rôles sont pré-remplis (Autorole, sinon rôle principal) : l'organisateur depuis l'Espace organisateur, ou chaque Capitaine pour son Équipe depuis son lien, les corrige jusqu'à avoir les cinq rôles, un par joueur (en Fearless, ils restent les mêmes après la game 1). Pour la game 1, l'organisateur choisit le side à la création de la Série : A blue, A red ou Pile ou face ; ensuite, le Capitaine de l'Équipe qui a perdu la game précédente choisit son side depuis son Lien capitaine (l'organisateur peut le faire à sa place). Chaque Capitaine reçoit son lien, l'ouvre, puis se déclare « prêt » une fois le side et les rôles réglés : quand les deux le sont, la Draft de champions démarre. Pendant la draft, un Capitaine peut demander un Reset (l'autre doit accepter sous 60 s) ou demander une pause (l'autre doit l'accepter sous 60 s ; une seule par Capitaine, 5 minutes au plus ; reprendre avant demande aussi son accord). Au dernier pick, la game démarre automatiquement. Pour les games 2, 3 et suivantes, les Capitaines reviennent sur le même Lien capitaine (il reste valable toute la Série, garde-le ouvert ou dans tes favoris), règlent le side et les rôles de la game suivante, puis se redéclarent « prêts » : la draft de la game suivante démarre quand les deux le sont. L'Espace organisateur n'a rien à lancer. À la création de la Série (et pour la revanche), l'organisateur choisit le mode de draft : Tournament (la draft de champions ci-dessus) ou Blind pick : pas de draft sur le site, ni ban ni pick ; après les rôles et le side, la game démarre dès que les deux Capitaines sont prêts et chacun choisit son champion dans le client LoL. En Blind pick, Fearless veut seulement dire que les rôles restent les mêmes après la game 1."
      />
    ),
  },
  {
    id: "companion",
    titre: "Companion",
    corps: (
      <TroisBlocs
        aQuoiCaSert="Le Companion est une petite app PC qui lit les stats de fin de game dans le client LoL et les envoie à Shameless. Il ne sert que pour les customs 5v5, et seulement sous Windows 10 ou 11."
        pourquoi="Les stats sont celles du jeu, sans saisie à la main, et les classements restent justes. Un seul joueur équipé par game suffit."
        comment={
          <ol className="flex list-decimal flex-col gap-2 pl-5">
            <li>
              Télécharge le Companion (Windows 10 ou 11 seulement) :{" "}
              <a className="font-medium text-foreground underline" href={LIEN_DU_COMPANION}>
                Télécharger le Companion
              </a>
              , puis lance le fichier Companion.exe. Le même bouton est dans l'Écran de préparation de la Série.
            </li>
            <li>
              Windows peut afficher « Windows a protégé votre ordinateur » avec un éditeur inconnu : le fichier n'est pas signé. Clique sur
              Informations complémentaires, puis sur Exécuter quand même.
            </li>
            <li>
              Clique sur Se connecter avec Discord : c'est à faire une seule fois. Il te relie à ta fiche grâce à ton compte LoL.
            </li>
            <li>
              Ouvre LoL : l'app trouve toute seule la Série où tu joues et affiche Prêt. Lance la game normalement, le rapport part tout seul à
              la fin de la partie. Pour les Séries suivantes, il n'y a rien à refaire.
            </li>
            <li>
              Si l'envoi échoue, l'app propose d'ouvrir un Fichier de Rapport. Donne-le à un Superadministrateur ou Administrateur (l'app affiche
              leurs pseudos) : il l'importe sur le site à ta place.
            </li>
          </ol>
        }
      />
    ),
  },
  {
    id: "rift-voice",
    titre: "Rift Voice",
    enTest: true,
    corps: (
      <>
        <TroisBlocs
          aQuoiCaSert="Rift Voice est un chat vocal de proximité pour les customs : plus un champion est près du tien sur la carte, plus tu entends son joueur, allié ou ennemi. C'est une app à part, seulement sous Windows 10 ou 11."
          pourquoi="Pour rendre les customs plus vivants : les rencontres en jeu deviennent des conversations."
          comment={
            <ol className="flex list-decimal flex-col gap-2 pl-5">
              <li>
                Chaque joueur qui veut parler le télécharge :{" "}
                <a className="font-medium text-foreground underline" href={LIEN_DE_RIFT_VOICE}>
                  Télécharger Rift Voice
                </a>
                . Il n'y a rien à installer et pas de compte à créer : l'app te reconnaît à ton compte LoL.
              </li>
              <li>Choisis ton micro, puis comment tu parles : en gardant une touche appuyée (V par défaut) ou dès que tu parles.</li>
              <li>Rejoins la custom : l'app montre qui a Rift Voice dans le lobby, se connecte au chargement de la game et se coupe à la fin.</li>
              <li>
                Dans la game, tu entends à plein volume de près, puis de moins en moins, et plus rien au-delà de la portée de vision d'un champion.
                Coupez votre vocal Discord, sinon vous vous entendez partout.
              </li>
              <li>Si l'app ne trouve pas ta position, ouvre ses réglages, clique sur Recalibrate et place le cadre sur ta minimap.</li>
            </ol>
          }
        />
        <p className="mt-4 max-w-prose text-zinc-300">À savoir : un ennemi caché tout près, dans un buisson ou le brouillard, s'entend aussi. La position est lue sur la minimap, elle peut se tromper quand plusieurs champions se superposent. Les voix passent en direct entre les joueurs, qui peuvent donc voir ton adresse IP.</p>
      </>
    ),
  },
];
