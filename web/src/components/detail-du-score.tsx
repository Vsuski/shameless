import type { ReactNode } from "react";
import type { Schemas } from "@/api/client";
import { AnneauDeNote } from "@/components/icones-de-jeu/anneau-de-note";
import { IconeChampion } from "@/components/icones-de-jeu/icones-catalogue";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
  DialogTrigger,
} from "@/components/ui/dialog";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { nombreLabel, partLabel, posteLabel } from "@/lib/game";
import { cn } from "@/lib/utils";

type Note = Schemas["NoteDePerformance"];
type Categorie = Schemas["CategorieDuScore"];
type Stat = Schemas["StatDuScore"];

const ORDRE: Categorie[] = [
  "Global",
  "VsAdversaire",
  "Objectifs",
  "Equipe",
  "Role",
];

const NOMS: Record<Exclude<Categorie, "Role">, string> = {
  Global: "Global",
  VsAdversaire: "Vs adversaire",
  Objectifs: "Objectifs",
  Equipe: "Équipe",
};

/** Le nom d'une catégorie ; celle du rôle prend le nom du rôle joué. */
export const nomDeCategorie = (categorie: Categorie, role: Note["role"]) =>
  categorie === "Role" ? (posteLabel(role) ?? "Rôle") : NOMS[categorie];

type Format = "decimal1" | "entier" | "part" | "oui-non" | "ecart";

const STATS: Record<Stat, { nom: string; format: Format }> = {
  Kills: { nom: "Kills", format: "entier" },
  Morts: { nom: "Morts", format: "entier" },
  Assists: { nom: "Assists", format: "entier" },
  CsParMinute: { nom: "CS par minute", format: "decimal1" },
  OrParMinute: { nom: "Or par minute", format: "entier" },
  DegatsParMinute: { nom: "Dégâts par minute", format: "entier" },
  VisionParMinute: { nom: "Vision par minute", format: "decimal1" },
  PremierSang: { nom: "Premier sang", format: "oui-non" },
  EcartDXp: { nom: "Écart d'XP", format: "ecart" },
  EcartDOr: { nom: "Écart d'or", format: "ecart" },
  EcartDeVision: { nom: "Écart de vision", format: "ecart" },
  EcartDeCs: { nom: "Écart de CS", format: "ecart" },
  Dragons: { nom: "Dragons", format: "entier" },
  Barons: { nom: "Barons", format: "entier" },
  Herauts: { nom: "Hérauts", format: "entier" },
  Larves: { nom: "Larves", format: "entier" },
  DegatsAuxObjectifsParMinute: {
    nom: "Dégâts aux objectifs par minute",
    format: "entier",
  },
  ObjectifsVoles: { nom: "Objectifs volés", format: "entier" },
  ParticipationAuxKills: { nom: "Participation aux kills", format: "part" },
  PartDesDegatsSubis: {
    nom: "Part des dégâts subis de l'équipe",
    format: "part",
  },
  PartDesDegatsInfliges: { nom: "Part des dégâts de l'équipe", format: "part" },
  Tourelles: { nom: "Tourelles", format: "entier" },
  DegatsSubisParMinute: { nom: "Dégâts subis par minute", format: "entier" },
  Niveau: { nom: "Niveau", format: "entier" },
  PlusGrandeSerie: { nom: "Plus grande série", format: "entier" },
  DragonsTues: { nom: "Dragons achevés", format: "entier" },
  BaronsTues: { nom: "Barons achevés", format: "entier" },
  MonstresParMinute: { nom: "Monstres par minute", format: "decimal1" },
  BalisesPoseesParMinute: {
    nom: "Balises posées par minute",
    format: "decimal1",
  },
  BalisesDetruitesParMinute: {
    nom: "Balises détruites par minute",
    format: "decimal1",
  },
  BalisesDeControle: { nom: "Balises de contrôle", format: "entier" },
  SoinsEtBoucliersParMinute: {
    nom: "Soins et boucliers par minute",
    format: "entier",
  },
  ControleParMinute: { nom: "Contrôle par minute (s)", format: "decimal1" },
};

function valeurLabel(valeur: number, format: Format): string {
  switch (format) {
    case "decimal1":
      return nombreLabel(valeur, 1);
    case "entier":
      return nombreLabel(valeur, 0);
    case "part":
      return partLabel(valeur, 1);
    case "oui-non":
      return valeur >= 0.5 ? "oui" : "non";
    case "ecart":
      return `${valeur > 0 ? "+" : ""}${nombreLabel(valeur, 0)}`;
  }
}

const pointsLabel = (points: number): string =>
  `${points < 0 ? "" : "+"}${nombreLabel(points, 1)}`;

/** Les catégories mesurées de la note, dans l'ordre de dpm.lol. */
export const categoriesDe = (note: Note) =>
  ORDRE.flatMap((c) =>
    (note.categories ?? []).filter((s) => s.categorie === c),
  );

/** Le score catégorie par catégorie, un onglet chacune avec sa lettre : chaque ligne donne la stat, sa valeur et ses points. */
export function DetailDuScore({ note }: { note: Note }) {
  const categories = categoriesDe(note);
  if (categories.length === 0)
    return (
      <p className="text-doux">
        Aucun critère mesuré pour ce joueur dans cette game.
      </p>
    );
  return (
    <Tabs defaultValue={categories[0]!.categorie} className="min-w-0">
      <TabsList className="flex-wrap">
        {categories.map((c) => (
          <TabsTrigger
            key={c.categorie}
            value={c.categorie}
            className="gap-1.5 px-2.5"
          >
            {nomDeCategorie(c.categorie, note.role)}{" "}
            <span className="titre text-lg">{c.lettre}</span>
          </TabsTrigger>
        ))}
      </TabsList>
      {categories.map((c) => (
        <TabsContent key={c.categorie} value={c.categorie}>
          <p className="flex items-center gap-3 py-2">
            <span
              role="img"
              aria-label={`Lettre ${c.lettre}`}
              className="titre text-4xl"
            >
              {c.lettre}
            </span>
            <span>{pointsLabel(c.points)} points</span>
            {c.categorie === "VsAdversaire" && note.adversaire?.championId && (
              <span className="ml-auto flex items-center gap-2 text-sm text-doux">
                contre{" "}
                <IconeChampion
                  championId={note.adversaire.championId}
                  className="size-8 rounded-md"
                />
              </span>
            )}
          </p>
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead className="whitespace-normal">Stat</TableHead>
                <TableHead className="text-right">Valeur</TableHead>
                <TableHead className="text-right">Points</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {c.lignes.map((l) => (
                <TableRow key={l.stat}>
                  <TableCell className="whitespace-normal">
                    {STATS[l.stat].nom}
                  </TableCell>
                  <TableCell className="chiffre text-right">
                    {valeurLabel(l.valeur, STATS[l.stat].format)}
                  </TableCell>
                  <TableCell
                    className={cn(
                      "chiffre text-right font-semibold",
                      l.points > 0 ? "text-vert" : l.points < 0 && "text-rouge",
                    )}
                  >
                    {pointsLabel(l.points)}
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </TabsContent>
      ))}
    </Tabs>
  );
}

/**
 * Une note qui s'ouvre au clic (ou au clavier) sur la fenêtre du score : gros score, champion joué et détail par catégorie.
 * `enPlus` s'ajoute sous le détail (le face-à-face, sur la page de la game).
 */
export function NoteCliquable({
  note,
  prenom,
  championId,
  className,
  enPlus,
  children,
}: {
  note: Note;
  prenom: string;
  championId: string | null | undefined;
  className?: string;
  enPlus?: ReactNode;
  /** Ce qui s'affiche à la place de l'anneau de note. */
  children?: ReactNode;
}) {
  const role = posteLabel(note.role);
  return (
    <Dialog>
      <DialogTrigger className="rounded-full focus-visible:outline-2 focus-visible:outline-ring">
        {children ?? <AnneauDeNote note={note.note} className={className} />}
        <span className="sr-only">Le détail de la note de {prenom}</span>
      </DialogTrigger>
      <DialogContent className="sm:max-w-xl">
        <DialogHeader className="flex-row items-center gap-4">
          <IconeChampion
            championId={championId}
            className="size-16 rounded-lg"
          />
          <div className="min-w-0 flex-1">
            <DialogTitle>Le score de {prenom}</DialogTitle>
            <DialogDescription>
              {role ? `Barème ${role}` : "Barème sans rôle connu"}
            </DialogDescription>
          </div>
          <AnneauDeNote
            note={note.note}
            className="size-18 [&_.titre]:text-3xl"
          />
        </DialogHeader>
        <DetailDuScore note={note} />
        {enPlus}
      </DialogContent>
    </Dialog>
  );
}
