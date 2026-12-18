using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    internal sealed class EagleImportResult
    {
        public Texture2D texture;
        public string assetPath;
        public bool wasAlreadyImported;
    }

    internal static class EagleTextureFiles
    {
        public static string GetInfoDirectory(string libraryPath, string itemId)
        {
            return Path.Combine(libraryPath, "images", itemId + ".info");
        }

        public static string FindThumbnailPath(string libraryPath, EagleItem item)
        {
            if (item == null || string.IsNullOrEmpty(libraryPath))
                return null;

            string infoDir = GetInfoDirectory(libraryPath, item.id);
            if (!Directory.Exists(infoDir))
                return null;

            try
            {
                string expected = Path.Combine(infoDir, item.name + "_thumbnail.png");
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
            if (!Directory.Exists(infoDir))
                return null;

            string extension = (item.ext ?? string.Empty).Trim().TrimStart('.').ToLowerInvariant();
            if (string.IsNullOrEmpty(extension))
                return null;

            try
            {
                string expected = Path.Combine(infoDir, item.name + "." + extension);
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
            if (!string.Equals(Path.GetExtension(path).TrimStart('.'), extension,
                    StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string fileName = Path.GetFileNameWithoutExtension(path);
            return !fileName.EndsWith("_thumbnail", StringComparison.OrdinalIgnoreCase) &&
                   !fileName.EndsWith("_preview", StringComparison.OrdinalIgnoreCase);
        }
    }

    internal static class EagleTextureImporter
    {
        public const string DefaultImportFolder = "Assets/EagleImports";
        public const string ImportFolderPrefKey = "EagleTexturePicker.ImportFolder";

        private static readonly HashSet<string> ImportableExtensions =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "png", "jpg", "jpeg", "tga", "bmp", "tif", "tiff",
                "psd", "exr", "hdr", "dds", "gif", "iff", "pict", "pic", "pct"
            };

        public static string ImportFolder
        {
            get
            {
                string value = EditorPrefs.GetString(ImportFolderPrefKey, DefaultImportFolder);
                try
                {
                    return NormalizeImportFolder(value);
                }
                catch (ArgumentException)
                {
                    return DefaultImportFolder;
                }
            }
            set
            {
                EditorPrefs.SetString(ImportFolderPrefKey, NormalizeImportFolder(value));
            }
        }

        public static string NormalizeImportFolder(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder))
                return DefaultImportFolder;

            string normalized = folder.Trim().Replace('\\', '/').TrimEnd('/');
            if (!normalized.StartsWith("Assets/", StringComparison.Ordinal) ||
                normalized.IndexOf("..", StringComparison.Ordinal) >= 0)
            {
                throw new ArgumentException("导入目录必须是 Assets/ 下的子目录。", nameof(folder));
            }
            return normalized;
        }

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

        public static async Task<EagleImportResult> ImportAsync(EagleItem item, string libraryPath)
        {
            if (item == null)
                throw new EagleApiException("没有选择 EAGLE 素材。");

            string extension = NormalizeExtension(item.ext);
            if (!IsImportableExtension(extension))
            {
                throw new EagleApiException(
                    "EAGLE 素材 “" + item.name + "” 的格式 ." + extension + " 不能直接作为 Unity 纹理导入。");
            }

            string importFolder = ImportFolder;
            EnsureAssetFolder(importFolder);

            string existingAssetPath = FindExistingAsset(importFolder, item.id);
            if (!string.IsNullOrEmpty(existingAssetPath))
            {
                Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(existingAssetPath);
                if (existing != null)
                {
                    return new EagleImportResult
                    {
                        texture = existing,
                        assetPath = existingAssetPath,
                        wasAlreadyImported = true
                    };
                }
            }

            string sourcePath = await ResolveOriginalFilePathAsync(item, libraryPath).ConfigureAwait(true);
            string assetPath = importFolder + "/" + BuildFileName(item, extension);
            string fullPath = ToFullPath(assetPath);

            if (!File.Exists(fullPath))
            {
                try
                {
                    File.Copy(sourcePath, fullPath, false);
                }
                catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
                {
                    throw new EagleApiException(
                        "复制 EAGLE 原图到 Unity 项目失败：" + exception.Message, exception);
                }
            }

            AssetDatabase.ImportAsset(
                assetPath,
                ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);

            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (texture == null)
            {
                throw new EagleApiException(
                    "文件已复制到 “" + assetPath + "”，但 Unity 没有将它导入为 Texture2D（格式 ." + extension + "）。");
            }

            return new EagleImportResult
            {
                texture = texture,
                assetPath = assetPath,
                wasAlreadyImported = false
            };
        }

        private static async Task<string> ResolveOriginalFilePathAsync(EagleItem item, string libraryPath)
        {
            string fromDisk = EagleTextureFiles.FindOriginalPath(libraryPath, item);
            if (!string.IsNullOrEmpty(fromDisk))
                return fromDisk;

            // Eagle calls this endpoint "thumbnail", but the V1 API returns the
            // actual image file path in the library's *.info directory.
            string fromApi = await EagleApiClient.GetItemFilePathAsync(item.id).ConfigureAwait(true);
            if (!string.IsNullOrEmpty(fromApi) && File.Exists(fromApi) &&
                IsImportableExtension(Path.GetExtension(fromApi)))
            {
                return fromApi;
            }

            throw new EagleApiException(
                "找不到 EAGLE 素材 “" + item.name + "” 的原始文件。它可能尚未下载到本地，或者文件正被 Eagle 占用。");
        }

        private static string BuildFileName(EagleItem item, string extension)
        {
            string safeName = SanitizeFileName(item.name);
            if (safeName.Length > 64)
                safeName = safeName.Substring(0, 64).Trim();
            if (string.IsNullOrEmpty(safeName))
                safeName = "texture";

            string safeId = SanitizeFileName(item.id);
            return safeName + "__" + safeId + "." + extension;
        }

        private static string SanitizeFileName(string value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            char[] invalid = Path.GetInvalidFileNameChars();
            var chars = value.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                char ch = chars[i];
                if (char.IsControl(ch) || Array.IndexOf(invalid, ch) >= 0)
                    chars[i] = '_';
            }

            return new string(chars).Trim().TrimEnd('.', ' ');
        }

        private static string FindExistingAsset(string importFolder, string itemId)
        {
            string fullFolder = ToFullPath(importFolder);
            if (!Directory.Exists(fullFolder))
                return null;

            string suffix = "__" + itemId;
            try
            {
                foreach (string path in Directory.EnumerateFiles(fullFolder))
                {
                    if (string.Equals(Path.GetExtension(path), ".meta", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string fileName = Path.GetFileNameWithoutExtension(path);
                    if (!fileName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                        continue;

                    return importFolder + "/" + Path.GetFileName(path);
                }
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

        private static void EnsureAssetFolder(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder))
                return;

            string[] parts = assetFolder.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    string guid = AssetDatabase.CreateFolder(current, parts[i]);
                    if (string.IsNullOrEmpty(guid))
                        throw new EagleApiException("无法创建 Unity 导入目录：" + next);
                }
                current = next;
            }

            if (!AssetDatabase.IsValidFolder(assetFolder))
                throw new EagleApiException("无法创建 Unity 导入目录：" + assetFolder);
        }

        private static string ToFullPath(string assetPath)
        {
            return Path.GetFullPath(Path.Combine(
                Application.dataPath, "..", assetPath.Replace('/', Path.DirectorySeparatorChar)));
        }
    }
}
