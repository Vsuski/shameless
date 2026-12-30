# 0034 — Peak dans le cost de départ et placement sur cinq games

Statut : remplacée par l'ADR 0035 — 2026-12-30. Complète l'ADR 0012, dont la règle mensuelle reste valable après le placement.

## Contexte
Un nouveau Joueur partait de son seul Rang SoloQ, figé pour cinq games jouées dans le même mois : un bon joueur peu actif en
SoloQ, ou non classé, restait sous-évalué longtemps, puis ne bougeait que d'un point par mois. Le compteur repartait à
zéro chaque mois : quatre games en mars et quatre en avril ne plaçaient personne.

## Décision
**Cost de départ** d'un Joueur sans historique, hors cost fixé par un admin, au dixième :

| Rang SoloQ | Peak | Cost de départ |
|---|---|---|
| Classé | saison courante ou précédente | 70 % du cost du rang + 30 % du cost du Peak |
| Classé | plus ancien, sans saison ou absent | cost du rang |
| Non classé | n'importe quelle saison | cost du Peak − 0,5, minimum 1 |
| Non classé | absent | 1 |

- Le Peak ne fait jamais baisser le cost. Iron est classé. Le barème des rangs (ADR 0012) sert aussi au Peak.
- Tant qu'aucune Game n'est terminée, changer le Peak met à jour le cost. À la première, il est figé dans la ligne du mois.

**Placement** : cinq Games terminées au total, dont au moins une notée. Le compteur ne repart pas à zéro chaque mois.
Sans note parmi les cinq premières, il dure jusqu'à la première Game notée.

- Cost = base + amplitude × (0,7 × (note moyenne − 50) / 50 + 0,3 × (winrate − 50 %) / 50 %), avec
  amplitude = 2 × min(games, 5) / 5, sur toutes les Games du placement. Il bouge dès la première Game notée.
- À cheval sur plusieurs mois, le calcul repart toujours de la base et de toutes les Games du placement : le résultat est
  le même qu'en un seul mois.
- À la fin, le cost obtenu devient la base. La règle mensuelle (±1, cinq Games dans le mois) prend la suite et ne compte
  que les Games jouées **après** le placement, y compris dans le mois où il finit.
- **Cost fixé par un admin** pendant le placement : il devient la base à partir de ce mois. Les Games des mois d'avant,
  déjà jugées par l'admin, n'entrent plus dans le calcul mais comptent toujours dans les cinq. L'amplitude suit alors le
  nombre de Games jouées depuis ce mois. De même pour un cost repris de l'ancienne application.
- Corriger ou supprimer une Game recalcule depuis son mois, et tout un placement encore en cours. S'il ne reste plus cinq
  Games, le placement reprend.

**Joueurs existants** : un placement déjà fini garde son cost et l'ancienne règle, même si une vieille Game est corrigée
(`players.placement_ancienne_regle`, posé par la migration). Sans cette marque, la prochaine correction recalculerait leur
placement à ±2. Les Joueurs encore en placement sont recalculés au démarrage de l'API (`RecalculDesPlacements`) : la note
se calcule en C#, pas en SQL. Leur base reste celle déjà figée s'ils ont une Game terminée.

**Révision du 2026-12-30** : deux Joueurs de même niveau avaient des costs différents selon que leur placement avait fini avant
ou après la mise à jour. La migration `RecalculDesJoueursPlaces` fait passer une fois tous les Joueurs non retirés à la nouvelle
règle : cost de départ relu sur le rang actuel et le Peak, puis toutes leurs Games rejouées. Un cost fixé par un admin reste la
base. L'ancienne règle ne concerne plus que les Joueurs retirés avant cette date, s'ils reviennent.

**Variation par Game** : la fiche donne, pour chaque Game, le cost juste après moins le cost juste avant (`variationDuCost`).
Elle est calculée à la lecture par le même code (`ParcoursDuCost`). Elle vaut 0 pour les quatre premières Games d'un mois
après le placement, et null pour un mois sans cost calculé (ancienne application).

Alternatives écartées :
- Chaîner le placement d'un mois à l'autre depuis le cost final du mois précédent : les Games compteraient deux fois.
- Compter les Games du placement dans le seuil du mois où il finit : le cost sauterait à la sixième.

## Conséquences
- Un placement peut déplacer un Joueur de deux points, donc de deux tiers. Les seuils des tiers ne changent pas.
- La cinquième Game d'un mois porte d'un coup l'effet des quatre premières : sa variation affichée peut être grande.
- Le Peak est déclaré sans vérification : il peut relever un cost de départ. Un admin peut le corriger ou fixer le cost.
- Un placement en cours suit le barème de note du moment, même pour ses Games des mois passés.
