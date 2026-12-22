using System;
using System.Collections.Generic;
using RimWorld;
using SpoilCheck.Core;
using SpoilCheck.Profiles;
using SpoilCheck.Testing;
using Verse;

namespace SpoilCheck.Guides
{
    public static class UniversalGuideService
    {
        public const string GuideThingDefName = "SpoilCheck_UniversalGuide";

        private static ThingDef cachedGuideDef;
        public static ThingDef GuideDef => cachedGuideDef ??= DefDatabase<ThingDef>.GetNamedSilentFail(GuideThingDefName);

        /// <summary>
        /// Counts accessible Universal Guides owned by the colony on the active map:
        /// 1) Stored in stockpiles / shelves
        /// 2) Unforbidden on ground
        /// 3) Carried in colony pawn / colony animal inventories on this map
        /// </summary>
        public static int CountAccessibleGuidesOnCurrentMap()
        {
            var map = Find.CurrentMap;
            var def = GuideDef;
            if (map == null || def == null || !map.IsPlayerHome && map.mapPawns.ColonistCount == 0 && map.listerThings.ThingsOfDef(def).Count == 0)
            {
                if (map == null || def == null)
                    return 0;
            }

            int total = 0;
            var sources = CollectAccessibleGuidesPrioritized(map, def);
            for (int i = 0; i < sources.Count; i++)
            {
                if (sources[i] != null && !sources[i].Destroyed)
                    total += sources[i].stackCount;
            }
            return total;
        }

        private static List<Thing> CollectAccessibleGuidesPrioritized(Map map, ThingDef def)
        {
            var inStorage = new List<Thing>();
            var onGround = new List<Thing>();
            var inInventories = new List<Thing>();
            if (map == null || def == null)
                return inStorage;

            var mapThings = map.listerThings.ThingsOfDef(def);
            for (int i = 0; i < mapThings.Count; i++)
            {
                var t = mapThings[i];
                if (t == null || t.Destroyed || !t.Spawned || t.stackCount <= 0)
                    continue;
                if (t.IsForbidden(Faction.OfPlayer))
                    continue;
                if (map.fogGrid != null && map.fogGrid.IsFogged(t.Position))
                    continue;

                if (t.IsInAnyStorage())
                    inStorage.Add(t);
                else
                    onGround.Add(t);
            }

            var pawns = map.mapPawns?.AllPawnsSpawned;
            if (pawns != null)
            {
                for (int i = 0; i < pawns.Count; i++)
                {
                    var p = pawns[i];
                    if (p == null || p.Dead || p.Faction != Faction.OfPlayer)
                        continue;

                    var inv = p.inventory?.innerContainer;
                    if (inv != null)
                    {
                        for (int j = 0; j < inv.Count; j++)
                        {
                            var item = inv[j];
                            if (item != null && !item.Destroyed && item.def == def && item.stackCount > 0)
                                inInventories.Add(item);
                        }
                    }

                    var carried = p.carryTracker?.CarriedThing;
                    if (carried != null && !carried.Destroyed && carried.def == def && carried.stackCount > 0)
                        inInventories.Add(carried);
                }
            }

            var ordered = new List<Thing>(inStorage.Count + onGround.Count + inInventories.Count);
            ordered.AddRange(inStorage);
            ordered.AddRange(onGround);
            ordered.AddRange(inInventories);
            return ordered;
        }

        /// <summary>
        /// Atomically re-checks secret state and accessible stock on the active map, consumes 1 guide, and unlocks the hint.
        /// Never consumes on failure or if secret is no longer Hidden.
        /// </summary>
        public static bool TryConsumeGuideForHint(string secretId, out string errorKey)
        {
            errorKey = null;
            if (SpoilCheckTestSessionManager.IsDiscoverySuppressed)
            {
                errorKey = "SpoilCheck_Testing_BlockedError";
                return false;
            }

            if (!ProfileManager.HasLocalGame)
            {
                errorKey = "SpoilCheck_GuideError_NoActiveGame";
                return false;
            }

            var profile = ProfileManager.LocalProfile;
            var def = SecretRegistry.TryGetSecret(secretId);
            if (profile == null || def == null)
            {
                errorKey = "SpoilCheck_GuideError_InvalidSecret";
                return false;
            }

            // Atomic re-check of secret status
            var rec = profile.GetOrCreateRecord(secretId);
            if (rec.DisplayState != SecretDisplayState.Hidden)
            {
                errorKey = "SpoilCheck_GuideError_AlreadyUnlocked";
                return false;
            }

            var map = Find.CurrentMap;
            var guideDef = GuideDef;
            if (map == null || guideDef == null)
            {
                errorKey = "SpoilCheck_GuideError_NoGuideStock";
                return false;
            }

            // Atomic re-check of accessible stock
            var candidates = CollectAccessibleGuidesPrioritized(map, guideDef);
            Thing chosen = null;
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (c != null && !c.Destroyed && c.stackCount >= 1)
                {
                    chosen = c;
                    break;
                }
            }

            if (chosen == null)
            {
                errorKey = "SpoilCheck_GuideError_NoGuideStock";
                return false;
            }

            try
            {
                var consumed = chosen.SplitOff(1);
                if (consumed == null || consumed.Destroyed)
                {
                    errorKey = "SpoilCheck_GuideError_ConsumeFailed";
                    return false;
                }
                consumed.Destroy(DestroyMode.Vanish);
            }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck] Failed to consume Universal Guide for '{secretId}': {ex}");
                errorKey = "SpoilCheck_GuideError_ConsumeFailed";
                return false;
            }

            rec.HintUnlocked = true;
            rec.Unread = false;
            ProfileManager.NotifyProfileMutated(profile);
            return true;
        }

        public static bool MarkSpoiledVoluntarily(string secretId, SecretProfile profile)
        {
            if (SpoilCheckTestSessionManager.IsDiscoverySuppressed)
                return false;

            if (profile == null || string.IsNullOrEmpty(secretId))
                return false;

            var rec = profile.GetOrCreateRecord(secretId);
            if (rec == null || rec.NaturallyDiscovered)
                return false;

            rec.VoluntarilySpoiled = true;
            rec.Unread = false;
            ProfileManager.NotifyProfileMutated(profile);
            return true;
        }
    }
}
