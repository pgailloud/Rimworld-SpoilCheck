using System;
using UnityEngine;
using Verse;

namespace SpoilCheck.Testing
{
    /// <summary>
    /// Renders the in-game 5-second real-time "SPOILER ALERT" overlay before SecretTesting begins
    /// (works both in-game including while PAUSED and on the main menu), plus a compact clickable
    /// Return-to-Normal status strip whenever an automated test session is active.
    ///
    /// Privacy invariant: NEVER displays any mod name, secret title, or secret ID.
    /// </summary>
    public static class SpoilerAlertOverlayController
    {
        public static void OnGUI()
        {
            var status = SpoilCheckTestSessionManager.GetStatus();
            if (!status.SessionActive)
                return;

            if (status.EffectivePhase == SpoilCheckTestPhase.SecretTestingPendingAlert)
            {
                DrawSpoilerAlertOverlay(status);
            }
            else if (status.EffectivePhase == SpoilCheckTestPhase.TechnicalTesting ||
                     status.EffectivePhase == SpoilCheckTestPhase.SecretTestingActive)
            {
                DrawActiveSessionBanner(status);
            }
        }

        private static void DrawSpoilerAlertOverlay(TestSessionStatusSnapshot status)
        {
            float sw = Verse.UI.screenWidth;
            float sh = Verse.UI.screenHeight;
            if (sw < 100f || sh < 100f)
                return;

            var prevColor = GUI.color;
            var prevFont = Text.Font;
            var prevAnchor = Text.Anchor;
            bool prevWordWrap = Text.WordWrap;

            try
            {
                float duration = Mathf.Max(0.1f, status.AlertDurationSeconds);
                float remaining = Mathf.Clamp(status.AlertRemainingSeconds, 0f, duration);
                float progress = 1f - (remaining / duration);

                // Subtle pulse on the warning frame for immediate visual attention
                float pulse = 0.88f + 0.12f * Mathf.Sin(Time.realtimeSinceStartup * 7f);

                // Dark translucent veil across the screen
                GUI.color = new Color(0.05f, 0.03f, 0.03f, 0.72f);
                GUI.DrawTexture(new Rect(0f, 0f, sw, sh), BaseContent.WhiteTex);

                float cardW = Mathf.Min(640f, sw - 40f);
                float cardH = 244f;
                Rect cardRect = new Rect((sw - cardW) * 0.5f, (sh - cardH) * 0.5f, cardW, cardH);

                // Drop shadow
                GUI.color = new Color(0f, 0f, 0f, 0.65f);
                GUI.DrawTexture(new Rect(cardRect.x + 6f, cardRect.y + 8f, cardRect.width, cardRect.height), BaseContent.WhiteTex);

                // Card background
                GUI.color = new Color(0.11f, 0.08f, 0.08f, 0.98f);
                GUI.DrawTexture(cardRect, BaseContent.WhiteTex);

                // Top warning header band
                Rect headerRect = new Rect(cardRect.x, cardRect.y, cardRect.width, 54f);
                GUI.color = new Color(0.76f * pulse, 0.16f, 0.12f, 0.98f);
                GUI.DrawTexture(headerRect, BaseContent.WhiteTex);

                // Outer high-contrast border
                GUI.color = new Color(0.95f * pulse, 0.62f, 0.18f, 0.98f);
                Widgets.DrawBox(cardRect, 2);

                // Title: "SPOILER ALERT" (strictly generic, never reveals mod/title/ID)
                GUI.color = Color.white;
                Text.Font = GameFont.Medium;
                Text.Anchor = TextAnchor.MiddleCenter;
                Text.WordWrap = false;
                Widgets.Label(headerRect, TranslateOrFallback("SpoilCheck_Testing_SpoilerAlertTitle", "SPOILER ALERT"));

                // Non-revealing explanatory body
                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.UpperCenter;
                Text.WordWrap = true;
                Rect bodyRect = new Rect(cardRect.x + 24f, headerRect.yMax + 16f, cardRect.width - 48f, 68f);
                GUI.color = new Color(0.95f, 0.92f, 0.88f, 1f);
                Widgets.Label(bodyRect, TranslateOrFallback(
                    "SpoilCheck_Testing_SpoilerAlertBody",
                    "Automated secret discovery tests are about to start in an isolated sandbox.\nLook away now if you want to preserve surprises. No mod, title, or secret ID is displayed here."));

                // Countdown text
                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.MiddleCenter;
                Text.WordWrap = false;
                Rect countRect = new Rect(cardRect.x + 24f, bodyRect.yMax + 4f, cardRect.width - 48f, 26f);
                GUI.color = new Color(1f, 0.84f, 0.42f, 1f);
                string countText = TranslateOrFallback(
                    "SpoilCheck_Testing_SpoilerAlertCountdown",
                    "Starting in {0} s...",
                    remaining.ToString("0.0"));
                Widgets.Label(countRect, countText);

                // Progress bar
                Rect barBg = new Rect(cardRect.x + 32f, countRect.yMax + 6f, cardRect.width - 64f, 14f);
                GUI.color = new Color(0.22f, 0.16f, 0.16f, 1f);
                GUI.DrawTexture(barBg, BaseContent.WhiteTex);
                GUI.color = new Color(0.94f, 0.56f, 0.16f, 1f);
                GUI.DrawTexture(new Rect(barBg.x, barBg.y, barBg.width * Mathf.Clamp01(progress), barBg.height), BaseContent.WhiteTex);
                GUI.color = new Color(0.95f, 0.72f, 0.35f, 0.85f);
                Widgets.DrawBox(barBg, 1);

                // Human recovery abort button
                GUI.color = Color.white;
                Text.Font = GameFont.Small;
                Rect cancelBtn = new Rect(cardRect.x + (cardRect.width - 230f) * 0.5f, barBg.yMax + 14f, 230f, 30f);
                if (Widgets.ButtonText(cancelBtn, TranslateOrFallback("SpoilCheck_Testing_ReturnNormal", "Return to Normal")))
                {
                    SpoilCheckTestSessionManager.EndSession("user_clicked_return_normal");
                }
            }
            finally
            {
                GUI.color = prevColor;
                Text.Font = prevFont;
                Text.Anchor = prevAnchor;
                Text.WordWrap = prevWordWrap;
            }
        }

        private static void DrawActiveSessionBanner(TestSessionStatusSnapshot status)
        {
            float sw = Verse.UI.screenWidth;
            if (sw < 300f)
                return;

            var prevColor = GUI.color;
            var prevFont = Text.Font;
            var prevAnchor = Text.Anchor;
            bool prevWordWrap = Text.WordWrap;

            try
            {
                bool isSecret = status.EffectivePhase == SpoilCheckTestPhase.SecretTestingActive;
                string label = isSecret
                    ? TranslateOrFallback("SpoilCheck_Testing_BannerSecret", "Spoil Check — Secret Testing (Isolated)")
                    : TranslateOrFallback("SpoilCheck_Testing_BannerTechnical", "Spoil Check — Technical Testing (No Spoilers)");
                string btnLabel = TranslateOrFallback("SpoilCheck_Testing_ReturnNormalShort", "Normal");

                float barW = Mathf.Min(390f, sw - 24f);
                float barH = 26f;
                Rect barRect = new Rect(12f, 6f, barW, barH);

                GUI.color = isSecret
                    ? new Color(0.45f, 0.16f, 0.10f, 0.90f)
                    : new Color(0.12f, 0.24f, 0.36f, 0.88f);
                GUI.DrawTexture(barRect, BaseContent.WhiteTex);

                GUI.color = isSecret
                    ? new Color(0.92f, 0.54f, 0.22f, 0.92f)
                    : new Color(0.42f, 0.72f, 0.94f, 0.85f);
                Widgets.DrawBox(barRect, 1);

                Rect btnRect = new Rect(barRect.xMax - 76f, barRect.y + 3f, 72f, barH - 6f);
                Rect textRect = new Rect(barRect.x + 8f, barRect.y, barRect.width - 88f, barH);

                GUI.color = Color.white;
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleLeft;
                Text.WordWrap = false;
                Widgets.Label(textRect, label.Truncate(textRect.width));

                if (Widgets.ButtonText(btnRect, btnLabel))
                {
                    SpoilCheckTestSessionManager.EndSession("user_clicked_return_normal");
                }
            }
            finally
            {
                GUI.color = prevColor;
                Text.Font = prevFont;
                Text.Anchor = prevAnchor;
                Text.WordWrap = prevWordWrap;
            }
        }

        private static string TranslateOrFallback(string key, string fallback, params NamedArgument[] args)
        {
            if (LanguageDatabase.activeLanguage != null && key.CanTranslate())
                return args != null && args.Length > 0 ? key.Translate(args).Resolve() : key.Translate().Resolve();
            if (args != null && args.Length > 0)
            {
                var rawArgs = new object[args.Length];
                for (int i = 0; i < args.Length; i++)
                    rawArgs[i] = args[i].arg;
                return string.Format(fallback, rawArgs);
            }
            return fallback;
        }
    }
}
