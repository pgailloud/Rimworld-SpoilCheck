# Protocole de test anti-spoiler pour agents IA (GABS / RimBridgeServer)

Ce guide définit le protocole officiel permettant aux agents IA (**Gemini**, **Claude Code**, **Codex**, scripts automatisés) de tester des mods RimWorld 1.7 avec **GABS** et **RimBridgeServer** en présence de **Spoil Check** (`Laurient.SpoilCheck`), sans jamais divulgâcher les surprises au joueur qui observe l'écran ni contaminer ses profils réels.

---

## 1. Principes fondamentaux

1. **Présence de GABS ≠ mode de test** : Spoil Check reste **toujours en mode `Normal`** même lorsque RimBridgeServer est chargé et qu'un client GABS est connecté. Le mode de test ne s'active que sur déclaration explicite d'une session automatisée.
2. **Par défaut `TechnicalTesting`** : dès qu'un agent démarre une session automatisée sans préciser de mode, Spoil Check passe en **`TechnicalTesting`**.
3. **Sauvegardes dédiées obligatoires** : tout test automatisé doit utiliser un profil de données isolé (`-savedatafolder`) et des **sauvegardes dédiées aux tests**, jamais une sauvegarde personnelle du joueur (voir §6 *Limites de l'isolation*).
4. **Rétrocompatibilité totale** : aucun mod compatible n'a besoin d'être recompilé ou modifié ; les ponts `SpoilCheckBridge.cs` v1.0 / v1.1 / v1.2 fonctionnent de façon transparente.
5. **GABS strictement facultatif** : les outils `spoilcheck/*` sont fournis par un compagnon autonome `1.7/BridgeTools/SpoilCheck.BridgeTools.dll` ignoré par RimWorld si RimBridgeServer n'est pas installé.

---

## 2. Les trois modes de fonctionnement

| Mode | Rôle | Comportement de Spoil Check |
|---|---|---|
| **`Normal`** | Jeu habituel | Fonctionnement normal sur les profils réels (local + global). |
| **`TechnicalTesting`** *(défaut des sessions automatisées)* | Tests techniques sans rapport avec les secrets (UI, perf, bugs, pathing, rendu…) | Désactive **entièrement** l'enregistrement des découvertes, les lettres (découverte, rencontre, occasion manquée), les animations Polaroid, les sons photo, les captures photo, la consommation de guides, les déblocages/modifications d'options secrètes, les mises à jour de progression et les logs DevMode de secrets. |
| **`SecretTesting`** | Tests dédiés aux mécaniques de découverte | Affiche d'abord un avertissement **`SPOILER ALERT`** en jeu (« *Des secrets vont être révélés. Détournez le regard !* ») pendant la durée configurée dans les options (**5 s** par défaut ou **10 s**, y compris en pause et au menu principal), sauf désactivation via les préférences utilisateur ou `showSpoilerAlert: false`, puis exécute le pipeline complet dans un **bac à sable isolé** (profils éphémères en mémoire + dossier photos temporaire purgé automatiquement). |

---

## 3. Avertissement `SPOILER ALERT`, préférences utilisateur et règle `ready: true`

### Préférences utilisateur (section « Tests automatisés » des options de Spoil Check)
- **Afficher les avertissements anti-spoiler** : activé par défaut.
- **Durée de l'avertissement** : **5 secondes** (défaut) ou **10 secondes** (masqué lorsque les avertissements sont désactivés).

### Comportement lors du passage en `SecretTesting`

1. Lorsque l'avertissement est actif, Spoil Check affiche **`SPOILER ALERT`** (*« Des secrets vont être révélés. Détournez le regard ! »*) pendant la durée configurée (**5 s** ou **10 s** temps réel, indépendant de la pause et de la vitesse du jeu), avec compte à rebours, barre de progression et bouton *Revenir en mode Normal*. Il ne révèle **jamais** le nom du mod, le titre du secret ni son identifiant.
2. Tant que le décompte est en cours (`effectivePhase == "SecretTestingPendingAlert"`, `ready == false`), Spoil Check bloque ses propres découvertes, lettres et Polaroids.
3. **Obligation côté agent IA** : **l'agent DOIT attendre `ready: true` avant de déclencher toute action susceptible de révéler un secret à l'écran** (événement de mod, DebugAction visuelle, spawn d'entité secrète, dialogue, etc.). En effet, même si Spoil Check bloque ses propres notifications pendant le décompte, il ne peut pas empêcher un mod tiers d'afficher ses propres effets visuels si l'agent les déclenche prématurément.
4. **Ne pas confondre `showSpoilerAlert` et `waitForAlert`** :
   - **`showSpoilerAlert`** (`bool?`, optionnel) décide **si l'avertissement est affiché** :
     - *Absent (`null`)* : respecte la préférence utilisateur (*Afficher les avertissements anti-spoiler*).
     - *`false`* : démarre immédiatement `SecretTesting` (`ready: true`) tout en conservant **l'isolation complète** du bac à sable. **Les agents IA ne doivent jamais passer `showSpoilerAlert: false` d'eux-mêmes — uniquement à la demande explicite de l'auteur.**
     - *`true`* : affiche l'avertissement pendant la durée configurée (`5 s` ou `10 s`), même si l'utilisateur l'avait désactivé dans ses options.
   - **`waitForAlert`** (`bool`, défaut `true`) décide **si l'outil GABS attend de manière asynchrone** la fin d'un avertissement affiché avant de rendre la main (`ready: true`). Passer `false` uniquement si un harnais doit inspecter/capturer l'overlay pendant le décompte.
5. Si l'alerte ou la session est annulée pendant l'attente (ex. changement de mode vers `TechnicalTesting`, `end_test_session`, clic humain sur *Revenir en mode Normal* ou annulation client), l'attente asynchrone se termine **immédiatement et proprement** avec `ready: false, alertWaitCancelled: true` (sans blocage ni exception non gérée).
6. **Unicité par séquence continue** : l'avertissement n'est affiché **qu'une seule fois** pour toute une séquence continue en `SecretTesting` (même pour 30+ découvertes enchaînées ; un appel redondant `set_test_mode("SecretTesting")` ne réaffiche pas l'alerte). Quitter `SecretTesting` (`→ TechnicalTesting`, `→ Normal` ou clôture de session) **réarme** automatiquement l'avertissement pour toute nouvelle séquence distincte.

---

## 4. Référence des outils GABS (`spoilcheck/*`)

Lorsque `RimBridgeServer` est actif, les 5 outils suivants sont exposés directement via `games_call_tool` :

### `spoilcheck/begin_test_session`
Démarre une session de test automatisée.
- `agentName` (`string`, optionnel) : nom de l'agent (`"Gemini"`, `"ClaudeCode"`, `"Codex"`…).
- `mode` (`string`, défaut `"TechnicalTesting"`) : `"TechnicalTesting"` ou `"SecretTesting"`.
- `leaseSeconds` (`int`, défaut `900`, bornes `30..7200`) : durée du bail d'inactivité avant retour automatique en `Normal`.
- `waitForAlert` (`bool`, défaut `true`) : si un avertissement est affiché pour `SecretTesting`, attend la fin du décompte avant de rendre la main (`ready: true`). Distinct de `showSpoilerAlert` ; passer `false` uniquement pour inspecter l'overlay pendant le décompte — **ne jamais lancer d'action révélatrice avant `ready: true`**.
- `resetIsolatedProfiles` (`bool`, défaut `true`) : crée des profils isolés vierges.
- `showSpoilerAlert` (`bool?`, optionnel, défaut omis/`null`) : omis = respecte les préférences utilisateur ; `false` = démarre immédiatement `SecretTesting` dans le bac à sable isolé *(uniquement sur demande explicite de l'auteur)* ; `true` = force l'affichage de l'avertissement pendant la durée configurée (`5 s` ou `10 s`).

### `spoilcheck/set_test_mode`
Change le mode de la session en cours.
- `mode` (`string`, requis) : `"Normal"`, `"TechnicalTesting"` ou `"SecretTesting"`.
- `waitForAlert` (`bool`, défaut `true`) : attend la fin du décompte lorsqu'un avertissement est affiché. Distinct de `showSpoilerAlert`.
- `resetIsolatedProfiles` (`bool`, défaut `false`) : remet à zéro les profils isolés si déjà en `SecretTesting`.
- `showSpoilerAlert` (`bool?`, optionnel, défaut omis/`null`) : omis = respecte les préférences utilisateur ; `false` = démarrage immédiat isolé *(uniquement sur demande explicite de l'auteur)* ; `true` = force l'avertissement pour la durée configurée (`5 s` ou `10 s`).

### `spoilcheck/heartbeat_test_session`
Renouvelle le bail d'inactivité pendant une campagne longue.
- `extendLeaseSeconds` (`int`, optionnel, `30..7200`).

### `spoilcheck/end_test_session`
Clôture proprement la session, purge le bac à sable (profils éphémères, dossier photos temporaire, opportunités et notifications différées de test, lettres de test et file Polaroid) et rétablit le mode `Normal`.
- `reason` (`string`, défaut `"explicit_end"`).

### `spoilcheck/get_test_session_status`
Lecture seule de l'état courant (strictement non révélateur : aucun nom de mod sensible, aucun titre ni identifiant de secret).

Champs de réponse communs : `success`, `ready`, `waitedForAlert`, `alertWaitCancelled`, `alertCancelReason`, `sessionActive`, `sessionId`, `agentName`, `mode`, `effectivePhase`, `alertActive`, `alertRemainingSeconds`, `alertDurationSeconds`, `configuredAlertDurationSeconds`, `userAlertPreferenceEnabled`, `alertSkipped`, `alertShownCountInSession`, `secretSequenceIndex`, `discoveriesInCurrentSequence`, `leaseRemainingSeconds`, `gabsConnectionObserved`, `isolatedSandboxActive`, `lastTransitionReason`.

### Secours sans compagnon (`DebugActions`)
Si le compagnon n'est pas chargé, les actions `SpoilCheck Testing` restent disponibles dans le menu Debug (`Begin TechnicalTesting Session`, `Switch to SecretTesting (5s SPOILER ALERT)`, `End Test Session (Return to Normal)`, `Log Test Session Status`).

---

## 5. Workflows recommandés pour les agents IA

### Cas A — Test technique ordinaire (par défaut)

```text
1. games_call_tool(tool="spoilcheck/begin_test_session", arguments={"agentName": "Codex"})
   -> mode = "TechnicalTesting", ready = true
2. Exécuter les tests techniques (combat, UI, perf, pathing, IA, etc.)
   -> Aucune découverte, lettre, Polaroid, ni déblocage d'option ne peut survenir.
3. (Toujours dans un bloc finally / nettoyage)
   games_call_tool(tool="spoilcheck/end_test_session", arguments={})
   -> mode = "Normal"
```

### Cas B — Campagne mixte (tests techniques puis tests de découvertes)

```text
1. games_call_tool(tool="spoilcheck/begin_test_session", arguments={"agentName": "ClaudeCode"})
   -> TechnicalTesting actif
2. Préparer la scène / charger la sauvegarde de test dédiée / lancer les tests techniques.
3. Basculer en SecretTesting :
   games_call_tool(tool="spoilcheck/set_test_mode", arguments={"mode": "SecretTesting", "waitForAlert": true})
   -> L'overlay SPOILER ALERT s'affiche 5,0 s réelles (y compris en pause).
   -> Vérifier impérativement que la réponse contient `ready == true` avant de continuer !
4. Enchaîner autant de tests de découverte que nécessaire (ex. 30 secrets) :
   -> 1 seule alerte pour toute la séquence ; tout reste isolé des profils réels.
5. Revenir en TechnicalTesting (si d'autres tests techniques suivent) ou clore la session :
   games_call_tool(tool="spoilcheck/end_test_session", arguments={})
```

---

## 6. Isolation, récupération et limites connues

### Ce que Spoil Check isole et nettoie automatiquement
- **Profils local et global** : en `SecretTesting`, toute lecture/écriture passe sur des profils éphémères en mémoire (`test_local_*`, `test_global_*`). `GlobalProfile.xml` n'est jamais écrit et la sauvegarde `.rws` conserve toujours le vrai `LocalProfile`.
- **Photographies** : enregistrées dans `SpoilCheck/Photos/_TestSession_<id>/`, supprimées automatiquement à la sortie de `SecretTesting` et au redémarrage de RimWorld en cas de crash.
- **Opportunités & notifications différées** : chaque opportunité, lot d'occasions manquées différées (`PendingMissed`) et animation Polaroid est marqué par un jeton de contexte `(sessionId:sequenceIndex)`. À la clôture, tout élément de test est purgé et **ne peut jamais contaminer le profil réel** même si un appel tardif survient.
- **Lettres Spoil Check** : les lettres émises en `SecretTesting` sont retirées du `LetterStack` à la clôture ; si une sauvegarde a malgré tout été enregistrée en plein test, elles portent un drapeau `isFromTestSession` et sont purgées automatiquement au rechargement en mode `Normal`.
- **Triple filet de récupération** :
  1. État **100 % en mémoire** (jamais sauvegardé dans `ModSettings`, `GlobalProfile.xml` ni `.rws`) → un crash ou redémarrage repart toujours en `Normal`.
  2. **Surveillance de déconnexion GABS/GABP** : si la session a été ouverte par un client connecté et que le nombre de sessions GABP tombe à `0` pendant plus de `3 s`, Spoil Check revient automatiquement en `Normal`.
  3. **Bail d'inactivité (TTL)** : `15 min` par défaut (renouvelé par chaque appel `spoilcheck/*` ou `heartbeat_test_session`) + **bandeau discret cliquable** *Normal* directement en jeu.

### Limites de l'isolation (simulation RimWorld) — Pourquoi des sauvegardes dédiées sont obligatoires
Spoil Check isole totalement ses propres données, mais **ne rembobine pas la simulation globale de RimWorld** :
1. **Sauvegardes enregistrées en plein test** : bien que les profils Spoil Check réels restent protégés et que les lettres Spoil Check de test soient purgées au rechargement en mode `Normal`, d'autres effets du jeu (lettres d'autres mods, événements, état des colons) seront enregistrés dans le `.rws`.
2. **Consommation physique de Guides universels** : en `SecretTesting`, consommer un `SpoilCheck_UniversalGuide` détruit réellement l'objet `Thing` présent sur la carte active (en `TechnicalTesting`, la consommation est bloquée).
3. **Effets gameplay des options secrètes** : si un test en `SecretTesting` débloque et modifie une option secrète puis fait avancer la simulation, les conséquences déjà appliquées au monde par le mod testé (dégâts, créatures, objets, états) persistent sur la carte en cours.

**Règle absolue** : toujours lancer les tests automatisés GABS dans un dossier de données isolé et sur des **sauvegardes dédiées aux tests**, jamais sur une partie personnelle du joueur.
