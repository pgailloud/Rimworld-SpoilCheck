using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using SpoilCheck.Profiles;
using SpoilCheck.Testing;
using UnityEngine;
using Verse;

namespace SpoilCheck.Photo
{
    public struct PhotoDiskStats
    {
        public int PhotoCount;
        public int TotalFileCount;
        public long TotalBytes;
    }

    [StaticConstructorOnStartup]
    public static class PhotoStorage
    {
        private static readonly Dictionary<string, Texture2D> fullCache = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Texture2D> thumbCache = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        private static Texture2D neutralPlaceholder;

        public static string PhotosDir =>
            SpoilCheckTestSessionManager.IsIsolatedSandboxActive && !string.IsNullOrEmpty(SpoilCheckTestSessionManager.IsolatedPhotosFolder)
                ? SpoilCheckTestSessionManager.IsolatedPhotosFolder
                : ProfileManager.PhotosFolder;

        /// <summary>
        /// Releases cached textures and deletes a temporary SecretTesting photo directory.
        /// Never touches real player photographs in ProfileManager.PhotosFolder.
        /// </summary>
        public static void CleanupTestSessionPhotos(string testFolder)
        {
            if (string.IsNullOrEmpty(testFolder))
                return;

            try
            {
                string fullTest = Path.GetFullPath(testFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string fullReal = Path.GetFullPath(ProfileManager.PhotosFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (string.Equals(fullTest, fullReal, StringComparison.OrdinalIgnoreCase) ||
                    !Path.GetFileName(fullTest).StartsWith(SpoilCheckTestSessionManager.TestPhotoDirPrefix, StringComparison.Ordinal))
                {
                    return;
                }

                if (Directory.Exists(fullTest))
                {
                    var files = Directory.GetFiles(fullTest, "*.png", SearchOption.TopDirectoryOnly);
                    for (int i = 0; i < files.Length; i++)
                    {
                        string name = Path.GetFileNameWithoutExtension(files[i]);
                        if (name.EndsWith("_thumb", StringComparison.OrdinalIgnoreCase))
                            name = name.Substring(0, name.Length - "_thumb".Length);
                        InvalidateCache(name);
                    }
                    Directory.Delete(fullTest, recursive: true);
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"[SpoilCheck] Could not clean up test session photo directory '{testFolder}': {ex.Message}");
            }
        }

        /// <summary>
        /// Startup crash-recovery cleanup: removes any orphaned _TestSession_* subdirectories under Photos/.
        /// </summary>
        public static int CleanupOrphanedTestFolders()
        {
            int removed = 0;
            try
            {
                string root = ProfileManager.PhotosFolder;
                if (!Directory.Exists(root))
                    return 0;

                var dirs = Directory.GetDirectories(root, SpoilCheckTestSessionManager.TestPhotoDirPrefix + "*", SearchOption.TopDirectoryOnly);
                for (int i = 0; i < dirs.Length; i++)
                {
                    try
                    {
                        Directory.Delete(dirs[i], recursive: true);
                        removed++;
                    }
                    catch (Exception ex)
                    {
                        Log.Warning($"[SpoilCheck] Could not delete orphaned test photo folder '{dirs[i]}': {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"[SpoilCheck] Orphaned test photo folder scan failed: {ex.Message}");
            }
            return removed;
        }

        public static string GetFullPath(string photoId)
        {
            return string.IsNullOrEmpty(photoId) ? null : Path.Combine(PhotosDir, photoId + ".png");
        }

        public static string GetThumbPath(string photoId)
        {
            return string.IsNullOrEmpty(photoId) ? null : Path.Combine(PhotosDir, photoId + "_thumb.png");
        }

        public static bool PhotoFileExists(string photoId)
        {
            var path = GetFullPath(photoId);
            return !string.IsNullOrEmpty(path) && File.Exists(path);
        }

        public static string SavePhotoBytes(byte[] fullPng, byte[] thumbPng, string existingPhotoId = null)
        {
            try
            {
                Directory.CreateDirectory(PhotosDir);
                string photoId = string.IsNullOrEmpty(existingPhotoId) ? Guid.NewGuid().ToString("N") : existingPhotoId;

                string fullPath = GetFullPath(photoId);
                string thumbPath = GetThumbPath(photoId);

                if (fullPng != null && fullPng.Length > 0)
                    File.WriteAllBytes(fullPath, fullPng);
                if (thumbPng != null && thumbPng.Length > 0)
                    File.WriteAllBytes(thumbPath, thumbPng);

                InvalidateCache(photoId);
                return photoId;
            }
            catch (Exception ex)
            {
                Log.Warning($"[SpoilCheck] Could not persist discovery photo to disk: {ex.Message}");
                return null;
            }
        }

        public static string DuplicatePhoto(string sourcePhotoId)
        {
            if (string.IsNullOrEmpty(sourcePhotoId))
                return null;
            try
            {
                string srcFull = GetFullPath(sourcePhotoId);
                if (!File.Exists(srcFull))
                    return null;

                Directory.CreateDirectory(PhotosDir);
                string newId = Guid.NewGuid().ToString("N");
                File.Copy(srcFull, GetFullPath(newId), overwrite: true);

                string srcThumb = GetThumbPath(sourcePhotoId);
                if (File.Exists(srcThumb))
                    File.Copy(srcThumb, GetThumbPath(newId), overwrite: true);

                return newId;
            }
            catch (Exception ex)
            {
                Log.Warning($"[SpoilCheck] Failed to duplicate photo '{sourcePhotoId}': {ex.Message}");
                return null;
            }
        }

        public static Texture2D LoadThumbnail(string photoId)
        {
            if (string.IsNullOrEmpty(photoId))
                return GetNeutralPlaceholder();

            if (thumbCache.TryGetValue(photoId, out var cached) && cached != null)
                return cached;

            string path = GetThumbPath(photoId);
            if (!File.Exists(path))
                path = GetFullPath(photoId);

            var tex = TryLoadPng(path);
            if (tex != null)
            {
                thumbCache[photoId] = tex;
                return tex;
            }
            return GetNeutralPlaceholder();
        }

        public static Texture2D LoadFullPhoto(string photoId)
        {
            if (string.IsNullOrEmpty(photoId))
                return GetNeutralPlaceholder();

            if (fullCache.TryGetValue(photoId, out var cached) && cached != null)
                return cached;

            var tex = TryLoadPng(GetFullPath(photoId));
            if (tex != null)
            {
                fullCache[photoId] = tex;
                return tex;
            }
            return GetNeutralPlaceholder();
        }

        public static void InvalidateCache(string photoId)
        {
            if (string.IsNullOrEmpty(photoId))
                return;
            if (fullCache.TryGetValue(photoId, out var f))
            {
                if (f != null) UnityEngine.Object.Destroy(f);
                fullCache.Remove(photoId);
            }
            if (thumbCache.TryGetValue(photoId, out var t))
            {
                if (t != null) UnityEngine.Object.Destroy(t);
                thumbCache.Remove(photoId);
            }
        }

        private static Texture2D TryLoadPng(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                    return null;
                byte[] data = File.ReadAllBytes(path);
                if (data == null || data.Length == 0)
                    return null;
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (ImageConversion.LoadImage(tex, data, markNonReadable: false))
                {
                    tex.filterMode = FilterMode.Bilinear;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    return tex;
                }
                UnityEngine.Object.Destroy(tex);
            }
            catch (Exception ex)
            {
                Log.Warning($"[SpoilCheck] Failed to load photo '{path}': {ex.Message}");
            }
            return null;
        }

        public static Texture2D GetNeutralPlaceholder()
        {
            if (neutralPlaceholder != null)
                return neutralPlaceholder;

            // Warm neutral photographic paper tone with subtle vignette frame
            const int w = 320;
            const int h = 180;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1)) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    float shade = Mathf.Clamp01(1f - dist * 0.28f);
                    bool border = x < 3 || x >= w - 3 || y < 3 || y >= h - 3;
                    if (border)
                    {
                        pixels[y * w + x] = new Color32(42, 46, 52, 255);
                    }
                    else
                    {
                        byte r = (byte)Mathf.RoundToInt(56 * shade + 10);
                        byte g = (byte)Mathf.RoundToInt(60 * shade + 10);
                        byte b = (byte)Mathf.RoundToInt(66 * shade + 12);
                        pixels[y * w + x] = new Color32(r, g, b, 255);
                    }
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            tex.filterMode = FilterMode.Bilinear;
            neutralPlaceholder = tex;
            return neutralPlaceholder;
        }

        public static PhotoDiskStats ComputeDiskStats()
        {
            var stats = new PhotoDiskStats();
            try
            {
                if (!Directory.Exists(PhotosDir))
                    return stats;

                var files = Directory.GetFiles(PhotosDir, "*.png", SearchOption.TopDirectoryOnly);
                for (int i = 0; i < files.Length; i++)
                {
                    var fi = new FileInfo(files[i]);
                    stats.TotalFileCount++;
                    stats.TotalBytes += fi.Length;
                    if (!fi.Name.EndsWith("_thumb.png", StringComparison.OrdinalIgnoreCase))
                        stats.PhotoCount++;
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"[SpoilCheck] Failed to compute photo disk stats: {ex.Message}");
            }
            return stats;
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            double kb = bytes / 1024.0;
            if (kb < 1024.0) return $"{kb:0.0} KB";
            double mb = kb / 1024.0;
            return $"{mb:0.00} MB";
        }

        public static void OpenPhotosFolder()
        {
            try
            {
                Directory.CreateDirectory(PhotosDir);
                Process.Start(new ProcessStartInfo
                {
                    FileName = PhotosDir,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                Log.Warning($"[SpoilCheck] Could not open photos folder '{PhotosDir}': {ex.Message}");
                Application.OpenURL("file://" + PhotosDir.Replace('\\', '/'));
            }
        }
    }
}
