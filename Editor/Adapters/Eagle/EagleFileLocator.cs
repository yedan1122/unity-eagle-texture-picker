using System;
using System.Collections.Generic;
using System.IO;

namespace Yedan.EagleTexturePicker
{
    internal static class TextureImportRules
    {
        private static readonly HashSet<string> ImportableExtensions =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "png", "jpg", "jpeg", "tga", "bmp", "tif", "tiff",
                "psd", "exr", "hdr", "dds", "gif", "iff", "pict", "pic", "pct"
            };

        public static bool IsImportableExtension(string extension)
        {
            if (string.IsNullOrWhiteSpace(extension))
                return false;
            return ImportableExtensions.Contains(extension.Trim().TrimStart('.'));
        }

        public static string NormalizeExtension(string extension)
        {
            return (extension ?? string.Empty).Trim().TrimStart('.').ToLowerInvariant();
        }
    }

    /// <summary>
    /// Pure filesystem locator for EAGLE's per-item info directory. It never
    /// treats the API's legacy "thumbnail" result as proof of original identity.
    /// </summary>
    internal static class EagleTextureFiles
    {
        public static string GetInfoDirectory(string libraryPath, string itemId)
        {
            if (string.IsNullOrEmpty(libraryPath) || string.IsNullOrEmpty(itemId))
                return null;
            return Path.Combine(libraryPath, "images", itemId + ".info");
        }

        public static string FindThumbnailPath(string libraryPath, EagleItem item)
        {
            if (item == null || string.IsNullOrEmpty(libraryPath))
                return null;
            string infoDir = GetInfoDirectory(libraryPath, item.id);
            if (string.IsNullOrEmpty(infoDir) || !Directory.Exists(infoDir))
                return null;

            try
            {
                string expected = Path.Combine(infoDir, (item.name ?? string.Empty) + "_thumbnail.png");
                if (File.Exists(expected))
                    return expected;
                foreach (string path in Directory.EnumerateFiles(infoDir, "*_thumbnail.*"))
                    return path;
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
            return null;
        }

        public static string FindOriginalPath(string libraryPath, EagleItem item)
        {
            if (item == null || string.IsNullOrEmpty(libraryPath))
                return null;
            string infoDir = GetInfoDirectory(libraryPath, item.id);
            if (string.IsNullOrEmpty(infoDir) || !Directory.Exists(infoDir))
                return null;
            string extension = TextureImportRules.NormalizeExtension(item.ext);
            if (string.IsNullOrEmpty(extension))
                return null;

            try
            {
                string expected = Path.Combine(infoDir, (item.name ?? string.Empty) + "." + extension);
                if (IsOriginalFile(expected, extension))
                    return expected;

                string bestPath = null;
                long bestLength = -1;
                foreach (string path in Directory.EnumerateFiles(infoDir))
                {
                    if (!IsOriginalFile(path, extension))
                        continue;
                    long length = new FileInfo(path).Length;
                    if (length > bestLength)
                    {
                        bestPath = path;
                        bestLength = length;
                    }
                }
                return bestPath;
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }

        public static string FindPreviewSourcePath(string libraryPath, EagleItem item)
        {
            string thumbnail = FindThumbnailPath(libraryPath, item);
            if (!string.IsNullOrEmpty(thumbnail))
                return thumbnail;
            return FindOriginalPath(libraryPath, item);
        }

        internal static bool IsOriginalFile(string path, string extension)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return false;
            if (!string.Equals(
                    Path.GetExtension(path).TrimStart('.'), extension, StringComparison.OrdinalIgnoreCase))
                return false;

            string fileName = Path.GetFileNameWithoutExtension(path);
            return !fileName.EndsWith("_thumbnail", StringComparison.OrdinalIgnoreCase) &&
                   !fileName.EndsWith("_preview", StringComparison.OrdinalIgnoreCase);
        }
    }
}
