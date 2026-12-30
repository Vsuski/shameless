# 0031 — Une note façon DPM : des points par stat, cinq catégories et leurs lettres

Statut : acceptée — 2026-12-30 (remplace l'ADR 0011, sauf son addendum Impact : le face-à-face à six axes reste)

## Contexte
La note de l'ADR 0011 était une moyenne pondérée de dix critères et de la victoire : juste en moyenne, mais
impossible à expliquer ligne par ligne comme le fait dpm.lol (« 73,65 » : tant de points pour les kills, tant de
moins pour les morts, une lettre par onglet). Les joueurs veulent ce détail, et un écart avec le joueur d'en face.
La formule de dpm.lol n'est pas publique : on l'imite. Le cost (`ReglesDuCost.NoteNeutre` = 50) suppose qu'une
game moyenne vaut 50.

## Décision
- **Total** : la note est la somme des points de ses stats, arrondie à l'entier (`NoteDePerformance.Note`, celle
  du cost et des classements). Un rôle complet a **110 points à gagner et 10 à perdre** (les morts) : la somme va de −10 à 110,
  plus les bonus, et la note est bornée de 0 à 100.
- **Points d'une stat** : chaque stat a, par rôle, ses points et une échelle Faible / Moyen / Excellent ; elle
  rapporte 0 à Faible, la moitié à Moyen, tout à Excellent, linéaire entre deux (comme l'ADR 0011). Les morts
  retirent 10 points au pire, 5 à Moyen, rien à Excellent. À Moyen partout : 55 − 5 = **50**.
- **Bonus** : premier sang et monstres épiques volés valent 3 points par unité (deux au plus), hors échelle.
- **Stat absente** : omise, jamais lue comme 0. Les points des stats mesurées sont remis à l'échelle pour totaliser
  100 + les points que peuvent retirer les morts mesurées : une game moyenne vaut toujours 50, et une ligne affichée
  dit exactement ce qu'elle rapporte. Sans aucune stat à échelle mesurée, pas de note (le premier sang seul ne suffit pas).
- **Catégories** (une stat dans une seule) et barème du Top, Mid et ADC ; la jungle et le support diffèrent :

  | Catégorie | Stats (points Top/Mid/ADC · Jungle · Support) |
  |---|---|
  | Global | kills 8·7·3, morts −10, assists 5·6·10, CS/min 7·5·—, or/min 8·7·5, dégâts/min 8·5·5, vision/min 4·5·12, premier sang (bonus) |
  | Vs adversaire | écart d'XP 6·5·6, d'or 6·5·5, de vision 3·3·7, de CS 5·2·2 |
  | Objectifs | dragons 4·8·4, barons 3·6·3, hérauts 2·4·2, larves 2·4·2 (ceux de l'Équipe), dégâts aux objectifs/min 4·8·4, vols (bonus) |
  | Équipe | KP 8·8·10, part des dégâts subis 4·3·4, part des dégâts infligés 8·4·6 |
  | Rôle (15 ; support 20) | Top : tourelles, dégâts subis/min, niveau · Jungle : dragons et barons achevés, monstres/min · Mid et ADC : tourelles, niveau, plus grande série · Support : balises posées et détruites/min, balises de contrôle, soins + boucliers/min, contrôle/min |

  La jungle pèse les objectifs deux fois plus (30 points au lieu de 15, demande explicite). Rôle inconnu : barème du
  mid sans catégorie Rôle.
- **Lettre d'une catégorie** : sa place entre le pire et le meilleur possibles sur ses lignes mesurées
  (S+ ≥ 90 %, S ≥ 80, A ≥ 70, B ≥ 55, C ≥ 40, sinon D).
- **Adversaire direct** : le seul joueur de l'autre Équipe au même rôle (le rôle de la note : position de la partie,
  sinon rôle déclaré, sinon Autorole (rôle de la composition de la Série), sinon rôle principal). Sans adversaire unique, pas de catégorie Vs adversaire. Les écarts
  vont de −Excellent à +Excellent (XP ±2 500, or ±3 000, vision ±25, CS ±60), symétriques autour de 0 : la moitié des
  points à égalité.
- **Échelles** : celles déjà calées sur dpm.lol (CS, or, dégâts, vision et dégâts aux objectifs par minute, KP, part
  des dégâts) reprennent `ReferencesDeNote` ; soins et contrôle `ReferencesDImpact`. Les autres sont des ordres de
  grandeur choisis à la main, **à calibrer**. Tout vit dans `api/Shameless.Application/Stats/BaremesDuScore.cs`.
- **La victoire n'entre plus dans la note** : le cost la compte déjà par son winrate (l'ADR 0011 la comptait deux fois).
- **API** : `NoteDePerformance` (là où la note apparaissait : page de la game, historique, fiche) porte `note`,
  `role`, `sourceDuRole`, `categories` (`ScoreDeCategorie` : `categorie`, `points`, `lettre`, `lignes` de
  `LigneDuScore` : `stat`, `valeur`, `points`), `adversaire` (`AdversaireDirect` : `playerId`, `championId`) et
  `noteOrigine`. Les sous-scores du bloc `impact` disparaissent : ce sont les catégories ; `impact` ne garde que le
  face-à-face.
- Rien n'est stocké : la note se calcule à la lecture, une correction d'admin s'applique comme avant
  (`ValeursEffectives`), et la note d'origine recalcule toute la game sur les stats brutes (une correction change
  aussi les écarts de l'adversaire).

## Conséquences
- Les notes passées changent (recalculées à la lecture) ; un cost de mois clos reste figé dans `PlayerMonthlyCost`.
- Un jeu de games type (tests unitaires) donne une moyenne de 53,8 : proche de 50, mais les échelles à la main
  peuvent faire dériver le cost tant qu'elles ne sont pas calibrées sur de vraies games.
- **Pas encore mesuré** : CS à 10 minutes, plaques et kills en solo (absents du JSON de fin de game ; la chronologie
  donne le CS dans le temps, mais la liste des notes est lue sans elle, et une note doit être la même partout) ;
  l'écart de CS est celui de fin de game, pas l'écart maximal de dpm.lol. L'XP (`champExperience`) manque souvent
  dans les rapports du client : son écart est alors omis.
- L'outil `tools/note-calage` cale encore les poids de l'ADR 0011 ; il faudra l'adapter aux barèmes pour calibrer.

Alternatives écartées : garder la moyenne pondérée et dériver des points après coup (des lignes qui ne s'additionnent
pas au total) ; compter une stat absente comme 0 (une game sans durée perdrait la moitié de ses points) ; ne pas
remettre à l'échelle (le cost dériverait vers le bas pour toutes les games partielles).
