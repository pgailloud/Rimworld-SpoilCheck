# 03 — Révélations complètes (Spoil Check Demo Alpha (Whispering Cap))

> Fichier personnel généré automatiquement depuis `spoilcheck_secrets.xml` (non requis en jeu).
> Contient les explications complètes, les métadonnées complètes et les notes techniques développeurs (exclues des fichiers distribués en jeu).

## Statistiques

- **Total secrets :** `4` (`Discovery` : 3 · `Exploit` : 1 · `Interaction` : 0)
- **Options secrètes liées :** `2`
- **Par rareté :** Common (1)
- **Par DLC :** Core (1)

<details>
<summary><strong>Le Chapeau Murmurant</strong> (<code>demo.alpha.glowing_cap</code> — <em>Discovery</em>)</summary>

Le Chapeau Murmurant (fictif) émet une pulsation bioluminescente qui renforce la puissance des spores une fois observée. Vous pouvez désormais régler son intensité dans les paramètres de Demo Alpha pour ce profil.

- Rareté : `Common`
- DLC : `Core`
- Introduit en : `1.0.0`
- Ancien ID : `DemoAlpha_GlowingCap_Legacy`
- Options liées : `demo.alpha.spore_potency_pct`, `demo.alpha.harmonic_bloom`

> **Notes de validation :** QA action 1 opens a live emerald glow ring; verify Waylith photo capture + retake limit.

> **Notes techniques (développeurs uniquement) :** DEV_ONLY_MARKER_ALPHA_GLOW: Rendered via RegisterPhotoVisualDrawer without MapComponentUpdate side effects.

</details>

<details>
<summary><strong>Cascade de Spores Soudaine</strong> (<code>demo.alpha.spore_burst</code> — <em>Exploit</em>)</summary>

Lorsqu'un colon déclenche une Cascade de Spores (fictive), la découverte est validée automatiquement même hors écran et immortalise le colon en Polaroid.

</details>

<details>
<summary><strong>Échos sous la Mousse</strong> (<code>demo.alpha.mycelium_echo</code> — <em>Discovery</em>)</summary>

Une observation attentive prolongée dévoile l'Écho Mycélien (fictif). Combiné au Chapeau Murmurant, il débloque l'option secrète Floraison Harmonique.

- Options liées : `demo.alpha.harmonic_bloom`

</details>

<details>
<summary><strong>Le Halo Évanescent</strong> (<code>demo.alpha.whisper_cancel</code> — <em>Discovery</em>)</summary>

Le Halo Évanescent (fictif) illustre l'observation rapprochée, la gestion des occasions simultanées et l'annulation propre sans lettre d'occasion manquée.

</details>

## Options secrètes

- **Puissance des spores du Chapeau Murmurant** (`demo.alpha.spore_potency_pct` — type `float`, défaut `15`, plage `5..100`, pas `5`, affichage `PercentDirect`, secrets requis : `demo.alpha.glowing_cap`)
  - *Notes techniques (développeurs) :* DEV_ONLY_MARKER_OPT_POTENCY: Clamped to 5..100 with step 5 in PercentDirect mode.
- **Mode Floraison Harmonique** (`demo.alpha.harmonic_bloom` — type `bool`, défaut `false`, secrets requis : `demo.alpha.glowing_cap`, `demo.alpha.mycelium_echo`)
