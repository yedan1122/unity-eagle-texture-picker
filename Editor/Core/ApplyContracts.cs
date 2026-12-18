using System;

namespace Yedan.EagleTexturePicker
{
    internal enum ApplyStatus
    {
        Idle = 0,
        Validating = 1,
        ResolvingSource = 2,
        Importing = 3,
        ReadyToApply = 4,
        Applying = 5,
        Completed = 6,
        ImportedOnly = 7,
        Failed = 8,
        Canceled = 9,
        NeedsReconcile = 10
    }

    internal enum PickerTargetKind
    {
        None = 0,
        SerializedProperty = 1,
        MaterialProperty = 2
    }

    /// <summary>
    /// Serializable identity of a field target. Runtime object references are
    /// deliberately kept in the Unity adapter and are never persisted.
    /// </summary>
    [Serializable]
    internal sealed class TargetSnapshot
    {
        public string sessionId = string.Empty;
        public long revision;
        public string projectKey = string.Empty;
        public string projectName = string.Empty;
        public PickerTargetKind kind;
        public string propertyPath = string.Empty;
        public string materialPropertyName = string.Empty;
        public string label = string.Empty;
        public string objectSummary = string.Empty;
        public string fieldDisplay = string.Empty;
        public string[] objectNames = new string[0];

        public TargetSnapshot Clone()
        {
            return new TargetSnapshot
            {
                sessionId = sessionId ?? string.Empty,
                revision = revision,
                projectKey = projectKey ?? string.Empty,
                projectName = projectName ?? string.Empty,
                kind = kind,
                propertyPath = propertyPath ?? string.Empty,
                materialPropertyName = materialPropertyName ?? string.Empty,
                label = label ?? string.Empty,
                objectSummary = objectSummary ?? string.Empty,
                fieldDisplay = fieldDisplay ?? string.Empty,
                objectNames = objectNames == null ? new string[0] : (string[])objectNames.Clone()
            };
        }

        public string FieldKey
        {
            get
            {
                if (kind == PickerTargetKind.MaterialProperty)
                    return materialPropertyName ?? string.Empty;
                return propertyPath ?? string.Empty;
            }
        }
    }

    /// <summary>
    /// Immutable description of one submitted import/apply operation. Unity
    /// object references are captured separately by the adapter for this exact
    /// request; this object contains only value snapshots.
    /// </summary>
    internal sealed class ApplyRequest
    {
        public string requestId;
        public string libraryKey;
        public string libraryPath;
        public string sourceRevision;
        public EagleItem itemSnapshot;
        public TargetSnapshot targetSnapshot;
        public string importFolder;
        public long submittedAtUtcTicks;

        public bool HasTarget
        {
            get { return targetSnapshot != null && targetSnapshot.kind != PickerTargetKind.None; }
        }
    }

    [Serializable]
    internal sealed class ApplyReceipt
    {
        public string requestId = string.Empty;
        public string libraryKey = string.Empty;
        public string itemId = string.Empty;
        public string itemName = string.Empty;
        public string sourceRevision = string.Empty;
        public string assetPath = string.Empty;
        public string targetLabel = string.Empty;
        public string targetSummary = string.Empty;
        public string importFolder = string.Empty;
        public string message = string.Empty;
        public string nextAction = string.Empty;
        public ApplyStatus status;
        public bool wasAlreadyImported;
        public bool applied;
        public int appliedTargetCount;
        public int expectedTargetCount;
        public long updatedAtUtcTicks;

        public bool IsTerminal
        {
            get
            {
                return status == ApplyStatus.Completed ||
                       status == ApplyStatus.ImportedOnly ||
                       status == ApplyStatus.Failed ||
                       status == ApplyStatus.Canceled;
            }
        }

        public ApplyReceipt Clone()
        {
            return (ApplyReceipt)MemberwiseClone();
        }
    }

    internal static class SourceRevision
    {
        public static string ForItem(EagleItem item)
        {
            if (item == null)
                return string.Empty;
            return (item.id ?? string.Empty) + ":" +
                   (item.ext ?? string.Empty) + ":" +
                   item.size.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" +
                   item.width.ToString(System.Globalization.CultureInfo.InvariantCulture) + "x" +
                   item.height.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" +
                   item.modificationTime.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        public static string ForThumbnail(EagleItem item)
        {
            return ForItem(item);
        }
    }
}
