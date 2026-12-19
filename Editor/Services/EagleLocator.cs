using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    internal enum EagleLocateOutcome
    {
        OpenRequested,
        WrongLibrary,
        ItemUnavailable,
        Unavailable,
        InvalidRequest,
        OpenFailed
    }

    internal sealed class EagleLocateResult
    {
        public EagleLocateOutcome outcome;
        public string message = string.Empty;
        public string url = string.Empty;
        public EagleItem item;
    }

    /// <summary>
    /// Lightweight "locate in Eagle" command. It verifies that the active EAGLE
    /// library still matches the source library and that the item is readable
    /// before asking the OS to open the official item link. Application.OpenURL
    /// has no receipt: OpenRequested means only that the request was dispatched.
    /// </summary>
    internal sealed class EagleLocator
    {
        public const string OpenRequestedMessage =
            "已请求在 Eagle 中打开该素材；未确认 Eagle 窗口是否已定位。";

        private readonly IEagleGateway _gateway;
        private readonly Action<string> _openUrl;

        public EagleLocator(IEagleGateway gateway, Action<string> openUrl = null)
        {
            _gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
            _openUrl = openUrl ?? Application.OpenURL;
        }

        public async Task<EagleLocateResult> LocateAsync(
            string sourceLibraryKey,
            string itemId,
            string endpoint,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            if (string.IsNullOrWhiteSpace(sourceLibraryKey))
                return Result(EagleLocateOutcome.InvalidRequest, "缺少来源库身份，无法安全定位。");
            if (string.IsNullOrWhiteSpace(itemId))
                return Result(EagleLocateOutcome.InvalidRequest, "缺少素材 ID，无法定位。");
            string normalizedEndpoint;
            if (!TryNormalizeLocalEndpoint(endpoint, out normalizedEndpoint))
                return Result(EagleLocateOutcome.InvalidRequest,
                    "EAGLE 服务地址不是有效的本机 HTTP 地址，未发送打开请求。");

            try
            {
                EagleLibraryData library = await _gateway.GetLibraryAsync(cancellationToken)
                    .ConfigureAwait(true);
                string activeLibraryKey = CatalogService.ComputeLibraryKey(library);
                if (!string.Equals(activeLibraryKey, sourceLibraryKey, StringComparison.Ordinal))
                {
                    return Result(EagleLocateOutcome.WrongLibrary,
                        "当前 EAGLE 活动库不是该素材的来源库；请先切回来源库再定位，未发送打开请求。");
                }

                EagleItem item = await _gateway.GetItemAsync(itemId, cancellationToken)
                    .ConfigureAwait(true);
                if (item == null || item.isDeleted ||
                    !string.Equals(item.id, itemId, StringComparison.Ordinal))
                {
                    return Result(EagleLocateOutcome.ItemUnavailable,
                        "来源库中找不到该素材或素材已在回收站，未发送打开请求。");
                }

                string url = normalizedEndpoint + "/item?id=" + Uri.EscapeDataString(itemId);
                try
                {
                    _openUrl(url);
                }
                catch (Exception exception)
                {
                    EagleLocateResult failed = Result(
                        EagleLocateOutcome.OpenFailed, "无法请求在 Eagle 中打开：" + exception.Message);
                    failed.url = url;
                    failed.item = item;
                    return failed;
                }
                EagleLocateResult requested = Result(
                    EagleLocateOutcome.OpenRequested, OpenRequestedMessage);
                requested.url = url;
                requested.item = item;
                return requested;
            }
            catch (OperationCanceledException)
            {
                return Result(EagleLocateOutcome.Unavailable, "定位已取消，未发送打开请求。");
            }
            catch (EagleApiException exception)
            {
                return Result(EagleLocateOutcome.Unavailable,
                    "EAGLE 当前不可用或条目无法读取，未发送打开请求：" + exception.Message);
            }
        }

        public static bool TryNormalizeLocalEndpoint(string endpoint, out string normalized)
        {
            normalized = string.Empty;
            if (string.IsNullOrWhiteSpace(endpoint))
                return false;
            string candidate = endpoint.Trim();
            Uri uri;
            if (!Uri.TryCreate(candidate, UriKind.Absolute, out uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
                !uri.IsLoopback || !string.IsNullOrEmpty(uri.Query) ||
                !string.IsNullOrEmpty(uri.Fragment) || !string.IsNullOrEmpty(uri.UserInfo))
                return false;
            if (!string.IsNullOrEmpty(uri.AbsolutePath) && uri.AbsolutePath != "/")
                return false;
            normalized = uri.GetLeftPart(UriPartial.Authority);
            return !string.IsNullOrEmpty(normalized);
        }

        private static EagleLocateResult Result(EagleLocateOutcome outcome, string message)
        {
            return new EagleLocateResult { outcome = outcome, message = message };
        }
    }
}
