# Référence complète de l'API publique — Spoil Check (v1.2)

Spoil Check (`packageId` : `Laurient.SpoilCheck`) expose :
1. **Le pont zéro-référence (`SpoilCheck.Bridge.SpoilCheckBridge`)** : recommandé pour 99 % des mods. Aucun lien de compilation vers `SpoilCheck.dll`. Communique avec l'ABI primitive `SpoilCheck.Api.SpoilCheckAbiV1` uniquement par types BCL et types RimWorld/Unity communs.
2. **L'API typée (`SpoilCheck.Api.SpoilCheckApiV1`)** : pour les extensions qui référencent explicitement `SpoilCheck.dll`.

---

## 1. Cycle de vie, états du pont et robustesse

### `BridgeStatus` (`SpoilCheckBridge.Status`)
| Valeur | Signification | Comportement des appels |
|---|---|---|
| `NotYetBound` | Liaison pas encore tentée | Déclenche `EnsureBound()` au premier accès |
| `Active` | Spoil Check v1.x initialisé et lié | Tous les appels supportés par l'hôte sont actifs |
| `NotInstalled` | Assembly `SpoilCheck` absent | *No-op* silencieux en O(1) (aucun parcours répété des assemblies après la vérification différée unique de démarrage) ; `GetEffective*` renvoie `localFallbackValue` ; les helpers UI affichent vos contrôles normaux |
| `NotYetInitialized` | Assembly présent mais `SpoilCheckMod` pas encore prêt | Type ABI mis en cache ; les appels d'enregistrement et d'abonnement (`RegisterSecret`, `RegisterOption`, `ConfigureSecret*`, `ConfigureOptionMetadata`, `RegisterPhotoVisualDrawer`, `SubscribeEffectiveOptionsChanged`, `SubscribeBridgeReady`) sont mis en file et rejoués automatiquement via `LongEventHandler.ExecuteWhenFinished` |
| `IncompatibleVersion` | Version majeure ABI ≠ `1` ou mineure insuffisante | Avertissement unique dans le journal ; mode inactif sûr |
| `Faulted` | Erreur inattendue lors de la liaison | Avertissement journalisé ; mode inactif sûr sans planter votre mod |

### Ordre de chargement facultatif (`About/About.xml`)
- Ajoutez `<li>Laurient.SpoilCheck</li>` dans `<loadAfter>` de votre `About/About.xml` (en conservant vos entrées existantes), **sans jamais** le mettre dans `<modDependencies>` ni en dépendance obligatoire sur le Steam Workshop. Spoil Check se charge ainsi avant votre mod quand les deux sont actifs, sans provoquer d'avertissement de dépendance manquante lorsqu'il est absent.

### Dégradation sûre sur anciens hôtes (v1.0 / v1.1)
- Un pont v1.2 fonctionne sans erreur face à un hôte Spoil Check v1.0 ou v1.1 : toutes les méthodes v1.0/v1.1 restent actives et les extensions v1.2 optionnelles retournent proprement `false` / `0` / tableau vide.
- **Sécurité des restrictions v1.2** : si un secret déclare `AnyRequiredModPackageIds` ou `PrerequisiteFlags != None` et que l'hôte chargé ne supporte pas l'ABI v1.2, Spoil Check **refuse proprement l'enregistrement de ce secret** (avertissement journalisé, retour `false`) afin de ne jamais l'enregistrer en ignorant silencieusement ses restrictions. Tous les autres secrets compatibles du mod continuent de fonctionner normalement.

### Gestionnaire de compatibilité des intégrations tierces (v1.2)
- **Endpoint permanent indépendant de la version majeure ABI (`SpoilCheck.Compat.SpoilCheckCompatEndpoint`)** : `SpoilCheckBridge.cs` (`BridgeVersion = "1.2.0"`) signale automatiquement son statut technique de liaison (succès, dégradation v1.2, version majeure incompatible ou erreur de liaison) via une méthode statique exclusivement primitive indépendante de `SpoilCheckAbiV1` / `SpoilCheckAbiV2`. Ainsi, même un pont incompatible peut transmettre son diagnostic sans planter.
- **Détection des anciens ponts (v1.0 / v1.1)** : au démarrage, Spoil Check inspecte les assemblies chargées pour repérer les anciens ponts `SpoilCheckBridge` (et les références directes à `SpoilCheck.dll`) qui ne possédaient pas encore `SpoilCheckCompatEndpoint`. **Un ancien pont toujours pris en charge (ex. v1.0 / v1.1 sur Spoil Check v1.2) n'est jamais considéré comme incompatible.**
- **Limites documentées de la détection des anciens ponts** :
  1. Ne peut pas détecter un mod qui aurait renommé ou obfusqué à la fois `SpoilCheckBridge` et ses constantes `ExpectedAbiMajorVersion` / `MinAbiMinorVersion`, ni une intégration par réflexion entièrement ad hoc sans référence à `SpoilCheck`.
  2. Un ancien pont jamais invoqué au démarrage (`NotYetBound`) expose ses versions déclarées, mais une éventuelle erreur de liaison runtime n'est détectable qu'après son premier appel.
  3. Les anciens ponts v1.0 / v1.1 n'utilisent pas de fonctionnalités v1.2 et ne peuvent donc pas signaler de dégradation partielle par secret.
- **Notification regroupée & confidentialité** : lorsqu'une incompatibilité réelle est détectée, une fenêtre unique regroupe les mods concernés (action adaptée : *Mettre à jour Spoil Check* vs *Contacter l'auteur du mod*), mémorise l'acquittement par `(mod, versions)` entre sessions, et n'est jamais déclenchée si Spoil Check est absent ou désactivé. Aucun diagnostic (UI, dialogue ou copie presse-papiers dans *Paramètres → Spoil Check → Compatibilité des mods*) ne divulgue d'identifiant ni de contenu de secret.

### Isolation des erreurs
- Chaque point d'entrée de `SpoilCheckAbiV1` et `SpoilCheckBridge` est protégé par un `try/catch` isolé.
- Un prédicat `CustomPredicate` qui lève une exception est journalisé (`Log.ErrorOnce`) et automatiquement désactivé après 3 fautes sur l'occasion concernée afin de ne jamais perturber Spoil Check ni les autres mods.

---

## 2. Énumérations et structures du pont (`SpoilCheck.Bridge`)

### `BridgeSecretCategory` (fixe en V1)
- `Discovery = 0` — Mécanique cachée
- `Exploit = 1` — Réaction secrète provoquée par une situation exceptionnelle
- `Interaction = 2` — Secret impliquant plusieurs mods (apparaît dans la collection *Interactions* et en référence dans chaque mod lié)

### `BridgeObservationFlags` (`[Flags]`)
- `None = 0`
- `Systematic = 1 << 0` — Validation systématique dès déclenchement
- `UnfoggedZone = 1 << 1` — La cellule cible doit être valide et hors brouillard de guerre
- `ColonistInvolved = 1 << 2` — Au moins un colon du joueur figure dans `Subjects`
- `ColonyWitness = 1 << 3` — Un colon conscient du joueur dispose d'une ligne de vue à ≤ 22 cases
- `DirectObservation = 1 << 4` — Sujet observé par la caméra selon `ObservationLevel`
- `Inspection = 1 << 5` — Au moins une entité de `Subjects` est sélectionnée dans `Find.Selector`
- `CustomPredicate = 1 << 6` — Délégué `Func<bool>` fourni dans `BridgeOpportunityContext.CustomPredicate`

### Sémantique de `AllOf`, `AnyOf`, `UnfoggedZone`, `CustomPredicate` et `PrerequisiteFlags`
- **Sans `PrerequisiteFlags` (`PrerequisiteFlags == None`, comportement v1.0/v1.1 inchangé)** :
  - `AllOf` : **tous** les drapeaux de `ObservationFlags` doivent être satisfaits simultanément.
  - `AnyOf` : **au moins un** drapeau de `ObservationFlags` suffit. Note : en `AnyOf`, `UnfoggedZone` reste vérifié pour `ColonyWitness`, `CustomPredicate`, `DirectObservation` et l'éligibilité aux occasions manquées, mais un `CustomPredicate` vrai déclenche directement la découverte même sans `DirectObservation`.
- **Avec `PrerequisiteFlags` (v1.2, recommandé pour combiner prérequis obligatoires ET conditions alternatives)** :
  - **Tous** les drapeaux de `PrerequisiteFlags` (ex. `UnfoggedZone | CustomPredicate`) sont évalués en **ET strict obligatoire** avant d'évaluer `ObservationFlags`.
  - Si un seul prérequis obligatoire échoue, la découverte est impossible, le compteur `Attentive` continu est réinitialisé et aucune lettre d'occasion manquée n'est émise.
  - Une fois tous les `PrerequisiteFlags` satisfaits, `ObservationFlags` est évalué selon `CombineMode` (`AllOf` ou `AnyOf`, par ex. `ColonistInvolved | DirectObservation` en `AnyOf`).

### Dépendances de mods : `RequiredModPackageIds` (ET) et `AnyRequiredModPackageIds` (OU, v1.2)
- `RequiredModPackageIds` : **tous** les mods listés doivent être actifs (`ET`).
- `AnyRequiredModPackageIds` *(v1.2)* : si non vide, **au moins un** mod listé doit être actif (`OU`).
- Pour `Category == Interaction` : tous les `RelatedModPackageIds` doivent être actifs, **à l'exception** de ceux également listés dans `AnyRequiredModPackageIds` (qui fonctionnent alors en `OU` entre eux).
- Tout secret indisponible est exclu de la progression, tout en préservant intégralement son historique dans les profils si ses dépendances reviennent.

### `BridgeObservationLevel`
- `Panoramic = 0` — Sujet visible sur la bonne carte active
- `Normal = 1` *(défaut)* — Zoom permettant de distinguer les personnages (`CurrentZoom <= Middle` ou `RootSize <= 24.5`)
- `Close = 2` — Zoom rapproché (`CurrentZoom <= Close` ou `RootSize <= 14.5`)
- `Attentive = 3` — Zoom `Normal` maintenu de façon **continue par défaut** pendant `AttentiveDurationSeconds` en temps réel (fonctionne en pause ; **suspendu sans remise à zéro** quand un menu ou la carte du monde masque la scène ; remis à zéro si le joueur dézoome, déplace la caméra hors sujet, change de carte ou si la zone redevient embrumée). Un mod peut opter pour un mode **cumulatif** via `<AttentiveCumulative>true</AttentiveCumulative>` ou `ConfigureSecretAttentiveMode(secretId, true)`.
- `Inspection = 4` — Sélection volontaire de l'entité concernée

### `BridgeFloatDisplayMode`, `BridgeFloatOptionFormat` & `BridgeIntOptionFormat` *(v1.2)*
- `BridgeFloatDisplayMode` :
  - `Raw = 0` — Valeur brute + suffixe optionnel
  - `PercentRatio = 1` — Ratio RimWorld (`0.15f` affiché `15 %` en FR / `15%` en EN)
  - `PercentDirect = 2` — Points directs (`15f` affiché `15 %` en FR / `15%` en EN)
  - `Multiplier = 3` — Multiplicateur (`1.5f` affiché `1,5 ×` en FR / `1.5x` en EN)
- `struct BridgeFloatOptionFormat` (`Step`, `DisplayMode`, `Format`, `Suffix`, `FallbackTooltip`) et `struct BridgeIntOptionFormat` (`Step`, `Suffix`, `FallbackTooltip`) : types valeur utilisés par les surcharges v1.2 de `DrawFloatSecretOption` / `DrawIntSecretOption` afin de garantir **zéro ambiguïté `CS0121`** avec les appels v1.0/v1.1.

### `BridgeSecretState`
- `Hidden = 0` (*Caché*), `HintObtained = 1` (*Indice obtenu*), `Discovered = 2` (*Découvert*), `Spoiled = 3` (*Spoiled !*), `SpoiledAndEncountered = 4` (*Spoiled ! et rencontré*).

---

## 3. Signatures exactes de `SpoilCheckBridge`

### Enregistrement, cycle de vie & extensions v1.1 / v1.2
```csharp
string BridgeVersion { get; }   // const "1.2.0"
BridgeStatus Status { get; }
bool IsActive { get; }
int AssemblyScanCount { get; }
void EnsureBound()
BridgeStatus ProbeAbiTypeCompatibility(Type abiType, out string diagnostic)
void SubscribeBridgeReady(Action callback)                                                     // v1.2

bool RegisterSecret(BridgeSecretRegistration reg)
bool RegisterOption(BridgeOptionRegistration opt)
bool ConfigureSecretAttentiveMode(string secretId, bool cumulative)                            // v1.1
void RegisterPhotoVisualDrawer(string modPackageId, Action<Map, CellRect> drawer)              // v1.1
bool ConfigureSecretAnyRequiredMods(string secretId, string[] anyRequiredModPackageIds)        // v1.2
bool ConfigureSecretPrerequisites(string secretId, BridgeObservationFlags prerequisiteFlags)   // v1.2
bool ConfigureOptionMetadata(string optionId, bool hasRange, float min, float max, float step = 0f, BridgeFloatDisplayMode displayMode = BridgeFloatDisplayMode.Raw) // v1.2
```
- **`SubscribeBridgeReady`** : invoque immédiatement `callback` si le pont est déjà `Active`, ou une seule fois dès la fin de l'initialisation différée (après rejeu des enregistrements en file). Ne se déclenche jamais si Spoil Check est absent ou incompatible.
- **`RegisterPhotoVisualDrawer`** : retourne `void` (no-op sûr sans Spoil Check ou en v1.0). Utilisez toujours le paramètre `map` reçu par le callback (et non `Find.CurrentMap`) pour supporter les captures hors écran multicartes.

### Observation, opportunités & diagnostics
```csharp
bool NotifyInstant(string secretId, BridgeOpportunityContext ctx)
long OpenOpportunity(string secretId, BridgeOpportunityContext ctx)
void UpdateOpportunity(long handle, BridgeOpportunityContext ctx)
void CloseOpportunity(long handle)
void CancelOpportunity(long handle)
int GetActiveOpportunityCount(string modPackageId = null)                                      // v1.2
string[] GetActiveOpportunitySecretIds(string modPackageId = null)                             // v1.2
```
- **`CloseOpportunity`** : termine normalement la fenêtre. Évalue une lettre d'occasion manquée **uniquement** si l'occasion était réellement découvrable (prérequis `PrerequisiteFlags` + non visuels satisfaits, **et pour un secret `Attentive` : au moins `AttentiveDurationSeconds` de temps réel non masqué par un menu, y compris en pause**), que seule l'observation a fait défaut, et qu'aucune autre occasion active pour le même `secretId` n'est ouverte.
- **`CancelOpportunity`** : annule proprement sans jamais envoyer de lettre d'occasion manquée ni retirer une découverte déjà acquise.
- **`GetActiveOpportunityCount` / `GetActiveOpportunitySecretIds`** : diagnostic public permettant de vérifier qu'aucune fenêtre d'observation n'a été oubliée ouverte par votre mod (retourne `0` / tableau vide sans Spoil Check ou en v1.0/v1.1).

### Lecture, modification d'options déverrouillées, réinitialisation & migration volontaire
```csharp
BridgeSecretState GetSecretState(string secretId)
bool IsOptionUnlocked(string optionId)
bool GetEffectiveBool(string optionId, bool modDefault, bool localFallbackValue)
int GetEffectiveInt(string optionId, int modDefault, int localFallbackValue)
float GetEffectiveFloat(string optionId, float modDefault, float localFallbackValue)
string GetEffectiveString(string optionId, string modDefault, string localFallbackValue)
void SubscribeEffectiveOptionsChanged(Action callback)

// Extensions v1.2 : préréglages, bornes, réinitialisation & migration volontaire
bool SetUnlockedBool(string optionId, bool value)
bool SetUnlockedInt(string optionId, int value)
bool SetUnlockedFloat(string optionId, float value)
bool SetUnlockedString(string optionId, string value)
bool ResetUnlockedOption(string optionId)
int ResetUnlockedOptionsForMod(string modPackageId)
void ReportStandaloneOptionValue(string optionId, string serializedStandaloneValue)
bool TryImportStandaloneOption(string optionId, string serializedStandaloneValue = null)
int ImportUnlockedStandaloneOptionsForMod(string modPackageId)
```
- **Sécurité des options verrouillées** : `GetEffective*` renvoie strictement `modDefault` tant que l'option est verrouillée. `SetUnlocked*`, `ResetUnlocked*` et `TryImportStandaloneOption` revalident systématiquement le profil actif, l'état déverrouillé, le type déclaré, la finitude (`NaN`/`Infinity` rejetés), les bornes `[MinValue, MaxValue]` et le pas `Step` ; ils retournent `false` sans rien modifier sur une option verrouillée.
- **`ResetUnlockedOptionsForMod`** : réinitialise au défaut du mod toutes les options **déjà déverrouillées** de `modPackageId` dans le profil actif uniquement (retourne le nombre d'options déverrouillées traitées ; ne touche jamais aux options verrouillées, aux autres profils ni aux réglages autonomes).

### Helpers UI pour `Mod.DoSettingsWindowContents`
```csharp
void DrawModSecretOptionsHeader(Listing_Standard listing, string modPackageId)
void DrawBoolSecretOption(Listing_Standard listing, string optionId, string fallbackLabel, ref bool fallbackSettingValue, string fallbackTooltip = null)

// Signatures v1.0 (conservées intactes)
void DrawFloatSecretOption(Listing_Standard listing, string optionId, string fallbackLabel, ref float fallbackSettingValue, float min, float max, string format = "0.#", string suffix = "")
void DrawIntSecretOption(Listing_Standard listing, string optionId, string fallbackLabel, ref int fallbackSettingValue, int min, int max, string suffix = "")

// Surcharges v1.2 sans ambiguïté (paramètre struct) : pas, 4 modes flottants, infobulle autonome & import volontaire
void DrawFloatSecretOption(Listing_Standard listing, string optionId, string fallbackLabel, ref float fallbackSettingValue, float min, float max, BridgeFloatOptionFormat options)
void DrawIntSecretOption(Listing_Standard listing, string optionId, string fallbackLabel, ref int fallbackSettingValue, int min, int max, BridgeIntOptionFormat options)
```
- Affichent automatiquement le bandeau de profil (local en partie / global au menu principal), un **avis sobre** si des options verrouillées ont des personnalisations autonomes temporairement inactives, un **bouton discret d'import volontaire** par option déverrouillée (et un **bouton groupé avec confirmation** dans l'en-tête dès ≥ 2 options déverrouillées importables), la révélation groupée sans doublons et les lignes anonymisées pour les options verrouillées.
- Sans Spoil Check, affichent vos contrôles autonomes avec formatage localisé, pas d'incrément et infobulle `FallbackTooltip`.
