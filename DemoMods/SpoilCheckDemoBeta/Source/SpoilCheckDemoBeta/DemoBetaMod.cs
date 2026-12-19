using System;
using System.Collections.Generic;
using LudeonTK;
using SpoilCheck.Bridge;
using UnityEngine;
using Verse;

namespace SpoilCheckDemoBeta
{
    public sealed class DemoBetaSettings : ModSettings
    {
        public int FallbackLanternRadius = 6;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref FallbackLanternRadius, "fallbackLanternRadius", 6);
        }
    }

    public sealed class DemoBetaMod : Mod
    {
        public const string ModPkgId = "spoilcheck.demo.beta";
        public const string SecretRustLantern = "demo.beta.rust_lantern";
        public const string SecretCopperSpark = "demo.beta.copper_spark";
        public const string OptionLanternRadius = "demo.beta.lantern_radius";

        public static DemoBetaSettings Settings { get; private set; }

        public DemoBetaMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<DemoBetaSettings>();
            SpoilCheckManifestGenerated.RegisterAll();
        }

        public static int EffectiveLanternRadius =>
            SpoilCheckBridge.GetEffectiveInt(OptionLanternRadius, 6, Settings?.FallbackLanternRadius ?? 6);

        public override string SettingsCategory() => "Spoil Check Demo Beta";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var listing = new Listing_Standard();
            listing.Begin(inRect);
            SpoilCheckBridge.DrawModSecretOptionsHeader(listing, ModPkgId);
            SpoilCheckBridge.DrawIntSecretOption(listing, OptionLanternRadius, "Rust Lantern Radius", ref Settings.FallbackLanternRadius, 2, 18, " cells");
            listing.End();
        }
    }

    public static class DemoBetaDebugActions
    {
        private static long activeInspectionHandle;

        [DebugAction("SpoilCheck Demo Beta", "1. Open Inspection Rust Lantern on first colonist", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void OpenRustLanternInspection()
        {
            var map = Find.CurrentMap;
            var cols = map.mapPawns.FreeColonistsSpawned;
            if (cols.Count == 0) return;
            var pawn = cols[0];
            activeInspectionHandle = SpoilCheckBridge.OpenOpportunity(DemoBetaMod.SecretRustLantern, new BridgeOpportunityContext
            {
                Map = map,
                FocusCell = pawn.Position,
                Subjects = new List<Thing> { pawn },
                FramingRadiusCells = 4.0f
            });
            Log.Message($"[DemoBeta] Opened Inspection Rust Lantern handle={activeInspectionHandle} on {pawn.LabelShort}");
        }

        [DebugAction("SpoilCheck Demo Beta", "2. Close Inspection Rust Lantern", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void CloseRustLantern()
        {
            if (activeInspectionHandle > 0)
            {
                SpoilCheckBridge.CloseOpportunity(activeInspectionHandle);
                activeInspectionHandle = 0;
            }
        }

        [DebugAction("SpoilCheck Demo Beta", "3. Test Faulty CustomPredicate Isolation", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void TestFaultyPredicate()
        {
            var map = Find.CurrentMap;
            var cell = Find.CameraDriver.MapPosition;
            long h = SpoilCheckBridge.OpenOpportunity(DemoBetaMod.SecretCopperSpark, new BridgeOpportunityContext
            {
                Map = map,
                FocusCell = cell,
                CustomPredicate = () => throw new InvalidOperationException("Intentional demo faulty predicate for isolation testing.")
            });
            Log.Message($"[DemoBeta] Opened faulty predicate test handle={h} (should be isolated safely).");
        }
    }
}
