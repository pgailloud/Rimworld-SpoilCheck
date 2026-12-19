using System.Collections.Generic;
using LudeonTK;
using SpoilCheck.Bridge;
using Verse;

namespace SpoilCheckDemoSynergy
{
    public sealed class DemoSynergyMod : Mod
    {
        public const string SecretLuminescentRust = "demo.synergy.luminescent_rust";

        public DemoSynergyMod(ModContentPack content) : base(content)
        {
            SpoilCheckManifestGenerated.RegisterAll();
        }
    }

    public static class DemoSynergyDebugActions
    {
        [DebugAction("SpoilCheck Demo Synergy", "Trigger Alpha+Beta Interaction at camera", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void TriggerInteractionAtCamera()
        {
            var map = Find.CurrentMap;
            var cell = Find.CameraDriver.MapPosition;
            var subjects = new List<Thing>();
            var cols = map.mapPawns.FreeColonistsSpawned;
            if (cols.Count > 0) subjects.Add(cols[0]);

            bool ok = SpoilCheckBridge.NotifyInstant(DemoSynergyMod.SecretLuminescentRust, new BridgeOpportunityContext
            {
                Map = map,
                FocusCell = cell,
                Subjects = subjects,
                FramingRadiusCells = 5.0f
            });
            Log.Message($"[DemoSynergy] Triggered interaction '{DemoSynergyMod.SecretLuminescentRust}' at {cell}: validated={ok}");
        }
    }
}
