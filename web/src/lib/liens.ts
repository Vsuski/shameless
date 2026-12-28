/**
 * Les URL du front que l'organisateur envoie (ADR 0010) : un Lien capitaine ouvre la page capitaine
 * de la Draft de champions, le Lien spectateur sa page spectateur. Le secret vient de l'API.
 */
export function lienCapitaineUrl(lien: string, origin: string = window.location.origin): string {
  return `${origin}/draft/capitaine/${encodeURIComponent(lien)}`;
}

/** La page est ouverte par un lien d'accès (capitaine ou spectateur) : pas de session, pas de menu de connexion. */
export function pageParLien(pathname: string): boolean {
  return /^\/draft\/(capitaine|spectateur)\/[^/]+$/.test(pathname);
}

export function lienSpectateurUrl(lien: string, origin: string = window.location.origin): string {
  return `${origin}/draft/spectateur/${encodeURIComponent(lien)}`;
}

/** La page d'une game de test publique. */
export function lienDePartageUrl(lien: string, origin: string = window.location.origin): string {
  return `${origin}/partage/${encodeURIComponent(lien)}`;
}

/** La page publique d'une vraie game, ou de toute une Série. */
export function lienPublicUrl(quoi: "game" | "serie", lien: string, origin: string = window.location.origin): string {
  return `${origin}/partage/${quoi}/${encodeURIComponent(lien)}`;
}

/** Le Companion pour Windows : toujours la dernière version publiée. */
export const LIEN_DU_COMPANION = "https://github.com/thomas-bsn/shameless/releases/latest/download/Companion.exe";

/** Rift Voice, le chat vocal de proximité (repo séparé) : toujours la dernière version publiée. */
export const LIEN_DE_RIFT_VOICE = "https://github.com/thomas-bsn/riftvoice/releases/latest/download/RiftVoice.exe";
