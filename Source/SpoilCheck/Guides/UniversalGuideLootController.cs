using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;

namespace SpoilCheck.Guides
{
    /// <summary>
    /// Non-cumulative, baseline-driven controller for Universal Field Guide loot generation frequency (0%..500%).
    /// Captures immutable baseline probabilities/weights once at startup after XML patches resolve,
    /// strictly targeting ONLY entries whose ThingSetMaker exclusively generates SpoilCheck_UniversalGuide,
    /// with reference deduplication for shared ThingSetMakers/options.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class UniversalGuideLootController
    {
        private sealed class ReferenceComparer : IEqualityComparer<object>
        {
            public static readonly ReferenceComparer Instance = new ReferenceComparer();
            public new bool Equals(object x, object y) => ReferenceEquals(x, y);
            public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
        }

        private sealed class SumOptionBaseline
        {
            public string DefName;
            public ThingSetMaker_Sum.Option Option;
            public float BaseChance;
        }

        private sealed class RandomOptionBaseline
        {
            public string DefName;
            public ThingSetMaker_RandomOption.Option Option;
            public float BaseWeight;
            public float? BaseWeightIfNoItem;
            public float? BaseWeightIfXenotype;
        }

        private static readonly List<SumOptionBaseline> sumBaselines = new List<SumOptionBaseline>();
        private static readonly List<RandomOptionBaseline> randomBaselines = new List<RandomOptionBaseline>();
        private static bool baselinesCaptured;
        private static float lastAppliedPercent = -1f;

        public static int TrackedProbabilityEntryCount => sumBaselines.Count;
        public static int TrackedWeightEntryCount => randomBaselines.Count;
        public static int TotalTrackedEntryCount => sumBaselines.Count + randomBaselines.Count;
        public static float CurrentAppliedPercent => lastAppliedPercent >= 0f ? lastAppliedPercent : (SpoilCheckMod.Settings?.UniversalGuideLootFrequencyPercent ?? 100f);

        static UniversalGuideLootController()
        {
            EnsureBaselinesCaptured();
            ApplyFrequencyPercent(SpoilCheckMod.Settings?.UniversalGuideLootFrequencyPercent ?? 100f);
        }

        public static void EnsureBaselinesCaptured()
        {
            if (baselinesCaptured)
                return;

            var guideDef = DefDatabase<ThingDef>.GetNamedSilentFail(UniversalGuideService.GuideThingDefName);
            if (guideDef == null)
            {
                Log.Warning($"[SpoilCheck] UniversalGuideLootController: ThingDef '{UniversalGuideService.GuideThingDefName}' not found; skipping loot baseline capture.");
                return;
            }

            baselinesCaptured = true;
            sumBaselines.Clear();
            randomBaselines.Clear();

            var visitedMakers = new HashSet<object>(ReferenceComparer.Instance);
            var seenOptions = new HashSet<object>(ReferenceComparer.Instance);

            var allDefs = DefDatabase<ThingSetMakerDef>.AllDefsListForReading;
            for (int i = 0; i < allDefs.Count; i++)
            {
                var def = allDefs[i];
                if (def?.root == null)
                    continue;
                ScanMakerTree(def.defName, def.root, guideDef, visitedMakers, seenOptions);
            }
        }

        /// <summary>
        /// Applies the global guide loot frequency percentage (0..500%, default 100%) strictly from immutable
        /// startup baselines so repeated changes or game reloads NEVER cumulate drift.
        /// Takes effect immediately on all future loot generations without restarting the game.
        /// </summary>
        public static void ApplyFrequencyPercent(float percent)
        {
            EnsureBaselinesCaptured();
            float clamped = Mathf.Clamp(percent, 0f, 500f);
            float mult = clamped / 100f;

            for (int i = 0; i < sumBaselines.Count; i++)
            {
                var b = sumBaselines[i];
                if (b.Option == null) continue;
                b.Option.chance = mult <= 0f ? 0f : Mathf.Clamp01(b.BaseChance * mult);
            }

            for (int i = 0; i < randomBaselines.Count; i++)
            {
                var b = randomBaselines[i];
                if (b.Option == null) continue;
                b.Option.weight = mult <= 0f ? 0f : Mathf.Max(0f, b.BaseWeight * mult);
                if (b.BaseWeightIfNoItem.HasValue)
                    b.Option.weightIfPlayerHasNoItem = mult <= 0f ? 0f : Mathf.Max(0f, b.BaseWeightIfNoItem.Value * mult);
                if (b.BaseWeightIfXenotype.HasValue)
                    b.Option.weightIfPlayerHasXenotype = mult <= 0f ? 0f : Mathf.Max(0f, b.BaseWeightIfXenotype.Value * mult);
            }

            lastAppliedPercent = clamped;
        }

        internal static bool TryGetBaselineInfo(string defName, out float baseChanceOrWeight, out float currentChanceOrWeight, out bool isWeightBased)
        {
            EnsureBaselinesCaptured();
            for (int i = 0; i < sumBaselines.Count; i++)
            {
                if (string.Equals(sumBaselines[i].DefName, defName, StringComparison.Ordinal))
                {
                    baseChanceOrWeight = sumBaselines[i].BaseChance;
                    currentChanceOrWeight = sumBaselines[i].Option.chance;
                    isWeightBased = false;
                    return true;
                }
            }
            for (int i = 0; i < randomBaselines.Count; i++)
            {
                if (string.Equals(randomBaselines[i].DefName, defName, StringComparison.Ordinal))
                {
                    baseChanceOrWeight = randomBaselines[i].BaseWeight;
                    currentChanceOrWeight = randomBaselines[i].Option.weight;
                    isWeightBased = true;
                    return true;
                }
            }
            baseChanceOrWeight = 0f;
            currentChanceOrWeight = 0f;
            isWeightBased = false;
            return false;
        }

        private static void ScanMakerTree(
            string defName,
            ThingSetMaker maker,
            ThingDef guideDef,
            HashSet<object> visitedMakers,
            HashSet<object> seenOptions)
        {
            if (maker == null || !visitedMakers.Add(maker))
                return;

            if (maker is ThingSetMaker_Sum sum && sum.options != null)
            {
                for (int i = 0; i < sum.options.Count; i++)
                {
                    var opt = sum.options[i];
                    if (opt?.thingSetMaker == null)
                        continue;

                    // Strictly check exclusivity: ONLY scale this option if its entire subtree generates
                    // exclusively SpoilCheck_UniversalGuide (never touch multi-item reward containers!).
                    if (IsExclusiveGuideMaker(opt.thingSetMaker, guideDef, new HashSet<object>(ReferenceComparer.Instance)))
                    {
                        if (seenOptions.Add(opt))
                        {
                            sumBaselines.Add(new SumOptionBaseline
                            {
                                DefName = defName,
                                Option = opt,
                                BaseChance = opt.chance
                            });
                        }
                    }
                    else
                    {
                        ScanMakerTree(defName, opt.thingSetMaker, guideDef, visitedMakers, seenOptions);
                    }
                }
            }
            else if (maker is ThingSetMaker_RandomOption rand && rand.options != null)
            {
                for (int i = 0; i < rand.options.Count; i++)
                {
                    var opt = rand.options[i];
                    if (opt?.thingSetMaker == null)
                        continue;

                    if (IsExclusiveGuideMaker(opt.thingSetMaker, guideDef, new HashSet<object>(ReferenceComparer.Instance)))
                    {
                        if (seenOptions.Add(opt))
                        {
                            randomBaselines.Add(new RandomOptionBaseline
                            {
                                DefName = defName,
                                Option = opt,
                                BaseWeight = opt.weight,
                                BaseWeightIfNoItem = opt.weightIfPlayerHasNoItem,
                                BaseWeightIfXenotype = opt.weightIfPlayerHasXenotype
                            });
                        }
                    }
                    else
                    {
                        ScanMakerTree(defName, opt.thingSetMaker, guideDef, visitedMakers, seenOptions);
                    }
                }
            }
            else if (maker is ThingSetMaker_Conditional cond && cond.thingSetMaker != null)
            {
                ScanMakerTree(defName, cond.thingSetMaker, guideDef, visitedMakers, seenOptions);
            }
        }

        /// <summary>
        /// Returns true iff every ThingDef that this maker can produce is strictly SpoilCheck_UniversalGuide
        /// (never true for multi-item containers or unrelated loot tables).
        /// </summary>
        private static bool IsExclusiveGuideMaker(ThingSetMaker maker, ThingDef guideDef, HashSet<object> guard)
        {
            if (maker == null || guideDef == null || !guard.Add(maker))
                return false;

            if (maker is ThingSetMaker_Conditional cond)
                return IsExclusiveGuideMaker(cond.thingSetMaker, guideDef, guard);

            if (maker is ThingSetMaker_Sum sum)
            {
                if (sum.options == null || sum.options.Count == 0)
                    return false;
                for (int i = 0; i < sum.options.Count; i++)
                {
                    if (!IsExclusiveGuideMaker(sum.options[i]?.thingSetMaker, guideDef, guard))
                        return false;
                }
                return true;
            }

            if (maker is ThingSetMaker_RandomOption rand)
            {
                if (rand.options == null || rand.options.Count == 0)
                    return false;
                for (int i = 0; i < rand.options.Count; i++)
                {
                    if (!IsExclusiveGuideMaker(rand.options[i]?.thingSetMaker, guideDef, guard))
                        return false;
                }
                return true;
            }

            // Leaf maker (e.g. ThingSetMaker_Count, ThingSetMaker_StackCount): check fixedParams.filter strictly
            var filter = maker.fixedParams.filter;
            if (filter == null)
                return false;

            bool foundGuide = false;
            foreach (var allowed in filter.AllowedThingDefs)
            {
                if (allowed == guideDef)
                    foundGuide = true;
                else
                    return false; // Allows at least one non-guide ThingDef -> NOT exclusive!
            }
            return foundGuide;
        }
    }
}
