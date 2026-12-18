using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    internal enum ApplyGateDecision
    {
        Proceed = 0,
        TargetChanged = 1,
        LibraryChanged = 2,
        TargetInvalid = 3,
        SessionClosed = 4
    }

    /// <summary>
    /// Executes one already-submitted import/apply request. It never looks up
    /// the current selection: the request and target payload are fixed at submit.
    /// Every stage is reported so the caller can journal it before side effects.
    /// </summary>
    internal sealed class ImportAndApplyService
    {
        private readonly EagleTextureImporter _importer;

        public ImportAndApplyService(EagleTextureImporter importer)
        {
            _importer = importer ?? throw new ArgumentNullException(nameof(importer));
        }

        public async Task<ApplyReceipt> ExecuteAsync(
            ApplyRequest request,
            UnityTargetBinding targetBinding,
            Func<ApplyRequest, ApplyGateDecision> checkGate,
            Action<ApplyReceipt> onProgress,
            CancellationToken cancellationToken)
        {
            var receipt = new ApplyReceipt
            {
                requestId = request.requestId,
                libraryKey = request.libraryKey,
                itemId = request.itemSnapshot != null ? request.itemSnapshot.id : string.Empty,
                itemName = request.itemSnapshot != null ? request.itemSnapshot.name : string.Empty,
                sourceRevision = request.sourceRevision ?? string.Empty,
                importFolder = request.importFolder ?? string.Empty,
                targetLabel = request.targetSnapshot != null ? request.targetSnapshot.label : string.Empty,
                targetSummary = DescribeTarget(request.targetSnapshot),
                expectedTargetCount = targetBinding != null && targetBinding.objects != null
                    ? targetBinding.objects.Length : 0
            };

            if (request.itemSnapshot == null || string.IsNullOrEmpty(request.libraryPath))
            {
                return Finish(receipt, ApplyStatus.Failed, "提交的素材请求无效。", "请重新选择纹理。", onProgress);
            }

            receipt.status = ApplyStatus.Validating;
            receipt.message = "正在校验提交内容。";
            Report(receipt, onProgress);

            if (request.HasTarget)
            {
                string validation = UnityTargetAdapter.Validate(
                    request.targetSnapshot,
                    targetBinding != null ? targetBinding.objects : null);
                if (validation != null)
                {
                    return Finish(
                        receipt, ApplyStatus.Failed,
                        validation + " 草稿未导入任何文件。",
                        "请重新从字段入口绑定目标后再提交。",
                        onProgress);
                }
            }

            ApplyStatus executionStage = ApplyStatus.Validating;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                receipt.status = ApplyStatus.ResolvingSource;
                receipt.message = "正在定位原图并准备导入。";
                Report(receipt, onProgress);

                cancellationToken.ThrowIfCancellationRequested();
                receipt.status = ApplyStatus.Importing;
                receipt.message = "正在导入 “" + receipt.itemName + "”…";
                executionStage = ApplyStatus.Importing;
                Report(receipt, onProgress);

                EagleImportResult importResult = await _importer.ImportAsync(
                    request.itemSnapshot,
                    request.libraryPath,
                    request.importFolder,
                    cancellationToken).ConfigureAwait(true);

                receipt.assetPath = importResult.assetPath ?? string.Empty;
                receipt.wasAlreadyImported = importResult.wasAlreadyImported;

                if (!request.HasTarget)
                {
                    UnityTargetAdapter.SelectImportedAsset(importResult.texture);
                    receipt.status = ApplyStatus.ImportedOnly;
                    receipt.message = importResult.wasAlreadyImported
                        ? "已复用当前导入目录中的纹理并选中。"
                        : "已导入并选中纹理。";
                    receipt.nextAction = "需要应用时，请从目标字段入口重新打开并提交。";
                    return Finish(receipt, receipt.status, receipt.message, receipt.nextAction, onProgress);
                }

                receipt.status = ApplyStatus.ReadyToApply;
                receipt.message = "纹理已就绪，等待核对目标会话。";
                executionStage = ApplyStatus.ReadyToApply;
                Report(receipt, onProgress);

                ApplyGateDecision gate = checkGate != null
                    ? checkGate(request) : ApplyGateDecision.Proceed;
                if (gate != ApplyGateDecision.Proceed)
                {
                    string reason;
                    if (gate == ApplyGateDecision.TargetChanged)
                        reason = "已导入，因目标切换未应用。";
                    else if (gate == ApplyGateDecision.LibraryChanged)
                        reason = "已导入，因素材库切换未应用。";
                    else if (gate == ApplyGateDecision.SessionClosed)
                        reason = "已导入，因窗口关闭或会话切换未应用。";
                    else
                        reason = "已导入，但目标已失效，未应用。";
                    receipt.status = ApplyStatus.ImportedOnly;
                    receipt.message = importResult.wasAlreadyImported
                        ? "纹理已在导入目录中；" + reason
                        : reason;
                    receipt.nextAction = "需要写入时，请从当前目标字段重新打开并再次提交。";
                    return Finish(receipt, receipt.status, receipt.message, receipt.nextAction, onProgress);
                }

                receipt.status = ApplyStatus.Applying;
                receipt.message = "正在应用到目标字段…";
                executionStage = ApplyStatus.Applying;
                Report(receipt, onProgress);

                TargetApplyOutcome applyOutcome = UnityTargetAdapter.Apply(
                    request.targetSnapshot, targetBinding.objects, importResult.texture);
                if (applyOutcome.success)
                {
                    receipt.applied = true;
                    receipt.appliedTargetCount = applyOutcome.appliedCount;
                    receipt.status = ApplyStatus.Completed;
                    receipt.message = (importResult.wasAlreadyImported ? "已复用纹理并应用到 " : "已导入并应用到 ") +
                                      applyOutcome.appliedCount + " 个目标。";
                    receipt.nextAction = "可在 Unity 中用 Ctrl+Z 撤销本次字段写入；导入文件保留。";
                    return Finish(receipt, receipt.status, receipt.message, receipt.nextAction, onProgress);
                }

                receipt.status = ApplyStatus.Failed;
                receipt.applied = false;
                receipt.appliedTargetCount = 0;
                receipt.message = "文件已导入到 “" + receipt.assetPath + "”，但未应用：" +
                                  (applyOutcome.error ?? "未知写入错误。");
                receipt.nextAction = "目标字段未改动（或已尝试回退）；请修正目标后重新绑定并显式应用。";
                return Finish(receipt, receipt.status, receipt.message, receipt.nextAction, onProgress);
            }
            catch (OperationCanceledException)
            {
                string message = executionStage == ApplyStatus.Validating
                    ? "操作在导入前已取消，未写入任何内容。"
                    : "操作已中断，导入或应用结果待核对；不会自动重放。";
                ApplyStatus status = executionStage == ApplyStatus.Validating
                    ? ApplyStatus.Canceled : ApplyStatus.NeedsReconcile;
                return Finish(receipt, status, message, "点击“重新核对”检查当前状态。", onProgress);
            }
            catch (TextureImportException exception)
            {
                if (!string.IsNullOrEmpty(exception.AssetPath))
                    receipt.assetPath = exception.AssetPath;
                if (exception.MayHaveCreatedFile || !string.IsNullOrEmpty(exception.AssetPath))
                {
                    receipt.status = ApplyStatus.Failed;
                    receipt.message = "导入未完成" +
                                      (string.IsNullOrEmpty(receipt.assetPath) ? "" : "（路径：" + receipt.assetPath + "）") +
                                      "：" + exception.Message;
                    receipt.nextAction = "请检查导入目录中的残留文件后重试；字段未写入。";
                }
                else
                {
                    receipt.status = ApplyStatus.Failed;
                    receipt.message = exception.Message;
                    receipt.nextAction = "未写入字段；修正素材或连接后重试。";
                }
                return Finish(receipt, receipt.status, receipt.message, receipt.nextAction, onProgress);
            }
            catch (Exception exception)
            {
                receipt.status = executionStage == ApplyStatus.Applying
                    ? ApplyStatus.NeedsReconcile : ApplyStatus.Failed;
                receipt.message = (receipt.status == ApplyStatus.NeedsReconcile
                    ? "应用过程中出现异常，结果待核对：" : "导入失败：") + exception.Message;
                receipt.nextAction = "请重新核对，不会自动重试写入。";
                receipt.updatedAtUtcTicks = DateTime.UtcNow.Ticks;
                if (onProgress != null)
                    onProgress(receipt.Clone());
                return receipt;
            }
        }

        private static string DescribeTarget(TargetSnapshot snapshot)
        {
            if (snapshot == null || snapshot.kind == PickerTargetKind.None)
                return "仅浏览素材";
            string field = snapshot.kind == PickerTargetKind.MaterialProperty
                ? snapshot.materialPropertyName
                : snapshot.propertyPath;
            return snapshot.objectSummary + " · " + field;
        }

        private static ApplyReceipt Finish(
            ApplyReceipt receipt, ApplyStatus status, string message, string nextAction,
            Action<ApplyReceipt> onProgress)
        {
            receipt.status = status;
            receipt.message = message ?? string.Empty;
            receipt.nextAction = nextAction ?? string.Empty;
            receipt.updatedAtUtcTicks = DateTime.UtcNow.Ticks;
            if (onProgress != null)
                onProgress(receipt.Clone());
            return receipt;
        }

        private static void Report(ApplyReceipt receipt, Action<ApplyReceipt> onProgress)
        {
            receipt.updatedAtUtcTicks = DateTime.UtcNow.Ticks;
            if (onProgress != null)
                onProgress(receipt.Clone());
        }
    }
}
