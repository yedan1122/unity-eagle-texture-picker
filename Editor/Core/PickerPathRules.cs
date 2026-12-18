using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Yedan.EagleTexturePicker
{
    internal static class PickerPathRules
    {
        public const string DefaultImportFolder = "Assets/EagleImports";

        public static string NormalizeImportFolder(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder))
                return DefaultImportFolder;

            string normalized = folder.Trim().Replace('\\', '/').TrimEnd('/');
            if (!normalized.StartsWith("Assets/", StringComparison.Ordinal) ||
                normalized.IndexOf("..", StringComparison.Ordinal) >= 0 ||
                normalized.IndexOf("//", StringComparison.Ordinal) >= 0)
            {
                throw new ArgumentException("导入目录必须是 Assets/ 下的子目录。", nameof(folder));
            }

            return normalized;
        }

        public static string TryNormalizeImportFolder(string folder, string fallback)
        {
            try
            {
                return NormalizeImportFolder(folder);
            }
            catch (ArgumentException)
            {
                return fallback;
            }
        }

        public static string NormalizeFullPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return string.Empty;
            try
            {
                return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            catch (Exception)
            {
                return path.Trim().Replace('\\', '/').TrimEnd('/');
            }
        }

        public static string ComputeSha256Hex(string value)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(value ?? string.Empty));
                var builder = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    builder.Append(hash[i].ToString("x2"));
                return builder.ToString();
            }
        }

        public static string ComputeProjectKey(string dataPath)
        {
            string normalized = NormalizeFullPath(dataPath ?? string.Empty);
            return "project:" + ComputeSha256Hex(normalized);
        }

        public static string ShortHash(string key)
        {
            return ComputeSha256Hex(key ?? string.Empty).Substring(0, 16);
        }
    }
}
