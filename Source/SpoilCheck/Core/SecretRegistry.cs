using System;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace SpoilCheck.Core
{
    public static class SecretRegistry
    {
        private static readonly Dictionary<string, SecretDefinition> secretsById =
            new Dictionary<string, SecretDefinition>(StringComparer.Ordinal);
        private static readonly List<SecretDefinition> orderedSecrets = new List<SecretDefinition>();

        private static readonly Dictionary<string, SecretOptionDefinition> optionsById =
            new Dictionary<string, SecretOptionDefinition>(StringComparer.Ordinal);
        private static readonly List<SecretOptionDefinition> orderedOptions = new List<SecretOptionDefinition>();

        private static readonly Dictionary<string, string> modDisplayNames =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static event Action OnRegistryChanged;

        public static IReadOnlyList<SecretDefinition> AllSecrets => orderedSecrets;
        public static IReadOnlyList<SecretOptionDefinition> AllOptions => orderedOptions;

        public static bool RegisterSecret(SecretDefinition def)
        {
            if (def == null || string.IsNullOrWhiteSpace(def.Id))
            {
                Log.Warning("[SpoilCheck] Ignored secret registration with null or empty Id.");
                return false;
            }

            if (secretsById.TryGetValue(def.Id, out var existing))
            {
                Log.Warning(
                    $"[SpoilCheck] Duplicate secret Id '{def.Id}' ignored (already registered by '{existing.OwnerModPackageId}', duplicate from '{def.OwnerModPackageId}'). Existing profile data preserved.");
                return false;
            }

            def.OwnerModPackageId = NormalizePackageId(def.OwnerModPackageId);
            if (!string.IsNullOrEmpty(def.OwnerModPackageId))
            {
                if (string.IsNullOrEmpty(def.OwnerModName))
                    def.OwnerModName = ResolveModDisplayName(def.OwnerModPackageId);
                modDisplayNames[def.OwnerModPackageId] = def.OwnerModName;
            }

            NormalizePackageList(def.RelatedModPackageIds);
            NormalizePackageList(def.RequiredModPackageIds);
            NormalizePackageList(def.AnyRequiredModPackageIds);

            if (!string.IsNullOrEmpty(def.OwnerModPackageId) &&
                def.Category != SecretCategory.Interaction &&
                !def.RelatedModPackageIds.Contains(def.OwnerModPackageId, StringComparer.OrdinalIgnoreCase))
            {
                def.RelatedModPackageIds.Insert(0, def.OwnerModPackageId);
            }

            foreach (var rel in def.RelatedModPackageIds)
            {
                if (!modDisplayNames.ContainsKey(rel))
                    modDisplayNames[rel] = ResolveModDisplayName(rel);
            }

            secretsById[def.Id] = def;
            orderedSecrets.Add(def);
            OnRegistryChanged?.Invoke();
            return true;
        }

        public static bool RegisterOption(SecretOptionDefinition opt)
        {
            if (opt == null || string.IsNullOrWhiteSpace(opt.OptionId))
            {
                Log.Warning("[SpoilCheck] Ignored secret option registration with null or empty OptionId.");
                return false;
            }

            if (optionsById.TryGetValue(opt.OptionId, out var existing))
            {
                Log.Warning(
                    $"[SpoilCheck] Duplicate secret option Id '{opt.OptionId}' ignored (already registered by '{existing.ModPackageId}', duplicate from '{opt.ModPackageId}').");
                return false;
            }

            opt.ModPackageId = NormalizePackageId(opt.ModPackageId);
            if (opt.RequiredSecretIds == null)
                opt.RequiredSecretIds = new List<string>();
            else
                opt.RequiredSecretIds = opt.RequiredSecretIds.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.Ordinal).ToList();

            optionsById[opt.OptionId] = opt;
            orderedOptions.Add(opt);

            // Back-link onto any already-registered secret definitions
            foreach (var sid in opt.RequiredSecretIds)
            {
                if (secretsById.TryGetValue(sid, out var sdef) && !sdef.LinkedOptionIds.Contains(opt.OptionId))
                    sdef.LinkedOptionIds.Add(opt.OptionId);
            }

            OnRegistryChanged?.Invoke();
            return true;
        }

        public static SecretDefinition TryGetSecret(string secretId)
        {
            if (string.IsNullOrEmpty(secretId))
                return null;
            return secretsById.TryGetValue(secretId, out var def) ? def : null;
        }

        public static SecretOptionDefinition TryGetOption(string optionId)
        {
            if (string.IsNullOrEmpty(optionId))
                return null;
            return optionsById.TryGetValue(optionId, out var opt) ? opt : null;
        }

        public static IEnumerable<SecretOptionDefinition> GetOptionsForMod(string modPackageId)
        {
            var norm = NormalizePackageId(modPackageId);
            for (int i = 0; i < orderedOptions.Count; i++)
            {
                if (string.Equals(orderedOptions[i].ModPackageId, norm, StringComparison.OrdinalIgnoreCase))
                    yield return orderedOptions[i];
            }
        }

        public static bool ConfigureSecretAnyRequiredMods(string secretId, IEnumerable<string> anyRequiredModPackageIds)
        {
            var def = TryGetSecret(secretId);
            if (def == null)
                return false;
            def.AnyRequiredModPackageIds = anyRequiredModPackageIds != null
                ? new List<string>(anyRequiredModPackageIds)
                : new List<string>();
            NormalizePackageList(def.AnyRequiredModPackageIds);
            OnRegistryChanged?.Invoke();
            return true;
        }

        public static bool ConfigureSecretPrerequisites(string secretId, ObservationFlags prerequisiteFlags)
        {
            var def = TryGetSecret(secretId);
            if (def == null)
                return false;
            def.PrerequisiteFlags = prerequisiteFlags;
            OnRegistryChanged?.Invoke();
            return true;
        }

        public static bool IsSecretAvailable(SecretDefinition def)
        {
            if (def == null)
                return false;

            // 1. ALL RequiredMods must be active (AND)
            if (def.RequiredModPackageIds != null)
            {
                for (int i = 0; i < def.RequiredModPackageIds.Count; i++)
                {
                    var req = def.RequiredModPackageIds[i];
                    if (!string.IsNullOrEmpty(req) && !IsModActive(req))
                        return false;
                }
            }

            // 2. If AnyRequiredMods is declared, AT LEAST ONE must be active (OR)
            bool hasAnyRequired = def.AnyRequiredModPackageIds != null && def.AnyRequiredModPackageIds.Count > 0;
            if (hasAnyRequired)
            {
                bool anyActive = false;
                for (int i = 0; i < def.AnyRequiredModPackageIds.Count; i++)
                {
                    var optMod = def.AnyRequiredModPackageIds[i];
                    if (!string.IsNullOrEmpty(optMod) && IsModActive(optMod))
                    {
                        anyActive = true;
                        break;
                    }
                }
                if (!anyActive)
                    return false;
            }

            // 3. For Interaction secrets, all RelatedMods NOT listed in AnyRequiredMods must be active
            // (RelatedMods listed inside AnyRequiredMods are governed by the OR check above).
            if (def.Category == SecretCategory.Interaction && def.RelatedModPackageIds != null)
            {
                for (int i = 0; i < def.RelatedModPackageIds.Count; i++)
                {
                    var rel = def.RelatedModPackageIds[i];
                    if (string.IsNullOrEmpty(rel))
                        continue;
                    if (hasAnyRequired && def.AnyRequiredModPackageIds.Contains(rel, StringComparer.OrdinalIgnoreCase))
                        continue;
                    if (!IsModActive(rel))
                        return false;
                }
            }

            return true;
        }

        public static bool IsModActive(string packageId)
        {
            if (string.IsNullOrEmpty(packageId))
                return false;
            return ModsConfig.IsActive(packageId);
        }

        public static IEnumerable<SecretDefinition> GetAvailableSecrets()
        {
            for (int i = 0; i < orderedSecrets.Count; i++)
            {
                if (IsSecretAvailable(orderedSecrets[i]))
                    yield return orderedSecrets[i];
            }
        }

        public static IEnumerable<SecretDefinition> GetAvailableInteractions()
        {
            for (int i = 0; i < orderedSecrets.Count; i++)
            {
                var s = orderedSecrets[i];
                if (s.Category == SecretCategory.Interaction && IsSecretAvailable(s))
                    yield return s;
            }
        }

        public static List<string> GetRegisteredModPackageIds()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var list = new List<string>();
            for (int i = 0; i < orderedSecrets.Count; i++)
            {
                var s = orderedSecrets[i];
                if (!IsSecretAvailable(s))
                    continue;
                if (s.Category != SecretCategory.Interaction && !string.IsNullOrEmpty(s.OwnerModPackageId))
                {
                    if (set.Add(s.OwnerModPackageId))
                        list.Add(s.OwnerModPackageId);
                }
                if (s.RelatedModPackageIds != null)
                {
                    for (int j = 0; j < s.RelatedModPackageIds.Count; j++)
                    {
                        var rel = s.RelatedModPackageIds[j];
                        if (!string.IsNullOrEmpty(rel) && set.Add(rel))
                            list.Add(rel);
                    }
                }
            }
            list.Sort((a, b) => string.Compare(GetModDisplayName(a), GetModDisplayName(b), StringComparison.CurrentCultureIgnoreCase));
            return list;
        }

        public static List<SecretDefinition> GetMainCollectionSecretsForMod(string modPackageId)
        {
            var norm = NormalizePackageId(modPackageId);
            var list = new List<SecretDefinition>();
            for (int i = 0; i < orderedSecrets.Count; i++)
            {
                var s = orderedSecrets[i];
                if (s.Category == SecretCategory.Interaction || !IsSecretAvailable(s))
                    continue;
                if (string.Equals(s.OwnerModPackageId, norm, StringComparison.OrdinalIgnoreCase))
                    list.Add(s);
            }
            return list;
        }

        public static List<SecretDefinition> GetAllVisibleSecretsForMod(string modPackageId)
        {
            var norm = NormalizePackageId(modPackageId);
            var list = new List<SecretDefinition>();
            for (int i = 0; i < orderedSecrets.Count; i++)
            {
                var s = orderedSecrets[i];
                if (!IsSecretAvailable(s))
                    continue;
                if (s.Category != SecretCategory.Interaction)
                {
                    if (string.Equals(s.OwnerModPackageId, norm, StringComparison.OrdinalIgnoreCase))
                        list.Add(s);
                }
                else if (s.RelatedModPackageIds != null &&
                         s.RelatedModPackageIds.Any(r => string.Equals(r, norm, StringComparison.OrdinalIgnoreCase)))
                {
                    list.Add(s);
                }
            }
            return list;
        }

        public static string GetModDisplayName(string packageId)
        {
            if (string.IsNullOrEmpty(packageId))
                return "Unknown Mod";
            if (modDisplayNames.TryGetValue(packageId, out var name) && !string.IsNullOrEmpty(name))
                return name;
            var resolved = ResolveModDisplayName(packageId);
            modDisplayNames[packageId] = resolved;
            return resolved;
        }

        public static string ResolveModDisplayName(string packageId)
        {
            if (string.IsNullOrEmpty(packageId))
                return "Unknown Mod";
            var mod = ModLister.GetActiveModWithIdentifier(packageId, ignorePostfix: true)
                      ?? ModLister.GetModWithIdentifier(packageId, ignorePostfix: true);
            if (mod != null && !string.IsNullOrEmpty(mod.Name))
                return mod.Name;
            return packageId;
        }

        public static string NormalizePackageId(string packageId)
        {
            return string.IsNullOrWhiteSpace(packageId) ? string.Empty : packageId.Trim().ToLowerInvariant();
        }

        private static void NormalizePackageList(List<string> list)
        {
            if (list == null)
                return;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var clean = new List<string>(list.Count);
            for (int i = 0; i < list.Count; i++)
            {
                var n = NormalizePackageId(list[i]);
                if (!string.IsNullOrEmpty(n) && seen.Add(n))
                    clean.Add(n);
            }
            list.Clear();
            list.AddRange(clean);
        }
    }
}
