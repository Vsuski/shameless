# 0035 — Cost game par game

Statut : acceptée — 2026-12-30. Remplace le calcul des ADR 0012 et 0034 ; le barème des rangs de l'ADR 0012 reste.

## Contexte
Le cost se recalculait par mois : rien ne bougeait avant cinq games dans le mois, puis la cinquième portait d'un coup
l'effet des quatre premières. Un joueur ne pouvait pas relier une game à ce qu'elle lui avait rapporté.

## Décision
**Chaque Game notée**, dans l'ordre de lancement, donne un gain :

    gain = K × [0,7 × clamp((note − seuil) / 50, −1, 1) + 0,3 si victoire, − 0,3 si défaite]
    K = 0,05 + 0,35 × e^(−(n − 1) / 4)      n : Games notées du Joueur, celle-ci comprise
    seuil = 50 + 5 × (cost avant la Game − 3)

- Le cost est borné de 1 à 6 et stocké et affiché au centième ; le tier est celui du cost arrondi au dixième, puis à l'unité : il commence à x,45. Un gain
  s'affiche au centième : au dixième, la plupart des games d'un joueur stable afficheraient 0.
- Une Game sans note ne change rien et ne compte pas dans n.
- **Bonus d'affilée** : à la troisième victoire (ou défaite) d'affilée, parmi les Games notées, le gain est multiplié par
  1,25, puis par 1,5 à partir de la quatrième. Seulement si le gain va dans le sens de la suite : positif pour des
  victoires, négatif pour des défaites. Elle continue d'une Soirée et d'un mois à l'autre, et s'arrête au premier résultat
  inverse. Les bornes et l'arrondi s'appliquent après.

**Départ** : 70 % rang et 30 % Peak pour un Peak de la saison courante ou précédente, sans jamais baisser ; un Peak plus
ancien ne compte pas pour un joueur classé. Non classé : Peak − 0,5, minimum 1 ; sans Peak, 1. Le rang est figé à la
première Game notée. Le Peak compte jusqu'à la fin du placement (cinq Games notées), et le changer rejoue les Games ;
ensuite il reste modifiable pour l'affichage, sans effet sur le cost. Sans plus aucune Game notée, tout se libère.

**Autres bases**
- Cost fixé par un admin : la base à partir de son mois. Les Games du mois, même déjà jouées, s'y ajoutent. n et la suite
  de résultats continuent.
- Mois repris de l'ancienne application, sans Game notée en base : on repart de son cost final.

**Ce qui est enregistré** : `gains_de_cost` (une ligne par Joueur et Game notée : note, cost avant et après, gain sans
bonus, suite, multiplicateur), `player_monthly_costs` (un résumé par mois) et `players.current_cost`. Les trois s'écrivent
dans une transaction qui verrouille le Joueur.

**Corriger ou supprimer une Game** rejoue le Joueur. Les notes sont relues à partir de cette Game ; celles d'avant gardent la
note enregistrée. Un changement du barème de la note ne modifie donc pas les gains passés.

**Games déjà enregistrées** : la migration marque tous les Joueurs (`players.cost_a_rejouer`), retirés compris. Au démarrage
de l'API, `RejeuDesCosts` rejoue chacun avec le même code C#, dans une transaction qui retire la marque : c'est fait une
fois, et une reprise ne refait que ce qui manque. Si l'API démarre avant la fin de la migration, elle réessaie toutes les 30
secondes. Le bot n'annonce rien. Le rang de départ n'était pas gardé : il est retrouvé depuis le cost de départ enregistré
(`ReglesDuCost.RangDuCostEnregistre`), sinon ce cost sert tel quel, sinon le rang actuel.

**Revenir en arrière** : la migration copie les anciens costs dans `sauvegarde_costs_mensuels` (mois vide : le cost actuel).
Son `Down` les remet. `players.placement_ancienne_regle` n'est plus lue mais reste, pour qu'une version d'avant démarre
encore.

Les constantes sont dans `ReglesDuCost`, le calcul dans `ParcoursDuCost.Rejouer`, pur.

## Conséquences
- Un joueur stable bouge d'au plus 0,05 point par game, 0,075 avec le bonus : changer de tier demande de la régularité. Une
  vraie progression après vingt games met du temps à se voir ; un admin peut fixer le cost.
- On peut perdre des points sur une victoire et en gagner sur une défaite.
- Plus le cost est haut, plus la note attendue l'est : le cost tend vers le niveau de jeu au lieu de monter sans fin.
