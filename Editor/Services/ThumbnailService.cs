using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    internal enum ThumbnailPriority
    {
        Prefetch = 1,
        Visible = 2,
        Current = 3
    }

    internal struct ThumbnailDemand
    {
        public EagleItem item;
        public ThumbnailPriority priority;
    }

    /// <summary>
    /// Owns the grid thumbnail cache, decode queue, prioritization and lifetime
    /// of generated Texture2D objects. It does not know which cards exist; the
    /// view publishes demands and reads textures by stable key.
    /// </summary>
    internal sealed class ThumbnailService : IDisposable
    {
        public const int MaximumDecodeDimension = 512;
        public const long CacheBudgetBytes = 128L * 1024 * 1024;
        public const long AwaitingUploadHighWaterBytes = 32L * 1024 * 1024;
        public const int MaximumUploadsPerTick = 4;
        public const double UploadSoftBudgetMilliseconds = 2.0;

        private sealed class DemandInfo
        {
            public EagleItem item;
            public ThumbnailPriority priority;
            public string key;
            public long sequence;
        }

        private sealed class PendingRequest
        {
            public string key;
            public EagleItem item;
            public ThumbnailPriority priority;
            public long sequence;
            public long epoch;
        }

        private sealed class DecodeOutcome
        {
            public string key;
            public long epoch;
            public int width;
            public int height;
            public byte[] displayRgba;
            public string error;
            public string sourcePath;
            public string knownPath;
        }

        private sealed class CacheEntry
        {
            public string key;
            public Texture2D texture;
            public long bytes;
            public long lastUsed;
        }

        private readonly object _demandLock = new object();
        private readonly Dictionary<string, DemandInfo> _demands = new Dictionary<string, DemandInfo>();
        private readonly Dictionary<string, CacheEntry> _cache = new Dictionary<string, CacheEntry>();
        private readonly List<PendingRequest> _pending = new List<PendingRequest>();
        private readonly List<DecodeOutcome> _readyForUpload = new List<DecodeOutcome>();
        private readonly ConcurrentQueue<DecodeOutcome> _workerCompleted = new ConcurrentQueue<DecodeOutcome>();
        private readonly Dictionary<string, string> _errors = new Dictionary<string, string>();
        private readonly HashSet<string> _failedKeys = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _knownPaths = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly IImageDecoder _decoder;

        private string _libraryKey = string.Empty;
        private string _libraryPath = string.Empty;
        private bool _grayscale;
        private bool _alphaChannel;
        private bool _showTransparency = true;
        private bool _thumbnailQuality = true;
        private long _epoch;
        private int _runningDecodes;
        private long _sequence;
        private long _accessSequence;
        private long _cacheBytes;
        private long _awaitingUploadBytes;
        private bool _disposed;

        public ThumbnailService(IImageDecoder decoder)
        {
            _decoder = decoder ?? throw new ArgumentNullException(nameof(decoder));
            MaximumConcurrentDecodes = Math.Max(2, Math.Min(8, Environment.ProcessorCount));
            EditorApplication.update += Tick;
        }

        public event Action<string> TextureChanged;
        public event Action ProgressChanged;

        public int MaximumConcurrentDecodes { get; set; }
        public int PendingCount { get { return _pending.Count; } }
        public int FailedCount { get { return _failedKeys.Count; } }
        public int RunningDecodes { get { return _runningDecodes; } }
        public int CachedCount { get { return _cache.Count; } }
        public long CacheBytes { get { return _cacheBytes; } }
        public long AwaitingUploadBytes { get { return _awaitingUploadBytes; } }
        public long Epoch { get { return _epoch; } }

        public string GetKey(EagleItem item)
        {
            if (item == null)
                return string.Empty;
            string channelMode = _alphaChannel ? "channel-alpha" : (_grayscale ? "luma" : "rgb");
            return (item.id ?? string.Empty) + "|" +
                   SourceRevision.ForThumbnail(item) + "|" +
                   channelMode + "|" +
                   (_showTransparency ? "alpha-rgba-v22" : "opaque") +
                   (_thumbnailQuality ? "|quality-high" : "|quality-fast");
        }

        public bool Configure(
            string libraryKey, string libraryPath, bool grayscale, bool showTransparency,
            bool alphaChannel = false, bool thumbnailQuality = true)
        {
            if (grayscale && alphaChannel)
                alphaChannel = false; // Luminance wins if a caller supplies both old flags.
            bool changed = false;
            if (!string.Equals(_libraryKey, libraryKey, StringComparison.Ordinal) ||
                !string.Equals(_libraryPath, libraryPath, StringComparison.Ordinal))
            {
                _libraryKey = libraryKey ?? string.Empty;
                _libraryPath = libraryPath ?? string.Empty;
                changed = true;
            }
            if (_grayscale != grayscale || _showTransparency != showTransparency ||
                _alphaChannel != alphaChannel || _thumbnailQuality != thumbnailQuality)
            {
                _grayscale = grayscale;
                _showTransparency = showTransparency;
                _alphaChannel = alphaChannel;
                _thumbnailQuality = thumbnailQuality;
                changed = true;
            }
            if (changed)
                ResetCachesAndQueues();
            return changed;
        }

        /// <summary>
        /// Replaces the complete demand set. Requests outside the set stop being
        /// queued; cached entries are retained subject to the shared LRU budget.
        /// </summary>
        public void SetDemands(IList<ThumbnailDemand> demands)
        {
            if (_disposed)
                return;
            lock (_demandLock)
            {
                _demands.Clear();
                var desiredPending = new HashSet<string>(StringComparer.Ordinal);
                if (demands != null)
                {
                    for (int i = 0; i < demands.Count; i++)
                    {
                        EagleItem item = demands[i].item;
                        if (item == null || string.IsNullOrEmpty(item.id))
                            continue;
                        string key = GetKey(item);
                        DemandInfo existing;
                        if (!_demands.TryGetValue(key, out existing) ||
                            demands[i].priority > existing.priority)
                        {
                            _demands[key] = new DemandInfo
                            {
                                item = item,
                                priority = demands[i].priority,
                                key = key,
                                sequence = ++_sequence
                            };
                        }
                    }
                }

                _pending.RemoveAll(request => !_demands.ContainsKey(request.key));
                for (int i = 0; i < _pending.Count; i++)
                {
                    desiredPending.Add(_pending[i].key);
                    DemandInfo updatedPriority;
                    if (_demands.TryGetValue(_pending[i].key, out updatedPriority))
                    {
                        _pending[i].priority = updatedPriority.priority;
                        _pending[i].item = updatedPriority.item;
                    }
                }

                foreach (DemandInfo demand in _demands.Values)
                {
                    CacheEntry cached;
                    if (_cache.TryGetValue(demand.key, out cached))
                    {
                        cached.lastUsed = ++_accessSequence;
                        continue;
                    }
                    if (desiredPending.Contains(demand.key) || _failedKeys.Contains(demand.key))
                        continue;
                    _pending.Add(new PendingRequest
                    {
                        key = demand.key,
                        item = demand.item,
                        priority = demand.priority,
                        sequence = ++_sequence,
                        epoch = _epoch
                    });
                    desiredPending.Add(demand.key);
                }
            }
            ProgressChanged?.Invoke();
        }

        public Texture2D GetCachedTexture(EagleItem item)
        {
            string key = GetKey(item);
            CacheEntry entry;
            if (_cache.TryGetValue(key, out entry) && entry.texture != null)
            {
                entry.lastUsed = ++_accessSequence;
                return entry.texture;
            }
            return null;
        }

        public bool IsLoading(EagleItem item)
        {
            string key = GetKey(item);
            if (_cache.ContainsKey(key) || _failedKeys.Contains(key))
                return false;
            lock (_demandLock)
            {
                for (int i = 0; i < _pending.Count; i++)
                {
                    if (_pending[i].key == key)
                        return true;
                }
            }
            return _runningDecodes > 0 && _demands.ContainsKey(key);
        }

        public string GetError(EagleItem item)
        {
            string error;
            return _errors.TryGetValue(GetKey(item), out error) ? error : null;
        }

        public void Retry(EagleItem item)
        {
            if (_disposed || item == null)
                return;
            string key = GetKey(item);
            bool found = _failedKeys.Remove(key) | _errors.Remove(key);
            if (!found || !_demands.ContainsKey(key))
                return;
            _pending.Add(new PendingRequest
            {
                key = key,
                item = item,
                priority = ThumbnailPriority.Current,
                sequence = ++_sequence,
                epoch = _epoch
            });
            ProgressChanged?.Invoke();
        }

        public void Tick()
        {
            if (_disposed)
                return;

            bool progressed = false;
            DecodeOutcome outcome;
            while (_workerCompleted.TryDequeue(out outcome))
            {
                if (outcome == null)
                    continue;
                if (_runningDecodes > 0)
                    _runningDecodes--;
                if (outcome.epoch != _epoch)
                    continue;
                DemandInfo demand;
                if (!_demands.TryGetValue(outcome.key, out demand))
                    continue;
                if (!string.IsNullOrEmpty(outcome.error))
                {
                    _failedKeys.Add(outcome.key);
                    _errors[outcome.key] = outcome.error;
                    TextureChanged?.Invoke(outcome.key);
                    progressed = true;
                    continue;
                }
                if (!string.IsNullOrEmpty(outcome.knownPath))
                    _knownPaths[outcome.key] = outcome.knownPath;
                _readyForUpload.Add(outcome);
                _awaitingUploadBytes += outcome.displayRgba != null ? outcome.displayRgba.LongLength : 0L;
            }

            UploadReady(ref progressed);
            StartDecodes();
            if (progressed)
                ProgressChanged?.Invoke();
        }

        private void UploadReady(ref bool progressed)
        {
            System.Diagnostics.Stopwatch stopwatch = null;
            int uploaded = 0;
            while (_readyForUpload.Count > 0 && uploaded < MaximumUploadsPerTick)
            {
                int bestIndex = SelectNextUploadIndex();
                DecodeOutcome outcome = _readyForUpload[bestIndex];
                DemandInfo demand;
                if (outcome.epoch != _epoch || !_demands.TryGetValue(outcome.key, out demand))
                {
                    _awaitingUploadBytes -= outcome.displayRgba != null ? outcome.displayRgba.LongLength : 0L;
                    _readyForUpload.RemoveAt(bestIndex);
                    continue;
                }
                if (uploaded > 0 && stopwatch != null &&
                    stopwatch.Elapsed.TotalMilliseconds >= UploadSoftBudgetMilliseconds)
                    break;
                if (stopwatch == null)
                    stopwatch = System.Diagnostics.Stopwatch.StartNew();

                _readyForUpload.RemoveAt(bestIndex);
                _awaitingUploadBytes -= outcome.displayRgba != null ? outcome.displayRgba.LongLength : 0L;
                string createError;
                Texture2D texture = UnityTextureFactory.Create(
                    outcome.width, outcome.height, outcome.displayRgba,
                    "EagleThumbnail_" + outcome.key, out createError);
                if (texture == null)
                {
                    _failedKeys.Add(outcome.key);
                    _errors[outcome.key] = createError ?? "缩略图纹理创建失败。";
                    progressed = true;
                    TextureChanged?.Invoke(outcome.key);
                    uploaded++;
                    continue;
                }
                if (!TryAddCache(outcome.key, texture, outcome.displayRgba.LongLength))
                {
                    UnityEngine.Object.DestroyImmediate(texture);
                    _failedKeys.Add(outcome.key);
                    _errors[outcome.key] = "缩略图缓存预算不足，未保留该预览。";
                }
                progressed = true;
                uploaded++;
                TextureChanged?.Invoke(outcome.key);
            }
        }

        private int SelectNextUploadIndex()
        {
            int best = 0;
            ThumbnailPriority bestPriority = ThumbnailPriority.Prefetch;
            for (int i = 0; i < _readyForUpload.Count; i++)
            {
                DemandInfo demand;
                ThumbnailPriority priority = _demands.TryGetValue(_readyForUpload[i].key, out demand)
                    ? demand.priority : ThumbnailPriority.Prefetch;
                if (i == 0 || priority > bestPriority)
                {
                    best = i;
                    bestPriority = priority;
                }
            }
            return best;
        }

        private bool TryAddCache(string key, Texture2D texture, long bytes)
        {
            CacheEntry old;
            if (_cache.TryGetValue(key, out old))
            {
                _cacheBytes -= old.bytes;
                if (old.texture != null)
                    UnityEngine.Object.DestroyImmediate(old.texture);
                _cache.Remove(key);
            }
            if (bytes > CacheBudgetBytes)
                return false;
            while (_cacheBytes + bytes > CacheBudgetBytes && _cache.Count > 0)
            {
                if (!EvictOne())
                    return false;
            }
            _cache[key] = new CacheEntry
            {
                key = key,
                texture = texture,
                bytes = bytes,
                lastUsed = ++_accessSequence
            };
            _cacheBytes += bytes;
            _failedKeys.Remove(key);
            _errors.Remove(key);
            return true;
        }

        private bool EvictOne()
        {
            string candidate = null;
            long oldest = long.MaxValue;
            foreach (CacheEntry entry in _cache.Values)
            {
                if (_demands.ContainsKey(entry.key))
                    continue;
                if (entry.lastUsed < oldest)
                {
                    oldest = entry.lastUsed;
                    candidate = entry.key;
                }
            }
            if (candidate == null)
                return false;
            CacheEntry removed;
            if (!_cache.TryGetValue(candidate, out removed))
                return false;
            _cache.Remove(candidate);
            _cacheBytes -= removed.bytes;
            if (removed.texture != null)
                UnityEngine.Object.DestroyImmediate(removed.texture);
            TextureChanged?.Invoke(candidate);
            return true;
        }

        private void StartDecodes()
        {
            if (_awaitingUploadBytes >= AwaitingUploadHighWaterBytes)
                return;
            while (_runningDecodes < MaximumConcurrentDecodes && _pending.Count > 0 &&
                   _awaitingUploadBytes < AwaitingUploadHighWaterBytes)
            {
                int bestIndex = SelectNextPendingIndex();
                PendingRequest request = _pending[bestIndex];
                _pending.RemoveAt(bestIndex);
                if (request.epoch != _epoch || !_demands.ContainsKey(request.key))
                    continue;
                string knownPath;
                _knownPaths.TryGetValue(request.key, out knownPath);
                string libraryPath = _libraryPath;
                if (_decoder is FreeImageDecoder)
                    FreeImageDecoder.EnsureLoaded();
                _runningDecodes++;
                try
                {
                    Task.Run(() => DecodeWorker(request.key, libraryPath, request.item, request.epoch, knownPath));
                }
                catch
                {
                    _runningDecodes--;
                    throw;
                }
            }
        }

        private int SelectNextPendingIndex()
        {
            int best = 0;
            ThumbnailPriority bestPriority = ThumbnailPriority.Prefetch;
            for (int i = 0; i < _pending.Count; i++)
            {
                if (i == 0 || _pending[i].priority > bestPriority)
                {
                    best = i;
                    bestPriority = _pending[i].priority;
                }
            }
            return best;
        }

        private void DecodeWorker(
            string key, string libraryPath, EagleItem item, long epoch, string knownPath)
        {
            var outcome = new DecodeOutcome { key = key, epoch = epoch };
            try
            {
                string path = knownPath;
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                    path = EagleTextureFiles.FindPreviewSourcePath(libraryPath, item);
                outcome.knownPath = path;
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    outcome.error = "找不到 EAGLE 缩略图或原图（" + Path.Combine(
                        libraryPath ?? string.Empty, "images", (item.id ?? string.Empty) + ".info") + "）。";
                    return;
                }
                outcome.sourcePath = path;
                byte[] bytes = File.ReadAllBytes(path);
                DecodedImage decoded;
                string decodeError;
                if (!_decoder.TryDecode(bytes, _workerMaximumDecodeDimension, out decoded, out decodeError))
                {
                    outcome.error = decodeError ?? "图像解码失败。";
                    return;
                }
                PreviewChannel channel = AlphaAtEpoch(epoch)
                    ? PreviewChannel.Alpha
                    : (_grayscaleAtEpoch(epoch) ? PreviewChannel.Luminance : PreviewChannel.Rgb);
                bool transparency = ShowTransparencyAtEpoch(epoch);
                byte[] display;
                try
                {
                    display = channel == PreviewChannel.Rgb && transparency
                        ? ImagePixels.CopyStraightAlphaRgba(
                            decoded.rgbaBottomUp, decoded.width, decoded.height)
                        : ImagePixels.Transform(
                            decoded.rgbaBottomUp, decoded.width, decoded.height,
                            channel, transparency, PreviewBackground.Checker);
                }
                catch (Exception transformException)
                {
                    outcome.error = "图像预览转换失败：" + transformException.Message;
                    return;
                }
                outcome.width = decoded.width;
                outcome.height = decoded.height;
                outcome.displayRgba = display;
            }
            catch (IOException exception)
            {
                outcome.error = "读取图像失败：" + exception.Message;
            }
            catch (UnauthorizedAccessException exception)
            {
                outcome.error = "读取图像被拒绝：" + exception.Message;
            }
            catch (Exception exception)
            {
                outcome.error = "缩略图解码失败：" + exception.Message;
            }
            finally
            {
                _workerCompleted.Enqueue(outcome);
            }
        }

        // Display options are read by in-flight tasks. They only change under
        // ResetCachesAndQueues (epoch++), so stale outcomes are discarded; these
        // snapshots use ConcurrentDictionary-like atomic replacements below.
        private volatile bool _workerGrayscale;
        private volatile bool _workerAlphaChannel;
        private volatile bool _workerShowTransparency = true;
        private volatile int _workerMaximumDecodeDimension = MaximumDecodeDimension;

        private bool _grayscaleAtEpoch(long epoch)
        {
            return _workerGrayscale;
        }

        private bool AlphaAtEpoch(long epoch)
        {
            return _workerAlphaChannel;
        }

        private bool ShowTransparencyAtEpoch(long epoch)
        {
            return _workerShowTransparency;
        }

        private void ResetCachesAndQueues()
        {
            _epoch++;
            _workerGrayscale = _grayscale;
            _workerAlphaChannel = _alphaChannel;
            _workerShowTransparency = _showTransparency;
            _workerMaximumDecodeDimension = _thumbnailQuality ? MaximumDecodeDimension : 256;
            lock (_demandLock)
            {
                _demands.Clear();
                _pending.Clear();
            }
            _readyForUpload.Clear();
            _awaitingUploadBytes = 0;
            _errors.Clear();
            _failedKeys.Clear();
            _knownPaths.Clear();
            foreach (CacheEntry entry in _cache.Values)
            {
                if (entry.texture != null)
                    UnityEngine.Object.DestroyImmediate(entry.texture);
            }
            _cache.Clear();
            _cacheBytes = 0;
            ProgressChanged?.Invoke();
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            EditorApplication.update -= Tick;
            _epoch++;
            lock (_demandLock)
            {
                _demands.Clear();
                _pending.Clear();
            }
            _readyForUpload.Clear();
            _awaitingUploadBytes = 0;
            foreach (CacheEntry entry in _cache.Values)
            {
                if (entry.texture != null)
                    UnityEngine.Object.DestroyImmediate(entry.texture);
            }
            _cache.Clear();
            _cacheBytes = 0;
            _errors.Clear();
            _failedKeys.Clear();
            _knownPaths.Clear();
            while (_workerCompleted.TryDequeue(out _)) { }
        }
    }
}
