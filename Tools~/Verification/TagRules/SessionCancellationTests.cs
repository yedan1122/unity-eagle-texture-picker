using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using Yedan.EagleTexturePicker;

namespace EagleTexturePicker.TagCoreTests
{
    public sealed class SessionCancellationTests
    {
        [Fact]
        public async Task Save_CancelledDuringPost_EntersPendingWithoutBlindRetry_ReconcileWithFreshTokenCompletes()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            session.AddDraft("Mine");
            using (var cts = new CancellationTokenSource())
            {
                gateway.UpdateItemTagsHandler = (call, id, tags, ct) =>
                {
                    gateway.ApplyStoredUpdate(id, tags, 101L);
                    cts.Cancel();
                    throw new OperationCanceledException(ct);
                };

                TagSaveResult result = await session.SaveAsync(cts.Token);

                Assert.Equal(TagSaveOutcome.PendingConfirmation, result.Outcome);
                Assert.Equal(TagEditState.PendingConfirmation, session.State);
                Assert.False(session.IsRetryable);
                Assert.Equal(new[] { "A", "Mine" }, session.DraftTags);
                Assert.Equal(new[] { "A", "Mine" }, session.PendingDesiredTags);
                Assert.Equal(new[] { "A" }, session.PendingBeforeTags);
                Assert.Null(session.UndoRecord);
                Assert.Equal(1, gateway.UpdateCallCount);
                Assert.Contains("取消", result.Error);
            }

            TagReconcileResult reconciled = await session.ReconcileAsync();

            Assert.Equal(TagReconcileOutcome.Saved, reconciled.Outcome);
            Assert.Equal(TagEditState.Saved, session.State);
            Assert.Equal(1, gateway.UpdateCallCount);
            Assert.NotNull(session.UndoRecord);
            Assert.Equal(101L, session.UndoRecord.afterLastModified);
        }

        [Fact]
        public async Task Reconcile_CancelledDuringRead_RemainsPendingAndWritesNothing_ThenFreshTokenSucceeds()
        {
            EagleItem item = SessionTestKit.Item("A");
            FakeTagGateway gateway = SessionTestKit.GatewayWith(item);
            TagEditSession session = await SessionTestKit.BeginAsync(gateway, item);
            session.AddDraft("Mine");
            gateway.UpdateItemTagsHandler = (call, id, tags, ct) =>
                throw new IOException("POST response lost");
            Assert.Equal(TagSaveOutcome.PendingConfirmation, (await session.SaveAsync()).Outcome);
            Assert.Equal(1, gateway.UpdateCallCount);
            using (var cts = new CancellationTokenSource())
            {
                // Begin GET = 1, save preflight GET = 2, reconcile GET = 3.
                gateway.GetItemHandler = (call, id, ct) =>
                {
                    if (call == 3)
                        cts.Cancel();
                    return Task.FromResult(gateway.ReadStored(id));
                };

                TagReconcileResult cancelled = await session.ReconcileAsync(cts.Token);

                Assert.Equal(TagReconcileOutcome.Cancelled, cancelled.Outcome);
                Assert.Equal(TagEditState.PendingConfirmation, session.State);
                Assert.False(session.IsBusy);
                Assert.False(session.IsRetryable);
                Assert.Equal(TagPendingWriteKind.Save, session.PendingKind);
                Assert.Equal(new[] { "A", "Mine" }, session.PendingDesiredTags);
                Assert.Equal(new[] { "A" }, session.PendingBeforeTags);
                Assert.Equal(new[] { "A", "Mine" }, session.DraftTags);
                Assert.Null(session.UndoRecord);
                Assert.Equal(1, gateway.UpdateCallCount);
                Assert.Contains("核对已取消", cancelled.Error);
            }

            gateway.GetItemHandler = null;
            TagReconcileResult reconciled = await session.ReconcileAsync();

            Assert.Equal(TagReconcileOutcome.NotApplied, reconciled.Outcome);
            Assert.Equal(TagEditState.NotApplied, session.State);
            Assert.True(session.IsRetryable);
            Assert.Equal(1, gateway.UpdateCallCount);
            Assert.Equal(new[] { "A", "Mine" }, session.DraftTags);
        }
    }
}
