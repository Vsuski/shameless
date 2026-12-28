import { useNavigate } from "@tanstack/react-router";
import { UploadIcon } from "lucide-react";
import { useRef, useState } from "react";
import { fetchClient } from "@/api/client";
import { ErrorAlert } from "@/components/query-state";
import { useRelireLesClips } from "@/components/rattachement-de-clip";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { useConnecte } from "@/lib/session";

type Envoi = { fait: number; total: number; echecs: { nom: string; erreur: unknown }[] };

const envoyer = (video: File) => {
  const corps = new FormData();
  corps.append("fichier", video);
  corps.append("filmeLe", new Date(video.lastModified).toISOString());
  // Le contrat décrit un fichier comme du texte : le formulaire part tel quel.
  return fetchClient.POST("/clips", { body: corps as never, bodySerializer: (body) => body as unknown as FormData });
};

/** Importe des vidéos de l'appareil, l'une après l'autre, puis mène au fil des clips où choisir leur game si besoin. */
export function ImporterDesClips() {
  const connecte = useConnecte();
  const navigate = useNavigate();
  const relire = useRelireLesClips();
  const champ = useRef<HTMLInputElement>(null);
  const [envoi, setEnvoi] = useState<Envoi | null>(null);
  if (!connecte) return null;

  const importer = async (videos: File[]) => {
    if (videos.length === 0) return;
    const echecs: Envoi["echecs"] = [];
    for (const [fait, video] of videos.entries()) {
      setEnvoi({ fait, total: videos.length, echecs: [...echecs] });
      try {
        const { error } = await envoyer(video);
        if (error) echecs.push({ nom: video.name, erreur: error });
      } catch (erreur) {
        echecs.push({ nom: video.name, erreur });
      }
    }
    await relire();
    if (echecs.length > 0) return setEnvoi({ fait: videos.length, total: videos.length, echecs });
    setEnvoi(null);
    await navigate({ to: "/clips", search: { vue: "soiree" } });
  };

  const enCours = envoi !== null && envoi.fait < envoi.total;
  return (
    <>
      <Button variant="outline" onClick={() => champ.current?.click()}>
        <UploadIcon />
        Importer
      </Button>
      <input
        ref={champ}
        type="file"
        multiple
        accept="video/mp4,video/webm,video/quicktime"
        aria-label="Vidéos à importer"
        className="hidden"
        onChange={(e) => {
          const videos = [...(e.target.files ?? [])];
          e.target.value = ""; // le même fichier peut être rechoisi après un échec
          void importer(videos);
        }}
      />
      {envoi && (
        <Dialog open onOpenChange={(ouvert) => !ouvert && !enCours && setEnvoi(null)}>
          <DialogContent>
            <DialogHeader>
              <DialogTitle>
                {enCours ? `Envoi du clip ${envoi.fait + 1} sur ${envoi.total}…` : `${envoi.echecs.length} clip${envoi.echecs.length > 1 ? "s" : ""} non importé${envoi.echecs.length > 1 ? "s" : ""}`}
              </DialogTitle>
              <DialogDescription>
                {enCours ? "Garde cette page ouverte jusqu'à la fin." : "Les autres clips choisis sont bien enregistrés."}
              </DialogDescription>
            </DialogHeader>
            {envoi.echecs.map(({ nom, erreur }, i) => (
              <div key={i}>
                <p className="mb-1 truncate text-sm">{nom}</p>
                <ErrorAlert error={erreur} />
              </div>
            ))}
          </DialogContent>
        </Dialog>
      )}
    </>
  );
}
