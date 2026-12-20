using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace SpoilCheck.Compat
{
    /// <summary>
    /// Grouped startup notification dialog shown once per (mod, version combination) when one or more
    /// compatible mods report a real ABI / feature incompatibility with the installed Spoil Check version.
    /// Never discloses any secret IDs or secret content.
    /// </summary>
    public sealed class Dialog_SpoilCheckCompatibility : Window
    {
        private readonly List<ModIntegrationCompatEntry> entries;
        private Vector2 scrollPos;
        private float lastContentHeight = 200f;
        private bool acknowledged;

        public override Vector2 InitialSize => new Vector2(680f, 470f);

        public Dialog_SpoilCheckCompatibility(List<ModIntegrationCompatEntry> problematicEntries)
        {
            entries = problematicEntries ?? new List<ModIntegrationCompatEntry>();
            forcePause = true;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;
            doCloseX = true;
        }

        public override void PreClose()
        {
            base.PreClose();
            if (!acknowledged)
            {
                acknowledged = true;
                ModCompatibilityManager.AcknowledgeWarnings(entries, persistSettings: true);
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 32f), "SpoilCheck_Compat_DialogTitle".Translate().Resolve());
            Text.Font = GameFont.Small;

            Rect introRect = new Rect(inRect.x, inRect.y + 36f, inRect.width, 46f);
            Widgets.Label(introRect, "SpoilCheck_Compat_DialogIntro".Translate(entries.Count).Resolve());

            Rect listOutRect = new Rect(inRect.x, inRect.y + 88f, inRect.width, inRect.height - 142f);
            Rect listViewRect = new Rect(0f, 0f, listOutRect.width - 18f, Mathf.Max(listOutRect.height, lastContentHeight));
            Widgets.BeginScrollView(listOutRect, ref scrollPos, listViewRect);
            var listing = new Listing_Standard();
            listing.Begin(listViewRect);

            for (int i = 0; i < entries.Count; i++)
            {
                DrawCompatEntryCard(listing, entries[i]);
                listing.Gap(6f);
            }

            lastContentHeight = listing.CurHeight + 12f;
            listing.End();
            Widgets.EndScrollView();

            // Footer buttons: Copy diagnostic | Open settings | Close
            float btnY = inRect.yMax - 38f;
            float btnW = (inRect.width - 20f) / 3f;

            if (Widgets.ButtonText(new Rect(inRect.x, btnY, btnW, 34f), "SpoilCheck_Compat_CopyDiagnostic".Translate().Resolve()))
            {
                GUIUtility.systemCopyBuffer = ModCompatibilityManager.BuildSanitizedDiagnosticReport();
                Messages.Message("SpoilCheck_Compat_CopiedToast".Translate().Resolve(), MessageTypeDefOf.TaskCompletion, historical: false);
            }

            if (Widgets.ButtonText(new Rect(inRect.x + btnW + 10f, btnY, btnW, 34f), "SpoilCheck_Compat_OpenSettings".Translate().Resolve()))
            {
                var scMod = LoadedModManager.GetMod<SpoilCheckMod>();
                Close();
                if (scMod != null)
                    Find.WindowStack.Add(new Dialog_ModSettings(scMod));
            }

            if (Widgets.ButtonText(new Rect(inRect.x + (btnW + 10f) * 2f, btnY, btnW, 34f), "Close".Translate().Resolve()))
            {
                Close();
            }
        }

        public static void DrawCompatEntryCard(Listing_Standard listing, ModIntegrationCompatEntry entry)
        {
            if (listing == null || entry == null)
                return;

            var prevColor = GUI.color;
            GUI.color = GetStatusColor(entry.Status);
            listing.Label($"{entry.ModName} ({entry.ModPackageId}) — {GetStatusLabel(entry.Status)}");
            GUI.color = prevColor;

            string metaLine = "SpoilCheck_Compat_EntryVersions".Translate(
                entry.BridgeVersion ?? "unknown",
                $"v{entry.ExpectedApiMajor}.{entry.MinApiMinor}+").Resolve();
            listing.Label(metaLine);

            if (!string.IsNullOrEmpty(entry.DetailMessage))
            {
                GUI.color = new Color(0.84f, 0.84f, 0.84f);
                listing.Label("SpoilCheck_Compat_EntryCause".Translate(entry.DetailMessage).Resolve());
                GUI.color = prevColor;
            }

            if (entry.RecommendedAction != ModCompatAction.None)
            {
                GUI.color = new Color(0.95f, 0.88f, 0.62f);
                listing.Label("SpoilCheck_Compat_EntryAction".Translate(GetActionLabel(entry.RecommendedAction)).Resolve());
                GUI.color = prevColor;
            }

            listing.GapLine(4f);
        }

        public static Color GetStatusColor(ModCompatStatus status) => status switch
        {
            ModCompatStatus.Compatible => new Color(0.65f, 0.92f, 0.68f),
            ModCompatStatus.DegradedUpdateSpoilCheck => new Color(0.98f, 0.82f, 0.45f),
            ModCompatStatus.IncompatibleUpdateSpoilCheck => new Color(0.98f, 0.55f, 0.45f),
            ModCompatStatus.IncompatibleContactModAuthor => new Color(0.98f, 0.48f, 0.48f),
            ModCompatStatus.Faulted => new Color(0.98f, 0.42f, 0.42f),
            _ => Color.white
        };

        public static string GetStatusLabel(ModCompatStatus status) => status switch
        {
            ModCompatStatus.Compatible => "SpoilCheck_Compat_Status_Compatible".Translate().Resolve(),
            ModCompatStatus.DegradedUpdateSpoilCheck => "SpoilCheck_Compat_Status_Degraded".Translate().Resolve(),
            ModCompatStatus.IncompatibleUpdateSpoilCheck => "SpoilCheck_Compat_Status_IncompatUpdateSC".Translate().Resolve(),
            ModCompatStatus.IncompatibleContactModAuthor => "SpoilCheck_Compat_Status_IncompatContactAuthor".Translate().Resolve(),
            ModCompatStatus.Faulted => "SpoilCheck_Compat_Status_Faulted".Translate().Resolve(),
            _ => status.ToString()
        };

        public static string GetActionLabel(ModCompatAction action) => action switch
        {
            ModCompatAction.UpdateSpoilCheck => "SpoilCheck_Compat_Action_UpdateSpoilCheck".Translate().Resolve(),
            ModCompatAction.ContactModAuthor => "SpoilCheck_Compat_Action_ContactAuthor".Translate().Resolve(),
            _ => "SpoilCheck_Compat_Action_None".Translate().Resolve()
        };
    }
}
