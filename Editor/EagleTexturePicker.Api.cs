using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;

namespace Yedan.EagleTexturePicker
{
    internal sealed class EagleApiException : Exception
    {
        public EagleApiException(string message) : base(message) { }
        public EagleApiException(string message, Exception innerException) : base(message, innerException) { }
    }

    internal static class EagleApiClient
    {
        public const string DefaultEndpoint = "http://127.0.0.1:41595";
        public const string EndpointPrefKey = "EagleTexturePicker.Endpoint";
        public const int CatalogLimit = 100000;

        private static readonly HttpClient s_Http = CreateHttpClient();

        public static string Endpoint
        {
            get
            {
                string value = EditorPrefs.GetString(EndpointPrefKey, DefaultEndpoint);
                if (string.IsNullOrWhiteSpace(value))
                    value = DefaultEndpoint;
                return value.Trim().TrimEnd('/');
            }
        }

        private static HttpClient CreateHttpClient()
        {
            var handler = new HttpClientHandler { UseProxy = false };
            return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(90) };
        }

        public static async Task<EagleCatalog> LoadCatalogAsync()
        {
            const string libraryAction = "读取 EAGLE 素材库信息";
            string libraryBody = await GetStringAsync("/api/library/info", libraryAction).ConfigureAwait(true);
            EagleLibraryResponse libraryResponse = ParseBody(
                libraryBody, EagleJson.ParseLibraryResponse, libraryAction);
            EnsureSuccess(libraryResponse.status, libraryResponse.message, libraryAction);

            if (libraryResponse.data == null || libraryResponse.data.library == null ||
                string.IsNullOrEmpty(libraryResponse.data.library.path))
            {
                throw new EagleApiException("EAGLE 没有返回当前素材库路径。请确认 Eagle 已打开一个素材库。");
            }

            const string listAction = "读取 EAGLE 素材列表";
            string listUrl = "/api/item/list?limit=" + CatalogLimit + "&offset=0";
            string listBody = await GetStringAsync(listUrl, listAction).ConfigureAwait(true);
            EagleItemListResponse listResponse = ParseBody(
                listBody, EagleJson.ParseItemListResponse, listAction);
            EnsureSuccess(listResponse.status, listResponse.message, listAction);

            if (listResponse.data == null || listResponse.data.Length == 0)
            {
                throw new EagleApiException("EAGLE 素材库返回了空列表。请确认素材库已经打开并且其中有素材。");
            }

            return new EagleCatalog(libraryResponse.data, listResponse.data);
        }

        public static async Task<string> GetItemFilePathAsync(string itemId)
        {
            string path = "/api/item/thumbnail?id=" + Uri.EscapeDataString(itemId);
            const string action = "读取 EAGLE 素材文件路径";
            string body = await GetStringAsync(path, action).ConfigureAwait(true);
            EagleStringResponse response = ParseBody(body, EagleJson.ParseStringResponse, action);
            EnsureSuccess(response.status, response.message, action);
            return response.data;
        }

        public static async Task<EagleItem> GetItemAsync(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
                throw new ArgumentException("没有提供 EAGLE 素材 ID。", nameof(itemId));

            const string action = "读取 EAGLE 素材最新信息";
            string path = "/api/item/info?id=" + Uri.EscapeDataString(itemId);
            string body = await GetStringAsync(path, action).ConfigureAwait(true);
            EagleItemResponse response = ParseBody(body, EagleJson.ParseItemResponse, action);
            EnsureSuccess(response.status, response.message, action);
            if (response.data == null ||
                !string.Equals(response.data.id, itemId, StringComparison.Ordinal))
            {
                throw new EagleApiException(action + "失败：EAGLE 未返回该素材。");
            }
            return response.data;
        }

        public static async Task<EagleItem> UpdateItemTagsAsync(string itemId, string[] tags)
        {
            if (string.IsNullOrEmpty(itemId))
                throw new ArgumentException("没有提供 EAGLE 素材 ID。", nameof(itemId));

            const string action = "写回 EAGLE 标签";
            string payload = BuildUpdateTagsPayload(itemId, tags);
            string body = await PostJsonAsync("/api/item/update", payload, action).ConfigureAwait(true);
            EagleItemResponse response = ParseBody(body, EagleJson.ParseItemResponse, action);
            EnsureSuccess(response.status, response.message, action);
            return response.data;
        }

        private static string BuildUpdateTagsPayload(string itemId, string[] tags)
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

        private static string EscapeJsonString(string value)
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

        private static async Task<string> PostJsonAsync(string relativeUrl, string json, string action)
        {
            string url = Endpoint + relativeUrl;
            try
            {
                using (var content = new StringContent(json, Encoding.UTF8, "application/json"))
                using (HttpResponseMessage response = await s_Http.PostAsync(url, content).ConfigureAwait(true))
                {
                    string body = await response.Content.ReadAsStringAsync().ConfigureAwait(true);
                    if (!response.IsSuccessStatusCode)
                    {
                        throw new EagleApiException(action + "失败：HTTP " + (int)response.StatusCode + "。");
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
                throw new EagleApiException(action + "超时。请确认 Eagle 没有卡住，然后检查标签是否已写入。", exception);
            }
            catch (HttpRequestException exception)
            {
                throw new EagleApiException(
                    "无法连接 EAGLE 本地服务（" + Endpoint + "）。请确认 Eagle 已启动并打开了素材库。", exception);
            }
            catch (Exception exception)
            {
                throw new EagleApiException(action + "失败：" + exception.Message, exception);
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
                throw new EagleApiException(action + "失败：EAGLE 返回的 JSON 无法解析。", exception);
            }
        }

        private static async Task<string> GetStringAsync(string relativeUrl, string action)
        {
            string url = Endpoint + relativeUrl;
            try
            {
                using (HttpResponseMessage response = await s_Http.GetAsync(url).ConfigureAwait(true))
                {
                    string body = await response.Content.ReadAsStringAsync().ConfigureAwait(true);
                    if (!response.IsSuccessStatusCode)
                    {
                        throw new EagleApiException(action + "失败：HTTP " + (int)response.StatusCode + "。");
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
                throw new EagleApiException("读取 EAGLE 超时。请确认 Eagle 没有卡住，然后重试。", exception);
            }
            catch (HttpRequestException exception)
            {
                throw new EagleApiException(
                    "无法连接 EAGLE 本地服务（" + Endpoint + "）。请确认 Eagle 已启动并打开了素材库。", exception);
            }
            catch (Exception exception)
            {
                throw new EagleApiException("请求 EAGLE 本地服务失败：" + exception.Message, exception);
            }
        }
    }
}
