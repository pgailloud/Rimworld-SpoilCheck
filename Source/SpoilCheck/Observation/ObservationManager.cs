using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using SpoilCheck.Core;
using SpoilCheck.Missed;
using SpoilCheck.Photo;
using SpoilCheck.Polaroid;
using SpoilCheck.Profiles;
using SpoilCheck.UI;
using UnityEngine;
using Verse;

namespace SpoilCheck.Observation
{
    public static class ObservationManager
    {
        private static long nextHandle = 1;
        private static readonly Dictionary<long, ActiveOpportunity> activeByHandle = new Dictionary<long, ActiveOpportunity>();
        private static readonly List<ActiveOpportunity> activeList = new List<ActiveOpportunity>();

        // Atomic per-(profileId, secretId) validation lock to guarantee strict uniqueness even on simultaneous validation
        private static readonly HashSet<string> inFlightDiscoveryLocks = new HashSet<string>(StringComparer.Ordinal);

        // Track which initial discovery opportunity handle currently permits manual photo retake for a secret
        private static readonly Dictionary<string, long> retakeHandleBySecret = new Dictionary<string, long>(StringComparer.Ordinal);

        public static void ResetRuntimeState()
        {
            activeByHandle.Clear();
            activeList.Clear();
            inFlightDiscoveryLocks.Clear();
            retakeHandleBySecret.Clear();
            WaylithPhotoCapture.CloseManualViewfinder();
            MissedOpportunityService.ResetRuntimeState();
        }

        public static bool IsOpportunityOpen(long handle)
        {
            return handle > 0 && activeByHandle.TryGetValue(handle, out var opp) && !opp.IsClosed && !opp.IsCancelled;
        }

        public static bool CanRetakePhoto(string secretId, out long activeInitialHandle)
        {
            activeInitialHandle = 0;
            if (string.IsNullOrEmpty(secretId))
                return false;
            if (retakeHandleBySecret.TryGetValue(secretId, out long h) && IsOpportunityOpen(h))
            {
                activeInitialHandle = h;
                return true;
            }
            retakeHandleBySecret.Remove(secretId);
            return false;
        }

        public static bool NotifyInstant(string secretId, OpportunityContext ctx)
        {
            if (!ProfileManager.HasLocalGame)
                return false;

            var def = SecretRegistry.TryGetSecret(secretId);
            if (def == null || !SecretRegistry.IsSecretAvailable(def))
                return false;

            var profile = ProfileManager.LocalProfile;
            if (profile == null)
                return false;

            var tempOpp = new ActiveOpportunity
            {
                Handle = 0,
                SecretId = secretId,
                Context = ctx ?? new OpportunityContext(),
                FixedEventCell = ctx?.ResolveFocusCell() ?? IntVec3.Invalid,
                FixedEventMap = ctx?.ResolveMap()
            };

            if (EvaluateOpportunityNow(def, tempOpp, deltaRealtimeSeconds: 0f, isInstant: true))
            {
                TriggerDiscoveryOrSpoiledEncounter(def, profile, tempOpp, isInstant: true);
                return true;
            }

            // Instant observable event that failed observation -> eligible for missed opportunity letter
            // only if not already discovered/spoiled, not hidden by fog, and no other active opportunity for this secret
            if (!HasOtherActiveOpportunity(secretId, excludeHandle: 0))
            {
                MissedOpportunityService.ConsiderMissed(def, tempOpp);
            }
            return false;
        }

        public static long OpenOpportunity(string secretId, OpportunityContext ctx)
        {
            if (!ProfileManager.HasLocalGame)
                return 0;

            var def = SecretRegistry.TryGetSecret(secretId);
            if (def == null || !SecretRegistry.IsSecretAvailable(def))
                return 0;

            long handle = nextHandle++;
            var opp = new ActiveOpportunity
            {
                Handle = handle,
                SecretId = secretId,
                Context = ctx ?? new OpportunityContext(),
                FixedEventCell = ctx?.ResolveFocusCell() ?? IntVec3.Invalid,
                FixedEventMap = ctx?.ResolveMap()
            };

            activeByHandle[handle] = opp;
            activeList.Add(opp);

            // Evaluate immediately on open (allows instant validation if colonist involved / already looking)
            var profile = ProfileManager.LocalProfile;
            if (profile != null && EvaluateOpportunityNow(def, opp, deltaRealtimeSeconds: 0f, isInstant: false))
            {
                TriggerDiscoveryOrSpoiledEncounter(def, profile, opp, isInstant: false);
            }

            return handle;
        }

        public static void UpdateOpportunity(long handle, OpportunityContext ctx)
        {
            if (handle <= 0 || !activeByHandle.TryGetValue(handle, out var opp) || opp.IsClosed || opp.IsCancelled)
                return;

            opp.Context = ctx ?? opp.Context;
            if (!opp.FixedEventCell.IsValid && ctx != null)
            {
                opp.FixedEventCell = ctx.ResolveFocusCell();
                opp.FixedEventMap = ctx.ResolveMap();
            }
        }

        public static void CloseOpportunity(long handle)
        {
            if (handle <= 0 || !activeByHandle.TryGetValue(handle, out var opp))
                return;

            opp.IsClosed = true;
            activeByHandle.Remove(handle);
            activeList.Remove(opp);

            if (retakeHandleBySecret.TryGetValue(opp.SecretId, out long retakeH) && retakeH == handle)
                retakeHandleBySecret.Remove(opp.SecretId);

            // Never send missed opportunity letter if validated, cancelled, or another valid opportunity for same secret is still open
            if (!opp.WasValidatedThisOpportunity && !opp.IsCancelled && !HasOtherActiveOpportunity(opp.SecretId, excludeHandle: handle))
            {
                var def = SecretRegistry.TryGetSecret(opp.SecretId);
                if (def != null)
                    MissedOpportunityService.ConsiderMissed(def, opp);
            }
        }

        /// <summary>
        /// Explicitly cancels an opportunity without ever triggering a missed-opportunity letter
        /// and without ever removing an already-acquired discovery.
        /// </summary>
        public static void CancelOpportunity(long handle)
        {
            if (handle <= 0 || !activeByHandle.TryGetValue(handle, out var opp))
                return;

            opp.IsCancelled = true;
            opp.IsClosed = true;
            activeByHandle.Remove(handle);
            activeList.Remove(opp);

            if (retakeHandleBySecret.TryGetValue(opp.SecretId, out long retakeH) && retakeH == handle)
                retakeHandleBySecret.Remove(opp.SecretId);
        }

        /// <summary>
        /// Runs every UI frame (including while game is PAUSED) with zero work when no opportunities are active.
        /// </summary>
        public static void UpdateActiveOpportunitiesRealtime()
        {
            if (!ProfileManager.HasLocalGame)
                return;

            MissedOpportunityService.FlushPendingGroupedLetters();

            if (activeList.Count == 0)
                return;

            var profile = ProfileManager.LocalProfile;
            if (profile == null)
                return;

            float dt = Mathf.Min(0.1f, Time.unscaledDeltaTime);

            // Iterate over snapshot in case a discovery triggers callbacks that open/close opportunities
            for (int i = activeList.Count - 1; i >= 0; i--)
            {
                if (i >= activeList.Count)
                    continue;
                var opp = activeList[i];
                if (opp == null || opp.IsClosed || opp.IsCancelled || opp.WasValidatedThisOpportunity)
                    continue;

                var def = SecretRegistry.TryGetSecret(opp.SecretId);
                if (def == null || !SecretRegistry.IsSecretAvailable(def))
                    continue;

                if (EvaluateOpportunityNow(def, opp, dt, isInstant: false))
                {
                    TriggerDiscoveryOrSpoiledEncounter(def, profile, opp, isInstant: false);
                }
            }
        }

        private static bool HasOtherActiveOpportunity(string secretId, long excludeHandle)
        {
            for (int i = 0; i < activeList.Count; i++)
            {
                var o = activeList[i];
                if (o != null && o.Handle != excludeHandle && !o.IsClosed && !o.IsCancelled &&
                    string.Equals(o.SecretId, secretId, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        public static bool IsSceneObscuredByMenu()
        {
            if (WorldRendererUtility.WorldRendered)
                return true;

            var ws = Find.WindowStack;
            if (ws == null)
                return false;

            if (ws.WindowsForcePause)
                return true;

            // Any open dialog window (mod settings, dialogs, pause menu) obscures the playfield
            for (int i = 0; i < ws.Windows.Count; i++)
            {
                var w = ws.Windows[i];
                if (w != null && !(w is ImmediateWindow) && !(w is MainTabWindow_Inspect) && !(w is MainTabWindow_Architect))
                    return true;
            }

            // Main tab windows (SpoilCheck, Research, History, etc.) cover the playfield
            if (Find.MainTabsRoot != null && Find.MainTabsRoot.OpenTab != null &&
                Find.MainTabsRoot.OpenTab != MainButtonDefOf.Inspect &&
                Find.MainTabsRoot.OpenTab != MainButtonDefOf.Architect)
            {
                return true;
            }

            return false;
        }

        private static bool EvaluateOpportunityNow(SecretDefinition def, ActiveOpportunity opp, float deltaRealtimeSeconds, bool isInstant)
        {
            var flags = def.ObservationFlags;
            if (flags == ObservationFlags.None || (flags & ObservationFlags.Systematic) != 0)
            {
                if (def.CombineMode == ConditionCombineMode.AnyOf || flags == ObservationFlags.Systematic || flags == ObservationFlags.None)
                    return true;
            }

            var ctx = opp.Context;
            Map map = ctx?.ResolveMap();
            IntVec3 focusCell = ctx?.ResolveFocusCell() ?? IntVec3.Invalid;

            // Fog-of-war hard gate when UnfoggedZone is requested
            bool unfogged = true;
            if ((flags & ObservationFlags.UnfoggedZone) != 0)
            {
                unfogged = map != null && focusCell.IsValid && focusCell.InBounds(map) &&
                           (map.fogGrid == null || !map.fogGrid.IsFogged(focusCell));
                if (!unfogged && def.CombineMode == ConditionCombineMode.AllOf)
                    return false;
            }

            var results = new List<bool>(6);
            if ((flags & ObservationFlags.Systematic) != 0)
                results.Add(true);
            if ((flags & ObservationFlags.UnfoggedZone) != 0)
                results.Add(unfogged);
            if ((flags & ObservationFlags.ColonistInvolved) != 0)
                results.Add(CheckColonistInvolved(ctx));
            if ((flags & ObservationFlags.ColonyWitness) != 0)
                results.Add(CheckColonyWitness(map, focusCell));
            if ((flags & ObservationFlags.DirectObservation) != 0)
                results.Add(CheckDirectObservation(def, opp, map, focusCell, deltaRealtimeSeconds, isInstant));
            if ((flags & ObservationFlags.Inspection) != 0)
                results.Add(CheckInspection(map, ctx));
            if ((flags & ObservationFlags.CustomPredicate) != 0)
                results.Add(EvaluateCustomPredicateIsolated(def, opp));

            if (results.Count == 0)
                return true;

            if (def.CombineMode == ConditionCombineMode.AnyOf)
            {
                // Even in AnyOf, if UnfoggedZone is required alongside other conditions, never discover through fog unless ColonistInvolved
                for (int i = 0; i < results.Count; i++)
                {
                    if (results[i])
                    {
                        if ((flags & ObservationFlags.UnfoggedZone) != 0 && !unfogged && !CheckColonistInvolved(ctx))
                            continue;
                        return true;
                    }
                }
                return false;
            }

            for (int i = 0; i < results.Count; i++)
            {
                if (!results[i])
                    return false;
            }
            return true;
        }

        private static bool CheckColonistInvolved(OpportunityContext ctx)
        {
            if (ctx?.Subjects == null)
                return false;
            for (int i = 0; i < ctx.Subjects.Count; i++)
            {
                if (ctx.Subjects[i] is Pawn p && p.IsColonist)
                    return true;
            }
            return false;
        }

        private static bool CheckColonyWitness(Map map, IntVec3 focusCell)
        {
            if (map == null || !focusCell.IsValid)
                return false;
            var colonists = map.mapPawns?.FreeColonistsSpawned;
            if (colonists == null)
                return false;
            for (int i = 0; i < colonists.Count; i++)
            {
                var c = colonists[i];
                if (c == null || c.Dead || c.Downed || !c.Awake())
                    continue;
                if (c.Position.DistanceTo(focusCell) <= 22f && GenSight.LineOfSight(c.Position, focusCell, map, skipFirstCell: true))
                    return true;
            }
            return false;
        }

        private static bool CheckInspection(Map map, OpportunityContext ctx)
        {
            if (map == null || map != Find.CurrentMap || IsSceneObscuredByMenu() || ctx?.Subjects == null)
                return false;
            var sel = Find.Selector;
            if (sel == null)
                return false;
            for (int i = 0; i < ctx.Subjects.Count; i++)
            {
                var t = ctx.Subjects[i];
                if (t != null && t.Spawned && t.Map == map && sel.IsSelected(t))
                    return true;
            }
            return false;
        }

        private static bool CheckDirectObservation(SecretDefinition def, ActiveOpportunity opp, Map map, IntVec3 focusCell, float dt, bool isInstant)
        {
            if (map == null || map != Find.CurrentMap || !focusCell.IsValid)
                return false;

            if (IsSceneObscuredByMenu())
                return false;

            if (map.fogGrid != null && map.fogGrid.IsFogged(focusCell))
                return false;

            if (def.ObservationLevel == ObservationLevel.Inspection)
                return CheckInspection(map, opp.Context);

            var driver = Find.CameraDriver;
            if (driver == null)
                return false;

            CellRect viewRect = driver.CurrentViewRect;
            bool inView = viewRect.Contains(focusCell);
            if (!inView && opp.Context?.Subjects != null)
            {
                for (int i = 0; i < opp.Context.Subjects.Count; i++)
                {
                    var t = opp.Context.Subjects[i];
                    if (t != null && t.Spawned && t.Map == map && viewRect.Contains(t.Position))
                    {
                        inView = true;
                        break;
                    }
                }
            }

            if (!inView)
                return false;

            float rootSize = driver.RootSize;
            CameraZoomRange zoom = driver.CurrentZoom;

            switch (def.ObservationLevel)
            {
                case ObservationLevel.Panoramic:
                    opp.WasEverObserved = true;
                    return true;

                case ObservationLevel.Normal:
                    if (zoom <= CameraZoomRange.Middle || rootSize <= 24.5f)
                    {
                        opp.WasEverObserved = true;
                        return true;
                    }
                    return false;

                case ObservationLevel.Close:
                    if (zoom <= CameraZoomRange.Close || rootSize <= 14.5f)
                    {
                        opp.WasEverObserved = true;
                        return true;
                    }
                    return false;

                case ObservationLevel.Attentive:
                    if (zoom <= CameraZoomRange.Middle || rootSize <= 24.5f)
                    {
                        opp.WasEverObserved = true;
                        if (isInstant)
                            return def.AttentiveDurationSeconds <= 0f;
                        opp.AttentiveAccumulatedSeconds += dt;
                        return opp.AttentiveAccumulatedSeconds >= Mathf.Max(0.1f, def.AttentiveDurationSeconds);
                    }
                    return false;

                default:
                    return false;
            }
        }

        private static bool EvaluateCustomPredicateIsolated(SecretDefinition def, ActiveOpportunity opp)
        {
            if (opp.CustomPredicateDisabled || opp.Context?.CustomPredicate == null)
                return false;
            try
            {
                return opp.Context.CustomPredicate();
            }
            catch (Exception ex)
            {
                opp.CustomPredicateErrorCount++;
                Log.ErrorOnce(
                    $"[SpoilCheck] Isolated exception in CustomPredicate for secret '{def.Id}' (mod '{def.OwnerModPackageId}'): {ex}",
                    def.Id.GetHashCode() ^ 0x51A7);
                if (opp.CustomPredicateErrorCount >= 3)
                {
                    opp.CustomPredicateDisabled = true;
                    Log.Warning($"[SpoilCheck] Disabled faulty CustomPredicate on opportunity {opp.Handle} for secret '{def.Id}' to protect other mods.");
                }
                return false;
            }
        }

        private static void TriggerDiscoveryOrSpoiledEncounter(SecretDefinition def, SecretProfile profile, ActiveOpportunity opp, bool isInstant)
        {
            string lockKey = $"{profile.ProfileId}::{def.Id}";
            if (!inFlightDiscoveryLocks.Add(lockKey))
                return;

            try
            {
                opp.WasValidatedThisOpportunity = true;
                var rec = profile.GetOrCreateRecord(def.Id);
                if (rec == null)
                    return;

                // Already naturally discovered -> never overwrite first memory, never re-notify
                if (rec.NaturallyDiscovered)
                    return;

                // Already spoiled and already encountered -> never overwrite first date, never re-notify
                if (rec.VoluntarilySpoiled && rec.EncounteredInGame)
                    return;

                Map map = opp.Context?.ResolveMap() ?? opp.FixedEventMap;
                IntVec3 cell = opp.Context?.ResolveFocusCell() ?? opp.FixedEventCell;
                string dateLabel = ProfileManager.FormatCurrentInGameDate(map);
                long absTicks = Find.TickManager?.TicksAbs ?? 0;

                // Case A: Already VoluntarilySpoiled -> record first encounter date + sober letter, NO photo, NO Polaroid animation
                if (rec.VoluntarilySpoiled)
                {
                    rec.EncounteredInGame = true;
                    if (rec.FirstEncounterAbsTicks < 0)
                    {
                        rec.FirstEncounterAbsTicks = absTicks;
                        rec.FirstEncounterDateLabel = dateLabel;
                    }
                    ProfileManager.NotifyProfileMutated(profile);

                    if (Prefs.DevMode)
                        Log.Message($"[SpoilCheck] Encountered spoiled secretId='{def.Id}' profile='{profile.ProfileId}'");

                    SendSpoiledEncounterLetter(def, map, cell, opp.Context);
                    return;
                }

                // Case B: First Natural Discovery! (Whether Hidden or HintObtained)
                rec.NaturallyDiscovered = true;
                rec.EncounteredInGame = true;
                rec.FirstEncounterAbsTicks = absTicks;
                rec.FirstEncounterDateLabel = dateLabel;
                rec.Unread = true;

                // Capture photo IMMEDIATELY (even in pause, even offscreen!)
                var captureResult = WaylithPhotoCapture.CaptureOpportunity(opp.Context);
                if (captureResult.Success && !string.IsNullOrEmpty(captureResult.PhotoId))
                {
                    rec.PhotoId = captureResult.PhotoId;
                }
                else
                {
                    rec.PhotoId = null; // Neutral placeholder used on render; discovery is NEVER blocked
                }

                // Track initial opportunity for manual photo retake ONLY if this is an open window (not instant)
                if (!isInstant && opp.Handle > 0 && !opp.IsClosed)
                {
                    opp.IsInitialDiscoveryOpportunity = true;
                    retakeHandleBySecret[def.Id] = opp.Handle;
                }

                // Mark any other simultaneous open opportunities of this same secret as already validated
                for (int i = 0; i < activeList.Count; i++)
                {
                    var other = activeList[i];
                    if (other != null && other.Handle != opp.Handle &&
                        string.Equals(other.SecretId, def.Id, StringComparison.Ordinal))
                    {
                        other.WasValidatedThisOpportunity = true;
                    }
                }

                ProfileManager.NotifyProfileMutated(profile);

                if (Prefs.DevMode)
                    Log.Message($"[SpoilCheck] Discovered secretId='{def.Id}' photoId='{rec.PhotoId ?? "fallback"}' profile='{profile.ProfileId}'");

                // Enqueue Polaroid animation (plays sequentially if simultaneous discoveries occur)
                PolaroidOverlayController.EnqueueDiscovery(def, rec, opp.Context);

                // Send single discovery letter
                SendDiscoveryLetter(def, rec, map, cell, opp.Context, opp.IsInitialDiscoveryOpportunity ? opp.Handle : 0);
            }
            finally
            {
                inFlightDiscoveryLocks.Remove(lockKey);
            }
        }

        private static void SendDiscoveryLetter(SecretDefinition def, SecretRecord rec, Map map, IntVec3 cell, OpportunityContext ctx, long initialOpportunityHandle)
        {
            var letterDef = DefDatabase<LetterDef>.GetNamedSilentFail("SpoilCheck_DiscoveryLetter") ?? LetterDefOf.PositiveEvent;
            var letter = (ChoiceLetter_SpoilCheckDiscovery)LetterMaker.MakeLetter(letterDef);
            letter.SecretId = def.Id;
            letter.InitialOpportunityHandle = initialOpportunityHandle;
            letter.Label = "SpoilCheck_Letter_DiscoveryLabel".Translate(def.GetTranslatedTitle());
            letter.Text = "SpoilCheck_Letter_DiscoveryText".Translate(def.GetTranslatedTitle(), SecretRegistry.GetModDisplayName(def.OwnerModPackageId), rec.FirstEncounterDateLabel);

            if (ctx == null || !ctx.HideLocationInLetter)
            {
                if (map != null && cell.IsValid && cell.InBounds(map))
                    letter.lookTargets = new LookTargets(new GlobalTargetInfo(cell, map));
            }
            Find.LetterStack?.ReceiveLetter(letter);
        }

        private static void SendSpoiledEncounterLetter(SecretDefinition def, Map map, IntVec3 cell, OpportunityContext ctx)
        {
            var letterDef = DefDatabase<LetterDef>.GetNamedSilentFail("SpoilCheck_SpoiledEncounterLetter") ?? LetterDefOf.NeutralEvent;
            var letter = (ChoiceLetter_SpoilCheckDiscovery)LetterMaker.MakeLetter(letterDef);
            letter.SecretId = def.Id;
            letter.InitialOpportunityHandle = 0; // Never allow photo retake on spoiled encounter
            letter.IsSpoiledEncounter = true;
            letter.Label = "SpoilCheck_Letter_SpoiledEncounterLabel".Translate(def.GetTranslatedTitle());
            letter.Text = "SpoilCheck_Letter_SpoiledEncounterText".Translate(def.GetTranslatedTitle());

            if (ctx == null || !ctx.HideLocationInLetter)
            {
                if (map != null && cell.IsValid && cell.InBounds(map))
                    letter.lookTargets = new LookTargets(new GlobalTargetInfo(cell, map));
            }
            Find.LetterStack?.ReceiveLetter(letter);
        }
    }
}
