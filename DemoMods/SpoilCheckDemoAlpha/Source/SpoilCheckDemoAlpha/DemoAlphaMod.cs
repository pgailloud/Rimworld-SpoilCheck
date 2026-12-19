using System.Collections.Generic;
using LudeonTK;
using RimWorld;
using SpoilCheck.Bridge;
using UnityEngine;
using Verse;

namespace SpoilCheckDemoAlpha
{
    public sealed class DemoAlphaSettings : ModSettings
    {
        public bool OrdinaryToggle = true;

        // Fallback values used ONLY when Spoil Check is NOT installed
        public float FallbackSporePotencyPct = 15f;
        public bool FallbackHarmonicBloom = false;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref OrdinaryToggle, "ordinaryToggle", true);
            Scribe_Values.Look(ref FallbackSporePotencyPct, "fallbackSporePotencyPct", 15f);
            Scribe_Values.Look(ref FallbackHarmonicBloom, "fallbackHarmonicBloom", false);
        }
    }

    public sealed class DemoAlphaMod : Mod
    {
        public const string ModPkgId = "spoilcheck.demo.alpha";
        public const string SecretGlowingCap = "demo.alpha.glowing_cap";
        public const string SecretSporeBurst = "demo.alpha.spore_burst";
        public const string SecretMyceliumEcho = "demo.alpha.mycelium_echo";
        public const string SecretWhisperCancel = "demo.alpha.whisper_cancel";
        public const string OptionPotencyPct = "demo.alpha.spore_potency_pct";
        public const string OptionHarmonicBloom = "demo.alpha.harmonic_bloom";

        public static DemoAlphaSettings Settings { get; private set; }

        public DemoAlphaMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<DemoAlphaSettings>();
            RegisterWithSpoilCheck();
        }

        public static float EffectiveSporePotencyPct =>
            SpoilCheckBridge.GetEffectiveFloat(OptionPotencyPct, 15f, Settings?.FallbackSporePotencyPct ?? 15f);

        public static bool EffectiveHarmonicBloom =>
            SpoilCheckBridge.GetEffectiveBool(OptionHarmonicBloom, false, Settings?.FallbackHarmonicBloom ?? false);

        private static void RegisterWithSpoilCheck()
        {
            SpoilCheckManifestGenerated.RegisterAll();
        }

        public override string SettingsCategory() => "Spoil Check Demo Alpha";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var listing = new Listing_Standard();
            listing.Begin(inRect);

            listing.CheckboxLabeled("Ordinary Demo Alpha option (always global)", ref Settings.OrdinaryToggle);
            listing.GapLine();

            SpoilCheckBridge.DrawModSecretOptionsHeader(listing, ModPkgId);
            SpoilCheckBridge.DrawFloatSecretOption(listing, OptionPotencyPct, "Spore Potency (%)", ref Settings.FallbackSporePotencyPct, 5f, 100f, "0", "%");
            SpoilCheckBridge.DrawBoolSecretOption(listing, OptionHarmonicBloom, "Enable Harmonic Bloom (2-secret option)", ref Settings.FallbackHarmonicBloom);

            listing.Gap(10f);
            listing.Label($"[Debug] Current effective Spore Potency in simulation: {EffectiveSporePotencyPct:0.#}% | Harmonic Bloom: {EffectiveHarmonicBloom}");
            listing.End();
        }
    }

    /// <summary>
    /// Map component that renders a vivid Waylith additive/transparent shader ring at active demo scenes
    /// so offscreen photography can be visually inspected for shader fidelity and reload restoration.
    /// </summary>
    [StaticConstructorOnStartup]
    public sealed class MapComponent_DemoAlpha : MapComponent
    {
        public IntVec3 ActiveGlowCell = IntVec3.Invalid;
        public long ActiveGlowHandle;
        public long SecondSimultaneousHandle;
        public long ActiveAttentiveHandle;
        public long ActiveCancelHandle;

        private static Material glowMat;

        public MapComponent_DemoAlpha(Map map) : base(map) { }

        public override void MapComponentUpdate()
        {
            if (!ActiveGlowCell.IsValid || !ActiveGlowCell.InBounds(map))
                return;

            // Draw a bright cyan/emerald Waylith shader ring (MetaOverlay / MoteGlow) at the scene
            glowMat ??= MaterialPool.MatFrom("Things/Mote/PowerBeam", ShaderDatabase.MoteGlow, new Color(0.25f, 0.95f, 0.85f, 0.85f));
            Vector3 pos = ActiveGlowCell.ToVector3ShiftedWithAltitude(AltitudeLayer.MoteOverhead);
            Matrix4x4 matrix = Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(3.2f, 1f, 3.2f));
            Graphics.DrawMesh(MeshPool.plane10, matrix, glowMat, 0);
        }

        public override void FinalizeInit()
        {
            base.FinalizeInit();
            // Demonstrates how a compatible mod cleanly restores a still-valid opportunity after save/reload!
            if (ActiveGlowCell.IsValid && ActiveGlowHandle == 0)
            {
                ActiveGlowHandle = SpoilCheckBridge.OpenOpportunity(DemoAlphaMod.SecretGlowingCap, new BridgeOpportunityContext
                {
                    Map = map,
                    FocusCell = ActiveGlowCell,
                    FramingRadiusCells = 4.5f
                });
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref ActiveGlowCell, "activeGlowCell", IntVec3.Invalid);
        }
    }

    public static class DemoAlphaDebugActions
    {
        [DebugAction("SpoilCheck Demo Alpha", "1. Open Glowing Cap window at camera center", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void OpenGlowingCapAtCamera()
        {
            var map = Find.CurrentMap;
            var cell = Find.CameraDriver.MapPosition;
            var comp = map.GetComponent<MapComponent_DemoAlpha>();
            comp.ActiveGlowCell = cell;
            var subjects = new List<Thing>();
            var colonists = map.mapPawns.FreeColonistsSpawned;
            var pawn = colonists.Count > 0 ? colonists[0] : null;
            if (pawn != null) subjects.Add(pawn);

            comp.ActiveGlowHandle = SpoilCheckBridge.OpenOpportunity(DemoAlphaMod.SecretGlowingCap, new BridgeOpportunityContext
            {
                Map = map,
                FocusCell = cell,
                Subjects = subjects,
                FramingRadiusCells = 4.5f
            });
            Log.Message($"[DemoAlpha] Opened Glowing Cap opportunity handle={comp.ActiveGlowHandle} at {cell}");
        }

        [DebugAction("SpoilCheck Demo Alpha", "2. Close Glowing Cap window", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void CloseGlowingCap()
        {
            var comp = Find.CurrentMap.GetComponent<MapComponent_DemoAlpha>();
            if (comp.ActiveGlowHandle > 0)
            {
                SpoilCheckBridge.CloseOpportunity(comp.ActiveGlowHandle);
                comp.ActiveGlowHandle = 0;
            }
            comp.ActiveGlowCell = IntVec3.Invalid;
            Log.Message("[DemoAlpha] Closed Glowing Cap opportunity.");
        }

        [DebugAction("SpoilCheck Demo Alpha", "3. Trigger Instant Spore Burst on first colonist (offscreen test)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void TriggerSporeBurstOnColonist()
        {
            var map = Find.CurrentMap;
            var colonists = map.mapPawns.FreeColonistsSpawned;
            var pawn = colonists.Count > 0 ? colonists[0] : null;
            if (pawn == null) return;
            bool ok = SpoilCheckBridge.NotifyInstant(DemoAlphaMod.SecretSporeBurst, new BridgeOpportunityContext
            {
                Map = map,
                FocusCell = pawn.Position,
                Subjects = new List<Thing> { pawn },
                FramingRadiusCells = 4.0f
            });
            Log.Message($"[DemoAlpha] Instant Spore Burst triggered on {pawn.LabelShort} at {pawn.Position}: validated={ok}");
        }

        [DebugAction("SpoilCheck Demo Alpha", "4. Open Attentive Mycelium Echo window at camera", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void OpenAttentiveEcho()
        {
            var map = Find.CurrentMap;
            var cell = Find.CameraDriver.MapPosition;
            var comp = map.GetComponent<MapComponent_DemoAlpha>();
            comp.ActiveAttentiveHandle = SpoilCheckBridge.OpenOpportunity(DemoAlphaMod.SecretMyceliumEcho, new BridgeOpportunityContext
            {
                Map = map,
                FocusCell = cell,
                FramingRadiusCells = 4.5f
            });
            Log.Message($"[DemoAlpha] Opened Attentive Echo handle={comp.ActiveAttentiveHandle} at {cell}");
        }

        [DebugAction("SpoilCheck Demo Alpha", "5. Log Effective Secret Options", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void LogEffectiveOptions()
        {
            Log.Message($"[DemoAlpha] EffectiveSporePotencyPct={DemoAlphaMod.EffectiveSporePotencyPct:0.#} EffectiveHarmonicBloom={DemoAlphaMod.EffectiveHarmonicBloom} BridgeStatus={SpoilCheckBridge.Status}");
        }
    }
}
