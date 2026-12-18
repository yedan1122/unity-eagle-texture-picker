using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Yedan.EagleTexturePicker
{
    internal sealed class CatalogLoadResult
    {
        public CatalogSnapshot snapshot;
        public int fetchedRowCount;
        public int pageCount;
    }

    /// <summary>
    /// Loads one complete EAGLE catalog snapshot and runs pure queries away from
    /// the Editor main thread. A library switch during reading invalidates the
    /// whole attempt; a failed refresh never replaces the previous snapshot.
    /// </summary>
    internal sealed class CatalogService
    {
        public const int PageSize = 10000;
        public const int MaximumPages = 1000;
        public const int MaximumRows = 2000000;

        private readonly IEagleGateway _gateway;

        public CatalogService(IEagleGateway gateway)
        {
            _gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
        }

        public static string ComputeLibraryKey(EagleLibraryData library)
        {
            if (library == null || library.library == null)
                return string.Empty;
            return CatalogSnapshot.ComputeLibraryKey(
                CatalogSnapshot.NormalizeLibraryPath(library.library.path),
                (library.library.name ?? string.Empty).Trim());
        }

        public async Task<CatalogLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            EagleLibraryData before = await _gateway.GetLibraryAsync(cancellationToken).ConfigureAwait(false);
            string beforeKey = ValidateLibraryDescriptor(before, "读取前");

            var rows = new List<EagleItem>();
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            int offset = 0;
            int pageCount = 0;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (pageCount >= MaximumPages)
                {
                    throw new EagleApiException(
                        "EAGLE 素材目录超过分页安全上限（" + MaximumPages +
                        " 页），本次结果不完整，未替换当前快照。");
                }
                EagleItemPage page = await _gateway.GetItemsPageAsync(
                    PageSize, offset, cancellationToken).ConfigureAwait(false);
                pageCount++;
                if (page == null)
                    throw new EagleApiException("EAGLE 素材分页返回为空对象，无法确认目录完整性。");
                EagleItem[] items = page.items ?? new EagleItem[0];
                if (items.Length > PageSize)
                {
                    throw new EagleApiException(
                        "EAGLE 返回了超过请求上限的分页（" + items.Length + " > " + PageSize + "）。");
                }

                if (items.Length > 0)
                {
                    int newIds = 0;
                    for (int i = 0; i < items.Length; i++)
                    {
                        EagleItem item = items[i];
                        if (item != null && !string.IsNullOrEmpty(item.id) && seenIds.Add(item.id))
                            newIds++;
                        rows.Add(item);
                    }
                    if (newIds == 0)
                    {
                        throw new EagleApiException(
                            "EAGLE 分页没有返回新条目，目录读取可能不完整，已拒绝此结果。");
                    }
                    if (rows.Count > MaximumRows)
                    {
                        throw new EagleApiException(
                            "EAGLE 素材目录超过单次载入上限（" + MaximumRows +
                            " 行），本次结果不完整，未替换当前快照。");
                    }
                }
                offset += items.Length;
                if (items.Length == 0)
                    break;
            }

            cancellationToken.ThrowIfCancellationRequested();
            EagleLibraryData after = await _gateway.GetLibraryAsync(cancellationToken).ConfigureAwait(false);
            string afterKey = ValidateLibraryDescriptor(after, "读取后");
            if (!string.Equals(beforeKey, afterKey, StringComparison.Ordinal))
            {
                throw new EagleApiException(
                    "读取目录期间 EAGLE 活动素材库已切换，本次结果未采用，也不会写入旧库或新库。");
            }

            var snapshot = new CatalogSnapshot(before, rows.ToArray());
            if (!string.Equals(snapshot.LibraryKey, beforeKey, StringComparison.Ordinal))
            {
                throw new EagleApiException("目录快照的库身份校验失败，未采用本次结果。");
            }
            return new CatalogLoadResult
            {
                snapshot = snapshot,
                fetchedRowCount = rows.Count,
                pageCount = pageCount
            };
        }

        private static string ValidateLibraryDescriptor(EagleLibraryData data, string phase)
        {
            if (data == null || data.library == null || string.IsNullOrWhiteSpace(data.library.path))
                throw new EagleApiException("EAGLE 没有返回当前素材库路径（" + phase + "）。");
            return ComputeLibraryKey(data);
        }

        public async Task<CatalogQueryResult> QueryAsync(
            CatalogSnapshot snapshot, CatalogQuery query, CancellationToken cancellationToken)
        {
            if (snapshot == null)
                throw new ArgumentNullException(nameof(snapshot));
            return await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var result = new CatalogQueryEngine(snapshot).Execute(query);
                cancellationToken.ThrowIfCancellationRequested();
                return result;
            }, cancellationToken).ConfigureAwait(true);
        }
    }
}
