using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using SpoilCheck.Core;
using SpoilCheck.Guides;
using SpoilCheck.Observation;
using SpoilCheck.Photo;
using SpoilCheck.Profiles;
using UnityEngine;
using Verse;

namespace SpoilCheck.UI
{
    public enum SecretSortMode
    {
        Title = 0,
        State = 1,
        Date = 2,
        Category = 3
    }

    public sealed class MainTabWindow_SpoilCheck : MainTabWindow
    {
        private const string InteractionsCollectionKey = "__INTERACTIONS__";

        private static int globalContextEpoch;

        private string selectedModOrCollection = InteractionsCollectionKey;
        private string selectedSecretId;
        private string searchQuery = string.Empty;
        private SecretDisplayState? stateFilter = SecretDisplayState.Discovered;
        private SecretCategory? categoryFilter;
        private SecretSortMode sortMode = SecretSortMode.Title;

        private int observedContextEpoch = -1;
        private string observedProfileId;
        private bool observedProfileIsGlobal;

        private bool HideUndiscoveredCounts => stateFilter.HasValue && stateFilter.Value != SecretDisplayState.Hidden;

        /// <summary>
        /// Thread-safe context invalidation (e.g., entering an isolated test sandbox).
        /// Forces the next open/render to reset filters, search, selection, and scroll positions before drawing.
        /// </summary>
        public static void MarkContextChanged()
        {
            System.Threading.Interlocked.Increment(ref globalContextEpoch);
        }

        /// <summary>
        /// Main-thread context reset (new game, load save including same colony, return to main menu, test session exit).
        /// </summary>
        public static void ResetStateForContextChange()
        {
            MarkContextChanged();
            try
            {
                var def = DefDatabase<MainButtonDef>.GetNamedSilentFail("SpoilCheck_MainTab");
                if (def?.TabWindow is MainTabWindow_SpoilCheck win)
                {
                    win.ResetInstanceViewState();
                    win.observedContextEpoch = -1;
                    win.observedProfileId = null;
                }
            }
            catch
            {
                // Safe during early startup or entry transitions where DefDatabase/UI is unavailable
            }
        }

        private void ResetInstanceViewState()
        {
            stateFilter = SecretDisplayState.Discovered;
            categoryFilter = null;
            searchQuery = string.Empty;
            selectedSecretId = null;
            selectedModOrCollection = InteractionsCollectionKey;
            sortMode = SecretSortMode.Title;
            leftScroll = Vector2.zero;
            centerScroll = Vector2.zero;
            rightScroll = Vector2.zero;
        }

        private void SyncContextBeforeRenderOrAction(SecretProfile viewed)
        {
            int curEpoch = System.Threading.Volatile.Read(ref globalContextEpoch);
            string curProfileId = viewed?.ProfileId;
            bool curIsGlobal = viewed?.IsGlobal ?? false;

            bool contextChanged =
                observedContextEpoch != curEpoch ||
                observedProfileIsGlobal != curIsGlobal ||
                !string.Equals(observedProfileId, curProfileId, StringComparison.Ordinal);

            if (!contextChanged)
                return;

            ResetInstanceViewState();
            observedContextEpoch = curEpoch;
            observedProfileId = curProfileId;
            observedProfileIsGlobal = curIsGlobal;
        }

        private Vector2 leftScroll;
        private Vector2 centerScroll;
        private Vector2 rightScroll;

        public override Vector2 RequestedTabSize => new Vector2(
            Mathf.Clamp(Verse.UI.screenWidth * 0.88f, 880f, 1380f),
            Mathf.Clamp(Verse.UI.screenHeight * 0.78f, 520f, 820f));

        public static void OpenToSecret(string secretId)
        {
            var def = DefDatabase<MainButtonDef>.GetNamedSilentFail("SpoilCheck_MainTab");
            if (def == null)
                return;

            Find.MainTabsRoot?.SetCurrentTab(def, playSound: true);
            if (def.TabWindow is MainTabWindow_SpoilCheck win)
            {
                win.FocusSecret(secretId);
            }
        }

        public void FocusSecret(string secretId)
        {
            var def = SecretRegistry.TryGetSecret(secretId);
            if (def == null)
                return;

            // If viewing Global while an active colony discovered/encountered this secret, switch view to Local
            if (ProfileManager.HasLocalGame && ProfileManager.LocalProfile != null &&
                ProfileManager.ViewedProfile != null && ProfileManager.ViewedProfile.IsGlobal &&
                ProfileManager.ViewedProfile.GetDisplayState(secretId) == SecretDisplayState.Hidden &&
                ProfileManager.LocalProfile.GetDisplayState(secretId) != SecretDisplayState.Hidden)
            {
                ProfileManager.ViewedProfile = ProfileManager.LocalProfile;
            }

            var viewed = ProfileManager.ViewedProfile ?? ProfileManager.LocalProfile ?? ProfileManager.GlobalProfile;

            // Synchronize context BEFORE applying targeted focus so the next DoWindowContents()
            // frame does NOT reset FocusSecret()'s selection/filter.
            SyncContextBeforeRenderOrAction(viewed);

            var targetState = viewed?.GetDisplayState(secretId) ?? SecretDisplayState.Hidden;

            // Never switch automatically to "All states" or "Hidden" (which could reveal other hidden secrets):
            // switch strictly to the targeted secret's own non-hidden state filter.
            if (targetState != SecretDisplayState.Hidden && stateFilter.HasValue && stateFilter.Value != targetState)
            {
                stateFilter = targetState;
            }

            searchQuery = string.Empty;
            if (categoryFilter.HasValue && categoryFilter.Value != def.Category)
            {
                categoryFilter = null;
            }

            selectedModOrCollection = def.Category == SecretCategory.Interaction
                ? InteractionsCollectionKey
                : def.OwnerModPackageId;
            selectedSecretId = secretId;
            leftScroll = Vector2.zero;
            centerScroll = Vector2.zero;
            rightScroll = Vector2.zero;
            MarkViewedIfUnread(secretId);
        }

        public override void PostOpen()
        {
            base.PostOpen();
            ProfileManager.EnsureGlobalLoaded();
            SyncContextBeforeRenderOrAction(ProfileManager.ViewedProfile);

            var mods = SecretRegistry.GetRegisteredModPackageIds();
            bool hasInteractions = SecretRegistry.GetAvailableInteractions().Any();
            if (string.IsNullOrEmpty(selectedModOrCollection) ||
                (selectedModOrCollection == InteractionsCollectionKey && !hasInteractions && mods.Count > 0) ||
                (selectedModOrCollection != InteractionsCollectionKey && !mods.Contains(selectedModOrCollection, StringComparer.OrdinalIgnoreCase)))
            {
                selectedModOrCollection = mods.Count > 0 ? mods[0] : InteractionsCollectionKey;
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            var viewed = ProfileManager.ViewedProfile;
            if (viewed == null)
                return;

            // Detect any context/profile change BEFORE drawing a single pixel (prevents fugitive frame leaks)
            SyncContextBeforeRenderOrAction(viewed);

            // 1. Top bar (Profile selector, copy button, search, sort, overall progression)
            float topBarHeight = ProfileManager.IsViewingNonGoverningProfile ? 92f : 68f;
            Rect topBar = new Rect(inRect.x, inRect.y, inRect.width, topBarHeight);
            DrawTopBar(topBar, viewed);

            // 2. Three adaptable vanilla zones
            float bodyY = topBar.yMax + 6f;
            float bodyH = inRect.height - (bodyY - inRect.y);
            float gap = 8f;
            float leftW = Mathf.Clamp(inRect.width * 0.22f, 190f, 270f);
            float centerW = Mathf.Clamp(inRect.width * 0.34f, 270f, 430f);
            float rightW = Mathf.Max(280f, inRect.width - leftW - centerW - gap * 2f);

            Rect leftRect = new Rect(inRect.x, bodyY, leftW, bodyH);
            Rect centerRect = new Rect(leftRect.xMax + gap, bodyY, centerW, bodyH);
            Rect rightRect = new Rect(centerRect.xMax + gap, bodyY, rightW, bodyH);

            DrawLeftColumn(leftRect, viewed);
            DrawCenterColumn(centerRect, viewed);
            DrawRightColumn(rightRect, viewed);
        }

        private void DrawTopBar(Rect rect, SecretProfile viewed)
        {
            // Row 1: Profile selector + Rename + Copy + Overall progression summary
            Rect row1 = new Rect(rect.x, rect.y, rect.width, 30f);

            string profileLabel = viewed.IsGlobal
                ? "SpoilCheck_UI_ProfileGlobalLabel".Translate(viewed.ProfileName).Resolve()
                : "SpoilCheck_UI_ProfileLocalLabel".Translate(viewed.ProfileName).Resolve();

            Rect profBtn = new Rect(row1.x, row1.y, 240f, 28f);
            if (Widgets.ButtonText(profBtn, profileLabel))
            {
                var opts = new List<FloatMenuOption>();
                if (ProfileManager.HasLocalGame && ProfileManager.LocalProfile != null)
                {
                    opts.Add(new FloatMenuOption(
                        "SpoilCheck_UI_ProfileLocalLabel".Translate(ProfileManager.LocalProfile.ProfileName).Resolve(),
                        () =>
                        {
                            ProfileManager.ViewedProfile = ProfileManager.LocalProfile;
                            SyncContextBeforeRenderOrAction(ProfileManager.ViewedProfile);
                        }));
                }
                opts.Add(new FloatMenuOption(
                    "SpoilCheck_UI_ProfileGlobalLabel".Translate(ProfileManager.GlobalProfile.ProfileName).Resolve(),
                    () =>
                    {
                        ProfileManager.ViewedProfile = ProfileManager.GlobalProfile;
                        SyncContextBeforeRenderOrAction(ProfileManager.ViewedProfile);
                    }));
                Find.WindowStack.Add(new FloatMenu(opts));
            }

            Rect renameBtn = new Rect(profBtn.xMax + 6f, row1.y, 82f, 28f);
            if (Widgets.ButtonText(renameBtn, "SpoilCheck_UI_RenameProfile".Translate().Resolve()))
            {
                Find.WindowStack.Add(new Dialog_SpoilCheckRenameProfile(viewed));
            }

            Rect copyBtn = new Rect(renameBtn.xMax + 6f, row1.y, 155f, 28f);
            if (Widgets.ButtonText(copyBtn, "SpoilCheck_UI_CopyProfiles".Translate().Resolve()))
            {
                OpenCopyProfilesMenu();
            }

            // Overall progression readout: never leak hidden /total counts when filtered away from Hidden/All
            Rect progRect = new Rect(copyBtn.xMax + 12f, row1.y, row1.xMax - (copyBtn.xMax + 12f), 28f);
            Text.Anchor = TextAnchor.MiddleRight;
            Text.Font = GameFont.Small;
            if (HideUndiscoveredCounts)
            {
                int matchingCount = CountMatchingState(SecretRegistry.GetAvailableSecrets(), viewed, stateFilter.Value);
                Widgets.Label(progRect, "SpoilCheck_UI_ProgressFilteredOnly".Translate(GetStateLabel(stateFilter.Value), matchingCount).Resolve());
            }
            else
            {
                ComputeProgression(SecretRegistry.GetAvailableSecrets().Where(s => s.Category != SecretCategory.Interaction), viewed,
                    out int total, out int natural, out int known, out int encountered);
                Widgets.Label(progRect, "SpoilCheck_UI_ProgressSummary".Translate(natural, known, encountered, total).Resolve());
            }
            Text.Anchor = TextAnchor.UpperLeft;

            // Row 2: Search + Sort + Universal Guide stock readout
            Rect row2 = new Rect(rect.x, row1.yMax + 5f, rect.width, 28f);
            Rect searchLabelRect = new Rect(row2.x, row2.y, 68f, 26f);
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(searchLabelRect, "SpoilCheck_UI_Search".Translate().Resolve());
            Text.Anchor = TextAnchor.UpperLeft;

            Rect searchFieldRect = new Rect(searchLabelRect.xMax + 4f, row2.y + 1f, 230f, 24f);
            searchQuery = Widgets.TextField(searchFieldRect, searchQuery ?? string.Empty);

            Rect sortBtn = new Rect(searchFieldRect.xMax + 8f, row2.y, 160f, 26f);
            if (Widgets.ButtonText(sortBtn, "SpoilCheck_UI_SortBy".Translate(GetSortLabel(sortMode)).Resolve()))
            {
                var sortOpts = new List<FloatMenuOption>();
                foreach (SecretSortMode mode in Enum.GetValues(typeof(SecretSortMode)))
                {
                    var captured = mode;
                    sortOpts.Add(new FloatMenuOption(GetSortLabel(captured), () => sortMode = captured));
                }
                Find.WindowStack.Add(new FloatMenu(sortOpts));
            }

            if (ProfileManager.HasLocalGame)
            {
                int guides = UniversalGuideService.CountAccessibleGuidesOnCurrentMap();
                Rect guideRect = new Rect(sortBtn.xMax + 12f, row2.y, row2.xMax - (sortBtn.xMax + 12f), 26f);
                Text.Anchor = TextAnchor.MiddleRight;
                Widgets.Label(guideRect, "SpoilCheck_UI_AvailableGuides".Translate(guides).Resolve());
                Text.Anchor = TextAnchor.UpperLeft;
            }

            // Optional Row 3: Clear banner when viewing Global Profile during an active game
            if (ProfileManager.IsViewingNonGoverningProfile)
            {
                Rect banner = new Rect(rect.x, row2.yMax + 4f, rect.width, 22f);
                Widgets.DrawBoxSolid(banner, new Color(0.24f, 0.29f, 0.36f, 0.85f));
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(banner, "SpoilCheck_UI_ViewingGlobalBanner".Translate(ProfileManager.LocalProfile?.ProfileName ?? "").Resolve());
                Text.Anchor = TextAnchor.UpperLeft;
                Text.Font = GameFont.Small;
            }
        }

        private void DrawLeftColumn(Rect rect, SecretProfile viewed)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(6f);

            var mods = SecretRegistry.GetRegisteredModPackageIds();
            var interactions = SecretRegistry.GetAvailableInteractions().ToList();
            bool hasAnyRegistered = mods.Count > 0 || interactions.Count > 0;

            if (!hasAnyRegistered)
            {
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = Color.gray;
                Widgets.Label(inner, "SpoilCheck_UI_NoCompatibleMods".Translate().Resolve());
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
                return;
            }

            if (HideUndiscoveredCounts)
            {
                DrawLeftColumnFiltered(inner, viewed, mods, interactions);
                return;
            }

            float rowH = 38f;
            float viewH = rowH + 14f + mods.Count * rowH + 8f;
            Rect viewRect = new Rect(0f, 0f, inner.width - 16f, Mathf.Max(inner.height, viewH));

            Widgets.BeginScrollView(inner, ref leftScroll, viewRect);
            float y = 0f;

            // Interactions dedicated collection with its OWN independent progression
            ComputeProgression(interactions, viewed, out int iTotal, out int iNat, out int iKnown, out _);
            DrawCollectionRow(
                new Rect(0f, y, viewRect.width, rowH - 2f),
                "SpoilCheck_Category_Interaction".Translate().Resolve(),
                $"{iNat}/{iTotal} ({iKnown})",
                selectedModOrCollection == InteractionsCollectionKey,
                () =>
                {
                    selectedModOrCollection = InteractionsCollectionKey;
                    selectedSecretId = null;
                });
            y += rowH + 4f;

            Widgets.DrawLineHorizontal(0f, y, viewRect.width);
            y += 8f;

            // Mods list (progression strictly for main collection; interactions never reduce mod's main %)
            for (int i = 0; i < mods.Count; i++)
            {
                string pkg = mods[i];
                var mainSecrets = SecretRegistry.GetMainCollectionSecretsForMod(pkg);
                ComputeProgression(mainSecrets, viewed, out int mTotal, out int mNat, out int mKnown, out _);
                string modName = SecretRegistry.GetModDisplayName(pkg);
                string sub = mTotal > 0 ? $"{mNat}/{mTotal} ({mKnown})" : "—";

                DrawCollectionRow(
                    new Rect(0f, y, viewRect.width, rowH - 2f),
                    modName,
                    sub,
                    string.Equals(selectedModOrCollection, pkg, StringComparison.OrdinalIgnoreCase),
                    () =>
                    {
                        selectedModOrCollection = pkg;
                        selectedSecretId = null;
                    });
                y += rowH;
            }

            Widgets.EndScrollView();
        }

        private void DrawLeftColumnFiltered(Rect inner, SecretProfile viewed, IReadOnlyList<string> mods, List<SecretDefinition> interactions)
        {
            var targetState = stateFilter.Value;
            int iMatch = CountMatchingState(interactions, viewed, targetState);
            bool showInteractions = iMatch > 0;

            var visibleMods = new List<(string Pkg, string Name, int Count)>();
            for (int i = 0; i < mods.Count; i++)
            {
                string pkg = mods[i];
                int mMatch = CountMatchingState(SecretRegistry.GetAllVisibleSecretsForMod(pkg), viewed, targetState);
                if (mMatch > 0)
                {
                    visibleMods.Add((pkg, SecretRegistry.GetModDisplayName(pkg), mMatch));
                }
            }

            if (!showInteractions && visibleMods.Count == 0)
            {
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = Color.gray;
                string emptyKey = targetState == SecretDisplayState.Discovered
                    ? "SpoilCheck_UI_LeftEmptyDiscovered"
                    : "SpoilCheck_UI_LeftEmptyFilter";
                Widgets.Label(inner, emptyKey.Translate().Resolve());
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
                return;
            }

            // Ensure current selection points to a visible non-empty row
            bool currentSelectionVisible =
                (selectedModOrCollection == InteractionsCollectionKey && showInteractions) ||
                visibleMods.Any(m => string.Equals(m.Pkg, selectedModOrCollection, StringComparison.OrdinalIgnoreCase));
            if (!currentSelectionVisible)
            {
                selectedModOrCollection = visibleMods.Count > 0 ? visibleMods[0].Pkg : InteractionsCollectionKey;
                selectedSecretId = null;
            }

            float rowH = 38f;
            float viewH = (showInteractions ? rowH + 4f : 0f)
                + (showInteractions && visibleMods.Count > 0 ? 10f : 0f)
                + visibleMods.Count * rowH + 8f;
            Rect viewRect = new Rect(0f, 0f, inner.width - 16f, Mathf.Max(inner.height, viewH));

            Widgets.BeginScrollView(inner, ref leftScroll, viewRect);
            float y = 0f;

            if (showInteractions)
            {
                DrawCollectionRow(
                    new Rect(0f, y, viewRect.width, rowH - 2f),
                    "SpoilCheck_Category_Interaction".Translate().Resolve(),
                    iMatch.ToString(),
                    selectedModOrCollection == InteractionsCollectionKey,
                    () =>
                    {
                        selectedModOrCollection = InteractionsCollectionKey;
                        selectedSecretId = null;
                    });
                y += rowH + 4f;

                if (visibleMods.Count > 0)
                {
                    Widgets.DrawLineHorizontal(0f, y, viewRect.width);
                    y += 8f;
                }
            }

            for (int i = 0; i < visibleMods.Count; i++)
            {
                var entry = visibleMods[i];
                DrawCollectionRow(
                    new Rect(0f, y, viewRect.width, rowH - 2f),
                    entry.Name,
                    entry.Count.ToString(),
                    string.Equals(selectedModOrCollection, entry.Pkg, StringComparison.OrdinalIgnoreCase),
                    () =>
                    {
                        selectedModOrCollection = entry.Pkg;
                        selectedSecretId = null;
                    });
                y += rowH;
            }

            Widgets.EndScrollView();
        }

        private static void DrawCollectionRow(Rect rect, string title, string counter, bool selected, Action onClick)
        {
            if (selected)
                Widgets.DrawHighlightSelected(rect);
            else if (Mouse.IsOver(rect))
                Widgets.DrawHighlight(rect);

            Rect titleRect = new Rect(rect.x + 6f, rect.y + 2f, rect.width - 72f, rect.height - 4f);
            Rect countRect = new Rect(rect.xMax - 64f, rect.y + 2f, 58f, rect.height - 4f);

            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(titleRect, title.Truncate(titleRect.width));
            Text.Anchor = TextAnchor.MiddleRight;
            var prev = GUI.color;
            GUI.color = new Color(0.76f, 0.80f, 0.84f);
            Text.Font = GameFont.Tiny;
            Widgets.Label(countRect, counter);
            Text.Font = GameFont.Small;
            GUI.color = prev;
            Text.Anchor = TextAnchor.UpperLeft;

            if (Widgets.ButtonInvisible(rect))
                onClick?.Invoke();
        }

        private void DrawCenterColumn(Rect rect, SecretProfile viewed)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(6f);

            // Filter bar (State + Category)
            Rect filterBar = new Rect(inner.x, inner.y, inner.width, 28f);
            Rect stateBtn = new Rect(filterBar.x, filterBar.y, filterBar.width * 0.5f - 3f, 26f);
            Rect catBtn = new Rect(stateBtn.xMax + 6f, filterBar.y, filterBar.width * 0.5f - 3f, 26f);

            string stateLbl = stateFilter.HasValue ? GetStateLabel(stateFilter.Value) : "SpoilCheck_UI_FilterAllStates".Translate().Resolve();
            if (Widgets.ButtonText(stateBtn, stateLbl))
            {
                var opts = new List<FloatMenuOption>
                {
                    new FloatMenuOption("SpoilCheck_UI_FilterAllStates".Translate().Resolve(), () => stateFilter = null)
                };
                foreach (SecretDisplayState st in Enum.GetValues(typeof(SecretDisplayState)))
                {
                    var captured = st;
                    opts.Add(new FloatMenuOption(GetStateLabel(captured), () => stateFilter = captured));
                }
                Find.WindowStack.Add(new FloatMenu(opts));
            }

            string catLbl = categoryFilter.HasValue ? GetCategoryLabel(categoryFilter.Value) : "SpoilCheck_UI_FilterAllCategories".Translate().Resolve();
            if (Widgets.ButtonText(catBtn, catLbl))
            {
                var opts = new List<FloatMenuOption>
                {
                    new FloatMenuOption("SpoilCheck_UI_FilterAllCategories".Translate().Resolve(), () => categoryFilter = null)
                };
                foreach (SecretCategory c in Enum.GetValues(typeof(SecretCategory)))
                {
                    var captured = c;
                    opts.Add(new FloatMenuOption(GetCategoryLabel(captured), () => categoryFilter = captured));
                }
                Find.WindowStack.Add(new FloatMenu(opts));
            }

            var items = BuildFilteredSortedSecrets(viewed);
            Rect listOuter = new Rect(inner.x, filterBar.yMax + 6f, inner.width, inner.height - 34f);

            if (items.Count == 0)
            {
                selectedSecretId = null;
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = Color.gray;
                bool hasAnyRegistered = SecretRegistry.GetRegisteredModPackageIds().Count > 0 || SecretRegistry.GetAvailableInteractions().Any();
                string emptyMsg;
                if (!hasAnyRegistered)
                    emptyMsg = "SpoilCheck_UI_NoCompatibleMods".Translate().Resolve();
                else if (stateFilter == SecretDisplayState.Discovered && string.IsNullOrWhiteSpace(searchQuery) && !categoryFilter.HasValue)
                    emptyMsg = "SpoilCheck_UI_NoDiscoveredYet".Translate().Resolve();
                else
                    emptyMsg = "SpoilCheck_UI_NoSecretsMatch".Translate().Resolve();
                Widgets.Label(listOuter, emptyMsg);
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
                return;
            }

            if (string.IsNullOrEmpty(selectedSecretId) || !items.Any(s => s.Id == selectedSecretId))
                selectedSecretId = items[0].Id;

            float rowH = 48f;
            Rect viewRect = new Rect(0f, 0f, listOuter.width - 16f, Mathf.Max(listOuter.height, items.Count * rowH));
            Widgets.BeginScrollView(listOuter, ref centerScroll, viewRect);

            for (int i = 0; i < items.Count; i++)
            {
                var s = items[i];
                var rec = viewed.TryGetRecord(s.Id);
                var st = rec?.DisplayState ?? SecretDisplayState.Hidden;
                bool isSel = s.Id == selectedSecretId;

                Rect row = new Rect(0f, i * rowH, viewRect.width, rowH - 3f);
                if (isSel)
                    Widgets.DrawHighlightSelected(row);
                else if (i % 2 == 1)
                    Widgets.DrawAltRect(row);
                if (Mouse.IsOver(row))
                    Widgets.DrawHighlight(row);

                // Title (always free for available secrets)
                Rect tRect = new Rect(row.x + 8f, row.y + 3f, row.width - 16f, 22f);
                string titlePrefix = (rec != null && rec.Unread) ? "• " : "";
                Widgets.Label(tRect, (titlePrefix + s.GetTranslatedTitle()).Truncate(tRect.width));

                // Sub-row: Category + State badge
                Rect subRect = new Rect(row.x + 8f, row.y + 25f, row.width - 16f, 18f);
                Text.Font = GameFont.Tiny;
                var prevC = GUI.color;
                GUI.color = GetStateColor(st);
                Widgets.Label(subRect, $"{GetCategoryLabel(s.Category)}  ·  {GetStateLabel(st)}");
                GUI.color = prevC;
                Text.Font = GameFont.Small;

                if (Widgets.ButtonInvisible(row))
                {
                    selectedSecretId = s.Id;
                    MarkViewedIfUnread(s.Id);
                }
            }

            Widgets.EndScrollView();
        }

        private void DrawRightColumn(Rect rect, SecretProfile viewed)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(10f);

            var def = SecretRegistry.TryGetSecret(selectedSecretId);
            if (def == null)
            {
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = Color.gray;
                Widgets.Label(inner, "SpoilCheck_UI_SelectSecretPrompt".Translate().Resolve());
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
                return;
            }

            var rec = viewed.TryGetRecord(def.Id);
            var state = rec?.DisplayState ?? SecretDisplayState.Hidden;
            bool isGoverningLocal = ProfileManager.HasLocalGame && !viewed.IsGlobal;

            // Compute dynamic scrollable content height accurately
            float contentW = inner.width - 16f;
            float estH = EstimateDetailHeight(def, rec, state, contentW, isGoverningLocal);
            Rect viewRect = new Rect(0f, 0f, contentW, Mathf.Max(inner.height, estH));

            Widgets.BeginScrollView(inner, ref rightScroll, viewRect);
            float y = 0f;

            // Header: Enigmatic Title
            Text.Font = GameFont.Medium;
            float titleH = Text.CalcHeight(def.GetTranslatedTitle(), contentW);
            Widgets.Label(new Rect(0f, y, contentW, titleH), def.GetTranslatedTitle());
            Text.Font = GameFont.Small;
            y += titleH + 4f;

            // Metadata line: State | Category | Involved mods
            var prevC = GUI.color;
            GUI.color = GetStateColor(state);
            string modsStr = string.Join(", ", def.RelatedModPackageIds.Select(SecretRegistry.GetModDisplayName));
            if (string.IsNullOrEmpty(modsStr))
                modsStr = SecretRegistry.GetModDisplayName(def.OwnerModPackageId);
            string meta = $"{GetStateLabel(state)}  |  {GetCategoryLabel(def.Category)}  |  {modsStr}";
            float metaH = Text.CalcHeight(meta, contentW);
            Widgets.Label(new Rect(0f, y, contentW, metaH), meta);
            GUI.color = prevC;
            y += metaH + 8f;

            Widgets.DrawLineHorizontal(0f, y, contentW);
            y += 10f;

            // Memory section (Polaroid ONLY for natural discovery; date-only for Spoiled & Encountered)
            if (state == SecretDisplayState.Discovered)
            {
                y = DrawPolaroidMemoryCard(contentW, y, def, rec, isGoverningLocal);
            }
            else if (state == SecretDisplayState.SpoiledAndEncountered)
            {
                string dateTxt = "SpoilCheck_UI_FirstEncounterDate".Translate(rec?.FirstEncounterDateLabel ?? "—").Resolve();
                Widgets.Label(new Rect(0f, y, contentW, 24f), dateTxt);
                y += 28f;
            }

            // Section 2: Field Guide / Hint
            y = DrawSectionHeader(contentW, y, "SpoilCheck_UI_SectionHint".Translate().Resolve());
            if (rec != null && rec.CanReadHint)
            {
                string hintText = def.GetTranslatedHint();
                float hH = Mathf.Max(24f, Text.CalcHeight(hintText, contentW));
                Widgets.Label(new Rect(0f, y, contentW, hH), hintText);
                y += hH + 12f;
            }
            else
            {
                y = DrawLockedHintActions(contentW, y, def, viewed, isGoverningLocal);
            }

            // Section 3: Full Explanation / Reveal
            y = DrawSectionHeader(contentW, y, "SpoilCheck_UI_SectionReveal".Translate().Resolve());
            if (rec != null && rec.CanReadReveal)
            {
                string revText = def.GetTranslatedReveal();
                float rH = Mathf.Max(24f, Text.CalcHeight(revText, contentW));
                Widgets.Label(new Rect(0f, y, contentW, rH), revText);
                y += rH + 12f;
            }
            else
            {
                y = DrawLockedRevealActions(contentW, y, def, viewed);
            }

            // Section 4: Linked Secret Options summary (never leaks locked option labels!)
            if (def.LinkedOptionIds != null && def.LinkedOptionIds.Count > 0)
            {
                y = DrawSectionHeader(contentW, y, "SpoilCheck_UI_SectionLinkedOptions".Translate().Resolve());
                int unlockedCount = 0;
                for (int i = 0; i < def.LinkedOptionIds.Count; i++)
                {
                    if (Options.SecretOptionsEngine.IsOptionUnlocked(def.LinkedOptionIds[i], viewed))
                        unlockedCount++;
                }
                string optSummary = "SpoilCheck_UI_LinkedOptionsSummary".Translate(unlockedCount, def.LinkedOptionIds.Count).Resolve();
                float oH = Mathf.Max(22f, Text.CalcHeight(optSummary, contentW));
                Widgets.Label(new Rect(0f, y, contentW, oH), optSummary);
                y += oH + 8f;
            }

            Widgets.EndScrollView();
        }

        private static float EstimateDetailHeight(SecretDefinition def, SecretRecord rec, SecretDisplayState state, float contentW, bool isGoverningLocal)
        {
            float h = 120f;
            if (state == SecretDisplayState.Discovered)
            {
                float cardW = Mathf.Min(contentW, 340f);
                h += (cardW - 20f) * (9f / 16f) + 75f;
                if (isGoverningLocal && ObservationManager.CanRetakePhoto(def.Id, out _))
                    h += 38f;
            }
            else if (state == SecretDisplayState.SpoiledAndEncountered)
            {
                h += 34f;
            }

            h += 36f;
            h += (rec != null && rec.CanReadHint)
                ? Mathf.Max(30f, Text.CalcHeight(def.GetTranslatedHint(), contentW)) + 16f
                : 82f;

            h += 36f;
            h += (rec != null && rec.CanReadReveal)
                ? Mathf.Max(30f, Text.CalcHeight(def.GetTranslatedReveal(), contentW)) + 16f
                : 54f;

            if (def.LinkedOptionIds != null && def.LinkedOptionIds.Count > 0)
                h += 70f;

            return h + 24f;
        }

        private float DrawPolaroidMemoryCard(float contentW, float y, SecretDefinition def, SecretRecord rec, bool isGoverningLocal)
        {
            float cardW = Mathf.Min(contentW, 340f);
            float imgW = cardW - 20f;
            float imgH = imgW * (9f / 16f);
            float cardH = imgH + 10f + 46f;
            float cardX = (contentW - cardW) * 0.5f;
            Rect cardRect = new Rect(cardX, y, cardW, cardH);

            // Subtle Polaroid frame reserved strictly for memories
            var prevC = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.28f);
            GUI.DrawTexture(new Rect(cardRect.x + 3f, cardRect.y + 4f, cardRect.width, cardRect.height), BaseContent.WhiteTex);
            GUI.color = new Color(0.95f, 0.94f, 0.90f, 1f);
            GUI.DrawTexture(cardRect, BaseContent.WhiteTex);
            GUI.color = new Color(0.70f, 0.68f, 0.63f, 1f);
            Widgets.DrawBox(cardRect, 1);

            Rect imgRect = new Rect(cardRect.x + 10f, cardRect.y + 10f, imgW, imgH);
            var tex = PhotoStorage.LoadThumbnail(rec?.PhotoId);
            GUI.color = Color.white;
            GUI.DrawTexture(imgRect, tex, ScaleMode.StretchToFill);

            if (Mouse.IsOver(imgRect))
            {
                Widgets.DrawHighlight(imgRect);
                TooltipHandler.TipRegion(imgRect, "SpoilCheck_UI_ClickToEnlargePhoto".Translate().Resolve());
            }
            if (Widgets.ButtonInvisible(imgRect))
            {
                Find.WindowStack.Add(new Dialog_SpoilCheckPhotoViewer(def.GetTranslatedTitle(), rec?.FirstEncounterDateLabel, rec?.PhotoId));
            }

            // Caption inside Polaroid bottom margin
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = new Color(0.20f, 0.19f, 0.17f, 1f);
            string dateStr = rec?.FirstEncounterDateLabel ?? "—";
            Widgets.Label(new Rect(cardRect.x + 8f, imgRect.yMax + 6f, cardRect.width - 16f, 34f),
                "SpoilCheck_UI_PolaroidCaption".Translate(dateStr).Resolve());

            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = prevC;

            y = cardRect.yMax + 8f;

            // Retake photo button ONLY while the initial natural discovery opportunity is STILL open
            if (isGoverningLocal && ObservationManager.CanRetakePhoto(def.Id, out long activeHandle))
            {
                Rect retakeBtn = new Rect((contentW - 220f) * 0.5f, y, 220f, 28f);
                if (Widgets.ButtonText(retakeBtn, "SpoilCheck_Letter_RetakePhoto".Translate().Resolve()))
                {
                    WaylithPhotoCapture.OpenManualViewfinder(def.Id, activeHandle);
                }
                y += 34f;
            }

            return y + 6f;
        }

        private float DrawLockedHintActions(float contentW, float y, SecretDefinition def, SecretProfile viewed, bool isGoverningLocal)
        {
            if (isGoverningLocal)
            {
                int stock = UniversalGuideService.CountAccessibleGuidesOnCurrentMap();
                if (stock > 0)
                {
                    string lbl = "SpoilCheck_UI_UseGuideButton".Translate(stock).Resolve();
                    if (Widgets.ButtonText(new Rect(0f, y, Mathf.Min(contentW, 320f), 30f), lbl))
                    {
                        string confirm = "SpoilCheck_UI_ConfirmUseGuide".Translate(def.GetTranslatedTitle(), stock).Resolve();
                        Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                            confirm,
                            () =>
                            {
                                if (!UniversalGuideService.TryConsumeGuideForHint(def.Id, out string errKey))
                                {
                                    Messages.Message(errKey.Translate().Resolve(), MessageTypeDefOf.RejectInput, historical: false);
                                }
                                else
                                {
                                    Messages.Message("SpoilCheck_UI_GuideConsumedSuccess".Translate(def.GetTranslatedTitle()).Resolve(),
                                        MessageTypeDefOf.PositiveEvent, historical: false);
                                }
                            },
                            destructive: false,
                            title: "SpoilCheck_UI_UseGuideTitle".Translate().Resolve()));
                    }
                    y += 36f;
                }
                else
                {
                    GUI.color = new Color(0.80f, 0.80f, 0.80f);
                    Widgets.Label(new Rect(0f, y, contentW, 24f), "SpoilCheck_UI_NoGuideAvailable".Translate().Resolve());
                    GUI.color = Color.white;
                    y += 26f;

                    if (Widgets.ButtonText(new Rect(0f, y, Mathf.Min(contentW, 320f), 30f), "SpoilCheck_UI_SpoilHintButton".Translate().Resolve()))
                    {
                        PromptSpoilerConfirmation(def, viewed);
                    }
                    y += 36f;
                }
            }
            else
            {
                // Viewing Global Profile: cannot consume colony guides; allow explicit voluntary spoiler on Global if desired
                if (Widgets.ButtonText(new Rect(0f, y, Mathf.Min(contentW, 320f), 30f), "SpoilCheck_UI_SpoilHintButton".Translate().Resolve()))
                {
                    PromptSpoilerConfirmation(def, viewed);
                }
                y += 36f;
            }

            return y + 6f;
        }

        private float DrawLockedRevealActions(float contentW, float y, SecretDefinition def, SecretProfile viewed)
        {
            if (Widgets.ButtonText(new Rect(0f, y, Mathf.Min(contentW, 320f), 30f), "SpoilCheck_UI_SpoilRevealButton".Translate().Resolve()))
            {
                PromptSpoilerConfirmation(def, viewed);
            }
            return y + 40f;
        }

        private static void PromptSpoilerConfirmation(SecretDefinition def, SecretProfile profile)
        {
            string msg = "SpoilCheck_UI_ConfirmSpoilerText".Translate(def.GetTranslatedTitle(), profile.ProfileName).Resolve();
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                msg,
                () => UniversalGuideService.MarkSpoiledVoluntarily(def.Id, profile),
                destructive: true,
                title: "SpoilCheck_ConfirmSpoilerTitle".Translate().Resolve()));
        }

        private static float DrawSectionHeader(float contentW, float y, string label)
        {
            var prev = GUI.color;
            GUI.color = new Color(0.88f, 0.85f, 0.72f);
            Widgets.Label(new Rect(0f, y, contentW, 22f), label);
            GUI.color = prev;
            Widgets.DrawLineHorizontal(0f, y + 21f, contentW);
            return y + 27f;
        }

        private List<SecretDefinition> BuildFilteredSortedSecrets(SecretProfile viewed)
        {
            IEnumerable<SecretDefinition> source = selectedModOrCollection == InteractionsCollectionKey
                ? SecretRegistry.GetAvailableInteractions()
                : SecretRegistry.GetAllVisibleSecretsForMod(selectedModOrCollection);

            string q = (searchQuery ?? string.Empty).Trim();
            var list = new List<SecretDefinition>();

            foreach (var s in source)
            {
                var rec = viewed.TryGetRecord(s.Id);
                var st = rec?.DisplayState ?? SecretDisplayState.Hidden;

                if (stateFilter.HasValue && st != stateFilter.Value)
                    continue;
                if (categoryFilter.HasValue && s.Category != categoryFilter.Value)
                    continue;

                // STRICT ANTI-LEAK SEARCH: search ONLY inside texts currently unlocked for this profile!
                if (!string.IsNullOrEmpty(q))
                {
                    bool match = s.GetTranslatedTitle().IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0;
                    if (!match && rec != null && rec.CanReadHint)
                        match = s.GetTranslatedHint().IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0;
                    if (!match && rec != null && rec.CanReadReveal)
                        match = s.GetTranslatedReveal().IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0;
                    if (!match)
                        continue;
                }

                list.Add(s);
            }

            switch (sortMode)
            {
                case SecretSortMode.State:
                    list.Sort((a, b) =>
                    {
                        int cmp = viewed.GetDisplayState(b.Id).CompareTo(viewed.GetDisplayState(a.Id));
                        return cmp != 0 ? cmp : string.Compare(a.GetTranslatedTitle(), b.GetTranslatedTitle(), StringComparison.CurrentCultureIgnoreCase);
                    });
                    break;
                case SecretSortMode.Date:
                    list.Sort((a, b) =>
                    {
                        long da = viewed.TryGetRecord(a.Id)?.FirstEncounterAbsTicks ?? -1;
                        long db = viewed.TryGetRecord(b.Id)?.FirstEncounterAbsTicks ?? -1;
                        int cmp = db.CompareTo(da);
                        return cmp != 0 ? cmp : string.Compare(a.GetTranslatedTitle(), b.GetTranslatedTitle(), StringComparison.CurrentCultureIgnoreCase);
                    });
                    break;
                case SecretSortMode.Category:
                    list.Sort((a, b) =>
                    {
                        int cmp = a.Category.CompareTo(b.Category);
                        return cmp != 0 ? cmp : string.Compare(a.GetTranslatedTitle(), b.GetTranslatedTitle(), StringComparison.CurrentCultureIgnoreCase);
                    });
                    break;
                default:
                    list.Sort((a, b) => string.Compare(a.GetTranslatedTitle(), b.GetTranslatedTitle(), StringComparison.CurrentCultureIgnoreCase));
                    break;
            }

            return list;
        }

        private void OpenCopyProfilesMenu()
        {
            if (!ProfileManager.HasLocalGame || ProfileManager.LocalProfile == null)
            {
                Messages.Message("SpoilCheck_UI_CopyRequiresGame".Translate().Resolve(), MessageTypeDefOf.RejectInput, historical: false);
                return;
            }

            var opts = new List<FloatMenuOption>
            {
                new FloatMenuOption(
                    "SpoilCheck_UI_CopyLocalToGlobal".Translate().Resolve(),
                    () => OpenCopyPreviewDialog(ProfileManager.LocalProfile, ProfileManager.GlobalProfile)),
                new FloatMenuOption(
                    "SpoilCheck_UI_CopyGlobalToLocal".Translate().Resolve(),
                    () => OpenCopyPreviewDialog(ProfileManager.GlobalProfile, ProfileManager.LocalProfile))
            };
            Find.WindowStack.Add(new FloatMenu(opts));
        }

        private static void OpenCopyPreviewDialog(SecretProfile src, SecretProfile dst)
        {
            var p = ProfileManager.PreviewCopy(src, dst);
            string body = "SpoilCheck_UI_CopyPreviewBody".Translate(
                p.SourceName,
                p.DestinationName,
                p.NewEntries,
                p.UpgradedToDiscovered,
                p.UpgradedToSpoiled,
                p.EncounterDatesAdded,
                p.PhotosToCopy,
                p.PreservedDestinationNatural,
                p.PreservedDestinationSpoiled).Resolve();

            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                body,
                () =>
                {
                    var done = ProfileManager.ExecuteCopy(src, dst);
                    Messages.Message("SpoilCheck_UI_CopyDone".Translate(done.TotalChanges, done.DestinationName).Resolve(),
                        MessageTypeDefOf.PositiveEvent, historical: false);
                },
                destructive: false,
                title: "SpoilCheck_UI_CopyPreviewTitle".Translate().Resolve()));
        }

        private void MarkViewedIfUnread(string secretId)
        {
            var viewed = ProfileManager.ViewedProfile;
            var rec = viewed?.TryGetRecord(secretId);
            if (rec != null && rec.Unread)
            {
                rec.Unread = false;
                if (viewed.IsGlobal)
                    ProfileManager.SaveGlobalProfile();
            }
        }

        private static int CountMatchingState(IEnumerable<SecretDefinition> secrets, SecretProfile profile, SecretDisplayState targetState)
        {
            int count = 0;
            foreach (var s in secrets)
            {
                var st = profile?.GetDisplayState(s.Id) ?? SecretDisplayState.Hidden;
                if (st == targetState)
                    count++;
            }
            return count;
        }

        private static void ComputeProgression(IEnumerable<SecretDefinition> secrets, SecretProfile profile, out int total, out int natural, out int known, out int encountered)
        {
            total = 0;
            natural = 0;
            known = 0;
            encountered = 0;
            foreach (var s in secrets)
            {
                total++;
                var rec = profile?.TryGetRecord(s.Id);
                if (rec == null) continue;
                if (rec.NaturallyDiscovered) natural++;
                if (rec.NaturallyDiscovered || rec.VoluntarilySpoiled) known++;
                if (rec.EncounteredInGame) encountered++;
            }
        }

        private static string GetStateLabel(SecretDisplayState state) => state switch
        {
            SecretDisplayState.Hidden => "SpoilCheck_State_Hidden".Translate().Resolve(),
            SecretDisplayState.HintObtained => "SpoilCheck_State_HintObtained".Translate().Resolve(),
            SecretDisplayState.Discovered => "SpoilCheck_State_Discovered".Translate().Resolve(),
            SecretDisplayState.Spoiled => "SpoilCheck_State_Spoiled".Translate().Resolve(),
            SecretDisplayState.SpoiledAndEncountered => "SpoilCheck_State_SpoiledAndEncountered".Translate().Resolve(),
            _ => state.ToString()
        };

        private static Color GetStateColor(SecretDisplayState state) => state switch
        {
            SecretDisplayState.Hidden => new Color(0.68f, 0.70f, 0.73f),
            SecretDisplayState.HintObtained => new Color(0.86f, 0.78f, 0.44f),
            SecretDisplayState.Discovered => new Color(0.55f, 0.88f, 0.58f),
            SecretDisplayState.Spoiled => new Color(0.88f, 0.56f, 0.46f),
            SecretDisplayState.SpoiledAndEncountered => new Color(0.88f, 0.68f, 0.48f),
            _ => Color.white
        };

        private static string GetCategoryLabel(SecretCategory cat) => cat switch
        {
            SecretCategory.Discovery => "SpoilCheck_Category_Discovery".Translate().Resolve(),
            SecretCategory.Exploit => "SpoilCheck_Category_Exploit".Translate().Resolve(),
            SecretCategory.Interaction => "SpoilCheck_Category_Interaction".Translate().Resolve(),
            _ => cat.ToString()
        };

        private static string GetSortLabel(SecretSortMode mode) => mode switch
        {
            SecretSortMode.Title => "SpoilCheck_Sort_Title".Translate().Resolve(),
            SecretSortMode.State => "SpoilCheck_Sort_State".Translate().Resolve(),
            SecretSortMode.Date => "SpoilCheck_Sort_Date".Translate().Resolve(),
            SecretSortMode.Category => "SpoilCheck_Sort_Category".Translate().Resolve(),
            _ => mode.ToString()
        };
    }

    public sealed class Dialog_SpoilCheckPhotoViewer : Window
    {
        private readonly string title;
        private readonly string dateLabel;
        private readonly string photoId;

        public override Vector2 InitialSize => new Vector2(
            Mathf.Min(Verse.UI.screenWidth * 0.88f, 1020f),
            Mathf.Min(Verse.UI.screenHeight * 0.88f, 680f));

        public Dialog_SpoilCheckPhotoViewer(string title, string dateLabel, string photoId)
        {
            this.title = title ?? "";
            this.dateLabel = dateLabel ?? "";
            this.photoId = photoId;
            doCloseX = true;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = true;
            forcePause = false;
        }

        public override void DoWindowContents(Rect inRect)
        {
            float pad = 16f;
            float captionH = 54f;
            float availW = inRect.width - pad * 2f;
            float availH = inRect.height - pad * 2f - captionH;
            float aspect = 16f / 9f;
            float w = availW;
            float h = w / aspect;
            if (h > availH)
            {
                h = availH;
                w = h * aspect;
            }

            Rect card = new Rect((inRect.width - (w + 24f)) * 0.5f, (inRect.height - (h + 24f + captionH)) * 0.5f, w + 24f, h + 24f + captionH);
            var prev = GUI.color;
            GUI.color = new Color(0.96f, 0.95f, 0.91f, 1f);
            GUI.DrawTexture(card, BaseContent.WhiteTex);
            GUI.color = Color.white;

            Rect imgRect = new Rect(card.x + 12f, card.y + 12f, w, h);
            var tex = PhotoStorage.LoadFullPhoto(photoId);
            GUI.DrawTexture(imgRect, tex, ScaleMode.StretchToFill);

            Text.Anchor = TextAnchor.UpperCenter;
            Text.Font = GameFont.Medium;
            GUI.color = new Color(0.16f, 0.15f, 0.14f);
            Widgets.Label(new Rect(card.x + 12f, imgRect.yMax + 8f, w, 28f), title);

            Text.Font = GameFont.Small;
            GUI.color = new Color(0.36f, 0.34f, 0.31f);
            Widgets.Label(new Rect(card.x + 12f, imgRect.yMax + 34f, w, 22f), dateLabel);

            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = prev;
        }
    }

    public sealed class Dialog_SpoilCheckRenameProfile : Window
    {
        private readonly SecretProfile profile;
        private string curName;

        public override Vector2 InitialSize => new Vector2(380f, 165f);

        public Dialog_SpoilCheckRenameProfile(SecretProfile profile)
        {
            this.profile = profile;
            curName = profile?.ProfileName ?? string.Empty;
            doCloseX = true;
            forcePause = true;
            absorbInputAroundWindow = true;
            closeOnAccept = false;
        }

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, 0f, inRect.width, 32f), "SpoilCheck_UI_RenameProfileTitle".Translate().Resolve());
            Text.Font = GameFont.Small;

            curName = Widgets.TextField(new Rect(0f, 42f, inRect.width, 30f), curName);

            Rect okBtn = new Rect(0f, inRect.height - 34f, inRect.width * 0.5f - 6f, 32f);
            Rect cancelBtn = new Rect(okBtn.xMax + 12f, inRect.height - 34f, inRect.width * 0.5f - 6f, 32f);

            if (Widgets.ButtonText(okBtn, "OK".Translate().Resolve()))
            {
                string trimmed = (curName ?? string.Empty).Trim();
                if (!string.IsNullOrEmpty(trimmed) && profile != null)
                {
                    profile.ProfileName = trimmed;
                    ProfileManager.NotifyProfileMutated(profile);
                    Close();
                }
            }
            if (Widgets.ButtonText(cancelBtn, "Cancel".Translate().Resolve()))
            {
                Close();
            }
        }
    }
}
