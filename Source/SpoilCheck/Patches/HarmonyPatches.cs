using HarmonyLib;
using RimWorld;
using SpoilCheck.Compat;
using SpoilCheck.Observation;
using SpoilCheck.Options;
using SpoilCheck.Photo;
using SpoilCheck.Polaroid;
using SpoilCheck.Profiles;
using SpoilCheck.Testing;
using Verse;

namespace SpoilCheck.Patches
{
    [HarmonyPatch(typeof(UIRoot_Entry), nameof(UIRoot_Entry.UIRootUpdate))]
    internal static class Patch_UIRootEntry_Update
    {
        private static void Postfix()
        {
            SpoilCheckTestSessionManager.UpdateRealtime();
            ModCompatibilityManager.TryShowPendingCompatibilityNotification();
        }
    }

    [HarmonyPatch(typeof(UIRoot_Entry), nameof(UIRoot_Entry.UIRootOnGUI))]
    internal static class Patch_UIRootEntry_OnGUI
    {
        private static void Postfix()
        {
            SpoilerAlertOverlayController.OnGUI();
        }
    }

    [HarmonyPatch(typeof(UIRoot_Play), nameof(UIRoot_Play.UIRootUpdate))]
    internal static class Patch_UIRootPlay_Update
    {
        private static void Postfix()
        {
            SpoilCheckTestSessionManager.UpdateRealtime();
            ObservationManager.UpdateActiveOpportunitiesRealtime();
            PolaroidOverlayController.UpdateRealtime();
        }
    }

    [HarmonyPatch(typeof(UIRoot_Play), nameof(UIRoot_Play.UIRootOnGUI))]
    internal static class Patch_UIRootPlay_OnGUI
    {
        private static void Postfix()
        {
            WaylithPhotoCapture.ViewfinderOnGUI();
            PolaroidOverlayController.OnGUI();
            SpoilerAlertOverlayController.OnGUI();
        }
    }

    [HarmonyPatch(typeof(CameraDriver), nameof(CameraDriver.CurrentViewRect), MethodType.Getter)]
    internal static class Patch_CameraDriver_CurrentViewRect
    {
        private static bool Prefix(ref CellRect __result)
        {
            if (PhotoCaptureScope.IsCapturing)
            {
                __result = PhotoCaptureScope.CaptureViewRect;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(GenScene), nameof(GenScene.GoToMainMenu))]
    internal static class Patch_GenScene_GoToMainMenu
    {
        private static void Prefix()
        {
            ObservationManager.ResetRuntimeState();
            PolaroidOverlayController.ResetRuntimeState();
            ProfileManager.ResetViewedProfileToActive();
            UI.MainTabWindow_SpoilCheck.ResetStateForContextChange();
            SecretOptionsEngine.NotifyEffectiveOptionsChanged();
        }
    }
}
