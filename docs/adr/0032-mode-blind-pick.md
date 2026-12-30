# 0032 — Mode de draft d'une Série : Tournament ou Blind pick

Statut : acceptée — 2026-12-30

## Contexte
Chaque game passait par la Draft de champions du site (ADR 0030 : rôles, side, puis draft). Le groupe joue aussi des
soirées plus détendues où chacun choisit son champion dans le client LoL, sans bans ni picks sur le site.

## Décision
- La Série a un **mode de draft** (`best_of_series.mode_de_draft`, `modeDeDraft` dans l'API) choisi à sa création, au
  Picker comme à la revanche, à côté du format et du Fearless : `Tournament` (défaut, la Draft de champions) ou
  `BlindPick`.
- **Blind pick** : Rôles → Side → la game démarre quand les deux Capitaines sont prêts. Aucune Draft de champions n'est
  créée ; la game est créée avec son début (`startedAt`, pronostics clos, événement `GameStarted` du bot). Une fois la
  game créée, plus personne ne change son « prêt » jusqu'à son résultat (409). Le Companion rapporte les champions joués
  comme d'habitude.
- **Blind pick + Fearless** : Fearless veut seulement dire rôles figés après la game 1 ; aucun champion n'est marqué.
- Le mode est exposé dans `SeriesResponse.modeDeDraft` et dans `preparation.modeDeDraft` (donc sur les liens).

## Conséquences
- Les Séries d'avant cette décision sont en `Tournament`.
- En Blind pick, les routes de Draft de champions répondent 404 (aucune draft), comme pour une game sans draft.
