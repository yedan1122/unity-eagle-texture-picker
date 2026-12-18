using System;
using System.IO;
using System.Threading.Tasks;
using Xunit;
using Yedan.EagleTexturePicker;

namespace EagleTexturePicker.TagCoreTests
{
    public sealed class SessionUndoTests
    {
        private static async Task<TagEditSession> SaveOneChangeAsync(
            FakeTagGateway gateway,
            string libraryKey = SessionTestKit.LibA)
        {
            EagleItem item = gateway.ReadStored(SessionTestKit.ItemId);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item, libraryKey);
            TagDraftEditResult added = session.AddDraft("B");
            Assert.True(added.Succeeded);
            TagSaveResult saved = await session.SaveAsync();
            Assert.Equal(TagSaveOutcome.Saved, saved.Outcome);
            Assert.Equal(TagEditState.Saved, session.State);
            return session;
        }

        [Fact]
        public async Task Undo_RequiresRecordAndMatchingItem_OtherwiseRejectedWithoutGatewayCalls()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway emptyGateway = SessionTestKit.GatewayWith(item);
            var emptySession = new TagEditSession(emptyGateway);

            TagUndoResult noRecord = await emptySession.UndoLastSaveAsync("item-1");

            Assert.Equal(TagUndoOutcome.Rejected, noRecord.Outcome);
            Assert.False(noRecord.UndoCleared);
            Assert.Empty(emptyGateway.Calls);
            Assert.Equal(0, emptyGateway.UpdateCallCount);

            FakeTagGateway gateway = SessionTestKit.GatewayWith(SessionTestKit.Item("A"));
            TagEditSession session = await SaveOneChangeAsync(gateway);
            gateway.Calls.Clear();

            TagUndoResult otherItem = await session.UndoLastSaveAsync("item-2");

            Assert.Equal(TagUndoOutcome.Rejected, otherItem.Outcome);
            Assert.Empty(gateway.Calls);
            Assert.Equal(1, gateway.UpdateCallCount);
            Assert.NotNull(session.UndoRecord);
            Assert.Equal(TagEditState.Saved, session.State);
            Assert.Contains("只能撤销该素材", otherItem.Error);

            TagUndoResult blankItem = await session.UndoLastSaveAsync(" ");
            Assert.Equal(TagUndoOutcome.Rejected, blankItem.Outcome);
            Assert.Empty(gateway.Calls);
            Assert.NotNull(session.UndoRecord);
        }

        [Fact]
        public async Task Undo_Success_PostsBeforeTagsConfirmsReadbackClearsUndoAndCannotRunTwice()
        {
            FakeTagGateway gateway = SessionTestKit.GatewayWith(SessionTestKit.Item("A"));
            TagEditSession session = await SaveOneChangeAsync(gateway);
            Assert.Equal(101L, gateway.ReadStored("item-1").lastModified);
            gateway.Calls.Clear();

            TagUndoResult result = await session.UndoLastSaveAsync("item-1");

            Assert.Equal(TagUndoOutcome.Undone, result.Outcome);
            Assert.Equal(TagEditState.Idle, result.State);
            Assert.Equal(TagEditState.Idle, session.State);
            Assert.True(result.UndoCleared);
            Assert.Null(result.Error);
            Assert.Null(session.UndoRecord);
            Assert.Null(result.DetachedSnapshot);
            Assert.Equal(new[] { "A" }, result.Item.tags);
            Assert.Equal(102L, result.Item.lastModified);
            Assert.Equal(new[] { "A" }, gateway.ReadStored("item-1").tags);
            Assert.Equal(2, gateway.UpdateCallCount);
            Assert.Equal(2, gateway.Writes.Count);
            Assert.Equal(new[] { "A" }, gateway.Writes[1].Tags);
            Assert.Equal(
                new[]
                {
                    "key:library-A", "get:item-1", "key:library-A", "post:item-1=[A]",
                    "get:item-1", "key:library-A"
                },
                gateway.Calls);
            Assert.False(session.IsDirty);
            Assert.Empty(session.DraftTags);
            Assert.Empty(session.BaselineTags);

            int callsAfterUndo = gateway.Calls.Count;
            TagUndoResult second = await session.UndoLastSaveAsync("item-1");
            Assert.Equal(TagUndoOutcome.Rejected, second.Outcome);
            Assert.Contains("没有可撤销", second.Error);
            Assert.Equal(callsAfterUndo, gateway.Calls.Count);
            Assert.Equal(2, gateway.UpdateCallCount);
        }

        [Fact]
        public async Task Undo_RejectsWhenTagsChangedEvenIfLastModifiedStillEqualsAfterLastModified()
        {
            FakeTagGateway gateway = SessionTestKit.GatewayWith(SessionTestKit.Item("A"));
            TagEditSession session = await SaveOneChangeAsync(gateway);
            TagUndoRecord savedUndo = session.UndoRecord;
            Assert.Equal(101L, savedUndo.afterLastModified);
            // Same timestamp as the saved version, but a different tag set.
            gateway.Put(SessionTestKit.Item("item-1", 101L, "A", "C"));
            gateway.Calls.Clear();

            TagUndoResult result = await session.UndoLastSaveAsync("item-1");

            Assert.Equal(TagUndoOutcome.Conflict, result.Outcome);
            Assert.Equal(TagEditState.Idle, session.State);
            Assert.True(result.UndoCleared);
            Assert.Null(session.UndoRecord);
            Assert.Contains("不是上次保存后的内容", result.Error);
            Assert.Equal(new[] { "A", "C" }, result.Item.tags);
            Assert.Equal(1, gateway.UpdateCallCount);
            Assert.Equal(
                new[] { "key:library-A", "get:item-1", "key:library-A" },
                gateway.Calls);
            Assert.Equal(new[] { "A", "C" }, gateway.ReadStored("item-1").tags);
            Assert.Empty(session.DraftTags);

            TagUndoResult again = await session.UndoLastSaveAsync("item-1");
            Assert.Equal(TagUndoOutcome.Rejected, again.Outcome);
            Assert.Equal(3, gateway.Calls.Count);
        }

        [Fact]
        public async Task Undo_AllowsLastModifiedChangeWhenFullTagSetStillEqualsAfterTags()
        {
            FakeTagGateway gateway = SessionTestKit.GatewayWith(SessionTestKit.Item("A"));
            TagEditSession session = await SaveOneChangeAsync(gateway);
            // Different timestamp, different order/casing/duplicates, same tag set.
            gateway.Put(SessionTestKit.Item("item-1", 555L, " b ", "a", "B"));
            gateway.Calls.Clear();

            TagUndoResult result = await session.UndoLastSaveAsync("item-1");

            Assert.Equal(TagUndoOutcome.Undone, result.Outcome);
            Assert.Equal(TagEditState.Idle, session.State);
            Assert.True(result.UndoCleared);
            Assert.Null(session.UndoRecord);
            Assert.Equal(2, gateway.UpdateCallCount);
            Assert.Equal(new[] { "A" }, gateway.Writes[1].Tags);
            Assert.Equal(new[] { "A" }, gateway.ReadStored("item-1").tags);
            Assert.Equal(556L, gateway.ReadStored("item-1").lastModified);
            Assert.Contains("post:item-1=[A]", gateway.Calls);
        }

        [Fact]
        public async Task Undo_WhenCurrentAlreadyEqualsBefore_ClearsUndoWithoutPost()
        {
            FakeTagGateway gateway = SessionTestKit.GatewayWith(SessionTestKit.Item("A"));
            TagEditSession session = await SaveOneChangeAsync(gateway);
            gateway.Put(SessionTestKit.Item("item-1", 777L, " a "));
            gateway.Calls.Clear();

            TagUndoResult result = await session.UndoLastSaveAsync("item-1");

            Assert.Equal(TagUndoOutcome.AlreadyRestored, result.Outcome);
            Assert.True(result.UndoCleared);
            Assert.Equal(TagEditState.Idle, session.State);
            Assert.Null(session.UndoRecord);
            Assert.Equal(1, gateway.UpdateCallCount);
            Assert.Equal(new[] { "key:library-A", "get:item-1", "key:library-A" }, gateway.Calls);
            Assert.Equal(new[] { "a" }, result.Item.tags);
            Assert.True(TagRules.AreEquivalent(new[] { "A" }, result.Item.tags));
            Assert.Equal(777L, result.Item.lastModified);

            TagUndoResult again = await session.UndoLastSaveAsync("item-1");
            Assert.Equal(TagUndoOutcome.Rejected, again.Outcome);
            Assert.Equal(3, gateway.Calls.Count);
            Assert.Equal(1, gateway.UpdateCallCount);
        }

        [Fact]
        public async Task Undo_WhenItemDeleted_RejectsWithoutPostClearsUndoAndReturnsIdle()
        {
            FakeTagGateway gateway = SessionTestKit.GatewayWith(SessionTestKit.Item("A"));
            TagEditSession session = await SaveOneChangeAsync(gateway);
            EagleItem deleted = gateway.ReadStored("item-1");
            deleted.isDeleted = true;
            gateway.Put(deleted);
            gateway.Calls.Clear();

            TagUndoResult result = await session.UndoLastSaveAsync("item-1");

            Assert.Equal(TagUndoOutcome.Rejected, result.Outcome);
            Assert.Equal(TagEditState.Idle, session.State);
            Assert.True(result.UndoCleared);
            Assert.Null(session.UndoRecord);
            Assert.True(result.Item.isDeleted);
            Assert.Contains("回收站", result.Error);
            Assert.Equal(1, gateway.UpdateCallCount);
            Assert.Equal(new[] { "key:library-A", "get:item-1", "key:library-A" }, gateway.Calls);
        }

        [Fact]
        public async Task Undo_WhenLibraryChanged_RejectsAtFirstKeyCheckWithoutGetOrPostAndClearsUndo()
        {
            FakeTagGateway gateway = SessionTestKit.GatewayWith(SessionTestKit.Item("A"));
            TagEditSession session = await SaveOneChangeAsync(gateway);
            int getCallsBefore = gateway.GetCallCount;
            gateway.ActiveLibraryKey = SessionTestKit.LibB;
            gateway.Calls.Clear();

            TagUndoResult result = await session.UndoLastSaveAsync("item-1");

            Assert.Equal(TagUndoOutcome.Rejected, result.Outcome);
            Assert.Equal(TagEditState.Idle, session.State);
            Assert.True(result.UndoCleared);
            Assert.Null(session.UndoRecord);
            Assert.Contains("素材库", result.Error);
            Assert.Equal(getCallsBefore, gateway.GetCallCount);
            Assert.Equal(1, gateway.UpdateCallCount);
            Assert.Equal(new[] { "key:library-B" }, gateway.Calls);
        }

        [Fact]
        public async Task Undo_WhenGetFails_RestoresSavedStateKeepsUndo_ThenExplicitRetrySucceeds()
        {
            FakeTagGateway gateway = SessionTestKit.GatewayWith(SessionTestKit.Item("A"));
            TagEditSession session = await SaveOneChangeAsync(gateway);
            gateway.GetItemHandler = (call, id, ct) =>
            {
                if (call == 4)
                    throw new IOException("undo read failed");
                return Task.FromResult(gateway.ReadStored(id));
            };

            TagUndoResult failed = await session.UndoLastSaveAsync("item-1");

            Assert.Equal(TagUndoOutcome.Failed, failed.Outcome);
            Assert.Equal(TagEditState.Saved, session.State);
            Assert.False(session.IsBusy);
            Assert.NotNull(session.UndoRecord);
            Assert.False(failed.UndoCleared);
            Assert.Contains("undo read failed", failed.Error);
            Assert.Equal(1, gateway.UpdateCallCount);
            Assert.Equal(new[] { "A", "B" }, session.DraftTags);
            Assert.Equal(new[] { "A", "B" }, session.BaselineTags);

            gateway.GetItemHandler = null;
            TagUndoResult retried = await session.UndoLastSaveAsync("item-1");
            Assert.Equal(TagUndoOutcome.Undone, retried.Outcome);
            Assert.Null(session.UndoRecord);
            Assert.Equal(2, gateway.UpdateCallCount);
        }

        [Fact]
        public async Task Undo_WhileEditingDraft_IsRejectedWithoutCalls_ThenCancelAllowsExplicitUndo()
        {
            FakeTagGateway gateway = SessionTestKit.GatewayWith(SessionTestKit.Item("A"));
            TagEditSession session = await SaveOneChangeAsync(gateway);
            EagleItem cachedAfterSave = gateway.ReadStored("item-1");
            TagBeginResult reopened = await session.BeginEditingAsync("item-1", cachedAfterSave, SessionTestKit.LibA);
            Assert.Equal(TagBeginOutcome.Editing, reopened.Outcome);
            Assert.True(session.AddDraft("C").Succeeded);
            gateway.Calls.Clear();

            TagUndoResult blocked = await session.UndoLastSaveAsync("item-1");

            Assert.Equal(TagUndoOutcome.Rejected, blocked.Outcome);
            Assert.Empty(gateway.Calls);
            Assert.Equal(TagEditState.Editing, session.State);
            Assert.Equal(new[] { "A", "B", "C" }, session.DraftTags);
            Assert.NotNull(session.UndoRecord);
            Assert.Equal(1, gateway.UpdateCallCount);

            Assert.True(session.Cancel());
            Assert.Equal(TagEditState.Idle, session.State);
            Assert.NotNull(session.UndoRecord);
            TagUndoResult undone = await session.UndoLastSaveAsync("item-1");
            Assert.Equal(TagUndoOutcome.Undone, undone.Outcome);
            Assert.Equal(TagEditState.Idle, session.State);
            Assert.Null(session.UndoRecord);
            Assert.Equal(2, gateway.UpdateCallCount);
            Assert.Equal(new[] { "A" }, gateway.ReadStored("item-1").tags);
        }

        [Fact]
        public async Task Cancel_AfterSaved_ReturnsIdleKeepsUndoRecord_AndAllowsUndoLater()
        {
            FakeTagGateway gateway = SessionTestKit.GatewayWith(SessionTestKit.Item("A"));
            TagEditSession session = await SaveOneChangeAsync(gateway);
            Assert.Equal(TagEditState.Saved, session.State);
            Assert.NotNull(session.UndoRecord);

            Assert.True(session.Cancel());

            Assert.Equal(TagEditState.Idle, session.State);
            Assert.False(session.IsDirty);
            Assert.Empty(session.DraftTags);
            Assert.Empty(session.BaselineTags);
            Assert.Null(session.LatestRemoteItem);
            Assert.NotNull(session.UndoRecord);
            Assert.Equal(new[] { "A", "B" }, session.UndoRecord.afterTags);
            Assert.Equal(SessionTestKit.LibA, session.LibraryKey);

            TagUndoResult undone = await session.UndoLastSaveAsync("item-1");

            Assert.Equal(TagUndoOutcome.Undone, undone.Outcome);
            Assert.Equal(TagEditState.Idle, session.State);
            Assert.Null(session.UndoRecord);
            Assert.Equal(2, gateway.UpdateCallCount);
            Assert.Equal(new[] { "A" }, gateway.ReadStored("item-1").tags);
        }

        [Fact]
        public async Task Undo_PostThrows_EntersPendingUndo_ReconcileFindsBefore_CompletesUndoAndClearsRecord()
        {
            FakeTagGateway gateway = SessionTestKit.GatewayWith(SessionTestKit.Item("A"));
            TagEditSession session = await SaveOneChangeAsync(gateway);
            gateway.UpdateItemTagsHandler = (call, id, tags, ct) =>
            {
                if (call == 2)
                {
                    gateway.ApplyStoredUpdate(id, tags, 102L);
                    throw new IOException("undo response lost");
                }
                return Task.FromResult(gateway.ApplyStoredUpdate(id, tags));
            };

            TagUndoResult pending = await session.UndoLastSaveAsync("item-1");

            Assert.Equal(TagUndoOutcome.PendingConfirmation, pending.Outcome);
            Assert.Equal(TagEditState.PendingConfirmation, session.State);
            Assert.False(pending.UndoCleared);
            Assert.NotNull(session.UndoRecord);
            Assert.Equal(TagPendingWriteKind.Undo, session.PendingKind);
            Assert.Equal(new[] { "A" }, session.PendingDesiredTags);
            Assert.Equal(new[] { "A", "B" }, session.PendingBeforeTags);
            Assert.Equal(2, gateway.UpdateCallCount);
            Assert.False(session.IsRetryable);
            Assert.Contains("勿重复撤销", session.ErrorMessage);
            int callsAfterPending = gateway.Calls.Count;

            TagSaveResult blindSave = await session.SaveAsync();
            Assert.Equal(TagSaveOutcome.PendingConfirmation, blindSave.Outcome);
            Assert.Equal(callsAfterPending, gateway.Calls.Count);

            TagReconcileResult reconciled = await session.ReconcileAsync();

            Assert.Equal(TagReconcileOutcome.Undone, reconciled.Outcome);
            Assert.True(reconciled.UndoCleared);
            Assert.Equal(TagEditState.Idle, session.State);
            Assert.Null(session.UndoRecord);
            Assert.Equal(2, gateway.UpdateCallCount);
            Assert.Equal(new[] { "A" }, reconciled.Item.tags);
            Assert.Equal(102L, reconciled.Item.lastModified);

            int callsAfterReconcile = gateway.Calls.Count;
            TagUndoResult second = await session.UndoLastSaveAsync("item-1");
            Assert.Equal(TagUndoOutcome.Rejected, second.Outcome);
            Assert.Equal(callsAfterReconcile, gateway.Calls.Count);
        }

        [Fact]
        public async Task Undo_PostThrows_ReconcileFindsStillAfter_KeepsUndoAndRestoresSavedState_ThenExplicitRetryUndoes()
        {
            FakeTagGateway gateway = SessionTestKit.GatewayWith(SessionTestKit.Item("A"));
            TagEditSession session = await SaveOneChangeAsync(gateway);
            gateway.UpdateItemTagsHandler = (call, id, tags, ct) =>
            {
                if (call == 2)
                    throw new IOException("undo not applied");
                return Task.FromResult(gateway.ApplyStoredUpdate(id, tags));
            };
            Assert.Equal(TagUndoOutcome.PendingConfirmation, (await session.UndoLastSaveAsync("item-1")).Outcome);

            TagReconcileResult reconciled = await session.ReconcileAsync();

            Assert.Equal(TagReconcileOutcome.UndoNotApplied, reconciled.Outcome);
            Assert.False(reconciled.UndoCleared);
            Assert.False(reconciled.IsRetryable);
            Assert.Equal(TagEditState.Saved, session.State);
            Assert.NotNull(session.UndoRecord);
            Assert.Equal(new[] { "A", "B" }, session.DraftTags);
            Assert.Equal(new[] { "A", "B" }, session.BaselineTags);
            Assert.False(session.HasPendingWrite);
            Assert.False(session.IsDirty);
            Assert.Equal(2, gateway.UpdateCallCount);
            Assert.Contains("撤销未生效", reconciled.Error);

            TagUndoResult retried = await session.UndoLastSaveAsync("item-1");

            Assert.Equal(TagUndoOutcome.Undone, retried.Outcome);
            Assert.Equal(TagEditState.Idle, session.State);
            Assert.Null(session.UndoRecord);
            Assert.Equal(3, gateway.UpdateCallCount);
            Assert.Equal(new[] { "A" }, gateway.ReadStored("item-1").tags);
        }

        [Fact]
        public async Task Undo_PostAcceptedButReadbackStillAfter_ReturnsNotAppliedKeepingUndo_ThenExplicitRetryUndoes()
        {
            FakeTagGateway gateway = SessionTestKit.GatewayWith(SessionTestKit.Item("A"));
            TagEditSession session = await SaveOneChangeAsync(gateway);
            gateway.UpdateItemTagsHandler = (call, id, tags, ct) =>
            {
                if (call == 2)
                    return Task.FromResult(gateway.ReadStored(id));
                return Task.FromResult(gateway.ApplyStoredUpdate(id, tags));
            };

            TagUndoResult notApplied = await session.UndoLastSaveAsync("item-1");

            Assert.Equal(TagUndoOutcome.NotApplied, notApplied.Outcome);
            Assert.Equal(TagEditState.Saved, session.State);
            Assert.False(notApplied.UndoCleared);
            Assert.NotNull(session.UndoRecord);
            Assert.False(session.HasPendingWrite);
            Assert.Equal(new[] { "A", "B" }, session.DraftTags);
            Assert.Equal(2, gateway.UpdateCallCount);
            Assert.Contains("未应用这次撤销", notApplied.Error);

            TagUndoResult retried = await session.UndoLastSaveAsync("item-1");
            Assert.Equal(TagUndoOutcome.Undone, retried.Outcome);
            Assert.Equal(3, gateway.UpdateCallCount);
            Assert.Null(session.UndoRecord);
        }

        [Fact]
        public async Task Undo_PostThenLibraryChanges_DetachesPendingUndoSnapshot_ResumeAndReconcileFinishesWithoutExtraPost()
        {
            FakeTagGateway gateway = SessionTestKit.GatewayWith(SessionTestKit.Item("A"));
            TagEditSession session = await SaveOneChangeAsync(gateway);
            gateway.UpdateItemTagsHandler = (call, id, tags, ct) =>
            {
                if (call == 2)
                {
                    EagleItem updated = gateway.ApplyStoredUpdate(id, tags, 102L);
                    gateway.ActiveLibraryKey = SessionTestKit.LibB;
                    return Task.FromResult(updated);
                }
                return Task.FromResult(gateway.ApplyStoredUpdate(id, tags));
            };

            TagUndoResult result = await session.UndoLastSaveAsync("item-1");

            Assert.Equal(TagUndoOutcome.Detached, result.Outcome);
            Assert.Equal(TagEditState.Detached, session.State);
            Assert.False(result.UndoCleared);
            Assert.Equal(2, gateway.UpdateCallCount);
            TagEditSnapshot snapshot = result.DetachedSnapshot;
            Assert.NotNull(snapshot);
            Assert.Equal(SessionTestKit.LibA, snapshot.libraryKey);
            Assert.Equal(TagEditState.PendingConfirmation, snapshot.state);
            Assert.True(snapshot.hasPendingWrite);
            Assert.True(snapshot.pendingWriteIsUndo);
            Assert.Equal(TagEditState.Saved, snapshot.priorState);
            Assert.Equal(new[] { "A" }, snapshot.pendingDesiredTags);
            Assert.Equal(new[] { "A", "B" }, snapshot.pendingBeforeTags);
            Assert.NotNull(snapshot.undoRecord);
            Assert.Equal(new[] { "A" }, snapshot.undoRecord.beforeTags);
            Assert.Equal(new[] { "A", "B" }, snapshot.undoRecord.afterTags);
            Assert.NotNull(session.UndoRecord);

            gateway.ActiveLibraryKey = SessionTestKit.LibA;
            var resumedSession = new TagEditSession(gateway);
            TagBeginResult resumed = await resumedSession.ResumeAsync(snapshot, SessionTestKit.LibA);

            Assert.Equal(TagBeginOutcome.PendingConfirmation, resumed.Outcome);
            Assert.Equal(TagEditState.PendingConfirmation, resumedSession.State);
            Assert.Equal(TagPendingWriteKind.Undo, resumedSession.PendingKind);
            Assert.Equal(new[] { "A" }, resumedSession.PendingDesiredTags);
            Assert.Equal(new[] { "A", "B" }, resumedSession.PendingBeforeTags);
            Assert.NotNull(resumedSession.UndoRecord);
            Assert.Equal(2, gateway.UpdateCallCount);

            TagReconcileResult reconciled = await resumedSession.ReconcileAsync();

            Assert.Equal(TagReconcileOutcome.Undone, reconciled.Outcome);
            Assert.True(reconciled.UndoCleared);
            Assert.Equal(TagEditState.Idle, resumedSession.State);
            Assert.Null(resumedSession.UndoRecord);
            Assert.Equal(2, gateway.UpdateCallCount);
            Assert.Equal(new[] { "A" }, gateway.ReadStored("item-1").tags);
            Assert.Equal(2, gateway.Writes.Count);
        }

        [Fact]
        public async Task Undo_WhenLibraryChangesDuringUndoGet_AbortsWithoutPostAndClearsUndo()
        {
            FakeTagGateway gateway = SessionTestKit.GatewayWith(SessionTestKit.Item("A"));
            TagEditSession session = await SaveOneChangeAsync(gateway);
            gateway.GetItemHandler = (call, id, ct) =>
            {
                if (call == 4)
                    gateway.ActiveLibraryKey = SessionTestKit.LibB;
                return Task.FromResult(gateway.ReadStored(id));
            };

            TagUndoResult result = await session.UndoLastSaveAsync("item-1");

            Assert.Equal(TagUndoOutcome.Rejected, result.Outcome);
            Assert.True(result.UndoCleared);
            Assert.Equal(TagEditState.Idle, session.State);
            Assert.Null(session.UndoRecord);
            Assert.Equal(1, gateway.UpdateCallCount);
            Assert.Contains("素材库", result.Error);
            Assert.Equal(new[] { "A", "B" }, gateway.ReadStored("item-1").tags);
        }
    }
}
