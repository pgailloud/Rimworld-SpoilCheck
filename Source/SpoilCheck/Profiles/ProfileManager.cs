using System;
using System.Collections.Generic;
using System.IO;
using RimWorld;
using SpoilCheck.Core;
using SpoilCheck.Options;
using SpoilCheck.Photo;
using SpoilCheck.Testing;
using UnityEngine;
using Verse;

namespace SpoilCheck.Profiles
{
    public sealed class ProfileCopyPreview
    {
        public string SourceName;
        public string DestinationName;
        public int NewEntries;
        public int UpgradedToHint;
        public int UpgradedToDiscovered;
        public int UpgradedToSpoiled;
        public int EncounterDatesAdded;
        public int PreservedDestinationNatural;
        public int PreservedDestinationSpoiled;
        public int PhotosToCopy;

        public int TotalChanges => NewEntries + UpgradedToHint + UpgradedToDiscovered + UpgradedToSpoiled + EncounterDatesAdded;
    }

    public static class ProfileManager
    {
        private static SecretProfile globalProfile;
        private static bool globalLoaded;
        private static SecretProfile viewedProfileOverride;

        public static event Action OnProfilesChanged;

        public static string DataRootFolder => Path.Combine(GenFilePaths.SaveDataFolderPath, "SpoilCheck");
        public static string GlobalProfilePath => Path.Combine(DataRootFolder, "GlobalProfile.xml");
        public static string PhotosFolder => Path.Combine(DataRootFolder, "Photos");

        public static bool HasLocalGame => Current.ProgramState == ProgramState.Playing && Current.Game != null && LocalGameComponent != null;

        public static GameComponent_SpoilCheck LocalGameComponent => Current.Game?.GetComponent<GameComponent_SpoilCheck>();

        /// <summary>Real persisted colony profile (never redirected to an isolated test sandbox).</summary>
        public static SecretProfile RealLocalProfile => LocalGameComponent?.LocalProfile;

        /// <summary>Real persisted global profile (never redirected to an isolated test sandbox).</summary>
        public static SecretProfile RealGlobalProfile
        {
            get
            {
                EnsureGlobalLoaded();
                return globalProfile;
            }
        }

        public static SecretProfile LocalProfile =>
            SpoilCheckTestSessionManager.IsIsolatedSandboxActive
                ? SpoilCheckTestSessionManager.IsolatedLocalProfile
                : LocalGameComponent?.LocalProfile;

        public static SecretProfile GlobalProfile
        {
            get
            {
                if (SpoilCheckTestSessionManager.IsIsolatedSandboxActive)
                    return SpoilCheckTestSessionManager.IsolatedGlobalProfile;
                EnsureGlobalLoaded();
                return globalProfile;
            }
        }

        /// <summary>
        /// The profile that governs simulation, effective secret options, discoveries, and Universal Guides.
        /// Always the Local Profile during a game; Global Profile only at the main menu.
        /// </summary>
        public static SecretProfile ActiveGameplayProfile => HasLocalGame ? LocalProfile : GlobalProfile;

        /// <summary>
        /// The profile currently viewed in the Spoil Check UI. Viewing Global during a game never alters gameplay settings.
        /// </summary>
        public static SecretProfile ViewedProfile
        {
            get
            {
                if (viewedProfileOverride != null)
                {
                    if (!viewedProfileOverride.IsGlobal && !HasLocalGame)
                        viewedProfileOverride = GlobalProfile;
                    return viewedProfileOverride;
                }
                return ActiveGameplayProfile;
            }
            set
            {
                viewedProfileOverride = value;
                OnProfilesChanged?.Invoke();
            }
        }

        public static bool IsViewingNonGoverningProfile => HasLocalGame && ViewedProfile != null && ViewedProfile.IsGlobal;

        public static void ResetViewedProfileToActive()
        {
            viewedProfileOverride = null;
            OnProfilesChanged?.Invoke();
        }

        public static void EnsureGlobalLoaded()
        {
            if (globalLoaded && globalProfile != null)
                return;

            globalLoaded = true;
            try
            {
                Directory.CreateDirectory(DataRootFolder);
                Directory.CreateDirectory(PhotosFolder);

                if (File.Exists(GlobalProfilePath))
                {
                    Scribe.loader.InitLoading(GlobalProfilePath);
                    try
                    {
                        Scribe_Deep.Look(ref globalProfile, "globalProfile");
                    }
                    finally
                    {
                        Scribe.loader.FinalizeLoading();
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck] Failed to load global profile from '{GlobalProfilePath}': {ex}");
                globalProfile = null;
            }

            if (globalProfile == null)
            {
                globalProfile = new SecretProfile
                {
                    ProfileId = Guid.NewGuid().ToString("N"),
                    ProfileName = LanguageDatabase.activeLanguage != null && "SpoilCheck_GlobalProfileDefaultName".CanTranslate()
                        ? "SpoilCheck_GlobalProfileDefaultName".Translate().Resolve()
                        : "Global Profile",
                    IsGlobal = true
                };
                SaveGlobalProfile();
            }
            else
            {
                globalProfile.IsGlobal = true;
                if (string.IsNullOrEmpty(globalProfile.ProfileId))
                    globalProfile.ProfileId = Guid.NewGuid().ToString("N");
                if (string.IsNullOrEmpty(globalProfile.ProfileName))
                    globalProfile.ProfileName = "Global Profile";
            }
        }

        public static void SaveGlobalProfile()
        {
            // Never overwrite GlobalProfile.xml from an isolated SecretTesting sandbox
            if (SpoilCheckTestSessionManager.IsIsolatedSandboxActive || globalProfile == null)
                return;
            try
            {
                Directory.CreateDirectory(DataRootFolder);
                Scribe.saver.InitSaving(GlobalProfilePath, "SpoilCheckGlobalProfile");
                try
                {
                    Scribe_Deep.Look(ref globalProfile, "globalProfile");
                }
                finally
                {
                    Scribe.saver.FinalizeSaving();
                }
            }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck] Failed to save global profile to '{GlobalProfilePath}': {ex}");
            }
        }

        public static void NotifyProfileMutated(SecretProfile profile)
        {
            if (profile != null && profile.IsGlobal && !SpoilCheckTestSessionManager.IsIsolatedProfile(profile))
                SaveGlobalProfile();
            OnProfilesChanged?.Invoke();
            SecretOptionsEngine.NotifyEffectiveOptionsChanged();
        }

        public static ProfileCopyPreview PreviewCopy(SecretProfile src, SecretProfile dst)
        {
            var preview = new ProfileCopyPreview
            {
                SourceName = src?.ProfileName ?? "?",
                DestinationName = dst?.ProfileName ?? "?"
            };
            if (src == null || dst == null || ReferenceEquals(src, dst))
                return preview;

            foreach (var kvp in src.Records)
            {
                var s = kvp.Value;
                if (s == null || s.DisplayState == SecretDisplayState.Hidden)
                    continue;

                var d = dst.TryGetRecord(kvp.Key);
                if (d == null || d.DisplayState == SecretDisplayState.Hidden)
                {
                    preview.NewEntries++;
                    if (s.NaturallyDiscovered && PhotoStorage.PhotoFileExists(s.PhotoId))
                        preview.PhotosToCopy++;
                    continue;
                }

                if (d.NaturallyDiscovered)
                {
                    preview.PreservedDestinationNatural++;
                    if (string.IsNullOrEmpty(d.PhotoId) && s.NaturallyDiscovered && PhotoStorage.PhotoFileExists(s.PhotoId))
                        preview.PhotosToCopy++;
                    continue;
                }

                if (d.VoluntarilySpoiled)
                {
                    preview.PreservedDestinationSpoiled++;
                    if (!d.EncounteredInGame && s.EncounteredInGame)
                        preview.EncounterDatesAdded++;
                    continue;
                }

                // Destination is HintObtained
                if (s.NaturallyDiscovered)
                {
                    preview.UpgradedToDiscovered++;
                    if (PhotoStorage.PhotoFileExists(s.PhotoId))
                        preview.PhotosToCopy++;
                }
                else if (s.VoluntarilySpoiled)
                {
                    preview.UpgradedToSpoiled++;
                }
            }

            return preview;
        }

        public static ProfileCopyPreview ExecuteCopy(SecretProfile src, SecretProfile dst)
        {
            var preview = PreviewCopy(src, dst);
            if (src == null || dst == null || ReferenceEquals(src, dst))
                return preview;

            foreach (var kvp in src.Records)
            {
                var s = kvp.Value;
                if (s == null || s.DisplayState == SecretDisplayState.Hidden)
                    continue;

                var d = dst.GetOrCreateRecord(kvp.Key);

                if (d.DisplayState == SecretDisplayState.Hidden)
                {
                    d.HintUnlocked = s.HintUnlocked;
                    d.VoluntarilySpoiled = s.VoluntarilySpoiled;
                    d.NaturallyDiscovered = s.NaturallyDiscovered;
                    d.EncounteredInGame = s.EncounteredInGame;
                    d.FirstEncounterAbsTicks = s.FirstEncounterAbsTicks;
                    d.FirstEncounterDateLabel = s.FirstEncounterDateLabel;
                    d.Unread = false;
                    if (s.NaturallyDiscovered && PhotoStorage.PhotoFileExists(s.PhotoId))
                        d.PhotoId = PhotoStorage.DuplicatePhoto(s.PhotoId);
                    continue;
                }

                // Rule 2: Preserve destination natural discoveries (and original date/photo)
                if (d.NaturallyDiscovered)
                {
                    if (string.IsNullOrEmpty(d.PhotoId) && s.NaturallyDiscovered && PhotoStorage.PhotoFileExists(s.PhotoId))
                        d.PhotoId = PhotoStorage.DuplicatePhoto(s.PhotoId);
                    continue;
                }

                // Rule 3: Preserve destination spoiled status; never add photo; only record encounter date if missing
                if (d.VoluntarilySpoiled)
                {
                    if (s.HintUnlocked)
                        d.HintUnlocked = true;
                    if (!d.EncounteredInGame && s.EncounteredInGame)
                    {
                        d.EncounteredInGame = true;
                        d.FirstEncounterAbsTicks = s.FirstEncounterAbsTicks;
                        d.FirstEncounterDateLabel = s.FirstEncounterDateLabel;
                    }
                    continue;
                }

                // Rule 4: Destination is HintObtained -> upgrade without losing hint flag
                if (s.NaturallyDiscovered)
                {
                    d.NaturallyDiscovered = true;
                    d.EncounteredInGame = true;
                    d.FirstEncounterAbsTicks = s.FirstEncounterAbsTicks;
                    d.FirstEncounterDateLabel = s.FirstEncounterDateLabel;
                    if (PhotoStorage.PhotoFileExists(s.PhotoId))
                        d.PhotoId = PhotoStorage.DuplicatePhoto(s.PhotoId);
                }
                else if (s.VoluntarilySpoiled)
                {
                    d.VoluntarilySpoiled = true;
                    if (s.EncounteredInGame)
                    {
                        d.EncounteredInGame = true;
                        d.FirstEncounterAbsTicks = s.FirstEncounterAbsTicks;
                        d.FirstEncounterDateLabel = s.FirstEncounterDateLabel;
                    }
                }
            }

            // Rule 5: Never copy custom secret option values implicitly.
            NotifyProfileMutated(dst);
            return preview;
        }

        public static string FormatCurrentInGameDate(Map map)
        {
            long absTicks = Find.TickManager?.TicksAbs ?? 0;
            Vector2 loc = Vector2.zero;
            if (map != null && map.Tile >= 0 && Find.WorldGrid != null)
                loc = Find.WorldGrid.LongLatOf(map.Tile);
            else if (Find.AnyPlayerHomeMap != null && Find.WorldGrid != null)
                loc = Find.WorldGrid.LongLatOf(Find.AnyPlayerHomeMap.Tile);
            return GenDate.DateFullStringAt(absTicks, loc);
        }
    }

    public sealed class GameComponent_SpoilCheck : GameComponent
    {
        public SecretProfile LocalProfile;
        public int LastGlobalMissedLetterTick = -1000000;
        private Dictionary<string, int> lastMissedLetterTickBySecret = new Dictionary<string, int>(StringComparer.Ordinal);
        private List<string> missedKeys;
        private List<int> missedValues;

        public GameComponent_SpoilCheck(Game game)
        {
            EnsureLocalProfileInitialized();
        }

        public int GetLastMissedLetterTickForSecret(string secretId)
        {
            if (string.IsNullOrEmpty(secretId))
                return -1000000;
            return lastMissedLetterTickBySecret.TryGetValue(secretId, out int t) ? t : -1000000;
        }

        public void SetLastMissedLetterTickForSecret(string secretId, int tick)
        {
            if (!string.IsNullOrEmpty(secretId))
                lastMissedLetterTickBySecret[secretId] = tick;
        }

        private void EnsureLocalProfileInitialized()
        {
            if (LocalProfile == null)
            {
                LocalProfile = new SecretProfile
                {
                    ProfileId = Guid.NewGuid().ToString("N"),
                    ProfileName = ResolveDefaultColonyProfileName(),
                    IsGlobal = false
                };
            }
            else
            {
                LocalProfile.IsGlobal = false;
                if (string.IsNullOrEmpty(LocalProfile.ProfileId))
                    LocalProfile.ProfileId = Guid.NewGuid().ToString("N");
                if (string.IsNullOrEmpty(LocalProfile.ProfileName))
                    LocalProfile.ProfileName = ResolveDefaultColonyProfileName();
            }
        }

        private static string ResolveDefaultColonyProfileName()
        {
            string settlement = Find.World != null && Find.FactionManager != null ? Find.FactionManager.OfPlayer?.Name : null;
            if (!string.IsNullOrEmpty(settlement))
                return settlement;
            return LanguageDatabase.activeLanguage != null && "SpoilCheck_LocalProfileDefaultName".CanTranslate()
                ? "SpoilCheck_LocalProfileDefaultName".Translate().Resolve()
                : "Colony Profile";
        }

        public override void StartedNewGame()
        {
            base.StartedNewGame();
            EnsureLocalProfileInitialized();
            LocalProfile.ProfileName = ResolveDefaultColonyProfileName();
            Observation.ObservationManager.ResetRuntimeState();
            Polaroid.PolaroidOverlayController.ResetRuntimeState();
            SpoilCheckTestSessionManager.OnGameLoadedOrStarted();
            ProfileManager.ResetViewedProfileToActive();
            UI.MainTabWindow_SpoilCheck.ResetStateForContextChange();
            SecretOptionsEngine.NotifyEffectiveOptionsChanged();
        }

        public override void LoadedGame()
        {
            base.LoadedGame();
            EnsureLocalProfileInitialized();
            Observation.ObservationManager.ResetRuntimeState();
            Polaroid.PolaroidOverlayController.ResetRuntimeState();
            SpoilCheckTestSessionManager.OnGameLoadedOrStarted();
            ProfileManager.ResetViewedProfileToActive();
            UI.MainTabWindow_SpoilCheck.ResetStateForContextChange();
            SecretOptionsEngine.NotifyEffectiveOptionsChanged();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Deep.Look(ref LocalProfile, "localProfile");
            Scribe_Values.Look(ref LastGlobalMissedLetterTick, "lastGlobalMissedLetterTick", -1000000);
            Scribe_Collections.Look(ref lastMissedLetterTickBySecret, "lastMissedLetterTickBySecret", LookMode.Value, LookMode.Value, ref missedKeys, ref missedValues);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (lastMissedLetterTickBySecret == null)
                    lastMissedLetterTickBySecret = new Dictionary<string, int>(StringComparer.Ordinal);
                EnsureLocalProfileInitialized();
            }
        }
    }
}
