using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SpoilCheck.Core;
using SpoilCheck.Profiles;
using UnityEngine;
using Verse;

namespace SpoilCheck.Options
{
    public static class SecretOptionsEngine
    {
        public static event Action OnEffectiveOptionsChanged;

        public static void NotifyEffectiveOptionsChanged()
        {
            OnEffectiveOptionsChanged?.Invoke();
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
                return parsed;

            return modDefault;
        }

        public static void SetCustomValue<T>(string optionId, T value, SecretProfile profile = null)
        {
            var opt = SecretRegistry.TryGetOption(optionId);
            var target = profile ?? ProfileManager.ActiveGameplayProfile;
            if (opt == null || target == null)
                return;

            // Only allow modifying an option when unlocked in that profile
            if (!IsOptionUnlocked(opt, target))
                return;

            target.SetOptionRaw(optionId, Serialize(value));
            ProfileManager.NotifyProfileMutated(target);
        }

        public static void ResetCustomValue(string optionId, SecretProfile profile = null)
        {
            var target = profile ?? ProfileManager.ActiveGameplayProfile;
            if (target == null)
                return;
            target.SetOptionRaw(optionId, null);
            ProfileManager.NotifyProfileMutated(target);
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
                if (t == typeof(float) && float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float f))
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

        /// <summary>
        /// Reusable ModSettings UI helper: draws a context banner (Colony Profile vs Main Menu Global Profile)
        /// and a grouped checkbox/button to reveal all secret options of a mod.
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
                    () => RevealOptionsAsSpoiled(allOptionIds, profile),
                    destructive: true,
                    title: "SpoilCheck_ConfirmSpoilerTitle".Translate().Resolve()));
            }
            listing.Gap(4f);
        }

        public static void DrawBoolSecretOption(Listing_Standard listing, string optionId)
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
            listing.CheckboxLabeled(opt.GetLabel(), ref next, string.IsNullOrEmpty(tip) ? null : tip);
            if (next != current)
                SetCustomValue(optionId, next, profile);
        }

        public static void DrawFloatSecretOption(Listing_Standard listing, string optionId, float min, float max, string format = "0.#", string suffix = "")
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

            float current = GetEffectiveValue<float>(optionId);
            string formatted = current.ToString(format, CultureInfo.InvariantCulture) + suffix;
            string tip = opt.GetTooltip();
            listing.Label($"{opt.GetLabel()}: {formatted}", tooltip: string.IsNullOrEmpty(tip) ? null : tip);
            float next = listing.Slider(current, min, max);
            if (Mathf.Abs(next - current) > 0.0001f)
                SetCustomValue(optionId, next, profile);
        }

        public static void DrawIntSecretOption(Listing_Standard listing, string optionId, int min, int max, string suffix = "")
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

            int current = GetEffectiveValue<int>(optionId);
            string tip = opt.GetTooltip();
            listing.Label($"{opt.GetLabel()}: {current}{suffix}", tooltip: string.IsNullOrEmpty(tip) ? null : tip);
            int next = Mathf.RoundToInt(listing.Slider(current, min, max));
            if (next != current)
                SetCustomValue(optionId, next, profile);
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
                    () => RevealOptionsAsSpoiled(new[] { opt.OptionId }, profile),
                    destructive: true,
                    title: "SpoilCheck_ConfirmSpoilerTitle".Translate().Resolve()));
            }
            listing.Gap(3f);
        }
    }
}
