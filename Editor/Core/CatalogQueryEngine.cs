using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;

namespace Yedan.EagleTexturePicker
{
    internal enum CatalogSortMode
    {
        RelevanceOrNewest = 0,
        Name = 1,
        Modified = 2,
        Resolution = 3,
        Size = 4
    }

    /// <summary>Eagle-style library collections that cut across physical folders.</summary>
    internal enum CatalogCollectionScope
    {
        All = 0,
        Uncategorized = 1,
        Untagged = 2
    }

    /// <summary>
    /// Read-only query description. The engine never mutates it, so callers
    /// may reuse one instance for repeated or concurrent Execute calls.
    /// </summary>
    internal sealed class CatalogQuery
    {
        private CatalogSortMode _sortMode = CatalogSortMode.RelevanceOrNewest;

        public string Search { get; set; }

        /// <summary>Selected folder id; null, empty or unknown means all folders.</summary>
        public string FolderId { get; set; }

        /// <summary>Extension filter (with or without a leading dot); null, empty or "." means all importable formats.</summary>
        public string Extension { get; set; }

        public CatalogSortMode SortMode
        {
            get { return _sortMode; }
            set { _sortMode = value; }
        }

        /// <summary>Alias of SortMode.</summary>
        public CatalogSortMode Sort
        {
            get { return _sortMode; }
            set { _sortMode = value; }
        }

        public CatalogCollectionScope Scope { get; set; }

        public bool Descending { get; set; }

        public CatalogQuery()
        {
        }

        public CatalogQuery(
            string search,
            string folderId = null,
            string extension = null,
            CatalogSortMode sortMode = CatalogSortMode.RelevanceOrNewest)
        {
            Search = search;
            FolderId = folderId;
            Extension = extension;
            SortMode = sortMode;
        }
    }

    /// <summary>
    /// Immutable outcome of one catalog query. Items are fresh EagleItem
    /// copies; mutating them or this result's collections cannot mutate the
    /// source snapshot.
    /// </summary>
    internal sealed class CatalogQueryResult
    {
        private readonly ReadOnlyCollection<EagleItem> _items;
        private readonly ReadOnlyDictionary<string, int> _facetCounts;

        internal CatalogQueryResult(
            EagleItem[] items,
            Dictionary<string, int> facetCounts,
            int facetTotal,
            string selectedFolderId,
            string extension,
            CatalogSortMode sortMode,
            bool usedRelevance)
        {
            _items = Array.AsReadOnly(items ?? new EagleItem[0]);
            _facetCounts = new ReadOnlyDictionary<string, int>(
                new Dictionary<string, int>(facetCounts, StringComparer.Ordinal));
            TotalCount = _items.Count;
            FacetTotal = facetTotal;
            SelectedFolderId = selectedFolderId;
            Extension = extension;
            SortMode = sortMode;
            UsedRelevance = usedRelevance;
        }

        /// <summary>Matching items after search, extension and selected-folder filtering, in sort order.</summary>
        public IReadOnlyList<EagleItem> Items
        {
            get { return _items; }
        }

        /// <summary>Alias of Items.</summary>
        public IReadOnlyList<EagleItem> Results
        {
            get { return _items; }
        }

        /// <summary>Number of items in Items (after selected-folder filtering).</summary>
        public int TotalCount { get; }

        /// <summary>Alias of TotalCount.</summary>
        public int ResultCount
        {
            get { return TotalCount; }
        }

        /// <summary>
        /// Number of matching importable items per folder id under the current
        /// search + extension conditions. Every snapshot folder is present
        /// (zero when empty); ancestors include descendants, and an item is
        /// counted at most once per folder node.
        /// </summary>
        public IReadOnlyDictionary<string, int> FacetCounts
        {
            get { return _facetCounts; }
        }

        /// <summary>Matching importable items before the selected-folder filter; equals all-folder TotalCount.</summary>
        public int FacetTotal { get; }

        /// <summary>Alias of FacetTotal.</summary>
        public int FacetTotalCount
        {
            get { return FacetTotal; }
        }

        /// <summary>Resolved selected folder id, or null when the query covered all folders.</summary>
        public string SelectedFolderId { get; }

        /// <summary>Normalized extension filter, or null when all importable formats are included.</summary>
        public string Extension { get; }

        /// <summary>Effective sort mode; invalid enum values fall back to RelevanceOrNewest.</summary>
        public CatalogSortMode SortMode { get; }

        /// <summary>True when RelevanceOrNewest actually ranked by relevance (search terms were present).</summary>
        public bool UsedRelevance { get; }
    }

    /// <summary>
    /// Stateless, thread-safe query engine over an immutable CatalogSnapshot.
    /// Execute only reads the snapshot and the query and keeps all working
    /// state in locals, so parallel queries are safe.
    /// </summary>
    internal sealed class CatalogQueryEngine
    {
        private readonly CatalogSnapshot _snapshot;

        public CatalogQueryEngine(CatalogSnapshot snapshot)
        {
            if (snapshot == null)
                throw new ArgumentNullException(nameof(snapshot));
            _snapshot = snapshot;
        }

        public CatalogSnapshot Snapshot
        {
            get { return _snapshot; }
        }

        /// <summary>Executes a query. Null queries behave like an empty default query.</summary>
        public CatalogQueryResult Execute(CatalogQuery query)
        {
            if (query == null)
                query = new CatalogQuery();

            // Read each input once: the query object is treated as read-only.
            string rawSearch = query.Search ?? string.Empty;
            string search = rawSearch.Trim();
            string folderId = query.FolderId;
            string extension = CatalogFileFormats.NormalizeExtension(query.Extension);
            CatalogSortMode requestedSort = NormalizeSortMode(query.SortMode);
            string[] terms = SplitTerms(rawSearch);

            CatalogFolderNode selectedFolder = null;
            if (!string.IsNullOrEmpty(folderId))
                _snapshot.TryGetFolder(folderId, out selectedFolder);

            HashSet<string> selectedFolderIds = null;
            if (selectedFolder != null)
            {
                selectedFolderIds = new HashSet<string>(StringComparer.Ordinal);
                CollectSubtreeIds(selectedFolder, selectedFolderIds);
            }

            IReadOnlyList<CatalogEntry> entries = _snapshot.Entries;
            int folderCount = _snapshot.FolderCount;
            var facetCountValues = new int[folderCount];
            var visitedStamps = new int[folderCount];
            int visitStamp = 0;
            var filtered = new List<CatalogEntry>();
            int facetTotal = 0;

            for (int i = 0; i < entries.Count; i++)
            {
                CatalogEntry entry = entries[i];
                if (!entry.IsImportable)
                    continue;
                if (extension.Length > 0 &&
                    !string.Equals(entry.Extension, extension, StringComparison.Ordinal))
                    continue;
                if (terms.Length > 0 && !MatchesTerms(entry, terms))
                    continue;
                if (query.Scope == CatalogCollectionScope.Uncategorized && entry.Folders.Count > 0)
                    continue;
                if (query.Scope == CatalogCollectionScope.Untagged && entry.Tags.Count > 0)
                    continue;

                facetTotal++;

                // Record this item once for every folder it belongs to and
                // every ancestor of those folders.
                visitStamp++;
                IReadOnlyList<string> indexedFolderIds = entry.IndexedFolderIds;
                for (int f = 0; f < indexedFolderIds.Count; f++)
                {
                    CatalogFolderNode node;
                    if (!_snapshot.TryGetFolder(indexedFolderIds[f], out node))
                        continue;

                    while (node != null)
                    {
                        if (visitedStamps[node.Index] == visitStamp)
                            break;
                        visitedStamps[node.Index] = visitStamp;
                        facetCountValues[node.Index]++;
                        node = node.Parent;
                    }
                }

                if (selectedFolderIds != null && !MatchesSelectedFolder(entry, selectedFolderIds))
                    continue;
                filtered.Add(entry);
            }

            bool usedRelevance = requestedSort == CatalogSortMode.RelevanceOrNewest && terms.Length > 0;
            SortEntries(filtered, requestedSort, usedRelevance, search);
            if (query.Descending)
                filtered.Reverse();

            var facetCounts = new Dictionary<string, int>(folderCount, StringComparer.Ordinal);
            IReadOnlyList<CatalogFolderNode> folderNodes = _snapshot.FolderNodesInOrder;
            for (int i = 0; i < folderNodes.Count; i++)
            {
                CatalogFolderNode node = folderNodes[i];
                facetCounts[node.Id] = facetCountValues[node.Index];
            }

            var items = new EagleItem[filtered.Count];
            for (int i = 0; i < filtered.Count; i++)
                items[i] = filtered[i].ToEagleItem();

            return new CatalogQueryResult(
                items,
                facetCounts,
                facetTotal,
                selectedFolder != null ? selectedFolder.Id : null,
                extension.Length > 0 ? extension : null,
                requestedSort,
                usedRelevance);
        }

        private static void SortEntries(
            List<CatalogEntry> entries,
            CatalogSortMode mode,
            bool usedRelevance,
            string search)
        {
            if (entries.Count < 2)
                return;

            if (mode == CatalogSortMode.Name)
            {
                entries.Sort(CompareByName);
            }
            else if (mode == CatalogSortMode.Resolution)
            {
                entries.Sort(CompareByResolution);
            }
            else if (mode == CatalogSortMode.Size)
            {
                SortBySizeWithPreparedNameKeys(entries);
            }
            else if (usedRelevance)
            {
                SortByPreparedRelevance(entries, search);
            }
            else
            {
                // Modified, and RelevanceOrNewest without search terms.
                entries.Sort(CompareByModified);
            }
        }

        private sealed class SizeSortRecord
        {
            public CatalogEntry Entry;
            public SortKey NameKey;
        }

        /// <summary>
        /// Size sorting can contain many equal sizes (for example repeated texture
        /// resolutions compressed to similar byte sizes). Comparing the culture-
        /// aware name for every tie is the dominant cost. Prepare one culture sort
        /// key per entry for this query, then use the integer size and binary keys.
        /// Comparing SortKeys built with CompareOptions.IgnoreCase is equivalent to
        /// CompareByName's CurrentCultureIgnoreCase name comparison, and the ordinal
        /// id tie-break is retained.
        /// </summary>
        private static void SortBySizeWithPreparedNameKeys(List<CatalogEntry> entries)
        {
            CompareInfo compareInfo = CultureInfo.CurrentCulture.CompareInfo;
            var records = new SizeSortRecord[entries.Count];
            for (int i = 0; i < entries.Count; i++)
            {
                CatalogEntry entry = entries[i];
                records[i] = new SizeSortRecord
                {
                    Entry = entry,
                    NameKey = compareInfo.GetSortKey(entry.Name ?? string.Empty, CompareOptions.IgnoreCase)
                };
            }
            Array.Sort(records, ComparePreparedSizeRecords);
            for (int i = 0; i < records.Length; i++)
                entries[i] = records[i].Entry;
        }

        private static int ComparePreparedSizeRecords(SizeSortRecord left, SizeSortRecord right)
        {
            int result = right.Entry.Size.CompareTo(left.Entry.Size);
            if (result != 0)
                return result;
            result = SortKey.Compare(left.NameKey, right.NameKey);
            if (result != 0)
                return result;
            return string.CompareOrdinal(left.Entry.Id, right.Entry.Id);
        }

        private static CatalogSortMode NormalizeSortMode(CatalogSortMode mode)
        {
            switch (mode)
            {
                case CatalogSortMode.Name:
                case CatalogSortMode.Modified:
                case CatalogSortMode.Resolution:
                case CatalogSortMode.Size:
                    return mode;
                default:
                    return CatalogSortMode.RelevanceOrNewest;
            }
        }

        private static string[] SplitTerms(string search)
        {
            if (string.IsNullOrEmpty(search))
                return new string[0];

            List<string> terms = null;
            int start = -1;
            for (int i = 0; i < search.Length; i++)
            {
                char c = search[i];
                bool separator = char.IsWhiteSpace(c) || c == ',' || c == '\uFF0C';
                if (separator)
                {
                    if (start >= 0)
                    {
                        AddTerm(ref terms, search.Substring(start, i - start));
                        start = -1;
                    }
                }
                else if (start < 0)
                {
                    start = i;
                }
            }
            if (start >= 0)
                AddTerm(ref terms, search.Substring(start));

            return terms == null ? new string[0] : terms.ToArray();
        }

        private static void AddTerm(ref List<string> terms, string term)
        {
            if (term.Length == 0)
                return;
            if (terms == null)
                terms = new List<string>();
            terms.Add(term);
        }

        private static bool MatchesTerms(CatalogEntry entry, string[] terms)
        {
            for (int t = 0; t < terms.Length; t++)
            {
                string term = terms[t];
                if (ContainsText(entry.Name, term) ||
                    ContainsText(entry.Id, term) ||
                    ContainsText(entry.Annotation, term))
                {
                    continue;
                }

                bool tagHit = false;
                IReadOnlyList<string> tags = entry.Tags;
                if (tags != null)
                {
                    for (int i = 0; i < tags.Count; i++)
                    {
                        if (ContainsText(tags[i], term))
                        {
                            tagHit = true;
                            break;
                        }
                    }
                }
                if (!tagHit)
                    return false;
            }
            return true;
        }

        private static bool ContainsText(string text, string term)
        {
            return !string.IsNullOrEmpty(text) &&
                   !string.IsNullOrEmpty(term) &&
                   text.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool MatchesSelectedFolder(CatalogEntry entry, HashSet<string> selectedFolderIds)
        {
            IReadOnlyList<string> folders = entry.IndexedFolderIds;
            for (int i = 0; i < folders.Count; i++)
            {
                if (selectedFolderIds.Contains(folders[i]))
                    return true;
            }
            return false;
        }

        private static void CollectSubtreeIds(CatalogFolderNode node, HashSet<string> ids)
        {
            ids.Add(node.Id);
            IReadOnlyList<CatalogFolderNode> children = node.Children;
            for (int i = 0; i < children.Count; i++)
                CollectSubtreeIds(children[i], ids);
        }

        private static int CompareByName(CatalogEntry left, CatalogEntry right)
        {
            int result = string.Compare(
                left.Name,
                right.Name,
                StringComparison.CurrentCultureIgnoreCase);
            if (result != 0)
                return result;
            return string.CompareOrdinal(left.Id, right.Id);
        }

        private static int CompareByModified(CatalogEntry left, CatalogEntry right)
        {
            int result = right.LastModified.CompareTo(left.LastModified);
            return result != 0 ? result : CompareByName(left, right);
        }

        private static int CompareByResolution(CatalogEntry left, CatalogEntry right)
        {
            long areaLeft = left.Area;
            long areaRight = right.Area;
            int result = areaRight.CompareTo(areaLeft);
            return result != 0 ? result : CompareByName(left, right);
        }

        private static int CompareBySize(CatalogEntry left, CatalogEntry right)
        {
            int result = right.Size.CompareTo(left.Size);
            return result != 0 ? result : CompareByName(left, right);
        }

        private struct RelevanceSortRecord
        {
            public CatalogEntry Entry;
            public int Score;
        }

        /// <summary>
        /// Relevance score is invariant for one entry/search pair, but the
        /// comparison sort would otherwise recompute prefix/contains/tag scans
        /// for every comparison. Compute each score once, then sort records
        /// with the identical score/lastModified/name ordering.
        /// </summary>
        private static void SortByPreparedRelevance(List<CatalogEntry> entries, string search)
        {
            var records = new RelevanceSortRecord[entries.Count];
            for (int i = 0; i < entries.Count; i++)
            {
                CatalogEntry entry = entries[i];
                records[i] = new RelevanceSortRecord
                {
                    Entry = entry,
                    Score = GetSearchScore(entry, search)
                };
            }
            Array.Sort(records, ComparePreparedRelevance);
            for (int i = 0; i < records.Length; i++)
                entries[i] = records[i].Entry;
        }

        private static int ComparePreparedRelevance(RelevanceSortRecord left, RelevanceSortRecord right)
        {
            int result = left.Score.CompareTo(right.Score);
            if (result != 0)
                return result;
            result = right.Entry.LastModified.CompareTo(left.Entry.LastModified);
            return result != 0 ? result : CompareByName(left.Entry, right.Entry);
        }

        // Kept in the legacy order: name exact, name prefix, name contains,
        // id exact (also score 0), tag contains, annotation contains, rest.
        private static int GetSearchScore(CatalogEntry entry, string search)
        {
            if (string.IsNullOrEmpty(search))
                return 99;
            if (string.Equals(entry.Name, search, StringComparison.OrdinalIgnoreCase))
                return 0;
            if (entry.Name.StartsWith(search, StringComparison.OrdinalIgnoreCase))
                return 1;
            if (ContainsText(entry.Name, search))
                return 2;
            if (string.Equals(entry.Id, search, StringComparison.OrdinalIgnoreCase))
                return 0;

            IReadOnlyList<string> tags = entry.Tags;
            if (tags != null)
            {
                for (int i = 0; i < tags.Count; i++)
                {
                    if (ContainsText(tags[i], search))
                        return 3;
                }
            }
            if (ContainsText(entry.Annotation, search))
                return 4;
            return 5;
        }
    }
}
