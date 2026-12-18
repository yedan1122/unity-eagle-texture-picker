using System;
using System.IO;
using System.Threading.Tasks;
using Xunit;
using Yedan.EagleTexturePicker;

namespace EagleTexturePicker.TagCoreTests
{
    public sealed class SessionDetachResumeTests
    {
        [Fact]
        public async Task DetachForLibraryChange_WhileEditing_ReturnsOldLibrarySnapshotWithoutGatewayCalls()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            session.AddDraft("Mine");
            int callsBefore = gateway.Calls.Count;
            int writesBefore = gateway.UpdateCallCount;

            TagEditSnapshot snapshot = session.DetachForLibraryChange();

            Assert.NotNull(snapshot);
            Assert.Equal(TagEditSnapshot.CurrentVersion, snapshot.version);
            Assert.Equal(SessionTestKit.LibA, snapshot.libraryKey);
            Assert.Equal("item-1", snapshot.itemId);
            Assert.Equal(TagEditState.Editing, snapshot.state);
            Assert.Equal(new[] { "A", "Mine" }, snapshot.draftTags);
            Assert.Equal(new[] { "A" }, snapshot.baselineTags);
            Assert.Equal(100L, snapshot.baselineLastModified);
            Assert.False(snapshot.hasPendingWrite);
            Assert.Null(snapshot.undoRecord);
            Assert.Equal(TagEditState.Detached, session.State);
            Assert.Equal(callsBefore, gateway.Calls.Count);
            Assert.Equal(writesBefore, gateway.UpdateCallCount);
            Assert.Equal(new[] { "A", "Mine" }, session.DraftTags);

            TagEditSnapshot exported = session.ExportState();
            Assert.NotNull(exported);
            Assert.NotSame(snapshot, exported);
            Assert.Equal(new[] { "A", "Mine" }, exported.draftTags);
            TagEditSnapshot again = session.DetachForLibraryChange();
            Assert.NotNull(again);
            Assert.Equal(new[] { "A", "Mine" }, again.draftTags);
            Assert.False(session.AddDraft("X").Succeeded);
            Assert.Equal(new[] { "A", "Mine" }, session.DraftTags);

            Assert.True(session.Cancel());
            Assert.Equal(TagEditState.Idle, session.State);
            Assert.Null(session.ExportState());
            Assert.Null(session.DetachForLibraryChange());
            Assert.Equal(TagEditState.Idle, session.State);
            Assert.Null(session.ExportState());
        }

        [Fact]
        public async Task Detach_WhilePending_ResumeInNewSessionRestoresPendingWithoutWrite_ThenReconcileCompletes()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession first = await SessionTestKit.BeginAsync(gateway, item);
            first.AddDraft("Mine");
            gateway.UpdateItemTagsHandler = (call, id, tags, ct) =>
            {
                gateway.ApplyStoredUpdate(id, tags, 101L);
                throw new IOException("POST response dropped");
            };
            Assert.Equal(TagSaveOutcome.PendingConfirmation, (await first.SaveAsync()).Outcome);
            Assert.Equal(1, gateway.UpdateCallCount);

            TagEditSnapshot snapshot = first.DetachForLibraryChange();

            Assert.NotNull(snapshot);
            Assert.Equal(TagEditState.PendingConfirmation, snapshot.state);
            Assert.True(snapshot.hasPendingWrite);
            Assert.False(snapshot.pendingWriteIsUndo);
            Assert.Equal(new[] { "A", "Mine" }, snapshot.pendingDesiredTags);
            Assert.Equal(new[] { "A" }, snapshot.pendingBeforeTags);
            Assert.Equal(new[] { "A", "Mine" }, snapshot.draftTags);
            Assert.Equal(SessionTestKit.LibA, snapshot.libraryKey);
            Assert.Equal(TagEditState.Detached, first.State);
            Assert.Equal(1, gateway.UpdateCallCount);

            // Simulate closing/reopening the workbench: a fresh session resumes only the
            // persisted snapshot for the old library. Resume itself must not write.
            var second = new TagEditSession(gateway);
            TagBeginResult resumed = await second.ResumeAsync(snapshot, SessionTestKit.LibA);

            Assert.Equal(TagBeginOutcome.PendingConfirmation, resumed.Outcome);
            Assert.True(resumed.Succeeded);
            Assert.Equal(TagEditState.PendingConfirmation, second.State);
            Assert.Equal(new[] { "A", "Mine" }, second.DraftTags);
            Assert.Equal(new[] { "A" }, second.BaselineTags);
            Assert.Equal(TagPendingWriteKind.Save, second.PendingKind);
            Assert.Equal(new[] { "A", "Mine" }, second.PendingDesiredTags);
            Assert.Equal(new[] { "A" }, second.PendingBeforeTags);
            Assert.Equal(1, gateway.UpdateCallCount);
            Assert.Null(second.UndoRecord);
            Assert.Contains("不会自动重复写入", second.ErrorMessage);

            TagReconcileResult reconciled = await second.ReconcileAsync();

            Assert.Equal(TagReconcileOutcome.Saved, reconciled.Outcome);
            Assert.Equal(TagEditState.Saved, second.State);
            Assert.Equal(1, gateway.UpdateCallCount);
            Assert.Equal(new[] { "A" }, second.UndoRecord.beforeTags);
            Assert.Equal(new[] { "A", "Mine" }, second.UndoRecord.afterTags);
            Assert.Equal(101L, second.UndoRecord.afterLastModified);
        }

        [Fact]
        public async Task Resume_WrongLibraryOrWrongActiveLibrary_IsRejectedWithoutReadOrWrite()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway sourceGateway = SessionTestKit.GatewayWith(item);
            TagEditSession source = await SessionTestKit.BeginAsync(sourceGateway, item);
            source.AddDraft("Mine");
            TagEditSnapshot snapshot = source.ExportState();
            Assert.NotNull(snapshot);

            FakeTagGateway targetGateway = SessionTestKit.GatewayWith(SessionTestKit.Item("A"));
            var session = new TagEditSession(targetGateway);

            TagBeginResult wrongArgument = await session.ResumeAsync(snapshot, SessionTestKit.LibB);
            Assert.Equal(TagBeginOutcome.Rejected, wrongArgument.Outcome);
            Assert.False(wrongArgument.Succeeded);
            Assert.Equal(TagEditState.Idle, session.State);
            Assert.Empty(targetGateway.Calls);
            Assert.Equal(0, targetGateway.UpdateCallCount);

            targetGateway.ActiveLibraryKey = SessionTestKit.LibB;
            TagBeginResult wrongActive = await session.ResumeAsync(snapshot, SessionTestKit.LibA);
            Assert.Equal(TagBeginOutcome.Rejected, wrongActive.Outcome);
            Assert.Equal(TagEditState.Idle, session.State);
            Assert.Equal(0, targetGateway.GetCallCount);
            Assert.Equal(0, targetGateway.UpdateCallCount);
            Assert.Contains("素材库", wrongActive.Error);

            targetGateway.ActiveLibraryKey = SessionTestKit.LibA;
            TagBeginResult ok = await session.ResumeAsync(snapshot, SessionTestKit.LibA);
            Assert.Equal(TagBeginOutcome.Editing, ok.Outcome);
            Assert.Equal(TagEditState.Editing, session.State);
            Assert.Equal(new[] { "A", "Mine" }, session.DraftTags);
            Assert.Equal(0, targetGateway.UpdateCallCount);
        }

        [Fact]
        public async Task Resume_SameLibraryWithUnchangedBaseline_RestoresEditingDraftWithoutWrite()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway sourceGateway = SessionTestKit.GatewayWith(item);
            TagEditSession source = await SessionTestKit.BeginAsync(sourceGateway, item);
            source.AddDraft("Mine");
            TagEditSnapshot snapshot = source.ExportState();
            FakeTagGateway targetGateway = SessionTestKit.GatewayWith(SessionTestKit.Item("A"));
            var target = new TagEditSession(targetGateway);

            TagBeginResult result = await target.ResumeAsync(snapshot, SessionTestKit.LibA);

            Assert.Equal(TagBeginOutcome.Editing, result.Outcome);
            Assert.Equal(TagEditState.Editing, target.State);
            Assert.Equal(new[] { "A", "Mine" }, target.DraftTags);
            Assert.Equal(new[] { "A" }, target.BaselineTags);
            Assert.Equal(100L, target.BaselineLastModified);
            Assert.True(target.IsDirty);
            Assert.Null(result.Error);
            Assert.Equal(0, targetGateway.UpdateCallCount);
            Assert.Equal(new[] { "key:library-A", "get:item-1", "key:library-A" }, targetGateway.Calls);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Resume_WhenBaselineChanged_EntersConflictKeepingDraft_NoWrite_AndCanAcceptLatestBaseline(
            bool timestampOnly)
        {
            EagleItem item = SessionTestKit.Item("item-1", 100L, "A");
            FakeTagGateway sourceGateway = SessionTestKit.GatewayWith(item);
            TagEditSession source = await SessionTestKit.BeginAsync(sourceGateway, item);
            source.AddDraft("Mine");
            TagEditSnapshot snapshot = source.ExportState();

            FakeTagGateway targetGateway = SessionTestKit.GatewayWith(SessionTestKit.Item("A"));
            if (timestampOnly)
                targetGateway.Put(SessionTestKit.Item("item-1", 200L, "A"));
            else
                targetGateway.Put(SessionTestKit.Item("item-1", 100L, "Remote"));
            var target = new TagEditSession(targetGateway);

            TagBeginResult result = await target.ResumeAsync(snapshot, SessionTestKit.LibA);

            Assert.Equal(TagBeginOutcome.Conflict, result.Outcome);
            Assert.True(result.Succeeded);
            Assert.True(result.Changed);
            Assert.Equal(TagEditState.Conflict, target.State);
            Assert.Equal(new[] { "A", "Mine" }, target.DraftTags);
            Assert.Equal(new[] { "A" }, target.BaselineTags);
            Assert.Equal(100L, target.BaselineLastModified);
            Assert.Equal(timestampOnly ? 200L : 100L, target.LatestRemoteItem.lastModified);
            Assert.Equal(timestampOnly ? new[] { "A" } : new[] { "Remote" }, target.LatestRemoteTags);
            Assert.Equal(0, targetGateway.UpdateCallCount);
            Assert.Contains("草稿已保留", result.Error);

            Assert.True(target.AcceptLatestBaselineKeepDraft());
            Assert.Equal(TagEditState.Editing, target.State);
            Assert.Equal(new[] { "A", "Mine" }, target.DraftTags);
            Assert.Equal(target.LatestRemoteTags, target.BaselineTags);
            Assert.Equal(target.LatestRemoteItem.lastModified, target.BaselineLastModified);
            Assert.True(target.IsDirty);
            Assert.Equal(0, targetGateway.UpdateCallCount);
        }

        [Fact]
        public async Task Resume_PendingSnapshotWithChangedBaseline_StaysPendingWithoutWrite_ReconcileThenSeesConflict()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession first = await SessionTestKit.BeginAsync(gateway, item);
            first.AddDraft("Mine");
            gateway.UpdateItemTagsHandler = (call, id, tags, ct) =>
                throw new IOException("POST response lost");
            Assert.Equal(TagSaveOutcome.PendingConfirmation, (await first.SaveAsync()).Outcome);
            TagEditSnapshot snapshot = first.ExportState();
            Assert.NotNull(snapshot);
            Assert.True(snapshot.hasPendingWrite);

            gateway.Put(SessionTestKit.Item("item-1", 300L, "Other"));
            var second = new TagEditSession(gateway);
            TagBeginResult resumed = await second.ResumeAsync(snapshot, SessionTestKit.LibA);

            Assert.Equal(TagBeginOutcome.PendingConfirmation, resumed.Outcome);
            Assert.Equal(TagEditState.PendingConfirmation, second.State);
            Assert.Equal(new[] { "A", "Mine" }, second.DraftTags);
            Assert.Equal(new[] { "A" }, second.BaselineTags);
            Assert.Equal(new[] { "A", "Mine" }, second.PendingDesiredTags);
            Assert.Equal(new[] { "A" }, second.PendingBeforeTags);
            Assert.Equal(new[] { "Other" }, second.LatestRemoteTags);
            Assert.Equal(1, gateway.UpdateCallCount);

            TagReconcileResult reconciled = await second.ReconcileAsync();

            Assert.Equal(TagReconcileOutcome.Conflict, reconciled.Outcome);
            Assert.Equal(TagEditState.Conflict, second.State);
            Assert.Equal(new[] { "A", "Mine" }, second.DraftTags);
            Assert.Equal(new[] { "Other" }, second.LatestRemoteTags);
            Assert.Equal(1, gateway.UpdateCallCount);
        }

        [Fact]
        public async Task Resume_WhenReadFails_RollsBackWithoutHalfState_AndSnapshotCanBeResumedLater()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway sourceGateway = SessionTestKit.GatewayWith(item);
            TagEditSession source = await SessionTestKit.BeginAsync(sourceGateway, item);
            source.AddDraft("Mine");
            TagEditSnapshot snapshot = source.ExportState();

            FakeTagGateway gateway = SessionTestKit.GatewayWith(SessionTestKit.Item("A"));
            gateway.GetItemHandler = (call, id, ct) => throw new IOException("read failed");
            var target = new TagEditSession(gateway);

            TagBeginResult failed = await target.ResumeAsync(snapshot, SessionTestKit.LibA);

            Assert.Equal(TagBeginOutcome.Failed, failed.Outcome);
            Assert.Equal(TagEditState.Idle, target.State);
            Assert.False(target.IsBusy);
            Assert.Null(target.ItemId);
            Assert.Empty(target.DraftTags);
            Assert.Empty(target.BaselineTags);
            Assert.Null(target.LatestRemoteItem);
            Assert.Contains("read failed", failed.Error);
            Assert.Equal(0, gateway.UpdateCallCount);

            gateway.GetItemHandler = null;
            TagBeginResult retried = await target.ResumeAsync(snapshot, SessionTestKit.LibA);
            Assert.Equal(TagBeginOutcome.Editing, retried.Outcome);
            Assert.Equal(TagEditState.Editing, target.State);
            Assert.Equal(new[] { "A", "Mine" }, target.DraftTags);
            Assert.Equal(0, gateway.UpdateCallCount);
        }

        [Fact]
        public async Task LibrarySwitch_BeforeSavePreflight_DetachesDraftWithoutGetOrPost()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            session.AddDraft("Mine");
            gateway.ActiveLibraryKey = SessionTestKit.LibB;
            gateway.Put(SessionTestKit.Item("item-1", 900L, "From new library"));
            int getCallsBefore = gateway.GetCallCount;

            TagSaveResult result = await session.SaveAsync();

            Assert.Equal(TagSaveOutcome.Detached, result.Outcome);
            Assert.Equal(TagEditState.Detached, session.State);
            Assert.NotNull(result.DetachedSnapshot);
            Assert.Equal(SessionTestKit.LibA, result.DetachedSnapshot.libraryKey);
            Assert.Equal(TagEditState.Editing, result.DetachedSnapshot.state);
            Assert.Equal(new[] { "A", "Mine" }, result.DetachedSnapshot.draftTags);
            Assert.Equal(new[] { "A" }, result.DetachedSnapshot.baselineTags);
            Assert.False(result.DetachedSnapshot.hasPendingWrite);
            Assert.Equal(getCallsBefore, gateway.GetCallCount);
            Assert.Equal(0, gateway.UpdateCallCount);
            Assert.Contains("素材库", result.Error);
            Assert.True(session.IsDirty);
            Assert.NotNull(session.ExportState());
        }

        [Fact]
        public async Task LibrarySwitch_DuringSavePreflightGet_PreventsPostAndDetachesEditingSnapshot()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            session.AddDraft("Mine");
            gateway.GetItemHandler = (call, id, ct) =>
            {
                if (call == 2)
                    gateway.ActiveLibraryKey = SessionTestKit.LibB;
                return Task.FromResult(gateway.ReadStored(id));
            };

            TagSaveResult result = await session.SaveAsync();

            Assert.Equal(TagSaveOutcome.Detached, result.Outcome);
            Assert.Equal(TagEditState.Detached, session.State);
            Assert.Equal(0, gateway.UpdateCallCount);
            Assert.NotNull(result.DetachedSnapshot);
            Assert.Equal(SessionTestKit.LibA, result.DetachedSnapshot.libraryKey);
            Assert.Equal(TagEditState.Editing, result.DetachedSnapshot.state);
            Assert.False(result.DetachedSnapshot.hasPendingWrite);
            Assert.Equal(new[] { "A", "Mine" }, result.DetachedSnapshot.draftTags);
            Assert.Equal(new[] { "A" }, result.DetachedSnapshot.baselineTags);
        }

        [Fact]
        public async Task LibrarySwitch_DuringSavePost_DetachesPendingSnapshotWithoutUndoRecord()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            session.AddDraft("Mine");
            gateway.UpdateItemTagsHandler = (call, id, tags, ct) =>
            {
                EagleItem updated = gateway.ApplyStoredUpdate(id, tags, 101L);
                gateway.ActiveLibraryKey = SessionTestKit.LibB;
                return Task.FromResult(updated);
            };

            TagSaveResult result = await session.SaveAsync();

            Assert.Equal(TagSaveOutcome.Detached, result.Outcome);
            Assert.Equal(TagEditState.Detached, session.State);
            Assert.Equal(1, gateway.UpdateCallCount);
            TagEditSnapshot snapshot = result.DetachedSnapshot;
            Assert.NotNull(snapshot);
            Assert.Equal(SessionTestKit.LibA, snapshot.libraryKey);
            Assert.Equal(TagEditState.PendingConfirmation, snapshot.state);
            Assert.True(snapshot.hasPendingWrite);
            Assert.False(snapshot.pendingWriteIsUndo);
            Assert.Equal(new[] { "A", "Mine" }, snapshot.pendingDesiredTags);
            Assert.Equal(new[] { "A" }, snapshot.pendingBeforeTags);
            Assert.Equal(new[] { "A", "Mine" }, snapshot.draftTags);
            Assert.Null(snapshot.undoRecord);
            Assert.Null(session.UndoRecord);
        }

        [Fact]
        public async Task Reconcile_WhenLibraryChanged_DetachesPendingSnapshotWithoutNewGetOrPost()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            session.AddDraft("Mine");
            gateway.UpdateItemTagsHandler = (call, id, tags, ct) =>
                throw new IOException("POST response lost");
            Assert.Equal(TagSaveOutcome.PendingConfirmation, (await session.SaveAsync()).Outcome);
            int getCallsBefore = gateway.GetCallCount;
            int keyCallsBefore = gateway.KeyCallCount;

            gateway.ActiveLibraryKey = SessionTestKit.LibB;
            TagReconcileResult result = await session.ReconcileAsync();

            Assert.Equal(TagReconcileOutcome.Detached, result.Outcome);
            Assert.Equal(TagEditState.Detached, session.State);
            Assert.NotNull(result.DetachedSnapshot);
            Assert.Equal(SessionTestKit.LibA, result.DetachedSnapshot.libraryKey);
            Assert.Equal(TagEditState.PendingConfirmation, result.DetachedSnapshot.state);
            Assert.True(result.DetachedSnapshot.hasPendingWrite);
            Assert.Equal(new[] { "A", "Mine" }, result.DetachedSnapshot.pendingDesiredTags);
            Assert.Equal(new[] { "A" }, result.DetachedSnapshot.pendingBeforeTags);
            Assert.Equal(getCallsBefore, gateway.GetCallCount);
            Assert.Equal(keyCallsBefore + 1, gateway.KeyCallCount);
            Assert.Equal(1, gateway.UpdateCallCount);
            Assert.Equal(SessionTestKit.LibA, session.ExportState().libraryKey);
        }

        [Fact]
        public async Task Reconcile_WhenLibraryChangesDuringPendingGet_DetachesPendingSnapshotWithoutPost()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            session.AddDraft("Mine");
            gateway.UpdateItemTagsHandler = (call, id, tags, ct) =>
                throw new IOException("POST response lost");
            Assert.Equal(TagSaveOutcome.PendingConfirmation, (await session.SaveAsync()).Outcome);
            int getCallsBefore = gateway.GetCallCount;
            gateway.GetItemHandler = (call, id, ct) =>
            {
                if (call == getCallsBefore + 1)
                    gateway.ActiveLibraryKey = SessionTestKit.LibB;
                return Task.FromResult(gateway.ReadStored(id));
            };

            TagReconcileResult result = await session.ReconcileAsync();

            Assert.Equal(TagReconcileOutcome.Detached, result.Outcome);
            Assert.Equal(TagEditState.Detached, session.State);
            Assert.NotNull(result.DetachedSnapshot);
            Assert.Equal(SessionTestKit.LibA, result.DetachedSnapshot.libraryKey);
            Assert.True(result.DetachedSnapshot.hasPendingWrite);
            Assert.Equal(TagEditState.PendingConfirmation, result.DetachedSnapshot.state);
            Assert.Equal(new[] { "A", "Mine" }, result.DetachedSnapshot.pendingDesiredTags);
            Assert.Equal(new[] { "A" }, result.DetachedSnapshot.pendingBeforeTags);
            Assert.Equal(getCallsBefore + 1, gateway.GetCallCount);
            Assert.Equal(1, gateway.UpdateCallCount);
        }

        [Fact]
        public async Task Resume_NotAppliedSnapshot_RestoresRetryableDraftWithoutWriting()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway sourceGateway = SessionTestKit.GatewayWith(item);
            TagEditSession source = await SessionTestKit.BeginAsync(sourceGateway, item);
            source.AddDraft("Mine");
            sourceGateway.UpdateItemTagsHandler = (call, id, tags, ct) =>
                Task.FromResult(sourceGateway.ReadStored(id));
            Assert.Equal(TagSaveOutcome.PendingConfirmation, (await source.SaveAsync()).Outcome);
            Assert.Equal(TagReconcileOutcome.NotApplied, (await source.ReconcileAsync()).Outcome);
            TagEditSnapshot snapshot = source.ExportState();
            Assert.NotNull(snapshot);
            Assert.Equal(TagEditState.NotApplied, snapshot.state);

            FakeTagGateway targetGateway = SessionTestKit.GatewayWith(SessionTestKit.Item("A"));
            var target = new TagEditSession(targetGateway);
            TagBeginResult resumed = await target.ResumeAsync(snapshot, SessionTestKit.LibA);

            Assert.Equal(TagBeginOutcome.NotApplied, resumed.Outcome);
            Assert.Equal(TagEditState.NotApplied, target.State);
            Assert.True(target.IsRetryable);
            Assert.Equal(new[] { "A", "Mine" }, target.DraftTags);
            Assert.Equal(new[] { "A" }, target.BaselineTags);
            Assert.Equal(0, targetGateway.UpdateCallCount);

            TagSaveResult saved = await target.SaveAsync();
            Assert.Equal(TagSaveOutcome.Saved, saved.Outcome);
            Assert.Equal(1, targetGateway.UpdateCallCount);
            Assert.Equal(new[] { "A", "Mine" }, targetGateway.Writes[0].Tags);
        }

        [Fact]
        public async Task Detach_WhileSavedClean_ReturnsNullAndInvalidatesUndoForNextLibrary()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            session.AddDraft("B");
            Assert.Equal(TagSaveOutcome.Saved, (await session.SaveAsync()).Outcome);
            Assert.NotNull(session.UndoRecord);

            TagEditSnapshot detached = session.DetachForLibraryChange();

            Assert.Null(detached);
            Assert.Equal(TagEditState.Idle, session.State);
            Assert.Null(session.UndoRecord);
            Assert.Null(session.ExportState());
            Assert.False(session.IsDirty);
            TagUndoResult undo = await session.UndoLastSaveAsync("item-1");
            Assert.Equal(TagUndoOutcome.Rejected, undo.Outcome);
            Assert.Equal(1, gateway.UpdateCallCount);
        }
    }
}
