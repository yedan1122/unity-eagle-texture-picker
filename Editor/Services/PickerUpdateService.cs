using System;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    /// <summary>
    /// Anonymous reader for the public GitHub Releases list. It never embeds
    /// or asks for a GitHub token and never changes a package. Network and
    /// response failures are returned as a failed check result; they are not
    /// confused with "up to date".
    /// </summary>
    internal sealed class PickerUpdateService
    {
        public const string RepositorySlug = "yedan1122/unity-eagle-texture-picker";
        public const string ReleasesApiUrl =
            "https://api.github.com/repos/yedan1122/unity-eagle-texture-picker/releases?per_page=20";

        private static readonly HttpClient SharedClient = CreateHttpClient();
        private readonly HttpClient _client;
        private readonly string _apiUrl;
        private readonly Func<DateTime> _utcNow;

        public PickerUpdateService()
            : this(SharedClient, ReleasesApiUrl, () => DateTime.UtcNow)
        {
        }

        internal PickerUpdateService(HttpClient client, string apiUrl, Func<DateTime> utcNow)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _apiUrl = apiUrl ?? throw new ArgumentNullException(nameof(apiUrl));
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
        }

        public async Task<PickerUpdateCheckResult> CheckAsync(
            string currentVersion, CancellationToken cancellationToken = default(CancellationToken))
        {
            try
            {
                using (var request = new HttpRequestMessage(HttpMethod.Get, _apiUrl))
                {
                    request.Headers.TryAddWithoutValidation(
                        "User-Agent", "EagleTextureBridge/" + SafeVersionToken(currentVersion));
                    request.Headers.TryAddWithoutValidation("Accept", "application/vnd.github+json");
                    request.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");
                    using (HttpResponseMessage response = await _client.SendAsync(
                               request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                               .ConfigureAwait(true))
                    {
                        if (!response.IsSuccessStatusCode)
                        {
                            string code = "http-" + ((int)response.StatusCode).ToString(
                                CultureInfo.InvariantCulture);
                            return Failure(currentVersion,
                                "暂时无法检查更新，请稍后重试。", code, _utcNow());
                        }
                        string json = await response.Content.ReadAsStringAsync().ConfigureAwait(true);
                        PickerUpdateCheckResult evaluated =
                            PickerUpdateEvaluator.Evaluate(currentVersion, json, _utcNow());
                        if (string.IsNullOrEmpty(evaluated.currentVersion))
                            evaluated.currentVersion = currentVersion ?? string.Empty;
                        return evaluated;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                return Failure(currentVersion,
                    "暂时无法检查更新，请稍后重试。", "timeout", _utcNow());
            }
            catch (Exception)
            {
                return Failure(currentVersion,
                    "暂时无法检查更新，请稍后重试。", "network", _utcNow());
            }
        }

        private static PickerUpdateCheckResult Failure(
            string currentVersion, string message, string code, DateTime checkedUtc)
        {
            PickerUpdateCheckResult result =
                PickerUpdateCheckResult.Failed(message, code, checkedUtc);
            result.currentVersion = currentVersion ?? string.Empty;
            return result;
        }

        private static string SafeVersionToken(string version)
        {
            if (string.IsNullOrWhiteSpace(version))
                return "unknown";
            for (int i = 0; i < version.Length; i++)
            {
                char c = version[i];
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'z') ||
                      (c >= 'A' && c <= 'Z') || c == '.' || c == '-'))
                    return "unknown";
            }
            return version;
        }

        private static HttpClient CreateHttpClient()
        {
            var handler = new HttpClientHandler { UseCookies = false };
            // Unity's Mono HttpClient does not consistently honour the
            // standard proxy environment variables that many developer
            // machines use for GitHub access. Respect an explicit HTTP(S)
            // proxy only when one is configured; otherwise keep the normal
            // system proxy behaviour.
            foreach (string name in new[]
                     {
                         "HTTPS_PROXY", "https_proxy", "ALL_PROXY", "all_proxy",
                         "HTTP_PROXY", "http_proxy"
                     })
            {
                string value = Environment.GetEnvironmentVariable(name);
                Uri proxyUri;
                if (string.IsNullOrWhiteSpace(value) ||
                    !Uri.TryCreate(value.Trim(), UriKind.Absolute, out proxyUri) ||
                    (proxyUri.Scheme != Uri.UriSchemeHttp && proxyUri.Scheme != Uri.UriSchemeHttps))
                    continue;
                handler.UseProxy = true;
                handler.Proxy = new WebProxy(proxyUri);
                break;
            }
            return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(15) };
        }
    }

    [Serializable]
    internal sealed class PickerUpdateCacheData
    {
        public string checkedUtcTicks = string.Empty;
        public int state = (int)PickerUpdateState.NotChecked;
        public string currentVersion = string.Empty;
        public string message = string.Empty;
        public string errorCode = string.Empty;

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
    }

    /// <summary>
    /// Stores only the last check result so reopening the window within 24h
    /// does not repeatedly call the anonymous GitHub API. Nothing here is
    /// uploaded, and the cache contains no project or library paths.
    /// </summary>
    internal static class PickerUpdateCache
    {
        internal const string PreferencesKey = "EagleTextureBridge.UpdateCache.v1";
        internal static readonly TimeSpan Freshness = TimeSpan.FromHours(24);

        public static PickerUpdateCheckResult Read(string currentVersion)
        {
            try
            {
                string json = EditorPrefs.GetString(PreferencesKey, string.Empty);
                if (string.IsNullOrEmpty(json))
                    return null;
                PickerUpdateCacheData stored = JsonUtility.FromJson<PickerUpdateCacheData>(json);
                if (stored == null || string.IsNullOrEmpty(stored.currentVersion) ||
                    !string.Equals(stored.currentVersion, currentVersion, StringComparison.Ordinal))
                    return null;
                if (stored.state != (int)PickerUpdateState.UpToDate &&
                    stored.state != (int)PickerUpdateState.Available &&
                    stored.state != (int)PickerUpdateState.Failed)
                    return null;
                long ticks;
                if (!long.TryParse(stored.checkedUtcTicks, NumberStyles.None,
                        CultureInfo.InvariantCulture, out ticks))
                    return null;
                DateTime checkedUtc;
                try
                {
                    checkedUtc = new DateTime(ticks, DateTimeKind.Utc);
                }
                catch (ArgumentOutOfRangeException)
                {
                    return null;
                }
                var result = new PickerUpdateCheckResult
                {
                    state = (PickerUpdateState)stored.state,
                    currentVersion = stored.currentVersion,
                    message = stored.message ?? string.Empty,
                    errorCode = stored.errorCode ?? string.Empty,
                    checkedUtc = checkedUtc
                };
                if (!string.IsNullOrEmpty(stored.version))
                {
                    result.latest = new PickerReleaseInfo
                    {
                        tagName = stored.tagName ?? string.Empty,
                        version = stored.version,
                        title = stored.title ?? string.Empty,
                        notes = stored.notes ?? string.Empty,
                        htmlUrl = stored.htmlUrl ?? string.Empty,
                        publishedAt = stored.publishedAt ?? string.Empty,
                        packageDownloadUrl = stored.packageDownloadUrl ?? string.Empty,
                        checksumDownloadUrl = stored.checksumDownloadUrl ?? string.Empty,
                        packageDigest = stored.packageDigest ?? string.Empty,
                        checksumDigest = stored.checksumDigest ?? string.Empty,
                        packageSize = stored.packageSize
                    };
                }
                return result;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static void Store(PickerUpdateCheckResult result)
        {
            if (result == null || (result.state != PickerUpdateState.UpToDate &&
                                   result.state != PickerUpdateState.Available &&
                                   result.state != PickerUpdateState.Failed))
                return;
            try
            {
                PickerReleaseInfo latest = result.latest ?? new PickerReleaseInfo();
                var data = new PickerUpdateCacheData
                {
                    checkedUtcTicks = (result.checkedUtc == DateTime.MinValue
                        ? DateTime.MinValue
                        : result.checkedUtc.ToUniversalTime()).Ticks.ToString(CultureInfo.InvariantCulture),
                    state = (int)result.state,
                    currentVersion = result.currentVersion ?? string.Empty,
                    message = result.message ?? string.Empty,
                    errorCode = result.errorCode ?? string.Empty,
                    tagName = latest.tagName ?? string.Empty,
                    version = latest.version ?? string.Empty,
                    title = latest.title ?? string.Empty,
                    notes = latest.notes ?? string.Empty,
                    htmlUrl = latest.htmlUrl ?? string.Empty,
                    publishedAt = latest.publishedAt ?? string.Empty,
                    packageDownloadUrl = latest.packageDownloadUrl ?? string.Empty,
                    checksumDownloadUrl = latest.checksumDownloadUrl ?? string.Empty,
                    packageDigest = latest.packageDigest ?? string.Empty,
                    checksumDigest = latest.checksumDigest ?? string.Empty,
                    packageSize = latest.packageSize
                };
                EditorPrefs.SetString(PreferencesKey, JsonUtility.ToJson(data));
            }
            catch (Exception)
            {
                // A preferences write failure must never make an update check
                // look like a package or project failure.
            }
        }

        public static bool IsFresh(PickerUpdateCheckResult result, DateTime nowUtc)
        {
            if (result == null || result.checkedUtc == DateTime.MinValue)
                return false;
            TimeSpan age = nowUtc.ToUniversalTime() - result.checkedUtc.ToUniversalTime();
            return age >= TimeSpan.Zero && age < Freshness;
        }
    }
}
