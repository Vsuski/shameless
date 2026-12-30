# 0030 — Rôles et side choisis avant la draft

Statut : acceptée — 2026-12-30 (révise le side automatique : pile ou face à la game 1, puis alternance)

## Contexte
Le side de chaque game était tiré à pile ou face pour la première, puis alterné. Les rôles n'étaient connus que par
l'Autorole (cachés pendant la Draft de champions) ou, après la partie, par la position du Companion. Le groupe veut choisir
son side comme en tournoi et annoncer les rôles avant la draft.

## Décision
- **Parcours d'une game** : Équipes confirmées → Rôles → Side → Draft de champions. Un Capitaine ne se met « prêt » que si
  le side de la prochaine game est choisi et si son Équipe a ses cinq rôles distincts ; sinon l'API dit pourquoi
  (`pretRefuse` sur le lien, 409 sur `PUT /liens/{lien}/pret`).
- **Rôles** : pré-remplis par l'Autorole, sinon par le rôle principal du Joueur (`series_players.role`). L'organisateur les
  change (`PUT /series/{id}/roles/{playerId}`), chaque Capitaine ceux de son Équipe (`PUT /liens/{lien}/roles/{playerId}`),
  entre deux games seulement. En Fearless, ils sont figés après la game 1 (sauf s'ils sont incomplets). Changer un rôle remet
  le Capitaine de l'Équipe « pas prêt ». Les rôles ne sont plus cachés pendant la draft.
- **Rôle déclaré** : copié sur chaque participant à la création de la game (`custom_game_participants.role`). Il prépare
  la game (équipes complètes, rôles affichés dans la draft) ; après la partie, la position vue par le Companion fait foi,
  un swap pendant la game compte. Le rôle déclaré ne sert à la note et à la fiche que sans position du Companion
  (`SourceDuRole.Declare`). Sans Fearless, on corrige les rôles avant chaque game, pré-remplis
  avec ceux que le Companion a vus à la game précédente (quand il a vu les cinq rôles d'une Équipe, tous différents) ;
  en Fearless, ils sont figés.
- **Side** : game 1, l'organisateur choisit « A blue », « A red » ou « Pile ou face » (le serveur tire et
  enregistre) dans le formulaire de création de la Série, à côté du format et du Fearless ; le site l'envoie par
  `PUT /series/{id}/side` juste après la création. Les rôles, eux, se vérifient sur le Lien capitaine, comme entre
  deux games : l'Écran de préparation ne règle ni rôles ni side. Ensuite, le perdant de la game précédente choisit son side depuis son Lien
  capitaine (`PUT /liens/{lien}/side`) ; l'organisateur peut choisir à sa place. Pas de défaut. Le choix est gardé sur la
  Série (`best_of_series.side_equipe_a_prochaine_game`), repris par la game à sa création puis remis à null.

## Conséquences
- Une game créée sans draft (game ajoutée déjà jouée, rapport sans game) garde le side automatique d'avant ; le Rapport
  du Companion fait toujours foi après la partie.
- Les games d'avant cette décision n'ont pas de rôle déclaré : leur note suit toujours la position du Companion.
- La préparation (rôles, side, qui choisit) est exposée dans `SeriesResponse.preparation` et sur les liens.
