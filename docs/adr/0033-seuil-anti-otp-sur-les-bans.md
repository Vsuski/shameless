# 0033 — Seuil anti-OTP sur les bans

Statut : acceptée — 2026-12-30

## Contexte
Dans une Série, rien n'empêchait une Équipe de bannir à chaque game le même champion, celui de l'adversaire qui ne joue
que lui (OTP). Le groupe veut que ce ban ciblé ne tienne pas toute la Série.

## Décision
- Dans une Série, une Équipe ne peut pas bannir un même champion plus de **N** fois, N = (format + 1) / 2 :
  BO2 1, BO3 2, BO5 3. En BO1 la règle est sans objet (une seule game).
- Le compteur est **par Équipe** (A ou B, quel que soit son side) et porte sur les bans des autres games de la Série ; les
  bans de l'autre Équipe ne comptent pas. Les picks ne comptent pas : un champion plus bannissable reste pickable.
- Calculé (`DraftChampions.ChampionsPlusBannissables`), non réglable, sans colonne en base.
- L'API refuse le ban (409) par le Capitaine comme par l'organisateur qui joue à sa place. La réponse de draft expose
  `championsPlusBannissablesA` et `championsPlusBannissablesB` ; la grille grise ces champions au tour de ban de l'Équipe
  concernée, avec la mention « Plus bannissable » (comme « Joué » en Fearless).

## Conséquences
- Le chargement de la draft inclut les actions des drafts des autres games de la Série.
- Une game sans Draft de champions (ajoutée déjà jouée, Blind pick) n'ajoute aucun ban au compteur.
