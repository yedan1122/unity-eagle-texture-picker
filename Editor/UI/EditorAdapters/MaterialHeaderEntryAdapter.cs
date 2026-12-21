using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    internal sealed class MaterialHeaderCandidate
    {
        public string label;
        public string baseLabel;
        public string propertyName;
        public string friendlyName;
        public string currentTextureName;
        public string currentTextureDimensions;
        public string usageSummary;
        public Texture currentTexture;
        public bool currentTextureUnsupported;
        public bool trialSupported;
        public int applicableCount;
        public int totalCount;
    }

    /// <summary>One real texture slot of one Material, shown as an entry in the workbench rail.</summary>
    internal sealed class MaterialChannelEntry
    {
        public Material material;
        public MaterialHeaderCandidate candidate;

        public string propertyName
        {
            get { return candidate != null ? candidate.propertyName : string.Empty; }
        }

        public string displayName
        {
            get
            {
                if (candidate == null)
                    return string.Empty;
                return string.IsNullOrEmpty(candidate.friendlyName)
                    ? candidate.propertyName : candidate.friendlyName;
            }
        }

        public string currentTextureName
        {
            get { return candidate != null ? candidate.currentTextureName : string.Empty; }
        }

        public Texture currentTexture
        {
            get { return candidate != null ? candidate.currentTexture : null; }
        }

        public bool HasCurrentTexture
        {
            get { return currentTexture != null; }
        }
    }

    internal sealed class MaterialChannelGroup
    {
        public Material material;
        public string materialName = string.Empty;
        public readonly List<MaterialChannelEntry> entries = new List<MaterialChannelEntry>();
    }

    /// <summary>
    /// Read-only inventory of selectable texture slots. It does not bind or
    /// mutate any Material; PickerSessionController keeps the single active
    /// binding and TextureTrialSession keeps all trial/write protections.
    /// </summary>
    internal static class MaterialChannelInventory
    {
        public static Material[] FilterMaterials(UnityEngine.Object[] targets)
        {
            var result = new List<Material>();
            var seen = new HashSet<int>();
            if (targets == null)
                return result.ToArray();
            for (int i = 0; i < targets.Length; i++)
            {
                Material material = targets[i] as Material;
                if (material == null || !seen.Add(material.GetInstanceID()))
                    continue;
                result.Add(material);
            }
            return result.ToArray();
        }

        public static Material[] CollectSceneMaterials(GameObject[] objects)
        {
            var result = new List<Material>();
            var seen = new HashSet<int>();
            if (objects == null)
                return result.ToArray();
            for (int o = 0; o < objects.Length; o++)
            {
                GameObject go = objects[o];
                if (go == null)
                    continue;
                Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < renderers.Length; r++)
                {
                    Renderer renderer = renderers[r];
                    if (renderer == null)
                        continue;
                    Material[] shared = renderer.sharedMaterials;
                    if (shared == null)
                        continue;
                    for (int m = 0; m < shared.Length; m++)
                    {
                        Material material = shared[m];
                        if (material == null || !seen.Add(material.GetInstanceID()))
                            continue;
                        result.Add(material);
                    }
                }
            }
            return result.ToArray();
        }

        public static List<MaterialChannelGroup> BuildGroups(Material[] materials, out string failure)
        {
            failure = string.Empty;
            var groups = new List<MaterialChannelGroup>();
            var seen = new HashSet<int>();
            if (materials == null)
                return groups;
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (material == null || !seen.Add(material.GetInstanceID()))
                    continue;
                string materialFailure;
                List<MaterialHeaderCandidate> candidates =
                    MaterialHeaderEntryAdapter.CollectMaterialCandidates(
                        new UnityEngine.Object[] { material }, out materialFailure);
                if (candidates.Count == 0)
                {
                    if (string.IsNullOrEmpty(failure))
                        failure = materialFailure;
                    continue;
                }
                var group = new MaterialChannelGroup { material = material, materialName = material.name };
                for (int c = 0; c < candidates.Count; c++)
                    group.entries.Add(new MaterialChannelEntry { material = material, candidate = candidates[c] });
                groups.Add(group);
            }
            if (groups.Count == 0 && string.IsNullOrEmpty(failure))
                failure = "当前选择没有可用的材质贴图通道。";
            return groups;
        }

        public static MaterialChannelEntry FindEntry(
            List<MaterialChannelGroup> groups, Material material, string propertyName)
        {
            if (groups == null || material == null || string.IsNullOrEmpty(propertyName))
                return null;
            for (int g = 0; g < groups.Count; g++)
            {
                if (!ReferenceEquals(groups[g].material, material))
                    continue;
                for (int e = 0; e < groups[g].entries.Count; e++)
                    if (string.Equals(groups[g].entries[e].propertyName, propertyName,
                            StringComparison.Ordinal))
                        return groups[g].entries[e];
            }
            return null;
        }

        public static MaterialChannelEntry FindCurrentTarget(
            List<MaterialChannelGroup> groups, UnityTargetBinding binding)
        {
            if (groups == null || binding == null || binding.snapshot == null ||
                binding.objects == null || binding.objects.Length == 0)
                return null;
            Material material = binding.objects[0] as Material;
            return FindEntry(groups, material, binding.snapshot.materialPropertyName);
        }

        public static MaterialChannelEntry PickPreferred(List<MaterialChannelGroup> groups)
        {
            if (groups == null || groups.Count == 0)
                return null;
            MaterialChannelEntry first = null;
            for (int g = 0; g < groups.Count; g++)
            {
                for (int e = 0; e < groups[g].entries.Count; e++)
                {
                    MaterialChannelEntry entry = groups[g].entries[e];
                    if (first == null)
                        first = entry;
                    if (string.Equals(entry.propertyName, "_MainTex", StringComparison.Ordinal) ||
                        string.Equals(entry.propertyName, "_BaseMap", StringComparison.Ordinal) ||
                        string.Equals(entry.displayName, "Albedo", StringComparison.OrdinalIgnoreCase))
                        return entry;
                }
            }
            return first;
        }

        public static MaterialChannelEntry FindEntryByProperty(
            List<MaterialChannelGroup> groups, string propertyName)
        {
            if (groups == null || string.IsNullOrEmpty(propertyName))
                return null;
            for (int g = 0; g < groups.Count; g++)
                for (int e = 0; e < groups[g].entries.Count; e++)
                    if (string.Equals(groups[g].entries[e].propertyName, propertyName,
                            StringComparison.Ordinal))
                        return groups[g].entries[e];
            return null;
        }

        /// <summary>
        /// Material/shader/slot/texture identity used by the workbench rail's
        /// 4 Hz idle poll to notice Shader switches and assigned/removed
        /// textures without rebuilding candidates or scanning scene renderers.
        /// Shader slot descriptors are cached per Shader instance; texture
        /// references, names and dimensions are still read live per call.
        /// </summary>
        private struct FingerprintSlot
        {
            public string PropertyName;
            public string FriendlyName;
        }

        private sealed class FingerprintLayout
        {
            public string ShaderName;
            public FingerprintSlot[] Slots;
            public string EmptyFailure;
        }

        private static readonly Dictionary<int, FingerprintLayout> FingerprintLayouts =
            new Dictionary<int, FingerprintLayout>();

        private static FingerprintLayout GetFingerprintLayout(Shader shader)
        {
            int id = shader.GetInstanceID();
            FingerprintLayout layout;
            string shaderName = shader.name ?? string.Empty;
            if (FingerprintLayouts.TryGetValue(id, out layout) &&
                string.Equals(layout.ShaderName, shaderName, StringComparison.Ordinal))
                return layout;
            var slots = new List<FingerprintSlot>();
            bool sawUnsupportedDimension = false;
            bool sawTextureEnvironment = false;
            int count = ShaderUtil.GetPropertyCount(shader);
            for (int i = 0; i < count; i++)
            {
                if (ShaderUtil.GetPropertyType(shader, i) != ShaderUtil.ShaderPropertyType.TexEnv)
                    continue;
                sawTextureEnvironment = true;
                if (MaterialHeaderEntryAdapter.IsHiddenShaderProperty(shader, i))
                    continue;
                if (!MaterialHeaderEntryAdapter.SupportsTexture2D(
                        MaterialHeaderEntryAdapter.GetRequiredTextureDimension(shader, i)))
                {
                    sawUnsupportedDimension = true;
                    continue;
                }
                string propertyName = ShaderUtil.GetPropertyName(shader, i);
                if (string.IsNullOrEmpty(propertyName))
                    continue;
                string description = ShaderUtil.GetPropertyDescription(shader, i);
                string friendly = string.IsNullOrEmpty(description) || description == propertyName
                    ? MaterialHeaderEntryAdapter.HumanizeShaderProperty(propertyName)
                    : description;
                slots.Add(new FingerprintSlot { PropertyName = propertyName, FriendlyName = friendly });
            }
            layout = new FingerprintLayout
            {
                ShaderName = shaderName,
                Slots = slots.ToArray(),
                EmptyFailure = sawUnsupportedDimension || sawTextureEnvironment
                    ? "当前 Shader 只有非 Texture2D 维度或隐藏的贴图槽位，不能作为实时试贴/导入目标。"
                    : "当前 Shader 没有可选择的贴图槽位。"
            };
            FingerprintLayouts[id] = layout;
            return layout;
        }

        public static string ComputeFingerprint(Material[] materials)
        {
            var sb = new StringBuilder();
            if (materials == null)
                return string.Empty;
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                sb.Append("m:");
                if (material == null)
                {
                    sb.Append("<null>;");
                    continue;
                }
                sb.Append(material.GetInstanceID()).Append(';');
                Shader shader = material.shader;
                sb.Append("s:").Append(shader != null ? shader.GetInstanceID() : 0)
                    .Append(':').Append(shader != null ? shader.name : "<none>").Append(';');
                FingerprintLayout layout = shader != null ? GetFingerprintLayout(shader) : null;
                if (layout == null || layout.Slots.Length == 0)
                {
                    sb.Append("empty:").Append(layout != null ? layout.EmptyFailure :
                        "当前 Shader 没有可选择的贴图槽位。").Append(';');
                    continue;
                }
                for (int c = 0; c < layout.Slots.Length; c++)
                {
                    FingerprintSlot slot = layout.Slots[c];
                    Texture texture = material.GetTexture(slot.PropertyName);
                    string textureName = texture != null ? texture.name : string.Empty;
                    string currentTextureName = "未设置贴图";
                    string currentTextureDimensions = string.Empty;
                    if (texture != null)
                    {
                        currentTextureName = string.IsNullOrEmpty(textureName)
                            ? texture.GetType().Name : textureName;
                        Texture2D tex2D = texture as Texture2D;
                        currentTextureDimensions = tex2D != null
                            ? " · " + tex2D.width + "×" + tex2D.height
                            : " · " + texture.GetType().Name;
                    }
                    sb.Append(slot.PropertyName).Append('^')
                        .Append(slot.FriendlyName).Append('^')
                        .Append(texture != null ? texture.GetInstanceID() : 0).Append('^')
                        .Append(textureName).Append('^')
                        .Append(currentTextureName).Append('^')
                        .Append(currentTextureDimensions).Append('|');
                }
            }
            return sb.ToString();
        }

        public static bool SameMaterialReferences(Material[] left, Material[] right)
        {
            if (ReferenceEquals(left, right))
                return true;
            if (left == null || right == null || left.Length != right.Length)
                return false;
            for (int i = 0; i < left.Length; i++)
                if (!ReferenceEquals(left[i], right[i]))
                    return false;
            return true;
        }

        /// <summary>
        /// Clears only the texture reference of one real Material slot, with
        /// Unity Undo. Trial overlays are restored by the caller before this.
        /// </summary>
        public static bool ClearSlotTexture(
            Material material, string propertyName, out string failure)
        {
            failure = string.Empty;
            if (material == null)
            {
                failure = "材质已不存在，无法移除贴图。";
                return false;
            }
            if (string.IsNullOrEmpty(propertyName) || !material.HasProperty(propertyName))
            {
                failure = "当前 Shader 已不包含该贴图槽位。";
                return false;
            }
            if (material.GetTexture(propertyName) == null)
            {
                failure = "当前通道没有可移除的贴图。";
                return false;
            }
            Undo.RecordObject(material, "移除纹理通道贴图");
            material.SetTexture(propertyName, null);
            EditorUtility.SetDirty(material);
            return true;
        }
    }

    /// <summary>
    /// Opt-in candidate adapter for Unity's own EditorHeaderItems list. Only
    /// the verified 2023.1.20f1c1 contract is accepted. It never replaces the
    /// private cache, never removes native/third-party delegates and appends
    /// exactly one delegate after Unity has initialised the list.
    /// </summary>
    internal static class MaterialHeaderEntryAdapter
    {
        public const string VerifiedUnityVersion = "2023.1.20f1c1";
        private const string VerifiedUnity2022Version = "2022.3.62f2c1";
        private const string DelegateTypeName = "HeaderItemDelegate";
        private const string MethodsFieldName = "s_EditorHeaderItemsMethods";
        private const string DrawMethodName = "DrawEditorHeaderItems";

        private static bool _scheduled;
        private static bool _polling;
        private static bool _enabled;
        private static bool _disposed;
        private static bool _permanentFailure;
        private static bool _waitingForNativeList;
        private static Type _delegateType;
        private static FieldInfo _listField;
        private static MethodInfo _drawMethod;
        private static Delegate _ownDelegate;
        private static GUIStyle _headerStyle;
        private static GUIContent _headerContent;
        private static Texture2D _headerIcon;
        private static string _status = "尚未初始化。";
        private static string _sourceSignature = string.Empty;
        internal static Func<string> VersionProbe = () => Application.unityVersion;

        private static string CurrentUnityVersion
        {
            get { return VersionProbe != null ? VersionProbe() : string.Empty; }
        }

        internal static bool IsSupportedUnityVersion(string version)
        {
            return version == VerifiedUnityVersion || version == VerifiedUnity2022Version;
        }

        static MaterialHeaderEntryAdapter()
        {
            AppDomain.CurrentDomain.DomainUnload += OnDomainUnload;
        }

        private static void OnDomainUnload(object sender, EventArgs args)
        {
            // Unhook only this adapter's delegate before the managed domain
            // (and Unity's cached list) is torn down for a reload.
            RemoveOwnDelegate();
            _enabled = false;
            _polling = false;
            _scheduled = false;
        }

        public static bool IsEnabled { get { return _enabled; } }
        public static bool IsWaitingForNativeList { get { return _waitingForNativeList; } }
        public static bool HasPermanentFailure { get { return _permanentFailure; } }
        public static string Status { get { return _status; } }
        public static string SourceSignature { get { return _sourceSignature; } }

        public static void ScheduleInitialize()
        {
            if (_scheduled || _enabled || _disposed || _permanentFailure)
                return;
            if (!IsSupportedUnityVersion(CurrentUnityVersion))
            {
                FailPermanent("停用：候选仅验证 Unity " + VerifiedUnityVersion + " / " + VerifiedUnity2022Version +
                              "，当前为 " + CurrentUnityVersion + "；保留 Eagle 顶层与旧入口。");
                return;
            }
            _scheduled = true;
            EditorApplication.delayCall += DelayInitialize;
        }

        private static void DelayInitialize()
        {
            _scheduled = false;
            if (_disposed || _enabled || _permanentFailure)
                return;
            AttemptRegistration();
        }

        private enum AttemptOutcome
        {
            Enabled,
            WaitingForNativeList,
            PermanentFailure
        }

        private static void FailPermanent(string reason)
        {
            _permanentFailure = true;
            _waitingForNativeList = false;
            StopPolling();
            CancelScheduledInitialize();
            _status = string.IsNullOrEmpty(reason)
                ? "停用：候选契约不匹配。"
                : (reason.StartsWith("停用", StringComparison.Ordinal) ? reason : "停用：" + reason);
            EagleTexturePickerInspectorEntry.SetHeaderAdapterActive(false);
        }

        private static void AttemptRegistration()
        {
            if (_disposed || _enabled || _permanentFailure)
                return;
            string reason;
            AttemptOutcome outcome = TryRegister(out reason);
            if (outcome == AttemptOutcome.Enabled)
            {
                _waitingForNativeList = false;
                StopPolling();
            }
            else if (outcome == AttemptOutcome.WaitingForNativeList)
            {
                _waitingForNativeList = true;
                _status = reason;
                if (!_polling)
                {
                    _polling = true;
                    EditorApplication.update -= PollForNativeList;
                    EditorApplication.update += PollForNativeList;
                }
            }
            else
                FailPermanent(reason);
        }

        private static void PollForNativeList()
        {
            if (_disposed || _enabled || _permanentFailure)
            {
                StopPolling();
                return;
            }
            AttemptRegistration();
        }

        private static void StopPolling()
        {
            if (!_polling)
                return;
            _polling = false;
            EditorApplication.update -= PollForNativeList;
        }

        private static void CancelScheduledInitialize()
        {
            if (!_scheduled)
                return;
            _scheduled = false;
            try { EditorApplication.delayCall -= DelayInitialize; } catch { }
        }

        /// <summary>
        /// Validates the exact reflected contract. Returns false with a human
        /// readable reason; never creates/modifies a list when validation fails.
        /// </summary>
        internal static bool ValidateContract(out string reason)
        {
            reason = string.Empty;
            if (!IsSupportedUnityVersion(CurrentUnityVersion))
            {
                reason = "Unity 版本不是已验证的 " + VerifiedUnityVersion + " / " + VerifiedUnity2022Version + "。";
                return false;
            }
            Type utility = typeof(EditorGUIUtility);
            Type delegateType = utility.GetNestedType(DelegateTypeName, BindingFlags.NonPublic);
            if (delegateType == null || !typeof(MulticastDelegate).IsAssignableFrom(delegateType))
            {
                reason = "缺少内部 HeaderItemDelegate 委托类型。";
                return false;
            }
            MethodInfo invoke = delegateType.GetMethod("Invoke",
                BindingFlags.Public | BindingFlags.Instance);
            ParameterInfo[] invokeParams = invoke != null ? invoke.GetParameters() : null;
            if (invoke == null || invoke.ReturnType != typeof(bool) || invokeParams == null ||
                invokeParams.Length != 2 || invokeParams[0].ParameterType != typeof(Rect) ||
                invokeParams[1].ParameterType != typeof(UnityEngine.Object[]))
            {
                reason = "委托签名不是 bool(Rect, UnityEngine.Object[])。";
                return false;
            }
            FieldInfo listField = utility.GetField(MethodsFieldName,
                BindingFlags.Static | BindingFlags.NonPublic);
            if (listField == null || listField.FieldType != typeof(List<>).MakeGenericType(delegateType))
            {
                reason = "缺少私有 List<HeaderItemDelegate> s_EditorHeaderItemsMethods 字段。";
                return false;
            }
            MethodInfo draw = utility.GetMethod(DrawMethodName,
                BindingFlags.Static | BindingFlags.NonPublic, null,
                new[] { typeof(Rect), typeof(UnityEngine.Object[]), typeof(float) }, null);
            if (draw == null || draw.ReturnType != typeof(Rect))
            {
                reason = "缺少 internal Rect DrawEditorHeaderItems(Rect, Object[], float) 方法。";
                return false;
            }
            _delegateType = delegateType;
            _listField = listField;
            _drawMethod = draw;
            _sourceSignature = utility.Assembly.GetName().Name + "|" + delegateType.FullName +
                               "|" + listField.Name + "|" + draw.Name + "|" + CurrentUnityVersion;
            return true;
        }

        internal static bool TryEnable(out string reason)
        {
            AttemptOutcome outcome = TryRegister(out reason);
            if (outcome == AttemptOutcome.Enabled)
            {
                _waitingForNativeList = false;
                StopPolling();
                return true;
            }
            if (outcome == AttemptOutcome.WaitingForNativeList)
            {
                _waitingForNativeList = true;
                _status = reason;
                return false;
            }
            FailPermanent(reason);
            return false;
        }

        private static AttemptOutcome TryRegister(out string reason)
        {
            reason = string.Empty;
            if (_permanentFailure)
            {
                reason = _status;
                return AttemptOutcome.PermanentFailure;
            }
            if (_disposed)
            {
                reason = "适配器已停用。";
                return AttemptOutcome.PermanentFailure;
            }
            if (_enabled)
                return AttemptOutcome.Enabled;
            bool contractValid;
            try
            {
                contractValid = ValidateContract(out reason);
            }
            catch (Exception exception)
            {
                reason = "反射校验异常：" + exception.Message;
                return AttemptOutcome.PermanentFailure;
            }
            if (!contractValid)
                return AttemptOutcome.PermanentFailure;
            object rawList;
            try
            {
                rawList = _listField.GetValue(null);
            }
            catch (Exception exception)
            {
                reason = "读取原生标题项列表失败：" + exception.Message;
                return AttemptOutcome.PermanentFailure;
            }
            // Only the real native list being uninitialized (null) is a
            // transient reason to wait. A wrong/runtime-inaccessible value is
            // a permanent contract failure.
            if (rawList == null)
            {
                reason = "等待 Unity 初始化 s_EditorHeaderItemsMethods。";
                return AttemptOutcome.WaitingForNativeList;
            }
            IList list = rawList as IList;
            if (list == null)
            {
                reason = "原生标题项字段值不是可追加的列表。";
                return AttemptOutcome.PermanentFailure;
            }
            if (_ownDelegate == null)
            {
                try
                {
                    MethodInfo callback = typeof(MaterialHeaderEntryAdapter).GetMethod(
                        nameof(DrawHeaderItem), BindingFlags.Static | BindingFlags.NonPublic);
                    if (callback == null)
                    {
                        reason = "找不到内部回调方法。";
                        return AttemptOutcome.PermanentFailure;
                    }
                    _ownDelegate = Delegate.CreateDelegate(_delegateType, callback, false);
                }
                catch (Exception exception)
                {
                    reason = "绑定 HeaderItemDelegate 失败：" + exception.Message;
                    return AttemptOutcome.PermanentFailure;
                }
                if (_ownDelegate == null)
                {
                    reason = "无法把回调绑定为 HeaderItemDelegate。";
                    return AttemptOutcome.PermanentFailure;
                }
            }
            int existing = FindOwnDelegateIndex(list);
            if (existing >= 0)
            {
                _enabled = true;
                _status = "已启用（委托已在原生列表中，未重复追加）。";
                EagleTexturePickerInspectorEntry.SetHeaderAdapterActive(true);
                return AttemptOutcome.Enabled;
            }
            // Append only. Existing native / third-party delegates keep their
            // order and identity; the cache object itself is never replaced.
            try
            {
                list.Add(_ownDelegate);
            }
            catch (Exception exception)
            {
                reason = "向原生标题项列表追加委托失败：" + exception.Message;
                return AttemptOutcome.PermanentFailure;
            }
            _enabled = true;
            _status = "已启用：仅向 Unity 原列表追加 1 个委托；保留原有 " + (list.Count - 1) + " 个。";
            EagleTexturePickerInspectorEntry.SetHeaderAdapterActive(true);
            return AttemptOutcome.Enabled;
        }

        public static void Disable()
        {
            CancelScheduledInitialize();
            StopPolling();
            RemoveOwnDelegate();
            _enabled = false;
            _permanentFailure = false;
            _waitingForNativeList = false;
            if (_status.StartsWith("已启用", StringComparison.Ordinal))
                _status = "已停用：仅移除本插件委托。";
            EagleTexturePickerInspectorEntry.SetHeaderAdapterActive(false);
        }

        private static void RemoveOwnDelegate()
        {
            if (_ownDelegate == null || _listField == null)
                return;
            try
            {
                IList list = _listField.GetValue(null) as IList;
                if (list == null)
                    return;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    if (IsOwnDelegate(list[i]))
                        list.RemoveAt(i);
                }
            }
            catch
            {
                // Domain unload may already have released the static cache.
            }
        }

        private static int FindOwnDelegateIndex(IList list)
        {
            for (int i = 0; i < list.Count; i++)
                if (IsOwnDelegate(list[i]))
                    return i;
            return -1;
        }

        private static bool IsOwnDelegate(object candidate)
        {
            Delegate existing = candidate as Delegate;
            return existing != null && _ownDelegate != null &&
                   existing.Method == _ownDelegate.Method &&
                   existing.Target == _ownDelegate.Target;
        }

        internal static void ResetForTests()
        {
            CancelScheduledInitialize();
            StopPolling();
            _disposed = false;
            _enabled = false;
            _permanentFailure = false;
            _waitingForNativeList = false;
            _ownDelegate = null;
            _delegateType = null;
            _listField = null;
            _drawMethod = null;
            _status = "尚未初始化。";
            EagleTexturePickerInspectorEntry.SetHeaderAdapterActive(false);
        }

        private static bool DrawHeaderItem(Rect rect, UnityEngine.Object[] targets)
        {
            if (!_enabled || !IsMaterialTargetArray(targets))
                return false;
            var materials = new UnityEngine.Object[targets.Length];
            for (int i = 0; i < targets.Length; i++)
                materials[i] = targets[i];
            GUIStyle style = EnsureStyle();
            GUIContent content = _headerContent ?? (_headerContent =
                new GUIContent(string.Empty, "Eagle Texture Bridge：为材质选择贴图槽位并打开纹理工作台。"));
            bool clicked = GUI.Button(rect, content, style);
            Texture2D icon = _headerIcon != null
                ? _headerIcon
                : PickerIcons.Get(PickerIconKind.BrandE, EditorGUIUtility.pixelsPerPoint);
            if (icon != null)
            {
                // HeaderItemDelegate gives a narrow title-row slot (taller
                // than wide). A GUIStyle background stretches the square
                // BrandE asset to fill the whole slot, making the icon taller;
                // draw it 1:1 inside a centered square instead.
                GUI.DrawTexture(HeaderIconRect(rect), icon, ScaleMode.ScaleToFit, true);
            }
            if (clicked)
            {
                UnityEngine.Object[] captured = materials;
                Rect screenAnchor;
                try { screenAnchor = GUIUtility.GUIToScreenRect(rect); }
                catch { screenAnchor = rect; }
                EditorApplication.delayCall += () =>
                    EagleTexturePickerInspectorEntry.OpenMaterialHeaderChooser(captured, screenAnchor);
            }
            // Always reserve this title-row slot while showing the icon.
            return true;
        }

        internal static Rect HeaderIconRect(Rect buttonRect)
        {
            float side = Mathf.Min(buttonRect.width, buttonRect.height);
            return new Rect(
                buttonRect.x + (buttonRect.width - side) * 0.5f,
                buttonRect.y + (buttonRect.height - side) * 0.5f,
                side, side);
        }

        internal static bool IsMaterialTargetArray(UnityEngine.Object[] targets)
        {
            if (targets == null || targets.Length == 0)
                return false;
            for (int i = 0; i < targets.Length; i++)
                if (!(targets[i] is Material))
                    return false;
            return true;
        }

        /// <summary>
        /// Collects texture slots that are currently valid for at least one
        /// live Material target. The label carries an explicit applicable count
        /// when only a subset accepts the slot.
        /// </summary>
        internal static List<MaterialHeaderCandidate> CollectMaterialCandidates(
            UnityEngine.Object[] targets, out string failure)
        {
            failure = string.Empty;
            var result = new List<MaterialHeaderCandidate>();
            if (targets == null || targets.Length == 0)
            {
                failure = "没有可用的材质目标。";
                return result;
            }
            var byProperty = new Dictionary<string, MaterialHeaderCandidate>(StringComparer.Ordinal);
            bool sawUnsupportedDimension = false;
            bool sawTextureEnvironment = false;
            for (int t = 0; t < targets.Length; t++)
            {
                Material material = targets[t] as Material;
                Shader shader = material != null ? material.shader : null;
                if (shader == null)
                    continue;
                int count = ShaderUtil.GetPropertyCount(shader);
                for (int i = 0; i < count; i++)
                {
                    if (ShaderUtil.GetPropertyType(shader, i) != ShaderUtil.ShaderPropertyType.TexEnv)
                        continue;
                    sawTextureEnvironment = true;
                    // Hidden editor/internal slots are not user-selectable
                    // material choices. Do not expose them as friendly slots.
                    if (IsHiddenShaderProperty(shader, i))
                        continue;
                    // Material trial imports Texture2D only. Slots that require
                    // cube/3D/array dimensions are excluded explicitly rather
                    // than silently accepting a mismatched texture.
                    int requiredDimension = GetRequiredTextureDimension(shader, i);
                    if (!SupportsTexture2D(requiredDimension))
                    {
                        sawUnsupportedDimension = true;
                        continue;
                    }
                    string propertyName = ShaderUtil.GetPropertyName(shader, i);
                    if (string.IsNullOrEmpty(propertyName) || byProperty.ContainsKey(propertyName))
                        continue;
                    string description = ShaderUtil.GetPropertyDescription(shader, i);
                    string baseLabel = string.IsNullOrEmpty(description) || description == propertyName
                        ? propertyName
                        : description + " (" + propertyName + ")";
                    byProperty.Add(propertyName, new MaterialHeaderCandidate
                    {
                        propertyName = propertyName,
                        baseLabel = baseLabel,
                        friendlyName = string.IsNullOrEmpty(description) || description == propertyName
                            ? HumanizeShaderProperty(propertyName) : description,
                        trialSupported = true,
                        totalCount = targets.Length
                    });
                }
            }
            if (byProperty.Count == 0)
            {
                failure = sawUnsupportedDimension || sawTextureEnvironment
                    ? "当前 Shader 只有非 Texture2D 维度或隐藏的贴图槽位，不能作为实时试贴/导入目标。"
                    : "当前 Shader 没有可选择的贴图槽位。";
                return result;
            }
            foreach (MaterialHeaderCandidate candidate in byProperty.Values)
            {
                int applicable = 0;
                for (int i = 0; i < targets.Length; i++)
                {
                    string reason;
                    if (IsApplicableMaterial(targets[i], candidate.propertyName, out reason))
                        applicable++;
                }
                if (applicable == 0)
                    continue;
                candidate.applicableCount = applicable;
                candidate.label = applicable < targets.Length
                    ? candidate.baseLabel + " · 适用 " + applicable + "/" + targets.Length + " 个材质"
                    : candidate.baseLabel;
                FillCurrentSlotInfo(candidate, targets);
                result.Add(candidate);
            }
            if (result.Count == 0)
                failure = "所选材质的贴图槽位已失效（目标可能已销毁或 Shader 已变化）。";
            return result;
        }

        private static void FillCurrentSlotInfo(
            MaterialHeaderCandidate candidate, UnityEngine.Object[] targets)
        {
            candidate.currentTextureName = "未设置贴图";
            candidate.currentTextureDimensions = string.Empty;
            candidate.usageSummary = "未用于场景 Renderer";
            Texture current = null;
            for (int i = 0; i < targets.Length; i++)
            {
                Material material = targets[i] as Material;
                if (material == null || !material.HasProperty(candidate.propertyName))
                    continue;
                Texture value = material.GetTexture(candidate.propertyName);
                if (value != null)
                {
                    current = value;
                    break;
                }
            }
            candidate.currentTexture = current;
            if (current != null)
            {
                candidate.currentTextureName = string.IsNullOrEmpty(current.name)
                    ? current.GetType().Name : current.name;
                Texture2D tex2D = current as Texture2D;
                if (tex2D != null)
                    candidate.currentTextureDimensions = " · " + tex2D.width + "×" + tex2D.height;
                else
                {
                    candidate.currentTextureUnsupported = true;
                    candidate.currentTextureDimensions = " · " + current.GetType().Name;
                }
            }
            int rendererCount = 0;
            int slotCount = 0;
            var rendererTypes = new HashSet<string>(StringComparer.Ordinal);
            Renderer[] renderers;
            try
            {
                renderers = UnityEngine.Object.FindObjectsByType<Renderer>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None);
            }
            catch { renderers = new Renderer[0]; }
            for (int r = 0; r < renderers.Length; r++)
            {
                Renderer renderer = renderers[r];
                if (renderer == null || EditorUtility.IsPersistent(renderer) ||
                    !renderer.gameObject.scene.IsValid())
                    continue;
                Material[] shared = renderer.sharedMaterials;
                bool uses = false;
                for (int s = 0; s < shared.Length; s++)
                {
                    if (shared[s] == null)
                        continue;
                    for (int t = 0; t < targets.Length; t++)
                    {
                        if (!ReferenceEquals(shared[s], targets[t]))
                            continue;
                        uses = true;
                        slotCount++;
                    }
                }
                if (!uses)
                    continue;
                rendererCount++;
                if (rendererTypes.Count < 3)
                    rendererTypes.Add(renderer.GetType().Name);
            }
            if (rendererCount > 0)
            {
                candidate.usageSummary = "使用中：" + rendererCount + " 个渲染器 / " +
                    slotCount + " 个材质槽" +
                    (rendererTypes.Count > 0 ? "（" + string.Join("、", new List<string>(rendererTypes).ToArray()) + "）" : "");
            }
            candidate.trialSupported = rendererCount > 0 && !candidate.currentTextureUnsupported;
        }

        internal static string HumanizeShaderProperty(string propertyName)
        {
            string value = (propertyName ?? string.Empty).TrimStart('_');
            if (value.Length == 0)
                return "贴图";
            var chars = value.ToCharArray();
            var spaced = new List<char>(chars.Length + 4);
            spaced.Add(chars[0]);
            for (int i = 1; i < chars.Length; i++)
            {
                if (char.IsUpper(chars[i]) && !char.IsUpper(chars[i - 1]))
                    spaced.Add(' ');
                spaced.Add(chars[i]);
            }
            return new string(spaced.ToArray());
        }

        internal static bool IsHiddenShaderProperty(Shader shader, int propertyIndex)
        {
            if (shader == null)
                return false;
            try
            {
                // ShaderUtil.IsShaderPropertyHidden covers [HideInInspector]
                // and editor-internal properties; non-modifiable texture
                // slots are not user-editable targets either.
                return ShaderUtil.IsShaderPropertyHidden(shader, propertyIndex) ||
                       ShaderUtil.IsShaderPropertyNonModifiableTexureProperty(shader, propertyIndex);
            }
            catch { return false; }
        }

        internal static int GetRequiredTextureDimension(Shader shader, int propertyIndex)
        {
            if (shader == null)
                return 1; // TextureDimension.Any fallback for custom/SRP shaders.
            try
            {
                return (int)ShaderUtil.GetTexDim(shader, propertyIndex);
            }
            catch { return 1; }
        }

        internal static bool SupportsTexture2D(int dimension)
        {
            // TextureDimension.None=0, Any=1, Tex2D=2.
            return dimension == 0 || dimension == 1 || dimension == 2;
        }

        internal static bool IsApplicableMaterial(
            UnityEngine.Object target, string propertyName, out string reason)
        {
            reason = string.Empty;
            if (target == null)
            {
                reason = "目标对象已销毁";
                return false;
            }
            Material material = target as Material;
            if (material == null)
            {
                reason = "目标已不是材质";
                return false;
            }
            if (string.IsNullOrEmpty(propertyName))
            {
                reason = "属性名为空";
                return false;
            }
            try
            {
                if (material.shader == null)
                {
                    reason = "材质没有可用 Shader";
                    return false;
                }
                if (!material.HasProperty(propertyName))
                {
                    reason = "Shader 已不再包含属性 " + propertyName;
                    return false;
                }
                UnityTargetBinding binding = UnityTargetAdapter.CreateMaterialBinding(
                    new UnityEngine.Object[] { material }, propertyName, "候选槽位校验");
                string validation = UnityTargetAdapter.Validate(
                    binding.snapshot, new UnityEngine.Object[] { material });
                if (!string.IsNullOrEmpty(validation))
                {
                    reason = validation;
                    return false;
                }
                return true;
            }
            catch (Exception exception)
            {
                reason = exception.Message;
                return false;
            }
        }

        internal static List<UnityEngine.Object> SelectApplicableTargets(
            UnityEngine.Object[] targets, string propertyName, out string failure)
        {
            failure = string.Empty;
            var valid = new List<UnityEngine.Object>();
            if (targets == null || targets.Length == 0)
            {
                failure = "没有可绑定的材质目标。";
                return valid;
            }
            var reasons = new List<string>();
            for (int i = 0; i < targets.Length; i++)
            {
                string reason;
                if (IsApplicableMaterial(targets[i], propertyName, out reason))
                    valid.Add(targets[i]);
                else if (!string.IsNullOrEmpty(reason))
                    reasons.Add(reason);
            }
            if (valid.Count == 0)
            {
                failure = "所选槽位已失效：材质目标已销毁或 Shader/属性发生变化，未绑定。" +
                          (reasons.Count > 0 ? " " + string.Join("；", reasons.ToArray()) : string.Empty);
            }
            return valid;
        }

        internal static string BuildBindingLabel(
            int originalTargetCount, int validTargetCount, string baseLabel)
        {
            if (validTargetCount < originalTargetCount)
                return validTargetCount + "/" + originalTargetCount + " 个适用材质 · " +
                       (baseLabel ?? string.Empty);
            if (validTargetCount == 1)
                return (baseLabel ?? string.Empty);
            return validTargetCount + " 个对象 · " + (baseLabel ?? string.Empty);
        }

        /// <summary>
        /// Revalidates at click time and constructs the exact binding that will
        /// be opened. Only live applicable Materials are captured; the label
        /// carries the explicit applicable/total count when partial.
        /// </summary>
        internal static UnityTargetBinding CreateMaterialHeaderBinding(
            UnityEngine.Object[] materials, MaterialHeaderCandidate candidate, out string failure)
        {
            failure = string.Empty;
            if (materials == null || materials.Length == 0 || candidate == null ||
                string.IsNullOrEmpty(candidate.propertyName))
            {
                failure = "材质槽位请求无效，未绑定。";
                return null;
            }
            List<UnityEngine.Object> valid = SelectApplicableTargets(
                materials, candidate.propertyName, out failure);
            if (valid.Count == 0)
            {
                if (string.IsNullOrEmpty(failure))
                    failure = "所选槽位已失效，未绑定。";
                return null;
            }
            string label = BuildBindingLabel(
                materials.Length, valid.Count,
                string.IsNullOrEmpty(candidate.baseLabel) ? candidate.label : candidate.baseLabel);
            if (valid.Count == 1)
                label = ((Material)valid[0]).name + " · " + label;
            return UnityTargetAdapter.CreateMaterialBinding(
                valid.ToArray(), candidate.propertyName, label);
        }

        internal static GUIStyle EnsureStyle()
        {
            Texture2D icon = PickerIcons.Get(PickerIconKind.BrandE, EditorGUIUtility.pixelsPerPoint);
            if (_headerStyle == null)
            {
                // Start from a blank style rather than miniButton: every
                // visual-state background (including on* states and the
                // bottom bevel plate) must stay transparent; only the square
                // BrandE texture is drawn below.
                _headerStyle = new GUIStyle();
                _headerStyle.alignment = TextAnchor.MiddleCenter;
                _headerStyle.clipping = TextClipping.Clip;
                _headerStyle.wordWrap = false;
                _headerStyle.normal.textColor = Color.white;
                _headerStyle.hover.textColor = Color.white;
                _headerStyle.active.textColor = Color.white;
                _headerStyle.normal.background = null;
                _headerStyle.hover.background = null;
                _headerStyle.active.background = null;
                _headerStyle.focused.background = null;
                _headerStyle.onNormal.background = null;
                _headerStyle.onHover.background = null;
                _headerStyle.onActive.background = null;
                _headerStyle.onFocused.background = null;
            }
            if (!ReferenceEquals(_headerIcon, icon) && icon != null)
            {
                _headerIcon = icon;
            }
            return _headerStyle;
        }

        internal static Texture2D HeaderIconForTests
        {
            get { EnsureStyle(); return _headerIcon; }
        }
    }
}
