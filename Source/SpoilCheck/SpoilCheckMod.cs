using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using RimWorld;
using SpoilCheck.Compat;
using SpoilCheck.Core;
using SpoilCheck.Guides;
using SpoilCheck.Photo;
using SpoilCheck.Profiles;
using UnityEngine;
using Verse;

namespace SpoilCheck
{
    public sealed class SpoilCheckSettings : ModSettings
    {
        // Photo & Polaroid animation settings
        public bool EnablePhotoCapture = true;
        public bool EnablePolaroidAnimation = true;
        public bool PolaroidFixedPosition = false;
        public float PolaroidPresentationSeconds = 2.2f;
        public bool EnableColorDevelopment = true;
        public bool EnableFlash = true;
        public bool EnableSounds = true;
        public bool PlayAnimationWhilePaused = true;

        // Missed opportunity settings
        public bool EnableMissedOpportunityLetters = true;
        public SnarkLevel MissedSnarkLevel = SnarkLevel.Mysterious;
        public bool MissedUseSoberTone = false;
        public float MissedGlobalCooldownHours = 12f;
        public float MissedPerSecretCooldownDays = 5f;

        // Universal Guide loot frequency (0%..500%, default 100%)
        public float UniversalGuideLootFrequencyPercent = 100f;

        // Automated testing anti-spoiler settings (GABS / AI agents)
        public bool ShowAutomatedTestingSpoilerAlerts = true;
        public int AutomatedTestingAlertDurationSeconds = 5; // 5 or 10 seconds

        // Cross-session memory of already-shown compatibility warnings (keyed by mod + version pair)
        public List<string> DismissedCompatWarningKeys = new List<string>();

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref EnablePhotoCapture, "enablePhotoCapture", true);
            Scribe_Values.Look(ref EnablePolaroidAnimation, "enablePolaroidAnimation", true);
            Scribe_Values.Look(ref PolaroidFixedPosition, "polaroidFixedPosition", false);
            Scribe_Values.Look(ref PolaroidPresentationSeconds, "polaroidPresentationSeconds", 2.2f);
            Scribe_Values.Look(ref EnableColorDevelopment, "enableColorDevelopment", true);
            Scribe_Values.Look(ref EnableFlash, "enableFlash", true);
            Scribe_Values.Look(ref EnableSounds, "enableSounds", true);
            Scribe_Values.Look(ref PlayAnimationWhilePaused, "playAnimationWhilePaused", true);

            Scribe_Values.Look(ref EnableMissedOpportunityLetters, "enableMissedOpportunityLetters", true);
            Scribe_Values.Look(ref MissedSnarkLevel, "missedSnarkLevel", SnarkLevel.Mysterious);
            Scribe_Values.Look(ref MissedUseSoberTone, "missedUseSoberTone", false);
            Scribe_Values.Look(ref MissedGlobalCooldownHours, "missedGlobalCooldownHours", 12f);
            Scribe_Values.Look(ref MissedPerSecretCooldownDays, "missedPerSecretCooldownDays", 5f);
            Scribe_Values.Look(ref UniversalGuideLootFrequencyPercent, "universalGuideLootFrequencyPercent", 100f);
            UniversalGuideLootFrequencyPercent = Mathf.Clamp(UniversalGuideLootFrequencyPercent, 0f, 500f);
            Scribe_Values.Look(ref ShowAutomatedTestingSpoilerAlerts, "showAutomatedTestingSpoilerAlerts", true);
            Scribe_Values.Look(ref AutomatedTestingAlertDurationSeconds, "automatedTestingAlertDurationSeconds", 5);
            AutomatedTestingAlertDurationSeconds = AutomatedTestingAlertDurationSeconds >= 10 ? 10 : 5;
            Scribe_Collections.Look(ref DismissedCompatWarningKeys, "dismissedCompatWarningKeys", LookMode.Value);
            DismissedCompatWarningKeys ??= new List<string>();
        }
    }

    public sealed class SpoilCheckMod : Mod
    {
        public static SpoilCheckSettings Settings { get; private set; }
        public static bool IsInitialized { get; private set; }

        private Vector2 settingsScroll;
        private float lastSettingsViewHeight = 760f;
        private PhotoDiskStats cachedPhotoStats;
        private float lastPhotoStatsRefreshTime = -100f;

        public SpoilCheckMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<SpoilCheckSettings>();
            var harmony = new Harmony("Laurient.SpoilCheck");
            harmony.PatchAll();

            ProfileManager.EnsureGlobalLoaded();
            IsInitialized = true;
            Log.Message("[SpoilCheck] Initialized API v1.2 for RimWorld 1.7 / Waylith.");
        }

        public override string SettingsCategory() => "Spoil Check";

        public override void WriteSettings()
        {
            base.WriteSettings();
            if (Settings != null)
            {
                UniversalGuideLootController.ApplyFrequencyPercent(Settings.UniversalGuideLootFrequencyPercent);
            }
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            if (Time.realtimeSinceStartup - lastPhotoStatsRefreshTime > 2.0f)
            {
                cachedPhotoStats = PhotoStorage.ComputeDiskStats();
                lastPhotoStatsRefreshTime = Time.realtimeSinceStartup;
            }

            float viewWidth = inRect.width - 18f;
            float contentHeight = Mathf.Max(inRect.height, lastSettingsViewHeight);
            Rect viewRect = new Rect(0f, 0f, viewWidth, contentHeight);
            Widgets.BeginScrollView(inRect, ref settingsScroll, viewRect);
            var listing = new Listing_Standard();
            // Use an unconstrained vertical rect so Listing_Standard never wraps into a second off-screen column
            // before we measure its true total CurHeight for the ScrollView!
            listing.Begin(new Rect(0f, 0f, viewWidth, 100000f));

            // Section 1: Photography & Polaroid Animation
            listing.Label("SpoilCheck_Settings_SectionPhoto".Translate().Resolve());
            listing.GapLine(4f);
            listing.CheckboxLabeled("SpoilCheck_Settings_EnablePhotoCapture".Translate().Resolve(), ref Settings.EnablePhotoCapture);
            listing.CheckboxLabeled("SpoilCheck_Settings_EnablePolaroidAnim".Translate().Resolve(), ref Settings.EnablePolaroidAnimation);
            listing.CheckboxLabeled("SpoilCheck_Settings_PolaroidFixedPos".Translate().Resolve(), ref Settings.PolaroidFixedPosition);
            listing.CheckboxLabeled("SpoilCheck_Settings_EnableColorDev".Translate().Resolve(), ref Settings.EnableColorDevelopment);
            listing.CheckboxLabeled("SpoilCheck_Settings_EnableFlash".Translate().Resolve(), ref Settings.EnableFlash);
            listing.CheckboxLabeled("SpoilCheck_Settings_EnableSounds".Translate().Resolve(), ref Settings.EnableSounds);
            listing.CheckboxLabeled("SpoilCheck_Settings_PlayWhilePaused".Translate().Resolve(), ref Settings.PlayAnimationWhilePaused);

            listing.Label("SpoilCheck_Settings_PresentationDuration".Translate(Settings.PolaroidPresentationSeconds.ToString("0.0")).Resolve());
            Settings.PolaroidPresentationSeconds = listing.Slider(Settings.PolaroidPresentationSeconds, 0.5f, 5.0f);

            // Photo disk statistics & Open folder button (NO automatic deletion of orphan photos in V1)
            listing.Gap(6f);
            string statsLine = "SpoilCheck_Settings_PhotoDiskStats".Translate(
                cachedPhotoStats.PhotoCount,
                PhotoStorage.FormatBytes(cachedPhotoStats.TotalBytes)).Resolve();
            listing.Label(statsLine);
            if (listing.ButtonText("SpoilCheck_Settings_OpenPhotosFolder".Translate().Resolve()))
            {
                PhotoStorage.OpenPhotosFolder();
            }

            listing.Gap(12f);

            // Section 2: Missed Opportunity Letters
            listing.Label("SpoilCheck_Settings_SectionMissed".Translate().Resolve());
            listing.GapLine(4f);
            listing.CheckboxLabeled("SpoilCheck_Settings_EnableMissed".Translate().Resolve(), ref Settings.EnableMissedOpportunityLetters);
            listing.CheckboxLabeled("SpoilCheck_Settings_MissedSober".Translate().Resolve(), ref Settings.MissedUseSoberTone);

            if (listing.ButtonText("SpoilCheck_Settings_SnarkLevel".Translate(GetSnarkLabel(Settings.MissedSnarkLevel)).Resolve()))
            {
                var opts = new System.Collections.Generic.List<FloatMenuOption>();
                foreach (SnarkLevel lvl in Enum.GetValues(typeof(SnarkLevel)))
                {
                    var captured = lvl;
                    opts.Add(new FloatMenuOption(GetSnarkLabel(captured), () => Settings.MissedSnarkLevel = captured));
                }
                Find.WindowStack.Add(new FloatMenu(opts));
            }

            listing.Label("SpoilCheck_Settings_MissedGlobalCooldown".Translate(Settings.MissedGlobalCooldownHours.ToString("0.#")).Resolve());
            Settings.MissedGlobalCooldownHours = listing.Slider(Settings.MissedGlobalCooldownHours, 0f, 72f);

            listing.Label("SpoilCheck_Settings_MissedPerSecretCooldown".Translate(Settings.MissedPerSecretCooldownDays.ToString("0.#")).Resolve());
            Settings.MissedPerSecretCooldownDays = listing.Slider(Settings.MissedPerSecretCooldownDays, 0f, 30f);

            listing.Gap(12f);

            // Section 3: Universal Field Guide Loot Frequency (0%..500%, default 100%)
            listing.Label("SpoilCheck_Settings_SectionGuides".Translate().Resolve());
            listing.GapLine(4f);
            float roundedFreq = Mathf.Round(Settings.UniversalGuideLootFrequencyPercent / 5f) * 5f;
            string freqFormatted = "SpoilCheck_Format_Percent".Translate(roundedFreq.ToString("0", CultureInfo.CurrentCulture)).Resolve();
            listing.Label(
                "SpoilCheck_Settings_GuideLootFrequency".Translate(freqFormatted).Resolve(),
                tooltip: "SpoilCheck_Settings_GuideLootFrequencyTip".Translate().Resolve());
            float nextFreq = Mathf.Round(listing.Slider(roundedFreq, 0f, 500f) / 5f) * 5f;
            if (Mathf.Abs(nextFreq - Settings.UniversalGuideLootFrequencyPercent) > 0.01f)
            {
                Settings.UniversalGuideLootFrequencyPercent = nextFreq;
                UniversalGuideLootController.ApplyFrequencyPercent(nextFreq);
            }

            listing.Gap(12f);

            // Section 4: Automated Testing (GABS / AI Agents)
            listing.Label("SpoilCheck_Settings_SectionAutomatedTesting".Translate().Resolve());
            listing.GapLine(4f);
            listing.CheckboxLabeled(
                "SpoilCheck_Settings_ShowSpoilerAlerts".Translate().Resolve(),
                ref Settings.ShowAutomatedTestingSpoilerAlerts);

            if (Settings.ShowAutomatedTestingSpoilerAlerts)
            {
                Rect durRow = listing.GetRect(28f);
                float labelW = Mathf.Max(220f, durRow.width * 0.52f);
                Rect labelRect = new Rect(durRow.x, durRow.y, labelW, durRow.height);
                Rect btn5Rect = new Rect(labelRect.xMax + 8f, durRow.y, 96f, durRow.height);
                Rect btn10Rect = new Rect(btn5Rect.xMax + 8f, durRow.y, 104f, durRow.height);

                var prevAnchor = Text.Anchor;
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(labelRect, "SpoilCheck_Settings_AlertDuration".Translate().Resolve());
                Text.Anchor = prevAnchor;

                bool isFive = Settings.AutomatedTestingAlertDurationSeconds != 10;
                if (Widgets.RadioButtonLabeled(btn5Rect, "SpoilCheck_Settings_AlertDuration_5s".Translate().Resolve(), isFive))
                    Settings.AutomatedTestingAlertDurationSeconds = 5;
                if (Widgets.RadioButtonLabeled(btn10Rect, "SpoilCheck_Settings_AlertDuration_10s".Translate().Resolve(), !isFive))
                    Settings.AutomatedTestingAlertDurationSeconds = 10;
                listing.Gap(listing.verticalSpacing);
            }

            listing.Gap(12f);

            // Section 5: Third-Party Mod Compatibility Diagnostics
            listing.Label("SpoilCheck_Settings_SectionCompat".Translate().Resolve());
            listing.GapLine(4f);
            var compatEntries = ModCompatibilityManager.GetAllEntriesSorted();
            int problematicCount = compatEntries.Count(e => e.IsProblematic);
            int compatibleCount = compatEntries.Count - problematicCount;
            listing.Label("SpoilCheck_Compat_Summary".Translate(compatibleCount, problematicCount).Resolve());

            if (listing.ButtonText("SpoilCheck_Compat_CopyDiagnostic".Translate().Resolve()))
            {
                GUIUtility.systemCopyBuffer = ModCompatibilityManager.BuildSanitizedDiagnosticReport();
                Messages.Message("SpoilCheck_Compat_CopiedToast".Translate().Resolve(), MessageTypeDefOf.TaskCompletion, historical: false);
            }

            if (Settings.DismissedCompatWarningKeys != null && Settings.DismissedCompatWarningKeys.Count > 0)
            {
                if (listing.ButtonText("SpoilCheck_Compat_ResetDismissed".Translate(Settings.DismissedCompatWarningKeys.Count).Resolve()))
                {
                    ModCompatibilityManager.ResetDismissedWarnings(persistSettings: true);
                    Messages.Message("SpoilCheck_Compat_ResetDismissedToast".Translate().Resolve(), MessageTypeDefOf.TaskCompletion, historical: false);
                }
            }

            listing.Gap(6f);
            if (compatEntries.Count == 0)
            {
                GUI.color = new Color(0.75f, 0.75f, 0.75f);
                listing.Label("SpoilCheck_Compat_NoneDetected".Translate().Resolve());
                GUI.color = Color.white;
            }
            else
            {
                for (int i = 0; i < compatEntries.Count; i++)
                {
                    Dialog_SpoilCheckCompatibility.DrawCompatEntryCard(listing, compatEntries[i]);
                    listing.Gap(4f);
                }
            }

            lastSettingsViewHeight = listing.CurHeight + 24f;
            listing.End();
            Widgets.EndScrollView();
        }

        private static string GetSnarkLabel(SnarkLevel lvl) => lvl switch
        {
            SnarkLevel.Ruthless => "SpoilCheck_Snark_Ruthless".Translate().Resolve(),
            SnarkLevel.Mysterious => "SpoilCheck_Snark_Mysterious".Translate().Resolve(),
            SnarkLevel.Compassionate => "SpoilCheck_Snark_Compassionate".Translate().Resolve(),
            SnarkLevel.Generous => "SpoilCheck_Snark_Generous".Translate().Resolve(),
            _ => lvl.ToString()
        };
    }
}
