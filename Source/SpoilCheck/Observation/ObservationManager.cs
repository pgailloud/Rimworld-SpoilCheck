using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using SpoilCheck.Core;
using SpoilCheck.Missed;
using SpoilCheck.Photo;
using SpoilCheck.Polaroid;
using SpoilCheck.Profiles;
using SpoilCheck.Testing;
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

        /// <summary>
        /// Silently removes all opportunities created during an isolated test session without emitting
        /// any missed-opportunity letter and without affecting Normal-mode opportunities.
        /// </summary>
        public static void ClearTestSessionOpportunities()
        {
            for (int i = activeList.Count - 1; i >= 0; i--)
            {
                var opp = activeList[i];
                if (opp == null || string.IsNullOrEmpty(opp.TestSessionContextToken))
                    continue;
                opp.IsCancelled = true;
                opp.IsClosed = true;
                activeByHandle.Remove(opp.Handle);
                activeList.RemoveAt(i);
                if (retakeHandleBySecret.TryGetValue(opp.SecretId, out long rh) && rh == opp.Handle)
                    retakeHandleBySecret.Remove(opp.SecretId);
            }
            inFlightDiscoveryLocks.Clear();
        }

        public static bool IsOpportunityOpen(long handle)
        {
            return handle > 0 && activeByHandle.TryGetValue(handle, out var opp) && !opp.IsClosed && !opp.IsCancelled;
        }

        /// <summary>
        /// V1.1 / API v1.2 diagnostic: returns the number of currently open observation opportunities
        /// (optionally filtered by owner mod packageId). Useful for detecting forgotten open windows.
        /// </summary>
        public static int GetActiveOpportunityCount(string modPackageId = null)
        {
            string norm = SecretRegistry.NormalizePackageId(modPackageId);
            bool filterByMod = !string.IsNullOrEmpty(norm);
            int count = 0;
            for (int i = 0; i < activeList.Count; i++)
            {
                var o = activeList[i];
                if (o == null || o.IsClosed || o.IsCancelled)
                    continue;
                if (filterByMod)
                {
                    var def = SecretRegistry.TryGetSecret(o.SecretId);
                    if (def == null || !string.Equals(def.OwnerModPackageId, norm, StringComparison.OrdinalIgnoreCase))
                        continue;
                }
                count++;
            }
            return count;
        }

        /// <summary>
        /// V1.1 / API v1.2 diagnostic: returns distinct secret IDs that currently have at least one open opportunity
        /// (optionally filtered by owner mod packageId).
        /// </summary>
        public static string[] GetActiveOpportunitySecretIds(string modPackageId = null)
        {
            string norm = SecretRegistry.NormalizePackageId(modPackageId);
            bool filterByMod = !string.IsNullOrEmpty(norm);
            var ids = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < activeList.Count; i++)
            {
                var o = activeList[i];
                if (o == null || o.IsClosed || o.IsCancelled || string.IsNullOrEmpty(o.SecretId))
                    continue;
                if (filterByMod)
                {
                    var def = SecretRegistry.TryGetSecret(o.SecretId);
                    if (def == null || !string.Equals(def.OwnerModPackageId, norm, StringComparison.OrdinalIgnoreCase))
                        continue;
                }
                if (seen.Add(o.SecretId))
                    ids.Add(o.SecretId);
            }
            return ids.ToArray();
        }

        public static Map GetOpportunityMap(long handle)
        {
            if (handle > 0 && activeByHandle.TryGetValue(handle, out var opp) && !opp.IsClosed && !opp.IsCancelled)
                return opp.Context?.ResolveMap() ?? opp.FixedEventMap;
            return null;
        }

        public static float GetOpportunityAttentiveSeconds(long handle)
        {
            if (handle > 0 && activeByHandle.TryGetValue(handle, out var opp))
                return opp.AttentiveAccumulatedSeconds;
            return 0f;
        }

        internal static void StepActiveOpportunitiesForQA(float dtSeconds)
        {
            if (SpoilCheckTestSessionManager.IsDiscoverySuppressed)
                return;
            if (!ProfileManager.HasLocalGame || activeList.Count == 0)
                return;
            var profile = ProfileManager.LocalProfile;
            if (profile == null)
                return;

            for (int i = activeList.Count - 1; i >= 0; i--)
            {
                if (i >= activeList.Count)
                    continue;
                var opp = activeList[i];
                if (opp == null || opp.IsClosed || opp.IsCancelled || opp.WasValidatedThisOpportunity)
                    continue;
                if (!SpoilCheckTestSessionManager.MatchesCurrentContext(opp.TestSessionContextToken))
                    continue;
                var def = SecretRegistry.TryGetSecret(opp.SecretId);
                if (def == null || !SecretRegistry.IsSecretAvailable(def))
                    continue;
                if (EvaluateOpportunityNow(def, opp, dtSeconds, isInstant: false))
                {
                    TriggerDiscoveryOrSpoiledEncounter(def, profile, opp, isInstant: false);
                }
            }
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
            if (SpoilCheckTestSessionManager.IsDiscoverySuppressed)
                return false;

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
                FixedEventMap = ctx?.ResolveMap(),
                TestSessionContextToken = SpoilCheckTestSessionManager.CurrentContextToken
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
            if (SpoilCheckTestSessionManager.IsDiscoverySuppressed)
                return 0;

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
                FixedEventMap = ctx?.ResolveMap(),
                TestSessionContextToken = SpoilCheckTestSessionManager.CurrentContextToken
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

            // Never send missed opportunity letter if validated, cancelled, suppressed, mismatched test context,
            // or another valid opportunity for same secret is still open
            if (!opp.WasValidatedThisOpportunity &&
                !opp.IsCancelled &&
                !SpoilCheckTestSessionManager.IsDiscoverySuppressed &&
                SpoilCheckTestSessionManager.MatchesCurrentContext(opp.TestSessionContextToken) &&
                !HasOtherActiveOpportunity(opp.SecretId, excludeHandle: handle))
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
            if (SpoilCheckTestSessionManager.IsDiscoverySuppressed)
                return;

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

                // Defense-in-depth: never let an opportunity created in a test session validate against real profiles
                if (!SpoilCheckTestSessionManager.MatchesCurrentContext(opp.TestSessionContextToken))
                {
                    if (!string.IsNullOrEmpty(opp.TestSessionContextToken))
                    {
                        opp.IsCancelled = true;
                        opp.IsClosed = true;
                        activeByHandle.Remove(opp.Handle);
                        activeList.RemoveAt(i);
                    }
                    continue;
                }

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
            var prereqs = def.PrerequisiteFlags;
            var flags = def.ObservationFlags;

            // Legacy fast-path when no explicit PrerequisiteFlags are set and flags are Systematic/None
            if (prereqs == ObservationFlags.None && (flags == ObservationFlags.None || (flags & ObservationFlags.Systematic) != 0))
            {
                if (def.CombineMode == ConditionCombineMode.AnyOf || flags == ObservationFlags.Systematic || flags == ObservationFlags.None)
                    return true;
            }

            var ctx = opp.Context;
            Map map = ctx?.ResolveMap();
            IntVec3 focusCell = ctx?.ResolveFocusCell() ?? IntVec3.Invalid;

            bool cellValidAndUnfogged = map != null && focusCell.IsValid && focusCell.InBounds(map) &&
                                        (map.fogGrid == null || !map.fogGrid.IsFogged(focusCell));

            // Evaluate shared non-visual predicates AT MOST ONCE per frame even if present in both PrerequisiteFlags & ObservationFlags
            bool needColonist = ((prereqs | flags) & ObservationFlags.ColonistInvolved) != 0;
            bool needWitness = ((prereqs | flags) & ObservationFlags.ColonyWitness) != 0;
            bool needCustom = ((prereqs | flags) & ObservationFlags.CustomPredicate) != 0;

            bool colonistOk = needColonist && CheckColonistInvolved(ctx);
            bool witnessOk = needWitness && CheckColonyWitness(map, focusCell);
            bool customOk = needCustom && EvaluateCustomPredicateIsolated(def, opp);

            // V1.1: Explicit mandatory PrerequisiteFlags (ALL must pass before ObservationFlags are evaluated)
            if (prereqs != ObservationFlags.None)
            {
                bool prereqsMet = true;
                if ((prereqs & ObservationFlags.UnfoggedZone) != 0 && !cellValidAndUnfogged)
                    prereqsMet = false;
                if (prereqsMet && (prereqs & ObservationFlags.ColonistInvolved) != 0 && !colonistOk)
                    prereqsMet = false;
                if (prereqsMet && (prereqs & ObservationFlags.ColonyWitness) != 0 && !witnessOk)
                    prereqsMet = false;
                if (prereqsMet && (prereqs & ObservationFlags.CustomPredicate) != 0 && !customOk)
                    prereqsMet = false;
                if (prereqsMet && (prereqs & ObservationFlags.Inspection) != 0 && !CheckInspection(map, ctx))
                    prereqsMet = false;
                if (prereqsMet && (prereqs & ObservationFlags.DirectObservation) != 0 &&
                    !CheckDirectObservation(def, opp, map, focusCell, deltaRealtimeSeconds, isInstant))
                    prereqsMet = false;

                if (!prereqsMet)
                {
                    if (def.ObservationLevel == ObservationLevel.Attentive && !def.AttentiveCumulative)
                    {
                        opp.AttentiveAccumulatedSeconds = 0f;
                        opp.EligibleObservableSeconds = 0f;
                    }
                    return false;
                }

                // All mandatory prerequisites passed! If ObservationFlags is Systematic or None, discovery succeeds immediately.
                if (flags == ObservationFlags.None || (flags & ObservationFlags.Systematic) != 0)
                {
                    if (def.CombineMode == ConditionCombineMode.AnyOf || flags == ObservationFlags.Systematic || flags == ObservationFlags.None)
                        return true;
                }
            }

            bool hasUnfoggedReq = (flags & ObservationFlags.UnfoggedZone) != 0;
            bool hasColonistReq = (flags & ObservationFlags.ColonistInvolved) != 0;
            bool hasWitnessReq = (flags & ObservationFlags.ColonyWitness) != 0;
            bool hasDirectReq = (flags & ObservationFlags.DirectObservation) != 0;
            bool hasInspectReq = (flags & ObservationFlags.Inspection) != 0;
            bool hasCustomReq = (flags & ObservationFlags.CustomPredicate) != 0;
            bool hasVisualReq = hasDirectReq || hasInspectReq;

            bool unfogged = !hasUnfoggedReq || cellValidAndUnfogged;

            // SC-03: Determine whether ALL non-visual prerequisites are satisfied right now,
            // meaning the secret is genuinely discoverable if the player observes it.
            bool nonVisualPrerequisitesMet;
            if (def.CombineMode == ConditionCombineMode.AllOf)
            {
                nonVisualPrerequisitesMet =
                    unfogged &&
                    (!hasColonistReq || colonistOk) &&
                    (!hasWitnessReq || witnessOk) &&
                    (!hasCustomReq || customOk);
            }
            else
            {
                // In AnyOf mode, the secret is observable-discoverable as long as it has a visual path
                // and the target cell is unfogged (not hidden by fog of war) — and any explicit PrerequisiteFlags already passed above.
                nonVisualPrerequisitesMet = hasVisualReq && cellValidAndUnfogged;
            }

            // SC-08: If the only visual discovery path requires sustained Attentive duration,
            // only mark the opportunity as eligible for a missed-opportunity letter once the player
            // actually had >= AttentiveDurationSeconds of unobstructed real time (including while paused)
            // with all non-visual prerequisites satisfied.
            bool requiresAttentiveDuration =
                hasDirectReq &&
                def.ObservationLevel == ObservationLevel.Attentive &&
                (def.CombineMode == ConditionCombineMode.AllOf || !hasInspectReq);

            if (hasVisualReq && nonVisualPrerequisitesMet && cellValidAndUnfogged)
            {
                if (!requiresAttentiveDuration)
                {
                    opp.WasEverEligibleForMissedLetter = true;
                }
                else if (!isInstant)
                {
                    float requiredSeconds = Mathf.Max(0.1f, def.AttentiveDurationSeconds);
                    if (!IsSceneObscuredByMenu() && deltaRealtimeSeconds > 0f)
                        opp.EligibleObservableSeconds += deltaRealtimeSeconds;
                    if (opp.EligibleObservableSeconds >= requiredSeconds)
                        opp.WasEverEligibleForMissedLetter = true;
                }
            }
            else if (requiresAttentiveDuration && !def.AttentiveCumulative)
            {
                opp.EligibleObservableSeconds = 0f;
            }

            // SC-04 & SC-08: If AllOf non-visual prerequisites are not met, reset continuous attentive progress
            // and continuous eligible duration (do not let stale progress carry over across prerequisite breaks).
            if (def.CombineMode == ConditionCombineMode.AllOf && !nonVisualPrerequisitesMet)
            {
                if (def.ObservationLevel == ObservationLevel.Attentive && !def.AttentiveCumulative)
                {
                    opp.AttentiveAccumulatedSeconds = 0f;
                    opp.EligibleObservableSeconds = 0f;
                }
                return false;
            }

            bool directOk = hasDirectReq && CheckDirectObservation(def, opp, map, focusCell, deltaRealtimeSeconds, isInstant);
            bool inspectOk = hasInspectReq && CheckInspection(map, ctx);

            if (def.CombineMode == ConditionCombineMode.AnyOf)
            {
                if (hasColonistReq && colonistOk) return true;
                if (hasWitnessReq && witnessOk && (!hasUnfoggedReq || unfogged)) return true;
                if (hasCustomReq && customOk && (!hasUnfoggedReq || unfogged)) return true;
                if (hasDirectReq && directOk) return true;
                if (hasInspectReq && inspectOk) return true;
                if (hasUnfoggedReq && !hasColonistReq && !hasWitnessReq && !hasCustomReq && !hasDirectReq && !hasInspectReq && unfogged) return true;
                return false;
            }

            // AllOf: non-visual prerequisites already verified true above; now verify visual flags
            if (hasDirectReq && !directOk) return false;
            if (hasInspectReq && !inspectOk) return false;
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
            // SC-04: Opening a menu suspends the attentive timer WITHOUT resetting accumulated progress!
            if (IsSceneObscuredByMenu())
                return false;

            if (map == null || map != Find.CurrentMap || !focusCell.IsValid)
            {
                ResetAttentiveIfContinuous(def, opp);
                return false;
            }

            if (map.fogGrid != null && map.fogGrid.IsFogged(focusCell))
            {
                ResetAttentiveIfContinuous(def, opp);
                return false;
            }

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
            {
                ResetAttentiveIfContinuous(def, opp);
                return false;
            }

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
                    // Zoomed out too far -> reset timer if continuous (default), preserve if cumulative
                    ResetAttentiveIfContinuous(def, opp);
                    return false;

                default:
                    return false;
            }
        }

        private static void ResetAttentiveIfContinuous(SecretDefinition def, ActiveOpportunity opp)
        {
            if (def.ObservationLevel == ObservationLevel.Attentive && !def.AttentiveCumulative)
                opp.AttentiveAccumulatedSeconds = 0f;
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
            if (SpoilCheckTestSessionManager.IsDiscoverySuppressed || !SpoilCheckTestSessionManager.MatchesCurrentContext(opp?.TestSessionContextToken))
                return;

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
                if (SpoilCheckTestSessionManager.IsIsolatedSandboxActive)
                    SpoilCheckTestSessionManager.RecordDiscoveryInCurrentSequence();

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
            letter.IsFromTestSession = SpoilCheckTestSessionManager.IsIsolatedSandboxActive;
            letter.Label = "SpoilCheck_Letter_DiscoveryLabel".Translate(def.GetTranslatedTitle());
            letter.Text = "SpoilCheck_Letter_DiscoveryText".Translate(def.GetTranslatedTitle(), SecretRegistry.GetModDisplayName(def.OwnerModPackageId), rec.FirstEncounterDateLabel);

            if (ctx == null || !ctx.HideLocationInLetter)
            {
                if (map != null && cell.IsValid && cell.InBounds(map))
                    letter.lookTargets = new LookTargets(new GlobalTargetInfo(cell, map));
            }
            if (letter.IsFromTestSession)
                SpoilCheckTestSessionManager.TrackTestLetter(letter);
            Find.LetterStack?.ReceiveLetter(letter);
        }

        private static void SendSpoiledEncounterLetter(SecretDefinition def, Map map, IntVec3 cell, OpportunityContext ctx)
        {
            var letterDef = DefDatabase<LetterDef>.GetNamedSilentFail("SpoilCheck_SpoiledEncounterLetter") ?? LetterDefOf.NeutralEvent;
            var letter = (ChoiceLetter_SpoilCheckDiscovery)LetterMaker.MakeLetter(letterDef);
            letter.SecretId = def.Id;
            letter.InitialOpportunityHandle = 0; // Never allow photo retake on spoiled encounter
            letter.IsSpoiledEncounter = true;
            letter.IsFromTestSession = SpoilCheckTestSessionManager.IsIsolatedSandboxActive;
            letter.Label = "SpoilCheck_Letter_SpoiledEncounterLabel".Translate(def.GetTranslatedTitle());
            letter.Text = "SpoilCheck_Letter_SpoiledEncounterText".Translate(def.GetTranslatedTitle());

            if (ctx == null || !ctx.HideLocationInLetter)
            {
                if (map != null && cell.IsValid && cell.InBounds(map))
                    letter.lookTargets = new LookTargets(new GlobalTargetInfo(cell, map));
            }
            if (letter.IsFromTestSession)
                SpoilCheckTestSessionManager.TrackTestLetter(letter);
            Find.LetterStack?.ReceiveLetter(letter);
        }
    }
}
