using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Yedan.EagleTexturePicker
{
    /// <summary>
    /// Pure-data texture format rules for the catalog. Kept independent from
    /// Unity so the snapshot and query engine can be compiled and tested with
    /// plain .NET. The set matches EagleTextureImporter.IsImportableExtension.
    /// </summary>
    internal static class CatalogFileFormats
    {
        private static readonly string[] ImportableExtensionArray =
        {
            "bmp", "dds", "exr", "gif", "hdr", "iff", "jpeg", "jpg",
            "pct", "pic", "pict", "png", "psd", "tga", "tif", "tiff"
        };

        private static readonly HashSet<string> ImportableExtensionSet =
            new HashSet<string>(ImportableExtensionArray, StringComparer.OrdinalIgnoreCase);

        private static readonly ReadOnlyCollection<string> ImportableExtensionView =
            Array.AsReadOnly(ImportableExtensionArray);

        /// <summary>All importable extensions, sorted for display.</summary>
        public static IReadOnlyList<string> ImportableExtensions
        {
            get { return ImportableExtensionView; }
        }

        /// <summary>Same normalization the legacy catalog applied to item.ext.</summary>
        public static string NormalizeExtension(string extension)
        {
            return (extension ?? string.Empty).Trim().TrimStart('.').ToLowerInvariant();
        }

        public static bool IsImportableExtension(string extension)
        {
            if (string.IsNullOrWhiteSpace(extension))
                return false;
            return ImportableExtensionSet.Contains(extension.Trim().TrimStart('.'));
        }
    }

    /// <summary>
    /// Immutable catalog folder. Instances form a tree; roots have a null
    /// Parent. Ids are unique within one CatalogSnapshot.
    /// </summary>
    internal sealed class CatalogFolderNode
    {
        private readonly List<CatalogFolderNode> _children;
        private readonly ReadOnlyCollection<CatalogFolderNode> _childrenView;
        private readonly string[] _tags;
        private readonly ReadOnlyCollection<string> _tagsView;

        internal CatalogFolderNode(
            CatalogFolderNode parent,
            string id,
            string name,
            string description,
            string[] tags,
            string path,
            int depth,
            int index)
        {
            Parent = parent;
            Id = id ?? string.Empty;
            Name = name ?? string.Empty;
            Description = description ?? string.Empty;
            Path = path ?? string.Empty;
            Depth = depth;
            Index = index;

            _tags = tags ?? new string[0];
            _tagsView = Array.AsReadOnly(_tags);
            _children = new List<CatalogFolderNode>();
            _childrenView = new ReadOnlyCollection<CatalogFolderNode>(_children);
        }

        public string Id { get; }

        public string Name { get; }

        public string Description { get; }

        public string ParentId
        {
            get { return Parent != null ? Parent.Id : null; }
        }

        /// <summary>Parent folder; null for roots.</summary>
        public CatalogFolderNode Parent { get; }

        /// <summary>0 for roots, 1 for direct children, 2 for grandchildren, ...</summary>
        public int Depth { get; }

        /// <summary>Display path using the legacy " / " separator, e.g. "Root / Child / Leaf".</summary>
        public string Path { get; }

        public IReadOnlyList<CatalogFolderNode> Children
        {
            get { return _childrenView; }
        }

        public IReadOnlyList<string> Tags
        {
            get { return _tagsView; }
        }

        public bool IsRoot
        {
            get { return Parent == null; }
        }

        public bool HasChildren
        {
            get { return _children.Count > 0; }
        }

        /// <summary>Pre-order position in the snapshot, unique within one snapshot.</summary>
        internal int Index { get; }

        /// <summary>True when <paramref name="node"/> is this folder or one of its descendants.</summary>
        public bool Contains(CatalogFolderNode node)
        {
            for (CatalogFolderNode current = node; current != null; current = current.Parent)
            {
                if (ReferenceEquals(current, this))
                    return true;
            }
            return false;
        }

        private void AddChild(CatalogFolderNode child)
        {
            _children.Add(child);
        }

        // Builds a node and its descendants. The only mutation happens here,
        // while the node is still private to the snapshot constructor.
        internal static CatalogFolderNode Build(
            EagleFolder folder,
            CatalogFolderNode parent,
            string parentPath,
            int depth,
            HashSet<string> visitedIds,
            Dictionary<string, CatalogFolderNode> byId,
            List<CatalogFolderNode> nodesInOrder)
        {
            if (folder == null || string.IsNullOrEmpty(folder.id))
                return null;
            if (!visitedIds.Add(folder.id))
                return null;

            string name = folder.name ?? string.Empty;
            string path = string.IsNullOrEmpty(parentPath) ? name : parentPath + " / " + name;
            string description = folder.description ?? string.Empty;
            string[] tags = folder.tags == null ? new string[0] : (string[])folder.tags.Clone();

            var node = new CatalogFolderNode(
                parent,
                folder.id,
                name,
                description,
                tags,
                path,
                depth,
                nodesInOrder.Count);
            byId.Add(node.Id, node);
            nodesInOrder.Add(node);

            if (folder.children != null)
            {
                for (int i = 0; i < folder.children.Length; i++)
                {
                    CatalogFolderNode child = Build(
                        folder.children[i],
                        node,
                        path,
                        depth + 1,
                        visitedIds,
                        byId,
                        nodesInOrder);
                    if (child != null)
                        node.AddChild(child);
                }
            }

            return node;
        }

        public override string ToString()
        {
            return Path;
        }
    }

    /// <summary>
    /// Private, immutable-by-convention catalog row. It is never exposed
    /// outside the assembly; callers only receive fresh EagleItem copies.
    /// </summary>
    internal sealed class CatalogEntry
    {
        private readonly string[] _tags;
        private readonly string[] _folders;
        private readonly string[] _indexedFolderIds;
        private readonly EaglePaletteColor[] _palettes;
        private readonly ReadOnlyCollection<string> _tagsView;
        private readonly ReadOnlyCollection<string> _foldersView;
        private readonly ReadOnlyCollection<string> _indexedFolderIdsView;

        internal CatalogEntry(EagleItem source)
        {
            Id = source.id;
            Name = source.name ?? string.Empty;
            Extension = CatalogFileFormats.NormalizeExtension(source.ext);
            Size = source.size;
            Width = source.width;
            Height = source.height;
            _tags = CloneStringArray(source.tags);
            _folders = CloneStringArray(source.folders);
            Url = source.url;
            Annotation = source.annotation;
            ModificationTime = source.modificationTime;
            LastModified = source.lastModified;
            Rating = source.rating;
            _palettes = ClonePalettes(source.palettes);
            IsImportable = CatalogFileFormats.IsImportableExtension(Extension);
            _indexedFolderIds = BuildIndexedFolderIds(_folders);

            _tagsView = _tags == null ? null : Array.AsReadOnly(_tags);
            _foldersView = _folders == null ? null : Array.AsReadOnly(_folders);
            _indexedFolderIdsView = Array.AsReadOnly(_indexedFolderIds);
        }

        public string Id { get; }

        public string Name { get; }

        public string Extension { get; }

        public long Size { get; }

        public int Width { get; }

        public int Height { get; }

        public IReadOnlyList<string> Tags
        {
            get { return _tagsView; }
        }

        public IReadOnlyList<string> Folders
        {
            get { return _foldersView; }
        }

        public string Url { get; }

        public string Annotation { get; }

        public long ModificationTime { get; }

        public long LastModified { get; }

        public int Rating { get; }

        public IReadOnlyList<EaglePaletteColor> Palettes
        {
            get { return _palettes; }
        }

        public bool IsImportable { get; }

        /// <summary>Distinct, non-empty folder ids used for facet counting and folder filtering.</summary>
        public IReadOnlyList<string> IndexedFolderIds
        {
            get { return _indexedFolderIdsView; }
        }

        public long Area
        {
            get { return (long)Width * Height; }
        }

        public EagleItem ToEagleItem()
        {
            return new EagleItem
            {
                id = Id,
                name = Name,
                ext = Extension,
                size = Size,
                width = Width,
                height = Height,
                tags = CloneStringArray(_tags),
                folders = CloneStringArray(_folders),
                isDeleted = false,
                url = Url,
                annotation = Annotation,
                modificationTime = ModificationTime,
                lastModified = LastModified,
                rating = Rating,
                palettes = ClonePalettes(_palettes)
            };
        }

        private static EaglePaletteColor[] ClonePalettes(EaglePaletteColor[] source)
        {
            if (source == null)
                return null;
            var clone = new EaglePaletteColor[source.Length];
            for (int i = 0; i < source.Length; i++)
            {
                if (source[i] == null)
                    continue;
                int[] rgb = source[i].color == null ? new int[0] : (int[])source[i].color.Clone();
                clone[i] = new EaglePaletteColor { color = rgb, ratio = source[i].ratio };
            }
            return clone;
        }

        private static string[] CloneStringArray(string[] source)
        {
            return source == null ? null : (string[])source.Clone();
        }

        private static string[] BuildIndexedFolderIds(string[] folders)
        {
            if (folders == null || folders.Length == 0)
                return new string[0];

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var unique = new List<string>(folders.Length);
            for (int i = 0; i < folders.Length; i++)
            {
                string folderId = folders[i];
                if (string.IsNullOrEmpty(folderId))
                    continue;
                if (seen.Add(folderId))
                    unique.Add(folderId);
            }
            return unique.Count == 0 ? new string[0] : unique.ToArray();
        }
    }

    /// <summary>
    /// Immutable, thread-safe snapshot of one EAGLE library and its active,
    /// de-duplicated items. All input objects are copied at construction;
    /// nothing returned from the snapshot aliases its internal arrays.
    /// </summary>
    internal sealed class CatalogSnapshot
    {
        private readonly CatalogEntry[] _entries;
        private readonly ReadOnlyCollection<CatalogEntry> _entriesView;
        private readonly Dictionary<string, CatalogEntry> _entriesById;
        private readonly ReadOnlyDictionary<string, CatalogEntry> _entriesByIdView;
        private readonly CatalogFolderNode[] _folderNodesInOrder;
        private readonly ReadOnlyCollection<CatalogFolderNode> _folderNodesInOrderView;
        private readonly Dictionary<string, CatalogFolderNode> _foldersById;
        private readonly ReadOnlyDictionary<string, CatalogFolderNode> _foldersByIdView;
        private readonly ReadOnlyCollection<CatalogFolderNode> _folderRootsView;
        private readonly ReadOnlyCollection<string> _extensionsView;
        private readonly ReadOnlyDictionary<string, int> _extensionCountsView;

        public CatalogSnapshot(EagleLibraryData libraryData, EagleItem[] rawItems)
        {
            EagleLibraryDescriptor descriptor = libraryData != null ? libraryData.library : null;
            string rawLibraryName = descriptor != null && descriptor.name != null
                ? descriptor.name.Trim()
                : string.Empty;
            string rawLibraryPath = descriptor != null ? descriptor.path : null;

            LibraryPath = NormalizeLibraryPath(rawLibraryPath);
            LibraryName = rawLibraryName.Length > 0 ? rawLibraryName : GetLibraryLeafName(LibraryPath);
            LibraryKey = ComputeLibraryKey(LibraryPath, rawLibraryName);

            SourceItemCount = rawItems != null ? rawItems.Length : 0;

            var visitedFolderIds = new HashSet<string>(StringComparer.Ordinal);
            var folderRoots = new List<CatalogFolderNode>();
            var folderNodesInOrder = new List<CatalogFolderNode>();
            _foldersById = new Dictionary<string, CatalogFolderNode>(StringComparer.Ordinal);

            EagleFolder[] rawFolders = libraryData != null && libraryData.folders != null
                ? libraryData.folders
                : new EagleFolder[0];
            for (int i = 0; i < rawFolders.Length; i++)
            {
                CatalogFolderNode root = CatalogFolderNode.Build(
                    rawFolders[i],
                    null,
                    string.Empty,
                    0,
                    visitedFolderIds,
                    _foldersById,
                    folderNodesInOrder);
                if (root != null)
                    folderRoots.Add(root);
            }

            _folderRootsView = new ReadOnlyCollection<CatalogFolderNode>(folderRoots.ToArray());
            _folderNodesInOrder = folderNodesInOrder.ToArray();
            _folderNodesInOrderView = Array.AsReadOnly(_folderNodesInOrder);
            _foldersByIdView = new ReadOnlyDictionary<string, CatalogFolderNode>(_foldersById);

            var entries = new List<CatalogEntry>(SourceItemCount);
            _entriesById = new Dictionary<string, CatalogEntry>(StringComparer.Ordinal);
            var extensionCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            int importableCount = 0;

            if (rawItems != null)
            {
                for (int i = 0; i < rawItems.Length; i++)
                {
                    EagleItem item = rawItems[i];
                    if (item == null || item.isDeleted || string.IsNullOrEmpty(item.id))
                        continue;
                    if (_entriesById.ContainsKey(item.id))
                        continue;

                    var entry = new CatalogEntry(item);
                    entries.Add(entry);
                    _entriesById.Add(entry.Id, entry);

                    if (entry.IsImportable)
                    {
                        importableCount++;
                        int count;
                        extensionCounts.TryGetValue(entry.Extension, out count);
                        extensionCounts[entry.Extension] = count + 1;
                    }
                }
            }

            _entries = entries.ToArray();
            _entriesView = Array.AsReadOnly(_entries);
            _entriesByIdView = new ReadOnlyDictionary<string, CatalogEntry>(_entriesById);
            ImportableCount = importableCount;

            _extensionsView = new ReadOnlyCollection<string>(OrderExtensionKeys(extensionCounts));
            _extensionCountsView = new ReadOnlyDictionary<string, int>(extensionCounts);
        }

        // Used by WithUpdatedItem: reuses immutable library identity, folder
        // tree and untouched entries, rebuilding only entry-derived indexes.
        private CatalogSnapshot(CatalogSnapshot source, CatalogEntry[] entries)
        {
            LibraryKey = source.LibraryKey;
            LibraryName = source.LibraryName;
            LibraryPath = source.LibraryPath;
            SourceItemCount = source.SourceItemCount;
            _folderRootsView = source._folderRootsView;
            _folderNodesInOrder = source._folderNodesInOrder;
            _folderNodesInOrderView = source._folderNodesInOrderView;
            _foldersById = source._foldersById;
            _foldersByIdView = source._foldersByIdView;

            _entries = entries;
            _entriesView = Array.AsReadOnly(entries);
            _entriesById = new Dictionary<string, CatalogEntry>(entries.Length, StringComparer.Ordinal);
            var extensionCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            int importableCount = 0;
            for (int i = 0; i < entries.Length; i++)
            {
                CatalogEntry entry = entries[i];
                _entriesById.Add(entry.Id, entry);
                if (!entry.IsImportable)
                    continue;
                importableCount++;
                int count;
                extensionCounts.TryGetValue(entry.Extension, out count);
                extensionCounts[entry.Extension] = count + 1;
            }
            _entriesByIdView = new ReadOnlyDictionary<string, CatalogEntry>(_entriesById);
            ImportableCount = importableCount;
            _extensionsView = new ReadOnlyCollection<string>(OrderExtensionKeys(extensionCounts));
            _extensionCountsView = new ReadOnlyDictionary<string, int>(extensionCounts);
        }

        /// <summary>Deterministic lowercase SHA-256 fingerprint of normalized library path + name.</summary>
        public string LibraryKey { get; }

        /// <summary>Display-friendly library name; falls back to the last path segment.</summary>
        public string LibraryName { get; }

        /// <summary>Normalized library path (forward slashes, no redundant/trailing separators).</summary>
        public string LibraryPath { get; }

        /// <summary>Length of the raw input array, including skipped rows.</summary>
        public int SourceItemCount { get; }

        /// <summary>Active, de-duplicated items of every extension (the legacy _catalog.items.Length).</summary>
        public int TotalCount
        {
            get { return _entries.Length; }
        }

        /// <summary>Active, de-duplicated items whose extension is directly importable.</summary>
        public int ImportableCount { get; }

        /// <summary>Raw rows skipped because they were null, deleted, lacked an id, or duplicated an earlier active id.</summary>
        public int SkippedItemCount
        {
            get { return SourceItemCount - TotalCount; }
        }

        /// <summary>Active, de-duplicated items whose extension is not importable as a texture.</summary>
        public int NonImportableCount
        {
            get { return TotalCount - ImportableCount; }
        }

        public int FolderCount
        {
            get { return _folderNodesInOrder.Length; }
        }

        /// <summary>Root folders in input order.</summary>
        public IReadOnlyList<CatalogFolderNode> FolderRoots
        {
            get { return _folderRootsView; }
        }

        /// <summary>All folder nodes keyed by exact (ordinal) folder id.</summary>
        public IReadOnlyDictionary<string, CatalogFolderNode> FoldersById
        {
            get { return _foldersByIdView; }
        }

        /// <summary>Importable extensions ordered by count descending, then name (matching the legacy format menu).</summary>
        public IReadOnlyList<string> Extensions
        {
            get { return _extensionsView; }
        }

        /// <summary>Importable item counts per normalized extension. Non-importable formats are excluded.</summary>
        public IReadOnlyDictionary<string, int> ExtensionCounts
        {
            get { return _extensionCountsView; }
        }

        /// <summary>
        /// Fresh defensive copies of every active, de-duplicated item. Mutating
        /// the returned list or items never changes the snapshot.
        /// </summary>
        public IReadOnlyList<EagleItem> Items
        {
            get
            {
                var copies = new EagleItem[_entries.Length];
                for (int i = 0; i < _entries.Length; i++)
                    copies[i] = _entries[i].ToEagleItem();
                return new ReadOnlyCollection<EagleItem>(copies);
            }
        }

        public static CatalogSnapshot Create(EagleLibraryData libraryData, EagleItem[] rawItems)
        {
            return new CatalogSnapshot(libraryData, rawItems);
        }

        /// <summary>
        /// Returns a new snapshot in which the active row whose id equals
        /// <paramref name="fresh"/>.id is replaced by a defensive copy of the
        /// re-read item. LibraryKey, folder tree and all other entries are
        /// preserved; the current snapshot is never modified. If fresh is null,
        /// has an empty id, or its id is not an active row, the current
        /// snapshot is returned unchanged (reference equality). If fresh marks
        /// that id as deleted, the new snapshot omits it.
        /// </summary>
        public CatalogSnapshot WithUpdatedItem(EagleItem fresh)
        {
            CatalogEntry existing;
            if (fresh == null || string.IsNullOrEmpty(fresh.id) ||
                !_entriesById.TryGetValue(fresh.id, out existing))
            {
                return this;
            }

            var updatedEntries = new CatalogEntry[fresh.isDeleted ? _entries.Length - 1 : _entries.Length];
            int write = 0;
            for (int i = 0; i < _entries.Length; i++)
            {
                CatalogEntry entry = _entries[i];
                if (string.Equals(entry.Id, existing.Id, StringComparison.Ordinal))
                {
                    if (!fresh.isDeleted)
                        updatedEntries[write++] = new CatalogEntry(fresh);
                    continue;
                }
                updatedEntries[write++] = entry;
            }
            return new CatalogSnapshot(this, updatedEntries);
        }

        /// <summary>
        /// Explicitly checked variant of WithUpdatedItem. Succeeds only when
        /// <paramref name="fresh"/> is non-null, fresh.id equals
        /// <paramref name="expectedItemId"/> (ordinal), and that id is an active
        /// row of this snapshot. On failure updated is this snapshot unchanged.
        /// </summary>
        public bool TryWithUpdatedItem(string expectedItemId, EagleItem fresh, out CatalogSnapshot updated)
        {
            if (fresh == null || string.IsNullOrEmpty(expectedItemId) ||
                !string.Equals(expectedItemId, fresh.id, StringComparison.Ordinal) ||
                !_entriesById.ContainsKey(expectedItemId))
            {
                updated = this;
                return false;
            }
            updated = WithUpdatedItem(fresh);
            return true;
        }

        public bool TryGetFolder(string folderId, out CatalogFolderNode node)
        {
            if (string.IsNullOrEmpty(folderId))
            {
                node = null;
                return false;
            }
            return _foldersById.TryGetValue(folderId, out node);
        }

        public CatalogFolderNode FindFolder(string folderId)
        {
            CatalogFolderNode node;
            return TryGetFolder(folderId, out node) ? node : null;
        }

        /// <summary>Legacy-compatible path lookup; returns an empty string for unknown ids.</summary>
        public string GetFolderPath(string folderId)
        {
            CatalogFolderNode node;
            return TryGetFolder(folderId, out node) ? node.Path : string.Empty;
        }

        /// <summary>Returns a fresh defensive copy of the item, or null when the id is unknown.</summary>
        public EagleItem GetItem(string itemId)
        {
            EagleItem copy;
            return TryGetItem(itemId, out copy) ? copy : null;
        }

        public bool TryGetItem(string itemId, out EagleItem item)
        {
            CatalogEntry entry;
            if (!string.IsNullOrEmpty(itemId) && _entriesById.TryGetValue(itemId, out entry))
            {
                item = entry.ToEagleItem();
                return true;
            }
            item = null;
            return false;
        }

        public bool ContainsItem(string itemId)
        {
            return !string.IsNullOrEmpty(itemId) && _entriesById.ContainsKey(itemId);
        }

        internal IReadOnlyList<CatalogEntry> Entries
        {
            get { return _entriesView; }
        }

        internal IReadOnlyList<CatalogFolderNode> FolderNodesInOrder
        {
            get { return _folderNodesInOrderView; }
        }

        internal static string NormalizeLibraryPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return string.Empty;

            string trimmed = path.Trim().Replace('\\', '/');
            bool uncPrefix = trimmed.Length >= 2 && trimmed[0] == '/' && trimmed[1] == '/';
            var builder = new StringBuilder(trimmed.Length);
            int start = 0;
            bool previousWasSlash = false;
            if (uncPrefix)
            {
                builder.Append("//");
                start = 2;
                previousWasSlash = true;
            }

            for (int i = start; i < trimmed.Length; i++)
            {
                char c = trimmed[i];
                if (c == '/')
                {
                    if (previousWasSlash)
                        continue;
                    previousWasSlash = true;
                }
                else
                {
                    previousWasSlash = false;
                }
                builder.Append(c);
            }

            int minimumLength = uncPrefix ? 2 : 1;
            int end = builder.Length;
            while (end > minimumLength && builder[end - 1] == '/')
                end--;
            return builder.ToString(0, end);
        }

        internal static string ComputeLibraryKey(string libraryPath, string libraryName)
        {
            string normalizedPath = NormalizeLibraryPath(libraryPath);
            string normalizedName = (libraryName ?? string.Empty).Trim();
            string payload =
                normalizedPath.Length.ToString(CultureInfo.InvariantCulture) + ":" + normalizedPath + "\n" +
                normalizedName.Length.ToString(CultureInfo.InvariantCulture) + ":" + normalizedName;

            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] hash = sha256.ComputeHash(Encoding.UTF8.GetBytes(payload));
                var builder = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    builder.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                return builder.ToString();
            }
        }

        private static string GetLibraryLeafName(string normalizedPath)
        {
            string path = (normalizedPath ?? string.Empty).TrimEnd('/');
            if (path.Length == 0)
                return string.Empty;
            int slash = path.LastIndexOf('/');
            return slash >= 0 ? path.Substring(slash + 1) : path;
        }

        private static string[] OrderExtensionKeys(Dictionary<string, int> extensionCounts)
        {
            var ordered = new List<string>(extensionCounts.Keys);
            ordered.Sort((left, right) =>
            {
                int byCount = extensionCounts[right].CompareTo(extensionCounts[left]);
                return byCount != 0
                    ? byCount
                    : StringComparer.OrdinalIgnoreCase.Compare(left, right);
            });
            return ordered.ToArray();
        }

    }
}
