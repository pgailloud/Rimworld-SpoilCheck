using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RimWorld;
using SpoilCheck.Core;
using SpoilCheck.Profiles;
using SpoilCheck.Testing;
using UnityEngine;
using Verse;

namespace SpoilCheck.Options
{
    public static class SecretOptionsEngine
    {
        public static event Action OnEffectiveOptionsChanged;

        // Transient UI-session snapshot of standalone ModSettings values reported by compatible mods
        // (strictly in-memory, NEVER auto-imported and NEVER persisted onto profiles or standalone settings).
        private static readonly Dictionary<string, string> reportedStandaloneValues =
            new Dictionary<string, string>(StringComparer.Ordinal);

        public static void NotifyEffectiveOptionsChanged()
        {
            OnEffectiveOptionsChanged?.Invoke();
        }

        public static void ClearReportedStandaloneValuesForQA()
        {
            reportedStandaloneValues.Clear();
        }

        public static bool ConfigureOptionMetadata(
            string optionId,
            bool hasRange,
            float minValue,
            float maxValue,
            float step,
            FloatDisplayMode displayMode)
        {
            var opt = SecretRegistry.TryGetOption(optionId);
            if (opt == null)
                return false;

            if (hasRange && (float.IsNaN(minValue) || float.IsInfinity(minValue) || float.IsNaN(maxValue) || float.IsInfinity(maxValue)))
                return false;
            if (float.IsNaN(step) || float.IsInfinity(step))
                step = 0f;

            if (hasRange && minValue > maxValue)
            {
                float tmp = minValue;
                minValue = maxValue;
                maxValue = tmp;
            }

            opt.HasRange = hasRange;
            opt.MinValue = minValue;
            opt.MaxValue = maxValue;
            opt.Step = Mathf.Max(0f, step);
            opt.DisplayMode = Enum.IsDefined(typeof(FloatDisplayMode), displayMode) ? displayMode : FloatDisplayMode.Raw;
            return true;
        }

        public static void ReportStandaloneOptionValue(string optionId, string serializedStandaloneValue)
        {
            if (string.IsNullOrEmpty(optionId))
                return;
            if (serializedStandaloneValue == null)
                reportedStandaloneValues.Remove(optionId);
            else
                reportedStandaloneValues[optionId] = serializedStandaloneValue;
        }

        public static bool IsOptionUnlocked(SecretOptionDefinition opt, SecretProfile profile = null)
        {
            if (opt == null)
                return false;
            var target = profile ?? ProfileManager.ActiveGameplayProfile;
            if (target == null)
                return false;

            if (opt.RequiredSecretIds == null || opt.RequiredSecretIds.Count == 0)
                return true;

            for (int i = 0; i < opt.RequiredSecretIds.Count; i++)
            {
                var rec = target.TryGetRecord(opt.RequiredSecretIds[i]);
                // Hint alone is NOT sufficient: must be NaturallyDiscovered or VoluntarilySpoiled
                if (rec == null || !rec.IsKnownForOptions)
                    return false;
            }
            return true;
        }

        public static bool IsOptionUnlocked(string optionId, SecretProfile profile = null)
        {
            return IsOptionUnlocked(SecretRegistry.TryGetOption(optionId), profile);
        }

        public static T GetEffectiveValue<T>(string optionId, T fallbackDefault = default)
        {
            var opt = SecretRegistry.TryGetOption(optionId);
            T modDefault = opt != null && opt.DefaultValue is T typedDef ? typedDef : fallbackDefault;

            var active = ProfileManager.ActiveGameplayProfile;
            if (opt == null || active == null)
                return modDefault;

            // Rule: while hidden in the governing profile, simulation ALWAYS uses mod default!
            if (!IsOptionUnlocked(opt, active))
                return modDefault;

            if (!active.TryGetOptionRaw(optionId, out var raw) || raw == null)
                return modDefault;

            if (TryDeserialize<T>(raw, out var parsed))
                return SanitizeTypedValue(opt, parsed);

            return modDefault;
        }

        /// <summary>
        /// V1.1 / API v1.2: Strictly validated setter for already-unlocked options.
        /// Re-validates active profile, unlocked state, declared ValueType, finite float, declared bounds and step.
        /// Never modifies locked options, other profiles, or standalone settings.
        /// </summary>
        public static bool TrySetUnlockedValue<T>(string optionId, T value, SecretProfile profile = null)
        {
            if (SpoilCheckTestSessionManager.IsDiscoverySuppressed)
                return false;

            var opt = SecretRegistry.TryGetOption(optionId);
            var target = profile ?? ProfileManager.ActiveGameplayProfile;
            if (opt == null || target == null)
                return false;

            // Strict unlock gate
            if (!IsOptionUnlocked(opt, target))
                return false;

            // Strict declared ValueType check
            if (opt.ValueType != null && opt.ValueType != typeof(T))
                return false;

            if (value is float fCheck && (float.IsNaN(fCheck) || float.IsInfinity(fCheck)))
                return false;

            T sanitized = SanitizeTypedValue(opt, value);
            target.SetOptionRaw(optionId, Serialize(sanitized));
            ProfileManager.NotifyProfileMutated(target);
            return true;
        }

        public static void SetCustomValue<T>(string optionId, T value, SecretProfile profile = null)
        {
            TrySetUnlockedValue(optionId, value, profile);
        }

        public static void ResetCustomValue(string optionId, SecretProfile profile = null)
        {
            if (SpoilCheckTestSessionManager.IsDiscoverySuppressed)
                return;

            var target = profile ?? ProfileManager.ActiveGameplayProfile;
            if (target == null)
                return;
            target.SetOptionRaw(optionId, null);
            ProfileManager.NotifyProfileMutated(target);
        }

        /// <summary>
        /// V1.1 / API v1.2: Resets a single already-unlocked option to mod default in the active profile.
        /// Returns false without mutating anything if the option is unknown or still locked.
        /// </summary>
        public static bool ResetUnlockedOption(string optionId, SecretProfile profile = null)
        {
            if (SpoilCheckTestSessionManager.IsDiscoverySuppressed)
                return false;

            var opt = SecretRegistry.TryGetOption(optionId);
            var target = profile ?? ProfileManager.ActiveGameplayProfile;
            if (opt == null || target == null || !IsOptionUnlocked(opt, target))
                return false;

            bool hadCustom = target.TryGetOptionRaw(optionId, out var raw) && raw != null;
            if (hadCustom)
            {
                target.SetOptionRaw(optionId, null);
                ProfileManager.NotifyProfileMutated(target);
            }
            return true;
        }

        /// <summary>
        /// V1.1 / API v1.2: Resets all already-unlocked secret options of a mod to their mod defaults
        /// in the active profile. Strictly skips locked options and never alters standalone settings or other profiles.
        /// Returns the number of unlocked options processed/reset.
        /// </summary>
        public static int ResetUnlockedOptionsForMod(string modPackageId, SecretProfile profile = null)
        {
            if (SpoilCheckTestSessionManager.IsDiscoverySuppressed)
                return 0;

            var target = profile ?? ProfileManager.ActiveGameplayProfile;
            if (target == null || string.IsNullOrWhiteSpace(modPackageId))
                return 0;

            int unlockedResetCount = 0;
            bool anyMutated = false;
            foreach (var opt in SecretRegistry.GetOptionsForMod(modPackageId))
            {
                if (!IsOptionUnlocked(opt, target))
                    continue;
                unlockedResetCount++;
                if (target.TryGetOptionRaw(opt.OptionId, out var raw) && raw != null)
                {
                    target.SetOptionRaw(opt.OptionId, null);
                    anyMutated = true;
                }
            }

            if (anyMutated)
                ProfileManager.NotifyProfileMutated(target);
            return unlockedResetCount;
        }

        /// <summary>
        /// Re-validates the live active profile, unlocked state, declared ValueType, bounds, and step,
        /// then imports a reported standalone serialized value for a single option.
        /// </summary>
        public static bool TryImportStandaloneOption(string optionId, string serializedStandaloneValue = null, SecretProfile profile = null)
        {
            var opt = SecretRegistry.TryGetOption(optionId);
            var target = profile ?? ProfileManager.ActiveGameplayProfile;
            if (opt == null || target == null || !IsOptionUnlocked(opt, target))
                return false;

            string raw = serializedStandaloneValue;
            if (raw == null && !reportedStandaloneValues.TryGetValue(optionId, out raw))
                return false;
            if (raw == null)
                return false;

            if (opt.ValueType == typeof(bool) && TryDeserialize<bool>(raw, out bool b))
                return TrySetUnlockedValue(optionId, b, target);
            if (opt.ValueType == typeof(int) && TryDeserialize<int>(raw, out int i))
                return TrySetUnlockedValue(optionId, i, target);
            if (opt.ValueType == typeof(float) && TryDeserialize<float>(raw, out float f))
                return TrySetUnlockedValue(optionId, f, target);
            if (opt.ValueType == typeof(string))
                return TrySetUnlockedValue(optionId, raw, target);

            return false;
        }

        /// <summary>
        /// Re-validates the live active profile and imports all currently-unlocked options of a mod
        /// that have no custom Spoil Check value yet and whose reported standalone value differs from default.
        /// </summary>
        public static int ImportUnlockedStandaloneOptionsForMod(string modPackageId, SecretProfile profile = null)
        {
            var target = profile ?? ProfileManager.ActiveGameplayProfile;
            if (target == null || string.IsNullOrWhiteSpace(modPackageId))
                return 0;

            int imported = 0;
            foreach (var opt in SecretRegistry.GetOptionsForMod(modPackageId))
            {
                if (!IsOptionUnlocked(opt, target))
                    continue;
                if (target.TryGetOptionRaw(opt.OptionId, out var existing) && existing != null)
                    continue;
                if (!reportedStandaloneValues.TryGetValue(opt.OptionId, out var rawStandalone))
                    continue;
                if (!StandaloneDiffersFromDefault(opt, rawStandalone))
                    continue;

                if (TryImportStandaloneOption(opt.OptionId, rawStandalone, target))
                    imported++;
            }
            return imported;
        }

        public static bool HasLockedStandaloneCustomizations(string modPackageId, SecretProfile profile = null)
        {
            var target = profile ?? ProfileManager.ActiveGameplayProfile;
            if (target == null || string.IsNullOrWhiteSpace(modPackageId))
                return false;

            foreach (var opt in SecretRegistry.GetOptionsForMod(modPackageId))
            {
                if (IsOptionUnlocked(opt, target))
                    continue;
                if (reportedStandaloneValues.TryGetValue(opt.OptionId, out var raw) && StandaloneDiffersFromDefault(opt, raw))
                    return true;
            }
            return false;
        }

        public static int CountImportableUnlockedStandaloneOptions(string modPackageId, SecretProfile profile = null)
        {
            var target = profile ?? ProfileManager.ActiveGameplayProfile;
            if (target == null || string.IsNullOrWhiteSpace(modPackageId))
                return 0;

            int count = 0;
            foreach (var opt in SecretRegistry.GetOptionsForMod(modPackageId))
            {
                if (!IsOptionUnlocked(opt, target))
                    continue;
                if (target.TryGetOptionRaw(opt.OptionId, out var existing) && existing != null)
                    continue;
                if (reportedStandaloneValues.TryGetValue(opt.OptionId, out var raw) && StandaloneDiffersFromDefault(opt, raw))
                    count++;
            }
            return count;
        }

        /// <summary>
        /// Returns the exact set of not-yet-known secret IDs (no duplicates) that would become Spoiled!
        /// if the specified options were revealed in the target profile.
        /// </summary>
        public static HashSet<string> GetUnknownSecretsForOptions(IEnumerable<string> optionIds, SecretProfile profile = null)
        {
            var result = new HashSet<string>(StringComparer.Ordinal);
            var target = profile ?? ProfileManager.ActiveGameplayProfile;
            if (optionIds == null || target == null)
                return result;

            foreach (var optId in optionIds)
            {
                var opt = SecretRegistry.TryGetOption(optId);
                if (opt?.RequiredSecretIds == null)
                    continue;
                for (int i = 0; i < opt.RequiredSecretIds.Count; i++)
                {
                    var sid = opt.RequiredSecretIds[i];
                    var rec = target.TryGetRecord(sid);
                    if (rec == null || !rec.IsKnownForOptions)
                        result.Add(sid);
                }
            }
            return result;
        }

        public static int RevealOptionsAsSpoiled(IEnumerable<string> optionIds, SecretProfile profile = null)
        {
            if (SpoilCheckTestSessionManager.IsDiscoverySuppressed)
                return 0;

            var target = profile ?? ProfileManager.ActiveGameplayProfile;
            if (target == null)
                return 0;

            var toSpoil = GetUnknownSecretsForOptions(optionIds, target);
            int spoiledCount = 0;
            foreach (var sid in toSpoil)
            {
                var rec = target.GetOrCreateRecord(sid);
                if (rec != null && !rec.NaturallyDiscovered && !rec.VoluntarilySpoiled)
                {
                    rec.VoluntarilySpoiled = true;
                    spoiledCount++;
                }
            }

            if (spoiledCount > 0)
                ProfileManager.NotifyProfileMutated(target);
            return spoiledCount;
        }

        public static string Serialize(object val)
        {
            if (val == null) return string.Empty;
            if (val is bool b) return b ? "true" : "false";
            if (val is float f) return f.ToString("R", CultureInfo.InvariantCulture);
            if (val is double d) return d.ToString("R", CultureInfo.InvariantCulture);
            if (val is int i) return i.ToString(CultureInfo.InvariantCulture);
            return Convert.ToString(val, CultureInfo.InvariantCulture) ?? string.Empty;
        }

        public static bool TryDeserialize<T>(string raw, out T value)
        {
            value = default;
            if (raw == null) return false;
            var t = typeof(T);
            try
            {
                if (t == typeof(bool) && bool.TryParse(raw, out bool b))
                {
                    value = (T)(object)b;
                    return true;
                }
                if (t == typeof(int) && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i))
                {
                    value = (T)(object)i;
                    return true;
                }
                if (t == typeof(float) && float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) && !float.IsNaN(f) && !float.IsInfinity(f))
                {
                    value = (T)(object)f;
                    return true;
                }
                if (t == typeof(string))
                {
                    value = (T)(object)raw;
                    return true;
                }
                if (t.IsEnum)
                {
                    value = (T)Enum.Parse(t, raw, ignoreCase: true);
                    return true;
                }
            }
            catch
            {
                // Fall back to default
            }
            return false;
        }

        public static string FormatFloatLocalized(float value, FloatDisplayMode mode, string format = "0.#", string suffix = "")
        {
            string fmt = string.IsNullOrEmpty(format) ? "0.#" : format;
            var culture = CultureInfo.CurrentCulture;
            switch (mode)
            {
                case FloatDisplayMode.PercentRatio:
                    return FormatKeyedOrFallback("SpoilCheck_Format_Percent", "{0}%", (value * 100f).ToString(fmt, culture));
                case FloatDisplayMode.PercentDirect:
                    return FormatKeyedOrFallback("SpoilCheck_Format_Percent", "{0}%", value.ToString(fmt, culture));
                case FloatDisplayMode.Multiplier:
                    return FormatKeyedOrFallback("SpoilCheck_Format_Multiplier", "{0}x", value.ToString(fmt, culture));
                default:
                    if (string.Equals(suffix, "%", StringComparison.Ordinal))
                        return FormatKeyedOrFallback("SpoilCheck_Format_Percent", "{0}%", value.ToString(fmt, culture));
                    return value.ToString(fmt, culture) + (suffix ?? string.Empty);
            }
        }

        public static string FormatIntLocalized(int value, string suffix = "")
        {
            string num = value.ToString(CultureInfo.CurrentCulture);
            if (string.Equals(suffix, "%", StringComparison.Ordinal))
                return FormatKeyedOrFallback("SpoilCheck_Format_Percent", "{0}%", num);
            return num + (suffix ?? string.Empty);
        }

        public static string FormatLabelValue(string label, string formattedValue)
        {
            return FormatKeyedOrFallback("SpoilCheck_Format_OptionLabelValue", "{0}: {1}", label ?? string.Empty, formattedValue ?? string.Empty);
        }

        /// <summary>
        /// Reusable ModSettings UI helper: draws a context banner (Colony Profile vs Main Menu Global Profile),
        /// a grouped checkbox to reveal all secret options of a mod, a sober non-revealing notice when locked options
        /// have differing standalone customizations, and an optional grouped voluntary import button when >= 2 unlocked
        /// options can be imported from standalone settings.
        /// </summary>
        public static void DrawModSecretOptionsHeader(Listing_Standard listing, string modPackageId)
        {
            if (listing == null || string.IsNullOrEmpty(modPackageId))
                return;

            var profile = ProfileManager.ActiveGameplayProfile;
            var options = SecretRegistry.GetOptionsForMod(modPackageId).ToList();
            if (options.Count == 0 || profile == null)
                return;

            string scopeText = ProfileManager.HasLocalGame
                ? "SpoilCheck_Settings_ProfileBanner_Local".Translate(profile.ProfileName).Resolve()
                : "SpoilCheck_Settings_ProfileBanner_MainMenu".Translate(profile.ProfileName).Resolve();

            var prevColor = GUI.color;
            GUI.color = new Color(0.85f, 0.90f, 0.98f);
            listing.Label(scopeText);
            GUI.color = prevColor;

            // Sober non-revealing notice when locked options have customized standalone settings held at default
            if (HasLockedStandaloneCustomizations(modPackageId, profile))
            {
                GUI.color = new Color(0.95f, 0.87f, 0.65f);
                listing.Label("SpoilCheck_Settings_StandaloneLockedNotice".Translate().Resolve());
                GUI.color = prevColor;
            }

            var allOptionIds = options.Select(o => o.OptionId).ToList();
            var unknownSecrets = GetUnknownSecretsForOptions(allOptionIds, profile);
            bool allUnlocked = unknownSecrets.Count == 0;

            bool checkState = allUnlocked;
            string label = allUnlocked
                ? "SpoilCheck_Settings_AllSecretOptionsVisible".Translate().Resolve()
                : "SpoilCheck_Settings_RevealAllSecretOptions".Translate(unknownSecrets.Count).Resolve();

            Rect row = listing.GetRect(Text.LineHeight + 4f);
            bool clickedCheck = checkState;
            Widgets.CheckboxLabeled(row, label, ref clickedCheck, disabled: allUnlocked);

            if (!allUnlocked && clickedCheck)
            {
                int count = unknownSecrets.Count;
                string confirmMsg = "SpoilCheck_Settings_ConfirmRevealGroup".Translate(count, profile.ProfileName).Resolve();
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                    confirmMsg,
                    () =>
                    {
                        var liveProfile = ProfileManager.ActiveGameplayProfile;
                        if (liveProfile != null)
                            RevealOptionsAsSpoiled(allOptionIds, liveProfile);
                    },
                    destructive: true,
                    title: "SpoilCheck_ConfirmSpoilerTitle".Translate().Resolve()));
            }

            // Voluntary grouped standalone import button when >= 2 already-unlocked options can be imported
            int importableCount = CountImportableUnlockedStandaloneOptions(modPackageId, profile);
            if (importableCount >= 2)
            {
                if (listing.ButtonText("SpoilCheck_Settings_ImportStandaloneGroup".Translate(importableCount).Resolve()))
                {
                    string modIdCaptured = modPackageId;
                    string body = "SpoilCheck_Settings_ConfirmImportGroupBody".Translate(importableCount, profile.ProfileName).Resolve();
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                        body,
                        () =>
                        {
                            // Re-validate live active profile, unlocked state, and bounds at confirmation time!
                            var liveProfile = ProfileManager.ActiveGameplayProfile;
                            if (liveProfile == null)
                                return;
                            int imported = ImportUnlockedStandaloneOptionsForMod(modIdCaptured, liveProfile);
                            if (imported > 0)
                            {
                                Messages.Message(
                                    "SpoilCheck_Settings_ImportDone".Translate(imported, liveProfile.ProfileName).Resolve(),
                                    MessageTypeDefOf.TaskCompletion,
                                    historical: false);
                            }
                        },
                        destructive: false,
                        title: "SpoilCheck_Settings_ConfirmImportGroupTitle".Translate().Resolve()));
                }
            }

            listing.Gap(4f);
        }

        public static void DrawBoolSecretOption(Listing_Standard listing, string optionId)
        {
            DrawBoolSecretOptionInternal(listing, optionId, hasStandalone: false, standaloneValue: false);
        }

        public static void DrawBoolSecretOptionV12(Listing_Standard listing, string optionId, bool standaloneValue)
        {
            ReportStandaloneOptionValue(optionId, Serialize(standaloneValue));
            DrawBoolSecretOptionInternal(listing, optionId, hasStandalone: true, standaloneValue: standaloneValue);
        }

        private static void DrawBoolSecretOptionInternal(Listing_Standard listing, string optionId, bool hasStandalone, bool standaloneValue)
        {
            var opt = SecretRegistry.TryGetOption(optionId);
            if (opt == null || listing == null)
                return;

            var profile = ProfileManager.ActiveGameplayProfile;
            if (!IsOptionUnlocked(opt, profile))
            {
                DrawLockedOptionRow(listing, opt, profile);
                return;
            }

            bool current = GetEffectiveValue<bool>(optionId);
            bool next = current;
            string tip = opt.GetTooltip();

            bool canImport = hasStandalone &&
                             profile != null &&
                             (!profile.TryGetOptionRaw(optionId, out var raw) || raw == null) &&
                             StandaloneDiffersFromDefault(opt, Serialize(standaloneValue));

            if (!canImport)
            {
                listing.CheckboxLabeled(opt.GetLabel(), ref next, string.IsNullOrEmpty(tip) ? null : tip);
            }
            else
            {
                Rect row = listing.GetRect(Text.LineHeight + 4f);
                string importLabel = "SpoilCheck_Settings_ImportStandaloneSingle".Translate(standaloneValue ? "Yes".Translate().Resolve() : "No".Translate().Resolve()).Resolve();
                float btnW = Mathf.Clamp(Text.CalcSize(importLabel).x + 18f, 96f, 180f);
                Rect checkRect = new Rect(row.x, row.y, row.width - btnW - 8f, row.height);
                Rect btnRect = new Rect(row.xMax - btnW, row.y + 1f, btnW, row.height - 2f);

                if (!string.IsNullOrEmpty(tip))
                    TooltipHandler.TipRegion(checkRect, tip);
                Widgets.CheckboxLabeled(checkRect, opt.GetLabel(), ref next);

                TooltipHandler.TipRegion(btnRect, "SpoilCheck_Settings_ImportStandaloneSingleTip".Translate().Resolve());
                if (Widgets.ButtonText(btnRect, importLabel))
                {
                    TryImportStandaloneOption(optionId, Serialize(standaloneValue));
                }
            }

            if (next != current)
                TrySetUnlockedValue(optionId, next, profile);
        }

        public static void DrawFloatSecretOption(Listing_Standard listing, string optionId, float min, float max, string format = "0.#", string suffix = "")
        {
            DrawFloatSecretOptionInternal(listing, optionId, hasStandalone: false, standaloneValue: 0f, min, max, step: 0f, useExplicitDisplayMode: false, FloatDisplayMode.Raw, format, suffix);
        }

        public static void DrawFloatSecretOptionV12(
            Listing_Standard listing,
            string optionId,
            float standaloneValue,
            float min,
            float max,
            float step,
            FloatDisplayMode displayMode,
            string format,
            string suffix)
        {
            DrawFloatSecretOptionV12(listing, optionId, standaloneValue, min, max, step, useExplicitDisplayMode: true, displayMode, format, suffix);
        }

        public static void DrawFloatSecretOptionV12(
            Listing_Standard listing,
            string optionId,
            float standaloneValue,
            float min,
            float max,
            float step,
            bool useExplicitDisplayMode,
            FloatDisplayMode displayMode,
            string format,
            string suffix)
        {
            ReportStandaloneOptionValue(optionId, Serialize(standaloneValue));
            DrawFloatSecretOptionInternal(listing, optionId, hasStandalone: true, standaloneValue: standaloneValue, min, max, step, useExplicitDisplayMode, displayMode, format, suffix);
        }

        private static void DrawFloatSecretOptionInternal(
            Listing_Standard listing,
            string optionId,
            bool hasStandalone,
            float standaloneValue,
            float min,
            float max,
            float step,
            bool useExplicitDisplayMode,
            FloatDisplayMode explicitDisplayMode,
            string format,
            string suffix)
        {
            var opt = SecretRegistry.TryGetOption(optionId);
            if (opt == null || listing == null)
                return;

            var profile = ProfileManager.ActiveGameplayProfile;
            if (!IsOptionUnlocked(opt, profile))
            {
                DrawLockedOptionRow(listing, opt, profile);
                return;
            }

            float effMin = opt.HasRange ? Mathf.Max(min, opt.MinValue) : min;
            float effMax = opt.HasRange ? Mathf.Min(max, opt.MaxValue) : max;
            if (effMin > effMax)
            {
                effMin = min;
                effMax = max;
            }

            float effStep = step > 0f ? step : opt.Step;
            FloatDisplayMode mode = useExplicitDisplayMode ? explicitDisplayMode : opt.DisplayMode;

            float current = GetEffectiveValue<float>(optionId);
            string formatted = FormatFloatLocalized(current, mode, format, suffix);
            string labelLine = FormatLabelValue(opt.GetLabel(), formatted);
            string tip = opt.GetTooltip();

            bool canImport = hasStandalone &&
                             profile != null &&
                             (!profile.TryGetOptionRaw(optionId, out var raw) || raw == null) &&
                             StandaloneDiffersFromDefault(opt, Serialize(standaloneValue));

            if (!canImport)
            {
                listing.Label(labelLine, tooltip: string.IsNullOrEmpty(tip) ? null : tip);
            }
            else
            {
                float previewClamped = SnapAndClampFloat(standaloneValue, effMin, effMax, effStep);
                string importVal = FormatFloatLocalized(previewClamped, mode, format, suffix);
                string importLabel = "SpoilCheck_Settings_ImportStandaloneSingle".Translate(importVal).Resolve();
                float btnW = Mathf.Clamp(Text.CalcSize(importLabel).x + 18f, 96f, 200f);
                Rect row = listing.GetRect(Text.LineHeight + 2f);
                Rect lblRect = new Rect(row.x, row.y, row.width - btnW - 8f, row.height);
                Rect btnRect = new Rect(row.xMax - btnW, row.y, btnW, row.height);

                if (!string.IsNullOrEmpty(tip))
                    TooltipHandler.TipRegion(lblRect, tip);
                Widgets.Label(lblRect, labelLine);

                TooltipHandler.TipRegion(btnRect, "SpoilCheck_Settings_ImportStandaloneSingleTip".Translate().Resolve());
                if (Widgets.ButtonText(btnRect, importLabel))
                {
                    TryImportStandaloneOption(optionId, Serialize(previewClamped));
                }
            }

            float sliderVal = listing.Slider(Mathf.Clamp(current, effMin, effMax), effMin, effMax);
            float next = SnapAndClampFloat(sliderVal, effMin, effMax, effStep);
            if (Mathf.Abs(next - current) > 0.0001f)
                TrySetUnlockedValue(optionId, next, profile);
        }

        public static void DrawIntSecretOption(Listing_Standard listing, string optionId, int min, int max, string suffix = "")
        {
            DrawIntSecretOptionInternal(listing, optionId, hasStandalone: false, standaloneValue: 0, min, max, step: 1, suffix);
        }

        public static void DrawIntSecretOptionV12(
            Listing_Standard listing,
            string optionId,
            int standaloneValue,
            int min,
            int max,
            int step,
            string suffix)
        {
            ReportStandaloneOptionValue(optionId, Serialize(standaloneValue));
            DrawIntSecretOptionInternal(listing, optionId, hasStandalone: true, standaloneValue: standaloneValue, min, max, step, suffix);
        }

        private static void DrawIntSecretOptionInternal(
            Listing_Standard listing,
            string optionId,
            bool hasStandalone,
            int standaloneValue,
            int min,
            int max,
            int step,
            string suffix)
        {
            var opt = SecretRegistry.TryGetOption(optionId);
            if (opt == null || listing == null)
                return;

            var profile = ProfileManager.ActiveGameplayProfile;
            if (!IsOptionUnlocked(opt, profile))
            {
                DrawLockedOptionRow(listing, opt, profile);
                return;
            }

            int effMin = opt.HasRange ? Mathf.Max(min, Mathf.RoundToInt(opt.MinValue)) : min;
            int effMax = opt.HasRange ? Mathf.Min(max, Mathf.RoundToInt(opt.MaxValue)) : max;
            if (effMin > effMax)
            {
                effMin = min;
                effMax = max;
            }

            int effStep = step > 1 ? step : (opt.Step >= 1f ? Mathf.RoundToInt(opt.Step) : 1);

            int current = GetEffectiveValue<int>(optionId);
            string formatted = FormatIntLocalized(current, suffix);
            string labelLine = FormatLabelValue(opt.GetLabel(), formatted);
            string tip = opt.GetTooltip();

            bool canImport = hasStandalone &&
                             profile != null &&
                             (!profile.TryGetOptionRaw(optionId, out var raw) || raw == null) &&
                             StandaloneDiffersFromDefault(opt, Serialize(standaloneValue));

            if (!canImport)
            {
                listing.Label(labelLine, tooltip: string.IsNullOrEmpty(tip) ? null : tip);
            }
            else
            {
                int previewClamped = SnapAndClampInt(standaloneValue, effMin, effMax, effStep);
                string importVal = FormatIntLocalized(previewClamped, suffix);
                string importLabel = "SpoilCheck_Settings_ImportStandaloneSingle".Translate(importVal).Resolve();
                float btnW = Mathf.Clamp(Text.CalcSize(importLabel).x + 18f, 96f, 200f);
                Rect row = listing.GetRect(Text.LineHeight + 2f);
                Rect lblRect = new Rect(row.x, row.y, row.width - btnW - 8f, row.height);
                Rect btnRect = new Rect(row.xMax - btnW, row.y, btnW, row.height);

                if (!string.IsNullOrEmpty(tip))
                    TooltipHandler.TipRegion(lblRect, tip);
                Widgets.Label(lblRect, labelLine);

                TooltipHandler.TipRegion(btnRect, "SpoilCheck_Settings_ImportStandaloneSingleTip".Translate().Resolve());
                if (Widgets.ButtonText(btnRect, importLabel))
                {
                    TryImportStandaloneOption(optionId, Serialize(previewClamped));
                }
            }

            int rawSlider = Mathf.RoundToInt(listing.Slider(Mathf.Clamp(current, effMin, effMax), effMin, effMax));
            int next = SnapAndClampInt(rawSlider, effMin, effMax, effStep);
            if (next != current)
                TrySetUnlockedValue(optionId, next, profile);
        }

        private static T SanitizeTypedValue<T>(SecretOptionDefinition opt, T value)
        {
            if (opt == null)
                return value;

            if (value is float f)
            {
                float res = f;
                if (opt.HasRange)
                    res = Mathf.Clamp(res, opt.MinValue, opt.MaxValue);
                if (opt.Step > 0f)
                {
                    float origin = opt.HasRange ? opt.MinValue : 0f;
                    res = origin + (float)Math.Round((res - origin) / opt.Step, MidpointRounding.AwayFromZero) * opt.Step;
                    if (opt.HasRange)
                        res = Mathf.Clamp(res, opt.MinValue, opt.MaxValue);
                }
                return (T)(object)res;
            }

            if (value is int i)
            {
                int res = i;
                int minI = opt.HasRange ? Mathf.RoundToInt(opt.MinValue) : int.MinValue;
                int maxI = opt.HasRange ? Mathf.RoundToInt(opt.MaxValue) : int.MaxValue;
                if (opt.HasRange)
                    res = Mathf.Clamp(res, minI, maxI);
                int stepI = opt.Step >= 1f ? Mathf.RoundToInt(opt.Step) : 0;
                if (stepI > 1)
                {
                    int origin = opt.HasRange ? minI : 0;
                    res = origin + (int)Math.Round((double)(res - origin) / stepI, MidpointRounding.AwayFromZero) * stepI;
                    if (opt.HasRange)
                        res = Mathf.Clamp(res, minI, maxI);
                }
                return (T)(object)res;
            }

            if (typeof(T) == typeof(string) && value == null)
            {
                return (T)(object)string.Empty;
            }

            return value;
        }

        private static float SnapAndClampFloat(float val, float min, float max, float step)
        {
            float res = Mathf.Clamp(val, min, max);
            if (step > 0f)
            {
                res = min + (float)Math.Round((res - min) / step, MidpointRounding.AwayFromZero) * step;
                res = Mathf.Clamp(res, min, max);
            }
            return res;
        }

        private static int SnapAndClampInt(int val, int min, int max, int step)
        {
            int res = Mathf.Clamp(val, min, max);
            if (step > 1)
            {
                res = min + (int)Math.Round((double)(res - min) / step, MidpointRounding.AwayFromZero) * step;
                res = Mathf.Clamp(res, min, max);
            }
            return res;
        }

        private static bool StandaloneDiffersFromDefault(SecretOptionDefinition opt, string rawStandalone)
        {
            if (opt == null || rawStandalone == null)
                return false;

            if (opt.ValueType == typeof(bool) && TryDeserialize<bool>(rawStandalone, out bool b))
                return !(opt.DefaultValue is bool db) || b != db;

            if (opt.ValueType == typeof(int) && TryDeserialize<int>(rawStandalone, out int i))
                return !(opt.DefaultValue is int di) || i != di;

            if (opt.ValueType == typeof(float) && TryDeserialize<float>(rawStandalone, out float f))
                return !(opt.DefaultValue is float df) || Mathf.Abs(f - df) > 0.0001f;

            if (opt.ValueType == typeof(string))
                return !string.Equals(rawStandalone, opt.DefaultValue as string ?? string.Empty, StringComparison.Ordinal);

            return false;
        }

        private static string FormatKeyedOrFallback(string key, string fallbackFmt, params object[] args)
        {
            if (key.CanTranslate())
            {
                if (args.Length == 1)
                    return key.Translate(args[0]?.ToString() ?? string.Empty).Resolve();
                if (args.Length == 2)
                    return key.Translate(args[0]?.ToString() ?? string.Empty, args[1]?.ToString() ?? string.Empty).Resolve();
            }
            return string.Format(CultureInfo.CurrentCulture, fallbackFmt, args);
        }

        private static void DrawLockedOptionRow(Listing_Standard listing, SecretOptionDefinition opt, SecretProfile profile)
        {
            var unknownSecrets = GetUnknownSecretsForOptions(new[] { opt.OptionId }, profile);
            Rect row = listing.GetRect(28f);
            Widgets.DrawLightHighlight(row);

            Rect btnRect = new Rect(row.xMax - 120f, row.y + 2f, 116f, row.height - 4f);
            Rect lblRect = new Rect(row.x + 6f, row.y, row.width - 130f, row.height);

            var prevColor = GUI.color;
            GUI.color = new Color(0.72f, 0.72f, 0.72f);
            Text.Anchor = TextAnchor.MiddleLeft;
            string anonLabel = "SpoilCheck_Settings_LockedOptionRow".Translate(unknownSecrets.Count).Resolve();
            Widgets.Label(lblRect, anonLabel);
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = prevColor;

            if (Widgets.ButtonText(btnRect, "SpoilCheck_Settings_RevealButton".Translate().Resolve()))
            {
                int count = unknownSecrets.Count;
                string confirmMsg = "SpoilCheck_Settings_ConfirmRevealSingle".Translate(count, profile.ProfileName).Resolve();
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                    confirmMsg,
                    () =>
                    {
                        var liveProfile = ProfileManager.ActiveGameplayProfile;
                        if (liveProfile != null)
                            RevealOptionsAsSpoiled(new[] { opt.OptionId }, liveProfile);
                    },
                    destructive: true,
                    title: "SpoilCheck_ConfirmSpoilerTitle".Translate().Resolve()));
            }
            listing.Gap(3f);
        }
    }
}
