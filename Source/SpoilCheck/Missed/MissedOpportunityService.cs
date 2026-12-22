using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using SpoilCheck.Core;
using SpoilCheck.Profiles;
using SpoilCheck.Testing;
using SpoilCheck.UI;
using UnityEngine;
using Verse;

namespace SpoilCheck.Missed
{
    public static class MissedOpportunityService
    {
        private sealed class PendingMissed
        {
            public SecretDefinition Def;
            public Map FixedMap;
            public IntVec3 FixedCell;
            public float QueuedRealtime;
            public string TestSessionContextToken;
        }

        private static readonly List<PendingMissed> pendingBatch = new List<PendingMissed>();
        private const float BatchWindowSeconds = 1.25f;

        private static readonly string[] HumorousKeys =
        {
            "SpoilCheck_Missed_Humor_1",
            "SpoilCheck_Missed_Humor_2",
            "SpoilCheck_Missed_Humor_3",
            "SpoilCheck_Missed_Humor_4"
        };

        public static void ResetRuntimeState()
        {
            pendingBatch.Clear();
        }

        public static void ClearTestSessionPending()
        {
            for (int i = pendingBatch.Count - 1; i >= 0; i--)
            {
                if (!string.IsNullOrEmpty(pendingBatch[i]?.TestSessionContextToken))
                    pendingBatch.RemoveAt(i);
            }
        }

        public static void ConsiderMissed(SecretDefinition def, ActiveOpportunity opp)
        {
            if (SpoilCheckTestSessionManager.IsDiscoverySuppressed)
                return;
            if (opp != null && !SpoilCheckTestSessionManager.MatchesCurrentContext(opp.TestSessionContextToken))
                return;

            var settings = SpoilCheckMod.Settings;
            if (settings != null && !settings.EnableMissedOpportunityLetters)
                return;

            if (def == null || opp == null || !def.AllowMissedOpportunityLetter)
                return;

            // Only observable secrets should generate missed opportunity letters
            bool isObservable = (def.ObservationFlags & (ObservationFlags.DirectObservation | ObservationFlags.Inspection)) != 0;
            if (!isObservable)
                return;

            // SC-03: Only emit a missed-opportunity letter if non-visual prerequisites were genuinely satisfied
            // (so the player actually could have discovered it by observing).
            if (!opp.WasEverEligibleForMissedLetter)
                return;

            var comp = ProfileManager.LocalGameComponent;
            var profile = ProfileManager.LocalProfile;
            if (comp == null || profile == null)
                return;

            // Never for already discovered or spoiled secrets
            var rec = profile.TryGetRecord(def.Id);
            if (rec != null && (rec.NaturallyDiscovered || rec.VoluntarilySpoiled))
                return;

            // Never for events hidden by fog of war
            Map map = opp.FixedEventMap ?? opp.Context?.ResolveMap();
            IntVec3 cell = opp.FixedEventCell.IsValid ? opp.FixedEventCell : (opp.Context?.ResolveFocusCell() ?? IntVec3.Invalid);
            if (map == null || !cell.IsValid || !cell.InBounds(map))
                return;
            if (map.fogGrid != null && map.fogGrid.IsFogged(cell))
                return;

            // Respect configurable cooldowns (default 12 in-game hours global, 5 in-game days per secret)
            int nowTick = Find.TickManager?.TicksGame ?? 0;
            int globalCooldownTicks = Mathf.RoundToInt((settings?.MissedGlobalCooldownHours ?? 12f) * GenDate.TicksPerHour);
            int perSecretCooldownTicks = Mathf.RoundToInt((settings?.MissedPerSecretCooldownDays ?? 5f) * GenDate.TicksPerDay);

            if (nowTick - comp.LastGlobalMissedLetterTick < globalCooldownTicks)
                return;
            if (nowTick - comp.GetLastMissedLetterTickForSecret(def.Id) < perSecretCooldownTicks)
                return;

            // Avoid duplicate entry in current batch for same secret
            for (int i = 0; i < pendingBatch.Count; i++)
            {
                if (string.Equals(pendingBatch[i].Def.Id, def.Id, StringComparison.Ordinal))
                    return;
            }

            pendingBatch.Add(new PendingMissed
            {
                Def = def,
                FixedMap = map,
                FixedCell = cell,
                QueuedRealtime = Time.realtimeSinceStartup,
                TestSessionContextToken = opp.TestSessionContextToken
            });
        }

        public static void FlushPendingGroupedLetters()
        {
            if (SpoilCheckTestSessionManager.IsDiscoverySuppressed)
                return;

            if (pendingBatch.Count == 0)
                return;

            if (Time.realtimeSinceStartup - pendingBatch[0].QueuedRealtime < BatchWindowSeconds)
                return;

            FlushBatchInternal();
        }

        internal static void FlushNowForQA()
        {
            if (SpoilCheckTestSessionManager.IsDiscoverySuppressed)
                return;

            if (pendingBatch.Count == 0)
                return;
            FlushBatchInternal();
        }

        private static void FlushBatchInternal()
        {
            if (SpoilCheckTestSessionManager.IsDiscoverySuppressed)
            {
                ClearTestSessionPending();
                return;
            }

            var comp = ProfileManager.LocalGameComponent;
            var settings = SpoilCheckMod.Settings;
            if (comp == null || (settings != null && !settings.EnableMissedOpportunityLetters))
            {
                pendingBatch.Clear();
                return;
            }

            // Re-filter against latest profile state AND active test-session context token so deferred
            // test notifications can NEVER fire after returning to Normal mode!
            var profile = ProfileManager.LocalProfile;
            var valid = new List<PendingMissed>();
            for (int i = 0; i < pendingBatch.Count; i++)
            {
                var item = pendingBatch[i];
                if (!SpoilCheckTestSessionManager.MatchesCurrentContext(item.TestSessionContextToken))
                    continue;
                var rec = profile?.TryGetRecord(item.Def.Id);
                if (rec == null || (!rec.NaturallyDiscovered && !rec.VoluntarilySpoiled))
                    valid.Add(item);
            }
            pendingBatch.Clear();

            if (valid.Count == 0)
                return;

            int nowTick = Find.TickManager?.TicksGame ?? 0;
            comp.LastGlobalMissedLetterTick = nowTick;
            for (int i = 0; i < valid.Count; i++)
                comp.SetLastMissedLetterTickForSecret(valid[i].Def.Id, nowTick);

            SnarkLevel snark = settings?.MissedSnarkLevel ?? SnarkLevel.Mysterious;
            bool sober = settings?.MissedUseSoberTone ?? false;

            string headline = sober
                ? "SpoilCheck_Missed_Sober".Translate().Resolve()
                : HumorousKeys[UnityEngine.Random.Range(0, HumorousKeys.Length)].Translate().Resolve();

            var letterDef = DefDatabase<LetterDef>.GetNamedSilentFail("SpoilCheck_MissedLetter") ?? LetterDefOf.NeutralEvent;
            var letter = (ChoiceLetter_SpoilCheckMissed)LetterMaker.MakeLetter(letterDef);
            letter.IsFromTestSession = SpoilCheckTestSessionManager.IsIsolatedSandboxActive;
            letter.Label = "SpoilCheck_Letter_MissedLabel".Translate();

            string body = headline;
            if (valid.Count > 1)
                body += "\n\n" + "SpoilCheck_Missed_GroupedCount".Translate(valid.Count).Resolve();

            var primary = valid[0];
            if (snark == SnarkLevel.Compassionate)
            {
                body += "\n\n" + "SpoilCheck_Missed_ModHint".Translate(SecretRegistry.GetModDisplayName(primary.Def.OwnerModPackageId)).Resolve();
            }
            else if (snark == SnarkLevel.Generous)
            {
                body += "\n\n" + "SpoilCheck_Missed_ModAndTitleHint".Translate(
                    SecretRegistry.GetModDisplayName(primary.Def.OwnerModPackageId),
                    primary.Def.GetTranslatedTitle()).Resolve();
            }

            letter.Text = body;

            // Ruthless: strictly NO lookTarget, NO indirect location hint!
            // Mysterious / Compassionate / Generous: FIXED past cell only (never follows a fleeing pawn!)
            if (snark >= SnarkLevel.Mysterious && primary.FixedMap != null && primary.FixedCell.IsValid)
            {
                letter.lookTargets = new LookTargets(new GlobalTargetInfo(primary.FixedCell, primary.FixedMap));
            }
            else
            {
                letter.lookTargets = LookTargets.Invalid;
            }

            if (letter.IsFromTestSession)
                SpoilCheckTestSessionManager.TrackTestLetter(letter);
            Find.LetterStack?.ReceiveLetter(letter);
        }
    }
}
