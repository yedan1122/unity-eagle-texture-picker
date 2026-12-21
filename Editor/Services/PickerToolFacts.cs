using System;
using System.Globalization;
using System.Text;
using UnityEditor.PackageManager;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    internal sealed class PickerInstalledToolInfo
    {
        public string version = "未知";
        public string sourceCode = "Unknown";
        public string sourceLabel = "未识别";
    }

    internal static class PickerToolLinks
    {
        public const string RepositoryUrl =
            "https://github.com/yedan1122/unity-eagle-texture-picker";
        public const string ReleasesUrl = RepositoryUrl + "/releases";
        public const string IssuesUrl = RepositoryUrl + "/issues";
        public const string ReadmeUrl = RepositoryUrl + "/blob/main/README.md";
        public const string InstallGuideUrl =
            RepositoryUrl + "/blob/main/Documentation~/installation-and-migration.md";
        public const string ChangelogUrl = RepositoryUrl + "/blob/main/CHANGELOG.md";
        public const string ThirdPartyNoticesUrl =
            RepositoryUrl + "/blob/main/Third%20Party%20Notices.md";

        // Set this to the author's real support page (for example Afdian)
        // when it exists. An empty value deliberately hides the support
        // button instead of sending users to a made-up or unrelated page.
        public const string SupportUrl = "";

        public static bool HasSupportPage
        {
            get { return !string.IsNullOrWhiteSpace(SupportUrl); }
        }
    }

    internal static class PickerToolFacts
    {
        public const string PackageName = "com.yedan.eagle-texture-picker";
        public const string FallbackVersion = "0.6.1";

        /// <summary>
        /// Reads the installed UPM package metadata. If the plugin is copied
        /// manually under Assets it is not a registered package, so that case
        /// is shown as unidentified rather than claiming it can self-update.
        /// </summary>
        public static PickerInstalledToolInfo ReadInstalled()
        {
            var info = new PickerInstalledToolInfo();
            try
            {
                PackageInfo[] packages = PackageInfo.GetAllRegisteredPackages();
                for (int i = 0; i < packages.Length; i++)
                {
                    PackageInfo package = packages[i];
                    if (package == null || !string.Equals(package.name, PackageName, StringComparison.Ordinal))
                        continue;
                    info.version = string.IsNullOrEmpty(package.version) ? FallbackVersion : package.version;
                    info.sourceCode = package.source.ToString();
                    info.sourceLabel = SourceLabelFor(info.sourceCode);
                    return info;
                }
            }
            catch (Exception)
            {
                // Package Manager may not be ready in a partially loaded test
                // host. Fall back to the known package version for display.
            }
            info.version = FallbackVersion;
            info.sourceCode = "AssetsOrUnknown";
            info.sourceLabel = "未识别（可能为 Assets 目录安装）";
            return info;
        }

        internal static string SourceLabelFor(string sourceCode)
        {
            switch (sourceCode ?? string.Empty)
            {
                case "LocalTarball": return "UPM 本地压缩包";
                case "Local": return "UPM 本地文件夹";
                case "Embedded": return "项目内嵌包";
                case "Git": return "Git 仓库";
                case "Registry": return "UPM 包注册表";
                case "BuiltIn": return "Unity 内置包";
                case "AssetsOrUnknown": return "未识别（可能为 Assets 目录安装）";
                default: return "未识别";
            }
        }
    }

    /// <summary>
    /// Diagnostic text for bug reports. It deliberately accepts only safe
    /// scalar tool facts and never accepts project paths, library names,
    /// material names, usernames, tokens, or any other user data.
    /// </summary>
    internal static class PickerDiagnosticReport
    {
        public static string Build(
            PickerInstalledToolInfo info,
            PickerUpdateCheckResult update,
            string unityVersion,
            string operatingSystem)
        {
            info = info ?? new PickerInstalledToolInfo();
            update = update ?? new PickerUpdateCheckResult();
            var text = new StringBuilder();
            text.AppendLine("Eagle Texture Bridge 诊断信息");
            text.Append("版本：v").AppendLine(info.version ?? "未知");
            text.Append("Unity：").AppendLine(string.IsNullOrEmpty(unityVersion) ? "未知" : unityVersion);
            text.Append("系统：").AppendLine(string.IsNullOrEmpty(operatingSystem) ? "未知" : operatingSystem);
            text.Append("安装来源：").AppendLine(info.sourceLabel ?? "未识别");
            text.Append("更新状态：").AppendLine(StateDescription(update));
            text.Append("最近错误代码：").AppendLine(
                string.IsNullOrEmpty(update.errorCode) ? "无" : update.errorCode);
            text.Append("最近检查：").AppendLine(
                update.checkedUtc == DateTime.MinValue
                    ? "尚未检查"
                    : update.checkedUtc.ToUniversalTime().ToString(
                        "yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture));
            return text.ToString().TrimEnd();
        }

        internal static string StateDescription(PickerUpdateCheckResult update)
        {
            if (update == null)
                return "尚未检查";
            switch (update.state)
            {
                case PickerUpdateState.Checking: return "正在检查更新…";
                case PickerUpdateState.UpToDate: return "已是最新版本";
                case PickerUpdateState.Available: return "有可用更新";
                case PickerUpdateState.Failed: return "暂时无法检查更新";
                default: return "尚未检查";
            }
        }
    }
}
