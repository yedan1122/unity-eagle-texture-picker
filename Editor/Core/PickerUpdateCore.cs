using System;
using System.Collections.Generic;
using System.Globalization;

namespace Yedan.EagleTexturePicker
{
    /// <summary>
    /// Small SemVer reader for comparing the installed package version with a
    /// GitHub release tag. Build metadata is ignored for precedence; a
    /// prerelease is represented but never offered as an update.
    /// </summary>
    internal struct PickerSemanticVersion : IComparable<PickerSemanticVersion>
    {
        public int major;
        public int minor;
        public int patch;
        public string prerelease;

        public bool IsPrerelease
        {
            get { return !string.IsNullOrEmpty(prerelease); }
        }

        public static bool TryParse(string raw, out PickerSemanticVersion version)
        {
            version = default(PickerSemanticVersion);
            if (string.IsNullOrWhiteSpace(raw))
                return false;
            string text = raw.Trim();
            if (text[0] == 'v' || text[0] == 'V')
                text = text.Substring(1);
            int plus = text.IndexOf('+');
            if (plus >= 0)
                text = text.Substring(0, plus);
            string pre = string.Empty;
            int dash = text.IndexOf('-');
            if (dash >= 0)
            {
                pre = text.Substring(dash + 1);
                text = text.Substring(0, dash);
                if (pre.Length == 0)
                    return false;
            }

            string[] parts = text.Split('.');
            if (parts.Length != 3)
                return false;
            int[] numbers = new int[3];
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];
                if (part.Length == 0 || (part.Length > 1 && part[0] == '0'))
                    return false;
                for (int c = 0; c < part.Length; c++)
                    if (part[c] < '0' || part[c] > '9')
                        return false;
                if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]))
                    return false;
            }
            if (pre.Length > 0)
            {
                string[] ids = pre.Split('.');
                for (int i = 0; i < ids.Length; i++)
                {
                    if (ids[i].Length == 0)
                        return false;
                    for (int c = 0; c < ids[i].Length; c++)
                    {
                        char ch = ids[i][c];
                        if (!((ch >= '0' && ch <= '9') || (ch >= 'A' && ch <= 'Z') ||
                              (ch >= 'a' && ch <= 'z') || ch == '-'))
                            return false;
                    }
                }
            }
            version = new PickerSemanticVersion
            {
                major = numbers[0],
                minor = numbers[1],
                patch = numbers[2],
                prerelease = pre
            };
            return true;
        }

        public int CompareTo(PickerSemanticVersion other)
        {
            int c = major.CompareTo(other.major);
            if (c != 0) return c;
            c = minor.CompareTo(other.minor);
            if (c != 0) return c;
            c = patch.CompareTo(other.patch);
            if (c != 0) return c;
            if (!IsPrerelease && !other.IsPrerelease) return 0;
            if (!IsPrerelease) return 1;
            if (!other.IsPrerelease) return -1;
            string[] left = prerelease.Split('.');
            string[] right = other.prerelease.Split('.');
            int count = Math.Min(left.Length, right.Length);
            for (int i = 0; i < count; i++)
            {
                long a, b;
                bool aNumeric = long.TryParse(left[i], NumberStyles.None,
                    CultureInfo.InvariantCulture, out a);
                bool bNumeric = long.TryParse(right[i], NumberStyles.None,
                    CultureInfo.InvariantCulture, out b);
                if (aNumeric && bNumeric)
                    c = a.CompareTo(b);
                else if (aNumeric)
                    c = -1;
                else if (bNumeric)
                    c = 1;
                else
                    c = string.CompareOrdinal(left[i], right[i]);
                if (c != 0) return c;
            }
            return left.Length.CompareTo(right.Length);
        }

        public override string ToString()
        {
            string text = major.ToString(CultureInfo.InvariantCulture) + "." +
                minor.ToString(CultureInfo.InvariantCulture) + "." +
                patch.ToString(CultureInfo.InvariantCulture);
            return IsPrerelease ? text + "-" + prerelease : text;
        }
    }

    internal sealed class PickerReleaseInfo
    {
        public string tagName = string.Empty;
        public string version = string.Empty;
        public string title = string.Empty;
        public string notes = string.Empty;
        public string htmlUrl = string.Empty;
        public string publishedAt = string.Empty;
        public string packageDownloadUrl = string.Empty;
        public string checksumDownloadUrl = string.Empty;
        public string packageDigest = string.Empty;
        public string checksumDigest = string.Empty;
        public long packageSize;
        public bool draft;
        public bool prerelease;
    }

    internal enum PickerUpdateState
    {
        NotChecked,
        Checking,
        UpToDate,
        Available,
        Failed
    }

    internal sealed class PickerUpdateCheckResult
    {
        public PickerUpdateState state = PickerUpdateState.NotChecked;
        public string currentVersion = string.Empty;
        public PickerReleaseInfo latest;
        public string message = string.Empty;
        public string errorCode = string.Empty;
        public DateTime checkedUtc = DateTime.MinValue;

        public bool IsSuccess
        {
            get { return state == PickerUpdateState.UpToDate || state == PickerUpdateState.Available; }
        }

        internal static PickerUpdateCheckResult Failed(
            string message, string errorCode, DateTime checkedUtc)
        {
            return new PickerUpdateCheckResult
            {
                state = PickerUpdateState.Failed,
                message = message ?? "暂时无法检查更新，请稍后重试。",
                errorCode = errorCode ?? "unknown",
                checkedUtc = checkedUtc
            };
        }
    }

    /// <summary>
    /// Pure GitHub Releases parser/evaluator. Only published stable releases
    /// with the expected package and a checksum source are eligible. No web
    /// request happens here, which makes the release filtering behaviour
    /// directly testable without GitHub or Unity.
    /// </summary>
    internal static class PickerUpdateEvaluator
    {
        public const string CurrentUnknown = "无法识别当前版本，暂时不能检查更新。";
        public const string UpToDateMessage = "当前已是最新版本";
        public const string AvailableMessage = "发现新版本";

        internal static PickerUpdateCheckResult Evaluate(
            string currentVersion, string releasesJson, DateTime checkedUtc)
        {
            PickerSemanticVersion current;
            if (!PickerSemanticVersion.TryParse(currentVersion, out current))
                return PickerUpdateCheckResult.Failed(CurrentUnknown, "current-version", checkedUtc);

            List<PickerReleaseInfo> releases;
            try
            {
                releases = ParseReleases(releasesJson);
            }
            catch (Exception)
            {
                return PickerUpdateCheckResult.Failed(
                    "暂时无法检查更新，请稍后重试。", "invalid-response", checkedUtc);
            }

            PickerReleaseInfo highest = null;
            PickerSemanticVersion highestVersion = default(PickerSemanticVersion);
            for (int i = 0; i < releases.Count; i++)
            {
                PickerReleaseInfo release = releases[i];
                if (release == null || release.draft || release.prerelease)
                    continue;
                PickerSemanticVersion candidate;
                if (!PickerSemanticVersion.TryParse(release.tagName, out candidate) || candidate.IsPrerelease)
                    continue;
                if (string.IsNullOrEmpty(release.packageDownloadUrl) ||
                    (string.IsNullOrEmpty(release.checksumDownloadUrl) &&
                     string.IsNullOrEmpty(release.packageDigest)))
                    continue;
                release.version = candidate.ToString();
                if (highest == null || candidate.CompareTo(highestVersion) > 0)
                {
                    highest = release;
                    highestVersion = candidate;
                }
            }

            var result = new PickerUpdateCheckResult
            {
                currentVersion = current.ToString(),
                latest = highest,
                checkedUtc = checkedUtc
            };
            if (highest != null && highestVersion.CompareTo(current) > 0)
            {
                result.state = PickerUpdateState.Available;
                result.message = AvailableMessage + " v" + highestVersion;
            }
            else
            {
                result.state = PickerUpdateState.UpToDate;
                result.message = UpToDateMessage + " v" + current;
            }
            return result;
        }

        internal static List<PickerReleaseInfo> ParseReleases(string json)
        {
            object parsed = MiniJson.Parse(json);
            var array = parsed as List<object>;
            if (array == null)
                throw new FormatException("GitHub Releases response is not an array.");
            var releases = new List<PickerReleaseInfo>();
            for (int i = 0; i < array.Count; i++)
            {
                var item = array[i] as Dictionary<string, object>;
                if (item == null)
                    continue;
                var release = new PickerReleaseInfo
                {
                    tagName = GetString(item, "tag_name"),
                    title = GetString(item, "name"),
                    notes = GetString(item, "body"),
                    htmlUrl = SafeReleaseUrl(GetString(item, "html_url")),
                    publishedAt = GetString(item, "published_at"),
                    draft = GetBool(item, "draft"),
                    prerelease = GetBool(item, "prerelease")
                };
                PickerSemanticVersion ignored;
                if (!PickerSemanticVersion.TryParse(release.tagName, out ignored))
                {
                    releases.Add(release);
                    continue;
                }
                string expectedPackage = "EagleTextureBridge-" + ignored + ".tgz";
                List<object> assets = GetArray(item, "assets");
                if (assets != null)
                {
                    for (int a = 0; a < assets.Count; a++)
                    {
                        var asset = assets[a] as Dictionary<string, object>;
                        if (asset == null)
                            continue;
                        string name = GetString(asset, "name");
                        string url = SafeReleaseUrl(GetString(asset, "browser_download_url"));
                        string digest = GetString(asset, "digest");
                        long size = GetLong(asset, "size");
                        if (name == expectedPackage)
                        {
                            release.packageDownloadUrl = url;
                            release.packageDigest = digest;
                            release.packageSize = size;
                        }
                        else if (name == "SHA256SUMS.txt")
                        {
                            release.checksumDownloadUrl = url;
                            release.checksumDigest = digest;
                        }
                    }
                }
                release.version = ignored.ToString();
                releases.Add(release);
            }
            return releases;
        }

        private static string SafeReleaseUrl(string url)
        {
            const string prefix =
                "https://github.com/yedan1122/unity-eagle-texture-picker/releases/";
            return !string.IsNullOrEmpty(url) &&
                   url.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                ? url : string.Empty;
        }

        private static string GetString(Dictionary<string, object> objectValue, string key)
        {
            object value;
            if (objectValue == null || !objectValue.TryGetValue(key, out value))
                return string.Empty;
            return value as string ?? string.Empty;
        }

        private static bool GetBool(Dictionary<string, object> objectValue, string key)
        {
            object value;
            if (objectValue == null || !objectValue.TryGetValue(key, out value))
                return false;
            if (value is bool)
                return (bool)value;
            return false;
        }

        private static long GetLong(Dictionary<string, object> objectValue, string key)
        {
            object value;
            if (objectValue == null || !objectValue.TryGetValue(key, out value) || value == null)
                return 0L;
            try
            {
                if (value is long) return (long)value;
                if (value is double) return Convert.ToInt64((double)value, CultureInfo.InvariantCulture);
                if (value is int) return (int)value;
                return Convert.ToInt64(value, CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return 0L;
            }
        }

        private static List<object> GetArray(Dictionary<string, object> objectValue, string key)
        {
            object value;
            if (objectValue == null || !objectValue.TryGetValue(key, out value))
                return null;
            return value as List<object>;
        }
    }
}
