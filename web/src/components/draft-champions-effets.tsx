import { BanIcon, SwordsIcon } from "lucide-react";
import { useEffect, useRef, useState } from "react";
import type { TourDeLaDraft } from "@/lib/draft-champions";
import { splashUrl } from "@/lib/images-de-champion";
import { cn } from "@/lib/utils";

/** Le fond suit le champion visé ou choisi : le nouveau balaie l'ancien, en biais. */
export function Fond({ champion, side }: { champion: string | null; side: string }) {
  const [pile, setPile] = useState<string[]>([]);
  if (champion && pile[0] !== champion) setPile([champion, ...pile.filter((c) => c !== champion)].slice(0, 2));
  return <div aria-hidden className={cn("draft-fond", side)}>{[...pile].reverse().map((c) => <img key={c} src={splashUrl(c)} alt="" />)}</div>;
}

/** Le changement de phase : deux lames se croisent et annoncent la suite. */
export function Phase({ action }: { action: string }) {
  const [vue, setVue] = useState({ action, n: 0 });
  if (vue.action !== action) setVue({ action, n: vue.n + 1 });
  if (!vue.n) return null;
  const Icone = action === "ban" ? BanIcon : SwordsIcon;
  return (
    <div key={vue.n} aria-hidden className="draft-phase">
      <i /><i />
      <span className="titre"><Icone strokeWidth={2.5} />{action === "ban" ? "Phase de bans" : "Phase de picks"}</span>
    </div>
  );
}

/** Le champion qui vient d'être banni ou choisi, en grand pendant deux secondes. */
export function Revelation({ tour, nom, par }: { tour: TourDeLaDraft; nom: string; par: string }) {
  const ban = tour.action === "ban";
  return (
    <div key={tour.numero} aria-hidden className={cn("revelation", ban && "ban", tour.side)}>
      <div className="bande">
        <img src={splashUrl(tour.championId!)} alt="" />
      </div>
      <div className="mots">
        <small>
          {ban ? "Banni par" : "Choisi par"} {par}
        </small>
        <b>{nom}</b>
      </div>
      <span className={ban ? "entaille" : "onde"} />
    </div>
  );
}

interface Grain {
  x: number;
  y: number;
  vx: number;
  vy: number;
  vie: number;
  perte: number;
  rayon: number;
  teinte: string;
}

const OR = "#f2c14e";

/** Des braises montent derrière la draft, et une gerbe part de la case de chaque champion verrouillé. */
export function Particules({ tour }: { tour: TourDeLaDraft | null }) {
  const toile = useRef<HTMLCanvasElement>(null);
  const grains = useRef<Grain[]>([]);

  useEffect(() => {
    if (!window.matchMedia || window.matchMedia("(prefers-reduced-motion: reduce)").matches) return;
    const canvas = toile.current!;
    const ctx = canvas.getContext("2d");
    if (!ctx) return;
    const tailler = () => {
      canvas.width = window.innerWidth;
      canvas.height = window.innerHeight;
    };
    tailler();
    window.addEventListener("resize", tailler);
    let image = 0;
    const dessiner = () => {
      ctx.clearRect(0, 0, canvas.width, canvas.height);
      if (grains.current.length < 40 && Math.random() < 0.3)
        grains.current.push({ x: Math.random() * canvas.width, y: canvas.height + 5, vx: (Math.random() - 0.5) * 0.4, vy: -0.4 - Math.random() * 0.9, vie: 0.8, perte: 0.0016, rayon: 0.6 + Math.random() * 1.5, teinte: OR });
      ctx.globalCompositeOperation = "lighter";
      grains.current = grains.current.filter((g) => (g.vie -= g.perte) > 0);
      for (const g of grains.current) {
        g.x += g.vx;
        g.y += g.vy;
        g.vx *= 0.975;
        g.vy = g.vy * 0.975 - 0.004;
        ctx.globalAlpha = Math.min(1, g.vie);
        ctx.fillStyle = g.teinte;
        ctx.beginPath();
        ctx.arc(g.x, g.y, g.rayon, 0, 7);
        ctx.fill();
      }
      image = requestAnimationFrame(dessiner);
    };
    dessiner();
    return () => {
      cancelAnimationFrame(image);
      window.removeEventListener("resize", tailler);
    };
  }, []);

  const numero = tour?.numero;
  const teinte = tour?.action === "pick" && tour.side === "blue" ? "#4c9aff" : "#ff5a4f";
  useEffect(() => {
    const place = numero && document.querySelector(`.draft [data-tour="${numero}"]`)?.getBoundingClientRect();
    if (!place || !window.matchMedia || window.matchMedia("(prefers-reduced-motion: reduce)").matches) return;
    for (let i = 0; i < 90; i++) {
      const angle = Math.random() * Math.PI * 2;
      const force = 1 + Math.random() * 8;
      grains.current.push({ x: place.x + place.width / 2, y: place.y + place.height / 2, vx: Math.cos(angle) * force, vy: Math.sin(angle) * force - 1, vie: 1, perte: 0.012 + Math.random() * 0.02, rayon: 0.8 + Math.random() * 2.4, teinte });
    }
  }, [numero, teinte]);

  return <canvas ref={toile} aria-hidden className="particules" />;
}
