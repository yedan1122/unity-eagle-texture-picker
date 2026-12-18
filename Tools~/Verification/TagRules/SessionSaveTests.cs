using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using Yedan.EagleTexturePicker;

namespace EagleTexturePicker.TagCoreTests
{
    public sealed class SessionSaveTests
    {
        [Fact]
        public async Task SaveSuccess_PreflightsWritesOnlyDesiredTags_ConfirmsReadbackAndCreatesUndoRecord()
        {
            EagleItem item = SessionTestKit.Item("item-1", 100L, "Old", "Common");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            Assert.True(session.RemoveDraft("old").Succeeded);
            Assert.True(session.AddDraft("  New  ").Succeeded);
            Assert.True(session.IsDirty);
            Assert.Equal(new[] { "Common", "New" }, session.DraftTags);
            gateway.Calls.Clear();

            TagSaveResult result = await session.SaveAsync();

            Assert.Equal(TagSaveOutcome.Saved, result.Outcome);
            Assert.True(result.Succeeded);
            Assert.Null(result.Error);
            Assert.Equal(TagEditState.Saved, result.State);
            Assert.Equal(TagEditState.Saved, session.State);
            Assert.Equal(new[] { "Common", "New" }, result.Item.tags);
            Assert.Equal(101L, result.Item.lastModified);
            Assert.Equal(new[] { "Common", "New" }, session.DraftTags);
            Assert.Equal(new[] { "Common", "New" }, session.BaselineTags);
            Assert.Equal(101L, session.BaselineLastModified);
            Assert.Equal(new[] { "Common", "New" }, session.LatestRemoteTags);
            Assert.False(session.IsDirty);
            Assert.Equal(1, gateway.UpdateCallCount);
            Assert.Single(gateway.Writes);
            Assert.Equal("item-1", gateway.Writes[0].ItemId);
            Assert.Equal(new[] { "Common", "New" }, gateway.Writes[0].Tags);
            Assert.Equal(
                new[]
                {
                    "key:library-A", "get:item-1", "key:library-A", "post:item-1=[Common,New]",
                    "get:item-1", "key:library-A"
                },
                gateway.Calls);

            Assert.NotNull(result.UndoRecord);
            TagUndoRecord undo = session.UndoRecord;
            Assert.NotNull(undo);
            Assert.Equal(SessionTestKit.LibA, undo.libraryKey);
            Assert.Equal("item-1", undo.itemId);
            Assert.Equal("Texture item-1", undo.itemName);
            Assert.Equal(new[] { "Old", "Common" }, undo.beforeTags);
            Assert.Equal(new[] { "Common", "New" }, undo.afterTags);
            Assert.Equal(101L, undo.afterLastModified);

            // Returned snapshots are copies, not live session arrays.
            result.Item.tags[0] = "mutated";
            undo.afterTags[0] = "mutated";
            Assert.Equal(new[] { "Common", "New" }, session.DraftTags);
            Assert.Equal(new[] { "Common", "New" }, session.UndoRecord.afterTags);
        }

        [Fact]
        public async Task Save_NoChanges_ReturnsNoChangesWithoutCallingGateway()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            int callsBefore = gateway.Calls.Count;

            TagSaveResult clean = await session.SaveAsync();

            Assert.Equal(TagSaveOutcome.NoChanges, clean.Outcome);
            Assert.Equal(TagEditState.Editing, session.State);
            Assert.Equal(callsBefore, gateway.Calls.Count);
            Assert.Contains("没有需要保存", clean.Error);
            Assert.Equal(0, gateway.UpdateCallCount);

            session.AddDraft("B");
            session.RemoveDraft("B");
            Assert.False(session.IsDirty);
            TagSaveResult reverted = await session.SaveAsync();
            Assert.Equal(TagSaveOutcome.NoChanges, reverted.Outcome);
            Assert.Equal(callsBefore, gateway.Calls.Count);
            Assert.Null(session.UndoRecord);
        }

        [Fact]
        public async Task Save_PreflightConflict_PreservesMyDraftAndLatestRemote_SendsNoPost()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            session.AddDraft("Mine");
            gateway.Put(SessionTestKit.Item("item-1", 300L, "Theirs"));
            gateway.Calls.Clear();

            TagSaveResult result = await session.SaveAsync();

            Assert.Equal(TagSaveOutcome.Conflict, result.Outcome);
            Assert.Equal(TagEditState.Conflict, result.State);
            Assert.Equal(TagEditState.Conflict, session.State);
            Assert.Contains("已被修改", result.Error);
            Assert.Equal(new[] { "A", "Mine" }, session.DraftTags);
            Assert.Equal(new[] { "A" }, session.BaselineTags);
            Assert.Equal(100L, session.BaselineLastModified);
            Assert.Equal(new[] { "Theirs" }, session.LatestRemoteTags);
            Assert.Equal(300L, session.LatestRemoteItem.lastModified);
            Assert.Equal(new[] { "Theirs" }, result.Item.tags);
            Assert.Null(session.UndoRecord);
            Assert.Null(result.UndoRecord);
            Assert.Equal(0, gateway.UpdateCallCount);
            Assert.Equal(new[] { "key:library-A", "get:item-1", "key:library-A" }, gateway.Calls);

            // A bare SaveAsync in Conflict must not bypass explicit resolution.
            TagSaveResult blocked = await session.SaveAsync();
            Assert.Equal(TagSaveOutcome.Conflict, blocked.Outcome);
            Assert.Equal(0, gateway.UpdateCallCount);
            Assert.Equal(new[] { "A", "Mine" }, session.DraftTags);
            Assert.Equal(new[] { "Theirs" }, session.LatestRemoteTags);
        }

        [Fact]
        public async Task Save_ConflictsWhenLastModifiedIsUnchangedButTagSetChanged()
        {
            EagleItem item = SessionTestKit.Item("item-1", 100L, "A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            session.AddDraft("Mine");
            gateway.Put(SessionTestKit.Item("item-1", 100L, "B"));

            TagSaveResult result = await session.SaveAsync();

            Assert.Equal(TagSaveOutcome.Conflict, result.Outcome);
            Assert.Equal(TagEditState.Conflict, session.State);
            Assert.Equal(new[] { "A", "Mine" }, session.DraftTags);
            Assert.Equal(new[] { "A" }, session.BaselineTags);
            Assert.Equal(new[] { "B" }, session.LatestRemoteTags);
            Assert.Equal(0, gateway.UpdateCallCount);
        }

        [Fact]
        public async Task Save_ConflictsWhenTagSetIsUnchangedButLastModifiedChanged()
        {
            EagleItem item = SessionTestKit.Item("item-1", 100L, "A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            session.AddDraft("Mine");
            gateway.Put(SessionTestKit.Item("item-1", 101L, "A"));

            TagSaveResult result = await session.SaveAsync();

            Assert.Equal(TagSaveOutcome.Conflict, result.Outcome);
            Assert.Equal(TagEditState.Conflict, session.State);
            Assert.Equal(new[] { "A", "Mine" }, session.DraftTags);
            Assert.Equal(new[] { "A" }, session.BaselineTags);
            Assert.Equal(new[] { "A" }, session.LatestRemoteTags);
            Assert.Equal(101L, session.LatestRemoteItem.lastModified);
            Assert.Equal(0, gateway.UpdateCallCount);
        }

        [Fact]
        public async Task Save_WhenDeletedAtPreflight_EntersConflictWithoutPost_ResolversRefuseAndDraftSurvives()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            session.AddDraft("Mine");
            EagleItem deleted = SessionTestKit.Item("item-1", 100L, "A");
            deleted.isDeleted = true;
            gateway.Put(deleted);

            TagSaveResult result = await session.SaveAsync();

            Assert.Equal(TagSaveOutcome.Conflict, result.Outcome);
            Assert.Equal(TagEditState.Conflict, session.State);
            Assert.Contains("回收站", result.Error);
            Assert.Equal(new[] { "A", "Mine" }, session.DraftTags);
            Assert.True(session.LatestRemoteItem.isDeleted);
            Assert.Equal(0, gateway.UpdateCallCount);

            Assert.False(session.ReloadLatest());
            Assert.False(session.AcceptLatestBaselineKeepDraft());
            Assert.Equal(TagEditState.Conflict, session.State);
            Assert.Equal(new[] { "A", "Mine" }, session.DraftTags);
            Assert.Contains("回收站", session.ErrorMessage);
            Assert.Equal(0, gateway.UpdateCallCount);
            Assert.True(session.Cancel());
            Assert.Equal(TagEditState.Idle, session.State);
        }

        [Fact]
        public async Task ReloadLatest_ReplacesDraftAndBaselineWithLatestRemote_NoWrite_ThenReloadedDraftIsClean()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            session.AddDraft("Mine");
            gateway.Put(SessionTestKit.Item("item-1", 300L, "Their", "tags", "their"));
            Assert.Equal(TagSaveOutcome.Conflict, (await session.SaveAsync()).Outcome);
            gateway.Calls.Clear();

            Assert.True(session.ReloadLatest());

            Assert.Equal(TagEditState.Editing, session.State);
            Assert.Equal(new[] { "Their", "tags" }, session.DraftTags);
            Assert.Equal(new[] { "Their", "tags" }, session.BaselineTags);
            Assert.Equal(300L, session.BaselineLastModified);
            Assert.Equal(new[] { "Their", "tags" }, session.LatestRemoteTags);
            Assert.False(session.IsDirty);
            Assert.Null(session.ErrorMessage);
            Assert.Empty(gateway.Calls);
            Assert.Equal(0, gateway.UpdateCallCount);
            Assert.False(session.ReloadLatest());
            Assert.Equal(TagSaveOutcome.NoChanges, (await session.SaveAsync()).Outcome);
            Assert.Equal(0, gateway.UpdateCallCount);
        }

        [Fact]
        public async Task AcceptLatestBaselineKeepDraft_KeepsMyDraftWithoutWriting_ThenExplicitSaveWrites()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            session.AddDraft("Mine");
            gateway.Put(SessionTestKit.Item("item-1", 300L, "Theirs"));
            Assert.Equal(TagSaveOutcome.Conflict, (await session.SaveAsync()).Outcome);
            gateway.Calls.Clear();

            Assert.True(session.AcceptLatestBaselineKeepDraft());

            Assert.Equal(TagEditState.Editing, session.State);
            Assert.Equal(new[] { "A", "Mine" }, session.DraftTags);
            Assert.Equal(new[] { "Theirs" }, session.BaselineTags);
            Assert.Equal(300L, session.BaselineLastModified);
            Assert.Equal(new[] { "Theirs" }, session.LatestRemoteTags);
            Assert.True(session.IsDirty);
            Assert.Null(session.ErrorMessage);
            Assert.Empty(gateway.Calls);
            Assert.Equal(0, gateway.UpdateCallCount);

            TagSaveResult saved = await session.SaveAsync();

            Assert.Equal(TagSaveOutcome.Saved, saved.Outcome);
            Assert.Equal(1, gateway.UpdateCallCount);
            Assert.Equal(new[] { "A", "Mine" }, gateway.Writes[0].Tags);
            Assert.Equal(new[] { "Theirs" }, session.UndoRecord.beforeTags);
            Assert.Equal(new[] { "A", "Mine" }, session.UndoRecord.afterTags);
        }

        [Fact]
        public async Task Save_PreflightGetFails_RestoresEditingDraftWithoutPost_ThenRetrySucceeds()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            session.AddDraft("Mine");
            gateway.GetItemHandler = (call, id, ct) =>
            {
                if (call == 2)
                    throw new IOException("preflight down");
                ct.ThrowIfCancellationRequested();
                return Task.FromResult(gateway.ReadStored(id));
            };

            TagSaveResult failed = await session.SaveAsync();

            Assert.Equal(TagSaveOutcome.Failed, failed.Outcome);
            Assert.Equal(TagEditState.Editing, session.State);
            Assert.False(session.IsBusy);
            Assert.Equal(new[] { "A", "Mine" }, session.DraftTags);
            Assert.Equal(new[] { "A" }, session.BaselineTags);
            Assert.True(session.IsDirty);
            Assert.Contains("preflight down", session.ErrorMessage);
            Assert.Contains("preflight down", failed.Error);
            Assert.Equal(0, gateway.UpdateCallCount);
            Assert.Empty(gateway.Writes);

            gateway.GetItemHandler = null;
            TagSaveResult saved = await session.SaveAsync();
            Assert.Equal(TagSaveOutcome.Saved, saved.Outcome);
            Assert.Equal(1, gateway.UpdateCallCount);
            Assert.Equal(new[] { "A", "Mine" }, gateway.Writes[0].Tags);
        }

        [Fact]
        public async Task Save_CancelledDuringPreflight_RestoresEditingWithoutPost_ThenCanRetry()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            session.AddDraft("Mine");
            using (var cts = new CancellationTokenSource())
            {
                gateway.GetItemHandler = (call, id, ct) =>
                {
                    if (call == 2)
                        cts.Cancel();
                    return Task.FromResult(gateway.ReadStored(id));
                };

                TagSaveResult cancelled = await session.SaveAsync(cts.Token);

                Assert.Equal(TagSaveOutcome.Cancelled, cancelled.Outcome);
                Assert.Equal(TagEditState.Editing, session.State);
                Assert.Equal(new[] { "A", "Mine" }, session.DraftTags);
                Assert.Equal(0, gateway.UpdateCallCount);
                Assert.False(session.HasPendingWrite);
                Assert.False(session.IsBusy);
            }

            gateway.GetItemHandler = null;
            TagSaveResult saved = await session.SaveAsync();
            Assert.Equal(TagSaveOutcome.Saved, saved.Outcome);
            Assert.Equal(1, gateway.UpdateCallCount);
        }

        [Fact]
        public async Task Save_PostThrows_EntersPendingConfirmation_PreservesPendingInfoAndBlocksMutationsOrBlindRetry()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            session.AddDraft("Mine");
            gateway.UpdateItemTagsHandler = (call, id, tags, ct) =>
                throw new HttpRequestException("POST response lost");

            TagSaveResult result = await session.SaveAsync();

            Assert.Equal(TagSaveOutcome.PendingConfirmation, result.Outcome);
            Assert.Equal(TagEditState.PendingConfirmation, session.State);
            Assert.Equal(TagEditState.PendingConfirmation, result.State);
            Assert.Contains("未收到成功响应", result.Error);
            Assert.Contains("勿重复保存", session.ErrorMessage);
            Assert.Equal(new[] { "A", "Mine" }, session.DraftTags);
            Assert.Equal(new[] { "A" }, session.BaselineTags);
            Assert.Equal(TagPendingWriteKind.Save, session.PendingKind);
            Assert.True(session.HasPendingWrite);
            Assert.True(session.IsPendingConfirmation);
            Assert.Equal(new[] { "A", "Mine" }, session.PendingDesiredTags);
            Assert.Equal(new[] { "A" }, session.PendingBeforeTags);
            Assert.Null(session.UndoRecord);
            Assert.False(session.IsRetryable);
            Assert.False(session.IsBusy);
            Assert.Equal(1, gateway.UpdateCallCount);
            int callsAfterPending = gateway.Calls.Count;

            TagSaveResult blindRetry = await session.SaveAsync();
            Assert.Equal(TagSaveOutcome.PendingConfirmation, blindRetry.Outcome);
            Assert.Equal(TagEditState.PendingConfirmation, session.State);
            Assert.Equal(callsAfterPending, gateway.Calls.Count);
            Assert.Equal(1, gateway.UpdateCallCount);

            TagDraftEditResult addBlocked = session.AddDraft("Y");
            Assert.False(addBlocked.Succeeded);
            Assert.Contains("尚未确认", addBlocked.Error);
            Assert.False(session.RemoveDraft("A").Succeeded);
            Assert.False(session.RemoveDraftAt(0).Succeeded);
            Assert.False(session.Cancel());
            Assert.Equal(new[] { "A", "Mine" }, session.DraftTags);
            Assert.Equal(TagEditState.PendingConfirmation, session.State);
            Assert.False(session.ReloadLatest());
            Assert.False(session.AcceptLatestBaselineKeepDraft());
        }

        [Fact]
        public async Task Save_ConfirmationGetThrows_EntersPending_ReconcileOnlyReadsAndCompletesSave()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            session.AddDraft("Mine");
            // Begin GET = 1, save preflight GET = 2, confirmation GET = 3.
            gateway.GetItemHandler = (call, id, ct) =>
            {
                if (call == 3)
                    throw new IOException("confirmation connection reset");
                return Task.FromResult(gateway.ReadStored(id));
            };

            TagSaveResult pending = await session.SaveAsync();

            Assert.Equal(TagSaveOutcome.PendingConfirmation, pending.Outcome);
            Assert.Equal(TagEditState.PendingConfirmation, session.State);
            Assert.Contains("回读确认失败", pending.Error);
            Assert.Equal(1, gateway.UpdateCallCount);
            Assert.Null(session.UndoRecord);
            Assert.Equal(new[] { "A", "Mine" }, gateway.ReadStored("item-1").tags);

            TagReconcileResult reconciled = await session.ReconcileAsync();

            Assert.Equal(TagReconcileOutcome.Saved, reconciled.Outcome);
            Assert.Equal(TagEditState.Saved, session.State);
            Assert.Equal(TagEditState.Saved, reconciled.State);
            Assert.False(reconciled.IsRetryable);
            Assert.False(session.HasPendingWrite);
            Assert.Equal(1, gateway.UpdateCallCount);
            Assert.NotNull(session.UndoRecord);
            Assert.Equal(new[] { "A" }, session.UndoRecord.beforeTags);
            Assert.Equal(new[] { "A", "Mine" }, session.UndoRecord.afterTags);
            Assert.Equal(101L, session.UndoRecord.afterLastModified);
            Assert.False(session.IsDirty);
            Assert.Equal(new[] { "A", "Mine" }, session.DraftTags);
            Assert.Equal(new[] { "A", "Mine" }, session.BaselineTags);
        }

        [Fact]
        public async Task Save_ReadbackMismatch_EntersPendingWithoutUndo_ReconcileFindsNotApplied_ThenExplicitRetrySucceeds()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            session.AddDraft("Mine");
            // POST returns 200, but the server did not apply the tags.
            gateway.UpdateItemTagsHandler = (call, id, tags, ct) =>
                Task.FromResult(gateway.ReadStored(id));

            TagSaveResult pending = await session.SaveAsync();

            Assert.Equal(TagSaveOutcome.PendingConfirmation, pending.Outcome);
            Assert.Equal(TagEditState.PendingConfirmation, session.State);
            Assert.Contains("回读标签与目标不一致", pending.Error);
            Assert.Null(session.UndoRecord);
            Assert.Equal(new[] { "A", "Mine" }, session.DraftTags);
            Assert.Equal(new[] { "A", "Mine" }, session.PendingDesiredTags);
            Assert.Equal(new[] { "A" }, session.PendingBeforeTags);
            Assert.Equal(1, gateway.UpdateCallCount);

            TagReconcileResult reconciled = await session.ReconcileAsync();

            Assert.Equal(TagReconcileOutcome.NotApplied, reconciled.Outcome);
            Assert.Equal(TagEditState.NotApplied, session.State);
            Assert.True(reconciled.IsRetryable);
            Assert.True(session.IsRetryable);
            Assert.False(session.HasPendingWrite);
            Assert.Null(session.UndoRecord);
            Assert.Equal(new[] { "A", "Mine" }, session.DraftTags);
            Assert.Equal(new[] { "A" }, session.BaselineTags);
            Assert.Equal(new[] { "A" }, session.LatestRemoteTags);
            Assert.Equal(1, gateway.UpdateCallCount);

            // Explicit second save is now allowed and sends exactly one new POST.
            gateway.UpdateItemTagsHandler = null;
            TagSaveResult saved = await session.SaveAsync();

            Assert.Equal(TagSaveOutcome.Saved, saved.Outcome);
            Assert.Equal(TagEditState.Saved, session.State);
            Assert.Equal(2, gateway.UpdateCallCount);
            Assert.Equal(new[] { "A", "Mine" }, gateway.Writes[1].Tags);
            Assert.NotNull(session.UndoRecord);
        }

        [Fact]
        public async Task Reconcile_AfterPostThrew_WhenRemoteEqualsDesired_CompletesSaveAndRetainsUndo()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            session.AddDraft("Mine");
            gateway.UpdateItemTagsHandler = (call, id, tags, ct) =>
            {
                gateway.ApplyStoredUpdate(id, tags, 101L);
                throw new HttpRequestException("response dropped after apply");
            };
            Assert.Equal(TagSaveOutcome.PendingConfirmation, (await session.SaveAsync()).Outcome);
            int callsBeforeReconcile = gateway.Calls.Count;

            TagReconcileResult result = await session.ReconcileAsync();

            Assert.Equal(TagReconcileOutcome.Saved, result.Outcome);
            Assert.Equal(TagEditState.Saved, session.State);
            Assert.Equal(1, gateway.UpdateCallCount);
            Assert.Equal(
                new[]
                {
                    "key:library-A", "get:item-1", "key:library-A"
                },
                gateway.Calls.GetRange(callsBeforeReconcile, gateway.Calls.Count - callsBeforeReconcile));
            TagUndoRecord undo = session.UndoRecord;
            Assert.NotNull(undo);
            Assert.Equal(new[] { "A" }, undo.beforeTags);
            Assert.Equal(new[] { "A", "Mine" }, undo.afterTags);
            Assert.Equal(101L, undo.afterLastModified);
            Assert.Equal(new[] { "A", "Mine" }, session.BaselineTags);
            Assert.Equal(101L, session.BaselineLastModified);
            Assert.False(session.IsDirty);

            int callsAfter = gateway.Calls.Count;
            TagReconcileResult again = await session.ReconcileAsync();
            Assert.Equal(TagReconcileOutcome.NotPending, again.Outcome);
            Assert.Equal(callsAfter, gateway.Calls.Count);
        }

        [Fact]
        public async Task Reconcile_AfterPostThrew_WhenRemoteEqualsBefore_NotAppliedRetryable_AndExplicitRetryPassesPreflight()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            session.AddDraft("Mine");
            gateway.UpdateItemTagsHandler = (call, id, tags, ct) =>
            {
                // Another writer bumped only the version but left the original tags.
                gateway.ApplyStoredUpdate(id, new[] { "A" }, 200L);
                throw new IOException("POST failed before applying my tags");
            };
            Assert.Equal(TagSaveOutcome.PendingConfirmation, (await session.SaveAsync()).Outcome);

            TagReconcileResult result = await session.ReconcileAsync();

            Assert.Equal(TagReconcileOutcome.NotApplied, result.Outcome);
            Assert.Equal(TagEditState.NotApplied, session.State);
            Assert.True(result.IsRetryable);
            Assert.True(session.IsRetryable);
            Assert.Equal(new[] { "A", "Mine" }, session.DraftTags);
            Assert.Equal(new[] { "A" }, session.BaselineTags);
            Assert.Equal(200L, session.BaselineLastModified);
            Assert.Equal(200L, session.LatestRemoteItem.lastModified);
            Assert.Null(session.UndoRecord);
            Assert.Equal(1, gateway.UpdateCallCount);
            Assert.Equal(TagPendingWriteKind.None, session.PendingKind);

            gateway.UpdateItemTagsHandler = null;
            TagSaveResult saved = await session.SaveAsync();

            Assert.Equal(TagSaveOutcome.Saved, saved.Outcome);
            Assert.Equal(2, gateway.UpdateCallCount);
            Assert.Equal(new[] { "A", "Mine" }, gateway.Writes[1].Tags);
            Assert.Equal(201L, session.BaselineLastModified);
            Assert.Equal(new[] { "A" }, session.UndoRecord.beforeTags);
            Assert.Equal(new[] { "A", "Mine" }, session.UndoRecord.afterTags);
        }

        [Fact]
        public async Task Reconcile_AfterPostThrew_WhenRemoteIsThirdState_EntersConflictWithDraftPreserved()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            session.AddDraft("Mine");
            gateway.UpdateItemTagsHandler = (call, id, tags, ct) =>
            {
                gateway.ApplyStoredUpdate(id, new[] { "Other" }, 300L);
                throw new IOException("POST failed");
            };
            Assert.Equal(TagSaveOutcome.PendingConfirmation, (await session.SaveAsync()).Outcome);

            TagReconcileResult result = await session.ReconcileAsync();

            Assert.Equal(TagReconcileOutcome.Conflict, result.Outcome);
            Assert.Equal(TagEditState.Conflict, session.State);
            Assert.Contains("既不是保存目标也不是原基线", result.Error);
            Assert.Equal(new[] { "A", "Mine" }, session.DraftTags);
            Assert.Equal(new[] { "A" }, session.BaselineTags);
            Assert.Equal(new[] { "Other" }, session.LatestRemoteTags);
            Assert.Equal(300L, session.LatestRemoteItem.lastModified);
            Assert.Equal(TagPendingWriteKind.None, session.PendingKind);
            Assert.Null(session.UndoRecord);
            Assert.Equal(1, gateway.UpdateCallCount);
            Assert.True(session.IsDirty);
        }

        [Fact]
        public async Task Reconcile_WhenNotPending_ReturnsNotPending_WithoutGatewayCalls()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            int callsBefore = gateway.Calls.Count;

            TagReconcileResult result = await session.ReconcileAsync();

            Assert.Equal(TagReconcileOutcome.NotPending, result.Outcome);
            Assert.Equal(TagEditState.Editing, session.State);
            Assert.Equal(callsBefore, gateway.Calls.Count);
            Assert.Equal(0, gateway.UpdateCallCount);
        }
    }
}
