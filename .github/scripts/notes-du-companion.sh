#!/usr/bin/env bash
# Écrit la description de la Release du Companion et, si VIRUSTOTAL_API_KEY est donnée, y met le lien de l'analyse.
# VirusTotal en panne ou sans clé : la description sort sans le lien, la Release n'attend jamais après lui.
#
# Usage : notes-du-companion.sh VERSION EXE [AVANT APRES]   (les deux commits entre lesquels lister les nouveautés)
set -euo pipefail

version=${1:?version}
exe=${2:?exécutable}
avant=${3:-}
apres=${4:-HEAD}
empreinte=$( (sha256sum "$exe" 2>/dev/null || shasum -a 256 "$exe") | cut -d' ' -f1)

envoyer_a_virustotal() {
  local cle="x-apikey: $VIRUSTOTAL_API_KEY" adresse
  # Au-delà de 32 Mo (l'exécutable en fait 48), VirusTotal demande de passer par une adresse d'envoi à usage unique.
  adresse=$(curl -fsS --max-time 30 -H "$cle" https://www.virustotal.com/api/v3/files/upload_url | jq -er .data) || return 1
  curl -fsS --max-time 300 -H "$cle" -F "file=@$exe" "$adresse" >/dev/null
}

analyse=""
if [[ -z ${VIRUSTOTAL_API_KEY:-} ]]; then
  echo "Pas de clé VirusTotal : description sans lien d'analyse." >&2
elif envoyer_a_virustotal; then
  analyse=" · [Analyse VirusTotal](https://www.virustotal.com/gui/file/$empreinte)"
else
  echo "::warning::Envoi à VirusTotal raté : description sans lien d'analyse." >&2
fi

nouveautes=""
if [[ -n $avant ]]; then
  # Les mêmes fichiers que companion-a-change.sh : ce qui change vraiment l'exécutable.
  nouveautes=$(git log --no-merges --format='- %s' "$avant..$apres" -- \
    ':/companion' ':(top,exclude)companion/spike' ':(top,exclude)companion/tests' ':(top,exclude,glob)companion/**/*.md' | sed 's/^- Companion : /- /')
fi

echo "**Companion $version** envoie tout seul tes games custom sur Shameless."
echo
echo "**Installer** : télécharge \`Companion.exe\`, ouvre-le, connecte-toi avec Discord. Laisse-le ouvert pendant que tu joues."
echo
if [[ -n $nouveautes ]]; then
  printf '**Nouveau**\n\n%s\n\n' "$nouveautes"
fi
echo "**Windows affiche « éditeur inconnu »** : c'est normal, l'exécutable n'est pas signé. Clique sur « Informations complémentaires », puis « Exécuter quand même »."
echo
echo "Windows 10/11$analyse · SHA-256 : \`$empreinte\`"
