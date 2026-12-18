using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Yedan.EagleTexturePicker
{
    /// <summary>
    /// The only EAGLE operations needed by the tag edit transaction. Implementations
    /// own networking and map EAGLE's current active library to a stable key.
    /// </summary>
    internal interface ITagGateway
    {
        Task<EagleItem> GetItemAsync(string itemId, CancellationToken cancellationToken);
        Task<EagleItem> UpdateItemTagsAsync(string itemId, string[] normalizedTags, CancellationToken cancellationToken);
        Task<string> GetActiveLibraryKeyAsync(CancellationToken cancellationToken);
    }

    internal enum TagEditState
    {
        Idle,
        Loading,
        Editing,
        Conflict,
        PendingConfirmation,
        NotApplied,
        Saving,
        Saved,
        Detached
    }

    internal enum TagPendingWriteKind
    {
        None,
        Save,
        Undo
    }

    internal enum TagBeginOutcome
    {
        Editing,
        Conflict,
        PendingConfirmation,
        NotApplied,
        Rejected,
        Cancelled,
        Failed
    }

    internal enum TagSaveOutcome
    {
        Saved,
        Conflict,
        PendingConfirmation,
        Detached,
        NoChanges,
        Rejected,
        Cancelled,
        Failed
    }

    internal enum TagReconcileOutcome
    {
        Saved,
        NotApplied,
        Conflict,
        Undone,
        UndoNotApplied,
        Detached,
        NotPending,
        Cancelled,
        Failed
    }

    internal enum TagUndoOutcome
    {
        Undone,
        AlreadyRestored,
        PendingConfirmation,
        NotApplied,
        Conflict,
        Detached,
        Rejected,
        Cancelled,
        Failed
    }

    /// <summary>
    /// Serializable in-flight write record created only after a save has been verified.
    /// Fields are intentionally plain public fields with basic types so the caller can
    /// persist snapshots with either Unity's JsonUtility or its own JSON layer.
    /// </summary>
    [Serializable]
    internal sealed class TagUndoRecord
    {
        public string libraryKey;
        public string itemId;
        public string itemName;
        public string[] beforeTags;
        public string[] afterTags;
        public long afterLastModified;

        public TagUndoRecord()
        {
            beforeTags = Array.Empty<string>();
            afterTags = Array.Empty<string>();
        }

        internal TagUndoRecord(
            string libraryKey,
            string itemId,
            string itemName,
            string[] beforeTags,
            string[] afterTags,
            long afterLastModified)
        {
            this.libraryKey = libraryKey ?? string.Empty;
            this.itemId = itemId ?? string.Empty;
            this.itemName = itemName ?? string.Empty;
            this.beforeTags = TagRules.Clone(beforeTags);
            this.afterTags = TagRules.Clone(afterTags);
            this.afterLastModified = afterLastModified;
        }

        internal TagUndoRecord Clone()
        {
            return new TagUndoRecord(
                libraryKey, itemId, itemName, beforeTags, afterTags, afterLastModified);
        }
    }

    /// <summary>
    /// Serializable snapshot exported on detach and accepted by ResumeAsync. It is
    /// always bound to the original libraryKey; Resume refuses to load it into another
    /// library and never sends a write by itself.
    /// </summary>
    [Serializable]
    internal sealed class TagEditSnapshot
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public string libraryKey = string.Empty;
        public string itemId = string.Empty;
        public string itemName = string.Empty;
        public TagEditState state = TagEditState.Editing;
        public string[] draftTags = Array.Empty<string>();
        public string[] baselineTags = Array.Empty<string>();
        public long baselineLastModified;
        public bool hasPendingWrite;
        public bool pendingWriteIsUndo;
        public string[] pendingDesiredTags = Array.Empty<string>();
        public string[] pendingBeforeTags = Array.Empty<string>();
        public TagUndoRecord undoRecord;
        public TagEditState priorState = TagEditState.Idle;

        internal TagEditSnapshot Clone()
        {
            return new TagEditSnapshot
            {
                version = version,
                libraryKey = libraryKey ?? string.Empty,
                itemId = itemId ?? string.Empty,
                itemName = itemName ?? string.Empty,
                state = state,
                draftTags = TagRules.Clone(draftTags),
                baselineTags = TagRules.Clone(baselineTags),
                baselineLastModified = baselineLastModified,
                hasPendingWrite = hasPendingWrite,
                pendingWriteIsUndo = pendingWriteIsUndo,
                pendingDesiredTags = TagRules.Clone(pendingDesiredTags),
                pendingBeforeTags = TagRules.Clone(pendingBeforeTags),
                undoRecord = undoRecord == null ? null : undoRecord.Clone(),
                priorState = priorState
            };
        }
    }

    internal sealed class TagDraftEditResult
    {
        public bool Succeeded { get; private set; }
        public bool Changed { get; private set; }
        public string Error { get; private set; }
        public string[] DraftTags { get; private set; }

        internal TagDraftEditResult(bool succeeded, bool changed, string error, string[] draftTags)
        {
            Succeeded = succeeded;
            Changed = changed;
            Error = error;
            DraftTags = TagRules.Clone(draftTags);
        }
    }

    internal sealed class TagBeginResult
    {
        public TagBeginOutcome Outcome { get; private set; }
        public TagEditState State { get; private set; }
        public EagleItem Item { get; private set; }
        public string Error { get; private set; }
        public bool Changed { get; private set; }

        public bool Succeeded
        {
            get
            {
                return Outcome == TagBeginOutcome.Editing ||
                       Outcome == TagBeginOutcome.Conflict ||
                       Outcome == TagBeginOutcome.PendingConfirmation ||
                       Outcome == TagBeginOutcome.NotApplied;
            }
        }

        internal TagBeginResult(
            TagBeginOutcome outcome, TagEditState state, EagleItem item, string error, bool changed)
        {
            Outcome = outcome;
            State = state;
            Item = item;
            Error = error;
            Changed = changed;
        }
    }

    internal sealed class TagSaveResult
    {
        public TagSaveOutcome Outcome { get; private set; }
        public TagEditState State { get; private set; }
        public EagleItem Item { get; private set; }
        public string Error { get; private set; }
        public TagUndoRecord UndoRecord { get; private set; }
        public TagEditSnapshot DetachedSnapshot { get; private set; }

        public bool Succeeded
        {
            get { return Outcome == TagSaveOutcome.Saved; }
        }

        internal TagSaveResult(
            TagSaveOutcome outcome,
            TagEditState state,
            EagleItem item,
            string error,
            TagUndoRecord undoRecord,
            TagEditSnapshot detachedSnapshot)
        {
            Outcome = outcome;
            State = state;
            Item = item;
            Error = error;
            UndoRecord = undoRecord == null ? null : undoRecord.Clone();
            DetachedSnapshot = detachedSnapshot == null ? null : detachedSnapshot.Clone();
        }
    }

    internal sealed class TagReconcileResult
    {
        public TagReconcileOutcome Outcome { get; private set; }
        public TagEditState State { get; private set; }
        public EagleItem Item { get; private set; }
        public string Error { get; private set; }
        public TagUndoRecord UndoRecord { get; private set; }
        public TagEditSnapshot DetachedSnapshot { get; private set; }
        public bool IsRetryable { get; private set; }
        public bool UndoCleared { get; private set; }

        internal TagReconcileResult(
            TagReconcileOutcome outcome,
            TagEditState state,
            EagleItem item,
            string error,
            TagUndoRecord undoRecord,
            TagEditSnapshot detachedSnapshot,
            bool isRetryable,
            bool undoCleared)
        {
            Outcome = outcome;
            State = state;
            Item = item;
            Error = error;
            UndoRecord = undoRecord == null ? null : undoRecord.Clone();
            DetachedSnapshot = detachedSnapshot == null ? null : detachedSnapshot.Clone();
            IsRetryable = isRetryable;
            UndoCleared = undoCleared;
        }
    }

    internal sealed class TagUndoResult
    {
        public TagUndoOutcome Outcome { get; private set; }
        public TagEditState State { get; private set; }
        public EagleItem Item { get; private set; }
        public string Error { get; private set; }
        public bool UndoCleared { get; private set; }
        public TagEditSnapshot DetachedSnapshot { get; private set; }

        internal TagUndoResult(
            TagUndoOutcome outcome,
            TagEditState state,
            EagleItem item,
            string error,
            bool undoCleared,
            TagEditSnapshot detachedSnapshot)
        {
            Outcome = outcome;
            State = state;
            Item = item;
            Error = error;
            UndoCleared = undoCleared;
            DetachedSnapshot = detachedSnapshot == null ? null : detachedSnapshot.Clone();
        }
    }

    /// <summary>
    /// Pure tag editing transaction state machine. Intended to be driven sequentially
    /// from Unity's main thread; it is not thread-safe and never touches Unity APIs,
    /// EditorPrefs, files or the network directly.
    /// </summary>
    internal sealed class TagEditSession
    {
        private readonly ITagGateway _gateway;

        private TagEditState _state = TagEditState.Idle;
        private string _libraryKey;
        private string _itemId;
        private string _itemName = string.Empty;
        private string[] _baselineTags = Array.Empty<string>();
        private long _baselineLastModified;
        private string[] _draftTags = Array.Empty<string>();
        private EagleItem _remoteItem;
        private TagUndoRecord _undoRecord;
        private TagPendingWriteKind _pendingKind = TagPendingWriteKind.None;
        private string[] _pendingDesiredTags = Array.Empty<string>();
        private string[] _pendingBeforeTags = Array.Empty<string>();
        private TagEditState _stateBeforeUndo = TagEditState.Idle;
        private TagEditSnapshot _detachedSnapshot;
        private string _errorMessage;
        private bool _isReconciling;

        public event EventHandler Changed;

        public TagEditSession(ITagGateway gateway)
        {
            if (gateway == null)
                throw new ArgumentNullException(nameof(gateway));
            _gateway = gateway;
        }

        public TagEditState State
        {
            get { return _state; }
        }

        public string LibraryKey
        {
            get { return _libraryKey; }
        }

        public string ItemId
        {
            get { return _itemId; }
        }

        public string ItemName
        {
            get { return _itemName; }
        }

        public string[] DraftTags
        {
            get { return TagRules.Clone(_draftTags); }
        }

        public string[] BaselineTags
        {
            get { return TagRules.Clone(_baselineTags); }
        }

        public long BaselineLastModified
        {
            get { return _baselineLastModified; }
        }

        public EagleItem LatestRemoteItem
        {
            get { return TagRules.CloneItem(_remoteItem); }
        }

        public string[] LatestRemoteTags
        {
            get { return _remoteItem == null ? Array.Empty<string>() : TagRules.Clone(_remoteItem.tags); }
        }

        public string[] PendingDesiredTags
        {
            get { return TagRules.Clone(_pendingDesiredTags); }
        }

        public string[] PendingBeforeTags
        {
            get { return TagRules.Clone(_pendingBeforeTags); }
        }

        public TagPendingWriteKind PendingKind
        {
            get { return _pendingKind; }
        }

        public TagUndoRecord UndoRecord
        {
            get
            {
                if (_state == TagEditState.Detached && _detachedSnapshot != null)
                    return _detachedSnapshot.undoRecord == null ? null : _detachedSnapshot.undoRecord.Clone();
                return _undoRecord == null ? null : _undoRecord.Clone();
            }
        }

        public bool HasUndoRecord
        {
            get { return UndoRecord != null; }
        }

        public bool HasPendingWrite
        {
            get { return _pendingKind != TagPendingWriteKind.None; }
        }

        public bool IsBusy
        {
            get
            {
                return _state == TagEditState.Loading ||
                       _state == TagEditState.Saving ||
                       _isReconciling;
            }
        }

        public bool IsPendingConfirmation
        {
            get { return _state == TagEditState.PendingConfirmation; }
        }

        /// <summary>
        /// True only after ReconcileAsync confirmed that the uncertain save did not
        /// take effect. In PendingConfirmation this is false: UI must reconcile, not retry.
        /// </summary>
        public bool IsRetryable
        {
            get { return _state == TagEditState.NotApplied; }
        }

        public bool IsDirty
        {
            get
            {
                if (_state == TagEditState.Idle || _state == TagEditState.Loading)
                    return false;
                if (_state == TagEditState.Detached)
                {
                    if (_detachedSnapshot == null)
                        return false;
                    return !TagRules.AreEquivalent(_detachedSnapshot.draftTags, _detachedSnapshot.baselineTags);
                }
                return !TagRules.AreEquivalent(_draftTags, _baselineTags);
            }
        }

        public string ErrorMessage
        {
            get { return _errorMessage; }
        }

        // ---------------------------------------------------------------------
        // Begin / Resume
        // ---------------------------------------------------------------------

        /// <summary>
        /// Starts an edit transaction for one item in the caller's current library.
        /// A fresh GET is required before entering Editing. On any failure or
        /// cancellation the previous state is restored rather than leaving Loading.
        /// </summary>
        public async Task<TagBeginResult> BeginEditingAsync(
            string itemId,
            EagleItem cachedItem,
            string libraryKey,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            if (_isReconciling || _state == TagEditState.Loading || _state == TagEditState.Saving)
                return RejectBegin("正在处理标签，请稍候。");
            if (_state != TagEditState.Idle && _state != TagEditState.Saved && _state != TagEditState.Detached)
                return RejectBegin("当前已有未结束的标签草稿，请先保存或取消。");
            if (string.IsNullOrWhiteSpace(itemId))
                return RejectBegin("没有提供素材 ID。");
            if (cachedItem == null)
                return RejectBegin("没有可编辑的缓存素材。");
            if (!string.Equals(cachedItem.id, itemId, StringComparison.Ordinal))
                return RejectBegin("缓存素材与要编辑的素材不一致。");
            if (string.IsNullOrWhiteSpace(libraryKey))
                return RejectBegin("没有提供当前素材库标识。");
            if (cancellationToken.IsCancellationRequested)
                return CompleteCancelledBegin("已取消载入标签编辑。");

            TagEditState previousState = _state;
            _state = TagEditState.Loading;
            _errorMessage = null;
            NotifyChanged();

            EagleItem fresh;
            try
            {
                string activeKey = await _gateway.GetActiveLibraryKeyAsync(cancellationToken).ConfigureAwait(true);
                ThrowIfCancelled(cancellationToken);
                if (!KeysEqual(activeKey, libraryKey))
                {
                    return RestoreBeginState(
                        previousState, TagBeginOutcome.Rejected, "当前活动素材库已改变，未开始编辑。", null, false);
                }

                fresh = await _gateway.GetItemAsync(itemId, cancellationToken).ConfigureAwait(true);
                ThrowIfCancelled(cancellationToken);
                activeKey = await _gateway.GetActiveLibraryKeyAsync(cancellationToken).ConfigureAwait(true);
                ThrowIfCancelled(cancellationToken);
                if (!KeysEqual(activeKey, libraryKey))
                {
                    return RestoreBeginState(
                        previousState, TagBeginOutcome.Rejected, "读取期间素材库已切换，未开始编辑。", null, false);
                }
            }
            catch (OperationCanceledException)
            {
                return RestoreBeginState(previousState, TagBeginOutcome.Cancelled, "已取消载入标签编辑。", null, false);
            }
            catch (Exception exception)
            {
                return RestoreBeginState(
                    previousState,
                    TagBeginOutcome.Failed,
                    "无法读取最新标签：" + FormatExceptionMessage(exception),
                    null,
                    false);
            }

            if (fresh == null)
            {
                return RestoreBeginState(
                    previousState, TagBeginOutcome.Failed, "EAGLE 未返回该素材。", null, false);
            }
            if (!string.Equals(fresh.id, itemId, StringComparison.Ordinal))
            {
                return RestoreBeginState(
                    previousState, TagBeginOutcome.Failed, "EAGLE 返回的素材与要编辑的素材不一致。", null, false);
            }
            if (fresh.isDeleted)
            {
                return RestoreBeginState(
                    previousState, TagBeginOutcome.Rejected, "该素材已被移到 EAGLE 回收站，无法编辑标签。", fresh, false);
            }

            bool changedFromCached =
                cachedItem.lastModified != fresh.lastModified ||
                !TagRules.AreEquivalent(cachedItem.tags, fresh.tags);

            if (_undoRecord != null &&
                !string.Equals(_undoRecord.libraryKey, libraryKey, StringComparison.Ordinal))
            {
                _undoRecord = null;
            }

            _libraryKey = libraryKey;
            _itemId = itemId;
            _itemName = !string.IsNullOrEmpty(fresh.name) ? fresh.name : (cachedItem.name ?? string.Empty);
            _baselineTags = TagRules.Clone(fresh.tags);
            _baselineLastModified = fresh.lastModified;
            _draftTags = TagRules.Clone(fresh.tags);
            _remoteItem = TagRules.CloneItem(fresh);
            _pendingKind = TagPendingWriteKind.None;
            _pendingDesiredTags = Array.Empty<string>();
            _pendingBeforeTags = Array.Empty<string>();
            _stateBeforeUndo = TagEditState.Idle;
            _detachedSnapshot = null;
            _errorMessage = null;
            _state = TagEditState.Editing;
            NotifyChanged();

            return new TagBeginResult(
                TagBeginOutcome.Editing,
                _state,
                TagRules.CloneItem(fresh),
                null,
                changedFromCached);
        }

        /// <summary>
        /// Restores a snapshot exported earlier for the same library. Always performs a
        /// fresh GET and never writes. A clean snapshot whose original baseline changed
        /// is restored as Conflict with the user's draft intact. A pending write snapshot
        /// is restored as PendingConfirmation; the caller must ReconcileAsync explicitly.
        /// </summary>
        public async Task<TagBeginResult> ResumeAsync(
            TagEditSnapshot snapshot,
            string libraryKey,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            if (_isReconciling || _state == TagEditState.Loading || _state == TagEditState.Saving)
                return RejectBegin("正在处理标签，请稍候。");
            if (_state != TagEditState.Idle && _state != TagEditState.Saved && _state != TagEditState.Detached)
                return RejectBegin("当前已有未结束的标签草稿，不能恢复其他草稿。");
            if (snapshot == null)
                return RejectBegin("没有可恢复的标签草稿快照。");
            if (snapshot.version != TagEditSnapshot.CurrentVersion)
                return RejectBegin("标签草稿快照版本不受支持。");
            if (string.IsNullOrWhiteSpace(libraryKey) ||
                !string.Equals(snapshot.libraryKey, libraryKey, StringComparison.Ordinal))
            {
                return RejectBegin("草稿属于原素材库，不能恢复到其他素材库。");
            }
            if (string.IsNullOrWhiteSpace(snapshot.itemId))
                return RejectBegin("标签草稿快照缺少素材 ID。");
            if (snapshot.state != TagEditState.Editing &&
                snapshot.state != TagEditState.Conflict &&
                snapshot.state != TagEditState.PendingConfirmation &&
                snapshot.state != TagEditState.NotApplied &&
                snapshot.state != TagEditState.Saved)
            {
                return RejectBegin("标签草稿快照状态无效。");
            }
            if (snapshot.hasPendingWrite != (snapshot.state == TagEditState.PendingConfirmation))
                return RejectBegin("标签草稿快照的待确认信息不完整。");
            if (snapshot.hasPendingWrite && snapshot.pendingWriteIsUndo &&
                (snapshot.undoRecord == null ||
                 !string.Equals(snapshot.undoRecord.itemId, snapshot.itemId, StringComparison.Ordinal)))
            {
                return RejectBegin("待确认的撤销记录与快照不一致。");
            }
            if (cancellationToken.IsCancellationRequested)
                return CompleteCancelledBegin("已取消恢复标签草稿。");

            string itemId = snapshot.itemId;
            string snapshotName = snapshot.itemName ?? string.Empty;
            string[] snapshotDraft = TagRules.Clone(snapshot.draftTags);
            string[] snapshotBaseline = TagRules.Clone(snapshot.baselineTags);
            long snapshotBaselineModified = snapshot.baselineLastModified;
            TagEditState snapshotState = snapshot.state;
            bool snapshotPending = snapshot.hasPendingWrite;
            bool snapshotPendingUndo = snapshot.pendingWriteIsUndo;
            string[] snapshotPendingDesired = TagRules.Clone(snapshot.pendingDesiredTags);
            string[] snapshotPendingBefore = TagRules.Clone(snapshot.pendingBeforeTags);
            TagUndoRecord snapshotUndoRecord = snapshot.undoRecord == null ? null : snapshot.undoRecord.Clone();
            TagEditState snapshotPriorState = snapshot.priorState == TagEditState.Saved
                ? TagEditState.Saved : TagEditState.Idle;

            TagEditState previousState = _state;
            _state = TagEditState.Loading;
            _errorMessage = null;
            NotifyChanged();

            EagleItem fresh;
            try
            {
                string activeKey = await _gateway.GetActiveLibraryKeyAsync(cancellationToken).ConfigureAwait(true);
                ThrowIfCancelled(cancellationToken);
                if (!KeysEqual(activeKey, libraryKey))
                {
                    return RestoreBeginState(
                        previousState, TagBeginOutcome.Rejected, "当前活动素材库不是草稿所属素材库，未恢复草稿。", null, false);
                }

                fresh = await _gateway.GetItemAsync(itemId, cancellationToken).ConfigureAwait(true);
                ThrowIfCancelled(cancellationToken);
                activeKey = await _gateway.GetActiveLibraryKeyAsync(cancellationToken).ConfigureAwait(true);
                ThrowIfCancelled(cancellationToken);
                if (!KeysEqual(activeKey, libraryKey))
                {
                    return RestoreBeginState(
                        previousState, TagBeginOutcome.Rejected, "读取期间素材库已切换，未恢复草稿。", null, false);
                }
            }
            catch (OperationCanceledException)
            {
                return RestoreBeginState(previousState, TagBeginOutcome.Cancelled, "已取消恢复标签草稿。", null, false);
            }
            catch (Exception exception)
            {
                return RestoreBeginState(
                    previousState,
                    TagBeginOutcome.Failed,
                    "恢复草稿前无法读取最新标签：" + FormatExceptionMessage(exception),
                    null,
                    false);
            }

            if (fresh == null)
            {
                return RestoreBeginState(
                    previousState, TagBeginOutcome.Failed, "恢复草稿时 EAGLE 未返回该素材。", null, false);
            }
            if (!string.Equals(fresh.id, itemId, StringComparison.Ordinal))
            {
                return RestoreBeginState(
                    previousState, TagBeginOutcome.Failed, "恢复草稿时 EAGLE 返回了其他素材。", null, false);
            }
            if (fresh.isDeleted)
            {
                return RestoreBeginState(
                    previousState, TagBeginOutcome.Rejected, "该素材已被移到 EAGLE 回收站，无法恢复草稿。", fresh, false);
            }

            bool baselineChanged =
                fresh.lastModified != snapshotBaselineModified ||
                !TagRules.AreEquivalent(fresh.tags, snapshotBaseline);

            _libraryKey = libraryKey;
            _itemId = itemId;
            _itemName = !string.IsNullOrEmpty(fresh.name) ? fresh.name : snapshotName;
            _baselineTags = snapshotBaseline;
            _baselineLastModified = snapshotBaselineModified;
            _draftTags = snapshotDraft;
            _remoteItem = TagRules.CloneItem(fresh);
            _undoRecord = snapshotUndoRecord;
            _pendingKind = TagPendingWriteKind.None;
            _pendingDesiredTags = Array.Empty<string>();
            _pendingBeforeTags = Array.Empty<string>();
            _stateBeforeUndo = TagEditState.Idle;
            _detachedSnapshot = null;

            TagBeginOutcome outcome;
            if (snapshotPending)
            {
                _pendingKind = snapshotPendingUndo ? TagPendingWriteKind.Undo : TagPendingWriteKind.Save;
                _pendingDesiredTags = snapshotPendingDesired;
                _pendingBeforeTags = snapshotPendingBefore;
                _stateBeforeUndo = snapshotPendingUndo ? snapshotPriorState : TagEditState.Idle;
                _state = TagEditState.PendingConfirmation;
                _errorMessage = "已恢复待确认的写入。请先手动核对，不会自动重复写入。";
                outcome = TagBeginOutcome.PendingConfirmation;
            }
            else if (baselineChanged)
            {
                _state = TagEditState.Conflict;
                _errorMessage = "恢复草稿时发现 EAGLE 中的标签或修改时间已变化，草稿已保留，未自动覆盖。";
                outcome = TagBeginOutcome.Conflict;
            }
            else if (snapshotState == TagEditState.NotApplied)
            {
                _baselineTags = TagRules.Clone(fresh.tags);
                _baselineLastModified = fresh.lastModified;
                _state = TagEditState.NotApplied;
                _errorMessage = "已恢复待重试的草稿；上次写入未生效，可检查后手动再次保存。";
                outcome = TagBeginOutcome.NotApplied;
            }
            else
            {
                _baselineTags = TagRules.Clone(fresh.tags);
                _baselineLastModified = fresh.lastModified;
                _state = TagEditState.Editing;
                _errorMessage = null;
                outcome = TagBeginOutcome.Editing;
            }

            NotifyChanged();
            return new TagBeginResult(outcome, _state, TagRules.CloneItem(fresh), _errorMessage, baselineChanged);
        }

        // ---------------------------------------------------------------------
        // Draft editing
        // ---------------------------------------------------------------------

        public TagDraftEditResult AddDraft(string rawTag)
        {
            if (!CanMutateDraft(out string guardError))
                return FailDraftEdit(guardError);

            string candidate = rawTag == null ? string.Empty : rawTag.Trim();
            if (candidate.Length == 0)
                return FailDraftEdit("标签不能为空。");

            for (int i = 0; i < _draftTags.Length; i++)
            {
                if (string.Equals(_draftTags[i], candidate, StringComparison.OrdinalIgnoreCase))
                    return FailDraftEdit("该标签已经在列表里了。");
            }

            var updated = new string[_draftTags.Length + 1];
            Array.Copy(_draftTags, updated, _draftTags.Length);
            updated[_draftTags.Length] = candidate;
            _draftTags = updated;

            if (_state == TagEditState.Saved || _state == TagEditState.NotApplied)
                _state = TagEditState.Editing;
            _errorMessage = null;
            NotifyChanged();
            return new TagDraftEditResult(true, true, null, _draftTags);
        }

        public TagDraftEditResult RemoveDraft(string rawTag)
        {
            if (!CanMutateDraft(out string guardError))
                return FailDraftEdit(guardError);

            string candidate = rawTag == null ? string.Empty : rawTag.Trim();
            if (candidate.Length == 0)
                return FailDraftEdit("要移除的标签不能为空。");

            int found = -1;
            for (int i = 0; i < _draftTags.Length; i++)
            {
                if (string.Equals(_draftTags[i], candidate, StringComparison.OrdinalIgnoreCase))
                {
                    found = i;
                    break;
                }
            }
            if (found < 0)
                return FailDraftEdit("草稿中没有该标签。");

            return RemoveDraftAtCore(found);
        }

        public TagDraftEditResult RemoveDraftAt(int index)
        {
            if (!CanMutateDraft(out string guardError))
                return FailDraftEdit(guardError);
            if (index < 0 || index >= _draftTags.Length)
                return FailDraftEdit("标签索引无效。");
            return RemoveDraftAtCore(index);
        }

        private TagDraftEditResult RemoveDraftAtCore(int index)
        {
            var updated = new string[_draftTags.Length - 1];
            if (index > 0)
                Array.Copy(_draftTags, 0, updated, 0, index);
            if (index < _draftTags.Length - 1)
                Array.Copy(_draftTags, index + 1, updated, index, _draftTags.Length - index - 1);
            _draftTags = updated;

            if (_state == TagEditState.Saved || _state == TagEditState.NotApplied)
                _state = TagEditState.Editing;
            _errorMessage = null;
            NotifyChanged();
            return new TagDraftEditResult(true, true, null, _draftTags);
        }

        /// <summary>
        /// Discards the live draft and returns to Idle. Refused while busy, pending
        /// confirmation, or when there is no active draft. Retains the last UndoRecord.
        /// </summary>
        public bool Cancel()
        {
            if (IsBusy)
                return false;
            if (_state == TagEditState.PendingConfirmation)
            {
                _errorMessage = "写入结果尚未确认，不能直接取消；请先核对或暂存草稿。";
                NotifyChanged();
                return false;
            }
            if (_state == TagEditState.Idle)
                return false;

            bool wasDetached = _state == TagEditState.Detached;
            ClearActiveFields();
            if (wasDetached)
            {
                _undoRecord = null;
                _libraryKey = null;
            }
            _state = TagEditState.Idle;
            _errorMessage = null;
            NotifyChanged();
            return true;
        }

        // ---------------------------------------------------------------------
        // Conflict resolution (synchronous, never writes)
        // ---------------------------------------------------------------------

        /// <summary>
        /// Explicitly discards "my draft" and adopts the latest remote tags/version
        /// as both draft and baseline. Does not send a write.
        /// </summary>
        public bool ReloadLatest()
        {
            if (IsBusy || _state != TagEditState.Conflict)
                return false;
            if (!TryGetValidRemoteForConflict(out string error))
            {
                _errorMessage = error;
                NotifyChanged();
                return false;
            }

            ClearUndoForCurrentItem();
            _draftTags = TagRules.Clone(_remoteItem.tags);
            _baselineTags = TagRules.Clone(_remoteItem.tags);
            _baselineLastModified = _remoteItem.lastModified;
            _itemName = !string.IsNullOrEmpty(_remoteItem.name) ? _remoteItem.name : _itemName;
            _pendingKind = TagPendingWriteKind.None;
            _pendingDesiredTags = Array.Empty<string>();
            _pendingBeforeTags = Array.Empty<string>();
            _state = TagEditState.Editing;
            _errorMessage = null;
            NotifyChanged();
            return true;
        }

        /// <summary>
        /// Explicitly accepts the latest remote tags/version as the new baseline while
        /// keeping "my draft" unchanged. Does not send a write.
        /// </summary>
        public bool AcceptLatestBaselineKeepDraft()
        {
            if (IsBusy || _state != TagEditState.Conflict)
                return false;
            if (!TryGetValidRemoteForConflict(out string error))
            {
                _errorMessage = error;
                NotifyChanged();
                return false;
            }

            ClearUndoForCurrentItem();
            _baselineTags = TagRules.Clone(_remoteItem.tags);
            _baselineLastModified = _remoteItem.lastModified;
            _itemName = !string.IsNullOrEmpty(_remoteItem.name) ? _remoteItem.name : _itemName;
            _pendingKind = TagPendingWriteKind.None;
            _pendingDesiredTags = Array.Empty<string>();
            _pendingBeforeTags = Array.Empty<string>();
            _state = TagEditState.Editing;
            _errorMessage = null;
            NotifyChanged();
            return true;
        }

        // ---------------------------------------------------------------------
        // Save
        // ---------------------------------------------------------------------

        /// <summary>
        /// Preflights with GET (library, id, deletion, baseline), writes only the desired
        /// tags, then confirms via GET before creating an UndoRecord. Any error after the
        /// POST is dispatched becomes PendingConfirmation; this method never retries a
        /// POST automatically.
        /// </summary>
        public async Task<TagSaveResult> SaveAsync(CancellationToken cancellationToken = default(CancellationToken))
        {
            if (_isReconciling || _state == TagEditState.Loading || _state == TagEditState.Saving)
                return RejectSave("正在处理标签，请稍候。", TagSaveOutcome.Failed);
            if (_state == TagEditState.PendingConfirmation)
            {
                string pendingMessage = "保存结果尚未确认，请先调用 ReconcileAsync 核对，不能直接重复保存。";
                _errorMessage = pendingMessage;
                NotifyChanged();
                return MakeSaveResult(TagSaveOutcome.PendingConfirmation, TagRules.CloneItem(_remoteItem), pendingMessage, null, null);
            }
            if (_state == TagEditState.Conflict)
                return RejectSave("EAGLE 中的标签存在冲突，请先载入最新或接受最新基线，再手动保存。", TagSaveOutcome.Conflict);
            if (_state == TagEditState.Idle || _state == TagEditState.Detached)
                return RejectSave("当前没有可保存的标签草稿。", TagSaveOutcome.Rejected);

            if (TagRules.AreEquivalent(_draftTags, _baselineTags))
            {
                const string noChanges = "没有需要保存的标签更改。";
                _errorMessage = noChanges;
                NotifyChanged();
                return MakeSaveResult(TagSaveOutcome.NoChanges, TagRules.CloneItem(_remoteItem), noChanges, null, null);
            }
            if (_state != TagEditState.Editing && _state != TagEditState.NotApplied)
                return RejectSave("当前状态无法保存标签草稿。", TagSaveOutcome.Rejected);
            if (string.IsNullOrEmpty(_itemId) || string.IsNullOrEmpty(_libraryKey))
                return RejectSave("当前草稿缺少素材或素材库信息。", TagSaveOutcome.Rejected);
            if (cancellationToken.IsCancellationRequested)
            {
                return MakeSaveResult(
                    TagSaveOutcome.Cancelled, TagRules.CloneItem(_remoteItem), "保存已取消，未发送写入。", null, null);
            }

            TagEditState previousState = _state;
            string itemId = _itemId;
            string libraryKey = _libraryKey;
            string originalItemName = _itemName;
            string[] desired = TagRules.Clone(_draftTags);
            string[] baseline = TagRules.Clone(_baselineTags);
            long baselineModified = _baselineLastModified;

            _state = TagEditState.Saving;
            _errorMessage = null;
            NotifyChanged();

            EagleItem fresh;
            try
            {
                string activeKey = await _gateway.GetActiveLibraryKeyAsync(cancellationToken).ConfigureAwait(true);
                ThrowIfCancelled(cancellationToken);
                if (!KeysEqual(activeKey, libraryKey))
                {
                    TagEditSnapshot detached = DetachCore(
                        previousState,
                        "当前素材库已切换，保存未执行；草稿已按原素材库暂存。");
                    return MakeSaveResult(
                        TagSaveOutcome.Detached, null, _errorMessage, null, detached);
                }

                fresh = await _gateway.GetItemAsync(itemId, cancellationToken).ConfigureAwait(true);
                ThrowIfCancelled(cancellationToken);
                activeKey = await _gateway.GetActiveLibraryKeyAsync(cancellationToken).ConfigureAwait(true);
                ThrowIfCancelled(cancellationToken);
                if (!KeysEqual(activeKey, libraryKey))
                {
                    TagEditSnapshot detached = DetachCore(
                        previousState,
                        "保存前素材库已切换，保存未执行；草稿已按原素材库暂存。");
                    return MakeSaveResult(
                        TagSaveOutcome.Detached, null, _errorMessage, null, detached);
                }
            }
            catch (OperationCanceledException)
            {
                return RestorePreWriteSave(
                    previousState, TagSaveOutcome.Cancelled, "保存已取消，未发送写入。", null);
            }
            catch (Exception exception)
            {
                return RestorePreWriteSave(
                    previousState,
                    TagSaveOutcome.Failed,
                    "读取最新标签失败，保存未执行：" + FormatExceptionMessage(exception),
                    null);
            }

            if (fresh == null || !string.Equals(fresh.id, itemId, StringComparison.Ordinal))
            {
                return RestorePreWriteSave(
                    previousState, TagSaveOutcome.Failed, "EAGLE 返回的素材与正在保存的素材不一致，保存未执行。", fresh);
            }

            _remoteItem = TagRules.CloneItem(fresh);
            if (fresh.isDeleted)
            {
                _state = TagEditState.Conflict;
                _errorMessage = "该素材已被移到 EAGLE 回收站，无法保存标签；草稿已保留。";
                NotifyChanged();
                return MakeSaveResult(TagSaveOutcome.Conflict, TagRules.CloneItem(fresh), _errorMessage, null, null);
            }

            if (fresh.lastModified != baselineModified ||
                !TagRules.AreEquivalent(fresh.tags, baseline))
            {
                _state = TagEditState.Conflict;
                _errorMessage = "EAGLE 中此素材已被修改，保存未执行；当前草稿已保留。";
                NotifyChanged();
                return MakeSaveResult(TagSaveOutcome.Conflict, TagRules.CloneItem(fresh), _errorMessage, null, null);
            }

            if (cancellationToken.IsCancellationRequested)
            {
                return RestorePreWriteSave(
                    previousState, TagSaveOutcome.Cancelled, "保存已取消，未发送写入。", fresh);
            }

            // From this point onward the write may reach EAGLE. Preserve the intent
            // before calling the gateway so every failure can be reconciled.
            _pendingKind = TagPendingWriteKind.Save;
            _pendingDesiredTags = TagRules.Clone(desired);
            _pendingBeforeTags = TagRules.Clone(baseline);

            try
            {
                await _gateway.UpdateItemTagsAsync(itemId, TagRules.Clone(desired), cancellationToken).ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                return EnterPendingSave(
                    "保存写入已发出，但操作被取消或未收到成功响应。请先核对，勿重复保存。");
            }
            catch (Exception exception)
            {
                return EnterPendingSave(
                    "保存写入已发出，但未收到成功响应：" + FormatExceptionMessage(exception) +
                    " 请先核对，勿重复保存。");
            }

            EagleItem confirmed;
            string confirmActiveKey;
            try
            {
                confirmed = await _gateway.GetItemAsync(itemId, cancellationToken).ConfigureAwait(true);
                ThrowIfCancelled(cancellationToken);
                confirmActiveKey = await _gateway.GetActiveLibraryKeyAsync(cancellationToken).ConfigureAwait(true);
                ThrowIfCancelled(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return EnterPendingSave(
                    "EAGLE 已接受写入请求，但回读确认被取消。请先核对，勿重复保存。");
            }
            catch (Exception exception)
            {
                return EnterPendingSave(
                    "EAGLE 已接受写入请求，但回读确认失败：" + FormatExceptionMessage(exception) +
                    " 请先核对，勿重复保存。");
            }

            if (!KeysEqual(confirmActiveKey, libraryKey))
            {
                TagEditSnapshot detached = DetachCore(
                    TagEditState.PendingConfirmation,
                    "写入后素材库已切换，保存结果尚未确认；待确认信息已按原素材库暂存。");
                return MakeSaveResult(TagSaveOutcome.Detached, null, _errorMessage, null, detached);
            }

            if (confirmed == null || !string.Equals(confirmed.id, itemId, StringComparison.Ordinal))
            {
                return EnterPendingSave("回读确认返回的素材不一致，保存结果尚未确认。请先核对，勿重复保存。");
            }
            _remoteItem = TagRules.CloneItem(confirmed);
            if (confirmed.isDeleted)
            {
                return EnterPendingSave("回读确认显示素材已在回收站，无法确认保存。请先核对，勿重复保存。");
            }
            if (!TagRules.AreEquivalent(confirmed.tags, desired))
            {
                return EnterPendingSave(
                    "EAGLE 已接受写入请求，但回读标签与目标不一致，保存结果尚未确认。草稿已保留，请先核对，勿重复保存。");
            }

            _baselineTags = TagRules.Clone(desired);
            _baselineLastModified = confirmed.lastModified;
            _draftTags = TagRules.Clone(desired);
            _itemName = !string.IsNullOrEmpty(confirmed.name) ? confirmed.name : originalItemName;
            _undoRecord = new TagUndoRecord(
                libraryKey, itemId, _itemName, baseline, desired, confirmed.lastModified);
            _pendingKind = TagPendingWriteKind.None;
            _pendingDesiredTags = Array.Empty<string>();
            _pendingBeforeTags = Array.Empty<string>();
            _stateBeforeUndo = TagEditState.Idle;
            _state = TagEditState.Saved;
            _errorMessage = null;
            NotifyChanged();
            return MakeSaveResult(
                TagSaveOutcome.Saved,
                TagRules.CloneItem(confirmed),
                null,
                _undoRecord.Clone(),
                null);
        }

        // ---------------------------------------------------------------------
        // Reconcile after an uncertain write
        // ---------------------------------------------------------------------

        /// <summary>
        /// Only valid in PendingConfirmation. Reads (never writes) the current active
        /// library and item, then classifies the pending save/undo as applied, not
        /// applied, conflict, or detached if the library changed.
        /// </summary>
        public async Task<TagReconcileResult> ReconcileAsync(CancellationToken cancellationToken = default(CancellationToken))
        {
            if (_state != TagEditState.PendingConfirmation)
                return MakeReconcileResult(
                    TagReconcileOutcome.NotPending,
                    TagRules.CloneItem(_remoteItem),
                    "当前没有待确认的写入。",
                    null,
                    false,
                    false);
            if (_isReconciling)
                return MakeReconcileResult(
                    TagReconcileOutcome.Failed,
                    TagRules.CloneItem(_remoteItem),
                    "正在核对待确认的写入，请稍候。",
                    null,
                    false,
                    false);
            if (_pendingKind == TagPendingWriteKind.None || string.IsNullOrEmpty(_itemId) || string.IsNullOrEmpty(_libraryKey))
                return MakeReconcileResult(
                    TagReconcileOutcome.Failed,
                    TagRules.CloneItem(_remoteItem),
                    "待确认的写入信息不完整，无法核对。",
                    null,
                    false,
                    false);
            if (cancellationToken.IsCancellationRequested)
            {
                string cancelledMessage = "核对已取消，写入结果仍未确认；请稍后再次核对。";
                _errorMessage = cancelledMessage;
                NotifyChanged();
                return MakeReconcileResult(
                    TagReconcileOutcome.Cancelled, TagRules.CloneItem(_remoteItem), cancelledMessage, null, false, false);
            }

            TagPendingWriteKind pendingKind = _pendingKind;
            TagEditState pendingPriorState = _stateBeforeUndo;
            string itemId = _itemId;
            string libraryKey = _libraryKey;
            string[] desired = TagRules.Clone(_pendingDesiredTags);
            string[] before = TagRules.Clone(_pendingBeforeTags);

            _isReconciling = true;
            _errorMessage = null;
            NotifyChanged();

            EagleItem fresh;
            try
            {
                string activeKey = await _gateway.GetActiveLibraryKeyAsync(cancellationToken).ConfigureAwait(true);
                ThrowIfCancelled(cancellationToken);
                if (!KeysEqual(activeKey, libraryKey))
                {
                    _isReconciling = false;
                    TagEditSnapshot detached = DetachCore(
                        TagEditState.PendingConfirmation,
                        "当前素材库已切换，无法在原素材库核对；待确认的草稿已暂存。");
                    return MakeReconcileResult(
                        TagReconcileOutcome.Detached, null, _errorMessage, detached, false, false);
                }

                fresh = await _gateway.GetItemAsync(itemId, cancellationToken).ConfigureAwait(true);
                ThrowIfCancelled(cancellationToken);
                activeKey = await _gateway.GetActiveLibraryKeyAsync(cancellationToken).ConfigureAwait(true);
                ThrowIfCancelled(cancellationToken);
                if (!KeysEqual(activeKey, libraryKey))
                {
                    _isReconciling = false;
                    TagEditSnapshot detached = DetachCore(
                        TagEditState.PendingConfirmation,
                        "核对期间素材库已切换；待确认的草稿已按原素材库暂存。");
                    return MakeReconcileResult(
                        TagReconcileOutcome.Detached, null, _errorMessage, detached, false, false);
                }
            }
            catch (OperationCanceledException)
            {
                _isReconciling = false;
                _errorMessage = "核对已取消，写入结果仍未确认；请稍后再次核对。";
                NotifyChanged();
                return MakeReconcileResult(
                    TagReconcileOutcome.Cancelled, TagRules.CloneItem(_remoteItem), _errorMessage, null, false, false);
            }
            catch (Exception exception)
            {
                _isReconciling = false;
                _errorMessage = "核对失败，写入结果仍未确认：" + FormatExceptionMessage(exception) + " 请稍后再次核对。";
                NotifyChanged();
                return MakeReconcileResult(
                    TagReconcileOutcome.Failed, TagRules.CloneItem(_remoteItem), _errorMessage, null, false, false);
            }

            if (fresh == null || !string.Equals(fresh.id, itemId, StringComparison.Ordinal))
            {
                _isReconciling = false;
                _errorMessage = "核对返回的素材与待确认条目不一致，写入结果仍未确认。";
                NotifyChanged();
                return MakeReconcileResult(
                    TagReconcileOutcome.Failed, TagRules.CloneItem(_remoteItem), _errorMessage, null, false, false);
            }

            _remoteItem = TagRules.CloneItem(fresh);
            if (fresh.isDeleted)
            {
                _isReconciling = false;
                ClearPending();
                if (_undoRecord != null && string.Equals(_undoRecord.itemId, itemId, StringComparison.Ordinal))
                    _undoRecord = null;
                _state = TagEditState.Conflict;
                _errorMessage = "核对发现该素材已被移到 EAGLE 回收站，无法完成保存。";
                NotifyChanged();
                return MakeReconcileResult(
                    TagReconcileOutcome.Conflict, TagRules.CloneItem(fresh), _errorMessage, null, false, false);
            }

            if (pendingKind == TagPendingWriteKind.Save)
            {
                if (TagRules.AreEquivalent(fresh.tags, desired))
                {
                    _baselineTags = TagRules.Clone(desired);
                    _baselineLastModified = fresh.lastModified;
                    _draftTags = TagRules.Clone(desired);
                    _itemName = !string.IsNullOrEmpty(fresh.name) ? fresh.name : _itemName;
                    _undoRecord = new TagUndoRecord(
                        libraryKey, itemId, _itemName, before, desired, fresh.lastModified);
                    ClearPending();
                    _state = TagEditState.Saved;
                    _errorMessage = null;
                    _isReconciling = false;
                    NotifyChanged();
                    return MakeReconcileResult(
                        TagReconcileOutcome.Saved,
                        TagRules.CloneItem(fresh),
                        null,
                        null,
                        false,
                        false);
                }

                if (TagRules.AreEquivalent(fresh.tags, before))
                {
                    // The write was confirmed not applied. Adopt the freshly read version
                    // as baseline while keeping the user's draft, so an explicit retry can
                    // pass the next preflight.
                    _baselineTags = TagRules.Clone(fresh.tags);
                    _baselineLastModified = fresh.lastModified;
                    _itemName = !string.IsNullOrEmpty(fresh.name) ? fresh.name : _itemName;
                    ClearPending();
                    _state = TagEditState.NotApplied;
                    _errorMessage = "已确认上次写入未生效，草稿已保留；可检查后手动再次保存。";
                    _isReconciling = false;
                    NotifyChanged();
                    return MakeReconcileResult(
                        TagReconcileOutcome.NotApplied,
                        TagRules.CloneItem(fresh),
                        _errorMessage,
                        null,
                        true,
                        false);
                }

                if (_undoRecord != null && string.Equals(_undoRecord.itemId, itemId, StringComparison.Ordinal))
                    _undoRecord = null;
                ClearPending();
                _state = TagEditState.Conflict;
                _errorMessage = "核对发现 EAGLE 中的标签既不是保存目标也不是原基线，草稿已保留并进入冲突。";
                _isReconciling = false;
                NotifyChanged();
                return MakeReconcileResult(
                    TagReconcileOutcome.Conflict, TagRules.CloneItem(fresh), _errorMessage, null, false, false);
            }

            // Pending undo confirmation.
            if (TagRules.AreEquivalent(fresh.tags, desired))
            {
                ClearPending();
                _undoRecord = null;
                ClearActiveFields();
                _state = TagEditState.Idle;
                _errorMessage = null;
                _isReconciling = false;
                NotifyChanged();
                return MakeReconcileResult(
                    TagReconcileOutcome.Undone, TagRules.CloneItem(fresh), null, null, false, true);
            }

            if (TagRules.AreEquivalent(fresh.tags, before))
            {
                ClearPending();
                _state = pendingPriorState == TagEditState.Saved ? TagEditState.Saved : TagEditState.Idle;
                if (_state == TagEditState.Saved)
                {
                    _baselineTags = TagRules.Clone(fresh.tags);
                    _draftTags = TagRules.Clone(fresh.tags);
                    _baselineLastModified = fresh.lastModified;
                    _itemName = !string.IsNullOrEmpty(fresh.name) ? fresh.name : _itemName;
                }
                _errorMessage = "已确认撤销未生效，标签仍为上次保存后的内容；可稍后手动再次撤销。";
                _isReconciling = false;
                NotifyChanged();
                return MakeReconcileResult(
                    TagReconcileOutcome.UndoNotApplied, TagRules.CloneItem(fresh), _errorMessage, null, false, false);
            }

            ClearPending();
            _undoRecord = null;
            ClearActiveFields();
            _state = TagEditState.Idle;
            _errorMessage = "核对发现 EAGLE 中的标签既不是撤销目标也不是保存后的内容，无法撤销。";
            _isReconciling = false;
            NotifyChanged();
            return MakeReconcileResult(
                TagReconcileOutcome.Conflict, TagRules.CloneItem(fresh), _errorMessage, null, false, true);
        }

        // ---------------------------------------------------------------------
        // Undo the last verified save
        // ---------------------------------------------------------------------

        /// <summary>
        /// Reverts the last verified save for itemId. Requires no active draft (Idle or
        /// clean Saved), a matching UndoRecord and the original library. Full tag-set
        /// equality with afterTags is required regardless of lastModified; a timestamp
        /// change alone does not block undo. Clears UndoRecord on success/already restored.
        /// </summary>
        public async Task<TagUndoResult> UndoLastSaveAsync(
            string itemId,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            if (IsBusy)
                return RejectUndo("正在处理标签，请稍候。");
            if (_state == TagEditState.PendingConfirmation)
                return RejectUndo("存在尚未确认的写入，请先核对后再撤销。");
            if (_state == TagEditState.Conflict || _state == TagEditState.Editing || _state == TagEditState.NotApplied)
                return RejectUndo("当前有未结束的标签草稿，请先保存或取消后再撤销上次保存。");
            if (_state != TagEditState.Idle && _state != TagEditState.Saved)
                return RejectUndo("当前状态无法撤销标签保存。");
            if (_undoRecord == null)
                return RejectUndo("没有可撤销的标签保存。");
            if (string.IsNullOrWhiteSpace(itemId) ||
                !string.Equals(_undoRecord.itemId, itemId, StringComparison.Ordinal))
            {
                return RejectUndo("只能撤销该素材自己的上次标签保存。");
            }
            if (string.IsNullOrEmpty(_libraryKey) ||
                !string.Equals(_undoRecord.libraryKey, _libraryKey, StringComparison.Ordinal))
            {
                _undoRecord = null;
                return RejectUndo("撤销记录的素材库与当前会话不一致。");
            }
            if (cancellationToken.IsCancellationRequested)
            {
                return MakeUndoResult(
                    TagUndoOutcome.Cancelled, TagRules.CloneItem(_remoteItem), "撤销已取消，未发送写入。", false, null);
            }

            TagUndoRecord undo = _undoRecord.Clone();
            string libraryKey = _libraryKey;
            TagEditState previousState = _state;
            // Cancel() clears the live edit context while deliberately retaining
            // the last UndoRecord. Rehydrate that context before an undo can enter
            // PendingConfirmation so its snapshot remains resumable and reconcilable.
            _itemId = undo.itemId;
            _itemName = undo.itemName ?? string.Empty;
            _libraryKey = undo.libraryKey;
            _draftTags = TagRules.Clone(undo.afterTags);
            _baselineTags = TagRules.Clone(undo.afterTags);
            _baselineLastModified = undo.afterLastModified;
            _stateBeforeUndo = previousState;
            _state = TagEditState.Saving;
            _errorMessage = null;
            NotifyChanged();

            EagleItem fresh;
            try
            {
                string activeKey = await _gateway.GetActiveLibraryKeyAsync(cancellationToken).ConfigureAwait(true);
                ThrowIfCancelled(cancellationToken);
                if (!KeysEqual(activeKey, libraryKey))
                    return AbortUndoForLibraryChange();

                fresh = await _gateway.GetItemAsync(itemId, cancellationToken).ConfigureAwait(true);
                ThrowIfCancelled(cancellationToken);
                activeKey = await _gateway.GetActiveLibraryKeyAsync(cancellationToken).ConfigureAwait(true);
                ThrowIfCancelled(cancellationToken);
                if (!KeysEqual(activeKey, libraryKey))
                    return AbortUndoForLibraryChange();
            }
            catch (OperationCanceledException)
            {
                return RestoreUndoState(
                    previousState, TagUndoOutcome.Cancelled, "撤销已取消，未发送写入。");
            }
            catch (Exception exception)
            {
                return RestoreUndoState(
                    previousState,
                    TagUndoOutcome.Failed,
                    "无法读取最新标签，撤销未执行：" + FormatExceptionMessage(exception));
            }

            if (fresh == null || !string.Equals(fresh.id, itemId, StringComparison.Ordinal))
            {
                return RestoreUndoState(
                    previousState, TagUndoOutcome.Failed, "EAGLE 返回的素材与撤销记录不一致，撤销未执行。");
            }

            _remoteItem = TagRules.CloneItem(fresh);
            if (fresh.isDeleted)
            {
                _undoRecord = null;
                ClearActiveFields();
                _state = TagEditState.Idle;
                _errorMessage = "无法撤销：该素材已被移到 EAGLE 回收站。";
                NotifyChanged();
                return MakeUndoResult(
                    TagUndoOutcome.Rejected, TagRules.CloneItem(fresh), _errorMessage, true, null);
            }

            if (TagRules.AreEquivalent(fresh.tags, undo.beforeTags))
            {
                _undoRecord = null;
                ClearActiveFields();
                _state = TagEditState.Idle;
                _errorMessage = null;
                NotifyChanged();
                return MakeUndoResult(
                    TagUndoOutcome.AlreadyRestored, TagRules.CloneItem(fresh), null, true, null);
            }

            if (!TagRules.AreEquivalent(fresh.tags, undo.afterTags))
            {
                _undoRecord = null;
                ClearActiveFields();
                _state = TagEditState.Idle;
                _errorMessage = "无法撤销：EAGLE 中该素材的标签已不是上次保存后的内容。";
                NotifyChanged();
                return MakeUndoResult(
                    TagUndoOutcome.Conflict, TagRules.CloneItem(fresh), _errorMessage, true, null);
            }

            if (cancellationToken.IsCancellationRequested)
            {
                return RestoreUndoState(
                    previousState, TagUndoOutcome.Cancelled, "撤销已取消，未发送写入。");
            }

            _pendingKind = TagPendingWriteKind.Undo;
            _pendingDesiredTags = TagRules.Clone(undo.beforeTags);
            _pendingBeforeTags = TagRules.Clone(undo.afterTags);

            try
            {
                await _gateway.UpdateItemTagsAsync(itemId, TagRules.Clone(undo.beforeTags), cancellationToken).ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                return EnterPendingUndo(
                    previousState, "撤销写入已发出，但操作被取消或未收到成功响应。请先核对，勿重复撤销。");
            }
            catch (Exception exception)
            {
                return EnterPendingUndo(
                    previousState,
                    "撤销写入已发出，但未收到成功响应：" + FormatExceptionMessage(exception) +
                    " 请先核对，勿重复撤销。");
            }

            EagleItem confirmed;
            string confirmActiveKey;
            try
            {
                confirmed = await _gateway.GetItemAsync(itemId, cancellationToken).ConfigureAwait(true);
                ThrowIfCancelled(cancellationToken);
                confirmActiveKey = await _gateway.GetActiveLibraryKeyAsync(cancellationToken).ConfigureAwait(true);
                ThrowIfCancelled(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return EnterPendingUndo(
                    previousState, "撤销写入请求已返回，但回读确认被取消。请先核对，勿重复撤销。");
            }
            catch (Exception exception)
            {
                return EnterPendingUndo(
                    previousState,
                    "撤销写入请求已返回，但回读确认失败：" + FormatExceptionMessage(exception) +
                    " 请先核对，勿重复撤销。");
            }

            if (!KeysEqual(confirmActiveKey, libraryKey))
            {
                TagEditSnapshot detached = DetachCore(
                    TagEditState.PendingConfirmation,
                    "撤销写入后素材库已切换，结果尚未确认；待确认信息已按原素材库暂存。");
                return MakeUndoResult(
                    TagUndoOutcome.Detached, null, _errorMessage, false, detached);
            }

            if (confirmed == null || !string.Equals(confirmed.id, itemId, StringComparison.Ordinal))
            {
                return EnterPendingUndo(
                    previousState, "撤销回读确认返回的素材不一致，结果尚未确认。请先核对，勿重复撤销。");
            }

            _remoteItem = TagRules.CloneItem(confirmed);
            if (confirmed.isDeleted)
            {
                ClearPending();
                _undoRecord = null;
                ClearActiveFields();
                _state = TagEditState.Idle;
                _errorMessage = "撤销未完成：回读确认显示素材已在 EAGLE 回收站。";
                NotifyChanged();
                return MakeUndoResult(
                    TagUndoOutcome.Conflict, TagRules.CloneItem(confirmed), _errorMessage, true, null);
            }

            if (TagRules.AreEquivalent(confirmed.tags, undo.beforeTags))
            {
                ClearPending();
                _undoRecord = null;
                ClearActiveFields();
                _state = TagEditState.Idle;
                _errorMessage = null;
                NotifyChanged();
                return MakeUndoResult(
                    TagUndoOutcome.Undone, TagRules.CloneItem(confirmed), null, true, null);
            }

            if (TagRules.AreEquivalent(confirmed.tags, undo.afterTags))
            {
                ClearPending();
                _state = previousState;
                if (_state == TagEditState.Saved)
                {
                    _baselineTags = TagRules.Clone(confirmed.tags);
                    _draftTags = TagRules.Clone(confirmed.tags);
                    _baselineLastModified = confirmed.lastModified;
                    _itemName = !string.IsNullOrEmpty(confirmed.name) ? confirmed.name : _itemName;
                }
                _errorMessage = "EAGLE 未应用这次撤销，标签仍为上次保存后的内容；可稍后手动再次撤销。";
                NotifyChanged();
                return MakeUndoResult(
                    TagUndoOutcome.NotApplied, TagRules.CloneItem(confirmed), _errorMessage, false, null);
            }

            ClearPending();
            _undoRecord = null;
            ClearActiveFields();
            _state = TagEditState.Idle;
            _errorMessage = "撤销未确认：EAGLE 中的标签已是其他内容，无法继续撤销。";
            NotifyChanged();
            return MakeUndoResult(
                TagUndoOutcome.Conflict, TagRules.CloneItem(confirmed), _errorMessage, true, null);
        }

        // ---------------------------------------------------------------------
        // Export / Detach
        // ---------------------------------------------------------------------

        /// <summary>
        /// Exports the current live draft/pending state without sending any request.
        /// Returns null when Idle, cleanly detached, or while an async operation is busy.
        /// </summary>
        public TagEditSnapshot ExportState()
        {
            if (_state == TagEditState.Detached)
                return _detachedSnapshot == null ? null : _detachedSnapshot.Clone();
            if (_isReconciling || _state == TagEditState.Loading || _state == TagEditState.Saving ||
                _state == TagEditState.Idle)
            {
                return null;
            }
            return BuildSnapshot();
        }

        /// <summary>
        /// Called when the caller's active library changed. If a draft, conflict, or
        /// pending confirmation is live, returns a detached snapshot bound to the old
        /// libraryKey and does not contact the new library. While busy this returns null;
        /// the in-flight method detects the library change at its next key check and
        /// returns the detached snapshot in its own result.
        /// </summary>
        public TagEditSnapshot DetachForLibraryChange()
        {
            if (_state == TagEditState.Detached)
                return _detachedSnapshot == null ? null : _detachedSnapshot.Clone();
            if (_isReconciling || _state == TagEditState.Loading || _state == TagEditState.Saving)
                return null;

            if (_state == TagEditState.Editing ||
                _state == TagEditState.Conflict ||
                _state == TagEditState.NotApplied ||
                _state == TagEditState.PendingConfirmation)
            {
                return DetachCore(
                    _state,
                    "素材库已切换，草稿已按原素材库暂存；尚未写入新素材库。");
            }

            // Idle or clean Saved: nothing unsaved to carry over. Invalidate any old undo
            // because it belongs to the library being left.
            _undoRecord = null;
            ClearActiveFields();
            _libraryKey = null;
            _state = TagEditState.Idle;
            _errorMessage = null;
            NotifyChanged();
            return null;
        }

        // ---------------------------------------------------------------------
        // Internal helpers
        // ---------------------------------------------------------------------

        private bool CanMutateDraft(out string error)
        {
            if (_isReconciling || _state == TagEditState.Loading || _state == TagEditState.Saving)
            {
                error = "正在处理标签，暂不能修改草稿。";
                return false;
            }
            if (_state == TagEditState.PendingConfirmation)
            {
                error = "保存结果尚未确认，请先核对待确认写入，暂不能修改草稿。";
                return false;
            }
            if (_state == TagEditState.Idle || _state == TagEditState.Detached)
            {
                error = "当前没有正在编辑的标签草稿。";
                return false;
            }
            error = null;
            return true;
        }

        private TagDraftEditResult FailDraftEdit(string error)
        {
            _errorMessage = error;
            NotifyChanged();
            return new TagDraftEditResult(false, false, error, _draftTags);
        }

        private bool TryGetValidRemoteForConflict(out string error)
        {
            if (_remoteItem == null)
            {
                error = "没有可用于解决冲突的最新标签。";
                return false;
            }
            if (!string.Equals(_remoteItem.id, _itemId, StringComparison.Ordinal))
            {
                error = "最新素材与当前草稿不是同一素材。";
                return false;
            }
            if (_remoteItem.isDeleted)
            {
                error = "该素材已被移到 EAGLE 回收站，无法采用其最新标签；请取消草稿。";
                return false;
            }
            error = null;
            return true;
        }

        private TagBeginResult RejectBegin(string error)
        {
            return new TagBeginResult(TagBeginOutcome.Rejected, _state, null, error, false);
        }

        private TagBeginResult CompleteCancelledBegin(string message)
        {
            _errorMessage = message;
            NotifyChanged();
            return new TagBeginResult(TagBeginOutcome.Cancelled, _state, null, message, false);
        }

        private TagBeginResult RestoreBeginState(
            TagEditState previousState,
            TagBeginOutcome outcome,
            string error,
            EagleItem item,
            bool changed)
        {
            _state = previousState;
            _errorMessage = error;
            NotifyChanged();
            return new TagBeginResult(outcome, _state, TagRules.CloneItem(item), error, changed);
        }

        private TagSaveResult RejectSave(string error, TagSaveOutcome outcome)
        {
            _errorMessage = error;
            NotifyChanged();
            return MakeSaveResult(outcome, TagRules.CloneItem(_remoteItem), error, null, null);
        }

        private TagSaveResult MakeSaveResult(
            TagSaveOutcome outcome,
            EagleItem item,
            string error,
            TagUndoRecord undoRecord,
            TagEditSnapshot snapshot)
        {
            return new TagSaveResult(outcome, _state, item, error, undoRecord, snapshot);
        }

        private TagSaveResult RestorePreWriteSave(
            TagEditState previousState,
            TagSaveOutcome outcome,
            string error,
            EagleItem item)
        {
            _state = previousState;
            _errorMessage = error;
            NotifyChanged();
            return MakeSaveResult(outcome, TagRules.CloneItem(item), error, null, null);
        }

        private TagSaveResult EnterPendingSave(string message)
        {
            _state = TagEditState.PendingConfirmation;
            _errorMessage = message;
            NotifyChanged();
            return MakeSaveResult(
                TagSaveOutcome.PendingConfirmation,
                TagRules.CloneItem(_remoteItem),
                message,
                null,
                null);
        }

        private TagReconcileResult MakeReconcileResult(
            TagReconcileOutcome outcome,
            EagleItem item,
            string error,
            TagEditSnapshot snapshot,
            bool isRetryable,
            bool undoCleared)
        {
            return new TagReconcileResult(
                outcome,
                _state,
                item,
                error,
                _undoRecord,
                snapshot,
                isRetryable,
                undoCleared);
        }

        private TagUndoResult MakeUndoResult(
            TagUndoOutcome outcome,
            EagleItem item,
            string error,
            bool undoCleared,
            TagEditSnapshot snapshot)
        {
            return new TagUndoResult(outcome, _state, item, error, undoCleared, snapshot);
        }

        private TagUndoResult RejectUndo(string error)
        {
            return new TagUndoResult(TagUndoOutcome.Rejected, _state, null, error, false, null);
        }

        private TagUndoResult RestoreUndoState(TagEditState previousState, TagUndoOutcome outcome, string error)
        {
            _state = previousState;
            _errorMessage = error;
            NotifyChanged();
            return MakeUndoResult(outcome, TagRules.CloneItem(_remoteItem), error, false, null);
        }

        private TagUndoResult AbortUndoForLibraryChange()
        {
            EagleItem lastRemote = TagRules.CloneItem(_remoteItem);
            _undoRecord = null;
            ClearActiveFields();
            _state = TagEditState.Idle;
            _errorMessage = "素材库已切换，撤销已取消，未发送写入。";
            NotifyChanged();
            return MakeUndoResult(TagUndoOutcome.Rejected, lastRemote, _errorMessage, true, null);
        }

        private TagUndoResult EnterPendingUndo(TagEditState previousState, string message)
        {
            _stateBeforeUndo = previousState;
            _state = TagEditState.PendingConfirmation;
            _errorMessage = message;
            NotifyChanged();
            return MakeUndoResult(
                TagUndoOutcome.PendingConfirmation,
                TagRules.CloneItem(_remoteItem),
                message,
                false,
                null);
        }

        private TagEditSnapshot BuildSnapshot()
        {
            var snapshot = new TagEditSnapshot();
            snapshot.version = TagEditSnapshot.CurrentVersion;
            snapshot.libraryKey = _libraryKey ?? string.Empty;
            snapshot.itemId = _itemId ?? string.Empty;
            snapshot.itemName = _itemName ?? string.Empty;
            snapshot.state = _state;
            snapshot.draftTags = TagRules.Clone(_draftTags);
            snapshot.baselineTags = TagRules.Clone(_baselineTags);
            snapshot.baselineLastModified = _baselineLastModified;
            snapshot.hasPendingWrite = _pendingKind != TagPendingWriteKind.None;
            snapshot.pendingWriteIsUndo = _pendingKind == TagPendingWriteKind.Undo;
            snapshot.pendingDesiredTags = TagRules.Clone(_pendingDesiredTags);
            snapshot.pendingBeforeTags = TagRules.Clone(_pendingBeforeTags);
            snapshot.undoRecord = _undoRecord == null ? null : _undoRecord.Clone();
            snapshot.priorState = _pendingKind == TagPendingWriteKind.Undo ? _stateBeforeUndo : TagEditState.Idle;
            return snapshot;
        }

        private TagEditSnapshot DetachCore(TagEditState logicalState, string message)
        {
            if (_state == TagEditState.Detached)
                return _detachedSnapshot == null ? null : _detachedSnapshot.Clone();

            TagEditSnapshot snapshot = BuildSnapshot();
            if (_pendingKind != TagPendingWriteKind.None)
            {
                snapshot.state = TagEditState.PendingConfirmation;
                snapshot.priorState = _pendingKind == TagPendingWriteKind.Undo
                    ? _stateBeforeUndo
                    : TagEditState.Idle;
            }
            else
            {
                snapshot.state = logicalState;
                snapshot.priorState = TagEditState.Idle;
            }

            _detachedSnapshot = snapshot.Clone();
            _undoRecord = null;
            _state = TagEditState.Detached;
            _errorMessage = message;
            NotifyChanged();
            return snapshot.Clone();
        }

        private void ClearActiveFields()
        {
            _itemId = null;
            _itemName = string.Empty;
            _baselineTags = Array.Empty<string>();
            _baselineLastModified = 0L;
            _draftTags = Array.Empty<string>();
            _remoteItem = null;
            _pendingKind = TagPendingWriteKind.None;
            _pendingDesiredTags = Array.Empty<string>();
            _pendingBeforeTags = Array.Empty<string>();
            _stateBeforeUndo = TagEditState.Idle;
            _detachedSnapshot = null;
        }

        private void ClearPending()
        {
            _pendingKind = TagPendingWriteKind.None;
            _pendingDesiredTags = Array.Empty<string>();
            _pendingBeforeTags = Array.Empty<string>();
            _stateBeforeUndo = TagEditState.Idle;
        }

        private void ClearUndoForCurrentItem()
        {
            if (_undoRecord != null &&
                string.Equals(_undoRecord.itemId, _itemId, StringComparison.Ordinal))
            {
                _undoRecord = null;
            }
        }

        private void NotifyChanged()
        {
            EventHandler handler = Changed;
            if (handler != null)
                handler(this, EventArgs.Empty);
        }

        private static bool KeysEqual(string left, string right)
        {
            return string.Equals(left, right, StringComparison.Ordinal);
        }

        private static void ThrowIfCancelled(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
                throw new OperationCanceledException(cancellationToken);
        }

        private static string FormatExceptionMessage(Exception exception)
        {
            if (exception is OperationCanceledException)
                return "操作已取消。";
            if (exception == null || string.IsNullOrWhiteSpace(exception.Message))
                return "未知错误。";
            return exception.Message;
        }
    }
}
