using System;
using System.Collections.Generic;

namespace Yedan.EagleTexturePicker
{
    internal sealed class EagleFolderOption
    {
        public string label;
        public HashSet<string> folderIds;

        public bool Matches(EagleItem item)
        {
            if (folderIds == null)
                return true;
            if (item == null || item.folders == null)
                return false;

            for (int i = 0; i < item.folders.Length; i++)
            {
                if (folderIds.Contains(item.folders[i]))
                    return true;
            }
            return false;
        }
    }

    internal sealed class EagleCatalog
    {
        public readonly EagleLibraryDescriptor library;
        public readonly EagleFolder[] folders;
        public readonly EagleItem[] items;
        public readonly Dictionary<string, EagleItem> itemsById;
        public readonly Dictionary<string, string> folderPaths;

        public EagleCatalog(EagleLibraryData libraryData, EagleItem[] rawItems)
        {
            library = libraryData.library;
            folders = libraryData.folders ?? new EagleFolder[0];
            folderPaths = new Dictionary<string, string>(StringComparer.Ordinal);

            for (int i = 0; i < folders.Length; i++)
                RegisterFolder(folders[i], string.Empty);

            var active = new List<EagleItem>(rawItems != null ? rawItems.Length : 0);
            itemsById = new Dictionary<string, EagleItem>(StringComparer.Ordinal);
            if (rawItems != null)
            {
                for (int i = 0; i < rawItems.Length; i++)
                {
                    EagleItem item = rawItems[i];
                    if (item == null || item.isDeleted || string.IsNullOrEmpty(item.id))
                        continue;
                    if (itemsById.ContainsKey(item.id))
                        continue;

                    item.name = item.name ?? string.Empty;
                    item.ext = (item.ext ?? string.Empty).Trim().TrimStart('.').ToLowerInvariant();
                    active.Add(item);
                    itemsById[item.id] = item;
                }
            }

            items = active.ToArray();
        }

        private void RegisterFolder(EagleFolder folder, string parentPath)
        {
            if (folder == null || string.IsNullOrEmpty(folder.id))
                return;

            string path = string.IsNullOrEmpty(parentPath) ? folder.name : parentPath + " / " + folder.name;
            folderPaths[folder.id] = path;

            if (folder.children == null)
                return;
            for (int i = 0; i < folder.children.Length; i++)
                RegisterFolder(folder.children[i], path);
        }

        public string GetFolderPath(string folderId)
        {
            string path;
            return folderId != null && folderPaths.TryGetValue(folderId, out path) ? path : string.Empty;
        }

        public List<EagleFolderOption> BuildFolderOptions()
        {
            var options = new List<EagleFolderOption>();
            options.Add(new EagleFolderOption { label = "全部文件夹", folderIds = null });

            for (int r = 0; r < folders.Length; r++)
            {
                EagleFolder root = folders[r];
                if (root == null)
                    continue;

                options.Add(new EagleFolderOption
                {
                    label = root.name + "（全部）",
                    folderIds = CollectFolderIds(root)
                });

                if (root.children == null)
                    continue;

                for (int c = 0; c < root.children.Length; c++)
                {
                    EagleFolder child = root.children[c];
                    if (child == null || (child.name != null && child.name.StartsWith("待确认", StringComparison.Ordinal)))
                        continue;

                    options.Add(new EagleFolderOption
                    {
                        label = root.name + " / " + child.name,
                        folderIds = CollectFolderIds(child)
                    });
                }
            }

            return options;
        }

        public static HashSet<string> CollectFolderIds(EagleFolder root)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            AddFolderIds(root, ids);
            return ids;
        }

        private static void AddFolderIds(EagleFolder folder, HashSet<string> ids)
        {
            if (folder == null || string.IsNullOrEmpty(folder.id))
                return;
            ids.Add(folder.id);
            if (folder.children == null)
                return;
            for (int i = 0; i < folder.children.Length; i++)
                AddFolderIds(folder.children[i], ids);
        }
    }
}
