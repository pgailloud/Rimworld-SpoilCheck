using System.Collections.Generic;
using LudeonTK;
using SpoilCheck.Bridge;
using UnityEngine;
using Verse;

namespace MinimalIntegration
{
    public sealed class MinimalSettings : ModSettings
    {
        // Used only if Spoil Check is NOT installed
        public float FallbackPebbleBonusPct = 10f;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref FallbackPebbleBonusPct, "fallbackPebbleBonusPct", 10f);
        }
    }

    public sealed class MinimalIntegrationMod : Mod
    {
        public const string ModPkgId = "spoilcheck.example.minimal";
        public const string SecretId = "example.minimal.lucky_pebble";
        public const string OptionId = "example.minimal.pebble_bonus_pct";

        public static MinimalSettings Settings { get; private set; }

        public MinimalIntegrationMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<MinimalSettings>();
            // Generated automatically from Spoilers/spoilcheck_secrets.xml at build time
            SpoilCheckManifestGenerated.RegisterAll();
        }

        // Simulation code always reads the effective value (stays at 10f while hidden in active profile)
        public static float EffectiveBonusPct =>
            SpoilCheckBridge.GetEffectiveFloat(OptionId, 10f, Settings?.FallbackPebbleBonusPct ?? 10f);

        public override string SettingsCategory() => "Spoil Check Minimal Example";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var listing = new Listing_Standard();
            listing.Begin(inRect);
            SpoilCheckBridge.DrawModSecretOptionsHeader(listing, ModPkgId);
            SpoilCheckBridge.DrawFloatSecretOption(listing, OptionId, "Shiny Pebble Bonus (%)", ref Settings.FallbackPebbleBonusPct, 0f, 50f, "0", "%");
            listing.End();
        }
    }

    public static class MinimalDebugActions
    {
        [DebugAction("SpoilCheck Minimal Example", "Trigger Shiny Pebble at camera", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void TriggerExample()
        {
            var map = Find.CurrentMap;
            var cols = map.mapPawns.FreeColonistsSpawned;
            var subjects = cols.Count > 0 ? new List<Thing> { cols[0] } : new List<Thing>();
            SpoilCheckBridge.NotifyInstant(MinimalIntegrationMod.SecretId, new BridgeOpportunityContext
            {
                Map = map,
                FocusCell = Find.CameraDriver.MapPosition,
                Subjects = subjects
            });
        }
    }
}
