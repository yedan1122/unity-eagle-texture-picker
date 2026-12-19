using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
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
        public string sourceSha256;
    }

    internal sealed class TextureImportException : Exception
    {
        public TextureImportException(string message, string assetPath, bool mayHaveCreatedFile)
            : base(message)
        {
            AssetPath = assetPath ?? string.Empty;
            MayHaveCreatedFile = mayHaveCreatedFile;
        }

        public TextureImportException(
            string message, Exception inner, string assetPath, bool mayHaveCreatedFile)
            : base(message, inner)
        {
            AssetPath = assetPath ?? string.Empty;
            MayHaveCreatedFile = mayHaveCreatedFile;
        }

        public string AssetPath { get; private set; }
        public bool MayHaveCreatedFile { get; private set; }
    }

    /// <summary>
    /// Copies an EAGLE original into the configured Assets folder, reusing an
    /// existing ID-named asset without rewriting it. Unity asset operations stay
    /// on the calling Editor main thread.
    /// </summary>
    internal sealed class EagleTextureImporter
    {
        private readonly IEagleGateway _gateway;
        private readonly string _projectRoot;

        public EagleTextureImporter(IEagleGateway gateway, string projectRoot)
        {
            _gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
            _projectRoot = projectRoot ?? throw new ArgumentNullException(nameof(projectRoot));
        }

        public async Task<EagleImportResult> ImportAsync(
            EagleItem item, string libraryPath, string importFolder, CancellationToken cancellationToken)
        {
            if (item == null)
                throw new TextureImportException("没有选择 EAGLE 素材。", null, false);
            string extension = TextureImportRules.NormalizeExtension(item.ext);
            if (!TextureImportRules.IsImportableExtension(extension))
            {
                throw new TextureImportException(
                    "EAGLE 素材 “" + item.name + "” 的格式 ." + extension +
                    " 不能直接作为 Unity 纹理导入。", null, false);
            }
            string normalizedFolder = PickerPathRules.NormalizeImportFolder(importFolder);
            cancellationToken.ThrowIfCancellationRequested();

            EnsureAssetFolder(normalizedFolder);
            string existingAssetPath = FindExistingAsset(normalizedFolder, SanitizeFileName(item.id));
            string sourcePath = null;
            string sourceHash = null;
            if (!string.IsNullOrEmpty(existingAssetPath))
            {
                // An existing Unity asset may only be reused when its raw file
                // still matches this request's source version. A different
                // file with the same Eagle item id is reported, never silently
                // reused as the trial candidate or overwritten.
                sourcePath = await ResolveOriginalFilePathAsync(
                    item, libraryPath, extension, cancellationToken).ConfigureAwait(true);
                sourceHash = ComputeFileSha256(sourcePath);
                string existingHash = ComputeFileSha256(ToFullPath(existingAssetPath));
                if (!string.Equals(sourceHash, existingHash, StringComparison.OrdinalIgnoreCase))
                {
                    throw new TextureImportException(
                        "导入目录已有同 ID 资产 “" + existingAssetPath +
                        "”，但其内容与当前 EAGLE 原图版本不一致；未复用也未覆盖。",
                        existingAssetPath, false);
                }
                Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(existingAssetPath);
                if (existing != null)
                {
                    return new EagleImportResult
                    {
                        texture = existing,
                        assetPath = existingAssetPath,
                        wasAlreadyImported = true,
                        sourceSha256 = sourceHash
                    };
                }
            }

            if (sourcePath == null)
            {
                sourcePath = await ResolveOriginalFilePathAsync(
                    item, libraryPath, extension, cancellationToken).ConfigureAwait(true);
                sourceHash = ComputeFileSha256(sourcePath);
            }
            cancellationToken.ThrowIfCancellationRequested();

            string assetPath = normalizedFolder + "/" +
                               BuildFileName(item, extension);
            string fullPath = ToFullPath(assetPath);
            if (!File.Exists(fullPath))
            {
                try
                {
                    string destinationDirectory = Path.GetDirectoryName(fullPath);
                    if (!Directory.Exists(destinationDirectory))
                        Directory.CreateDirectory(destinationDirectory);
                    File.Copy(sourcePath, fullPath, false);
                }
                catch (Exception exception) when (
                    exception is IOException || exception is UnauthorizedAccessException)
                {
                    throw new TextureImportException(
                        "复制 EAGLE 原图到 Unity 项目失败：" + exception.Message,
                        exception, assetPath, File.Exists(fullPath));
                }
            }

            try
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
            catch (OperationCanceledException exception)
            {
                throw new TextureImportException(
                    "原图已复制，但导入在 Unity 开始处理前被中断。",
                    exception, assetPath, true);
            }

            try
            {
                AssetDatabase.ImportAsset(
                    assetPath,
                    ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
                if (texture == null)
                {
                    throw new TextureImportException(
                        "文件已复制到 “" + assetPath +
                        "”，但 Unity 没有将它导入为 Texture2D（格式 ." + extension + "）。",
                        assetPath, true);
                }
                return new EagleImportResult
                {
                    texture = texture,
                    assetPath = assetPath,
                    wasAlreadyImported = false,
                    sourceSha256 = sourceHash
                };
            }
            catch (TextureImportException)
            {
                throw;
            }
            catch (Exception exception)
            {
                throw new TextureImportException(
                    "Unity 导入 “" + assetPath + "” 失败：" + exception.Message,
                    exception, assetPath, true);
            }
        }

        internal async Task<string> ResolveOriginalFilePathAsync(
            EagleItem item, string libraryPath, string extension, CancellationToken cancellationToken)
        {
            string fromDisk = EagleTextureFiles.FindOriginalPath(libraryPath, item);
            if (!string.IsNullOrEmpty(fromDisk))
                return fromDisk;

            cancellationToken.ThrowIfCancellationRequested();
            string fromApi;
            try
            {
                fromApi = await _gateway.GetItemFilePathAsync(item.id, cancellationToken).ConfigureAwait(true);
            }
            catch (EagleApiException exception)
            {
                throw new TextureImportException(
                    "找不到原图，EAGLE 路径查询也失败：" + exception.Message,
                    exception, null, false);
            }

            if (!string.IsNullOrEmpty(fromApi) && IsVerifiedOriginalFromApi(libraryPath, item, extension, fromApi))
                return Path.GetFullPath(fromApi);

            throw new TextureImportException(
                "找不到 EAGLE 素材 “" + item.name +
                "” 的可信原图文件。它可能尚未下载到本地，或文件正被 Eagle 占用；不会使用缩略图代替原图。",
                null, false);
        }

        private static bool IsVerifiedOriginalFromApi(
            string libraryPath, EagleItem item, string extension, string candidate)
        {
            try
            {
                string infoDir = EagleTextureFiles.GetInfoDirectory(libraryPath, item.id);
                if (string.IsNullOrEmpty(infoDir) || !Directory.Exists(infoDir))
                    return false;
                string normalizedInfo = Path.GetFullPath(infoDir)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                    Path.DirectorySeparatorChar;
                string normalizedCandidate = Path.GetFullPath(candidate);
                if (!normalizedCandidate.StartsWith(normalizedInfo, StringComparison.OrdinalIgnoreCase))
                    return false;
                return EagleTextureFiles.IsOriginalFile(normalizedCandidate, extension);
            }
            catch (Exception)
            {
                return false;
            }
        }

        internal static string ComputeFileSha256(string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath) || !File.Exists(fullPath))
                throw new TextureImportException("无法校验原图：文件不存在。", null, false);
            try
            {
                using (FileStream stream = File.Open(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (SHA256 sha = SHA256.Create())
                {
                    return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", string.Empty).ToLowerInvariant();
                }
            }
            catch (Exception exception) when (
                exception is IOException || exception is UnauthorizedAccessException)
            {
                throw new TextureImportException(
                    "无法读取并校验源文件或导入资产：" + exception.Message, null, false);
            }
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
            char[] chars = value.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                char ch = chars[i];
                if (char.IsControl(ch) || Array.IndexOf(invalid, ch) >= 0)
                    chars[i] = '_';
            }
            return new string(chars).Trim().TrimEnd('.', ' ');
        }

        private string FindExistingAsset(string importFolder, string safeItemId)
        {
            string fullFolder = ToFullPath(importFolder);
            if (!Directory.Exists(fullFolder) || string.IsNullOrEmpty(safeItemId))
                return null;
            string suffix = "__" + safeItemId;
            try
            {
                foreach (string path in Directory.EnumerateFiles(fullFolder))
                {
                    if (string.Equals(Path.GetExtension(path), ".meta", StringComparison.OrdinalIgnoreCase))
                        continue;
                    string fileName = Path.GetFileNameWithoutExtension(path);
                    if (!fileName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                        continue;
                    string extension = TextureImportRules.NormalizeExtension(Path.GetExtension(path));
                    string candidate = importFolder + "/" + Path.GetFileName(path);
                    if (TextureImportRules.IsImportableExtension(extension))
                        return candidate;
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

        internal string FindExistingAssetPathReadOnly(string importFolder, string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
                return string.Empty;
            try
            {
                return FindExistingAsset(
                    PickerPathRules.NormalizeImportFolder(importFolder),
                    SanitizeFileName(itemId)) ?? string.Empty;
            }
            catch { return string.Empty; }
        }

        /// <summary>
        /// Read-only reconciliation helper: finds an ID-named asset already in the
        /// import folder without modifying, importing or selecting it.
        /// </summary>
        public static string FindExistingAssetPath(
            string projectRoot, string importFolder, string itemId)
        {
            if (string.IsNullOrEmpty(projectRoot) || string.IsNullOrEmpty(itemId))
                return string.Empty;
            string normalizedFolder;
            try
            {
                normalizedFolder = PickerPathRules.NormalizeImportFolder(importFolder);
            }
            catch (ArgumentException)
            {
                return string.Empty;
            }
            string fullFolder = Path.GetFullPath(Path.Combine(
                projectRoot, normalizedFolder.Replace('/', Path.DirectorySeparatorChar)));
            if (!Directory.Exists(fullFolder))
                return string.Empty;
            string suffix = "__" + SanitizeFileName(itemId);
            try
            {
                foreach (string path in Directory.EnumerateFiles(fullFolder))
                {
                    if (string.Equals(Path.GetExtension(path), ".meta", StringComparison.OrdinalIgnoreCase))
                        continue;
                    string fileName = Path.GetFileNameWithoutExtension(path);
                    if (!fileName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (!TextureImportRules.IsImportableExtension(Path.GetExtension(path)))
                        continue;
                    return normalizedFolder + "/" + Path.GetFileName(path);
                }
            }
            catch (IOException)
            {
                return string.Empty;
            }
            catch (UnauthorizedAccessException)
            {
                return string.Empty;
            }
            return string.Empty;
        }

        private static void EnsureAssetFolder(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder))
                return;
            string[] parts = assetFolder.Split('/');
            if (parts.Length < 2 || !string.Equals(parts[0], "Assets", StringComparison.Ordinal))
                throw new TextureImportException("导入目录必须是 Assets/ 下的子目录：" + assetFolder, null, false);
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    string guid = AssetDatabase.CreateFolder(current, parts[i]);
                    if (string.IsNullOrEmpty(guid))
                        throw new TextureImportException("无法创建 Unity 导入目录：" + next, null, false);
                }
                current = next;
            }
            if (!AssetDatabase.IsValidFolder(assetFolder))
                throw new TextureImportException("无法创建 Unity 导入目录：" + assetFolder, null, false);
        }

        private string ToFullPath(string assetPath)
        {
            return Path.GetFullPath(Path.Combine(
                _projectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar)));
        }
    }
}
