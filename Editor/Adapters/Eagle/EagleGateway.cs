using System;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Yedan.EagleTexturePicker
{
    internal enum EagleApiErrorKind
    {
        Protocol,
        Unreachable,
        Timeout,
        Unexpected
    }

    internal sealed class EagleApiException : Exception
    {
        public EagleApiException(string message, EagleApiErrorKind kind = EagleApiErrorKind.Protocol)
            : base(message)
        {
            Kind = kind;
        }

        public EagleApiException(string message, Exception innerException, EagleApiErrorKind kind = EagleApiErrorKind.Protocol)
            : base(message, innerException)
        {
            Kind = kind;
        }

        public EagleApiErrorKind Kind { get; private set; }
    }

    internal sealed class EagleItemPage
    {
        public EagleItem[] items;
        public int offset;
        public int limit;
    }

    /// <summary>
    /// Replaceable boundary around EAGLE's local V1 API. The gateway performs no
    /// caching, paging policy, tag conflict checks or library-change recovery;
    /// those decisions belong to the services above it.
    /// </summary>
    internal interface IEagleGateway
    {
        Task<EagleLibraryData> GetLibraryAsync(CancellationToken cancellationToken);
        Task<EagleItemPage> GetItemsPageAsync(int limit, int offset, CancellationToken cancellationToken);
        Task<string> GetItemFilePathAsync(string itemId, CancellationToken cancellationToken);
        Task<EagleItem> GetItemAsync(string itemId, CancellationToken cancellationToken);
        Task<EagleItem> UpdateItemTagsAsync(string itemId, string[] tags, CancellationToken cancellationToken);
    }

    internal sealed class EagleGateway : IEagleGateway
    {
        public const string DefaultEndpoint = "http://127.0.0.1:41595";
        public const string LegacyEndpointPrefKey = "EagleTexturePicker.Endpoint";
        public const int MaximumPageLimit = 100000;

        private static readonly HttpClient s_Http = CreateHttpClient();
        private readonly string _endpoint;

        public EagleGateway(string endpoint)
        {
            _endpoint = NormalizeEndpoint(endpoint);
        }

        public static string NormalizeEndpoint(string endpoint)
        {
            string value = string.IsNullOrWhiteSpace(endpoint) ? DefaultEndpoint : endpoint.Trim();
            return value.TrimEnd('/');
        }

        public string Endpoint
        {
            get { return _endpoint; }
        }

        public async Task<EagleLibraryData> GetLibraryAsync(CancellationToken cancellationToken)
        {
            const string action = "读取 EAGLE 素材库信息";
            string body = await GetStringAsync("/api/library/info", action, cancellationToken).ConfigureAwait(false);
            EagleLibraryResponse response = ParseBody(
                body, EagleJson.ParseLibraryResponse, action);
            EnsureSuccess(response.status, response.message, action);
            if (response.data == null || response.data.library == null ||
                string.IsNullOrEmpty(response.data.library.path))
            {
                throw new EagleApiException("EAGLE 没有返回当前素材库路径。请确认 Eagle 已打开一个素材库。");
            }
            // Eagle 4.0 may return a stale/subset folders array from
            // /api/library/info while /api/folder/list already contains every
            // folder created in the app. Use the dedicated endpoint as the
            // authoritative tree; fall back only when it is unavailable.
            try
            {
                string folderBody = await GetStringAsync(
                    "/api/folder/list", "读取 EAGLE 文件夹目录", cancellationToken).ConfigureAwait(false);
                EagleFolderListResponse folderResponse = ParseBody(
                    folderBody, EagleJson.ParseFolderListResponse, "读取 EAGLE 文件夹目录");
                ApplyAuthoritativeFolders(response.data, folderResponse);
            }
            catch (EagleApiException)
            {
                // Compatibility fallback for older Eagle builds without folder/list.
            }
            return response.data;
        }

        internal static void ApplyAuthoritativeFolders(
            EagleLibraryData library, EagleFolderListResponse folderResponse)
        {
            if (library == null || folderResponse == null || folderResponse.data == null ||
                !string.Equals(folderResponse.status, "success", StringComparison.OrdinalIgnoreCase))
                return;
            library.folders = folderResponse.data;
        }

        public async Task<EagleItemPage> GetItemsPageAsync(
            int limit, int offset, CancellationToken cancellationToken)
        {
            if (limit <= 0 || limit > MaximumPageLimit)
                throw new ArgumentOutOfRangeException(nameof(limit));
            if (offset < 0)
                throw new ArgumentOutOfRangeException(nameof(offset));

            const string action = "读取 EAGLE 素材列表";
            string url = "/api/item/list?limit=" + limit + "&offset=" + offset;
            string body = await GetStringAsync(url, action, cancellationToken).ConfigureAwait(false);
            EagleItemListResponse response = ParseBody(
                body, EagleJson.ParseItemListResponse, action);
            EnsureSuccess(response.status, response.message, action);
            return new EagleItemPage
            {
                items = response.data ?? new EagleItem[0],
                limit = limit,
                offset = offset
            };
        }

        public async Task<string> GetItemFilePathAsync(
            string itemId, CancellationToken cancellationToken)
        {
            if (string.IsNullOrEmpty(itemId))
                throw new ArgumentException("没有提供 EAGLE 素材 ID。", nameof(itemId));
            string path = "/api/item/thumbnail?id=" + Uri.EscapeDataString(itemId);
            const string action = "读取 EAGLE 素材文件路径";
            string body = await GetStringAsync(path, action, cancellationToken).ConfigureAwait(false);
            EagleStringResponse response = ParseBody(
                body, EagleJson.ParseStringResponse, action);
            EnsureSuccess(response.status, response.message, action);
            return response.data;
        }

        public async Task<EagleItem> GetItemAsync(
            string itemId, CancellationToken cancellationToken)
        {
            if (string.IsNullOrEmpty(itemId))
                throw new ArgumentException("没有提供 EAGLE 素材 ID。", nameof(itemId));

            const string action = "读取 EAGLE 素材最新信息";
            string path = "/api/item/info?id=" + Uri.EscapeDataString(itemId);
            string body = await GetStringAsync(path, action, cancellationToken).ConfigureAwait(false);
            EagleItemResponse response = ParseBody(
                body, EagleJson.ParseItemResponse, action);
            EnsureSuccess(response.status, response.message, action);
            if (response.data == null ||
                !string.Equals(response.data.id, itemId, StringComparison.Ordinal))
            {
                throw new EagleApiException(action + "失败：EAGLE 未返回该素材。");
            }
            return response.data;
        }

        public async Task<EagleItem> UpdateItemTagsAsync(
            string itemId, string[] tags, CancellationToken cancellationToken)
        {
            if (string.IsNullOrEmpty(itemId))
                throw new ArgumentException("没有提供 EAGLE 素材 ID。", nameof(itemId));

            const string action = "写回 EAGLE 标签";
            string payload = BuildUpdateTagsPayload(itemId, tags);
            string body = await PostJsonAsync(
                "/api/item/update", payload, action, cancellationToken).ConfigureAwait(false);
            EagleItemResponse response = ParseBody(
                body, EagleJson.ParseItemResponse, action);
            EnsureSuccess(response.status, response.message, action);
            return response.data;
        }

        private static HttpClient CreateHttpClient()
        {
            var handler = new HttpClientHandler { UseProxy = false };
            return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(90) };
        }

        internal static string BuildUpdateTagsPayload(string itemId, string[] tags)
        {
            var builder = new StringBuilder();
            builder.Append("{\"id\":\"").Append(EscapeJsonString(itemId)).Append("\",\"tags\":[");
            if (tags != null)
            {
                for (int i = 0; i < tags.Length; i++)
                {
                    if (i > 0)
                        builder.Append(',');
                    builder.Append('"').Append(EscapeJsonString(tags[i] ?? string.Empty)).Append('"');
                }
            }
            builder.Append("]}");
            return builder.ToString();
        }

        internal static string EscapeJsonString(string value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            var builder = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '"': builder.Append("\\\""); break;
                    case '\\': builder.Append("\\\\"); break;
                    case '\b': builder.Append("\\b"); break;
                    case '\f': builder.Append("\\f"); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '\t': builder.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                            builder.Append("\\u").Append(((int)c).ToString("x4"));
                        else
                            builder.Append(c);
                        break;
                }
            }
            return builder.ToString();
        }

        private async Task<string> PostJsonAsync(
            string relativeUrl, string json, string action, CancellationToken cancellationToken)
        {
            string url = _endpoint + relativeUrl;
            try
            {
                using (var content = new StringContent(json, Encoding.UTF8, "application/json"))
                using (HttpResponseMessage response =
                       await s_Http.PostAsync(url, content, cancellationToken).ConfigureAwait(false))
                {
                    string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (!response.IsSuccessStatusCode)
                    {
                        throw new EagleApiException(
                            action + "失败：HTTP " + (int)response.StatusCode + "。");
                    }
                    if (string.IsNullOrEmpty(body))
                        throw new EagleApiException(action + "失败：EAGLE 返回了空响应。");
                    return body;
                }
            }
            catch (EagleApiException)
            {
                throw;
            }
            catch (OperationCanceledException exception)
            {
                if (cancellationToken.IsCancellationRequested)
                    throw;
                throw new EagleApiException(
                    action + "超时。请确认 Eagle 没有卡住，然后检查标签是否已写入。",
                    exception, EagleApiErrorKind.Timeout);
            }
            catch (HttpRequestException exception)
            {
                throw new EagleApiException(
                    "无法连接 EAGLE 本地服务（" + _endpoint + "）。请确认 Eagle 已启动并打开了素材库。",
                    exception, EagleApiErrorKind.Unreachable);
            }
            catch (Exception exception)
            {
                throw new EagleApiException(
                    action + "失败：" + exception.Message, exception, EagleApiErrorKind.Unexpected);
            }
        }

        private static void EnsureSuccess(string status, string message, string action)
        {
            if (!string.Equals(status, "success", StringComparison.OrdinalIgnoreCase))
            {
                throw new EagleApiException(action + "失败：" +
                    (string.IsNullOrWhiteSpace(message) ? "EAGLE 未返回成功状态。" : message));
            }
        }

        private static T ParseBody<T>(string body, Func<string, T> parser, string action) where T : class
        {
            try
            {
                T parsed = parser(body);
                if (parsed == null)
                    throw new FormatException("Eagle 返回了空对象。");
                return parsed;
            }
            catch (Exception exception)
            {
                throw new EagleApiException(
                    action + "失败：EAGLE 返回的 JSON 无法解析。", exception);
            }
        }

        private async Task<string> GetStringAsync(
            string relativeUrl, string action, CancellationToken cancellationToken)
        {
            string url = _endpoint + relativeUrl;
            try
            {
                using (HttpResponseMessage response =
                       await s_Http.GetAsync(url, cancellationToken).ConfigureAwait(false))
                {
                    string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (!response.IsSuccessStatusCode)
                    {
                        throw new EagleApiException(
                            action + "失败：HTTP " + (int)response.StatusCode + "。");
                    }
                    if (string.IsNullOrEmpty(body))
                        throw new EagleApiException(action + "失败：EAGLE 返回了空响应。");
                    return body;
                }
            }
            catch (EagleApiException)
            {
                throw;
            }
            catch (OperationCanceledException exception)
            {
                if (cancellationToken.IsCancellationRequested)
                    throw;
                throw new EagleApiException(
                    "读取 EAGLE 超时。请确认 Eagle 没有卡住，然后重试。",
                    exception, EagleApiErrorKind.Timeout);
            }
            catch (HttpRequestException exception)
            {
                throw new EagleApiException(
                    "无法连接 EAGLE 本地服务（" + _endpoint + "）。请确认 Eagle 已启动并打开了素材库。",
                    exception, EagleApiErrorKind.Unreachable);
            }
            catch (Exception exception)
            {
                throw new EagleApiException(
                    "请求 EAGLE 本地服务失败：" + exception.Message,
                    exception, EagleApiErrorKind.Unexpected);
            }
        }
    }
}
