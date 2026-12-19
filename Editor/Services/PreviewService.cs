using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    internal enum PreviewSlot
    {
        Candidate = 0,
        Reference = 1
    }

    internal enum PreviewSourceKind
    {
        Thumbnail = 0,
        DownsampledOriginal = 1,
        Original = 2
    }

    internal sealed class PreviewResource
    {
        public PreviewSlot slot;
        public string itemId;
        public string itemKey;
        public int version;
        public bool isOriginal;
        public PreviewSourceKind sourceKind;
        public int width;
        public int height;
        public byte[] rawRgba;
        public Texture2D texture;
        public int displayVersion;
        public string sourcePath;
    }

    internal sealed class PreviewSlotView
    {
        public PreviewSlot slot;
        public EagleItem item;
        public PreviewResource resource;
        public bool loading;
        public string error;
        public string caption;
    }

    /// <summary>
    /// Separate-budget large-preview service for the candidate and pinned
    /// reference. Fit previews and explicit full-resolution originals have
    /// different identities; a thumbnail/downsample is never labelled 100%.
    /// </summary>
    internal sealed class PreviewService : IDisposable
    {
        public const long PreviewBudgetBytes = 256L * 1024 * 1024;
        public const int FitMaximumDimension = 1024;
        public const long DecoderMaximumPixels = 32L * 1024 * 1024;

        private sealed class SlotState
        {
            public PreviewSlot slot;
            public EagleItem item;
            public string itemKey = string.Empty;
            public int generation;
            public PreviewResource fit;
            public PreviewResource original;
            public bool useOriginal;
            public string error;
            public PreviewResource Active
            {
                get { return useOriginal ? original : fit; }
            }
        }

        private enum JobKind
        {
            DecodeFit = 0,
            DecodeOriginal = 1,
            Transform = 2
        }

        private sealed class WorkerJob
        {
            public JobKind kind;
            public PreviewSlot slot;
            public int generation;
            public int displayVersion;
            public string itemKey;
            public int resourceVersion;
            public EagleItem item;
            public string libraryKey;
            public string libraryPath;
            public byte[] rawRgba;
            public int width;
            public int height;
            public PreviewChannel channel;
            public PreviewBackground background;
            public bool showTransparency;
        }

        private sealed class WorkerOutcome
        {
            public WorkerJob job;
            public int width;
            public int height;
            public byte[] rawRgba;
            public byte[] displayRgba;
            public PreviewSourceKind sourceKind;
            public string sourcePath;
            public string error;
        }

        private readonly IImageDecoder _decoder;
        private readonly SlotState[] _slots = { new SlotState(), new SlotState() };
        private readonly List<WorkerJob> _jobs = new List<WorkerJob>();
        private readonly ConcurrentQueue<WorkerOutcome> _completed = new ConcurrentQueue<WorkerOutcome>();
        private string _libraryKey = string.Empty;
        private string _libraryPath = string.Empty;
        private PreviewChannel _channel = PreviewChannel.Rgb;
        private PreviewBackground _background = PreviewBackground.Checker;
        private bool _showTransparency = true;
        private int _displayVersion = 1;
        private int _resourceVersionCounter;
        private bool _workerBusy;
        private WorkerJob _activeJob;
        private bool _disposed;

        public PreviewService(IImageDecoder decoder)
        {
            _decoder = decoder ?? throw new ArgumentNullException(nameof(decoder));
            _slots[0].slot = PreviewSlot.Candidate;
            _slots[1].slot = PreviewSlot.Reference;
            EditorApplication.update += Tick;
        }

        public event Action Changed;

        public PreviewChannel Channel { get { return _channel; } }
        public PreviewBackground Background { get { return _background; } }
        public bool ShowTransparency { get { return _showTransparency; } }
        public PreviewSlot ActiveSlot { get; set; }
        public string LibraryKey { get { return _libraryKey; } }

        public void ConfigureLibrary(string libraryKey, string libraryPath)
        {
            if (_disposed)
                return;
            if (string.Equals(_libraryKey, libraryKey, StringComparison.Ordinal) &&
                string.Equals(_libraryPath, libraryPath, StringComparison.Ordinal))
                return;
            _libraryKey = libraryKey ?? string.Empty;
            _libraryPath = libraryPath ?? string.Empty;
            SetItems(null, null);
        }

        public void SetItems(EagleItem candidate, EagleItem reference)
        {
            if (_disposed)
                return;
            SetItem(PreviewSlot.Candidate, candidate);
            SetItem(PreviewSlot.Reference, reference);
        }

        private void SetItem(PreviewSlot slot, EagleItem item)
        {
            SlotState state = _slots[(int)slot];
            string key = item == null ? string.Empty : MakeItemKey(item);
            if (string.Equals(state.itemKey, key, StringComparison.Ordinal))
                return;
            state.generation++;
            state.item = item;
            state.itemKey = key;
            state.useOriginal = false;
            state.error = null;
            ReleaseResource(ref state.fit);
            ReleaseResource(ref state.original);
            RemoveJobsFor(state);
            if (item != null)
                EnqueueDecode(state, JobKind.DecodeFit);
            Changed?.Invoke();
        }

        public void SetDisplay(
            PreviewChannel channel, PreviewBackground background, bool showTransparency)
        {
            if (_disposed)
                return;
            if (_channel == channel && _background == background &&
                _showTransparency == showTransparency)
                return;
            if (_channel == channel && _showTransparency == showTransparency)
            {
                // v2.2 layered RGB: background is a UI display layer over the
                // straight-alpha texture. Switching it must not redecode or
                // re-transform cached previews.
                _background = background;
                Changed?.Invoke();
                return;
            }
            _channel = channel;
            _background = background;
            _showTransparency = showTransparency;
            _displayVersion++;
            for (int i = 0; i < _slots.Length; i++)
            {
                SlotState state = _slots[i];
                InvalidateDisplayTexture(state.fit);
                InvalidateDisplayTexture(state.original);
                RemoveTransformJobsFor(state);
                PreviewResource active = state.Active;
                if (active != null && active.rawRgba != null)
                    EnqueueTransform(state, active);
            }
            Changed?.Invoke();
        }

        public void RequestOriginal(PreviewSlot slot)
        {
            if (_disposed)
                return;
            SlotState state = _slots[(int)slot];
            if (state.item == null)
                return;
            state.useOriginal = true;
            state.error = null;
            if (state.original != null)
            {
                if (state.original.texture == null && state.original.rawRgba != null &&
                    !HasOutstandingTransform(state, state.original))
                    EnqueueTransform(state, state.original);
                Changed?.Invoke();
                return;
            }
            long pixelCount = (long)state.item.width * state.item.height;
            if (pixelCount > 0 && pixelCount * 8L > PreviewBudgetBytes)
            {
                state.error = "原图 " + state.item.width + "×" + state.item.height +
                              " 的预览估算超过 256 MiB 预算，保留 Fit 预览；未以低分辨率冒充原图 100%。";
                state.useOriginal = false;
                Changed?.Invoke();
                return;
            }
            if (state.original == null && !HasOutstandingJob(state, JobKind.DecodeOriginal))
                EnqueueDecode(state, JobKind.DecodeOriginal);
            Changed?.Invoke();
        }

        public void RequestFit(PreviewSlot slot)
        {
            if (_disposed)
                return;
            SlotState state = _slots[(int)slot];
            if (state.item == null)
                return;
            state.useOriginal = false;
            state.error = null;
            if (state.fit == null)
            {
                if (!HasOutstandingJob(state, JobKind.DecodeFit))
                    EnqueueDecode(state, JobKind.DecodeFit);
            }
            else if (state.fit.rawRgba != null &&
                     (state.fit.texture == null || state.fit.displayVersion != _displayVersion) &&
                     !HasOutstandingTransform(state, state.fit))
            {
                EnqueueTransform(state, state.fit);
            }
            Changed?.Invoke();
        }

        public PreviewSlotView GetSlot(PreviewSlot slot)
        {
            SlotState state = _slots[(int)slot];
            PreviewResource resource = state.Active;
            string error = state.error;
            bool loading = false;
            if (state.item != null && string.IsNullOrEmpty(error))
            {
                if (resource == null)
                    loading = true;
                else if (resource.texture == null)
                    loading = true;
            }
            string caption = DescribeCaption(state, resource);
            return new PreviewSlotView
            {
                slot = slot,
                item = state.item,
                resource = resource,
                loading = loading,
                error = error,
                caption = caption
            };
        }

        public EagleItem GetItem(PreviewSlot slot)
        {
            return _slots[(int)slot].item;
        }

        public bool IsUsingOriginal(PreviewSlot slot)
        {
            return _slots[(int)slot].useOriginal;
        }

        public long EstimatedBytes
        {
            get
            {
                long total = 0;
                for (int i = 0; i < _slots.Length; i++)
                {
                    total += ResourceBytes(_slots[i].fit);
                    total += ResourceBytes(_slots[i].original);
                }
                return total;
            }
        }

        public void Tick()
        {
            if (_disposed)
                return;
            bool changed = false;
            WorkerOutcome outcome;
            while (_completed.TryDequeue(out outcome))
            {
                _workerBusy = false;
                _activeJob = null;
                if (outcome != null)
                    changed |= HandleOutcome(outcome);
            }
            if (!_workerBusy && _jobs.Count > 0)
            {
                WorkerJob next = _jobs[0];
                _jobs.RemoveAt(0);
                _workerBusy = true;
                _activeJob = next;
                if (_decoder is FreeImageDecoder)
                    FreeImageDecoder.EnsureLoaded();
                try
                {
                    Task.Run(() => RunJob(next));
                }
                catch (Exception exception)
                {
                    _workerBusy = false;
                    _activeJob = null;
                    _completed.Enqueue(new WorkerOutcome { job = next, error = exception.Message });
                }
            }
            if (changed)
                Changed?.Invoke();
        }

        private bool HandleOutcome(WorkerOutcome outcome)
        {
            WorkerJob job = outcome.job;
            SlotState state = _slots[(int)job.slot];
            if (state.generation != job.generation ||
                !string.Equals(state.itemKey, job.itemKey, StringComparison.Ordinal) ||
                !string.Equals(_libraryKey, job.libraryKey, StringComparison.Ordinal) ||
                !string.Equals(_libraryPath, job.libraryPath, StringComparison.Ordinal))
                return false;

            if (!string.IsNullOrEmpty(outcome.error))
            {
                if (job.kind == JobKind.Transform)
                {
                    PreviewResource res = FindResourceByVersion(state, job.resourceVersion);
                    if (res != null)
                        state.error = outcome.error;
                }
                else
                {
                    state.error = outcome.error;
                }
                return true;
            }

            if (job.kind == JobKind.Transform)
            {
                PreviewResource resource = FindResourceByVersion(state, job.resourceVersion);
                if (resource == null || resource.rawRgba == null)
                    return false;
                if (job.displayVersion != _displayVersion)
                {
                    if (ReferenceEquals(resource, state.Active) &&
                        !HasOutstandingTransform(state, resource))
                        EnqueueTransform(state, resource);
                    return false;
                }
                if (!TryCreateDisplayTexture(state, resource, outcome.displayRgba, out string error))
                {
                    state.error = error;
                }
                resource.displayVersion = _displayVersion;
                return true;
            }

            long resourceCost = outcome.rawRgba == null ? 0L : outcome.rawRgba.LongLength * 2L;
            if (resourceCost > PreviewBudgetBytes || EstimatedBytes + resourceCost > PreviewBudgetBytes)
            {
                state.error = "预览资源将超过 256 MiB 预算，已保留较小的预览；未加载这张原图。";
                if (job.kind == JobKind.DecodeOriginal)
                    state.useOriginal = false;
                return true;
            }

            var resource2 = new PreviewResource
            {
                slot = state.slot,
                itemId = job.item.id,
                itemKey = job.itemKey,
                version = ++_resourceVersionCounter,
                isOriginal = job.kind == JobKind.DecodeOriginal,
                sourceKind = outcome.sourceKind,
                width = outcome.width,
                height = outcome.height,
                rawRgba = outcome.rawRgba,
                sourcePath = outcome.sourcePath,
                displayVersion = -1
            };
            if (job.kind == JobKind.DecodeOriginal)
            {
                if (state.original != null)
                    ReleaseResource(ref state.original);
                state.original = resource2;
            }
            else
            {
                if (state.fit != null)
                    ReleaseResource(ref state.fit);
                state.fit = resource2;
            }

            if (ReferenceEquals(resource2, state.Active))
            {
                if (job.displayVersion == _displayVersion && outcome.displayRgba != null)
                {
                    if (!TryCreateDisplayTexture(state, resource2, outcome.displayRgba, out string error))
                        state.error = error;
                    resource2.displayVersion = _displayVersion;
                }
                else
                {
                    EnqueueTransform(state, resource2);
                }
            }
            return true;
        }

        private bool TryCreateDisplayTexture(
            SlotState state, PreviewResource resource, byte[] displayRgba, out string error)
        {
            error = null;
            if (displayRgba == null)
            {
                error = "图像预览转换为空。";
                return false;
            }
            if (EstimatedBytes + resource.rawRgba.LongLength > PreviewBudgetBytes)
            {
                error = "预览纹理超过 256 MiB 预算，未显示该变体。";
                return false;
            }
            string createError;
            Texture2D texture = UnityTextureFactory.Create(
                resource.width, resource.height, displayRgba,
                "EaglePreview_" + resource.itemId + "_" + (resource.isOriginal ? "orig" : "fit"),
                out createError);
            if (texture == null)
            {
                error = createError ?? "创建预览纹理失败。";
                return false;
            }
            if (resource.texture != null)
                UnityEngine.Object.DestroyImmediate(resource.texture);
            resource.texture = texture;
            return true;
        }

        private static string MakeItemKey(EagleItem item)
        {
            return (item.id ?? string.Empty) + "|" + SourceRevision.ForItem(item);
        }

        private void EnqueueDecode(SlotState state, JobKind kind)
        {
            _jobs.Add(new WorkerJob
            {
                kind = kind,
                slot = state.slot,
                generation = state.generation,
                displayVersion = _displayVersion,
                itemKey = state.itemKey,
                item = state.item,
                libraryKey = _libraryKey,
                libraryPath = _libraryPath,
                channel = _channel,
                background = _background,
                showTransparency = _showTransparency
            });
        }

        private void EnqueueTransform(SlotState state, PreviewResource resource)
        {
            if (resource == null || resource.rawRgba == null)
                return;
            if (resource.texture != null)
            {
                UnityEngine.Object.DestroyImmediate(resource.texture);
                resource.texture = null;
            }
            if (resource.rawRgba.LongLength == 0)
                return;
            resource.displayVersion = -1;
            _jobs.Add(new WorkerJob
            {
                kind = JobKind.Transform,
                slot = state.slot,
                generation = state.generation,
                displayVersion = _displayVersion,
                itemKey = state.itemKey,
                resourceVersion = resource.version,
                libraryKey = _libraryKey,
                libraryPath = _libraryPath,
                rawRgba = resource.rawRgba,
                width = resource.width,
                height = resource.height,
                channel = _channel,
                background = _background,
                showTransparency = _showTransparency
            });
        }

        private bool HasQueuedJob(SlotState state, JobKind kind)
        {
            for (int i = 0; i < _jobs.Count; i++)
            {
                WorkerJob job = _jobs[i];
                if (job.slot == state.slot && job.generation == state.generation && job.kind == kind)
                    return true;
            }
            return false;
        }

        private bool HasQueuedTransform(SlotState state, PreviewResource resource)
        {
            if (resource == null)
                return false;
            for (int i = 0; i < _jobs.Count; i++)
            {
                WorkerJob job = _jobs[i];
                if (job.slot == state.slot && job.generation == state.generation &&
                    job.kind == JobKind.Transform && job.resourceVersion == resource.version)
                    return true;
            }
            return false;
        }

        private bool HasOutstandingJob(SlotState state, JobKind kind)
        {
            if (_activeJob != null && _activeJob.slot == state.slot &&
                _activeJob.generation == state.generation && _activeJob.kind == kind)
                return true;
            return HasQueuedJob(state, kind);
        }

        private bool HasOutstandingTransform(SlotState state, PreviewResource resource)
        {
            if (resource == null)
                return false;
            if (_activeJob != null && _activeJob.slot == state.slot &&
                _activeJob.generation == state.generation && _activeJob.kind == JobKind.Transform &&
                _activeJob.resourceVersion == resource.version)
                return true;
            return HasQueuedTransform(state, resource);
        }

        private void RemoveJobsFor(SlotState state)
        {
            _jobs.RemoveAll(job => job.slot == state.slot);
        }

        private void RemoveTransformJobsFor(SlotState state)
        {
            _jobs.RemoveAll(job => job.slot == state.slot && job.kind == JobKind.Transform);
        }

        private PreviewResource FindResourceByVersion(SlotState state, int resourceVersion)
        {
            if (state.fit != null && state.fit.version == resourceVersion)
                return state.fit;
            if (state.original != null && state.original.version == resourceVersion)
                return state.original;
            return null;
        }

        private void InvalidateDisplayTexture(PreviewResource resource)
        {
            if (resource == null)
                return;
            if (resource.texture != null)
            {
                UnityEngine.Object.DestroyImmediate(resource.texture);
                resource.texture = null;
            }
            resource.displayVersion = -1;
        }

        private void ReleaseResource(ref PreviewResource resource)
        {
            if (resource == null)
                return;
            if (resource.texture != null)
                UnityEngine.Object.DestroyImmediate(resource.texture);
            resource.texture = null;
            resource.rawRgba = null;
            resource = null;
        }

        private void RunJob(WorkerJob job)
        {
            var outcome = new WorkerOutcome { job = job };
            try
            {
                if (job.kind == JobKind.Transform)
                {
                    outcome.width = job.width;
                    outcome.height = job.height;
                    outcome.displayRgba = DisplayPixels(job, job.rawRgba, job.width, job.height);
                    return;
                }

                if (job.kind == JobKind.DecodeFit)
                    DecodeFit(job, outcome);
                else
                    DecodeOriginal(job, outcome);
                if (!string.IsNullOrEmpty(outcome.error) || outcome.rawRgba == null)
                    return;
                outcome.displayRgba = DisplayPixels(job, outcome.rawRgba, outcome.width, outcome.height);
            }
            catch (Exception exception)
            {
                outcome.error = "预览处理失败：" + exception.Message;
            }
            finally
            {
                _completed.Enqueue(outcome);
            }
        }

        private static byte[] DisplayPixels(WorkerJob job, byte[] rawRgba, int width, int height)
        {
            return job.channel == PreviewChannel.Rgb && job.showTransparency
                ? ImagePixels.CopyStraightAlphaRgba(rawRgba, width, height)
                : ImagePixels.Transform(rawRgba, width, height,
                    job.channel, job.showTransparency, job.background);
        }

        private void DecodeFit(WorkerJob job, WorkerOutcome outcome)
        {
            string thumbnailPath = EagleTextureFiles.FindThumbnailPath(job.libraryPath, job.item);
            string firstError = null;
            if (!string.IsNullOrEmpty(thumbnailPath) && File.Exists(thumbnailPath))
            {
                if (TryDecodePath(thumbnailPath, FitMaximumDimension, job, outcome))
                {
                    outcome.sourceKind = PreviewSourceKind.Thumbnail;
                    outcome.sourcePath = thumbnailPath;
                    return;
                }
                firstError = outcome.error;
                outcome.error = null;
            }

            string originalPath = EagleTextureFiles.FindOriginalPath(job.libraryPath, job.item);
            if (!string.IsNullOrEmpty(originalPath) && File.Exists(originalPath))
            {
                if (TryDecodePath(originalPath, FitMaximumDimension, job, outcome))
                {
                    outcome.sourceKind = PreviewSourceKind.DownsampledOriginal;
                    outcome.sourcePath = originalPath;
                    return;
                }
                outcome.error = string.IsNullOrEmpty(firstError)
                    ? outcome.error : firstError + "；原图降采样也失败：" + outcome.error;
                return;
            }
            outcome.error = string.IsNullOrEmpty(firstError)
                ? "找不到 EAGLE 缩略图或原图，无法显示适配预览。"
                : firstError + "；且找不到原图可回退。";
        }

        private void DecodeOriginal(WorkerJob job, WorkerOutcome outcome)
        {
            string originalPath = EagleTextureFiles.FindOriginalPath(job.libraryPath, job.item);
            if (string.IsNullOrEmpty(originalPath) || !File.Exists(originalPath))
            {
                outcome.error = "找不到原图文件，无法进入原图 100%；不会用缩略图冒充原图。";
                return;
            }
            if (!TryDecodePath(originalPath, 0, job, outcome))
                return;
            if ((long)outcome.width * outcome.height > DecoderMaximumPixels ||
                outcome.rawRgba.LongLength * 2L > PreviewBudgetBytes)
            {
                outcome.rawRgba = null;
                outcome.error = "原图超过预览预算（单张 256 MiB 估算上限），保留 Fit 预览。";
                return;
            }
            outcome.sourceKind = PreviewSourceKind.Original;
            outcome.sourcePath = originalPath;
        }

        private bool TryDecodePath(
            string path, int maxDimension, WorkerJob job, WorkerOutcome outcome)
        {
            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                DecodedImage image;
                string error;
                if (!_decoder.TryDecode(bytes, maxDimension, out image, out error))
                {
                    outcome.error = error ?? "图像解码失败。";
                    return false;
                }
                outcome.width = image.width;
                outcome.height = image.height;
                outcome.rawRgba = image.rgbaBottomUp;
                return true;
            }
            catch (Exception exception) when (
                exception is IOException || exception is UnauthorizedAccessException)
            {
                outcome.error = "读取原图/缩略图失败：" + exception.Message;
                return false;
            }
        }

        private static string DescribeCaption(SlotState state, PreviewResource resource)
        {
            if (state.item == null)
                return string.Empty;
            if (state.useOriginal)
            {
                if (resource == null)
                    return "正在读取原图…";
                return "原图 100% · " + resource.width + "×" + resource.height +
                       "（DPI 比例 " + EditorGUIUtility.pixelsPerPoint.ToString("0.##") + "）";
            }
            if (resource == null)
                return "正在生成 Fit 预览…";
            string source = resource.sourceKind == PreviewSourceKind.Thumbnail
                ? "来自 EAGLE 缩略图"
                : "来自原图降采样";
            return "Fit 预览 · " + resource.width + "×" + resource.height +
                   "（" + source + "；不表示原图 100%）";
        }

        private static long ResourceBytes(PreviewResource resource)
        {
            if (resource == null || resource.rawRgba == null)
                return 0L;
            return resource.rawRgba.LongLength * (resource.texture != null ? 2L : 1L);
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            EditorApplication.update -= Tick;
            for (int i = 0; i < _slots.Length; i++)
            {
                SlotState state = _slots[i];
                state.generation++;
                state.item = null;
                state.itemKey = string.Empty;
                ReleaseResource(ref state.fit);
                ReleaseResource(ref state.original);
            }
            _jobs.Clear();
            while (_completed.TryDequeue(out _)) { }
        }
    }
}
