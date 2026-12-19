# Référence complète de l'API publique — Spoil Check (v1.1)

Spoil Check expose :
1. **Le pont zéro-référence (`SpoilCheck.Bridge.SpoilCheckBridge`)** : recommandé pour 99 % des mods. Aucun lien de compilation vers `SpoilCheck.dll`. Communique avec l'ABI primitive `SpoilCheck.Api.SpoilCheckAbiV1` uniquement par types BCL et types RimWorld/Unity communs.
2. **L'API typée (`SpoilCheck.Api.SpoilCheckApiV1`)** : pour les extensions qui référencent explicitement `SpoilCheck.dll`.

---

## 1. Cycle de vie, états du pont et robustesse

### `BridgeStatus` (`SpoilCheckBridge.Status`)
| Valeur | Signification | Comportement des appels |
|---|---|---|
| `NotYetBound` | Liaison pas encore tentée | Déclenche `EnsureBound()` au premier accès |
| `Active` | Spoil Check v1.x initialisé et lié | Tous les appels sont actifs |
| `NotInstalled` | Assembly `SpoilCheck` absent | *No-op* silencieux en O(1) (aucun parcours répété des assemblies après la vérification différée unique de démarrage) ; `GetEffective*` renvoie `localFallbackValue` ; les helpers UI affichent vos contrôles normaux |
| `NotYetInitialized` | Assembly présent mais `SpoilCheckMod` pas encore prêt | Type ABI mis en cache (sans reparcourir les assemblies) ; les appels `RegisterSecret`, `RegisterOption`, `ConfigureSecretAttentiveMode`, `RegisterPhotoVisualDrawer` et `SubscribeEffectiveOptionsChanged` sont mis en file et rejoués automatiquement via `LongEventHandler.ExecuteWhenFinished` |
| `IncompatibleVersion` | Version majeure ABI ≠ `1` ou mineure insuffisante | Avertissement unique dans le journal ; mode inactif sûr |
| `Faulted` | Erreur inattendue lors de la liaison | Avertissement journalisé ; mode inactif sûr sans planter votre mod |

### Ordre de chargement facultatif (`About/About.xml`)
- Ajoutez `<li>Laurient.SpoilCheck</li>` dans `<loadAfter>` de votre `About/About.xml` (en conservant vos entrées existantes), **sans jamais** le mettre dans `<modDependencies>` ni en dépendance obligatoire sur le Steam Workshop. Spoil Check se charge ainsi avant votre mod quand les deux sont actifs, sans provoquer d'avertissement de dépendance manquante lorsqu'il est absent.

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
- `Systematic = 1 << 0` — Validation systématique dès déclenchement
- `UnfoggedZone = 1 << 1` — La cellule cible ne doit pas être dans le brouillard de guerre
- `ColonistInvolved = 1 << 2` — Au moins un colon du joueur figure dans `Subjects`
- `ColonyWitness = 1 << 3` — Un colon conscient du joueur dispose d'une ligne de vue à ≤ 22 cases
- `DirectObservation = 1 << 4` — Sujet observé par la caméra selon `ObservationLevel`
- `Inspection = 1 << 5` — Au moins une entité de `Subjects` est sélectionnée dans `Find.Selector`
- `CustomPredicate = 1 << 6` — Délégué `Func<bool>` fourni dans `BridgeOpportunityContext.CustomPredicate`

### `BridgeConditionCombineMode`
- `AllOf = 0` — Toutes les conditions cochées dans `ObservationFlags` doivent être satisfaites
- `AnyOf = 1` — Au moins une condition suffit (ex. `ColonistInvolved | DirectObservation` avec `AnyOf`)

### `BridgeObservationLevel`
- `Panoramic = 0` — Sujet visible sur la bonne carte active
- `Normal = 1` *(défaut)* — Zoom permettant de distinguer les personnages (`CurrentZoom <= Middle` ou `RootSize <= 24.5`)
- `Close = 2` — Zoom rapproché (`CurrentZoom <= Close` ou `RootSize <= 14.5`)
- `Attentive = 3` — Zoom `Normal` maintenu de façon **continue par défaut** pendant `AttentiveDurationSeconds` en temps réel (fonctionne en pause ; **suspendu sans remise à zéro** quand un menu ou la carte du monde masque la scène ; remis à zéro si le joueur dézoome, déplace la caméra hors sujet, change de carte ou si la zone redevient embrumée). Un mod peut opter pour un mode **cumulatif** via `<AttentiveCumulative>true</AttentiveCumulative>` ou `ConfigureSecretAttentiveMode(secretId, true)`.
- `Inspection = 4` — Sélection volontaire de l'entité concernée

### `BridgeSecretState`
- `Hidden = 0` (*Caché*)
- `HintObtained = 1` (*Indice obtenu*)
- `Discovered = 2` (*Découvert*)
- `Spoiled = 3` (*Spoiled !*)
- `SpoiledAndEncountered = 4` (*Spoiled ! et rencontré*)

---

## 3. Signatures exactes de `SpoilCheckBridge`

### Enregistrement & extensions v1.1
```csharp
bool RegisterSecret(BridgeSecretRegistration reg)
bool RegisterOption(BridgeOptionRegistration opt)
bool ConfigureSecretAttentiveMode(string secretId, bool cumulative)   // v1.1 (optionnel sur v1.0)
void RegisterPhotoVisualDrawer(string modPackageId, Action<Map, CellRect> drawer) // v1.1 (optionnel sur v1.0)
```
- **Retour (`RegisterSecret` / `RegisterOption` / `ConfigureSecretAttentiveMode`)** : `true` si enregistré/appliqué (ou mis en file en attente d'initialisation), `false` si Spoil Check est absent (`NotInstalled`), inactif, invalide, doublon ou sur un hôte ABI v1.0 ne disposant pas de `ConfigureSecretAttentiveMode`.
- **Doublons** : un `Id` déjà enregistré déclenche un avertissement et est ignoré sans jamais écraser les données des profils.
- **`ConfigureSecretAttentiveMode`** : configure le mode d'accumulation du niveau `Attentive` (`false` = continu par défaut, `true` = cumulatif). Gère l'initialisation différée (rejoué après `RegisterSecret`), l'absence de Spoil Check et la compatibilité ABI v1.0. Peut aussi être déclaré directement dans le manifeste XML via `<AttentiveCumulative>`.
- **`RegisterPhotoVisualDrawer`** : retourne `void` (no-op sûr si Spoil Check est absent ou en v1.0 ; mis en file si `NotYetInitialized`). Enregistre un callback de **rendu purement visuel** (`Action<Map, CellRect>`) invoqué durant la capture photo Waylith pour les shaders personnalisés qui ne sont pas dessinés par un `Thing` ou un `Fleck`. Spoil Check n'invoque **jamais** `MapComponentUpdate()` lors d'une photo afin de garantir l'absence totale d'effets de bord de simulation ; tout drawer fautif est isolé et auto-désactivé après 3 exceptions.

### Observation & opportunités
```csharp
bool NotifyInstant(string secretId, BridgeOpportunityContext ctx)
long OpenOpportunity(string secretId, BridgeOpportunityContext ctx)
void UpdateOpportunity(long handle, BridgeOpportunityContext ctx)
void CloseOpportunity(long handle)
void CancelOpportunity(long handle)
```
- **`NotifyInstant`** : évalue immédiatement les conditions. Retourne `true` si validé. Si l'événement est observable mais non observé (hors brouillard et non déjà connu/spoilé), évalue une lettre d'occasion manquée. Pour un événement instantané, la photo automatique est immédiatement définitive.
- **`OpenOpportunity`** : ouvre une fenêtre d'observation identifiée par un `handle > 0` (ou `0` si inactif/indisponible). Plusieurs handles du même `secretId` peuvent coexister. Tant que le handle initial d'une première découverte naturelle reste ouvert, le joueur peut reprendre manuellement la photo via le viseur 16:9.
- **`UpdateOpportunity`** : met à jour la position/sujets/cadrage d'une occasion ouverte. Ne modifie pas la position passée figée utilisée par les lettres d'occasion manquée.
- **`CloseOpportunity`** : termine normalement la fenêtre. Une occasion fermée ne peut jamais être validée rétroactivement. Évalue une lettre d'occasion manquée **uniquement** si l'occasion était réellement découvrable (prérequis non visuels satisfaits : hors brouillard, `CustomPredicate` vrai, témoin présent si exigé, etc., **et pour un secret `Attentive` : au moins `AttentiveDurationSeconds` de temps réel non masqué par un menu, y compris en pause**), que seule l'observation a fait défaut, et **qu'aucune autre occasion active pour le même `secretId` n'est encore ouverte**.
- **`CancelOpportunity`** : annule proprement une occasion (ex. action interrompue ou contexte devenu invalide). **Ne déclenche jamais de lettre d'occasion manquée** et **ne retire jamais une découverte déjà acquise**.

### Lecture d'état et d'options effectives
```csharp
BridgeSecretState GetSecretState(string secretId)
bool IsOptionUnlocked(string optionId)
bool GetEffectiveBool(string optionId, bool modDefault, bool localFallbackValue)
int GetEffectiveInt(string optionId, int modDefault, int localFallbackValue)
float GetEffectiveFloat(string optionId, float modDefault, float localFallbackValue)
string GetEffectiveString(string optionId, string modDefault, string localFallbackValue)
void SubscribeEffectiveOptionsChanged(Action callback)
```
- **Règle fondamentale** : lorsque Spoil Check est actif, tant qu'une option est masquée dans le profil actif (au moins un `RequiredSecretId` n'est ni `Discovered` ni `Spoiled`), `GetEffective*` renvoie **strictement `modDefault`**. Lorsque Spoil Check est absent, `GetEffective*` renvoie `localFallbackValue`.
- `SubscribeEffectiveOptionsChanged` est invoqué lors d'un changement de partie (`StartedNewGame`, `LoadedGame`, retour au menu principal) ou de modification de profil/option.

### Helpers UI pour `Mod.DoSettingsWindowContents`
```csharp
void DrawModSecretOptionsHeader(Listing_Standard listing, string modPackageId)
void DrawBoolSecretOption(Listing_Standard listing, string optionId, string fallbackLabel, ref bool fallbackSettingValue, string fallbackTooltip = null)
void DrawFloatSecretOption(Listing_Standard listing, string optionId, string fallbackLabel, ref float fallbackSettingValue, float min, float max, string format = "0.#", string suffix = "")
void DrawIntSecretOption(Listing_Standard listing, string optionId, string fallbackLabel, ref int fallbackSettingValue, int min, int max, string suffix = "")
```
- Affichent automatiquement le bandeau de profil (local en partie / global au menu principal), la case à cocher de révélation groupée avec décompte exact sans doublons, les lignes anonymisées pour les options verrouillées et les contrôles éditables dès déverrouillage.
- Pour les options de type `string` (lues via `GetEffectiveString`), testez `IsOptionUnlocked(optionId)` pour conditionner votre propre champ texte personnalisé dans `DoSettingsWindowContents`.
- Sans Spoil Check, affichent simplement vos contrôles vanilla liés à `fallbackSettingValue`.
