using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    [Serializable]
    internal sealed class QueryAnchorState
    {
        public string signature = string.Empty;
        public string itemId = string.Empty;
        public int itemIndex = -1;
        public float offsetY;
        public float offsetX;
    }

    [Serializable]
    internal sealed class WorkspaceStateData
    {
        public int schemaVersion = 1;
        public string libraryKey = string.Empty;
        public bool viewInitialized;
        public string searchText = string.Empty;
        public string appliedSearch = string.Empty;
        public string folderId = string.Empty;
        public string extension = string.Empty;
        public int sortMode;
        public string selectedItemId = string.Empty;
        public string referenceItemId = string.Empty;
        public bool compareMode;
        public List<QueryAnchorState> anchors = new List<QueryAnchorState>();
        public List<string> recentFolderIds = new List<string>();
        public List<string> expandedFolderIds = new List<string>();
        public TagEditSnapshot pendingTagEdit;
        public TagUndoRecord lastTagUndo;
        public List<ApplyReceipt> receipts = new List<ApplyReceipt>();

        public void Normalize(string libraryKey)
        {
            schemaVersion = 1;
            this.libraryKey = libraryKey ?? string.Empty;
            searchText = searchText ?? string.Empty;
            appliedSearch = appliedSearch ?? string.Empty;
            folderId = folderId ?? string.Empty;
            extension = extension ?? string.Empty;
            selectedItemId = selectedItemId ?? string.Empty;
            referenceItemId = referenceItemId ?? string.Empty;
            sortMode = Mathf.Clamp(sortMode, 0, 4);
            if (anchors == null)
                anchors = new List<QueryAnchorState>();
            if (recentFolderIds == null)
                recentFolderIds = new List<string>();
            if (expandedFolderIds == null)
                expandedFolderIds = new List<string>();
            if (receipts == null)
                receipts = new List<ApplyReceipt>();
            for (int i = 0; i < anchors.Count; i++)
            {
                if (anchors[i] == null)
                    continue;
                anchors[i].signature = anchors[i].signature ?? string.Empty;
                anchors[i].itemId = anchors[i].itemId ?? string.Empty;
            }
            if (pendingTagEdit != null)
            {
                pendingTagEdit.libraryKey = pendingTagEdit.libraryKey ?? string.Empty;
                pendingTagEdit.itemId = pendingTagEdit.itemId ?? string.Empty;
                pendingTagEdit.itemName = pendingTagEdit.itemName ?? string.Empty;
                pendingTagEdit.draftTags = pendingTagEdit.draftTags ?? new string[0];
                pendingTagEdit.baselineTags = pendingTagEdit.baselineTags ?? new string[0];
                pendingTagEdit.pendingDesiredTags = pendingTagEdit.pendingDesiredTags ?? new string[0];
                pendingTagEdit.pendingBeforeTags = pendingTagEdit.pendingBeforeTags ?? new string[0];
                // Unity's JsonUtility serializes a null nested [Serializable] field
                // as a non-null object initialized with field defaults. A clean
                // workspace therefore reloads with a phantom empty "Editing"
                // snapshot and an empty undo record. Normalize those placeholders
                // back to null so they can never block editing or be treated as a
                // resumable draft.
                bool invalidPending =
                    string.IsNullOrEmpty(pendingTagEdit.libraryKey) ||
                    string.IsNullOrEmpty(pendingTagEdit.itemId) ||
                    !string.Equals(pendingTagEdit.libraryKey, libraryKey, StringComparison.Ordinal) ||
                    pendingTagEdit.state == TagEditState.Idle ||
                    pendingTagEdit.state == TagEditState.Loading ||
                    pendingTagEdit.state == TagEditState.Saving ||
                    pendingTagEdit.state == TagEditState.Saved ||
                    pendingTagEdit.state == TagEditState.Detached;
                if (invalidPending)
                    pendingTagEdit = null;
            }
            if (lastTagUndo != null)
            {
                lastTagUndo.libraryKey = lastTagUndo.libraryKey ?? string.Empty;
                lastTagUndo.itemId = lastTagUndo.itemId ?? string.Empty;
                lastTagUndo.itemName = lastTagUndo.itemName ?? string.Empty;
                lastTagUndo.beforeTags = lastTagUndo.beforeTags ?? new string[0];
                lastTagUndo.afterTags = lastTagUndo.afterTags ?? new string[0];
                if (string.IsNullOrEmpty(lastTagUndo.libraryKey) ||
                    string.IsNullOrEmpty(lastTagUndo.itemId) ||
                    !string.Equals(lastTagUndo.libraryKey, libraryKey, StringComparison.Ordinal))
                {
                    lastTagUndo = null;
                }
            }
            for (int i = receipts.Count - 1; i >= 0; i--)
            {
                if (receipts[i] == null)
                    receipts.RemoveAt(i);
            }
            while (receipts.Count > 8)
                receipts.RemoveAt(0);
        }
    }

    /// <summary>
    /// Local, per-project and per-library working state. Stored below Library/
    /// so it is never submitted to Git and does not pretend to be project config.
    /// </summary>
    internal sealed class WorkspaceStateStore
    {
        private readonly string _directory;

        public WorkspaceStateStore(string projectRoot)
        {
            _directory = Path.Combine(projectRoot, "Library", "EagleTexturePicker", "Workspace");
        }

        public static WorkspaceStateStore ForCurrentProject()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return new WorkspaceStateStore(root);
        }

        public string GetPath(string libraryKey)
        {
            return Path.Combine(_directory, PickerPathRules.ShortHash(libraryKey) + ".json");
        }

        public WorkspaceStateData Load(string libraryKey)
        {
            string path = GetPath(libraryKey);
            try
            {
                if (File.Exists(path))
                {
                    WorkspaceStateData loaded =
                        JsonUtility.FromJson<WorkspaceStateData>(File.ReadAllText(path, Encoding.UTF8));
                    if (loaded != null && loaded.schemaVersion == 1 &&
                        string.Equals(loaded.libraryKey, libraryKey, StringComparison.Ordinal))
                    {
                        loaded.Normalize(libraryKey);
                        return loaded;
                    }
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Eagle Texture Bridge] 无法读取工作状态，将使用空状态：" + exception.Message);
            }
            var empty = new WorkspaceStateData();
            empty.Normalize(libraryKey);
            return empty;
        }

        public bool Save(WorkspaceStateData state)
        {
            if (state == null || string.IsNullOrEmpty(state.libraryKey))
                return false;
            try
            {
                if (!Directory.Exists(_directory))
                    Directory.CreateDirectory(_directory);
                string path = GetPath(state.libraryKey);
                string temp = path + ".tmp";
                state.Normalize(state.libraryKey);
                File.WriteAllText(temp, JsonUtility.ToJson(state, true), new UTF8Encoding(false));
                if (File.Exists(path))
                    File.Replace(temp, path, null);
                else
                    File.Move(temp, path);
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Eagle Texture Bridge] 无法保存工作状态：" + exception.Message);
                return false;
            }
        }
    }
}
