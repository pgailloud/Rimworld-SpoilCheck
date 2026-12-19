using RimWorld;
using SpoilCheck.Polaroid;
using SpoilCheck.Profiles;
using UnityEngine;
using Verse;

namespace SpoilCheck.UI
{
    public sealed class MainButtonWorker_SpoilCheck : MainButtonWorker_ToggleTab
    {
        public static Rect LastButtonScreenRect { get; private set; }
        public static bool HasValidButtonRect { get; private set; }

        public static Vector2 GetTargetScreenCenter()
        {
            if (HasValidButtonRect && LastButtonScreenRect.width > 1f)
                return LastButtonScreenRect.center;
            return new Vector2(Verse.UI.screenWidth * 0.65f, Verse.UI.screenHeight - 18f);
        }

        public override void DoButton(Rect rect)
        {
            LastButtonScreenRect = rect;
            HasValidButtonRect = true;

            float bounce = PolaroidOverlayController.ButtonBounceOffset;
            Rect drawRect = Mathf.Abs(bounce) > 0.05f
                ? new Rect(rect.x, rect.y - bounce, rect.width, rect.height)
                : rect;

            base.DoButton(drawRect);

            if (Event.current.type != EventType.Repaint)
                return;

            var profile = ProfileManager.HasLocalGame ? ProfileManager.LocalProfile : null;
            int unread = profile?.CountUnread() ?? 0;
            if (unread <= 0)
                return;

            // Subtle vanilla-friendly unread badge in upper-right corner of the bottom button
            string badgeText = unread > 99 ? "99+" : unread.ToString();
            float badgeW = Mathf.Max(16f, badgeText.Length * 7f + 6f);
            float badgeH = 15f;
            Rect badgeRect = new Rect(drawRect.xMax - badgeW - 3f, drawRect.y + 2f, badgeW, badgeH);

            var prevColor = GUI.color;
            var prevFont = Text.Font;
            var prevAnchor = Text.Anchor;

            GUI.color = new Color(0.84f, 0.62f, 0.20f, 0.96f);
            GUI.DrawTexture(badgeRect, BaseContent.WhiteTex);
            GUI.color = new Color(0.14f, 0.11f, 0.06f, 0.9f);
            Widgets.DrawBox(badgeRect, 1);

            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = Color.black;
            Widgets.Label(badgeRect, badgeText);

            Text.Font = prevFont;
            Text.Anchor = prevAnchor;
            GUI.color = prevColor;
        }
    }
}
