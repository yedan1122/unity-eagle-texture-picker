using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    internal enum TextureTrialPhase
    {
        Idle = 0,
        Decoding = 1,
        Active = 2,
        Restored = 3,
        Conflict = 4,
        Unsupported = 5,
        Failed = 6,
        Disposed = 7
    }

    internal sealed class TextureTrialStatus
    {
        public TextureTrialPhase phase;
        public string message = string.Empty;
        public string candidateId = string.Empty;
        public string candidateName = string.Empty;
        public string sourceRevision = string.Empty;
        public int generation;
        public int rendererCount;
        public int materialSlotCount;
        public string previewScope = string.Empty;
        public string skippedScope = string.Empty;
        public bool canRestore;
        public bool hasTemporaryTexture;
        public bool usesMaterialPropertyBlock;
    }

    internal sealed class TextureTrialMetrics
    {
        public int temporaryTexturesCreated;
        public int temporaryTexturesReleased;
        public int liveTemporaryTextures;
        public long liveTemporaryTextureBytes;
        public long peakLiveTemporaryTextureBytes;
        public int staleCompletionsDiscarded;
        public double lastSamplingRoundTripMs;
        public double peakSamplingRoundTripMs;
        public int totalTrialsStarted;
        public int totalTrialFailures;
    }

    /// <summary>
    /// Owns one uncommitted real-time trial only. It decodes an EAGLE original
    /// into a hidden in-memory Texture2D and paints MaterialPropertyBlocks on
    /// live Mesh/SkinnedMesh/ParticleSystem renderers. It never calls
    /// AssetDatabase, never mutates the bound Material, never changes particle
    /// simulation state and never persists a candidate/render override.
    /// </summary>
    internal sealed class TextureTrialSession : IDisposable
    {
        private const long MaximumTrialPixels = 64L * 1024 * 1024;

        private sealed class ScopeEntry
        {
            public Renderer renderer;
            public Material material;
            public int materialIndex;
            public string rendererType;
        }

        private sealed class OverlayState
        {
            public Renderer renderer;
            public int materialIndex;
            public MaterialPropertyBlock baseline;
            public bool baselineEmpty;
            public Texture baselineTexture;
            public Shader shader;
        }

        private sealed class DecodeCompletion
        {
            public int generation;
            public bool success;
            public string error;
            public DecodedImage decoded;
        }

        private readonly IImageDecoder _decoder;
        private readonly EagleTextureImporter _importer;
        private readonly ConcurrentQueue<DecodeCompletion> _completed =
            new ConcurrentQueue<DecodeCompletion>();
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private readonly List<OverlayState> _overlays = new List<OverlayState>();
        private readonly List<ScopeEntry> _scopeEntries = new List<ScopeEntry>();
        private CancellationTokenSource _decodeCts;
        private Texture2D _trialTexture;
        private EagleItem _candidate;
        private UnityTargetBinding _binding;
        private string _libraryKey = string.Empty;
        private string _libraryPath = string.Empty;
        private string _sourceRevision = string.Empty;
        private string _phaseMessage = string.Empty;
        private string _previewScope = string.Empty;
        private string _skippedScope = string.Empty;
        private TextureTrialPhase _phase = TextureTrialPhase.Idle;
        private int _generation;
        private int _rendererCount;
        private int _materialSlotCount;
        private bool _disposed;
        private long _requestStartedTimestamp;
        private int _createdTextures;
        private int _releasedTextures;
        private int _liveTextures;
        private long _liveTextureBytes;
        private long _peakTextureBytes;
        private int _staleDiscarded;
        private int _trialsStarted;
        private int _trialFailures;
        private double _lastRoundTripMs;
        private double _peakRoundTripMs;

        public TextureTrialSession(
            IImageDecoder decoder, EagleTextureImporter importer)
        {
            _decoder = decoder ?? throw new ArgumentNullException(nameof(decoder));
            _importer = importer ?? throw new ArgumentNullException(nameof(importer));
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
            EditorSceneManager.sceneSaving += OnSceneSaving;
        }

        public event Action Changed;

        public TextureTrialPhase Phase { get { return _phase; } }
        public bool IsActive
        {
            get { return _phase == TextureTrialPhase.Active || _phase == TextureTrialPhase.Decoding; }
        }
        public bool IsTrying
        {
            get { return _phase == TextureTrialPhase.Active && _trialTexture != null && _overlays.Count > 0; }
        }
        public bool HasTemporaryTexture { get { return _trialTexture != null; } }
        public EagleItem Candidate { get { return _candidate; } }
        public string SourceRevision { get { return _sourceRevision ?? string.Empty; } }
        public TextureTrialStatus Status
        {
            get
            {
                return new TextureTrialStatus
                {
                    phase = _phase,
                    message = _phaseMessage ?? string.Empty,
                    candidateId = _candidate != null ? _candidate.id : string.Empty,
                    candidateName = _candidate != null ? _candidate.name : string.Empty,
                    sourceRevision = _sourceRevision ?? string.Empty,
                    generation = _generation,
                    rendererCount = _rendererCount,
                    materialSlotCount = _materialSlotCount,
                    previewScope = _previewScope ?? string.Empty,
                    skippedScope = _skippedScope ?? string.Empty,
                    canRestore = _overlays.Count > 0,
                    hasTemporaryTexture = _trialTexture != null,
                    usesMaterialPropertyBlock = _overlays.Count > 0
                };
            }
        }

        public string PreviewScope { get { return _previewScope ?? string.Empty; } }
        public string SkippedScope { get { return _skippedScope ?? string.Empty; } }
        public TextureTrialMetrics Metrics
        {
            get
            {
                return new TextureTrialMetrics
                {
                    temporaryTexturesCreated = _createdTextures,
                    temporaryTexturesReleased = _releasedTextures,
                    liveTemporaryTextures = _liveTextures,
                    liveTemporaryTextureBytes = _liveTextureBytes,
                    peakLiveTemporaryTextureBytes = _peakTextureBytes,
                    staleCompletionsDiscarded = _staleDiscarded,
                    lastSamplingRoundTripMs = _lastRoundTripMs,
                    peakSamplingRoundTripMs = _peakRoundTripMs,
                    totalTrialsStarted = _trialsStarted,
                    totalTrialFailures = _trialFailures
                };
            }
        }

        public void BindTarget(UnityTargetBinding binding, string libraryKey, string libraryPath)
        {
            if (_disposed)
                return;
            EndActiveTrial("目标已重新绑定；已还原之前的试贴，候选保留。", true);
            _binding = binding;
            _libraryKey = libraryKey ?? string.Empty;
            _libraryPath = libraryPath ?? string.Empty;
            if (_binding == null)
            {
                _phase = TextureTrialPhase.Idle;
                _phaseMessage = "未绑定材质目标。";
            }
            else
            {
                _phase = TextureTrialPhase.Idle;
                _phaseMessage = "已绑定材质目标，选择纹理即可试贴。";
            }
            Changed?.Invoke();
        }

        public void ClearBinding(string reason = null)
        {
            if (_disposed)
                return;
            EndActiveTrial(reason ?? "目标已解除；已还原试贴，候选保留。", true);
            _binding = null;
            _phase = TextureTrialPhase.Idle;
            _phaseMessage = reason ?? "未绑定材质目标。";
            Changed?.Invoke();
        }

        public void NotifyLibraryChanged(string libraryKey, string libraryPath)
        {
            if (_disposed)
                return;
            string key = libraryKey ?? string.Empty;
            string path = libraryPath ?? string.Empty;
            if (string.Equals(_libraryKey, key, StringComparison.Ordinal) &&
                string.Equals(_libraryPath, path, StringComparison.Ordinal))
                return;
            EndActiveTrial("素材库已切换；试贴已安全结束并还原，候选保留。", true);
            _libraryKey = key;
            _libraryPath = path;
            if (_binding != null)
            {
                _phase = TextureTrialPhase.Idle;
                _phaseMessage = "已切换素材库；重新选择纹理后可试贴当前目标。";
            }
            Changed?.Invoke();
        }

        public TextureTrialStatus RequestTrial(EagleItem item, string libraryKey, string libraryPath)
        {
            if (_disposed)
                return Status;
            if (item == null)
            {
                EndActiveTrial("已恢复原样并保留候选。", true);
                return Status;
            }
            _libraryKey = libraryKey ?? string.Empty;
            _libraryPath = libraryPath ?? string.Empty;
            if (_binding == null || _binding.snapshot == null ||
                _binding.snapshot.kind != PickerTargetKind.MaterialProperty)
            {
                EndActiveTrial("该目标不是材质贴图槽位；实时试贴已降级，仍可正式导入/应用。", true);
                _candidate = TagRules.CloneItem(item);
                _sourceRevision = global::Yedan.EagleTexturePicker.SourceRevision.ForItem(item);
                _phase = TextureTrialPhase.Unsupported;
                _phaseMessage = "当前目标不支持 Renderer MaterialPropertyBlock 试贴；正式导入/应用入口仍可使用。";
                Changed?.Invoke();
                return Status;
            }
            if (_phase == TextureTrialPhase.Conflict)
            {
                // A conflict is never auto-overwritten by moving to the next
                // candidate. User must explicitly reconcile/restore first.
                Changed?.Invoke();
                return Status;
            }

            string validation = UnityTargetAdapter.Validate(_binding.snapshot, _binding.objects);
            if (!string.IsNullOrEmpty(validation))
            {
                EndActiveTrial("目标已失效；试贴未启动，候选保留。", true);
                _phase = TextureTrialPhase.Failed;
                _phaseMessage = validation;
                Changed?.Invoke();
                return Status;
            }

            // Restore the previous trial before changing candidate while the
            // old target is known good. If external edits caused a conflict,
            // do not overwrite them.
            if (_overlays.Count > 0 || _trialTexture != null)
            {
                bool conflicted = RestoreOverlaysAndRelease();
                if (conflicted)
                {
                    _phase = TextureTrialPhase.Conflict;
                    _phaseMessage = "Renderer 的 PropertyBlock 已被外部修改；未覆盖外部状态，请先“恢复原样”核对。";
                    Changed?.Invoke();
                    return Status;
                }
            }

            _candidate = TagRules.CloneItem(item);
            _sourceRevision = global::Yedan.EagleTexturePicker.SourceRevision.ForItem(item);
            int generation = ++_generation;
            CancelDecode();
            _decodeCts = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
            CancellationToken token = _decodeCts.Token;
            if (!BuildScope(out string scopeError))
            {
                _phase = TextureTrialPhase.Unsupported;
                _phaseMessage = scopeError;
                Changed?.Invoke();
                return Status;
            }
            _phase = TextureTrialPhase.Decoding;
            _phaseMessage = "正在读取并解码 EAGLE 原图（仅内存临时纹理，不写 Assets）…";
            _trialsStarted++;
            _requestStartedTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
            Changed?.Invoke();
            _ = DecodeAsync(generation, TagRules.CloneItem(item), _libraryKey, _libraryPath, token);
            return Status;
        }

        public TextureTrialStatus RestoreOriginal(bool keepCandidate = true)
        {
            if (_disposed)
                return Status;
            EndActiveTrial(null, keepCandidate);
            Changed?.Invoke();
            return Status;
        }

        /// <summary>Stops trial strictly before a formal commit submission.</summary>
        internal TextureTrialStatus StopForCommit()
        {
            if (_disposed)
                return Status;
            EndActiveTrial("试贴覆盖已清除；准备正式校验、导入与写入。", false);
            Changed?.Invoke();
            return Status;
        }

        private void EndActiveTrial(string message, bool keepCandidate)
        {
            if (_disposed)
                return;
            _generation++;
            CancelDecode();
            bool conflict = RestoreOverlaysAndRelease();
            if (!keepCandidate)
                _candidate = null;
            if (conflict)
            {
                _phase = TextureTrialPhase.Conflict;
                _phaseMessage = "Renderer PropertyBlock 已发生外部变化；未覆盖外部状态。";
            }
            else if (_phase == TextureTrialPhase.Active || _phase == TextureTrialPhase.Decoding ||
                     _phase == TextureTrialPhase.Restored || _phase == TextureTrialPhase.Failed ||
                     _phase == TextureTrialPhase.Unsupported || _phase == TextureTrialPhase.Conflict)
            {
                _phase = TextureTrialPhase.Restored;
                _phaseMessage = message ?? "已恢复原样。";
            }
            _rendererCount = 0;
            _materialSlotCount = 0;
        }

        private bool BuildScope(out string failure)
        {
            failure = string.Empty;
            _scopeEntries.Clear();
            _previewScope = string.Empty;
            _skippedScope = string.Empty;
            _rendererCount = 0;
            _materialSlotCount = 0;
            if (_binding == null || _binding.snapshot == null ||
                _binding.snapshot.kind != PickerTargetKind.MaterialProperty)
            {
                failure = "当前目标不是材质贴图槽位，实时试贴不可用。";
                return false;
            }
            string propertyName = _binding.snapshot.materialPropertyName;
            if (string.IsNullOrEmpty(propertyName))
            {
                failure = "目标材质属性名为空，实时试贴不可用。";
                return false;
            }
            Renderer[] renderers;
            try
            {
                renderers = UnityEngine.Object.FindObjectsByType<Renderer>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None);
            }
            catch (Exception exception)
            {
                failure = "无法枚举场景 Renderer：" + exception.Message;
                return false;
            }
            var rendererTypes = new HashSet<string>(StringComparer.Ordinal);
            var skipped = new HashSet<string>(StringComparer.Ordinal);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var matchedRenderers = new HashSet<Renderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || EditorUtility.IsPersistent(renderer))
                    continue;
                try
                {
                    if (!renderer.gameObject.scene.IsValid())
                        continue;
                }
                catch { continue; }
                string typeName = renderer.GetType().Name;
                bool supported = renderer is MeshRenderer ||
                                 renderer is SkinnedMeshRenderer ||
                                 renderer is ParticleSystemRenderer;
                Material[] shared = renderer.sharedMaterials;
                for (int slot = 0; slot < shared.Length; slot++)
                {
                    Material used = shared[slot];
                    if (used == null)
                        continue;
                    bool matchesTarget = false;
                    for (int t = 0; t < _binding.objects.Length; t++)
                        if (ReferenceEquals(used, _binding.objects[t]))
                        {
                            matchesTarget = true;
                            break;
                        }
                    if (!matchesTarget)
                        continue;
                    matchedRenderers.Add(renderer);
                    if (!supported)
                    {
                        skipped.Add(typeName);
                        continue;
                    }
                    string key = renderer.GetInstanceID() + ":" + slot;
                    if (!seen.Add(key))
                        continue;
                    _scopeEntries.Add(new ScopeEntry
                    {
                        renderer = renderer,
                        material = used,
                        materialIndex = slot,
                        rendererType = typeName
                    });
                    rendererTypes.Add(typeName);
                    _materialSlotCount++;
                }
            }
            _rendererCount = matchedRenderers.Count;
            if (_scopeEntries.Count == 0)
            {
                _previewScope = "预览 Renderer：0";
                _skippedScope = skipped.Count > 0
                    ? "忽略不支持的 Renderer 类型：" + string.Join("、", new List<string>(skipped).ToArray())
                    : string.Empty;
                failure = skipped.Count > 0
                    ? "目标仅被暂不支持 PropertyBlock 试贴的 Renderer 使用（" +
                      string.Join("、", new List<string>(skipped).ToArray()) + "）；实时试贴降级，不伪造效果。"
                    : "当前场景没有使用目标材质的 Mesh / SkinnedMesh / ParticleSystem Renderer；实时试贴降级，不伪造效果。仍可正式导入/应用。";
                return false;
            }
            _previewScope = "预览范围：" + _rendererCount + " 个 Renderer · " + _materialSlotCount +
                            " 个材质槽（" + string.Join("、", new List<string>(rendererTypes).ToArray()) + "）";
            _skippedScope = skipped.Count > 0
                ? "跳过不支持的 Renderer：" + string.Join("、", new List<string>(skipped).ToArray())
                : string.Empty;
            return true;
        }

        private async Task DecodeAsync(
            int generation, EagleItem item, string libraryKey, string libraryPath, CancellationToken token)
        {
            DecodeCompletion completion = new DecodeCompletion { generation = generation };
            try
            {
                string extension = TextureImportRules.NormalizeExtension(item.ext);
                if (!TextureImportRules.IsImportableExtension(extension))
                    throw new InvalidOperationException("素材格式 ." + extension + " 不支持实时试贴。");
                string path = await _importer.ResolveOriginalFilePathAsync(
                    item, libraryPath, extension, token).ConfigureAwait(false);
                byte[] bytes = await Task.Run(() => File.ReadAllBytes(path), token).ConfigureAwait(false);
                DecodedImage decoded = null;
                string error = null;
                bool ok = await Task.Run(() =>
                {
                    if (_decoder is FreeImageDecoder)
                        FreeImageDecoder.EnsureLoaded();
                    return _decoder.TryDecode(bytes, 0, out decoded, out error);
                }, token).ConfigureAwait(false);
                if (!ok || decoded == null || decoded.width <= 0 || decoded.height <= 0 ||
                    decoded.rgbaBottomUp == null ||
                    decoded.rgbaBottomUp.LongLength < (long)decoded.width * decoded.height * 4)
                    throw new InvalidOperationException(string.IsNullOrEmpty(error)
                        ? "原图解码失败，无法试贴。" : error);
                if ((long)decoded.width * decoded.height > MaximumTrialPixels)
                    throw new InvalidOperationException(
                        "原图 " + decoded.width + "×" + decoded.height +
                        " 超出实时试贴内存上限；已降级，不写 Assets。");
                completion.success = true;
                completion.decoded = decoded;
            }
            catch (OperationCanceledException) { return; }
            catch (Exception exception)
            {
                completion.success = false;
                completion.error = exception.Message;
            }
            _completed.Enqueue(completion);
        }

        private void Tick()
        {
            if (_disposed)
                return;
            DecodeCompletion done;
            while (_completed.TryDequeue(out done))
            {
                if (done.generation != _generation || _phase != TextureTrialPhase.Decoding)
                {
                    if (done.generation != _generation)
                        _staleDiscarded++;
                    continue;
                }
                if (!done.success)
                {
                    _phase = TextureTrialPhase.Failed;
                    _phaseMessage = done.error ?? "原图解码失败，试贴未启动。";
                    _trialFailures++;
                    _rendererCount = 0;
                    _materialSlotCount = 0;
                    Changed?.Invoke();
                    continue;
                }
                CompleteDecode(done);
            }
            if (_phase == TextureTrialPhase.Active)
                PollExternalConflict();
        }

        private void CompleteDecode(DecodeCompletion done)
        {
            string error;
            Texture2D texture = UnityTextureFactory.Create(
                done.decoded.width, done.decoded.height, done.decoded.rgbaBottomUp,
                "EAGLE Trial " + (_candidate != null ? _candidate.name : "candidate"), out error);
            if (texture == null)
            {
                _phase = TextureTrialPhase.Failed;
                _phaseMessage = error ?? "临时纹理创建失败。";
                _trialFailures++;
                return;
            }
            long textureBytes = (long)texture.width * texture.height * 4L;
            _createdTextures++;
            _liveTextures++;
            _liveTextureBytes += textureBytes;
            if (_liveTextureBytes > _peakTextureBytes)
                _peakTextureBytes = _liveTextureBytes;
            if (!ApplyOverlays(texture, out error))
            {
                ReleaseOwnedTexture(ref texture, textureBytes);
                _trialFailures++;
                _phase = TextureTrialPhase.Conflict;
                _phaseMessage = error ?? "Renderer PropertyBlock 已被外部修改，试贴未覆盖。";
                Changed?.Invoke();
                return;
            }
            _trialTexture = texture;
            _phase = TextureTrialPhase.Active;
            double elapsedMs = (System.Diagnostics.Stopwatch.GetTimestamp() - _requestStartedTimestamp) *
                               1000.0 / System.Diagnostics.Stopwatch.Frequency;
            _lastRoundTripMs = elapsedMs;
            if (elapsedMs > _peakRoundTripMs)
                _peakRoundTripMs = elapsedMs;
            _phaseMessage = "实时试贴中：" + (_candidate != null ? _candidate.name : "候选") +
                            " · " + _rendererCount + " 个 Renderer / " + _materialSlotCount +
                            " 个材质槽（MaterialPropertyBlock；未写 Assets、未修改材质）";
            Changed?.Invoke();
        }

        private bool ApplyOverlays(Texture2D texture, out string error)
        {
            error = string.Empty;
            _overlays.Clear();
            string propertyName = _binding.snapshot.materialPropertyName;
            for (int i = 0; i < _scopeEntries.Count; i++)
            {
                ScopeEntry entry = _scopeEntries[i];
                Renderer renderer = entry.renderer;
                if (renderer == null)
                {
                    error = "Renderer 已在解码期间销毁，未应用试贴覆盖。";
                    return false;
                }
                Material[] shared = renderer.sharedMaterials;
                if (entry.materialIndex < 0 || entry.materialIndex >= shared.Length ||
                    !ReferenceEquals(shared[entry.materialIndex], entry.material))
                {
                    error = "Renderer 材质槽在解码期间发生外部变化，未应用试贴覆盖。";
                    return false;
                }
                try
                {
                    var baseline = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(baseline, entry.materialIndex);
                    Texture baselineTexture = baseline.GetTexture(propertyName);
                    var composed = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(composed, entry.materialIndex);
                    composed.SetTexture(propertyName, texture);
                    renderer.SetPropertyBlock(composed, entry.materialIndex);
                    _overlays.Add(new OverlayState
                    {
                        renderer = renderer,
                        materialIndex = entry.materialIndex,
                        baseline = baseline,
                        baselineEmpty = baseline.isEmpty,
                        baselineTexture = baselineTexture,
                        shader = entry.material != null ? entry.material.shader : null
                    });
                }
                catch (Exception exception)
                {
                    error = "渲染器试贴覆盖失败：" + exception.Message;
                    for (int r = 0; r < _overlays.Count; r++)
                    {
                        OverlayState previous = _overlays[r];
                        if (previous.renderer != null)
                        {
                            var previousBlock = new MaterialPropertyBlock();
                            previous.renderer.GetPropertyBlock(previousBlock, previous.materialIndex);
                            if (previous.baselineTexture != null)
                            {
                                previousBlock.SetTexture(propertyName, previous.baselineTexture);
                                previous.renderer.SetPropertyBlock(previousBlock, previous.materialIndex);
                            }
                            else
                            {
                                previous.renderer.SetPropertyBlock(
                                    previous.baselineEmpty ? new MaterialPropertyBlock() : previous.baseline,
                                    previous.materialIndex);
                            }
                        }
                    }
                    _overlays.Clear();
                    return false;
                }
            }
            return true;
        }

        private bool RestoreOverlaysAndRelease()
        {
            bool conflict = false;
            string propertyName = _binding != null && _binding.snapshot != null
                ? _binding.snapshot.materialPropertyName : string.Empty;
            for (int i = 0; i < _overlays.Count; i++)
            {
                OverlayState overlay = _overlays[i];
                if (overlay.renderer == null)
                {
                    conflict = true;
                    continue;
                }
                try
                {
                    var current = new MaterialPropertyBlock();
                    overlay.renderer.GetPropertyBlock(current, overlay.materialIndex);
                    Texture currentTexture = current.GetTexture(propertyName);
                    if (!ReferenceEquals(currentTexture, _trialTexture))
                    {
                        // Another tool changed the target property. Do not write
                        // over its state or later claim our restore fixed it.
                        Debug.LogWarning("[Eagle Texture Bridge] 试贴还原检测到目标属性外部变化：" +
                                         (currentTexture != null ? currentTexture.name : "<null>") +
                                         "（原试贴 " + (_trialTexture != null ? _trialTexture.name : "<null>") + "）");
                        conflict = true;
                        continue;
                    }
                    if (overlay.baselineTexture != null)
                    {
                        // A pre-existing texture can be restored in-place, so
                        // keep any other PropertyBlock values in the current
                        // block rather than replacing it wholesale.
                        current.SetTexture(propertyName, overlay.baselineTexture);
                        overlay.renderer.SetPropertyBlock(current, overlay.materialIndex);
                    }
                    else
                    {
                        // MaterialPropertyBlock.SetTexture(name, null) is
                        // rejected by Unity, so removing our target override
                        // needs either the original block or a rebuilt block.
                        // If another tool concurrently changed a known shader
                        // property in this block, preserve those values while
                        // dropping only our target instead of restoring the
                        // stale baseline wholesale.
                        Shader shader = overlay.shader;
                        if (shader == null)
                        {
                            // Target material/shader changed externally. Avoid
                            // pretending the restore is clean; report conflict
                            // and still clear our own override before releasing
                            // the temporary texture.
                            overlay.renderer.SetPropertyBlock(
                                overlay.baselineEmpty ? new MaterialPropertyBlock() : overlay.baseline,
                                overlay.materialIndex);
                            conflict = true;
                        }
                        else if (HasExternalOtherShaderChanges(
                                     overlay.baseline, current, shader, propertyName))
                        {
                            MaterialPropertyBlock rebuilt = RebuildPreservingExternalOtherProperties(
                                current, shader, propertyName);
                            overlay.renderer.SetPropertyBlock(rebuilt, overlay.materialIndex);
                        }
                        else
                        {
                            overlay.renderer.SetPropertyBlock(
                                overlay.baselineEmpty ? new MaterialPropertyBlock() : overlay.baseline,
                                overlay.materialIndex);
                        }
                    }
                }
                catch (Exception)
                {
                    conflict = true;
                }
            }
            _overlays.Clear();
            ReleaseOwnedTexture(ref _trialTexture, _trialTexture != null
                ? (long)_trialTexture.width * _trialTexture.height * 4L : 0L);
            return conflict;
        }

        private static bool BlockHasProperty(
            MaterialPropertyBlock block, string name, ShaderUtil.ShaderPropertyType type)
        {
            switch (type)
            {
                case ShaderUtil.ShaderPropertyType.Color: return block.HasColor(name);
                case ShaderUtil.ShaderPropertyType.Vector: return block.HasVector(name);
                case ShaderUtil.ShaderPropertyType.Float:
                case ShaderUtil.ShaderPropertyType.Range: return block.HasFloat(name);
                case ShaderUtil.ShaderPropertyType.TexEnv: return block.HasTexture(name);
                default: return block.HasProperty(name);
            }
        }

        private static bool NearlyEqual(float a, float b)
        {
            return Math.Abs(a - b) <= 0.00001f;
        }

        private static bool BlockValuesEqual(
            MaterialPropertyBlock a, MaterialPropertyBlock b, string name,
            ShaderUtil.ShaderPropertyType type)
        {
            switch (type)
            {
                case ShaderUtil.ShaderPropertyType.Color:
                {
                    Color ca = a.GetColor(name);
                    Color cb = b.GetColor(name);
                    return NearlyEqual(ca.r, cb.r) && NearlyEqual(ca.g, cb.g) &&
                           NearlyEqual(ca.b, cb.b) && NearlyEqual(ca.a, cb.a);
                }
                case ShaderUtil.ShaderPropertyType.Vector:
                {
                    Vector4 va = a.GetVector(name);
                    Vector4 vb = b.GetVector(name);
                    return NearlyEqual(va.x, vb.x) && NearlyEqual(va.y, vb.y) &&
                           NearlyEqual(va.z, vb.z) && NearlyEqual(va.w, vb.w);
                }
                case ShaderUtil.ShaderPropertyType.Float:
                case ShaderUtil.ShaderPropertyType.Range:
                    return NearlyEqual(a.GetFloat(name), b.GetFloat(name));
                case ShaderUtil.ShaderPropertyType.TexEnv:
                    return ReferenceEquals(a.GetTexture(name), b.GetTexture(name));
                default:
                    return true;
            }
        }

        private static bool HasExternalOtherShaderChanges(
            MaterialPropertyBlock baseline, MaterialPropertyBlock current,
            Shader shader, string targetProperty)
        {
            try
            {
                int count = ShaderUtil.GetPropertyCount(shader);
                for (int i = 0; i < count; i++)
                {
                    string name = ShaderUtil.GetPropertyName(shader, i);
                    if (string.IsNullOrEmpty(name) ||
                        string.Equals(name, targetProperty, StringComparison.Ordinal))
                        continue;
                    ShaderUtil.ShaderPropertyType type = ShaderUtil.GetPropertyType(shader, i);
                    bool baselineHas = BlockHasProperty(baseline, name, type);
                    bool currentHas = BlockHasProperty(current, name, type);
                    if (baselineHas != currentHas)
                        return true;
                    if (!baselineHas)
                        continue;
                    if (!BlockValuesEqual(baseline, current, name, type))
                        return true;
                }
            }
            catch { return true; }
            return false;
        }

        private static void CopyPropertyValue(
            MaterialPropertyBlock source, MaterialPropertyBlock target,
            string name, ShaderUtil.ShaderPropertyType type)
        {
            switch (type)
            {
                case ShaderUtil.ShaderPropertyType.Color:
                    target.SetColor(name, source.GetColor(name)); break;
                case ShaderUtil.ShaderPropertyType.Vector:
                    target.SetVector(name, source.GetVector(name)); break;
                case ShaderUtil.ShaderPropertyType.Float:
                case ShaderUtil.ShaderPropertyType.Range:
                    target.SetFloat(name, source.GetFloat(name)); break;
                case ShaderUtil.ShaderPropertyType.TexEnv:
                    Texture texture = source.GetTexture(name);
                    if (texture != null)
                        target.SetTexture(name, texture);
                    break;
            }
        }

        private static MaterialPropertyBlock RebuildPreservingExternalOtherProperties(
            MaterialPropertyBlock current, Shader shader, string targetProperty)
        {
            var rebuilt = new MaterialPropertyBlock();
            try
            {
                int count = ShaderUtil.GetPropertyCount(shader);
                for (int i = 0; i < count; i++)
                {
                    string name = ShaderUtil.GetPropertyName(shader, i);
                    if (string.IsNullOrEmpty(name) ||
                        string.Equals(name, targetProperty, StringComparison.Ordinal))
                        continue;
                    ShaderUtil.ShaderPropertyType type = ShaderUtil.GetPropertyType(shader, i);
                    if (BlockHasProperty(current, name, type))
                        CopyPropertyValue(current, rebuilt, name, type);
                }
            }
            catch { }
            return rebuilt;
        }

        private void ReleaseOwnedTexture(ref Texture2D texture, long textureBytes)
        {
            if (texture == null)
                return;
            UnityTextureFactory.Destroy(ref texture);
            if (_liveTextures > 0)
                _liveTextures--;
            _liveTextureBytes = Math.Max(0L, _liveTextureBytes - textureBytes);
            _releasedTextures++;
        }

        private void PollExternalConflict()
        {
            if (_binding == null || _binding.snapshot == null ||
                !string.IsNullOrEmpty(UnityTargetAdapter.Validate(_binding.snapshot, _binding.objects)))
            {
                RestoreOverlaysAndRelease();
                _phase = TextureTrialPhase.Conflict;
                _phaseMessage = "目标材质或 Shader 已外部变化；已停止试贴并还原可恢复的 PropertyBlock，请重新绑定。";
                Changed?.Invoke();
                return;
            }
            string property = _binding.snapshot.materialPropertyName;
            for (int i = 0; i < _overlays.Count; i++)
            {
                OverlayState overlay = _overlays[i];
                if (overlay.renderer == null)
                {
                    RestoreOverlaysAndRelease();
                    _phase = TextureTrialPhase.Conflict;
                    _phaseMessage = "Renderer 已外部销毁；试贴已停止，未改写外部状态。";
                    Changed?.Invoke();
                    return;
                }
                Material[] shared = overlay.renderer.sharedMaterials;
                Material expected = null;
                for (int s = 0; s < _scopeEntries.Count; s++)
                    if (ReferenceEquals(_scopeEntries[s].renderer, overlay.renderer) &&
                        _scopeEntries[s].materialIndex == overlay.materialIndex)
                    { expected = _scopeEntries[s].material; break; }
                if (expected != null && (overlay.materialIndex < 0 ||
                    overlay.materialIndex >= shared.Length ||
                    !ReferenceEquals(shared[overlay.materialIndex], expected)))
                {
                    RestoreOverlaysAndRelease();
                    _phase = TextureTrialPhase.Conflict;
                    _phaseMessage = "Renderer 材质槽已外部更换；试贴已停止并释放临时纹理，未改写持久化材质。";
                    Changed?.Invoke();
                    return;
                }
                try
                {
                    var current = new MaterialPropertyBlock();
                    overlay.renderer.GetPropertyBlock(current, overlay.materialIndex);
                    if (!ReferenceEquals(current.GetTexture(property), _trialTexture))
                    {
                        RestoreOverlaysAndRelease();
                        _phase = TextureTrialPhase.Conflict;
                        _phaseMessage = "Renderer PropertyBlock 被外部工具修改；未覆盖外部状态，试贴已释放。";
                        Changed?.Invoke();
                        return;
                    }
                }
                catch
                {
                    RestoreOverlaysAndRelease();
                    _phase = TextureTrialPhase.Conflict;
                    _phaseMessage = "读取 Renderer PropertyBlock 失败；已停止试贴。";
                    Changed?.Invoke();
                    return;
                }
            }
        }

        private void OnSceneSaving(UnityEngine.SceneManagement.Scene scene, string path)
        {
            EndActiveTrial("场景保存前已还原试贴、保留候选；不会把临时纹理写入场景。", true);
            Changed?.Invoke();
        }

        private void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode ||
                change == PlayModeStateChange.EnteredPlayMode ||
                change == PlayModeStateChange.ExitingPlayMode)
            {
                EndActiveTrial("进入/切换 Play Mode 前已安全结束试贴并还原原状态。", true);
                Changed?.Invoke();
            }
        }

        private void OnBeforeAssemblyReload()
        {
            EndActiveTrial("脚本重载前已还原试贴并释放临时纹理。", true);
        }

        private void CancelDecode()
        {
            if (_decodeCts == null)
                return;
            try { _decodeCts.Cancel(); } catch (ObjectDisposedException) { }
            _decodeCts.Dispose();
            _decodeCts = null;
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            EndActiveTrial("试贴会话已关闭并还原。", false);
            _disposed = true;
            _phase = TextureTrialPhase.Disposed;
            _generation++;
            CancelDecode();
            MicrosDisposeLifetime();
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
            EditorSceneManager.sceneSaving -= OnSceneSaving;
            while (_completed.TryDequeue(out _)) { }
        }

        private void MicrosDisposeLifetime()
        {
            try { _lifetime.Cancel(); } catch (ObjectDisposedException) { }
            _lifetime.Dispose();
        }
    }
}
