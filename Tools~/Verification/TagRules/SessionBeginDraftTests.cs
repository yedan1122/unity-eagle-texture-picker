using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using Yedan.EagleTexturePicker;

namespace EagleTexturePicker.TagCoreTests
{
    public sealed class SessionBeginDraftTests
    {
        [Fact]
        public async Task BeginEditing_ReReadsLatest_CommitsFreshBaselineDraftAndVersion_NoWrite()
        {
            EagleItem cached = SessionTestKit.Item("item-1", 100L, "Old");
            cached.name = "Cached name";
            EagleItem fresh = SessionTestKit.Item("item-1", 250L, "New", "fresh", " NEW ");
            fresh.name = "Fresh name";
            FakeTagGateway gateway = SessionTestKit.GatewayWith(fresh);
            var session = new TagEditSession(gateway);
            var observedStates = new List<TagEditState>();
            session.Changed += (sender, args) => observedStates.Add(session.State);

            TagBeginResult result = await session.BeginEditingAsync(cached.id, cached, SessionTestKit.LibA);

            Assert.Equal(TagBeginOutcome.Editing, result.Outcome);
            Assert.True(result.Succeeded);
            Assert.True(result.Changed);
            Assert.Null(result.Error);
            Assert.Equal(TagEditState.Editing, result.State);
            Assert.Equal(new[] { "New", "fresh" }, result.Item.tags);
            Assert.Equal(250L, result.Item.lastModified);
            Assert.Equal("Fresh name", result.Item.name);

            Assert.Equal(TagEditState.Editing, session.State);
            Assert.Equal(SessionTestKit.LibA, session.LibraryKey);
            Assert.Equal(SessionTestKit.ItemId, session.ItemId);
            Assert.Equal("Fresh name", session.ItemName);
            Assert.Equal(new[] { "New", "fresh" }, session.DraftTags);
            Assert.Equal(new[] { "New", "fresh" }, session.BaselineTags);
            Assert.Equal(250L, session.BaselineLastModified);
            Assert.Equal(new[] { "New", "fresh" }, session.LatestRemoteTags);
            Assert.Equal(250L, session.LatestRemoteItem.lastModified);
            Assert.False(session.IsDirty);
            Assert.True(result.Changed);
            Assert.Equal(new[] { "key:library-A", "get:item-1", "key:library-A" }, gateway.Calls);
            Assert.Equal(0, gateway.UpdateCallCount);
            Assert.Equal(new[] { TagEditState.Loading, TagEditState.Editing }, observedStates);
        }

        [Fact]
        public async Task BeginEditing_WhenReadFails_RestoresIdleWithoutHalfInitializedState_ThenCanRetry()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            gateway.GetItemHandler = (call, id, ct) =>
            {
                if (call == 1)
                    throw new IOException("读取炸了");
                return Task.FromResult(gateway.ReadStored(id));
            };
            var session = new TagEditSession(gateway);

            TagBeginResult failed = await session.BeginEditingAsync(item.id, item, SessionTestKit.LibA);

            Assert.Equal(TagBeginOutcome.Failed, failed.Outcome);
            Assert.False(failed.Succeeded);
            Assert.Equal(TagEditState.Idle, session.State);
            Assert.Equal(TagEditState.Idle, failed.State);
            Assert.Contains("无法读取最新标签", failed.Error);
            Assert.Contains("读取炸了", session.ErrorMessage);
            Assert.Null(session.ItemId);
            Assert.Equal(Array.Empty<string>(), session.DraftTags);
            Assert.Equal(Array.Empty<string>(), session.BaselineTags);
            Assert.Null(session.LatestRemoteItem);
            Assert.False(session.IsBusy);
            Assert.Equal(0, gateway.UpdateCallCount);
            Assert.Equal(1, gateway.GetCallCount);

            gateway.GetItemHandler = null;
            TagBeginResult retried = await session.BeginEditingAsync(item.id, item, SessionTestKit.LibA);

            Assert.Equal(TagBeginOutcome.Editing, retried.Outcome);
            Assert.Equal(TagEditState.Editing, session.State);
            Assert.Equal(new[] { "A" }, session.DraftTags);
            Assert.Null(session.ErrorMessage);
        }

        [Fact]
        public async Task BeginEditing_WhenReReadFailsFromSaved_RestoresSavedDraftAndUndoRecord()
        {
            EagleItem first = SessionTestKit.Item(SessionTestKit.ItemId, 100L, "A");
            EagleItem second = SessionTestKit.Item(SessionTestKit.OtherItemId, 100L, "Other");
            FakeTagGateway gateway = SessionTestKit.GatewayWithItems(first, second);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, first);
            Assert.True(session.AddDraft("B").Succeeded);
            TagSaveResult saved = await session.SaveAsync();
            Assert.Equal(TagSaveOutcome.Saved, saved.Outcome);
            string[] savedDraft = session.DraftTags;
            TagUndoRecord savedUndo = session.UndoRecord;
            int getCallsBefore = gateway.GetCallCount;
            gateway.GetItemHandler = (call, id, ct) =>
            {
                if (call == getCallsBefore + 1)
                    throw new IOException("temporary");
                return Task.FromResult(gateway.ReadStored(id));
            };

            TagBeginResult result = await session.BeginEditingAsync(second.id, second, SessionTestKit.LibA);

            Assert.Equal(TagBeginOutcome.Failed, result.Outcome);
            Assert.Equal(TagEditState.Saved, session.State);
            Assert.Equal(SessionTestKit.ItemId, session.ItemId);
            Assert.Equal(savedDraft, session.DraftTags);
            Assert.Equal(new[] { "A", "B" }, session.BaselineTags);
            Assert.NotNull(session.UndoRecord);
            Assert.Equal(savedUndo.itemId, session.UndoRecord.itemId);
            Assert.False(session.IsDirty);
            Assert.Equal(1, gateway.UpdateCallCount);
        }

        [Fact]
        public async Task BeginEditing_RejectsDeletedItem_AndMismatchedReturnedId_WithoutEditingState()
        {
            EagleItem cached = SessionTestKit.Item("A");
            EagleItem deleted = SessionTestKit.Item("A");
            deleted.isDeleted = true;
            FakeTagGateway deletedGateway = SessionTestKit.GatewayWith(deleted);
            var deletedSession = new TagEditSession(deletedGateway);

            TagBeginResult deletedResult =
                await deletedSession.BeginEditingAsync(cached.id, cached, SessionTestKit.LibA);

            Assert.Equal(TagBeginOutcome.Rejected, deletedResult.Outcome);
            Assert.Equal(TagEditState.Idle, deletedSession.State);
            Assert.Contains("回收站", deletedResult.Error);
            Assert.Empty(deletedSession.DraftTags);
            Assert.Equal(0, deletedGateway.UpdateCallCount);

            EagleItem other = SessionTestKit.Item(SessionTestKit.OtherItemId, 100L, "Other");
            FakeTagGateway mismatchGateway = SessionTestKit.GatewayWith(other);
            mismatchGateway.GetItemHandler = (call, id, ct) =>
                Task.FromResult(SessionTestKit.Item(SessionTestKit.OtherItemId, 100L, "Other"));
            var mismatchSession = new TagEditSession(mismatchGateway);

            TagBeginResult mismatchResult =
                await mismatchSession.BeginEditingAsync(cached.id, cached, SessionTestKit.LibA);

            Assert.Equal(TagBeginOutcome.Failed, mismatchResult.Outcome);
            Assert.Equal(TagEditState.Idle, mismatchSession.State);
            Assert.Contains("不一致", mismatchResult.Error);
            Assert.Null(mismatchSession.ItemId);
            Assert.Empty(mismatchSession.DraftTags);
            Assert.Equal(0, mismatchGateway.UpdateCallCount);
        }

        [Fact]
        public async Task BeginEditing_RejectsCachedIdMismatch_AndChangedActiveLibrary_NoEditingState()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            var session = new TagEditSession(gateway);

            TagBeginResult cachedMismatch =
                await session.BeginEditingAsync("item-1", SessionTestKit.Item("other", 100L, "X"), SessionTestKit.LibA);

            Assert.Equal(TagBeginOutcome.Rejected, cachedMismatch.Outcome);
            Assert.Equal(TagEditState.Idle, session.State);
            Assert.Empty(gateway.Calls);

            gateway.ActiveLibraryKey = SessionTestKit.LibB;
            TagBeginResult libraryMismatch =
                await session.BeginEditingAsync(item.id, item, SessionTestKit.LibA);

            Assert.Equal(TagBeginOutcome.Rejected, libraryMismatch.Outcome);
            Assert.Equal(TagEditState.Idle, session.State);
            Assert.Contains("素材库", libraryMismatch.Error);
            Assert.Equal(0, gateway.GetCallCount);
            Assert.Equal(0, gateway.UpdateCallCount);
            Assert.Null(session.ItemId);
            Assert.Empty(session.DraftTags);
        }

        [Fact]
        public async Task BeginEditing_Cancelled_PreCancelledOrDuringGet_RestoresIdleWithoutWrite()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway preGateway = SessionTestKit.GatewayWith(item);
            var preSession = new TagEditSession(preGateway);
            using (var preCts = new CancellationTokenSource())
            {
                preCts.Cancel();
                TagBeginResult preResult =
                    await preSession.BeginEditingAsync(item.id, item, SessionTestKit.LibA, preCts.Token);
                Assert.Equal(TagBeginOutcome.Cancelled, preResult.Outcome);
                Assert.Equal(TagEditState.Idle, preSession.State);
                Assert.Empty(preGateway.Calls);
                Assert.Equal(0, preGateway.UpdateCallCount);
            }

            FakeTagGateway midGateway = SessionTestKit.GatewayWith(item);
            var midSession = new TagEditSession(midGateway);
            using (var midCts = new CancellationTokenSource())
            {
                midGateway.GetItemHandler = (call, id, ct) =>
                {
                    midCts.Cancel();
                    return Task.FromResult(midGateway.ReadStored(id));
                };

                TagBeginResult midResult =
                    await midSession.BeginEditingAsync(item.id, item, SessionTestKit.LibA, midCts.Token);

                Assert.Equal(TagBeginOutcome.Cancelled, midResult.Outcome);
                Assert.Equal(TagEditState.Idle, midSession.State);
                Assert.False(midSession.IsBusy);
                Assert.Null(midSession.ItemId);
                Assert.Empty(midSession.DraftTags);
                Assert.Equal(0, midGateway.UpdateCallCount);
            }
        }

        [Fact]
        public async Task BeginEditing_WhileLoading_ForbidsDraftMutationAndCancel()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            var itemGate = new TaskCompletionSource<EagleItem>(TaskCreationOptions.RunContinuationsAsynchronously);
            gateway.GetItemHandler = (call, id, ct) => itemGate.Task;
            var session = new TagEditSession(gateway);

            Task<TagBeginResult> pending = session.BeginEditingAsync(item.id, item, SessionTestKit.LibA);

            Assert.Equal(TagEditState.Loading, session.State);
            Assert.True(session.IsBusy);
            TagDraftEditResult addWhileLoading = session.AddDraft("X");
            Assert.False(addWhileLoading.Succeeded);
            Assert.Contains("正在处理", addWhileLoading.Error);
            Assert.False(session.RemoveDraft("A").Succeeded);
            Assert.False(session.Cancel());
            Assert.Equal(TagEditState.Loading, session.State);
            Assert.Empty(session.DraftTags);

            itemGate.SetResult(gateway.ReadStored(item.id));
            TagBeginResult result = await pending;

            Assert.Equal(TagBeginOutcome.Editing, result.Outcome);
            Assert.Equal(TagEditState.Editing, session.State);
            Assert.True(session.AddDraft("X").Succeeded);
            Assert.Equal(new[] { "A", "X" }, session.DraftTags);
        }

        [Fact]
        public async Task DraftOperations_TrimDeduplicateCaseInsensitivelyAndTrackDirty()
        {
            FakeTagGateway gateway = SessionTestKit.GatewayWith(SessionTestKit.Item("Metal", "Rough"));
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, SessionTestKit.Item("Metal", "Rough"));
            Assert.False(session.IsDirty);

            TagDraftEditResult added = session.AddDraft("  Gloss  ");
            Assert.True(added.Succeeded);
            Assert.True(added.Changed);
            Assert.Equal(new[] { "Metal", "Rough", "Gloss" }, added.DraftTags);
            Assert.Equal(new[] { "Metal", "Rough", "Gloss" }, session.DraftTags);
            Assert.True(session.IsDirty);
            Assert.True(session.IsRetryable == false);

            added.DraftTags[0] = "mutated copy";
            Assert.Equal("Metal", session.DraftTags[0]);

            TagDraftEditResult duplicate = session.AddDraft("gLoSs");
            Assert.False(duplicate.Succeeded);
            Assert.False(duplicate.Changed);
            Assert.Equal("该标签已经在列表里了。", duplicate.Error);
            Assert.Equal("该标签已经在列表里了。", session.ErrorMessage);
            Assert.Equal(new[] { "Metal", "Rough", "Gloss" }, session.DraftTags);

            TagDraftEditResult blank = session.AddDraft("   ");
            Assert.False(blank.Succeeded);
            Assert.Equal("标签不能为空。", blank.Error);
            Assert.Equal(new[] { "Metal", "Rough", "Gloss" }, session.DraftTags);

            TagDraftEditResult removed = session.RemoveDraft(" rough ");
            Assert.True(removed.Succeeded);
            Assert.Equal(new[] { "Metal", "Gloss" }, session.DraftTags);
            Assert.True(session.IsDirty);

            TagDraftEditResult missing = session.RemoveDraft("missing");
            Assert.False(missing.Succeeded);
            Assert.Equal("草稿中没有该标签。", missing.Error);
            TagDraftEditResult badIndex = session.RemoveDraftAt(20);
            Assert.False(badIndex.Succeeded);
            Assert.Equal("标签索引无效。", badIndex.Error);
            Assert.False(session.RemoveDraft(" ").Succeeded);

            Assert.True(session.RemoveDraftAt(1).Succeeded);
            Assert.Equal(new[] { "Metal" }, session.DraftTags);
            Assert.True(session.RemoveDraft(" METAL ").Succeeded);
            Assert.Empty(session.DraftTags);
            Assert.True(session.IsDirty);

            Assert.True(session.AddDraft("Rough").Succeeded);
            Assert.True(session.AddDraft("metal").Succeeded);
            Assert.Equal(new[] { "Rough", "metal" }, session.DraftTags);
            Assert.False(session.IsDirty);
            Assert.Equal(0, gateway.UpdateCallCount);
        }

        [Fact]
        public async Task Cancel_DiscardsDraftWithoutWrite_AndCannotCancelWhileSaving()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            Assert.True(session.AddDraft("B").Succeeded);
            Assert.True(session.IsDirty);

            Assert.True(session.Cancel());
            Assert.Equal(TagEditState.Idle, session.State);
            Assert.Empty(session.DraftTags);
            Assert.Empty(session.BaselineTags);
            Assert.Null(session.LatestRemoteItem);
            Assert.False(session.IsDirty);
            Assert.False(session.Cancel());
            Assert.Equal(0, gateway.UpdateCallCount);

            Assert.False(session.AddDraft("never").Succeeded);
            TagEditSession second = await SessionTestKit.BeginAsync(gateway, item);
            Assert.True(second.AddDraft("B").Succeeded);
            var postGate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            gateway.UpdateItemTagsHandler = async (call, id, tags, ct) =>
            {
                await postGate.Task;
                return gateway.ApplyStoredUpdate(id, tags);
            };

            Task<TagSaveResult> pendingSave = second.SaveAsync();
            Assert.Equal(TagEditState.Saving, second.State);
            Assert.True(second.IsBusy);
            Assert.False(second.Cancel());
            Assert.Equal(TagEditState.Saving, second.State);
            TagDraftEditResult addDuringSave = second.AddDraft("C");
            Assert.False(addDuringSave.Succeeded);
            Assert.Contains("正在处理", addDuringSave.Error);
            Assert.False(second.RemoveDraft("B").Succeeded);
            Assert.False(second.RemoveDraftAt(0).Succeeded);
            Assert.Equal(new[] { "A", "B" }, second.DraftTags);

            postGate.SetResult(true);
            TagSaveResult saved = await pendingSave;
            Assert.Equal(TagSaveOutcome.Saved, saved.Outcome);
            Assert.Equal(TagEditState.Saved, second.State);
            Assert.Equal(new[] { "A", "B" }, second.DraftTags);
        }

        [Fact]
        public async Task ChangedEvent_FiresOnLoadingEditingDraftAndCancel()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            var session = new TagEditSession(gateway);
            var states = new List<TagEditState>();
            int notifications = 0;
            session.Changed += (sender, args) =>
            {
                notifications++;
                states.Add(session.State);
            };

            await session.BeginEditingAsync(item.id, item, SessionTestKit.LibA);
            Assert.Equal(new[] { TagEditState.Loading, TagEditState.Editing }, states);

            session.AddDraft("B");
            Assert.Equal(TagEditState.Editing, states[2]);
            int beforeError = notifications;
            session.AddDraft("b");
            Assert.Equal(beforeError + 1, notifications);
            Assert.Equal(TagEditState.Editing, session.State);

            session.Cancel();
            Assert.Equal(TagEditState.Idle, states[states.Count - 1]);
            Assert.True(notifications >= 5);
        }
    }
}
