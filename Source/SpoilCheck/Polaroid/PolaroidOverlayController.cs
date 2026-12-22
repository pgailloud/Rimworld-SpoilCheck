using System;
using System.Collections.Generic;
using RimWorld;
using SpoilCheck.Core;
using SpoilCheck.Photo;
using SpoilCheck.Testing;
using SpoilCheck.UI;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace SpoilCheck.Polaroid
{
    public static class SpoilCheckSounds
    {
        private static SoundDef shutterDef;
        private static SoundDef paperDef;

        public static void PlayShutter()
        {
            if (SpoilCheckMod.Settings != null && !SpoilCheckMod.Settings.EnableSounds)
                return;
            shutterDef ??= DefDatabase<SoundDef>.GetNamedSilentFail("SpoilCheck_Shutter");
            if (shutterDef != null)
                shutterDef.PlayOneShotOnCamera();
            else
                SoundDefOf.Click.PlayOneShotOnCamera();
        }

        public static void PlayPaperSlide()
        {
            if (SpoilCheckMod.Settings != null && !SpoilCheckMod.Settings.EnableSounds)
                return;
            paperDef ??= DefDatabase<SoundDef>.GetNamedSilentFail("SpoilCheck_PaperSlide");
            if (paperDef != null)
                paperDef.PlayOneShotOnCamera();
            else
                SoundDefOf.PageChange.PlayOneShotOnCamera();
        }
    }

    public sealed class PolaroidAnimRequest
    {
        public string SecretId;
        public string Title;
        public string DateLabel;
        public string PhotoId;
        public Vector2 FixedOriginGuiPos;
        public float RandomRotationDeg;
        public Action OnCompleted;
        public string TestSessionContextToken;
    }

    [StaticConstructorOnStartup]
    public static class PolaroidOverlayController
    {
        private static readonly Queue<PolaroidAnimRequest> queue = new Queue<PolaroidAnimRequest>();
        private static PolaroidAnimRequest current;
        private static float elapsed;
        private static bool shutterPlayed;
        private static bool paperPlayed;
        private static Texture2D activeTex;
        private static float buttonBounceTimer;

        public static bool IsPlaying => current != null;
        public static float ButtonBounceOffset => buttonBounceTimer > 0f ? Mathf.Sin(buttonBounceTimer * Mathf.PI * 3f) * 5f * buttonBounceTimer : 0f;

        public static void ResetRuntimeState()
        {
            queue.Clear();
            current = null;
            elapsed = 0f;
            activeTex = null;
            buttonBounceTimer = 0f;
        }

        public static void EnqueueDiscovery(SecretDefinition def, SecretRecord rec, OpportunityContext ctx, Action onCompleted = null)
        {
            if (SpoilCheckTestSessionManager.IsDiscoverySuppressed)
            {
                onCompleted?.Invoke();
                return;
            }

            var settings = SpoilCheckMod.Settings;
            if (settings != null && !settings.EnablePolaroidAnimation)
            {
                onCompleted?.Invoke();
                return;
            }

            Vector2 origin = ComputeInitialOriginGuiPos(ctx, settings != null && settings.PolaroidFixedPosition);
            var req = new PolaroidAnimRequest
            {
                SecretId = def?.Id,
                Title = def?.GetTranslatedTitle() ?? rec?.SecretId ?? "",
                DateLabel = rec?.FirstEncounterDateLabel ?? "",
                PhotoId = rec?.PhotoId,
                FixedOriginGuiPos = origin,
                RandomRotationDeg = UnityEngine.Random.Range(-4.2f, 4.2f),
                OnCompleted = onCompleted,
                TestSessionContextToken = SpoilCheckTestSessionManager.CurrentContextToken
            };
            queue.Enqueue(req);
        }

        public static void SkipCurrent()
        {
            if (current == null)
                return;
            CompleteCurrent();
        }

        public static void UpdateRealtime()
        {
            if (SpoilCheckTestSessionManager.IsDiscoverySuppressed)
            {
                if (current != null || queue.Count > 0)
                    ResetRuntimeState();
                return;
            }

            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            if (buttonBounceTimer > 0f)
                buttonBounceTimer = Mathf.Max(0f, buttonBounceTimer - dt * 2.5f);

            var settings = SpoilCheckMod.Settings;
            if (settings != null && !settings.PlayAnimationWhilePaused && Find.TickManager != null && Find.TickManager.Paused)
                return;

            if (current != null && !SpoilCheckTestSessionManager.MatchesCurrentContext(current.TestSessionContextToken))
            {
                current = null;
                elapsed = 0f;
                activeTex = null;
            }

            if (current == null)
            {
                while (queue.Count > 0)
                {
                    var next = queue.Dequeue();
                    if (next != null && SpoilCheckTestSessionManager.MatchesCurrentContext(next.TestSessionContextToken))
                    {
                        current = next;
                        break;
                    }
                }
                if (current == null)
                    return;
                elapsed = 0f;
                shutterPlayed = false;
                paperPlayed = false;
                activeTex = PhotoStorage.LoadThumbnail(current.PhotoId);
            }

            if (!shutterPlayed)
            {
                shutterPlayed = true;
                SpoilCheckSounds.PlayShutter();
            }

            elapsed += dt;

            float emergeDur = 0.65f;
            float holdDur = settings != null ? Mathf.Clamp(settings.PolaroidPresentationSeconds, 0.5f, 6.0f) : 2.2f;
            float flyDur = 1.05f;
            float totalDur = emergeDur + holdDur + flyDur;

            if (!paperPlayed && elapsed >= emergeDur + holdDur + flyDur * 0.72f)
            {
                paperPlayed = true;
                SpoilCheckSounds.PlayPaperSlide();
            }

            if (elapsed >= totalDur)
            {
                CompleteCurrent();
            }
        }

        private static void CompleteCurrent()
        {
            var finished = current;
            current = null;
            elapsed = 0f;
            activeTex = null;
            buttonBounceTimer = 1f;
            finished?.OnCompleted?.Invoke();
        }

        public static void OnGUI()
        {
            if (current == null || SpoilCheckTestSessionManager.IsDiscoverySuppressed)
                return;

            var settings = SpoilCheckMod.Settings;
            float emergeDur = 0.65f;
            float holdDur = settings != null ? Mathf.Clamp(settings.PolaroidPresentationSeconds, 0.5f, 6.0f) : 2.2f;
            float flyDur = 1.05f;

            // Optional quick-skip hotkey (does not block gameplay clicks — completely click-through!)
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Space && Event.current.shift)
            {
                SkipCurrent();
                Event.current.Use();
                return;
            }

            if (Event.current.type != EventType.Repaint)
                return;

            // Card size proportional to screen, cleanly readable across resolutions and UI scales
            float cardW = Mathf.Clamp(Verse.UI.screenWidth * 0.21f, 230f, 330f);
            float photoW = cardW - 20f;
            float photoH = photoW * (9f / 16f);
            float bottomMargin = 54f;
            float cardH = photoH + 10f + bottomMargin;

            // Uncluttered presentation anchor (upper-right safe area below alerts/colonist bar)
            Vector2 holdCenter = new Vector2(
                Mathf.Clamp(Verse.UI.screenWidth - cardW * 0.65f - 24f, cardW * 0.55f, Verse.UI.screenWidth - cardW * 0.55f),
                Mathf.Clamp(Verse.UI.screenHeight * 0.28f, cardH * 0.55f + 40f, Verse.UI.screenHeight - cardH * 0.55f - 70f));

            Vector2 targetCenter = MainButtonWorker_SpoilCheck.GetTargetScreenCenter();

            // 1. Localized camera flash at origin (0.0 -> 0.22s)
            if ((settings == null || settings.EnableFlash) && elapsed < 0.22f)
            {
                float flashAlpha = (1f - elapsed / 0.22f) * 0.65f;
                float flashRadius = Mathf.Lerp(42f, 130f, elapsed / 0.22f);
                Rect flashRect = new Rect(
                    current.FixedOriginGuiPos.x - flashRadius,
                    current.FixedOriginGuiPos.y - flashRadius,
                    flashRadius * 2f,
                    flashRadius * 2f);
                var prevC = GUI.color;
                GUI.color = new Color(1f, 0.99f, 0.95f, flashAlpha);
                Widgets.DrawTextureFitted(flashRect, BaseContent.WhiteTex, 1f);
                GUI.color = prevC;
            }

            // 2. Compute current center, scale, rotation, opacity
            Vector2 center;
            float scale;
            float rotDeg;
            float alpha = 1f;

            if (elapsed < emergeDur)
            {
                float t = EaseOutCubic(elapsed / emergeDur);
                center = Vector2.Lerp(current.FixedOriginGuiPos, holdCenter, t);
                scale = Mathf.Lerp(0.28f, 1.0f, t);
                rotDeg = Mathf.Lerp(current.RandomRotationDeg * 2.2f, current.RandomRotationDeg, t);
                alpha = Mathf.Clamp01(elapsed / 0.14f);
            }
            else if (elapsed < emergeDur + holdDur)
            {
                center = holdCenter;
                scale = 1.0f;
                rotDeg = current.RandomRotationDeg;
            }
            else
            {
                float rawT = Mathf.Clamp01((elapsed - emergeDur - holdDur) / flyDur);
                float t = EaseInOutCubic(rawT);
                Vector2 control = new Vector2(
                    Mathf.Lerp(holdCenter.x, targetCenter.x, 0.35f) + 60f,
                    Mathf.Min(holdCenter.y, targetCenter.y) + 90f);
                center = QuadraticBezier(holdCenter, control, targetCenter, t);
                scale = Mathf.Lerp(1.0f, 0.12f, t);
                rotDeg = Mathf.Lerp(current.RandomRotationDeg, 0f, t);
                alpha = rawT > 0.85f ? Mathf.Lerp(1f, 0f, (rawT - 0.85f) / 0.15f) : 1f;
            }

            // 3. Progressive Polaroid color development (pale cream/sepia wash fading to true colors)
            float devProgress = 1f;
            if (settings == null || settings.EnableColorDevelopment)
            {
                devProgress = Mathf.Clamp01(elapsed / Mathf.Max(0.4f, emergeDur + holdDur * 0.68f));
            }

            Matrix4x4 prevMatrix = GUI.matrix;
            Color prevColor = GUI.color;
            try
            {
                GUIUtility.RotateAroundPivot(rotDeg, center);

                float w = cardW * scale;
                float h = cardH * scale;
                Rect cardRect = new Rect(center.x - w * 0.5f, center.y - h * 0.5f, w, h);

                // Soft drop shadow
                Rect shadowRect = new Rect(cardRect.x + 5f * scale, cardRect.y + 6f * scale, cardRect.width, cardRect.height);
                GUI.color = new Color(0f, 0f, 0f, 0.32f * alpha);
                GUI.DrawTexture(shadowRect, BaseContent.WhiteTex);

                // Off-white Polaroid frame
                GUI.color = new Color(0.96f, 0.95f, 0.91f, alpha);
                GUI.DrawTexture(cardRect, BaseContent.WhiteTex);

                // Subtle hairline border
                GUI.color = new Color(0.75f, 0.72f, 0.67f, 0.8f * alpha);
                Widgets.DrawBox(cardRect, 1);

                // Inner photo rect
                float pad = 10f * scale;
                Rect imgRect = new Rect(cardRect.x + pad, cardRect.y + pad, w - pad * 2f, photoH * scale);
                GUI.color = new Color(0.14f, 0.14f, 0.15f, alpha);
                GUI.DrawTexture(imgRect, BaseContent.WhiteTex);

                if (activeTex != null)
                {
                    GUI.color = new Color(1f, 1f, 1f, alpha * Mathf.Lerp(0.18f, 1f, devProgress));
                    GUI.DrawTexture(imgRect, activeTex, ScaleMode.StretchToFill);
                }

                // Developing emulsion veil fading away
                if (devProgress < 0.99f)
                {
                    float veil = (1f - devProgress) * 0.72f * alpha;
                    GUI.color = new Color(0.84f, 0.81f, 0.74f, veil);
                    GUI.DrawTexture(imgRect, BaseContent.WhiteTex);
                }

                // Enigmatic title & date in wide bottom Polaroid margin (when card is large enough to read)
                if (scale > 0.45f)
                {
                    var prevFont = Text.Font;
                    var prevAnchor = Text.Anchor;
                    Text.Font = GameFont.Small;
                    Text.Anchor = TextAnchor.UpperCenter;

                    Rect titleRect = new Rect(cardRect.x + 8f * scale, imgRect.yMax + 6f * scale, cardRect.width - 16f * scale, 22f * scale);
                    GUI.color = new Color(0.16f, 0.15f, 0.14f, alpha * Mathf.Clamp01((scale - 0.45f) / 0.3f));
                    Widgets.Label(titleRect, current.Title.Truncate(titleRect.width));

                    Text.Font = GameFont.Tiny;
                    Rect dateRect = new Rect(cardRect.x + 8f * scale, titleRect.yMax, cardRect.width - 16f * scale, 18f * scale);
                    GUI.color = new Color(0.38f, 0.35f, 0.32f, alpha * Mathf.Clamp01((scale - 0.45f) / 0.3f));
                    Widgets.Label(dateRect, current.DateLabel);

                    Text.Font = prevFont;
                    Text.Anchor = prevAnchor;
                }
            }
            finally
            {
                GUI.matrix = prevMatrix;
                GUI.color = prevColor;
            }
        }

        private static Vector2 ComputeInitialOriginGuiPos(OpportunityContext ctx, bool forceFixed)
        {
            Vector2 fallbackFixed = new Vector2(Verse.UI.screenWidth - 180f, 140f);
            if (forceFixed || ctx == null || Find.Camera == null)
                return fallbackFixed;

            Map map = ctx.ResolveMap();
            if (map == null || map != Find.CurrentMap || RimWorld.Planet.WorldRendererUtility.WorldRendered)
                return fallbackFixed;

            IntVec3 cell = ctx.ResolveFocusCell();
            if (!cell.IsValid)
                return fallbackFixed;

            Vector3 worldPos = cell.ToVector3Shifted();
            Vector3 screenPos = Find.Camera.WorldToScreenPoint(worldPos);
            float scale = Prefs.UIScale > 0.01f ? Prefs.UIScale : 1f;
            float guiX = screenPos.x / scale;
            float guiY = (Screen.height - screenPos.y) / scale;

            bool onScreen = screenPos.z > 0f && guiX >= 0f && guiX <= Verse.UI.screenWidth && guiY >= 0f && guiY <= Verse.UI.screenHeight;
            if (onScreen)
                return new Vector2(guiX, guiY);

            // Off-screen on active map: project from screen center toward subject direction onto screen edge
            Vector2 screenCenter = new Vector2(Verse.UI.screenWidth * 0.5f, Verse.UI.screenHeight * 0.5f);
            Vector2 dir = new Vector2(guiX, guiY) - screenCenter;
            if (dir.sqrMagnitude < 0.001f)
                return fallbackFixed;

            dir.Normalize();
            float halfW = Verse.UI.screenWidth * 0.5f - 28f;
            float halfH = Verse.UI.screenHeight * 0.5f - 28f;
            float tx = Mathf.Abs(dir.x) > 0.0001f ? halfW / Mathf.Abs(dir.x) : float.MaxValue;
            float ty = Mathf.Abs(dir.y) > 0.0001f ? halfH / Mathf.Abs(dir.y) : float.MaxValue;
            float t = Mathf.Min(tx, ty);
            return screenCenter + dir * t;
        }

        private static float EaseOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float f = 1f - t;
            return 1f - f * f * f;
        }

        private static float EaseInOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
        }

        private static Vector2 QuadraticBezier(Vector2 p0, Vector2 p1, Vector2 p2, float t)
        {
            float u = 1f - t;
            return u * u * p0 + 2f * u * t * p1 + t * t * p2;
        }
    }
}
