using System;
using System.Collections.Generic;
using RimWorld;
using SpoilCheck.Core;
using SpoilCheck.Polaroid;
using SpoilCheck.Profiles;
using UnityEngine;
using UnityStubs.Rendering;
using Verse;
using Waylith.Rendering;
using RenderTexture = UnityEngine.RenderTexture;
using Texture2D = UnityEngine.Texture2D;
using FilterMode = UnityEngine.FilterMode;

namespace SpoilCheck.Photo
{
    public static class PhotoCaptureScope
    {
        public static bool IsCapturing;
        public static CellRect CaptureViewRect;
        public static Map CaptureMap;
    }

    public sealed class PhotoCaptureResult
    {
        public bool Success;
        public string PhotoId;
        public string ErrorMessage;
    }

    internal sealed class SpoilCheckPhotoCameraBehaviour : MonoBehaviour
    {
        public Action OnRenderCallback;

        private void OnPostRender()
        {
            OnRenderCallback?.Invoke();
        }
    }

    [StaticConstructorOnStartup]
    public static class WaylithPhotoCapture
    {
        public const int FullWidth = 960;
        public const int FullHeight = 540;
        public const int ThumbWidth = 320;
        public const int ThumbHeight = 180;

        // Debug/test hook to simulate capture failure cleanly for acceptance test T5
        public static bool DebugForceCaptureFailure;

        private static GameObject cameraHost;
        private static Camera offscreenCamera;
        private static SpoilCheckPhotoCameraBehaviour cameraBehaviour;
        private static RenderTexture fullRt;

        // Active manual 16:9 viewfinder state (allowed ONLY while initial discovery opportunity is still open)
        public static bool IsViewfinderOpen { get; private set; }
        private static string viewfinderSecretId;
        private static long viewfinderOpportunityHandle;
        private static Map viewfinderMap;

        // Opt-in pure-visual drawers registered by mods that draw custom off-Thing Waylith shaders/meshes.
        // Never invokes arbitrary MapComponentUpdate() gameplay logic!
        private sealed class RegisteredVisualDrawer
        {
            public string ModPackageId;
            public Action<Map, CellRect> Drawer;
            public int ErrorCount;
            public bool Disabled;
        }

        private static readonly List<RegisteredVisualDrawer> visualDrawers = new List<RegisteredVisualDrawer>();

        public static void RegisterPhotoVisualDrawer(string modPackageId, Action<Map, CellRect> drawer)
        {
            if (drawer == null)
                return;
            for (int i = 0; i < visualDrawers.Count; i++)
            {
                if (visualDrawers[i].Drawer == drawer)
                    return;
            }
            visualDrawers.Add(new RegisteredVisualDrawer
            {
                ModPackageId = modPackageId ?? "unknown",
                Drawer = drawer
            });
        }

        public static void OpenManualViewfinder(string secretId, long initialOpportunityHandle)
        {
            if (SpoilCheckMod.Settings != null && !SpoilCheckMod.Settings.EnablePhotoCapture)
            {
                Messages.Message("SpoilCheck_Viewfinder_CaptureDisabled".Translate().Resolve(), MessageTypeDefOf.RejectInput, historical: false);
                return;
            }

            if (string.IsNullOrEmpty(secretId) || !Observation.ObservationManager.IsOpportunityOpen(initialOpportunityHandle))
                return;

            Map oppMap = Observation.ObservationManager.GetOpportunityMap(initialOpportunityHandle);
            if (oppMap != null && Find.CurrentMap != oppMap)
            {
                Messages.Message("SpoilCheck_Viewfinder_WrongMap".Translate().Resolve(), MessageTypeDefOf.RejectInput, historical: false);
                return;
            }

            viewfinderSecretId = secretId;
            viewfinderOpportunityHandle = initialOpportunityHandle;
            viewfinderMap = oppMap ?? Find.CurrentMap;
            IsViewfinderOpen = true;
            Find.MainTabsRoot?.EscapeCurrentTab(playSound: false);
        }

        public static void CloseManualViewfinder()
        {
            IsViewfinderOpen = false;
            viewfinderSecretId = null;
            viewfinderOpportunityHandle = 0;
            viewfinderMap = null;
        }

        public static bool ValidateViewfinderStillValid(out string closeReasonKey)
        {
            closeReasonKey = null;
            if (!IsViewfinderOpen)
                return false;

            if (SpoilCheckMod.Settings != null && !SpoilCheckMod.Settings.EnablePhotoCapture)
            {
                CloseManualViewfinder();
                closeReasonKey = "SpoilCheck_Viewfinder_CaptureDisabled";
                return false;
            }

            if (!Observation.ObservationManager.IsOpportunityOpen(viewfinderOpportunityHandle))
            {
                CloseManualViewfinder();
                closeReasonKey = "SpoilCheck_Viewfinder_Expired";
                return false;
            }

            if (RimWorld.Planet.WorldRendererUtility.WorldRendered ||
                (viewfinderMap != null && Find.CurrentMap != viewfinderMap))
            {
                CloseManualViewfinder();
                closeReasonKey = "SpoilCheck_Viewfinder_WrongMap";
                return false;
            }

            return true;
        }

        public static void ViewfinderOnGUI()
        {
            if (!IsViewfinderOpen)
                return;

            // Auto-close cleanly if initial opportunity expired, photo capture was disabled, or player switched maps
            if (!ValidateViewfinderStillValid(out string reasonKey))
            {
                if (!string.IsNullOrEmpty(reasonKey))
                    Messages.Message(reasonKey.Translate().Resolve(), MessageTypeDefOf.NeutralEvent, historical: false);
                return;
            }

            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            {
                CloseManualViewfinder();
                Event.current.Use();
                return;
            }

            // Compute a centered 16:9 viewfinder frame inside the screen
            float margin = 64f;
            float availW = Mathf.Max(320f, Verse.UI.screenWidth - margin * 2f);
            float availH = Mathf.Max(180f, Verse.UI.screenHeight - margin * 2f - 54f);
            float aspect = FullWidth / (float)FullHeight;
            float frameW = availW;
            float frameH = frameW / aspect;
            if (frameH > availH)
            {
                frameH = availH;
                frameW = frameH * aspect;
            }

            Rect frame = new Rect((Verse.UI.screenWidth - frameW) * 0.5f, (Verse.UI.screenHeight - frameH) * 0.5f - 16f, frameW, frameH);

            // Subtle dark vignette outside 16:9 frame (click-through outside controls!)
            Color dim = new Color(0f, 0f, 0f, 0.35f);
            Widgets.DrawBoxSolid(new Rect(0f, 0f, Verse.UI.screenWidth, frame.y), dim);
            Widgets.DrawBoxSolid(new Rect(0f, frame.yMax, Verse.UI.screenWidth, Verse.UI.screenHeight - frame.yMax), dim);
            Widgets.DrawBoxSolid(new Rect(0f, frame.y, frame.x, frame.height), dim);
            Widgets.DrawBoxSolid(new Rect(frame.xMax, frame.y, Verse.UI.screenWidth - frame.xMax, frame.height), dim);

            // Crisp off-white 16:9 viewfinder border + corner ticks
            var prevColor = GUI.color;
            GUI.color = new Color(0.95f, 0.94f, 0.90f, 0.92f);
            Widgets.DrawBox(frame, 2);
            GUI.color = prevColor;

            // Compact bottom control bar (only this bar intercepts clicks; camera stays free!)
            Rect bar = new Rect(frame.center.x - 170f, Mathf.Min(Verse.UI.screenHeight - 86f, frame.yMax + 10f), 340f, 40f);
            Widgets.DrawWindowBackground(bar);
            Rect inner = bar.ContractedBy(5f);
            Rect btnCapture = new Rect(inner.x, inner.y, inner.width * 0.5f - 4f, inner.height);
            Rect btnCancel = new Rect(btnCapture.xMax + 8f, inner.y, inner.width * 0.5f - 4f, inner.height);

            if (Widgets.ButtonText(btnCapture, "SpoilCheck_Viewfinder_Capture".Translate().Resolve()))
            {
                ExecuteManualViewfinderCapture(frame);
            }
            if (Widgets.ButtonText(btnCancel, "Cancel".Translate().Resolve()))
            {
                CloseManualViewfinder();
            }
        }

        private static void ExecuteManualViewfinderCapture(Rect frameGuiRect)
        {
            if (!ValidateViewfinderStillValid(out string reasonKey))
            {
                if (!string.IsNullOrEmpty(reasonKey))
                    Messages.Message(reasonKey.Translate().Resolve(), MessageTypeDefOf.NeutralEvent, historical: false);
                return;
            }

            string sid = viewfinderSecretId;
            long oppHandle = viewfinderOpportunityHandle;
            Map expectedMap = viewfinderMap;
            CloseManualViewfinder();

            if (!Observation.ObservationManager.IsOpportunityOpen(oppHandle))
            {
                Messages.Message("SpoilCheck_Viewfinder_Expired".Translate().Resolve(), MessageTypeDefOf.NeutralEvent, historical: false);
                return;
            }

            var map = Find.CurrentMap;
            var profile = ProfileManager.LocalProfile;
            if (map == null || profile == null || (expectedMap != null && map != expectedMap))
            {
                Messages.Message("SpoilCheck_Viewfinder_WrongMap".Translate().Resolve(), MessageTypeDefOf.NeutralEvent, historical: false);
                return;
            }

            var rec = profile.TryGetRecord(sid);
            if (rec == null || !rec.NaturallyDiscovered)
                return;

            // Compute exact world center and orthographic half-height matching the 16:9 viewfinder rect
            var mainCam = Find.Camera;
            if (mainCam == null)
                return;

            Vector3 worldCenter = Verse.UI.UIToMapPosition(frameGuiRect.center);
            float heightRatio = frameGuiRect.height / Mathf.Max(1f, Verse.UI.screenHeight);
            float orthoSize = Mathf.Clamp(mainCam.orthographicSize * heightRatio, 4.5f, 42f);

            var result = CaptureAtWorldPose(map, new Vector3(worldCenter.x, 0f, worldCenter.z), orthoSize, rec.PhotoId);
            if (result.Success && !string.IsNullOrEmpty(result.PhotoId))
            {
                rec.PhotoId = result.PhotoId;
                ProfileManager.NotifyProfileMutated(profile);
                SpoilCheckSounds.PlayShutter();
                Messages.Message("SpoilCheck_Viewfinder_Updated".Translate().Resolve(), MessageTypeDefOf.PositiveEvent, historical: false);
            }
            else
            {
                Messages.Message("SpoilCheck_Viewfinder_Failed".Translate().Resolve(), MessageTypeDefOf.NeutralEvent, historical: false);
            }
        }

        public static PhotoCaptureResult CaptureOpportunity(OpportunityContext ctx, string replaceExistingPhotoId = null)
        {
            if (DebugForceCaptureFailure)
            {
                return new PhotoCaptureResult { Success = false, ErrorMessage = "Simulated capture failure (debug flag)." };
            }

            if (SpoilCheckMod.Settings != null && !SpoilCheckMod.Settings.EnablePhotoCapture)
            {
                return new PhotoCaptureResult { Success = false, ErrorMessage = "Photo capture disabled in settings." };
            }

            var map = ctx?.ResolveMap();
            if (map == null)
            {
                return new PhotoCaptureResult { Success = false, ErrorMessage = "No valid map for capture." };
            }

            ComputeFraming(map, ctx, out Vector3 worldCenter, out float orthoSize);
            return CaptureAtWorldPose(map, worldCenter, orthoSize, replaceExistingPhotoId);
        }

        public static PhotoCaptureResult CaptureAtWorldPose(Map map, Vector3 worldCenter, float orthoSize, string replaceExistingPhotoId = null)
        {
            if (PhotoCaptureScope.IsCapturing)
            {
                Log.Warning("[SpoilCheck] Blocked recursive photo capture attempt.");
                return new PhotoCaptureResult { Success = false, ErrorMessage = "Recursive photo capture blocked." };
            }

            if (SpoilCheckMod.Settings != null && !SpoilCheckMod.Settings.EnablePhotoCapture)
            {
                return new PhotoCaptureResult { Success = false, ErrorMessage = "Photo capture disabled in settings." };
            }

            if (DebugForceCaptureFailure)
            {
                return new PhotoCaptureResult { Success = false, ErrorMessage = "Simulated capture failure (debug flag)." };
            }

            if (map == null || Find.Camera == null)
            {
                return new PhotoCaptureResult { Success = false, ErrorMessage = "Map or main camera unavailable." };
            }

            try
            {
                EnsureOffscreenRig();

                float aspect = FullWidth / (float)FullHeight;
                float clampedOrtho = Mathf.Clamp(orthoSize, 4.0f, 38.0f);
                float halfH = clampedOrtho;
                float halfW = clampedOrtho * aspect;

                // Clamp camera center inside map bounds when map is larger than framing
                float minX = Mathf.Min(map.Size.x * 0.5f, halfW);
                float maxX = Mathf.Max(map.Size.x * 0.5f, map.Size.x - halfW);
                float minZ = Mathf.Min(map.Size.z * 0.5f, halfH);
                float maxZ = Mathf.Max(map.Size.z * 0.5f, map.Size.z - halfH);

                float cx = Mathf.Clamp(worldCenter.x, minX, maxX);
                float cz = Mathf.Clamp(worldCenter.z, minZ, maxZ);

                var mainCam = Find.Camera;
                offscreenCamera.CopyFrom(mainCam);
                offscreenCamera.enabled = false;
                offscreenCamera.ResetProjectionMatrix();
                offscreenCamera.orthographic = true;
                offscreenCamera.aspect = aspect;
                offscreenCamera.orthographicSize = clampedOrtho;
                offscreenCamera.rect = new Rect(0f, 0f, 1f, 1f);
                offscreenCamera.clearFlags = CameraClearFlags.SolidColor;
                offscreenCamera.backgroundColor = mainCam.backgroundColor;
                offscreenCamera.nearClipPlane = 0.3f;
                offscreenCamera.farClipPlane = 200f;
                offscreenCamera.cullingMask = mainCam.cullingMask;
                offscreenCamera.targetTexture = fullRt;

                // Top-down RimWorld map camera looking straight down at y=0..15 world plane
                offscreenCamera.transform.position = new Vector3(cx, 60f, cz);
                offscreenCamera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

                int minCellX = Mathf.Clamp(Mathf.FloorToInt(cx - halfW) - 3, 0, map.Size.x - 1);
                int maxCellX = Mathf.Clamp(Mathf.CeilToInt(cx + halfW) + 3, 0, map.Size.x - 1);
                int minCellZ = Mathf.Clamp(Mathf.FloorToInt(cz - halfH) - 3, 0, map.Size.z - 1);
                int maxCellZ = Mathf.Clamp(Mathf.CeilToInt(cz + halfH) + 3, 0, map.Size.z - 1);

                CellRect captureRect = CellRect.FromLimits(minCellX, minCellZ, maxCellX, maxCellZ);

                bool isDifferentMap = Find.CurrentMap != map;
                PhotoCaptureScope.IsCapturing = true;
                PhotoCaptureScope.CaptureViewRect = captureRect;
                PhotoCaptureScope.CaptureMap = map;

                var capturedCommands = new List<MeshDrawCommand>(1024);
                try
                {
                    using (MeshDrawSubmission.BeginCapture(capturedCommands))
                    {
                        RenderMapSceneForPhoto(map, captureRect);
                    }

                    var renderer = CameraTextureRenderer.Current;
                    if (renderer == null)
                    {
                        return new PhotoCaptureResult { Success = false, ErrorMessage = "Waylith CameraTextureRenderer.Current is null." };
                    }

                    CameraView view = CameraViewFactory.GetView(offscreenCamera);
                    renderer.Render(fullRt, capturedCommands, view, new Rect(0f, 0f, 1f, 1f), mainCam.backgroundColor);

                    if (Prefs.DevMode)
                    {
                        Log.Message($"[SpoilCheck.Photo] Captured {capturedCommands.Count} Waylith mesh commands at ({cx:0.0},{cz:0.0}) ortho={clampedOrtho:0.0} rect={captureRect}");
                    }
                }
                finally
                {
                    cameraBehaviour.OnRenderCallback = null;
                    PhotoCaptureScope.IsCapturing = false;
                    PhotoCaptureScope.CaptureMap = null;
                    offscreenCamera.targetTexture = null;

                    if (isDifferentMap && Find.CurrentMap != null)
                    {
                        try { Find.CurrentMap.skyManager?.SkyManagerUpdate(); } catch { }
                    }
                }

                // Read back RGBA pixels from Waylith RenderTexture
                byte[] rgbaTopDown = null;
                bool readOk = false;

                var readRenderer = CameraTextureRenderer.Current;
                if (readRenderer != null && readRenderer.TryReadPixels(fullRt, out rgbaTopDown) &&
                    rgbaTopDown != null && rgbaTopDown.Length == FullWidth * FullHeight * 4)
                {
                    readOk = true;
                }

                if (!readOk)
                {
                    // Fallback via UnityStubs Texture2D.ReadPixels
                    var prevActive = RenderTexture.active;
                    RenderTexture.active = fullRt;
                    Texture2D tmp = null;
                    try
                    {
                        tmp = new Texture2D(FullWidth, FullHeight, TextureFormat.RGBA32, false);
                        tmp.ReadPixels(new Rect(0, 0, FullWidth, FullHeight), 0, 0, false);
                        tmp.Apply(false, false);
                        rgbaTopDown = tmp.GetRgba32OrNull();
                        readOk = rgbaTopDown != null && rgbaTopDown.Length == FullWidth * FullHeight * 4;
                    }
                    finally
                    {
                        RenderTexture.active = prevActive;
                        if (tmp != null) UnityEngine.Object.Destroy(tmp);
                    }
                }

                if (!readOk || rgbaTopDown == null)
                {
                    return new PhotoCaptureResult { Success = false, ErrorMessage = "RenderTexture pixel readback returned no data." };
                }

                // Ensure full opacity (alpha = 255) so Polaroid frame never bleeds through sky/fog
                for (int i = 3; i < rgbaTopDown.Length; i += 4)
                    rgbaTopDown[i] = 255;

                byte[] fullPng = EncodeRgbaTopDownToPng(rgbaTopDown, FullWidth, FullHeight);
                byte[] thumbRgba = DownsampleRgbaBox(rgbaTopDown, FullWidth, FullHeight, ThumbWidth, ThumbHeight);
                byte[] thumbPng = EncodeRgbaTopDownToPng(thumbRgba, ThumbWidth, ThumbHeight);

                if (fullPng == null || fullPng.Length == 0)
                {
                    return new PhotoCaptureResult { Success = false, ErrorMessage = "PNG encoding returned empty buffer." };
                }

                string photoId = PhotoStorage.SavePhotoBytes(fullPng, thumbPng, replaceExistingPhotoId);
                if (string.IsNullOrEmpty(photoId))
                {
                    return new PhotoCaptureResult { Success = false, ErrorMessage = "Failed to write photo PNG to disk." };
                }

                return new PhotoCaptureResult { Success = true, PhotoId = photoId };
            }
            catch (Exception ex)
            {
                Log.Warning($"[SpoilCheck] Offscreen photo capture failed safely (neutral fallback will be used): {ex}");
                return new PhotoCaptureResult { Success = false, ErrorMessage = ex.Message };
            }
        }

        private static void RenderMapSceneForPhoto(Map map, CellRect captureRect)
        {
            // Pure 3D scene pass: preserves terrain, Waylith shaders, sky lighting, fog of war,
            // dynamic things, flecks and weather, while completely omitting UI, pawn labels,
            // selection brackets, designations, world overlays, and arbitrary MapComponentUpdate() logic.
            map.skyManager?.SkyManagerUpdate();
            map.mapDrawer?.MapMeshDrawerUpdate_First();
            map.mapDrawer?.DrawMapMesh();
            map.dynamicDrawManager?.DrawDynamicThings();
            map.flecks?.FleckManagerDraw();
            map.weatherManager?.DrawAllWeather();
            map.gameConditionManager?.GameConditionManagerDraw(map);

            // Opt-in pure-visual drawers registered explicitly by mods for custom off-Thing shaders/meshes.
            for (int i = 0; i < visualDrawers.Count; i++)
            {
                var entry = visualDrawers[i];
                if (entry == null || entry.Disabled || entry.Drawer == null)
                    continue;
                try
                {
                    entry.Drawer(map, captureRect);
                }
                catch (Exception ex)
                {
                    entry.ErrorCount++;
                    Log.ErrorOnce(
                        $"[SpoilCheck] Isolated exception in PhotoVisualDrawer for mod '{entry.ModPackageId}': {ex}",
                        entry.ModPackageId.GetHashCode() ^ 0x4F70);
                    if (entry.ErrorCount >= 3)
                    {
                        entry.Disabled = true;
                        Log.Warning($"[SpoilCheck] Disabled faulty PhotoVisualDrawer for mod '{entry.ModPackageId}'.");
                    }
                }
            }
        }

        private static void EnsureOffscreenRig()
        {
            if (cameraHost == null || offscreenCamera == null)
            {
                cameraHost = new GameObject("SpoilCheck_OffscreenPhotoCamera");
                UnityEngine.Object.DontDestroyOnLoad(cameraHost);
                offscreenCamera = cameraHost.AddComponent<Camera>();
                offscreenCamera.enabled = false;
                cameraBehaviour = cameraHost.AddComponent<SpoilCheckPhotoCameraBehaviour>();
            }

            if (fullRt == null || !fullRt.IsCreated())
            {
                fullRt = new RenderTexture(FullWidth, FullHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                fullRt.name = "SpoilCheck_PhotoRT_960x540";
                fullRt.filterMode = FilterMode.Bilinear;
                fullRt.Create();
            }
        }

        private static void ComputeFraming(Map map, OpportunityContext ctx, out Vector3 worldCenter, out float orthoSize)
        {
            float minX = float.MaxValue, maxX = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;
            int validPoints = 0;

            if (ctx?.Subjects != null)
            {
                for (int i = 0; i < ctx.Subjects.Count; i++)
                {
                    var t = ctx.Subjects[i];
                    if (t == null || !t.Spawned || t.Map != map)
                        continue;
                    Vector3 p = t.DrawPos;
                    if (p.x < minX) minX = p.x;
                    if (p.x > maxX) maxX = p.x;
                    if (p.z < minZ) minZ = p.z;
                    if (p.z > maxZ) maxZ = p.z;
                    validPoints++;
                }
            }

            if (validPoints == 0)
            {
                IntVec3 focus = ctx?.ResolveFocusCell() ?? IntVec3.Invalid;
                if (!focus.IsValid)
                    focus = map.Center;
                worldCenter = focus.ToVector3Shifted();
                float radius = Mathf.Clamp(ctx?.FramingRadiusCells ?? 4.5f, 3.0f, 18.0f);
                orthoSize = Mathf.Max(5.5f, radius * 1.15f);
                return;
            }

            worldCenter = new Vector3((minX + maxX) * 0.5f, 0f, (minZ + maxZ) * 0.5f);
            float pad = Mathf.Clamp(ctx?.FramingRadiusCells ?? 4.5f, 2.5f, 12.0f);
            float spanX = (maxX - minX) + pad * 2f;
            float spanZ = (maxZ - minZ) + pad * 2f;
            float aspect = FullWidth / (float)FullHeight;
            float neededHalfH = Mathf.Max(spanZ * 0.5f, (spanX * 0.5f) / aspect);
            orthoSize = Mathf.Clamp(neededHalfH, 5.5f, 28.0f);
        }

        private static byte[] EncodeRgbaTopDownToPng(byte[] rgbaTopDown, int width, int height)
        {
            // UnityEngine.ImageConversion.EncodeToPNG expects bottom-up Texture2D pixel layout,
            // while Waylith's TryReadPixels returns top-down RGBA rows. Flip rows into Texture2D
            // and encode via ImageConversion.EncodeToPNG for guaranteed upright PNG output.
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                int rowBytes = width * 4;
                byte[] bottomUp = new byte[rgbaTopDown.Length];
                for (int y = 0; y < height; y++)
                {
                    Buffer.BlockCopy(rgbaTopDown, y * rowBytes, bottomUp, (height - 1 - y) * rowBytes, rowBytes);
                }
                tex.LoadRawTextureData(bottomUp);
                tex.Apply(false, false);
                return ImageConversion.EncodeToPNG(tex);
            }
            finally
            {
                UnityEngine.Object.Destroy(tex);
            }
        }

        private static byte[] DownsampleRgbaBox(byte[] src, int srcW, int srcH, int dstW, int dstH)
        {
            byte[] dst = new byte[dstW * dstH * 4];
            float scaleX = srcW / (float)dstW;
            float scaleY = srcH / (float)dstH;

            for (int dy = 0; dy < dstH; dy++)
            {
                int sy0 = Mathf.Clamp(Mathf.FloorToInt(dy * scaleY), 0, srcH - 1);
                int sy1 = Mathf.Clamp(Mathf.CeilToInt((dy + 1) * scaleY), sy0 + 1, srcH);

                for (int dx = 0; dx < dstW; dx++)
                {
                    int sx0 = Mathf.Clamp(Mathf.FloorToInt(dx * scaleX), 0, srcW - 1);
                    int sx1 = Mathf.Clamp(Mathf.CeilToInt((dx + 1) * scaleX), sx0 + 1, srcW);

                    int r = 0, g = 0, b = 0, count = 0;
                    for (int sy = sy0; sy < sy1; sy++)
                    {
                        int row = sy * srcW * 4;
                        for (int sx = sx0; sx < sx1; sx++)
                        {
                            int idx = row + sx * 4;
                            r += src[idx];
                            g += src[idx + 1];
                            b += src[idx + 2];
                            count++;
                        }
                    }

                    int o = (dy * dstW + dx) * 4;
                    dst[o] = (byte)(r / count);
                    dst[o + 1] = (byte)(g / count);
                    dst[o + 2] = (byte)(b / count);
                    dst[o + 3] = 255;
                }
            }
            return dst;
        }
    }
}
