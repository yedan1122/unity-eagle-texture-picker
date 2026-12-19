using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    internal sealed class MaterialHeaderCandidate
    {
        public string label;
        public string propertyName;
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
        private const string DelegateTypeName = "HeaderItemDelegate";
        private const string MethodsFieldName = "s_EditorHeaderItemsMethods";
        private const string DrawMethodName = "DrawEditorHeaderItems";

        private static bool _scheduled;
        private static bool _polling;
        private static bool _enabled;
        private static bool _disposed;
        private static Type _delegateType;
        private static FieldInfo _listField;
        private static MethodInfo _drawMethod;
        private static Delegate _ownDelegate;
        private static GUIStyle _headerStyle;
        private static GUIContent _headerContent;
        private static string _status = "尚未初始化。";
        private static string _sourceSignature = string.Empty;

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
        public static string Status { get { return _status; } }
        public static string SourceSignature { get { return _sourceSignature; } }

        public static void ScheduleInitialize()
        {
            if (_scheduled || _enabled || _disposed)
                return;
            if (Application.unityVersion != VerifiedUnityVersion)
            {
                _status = "停用：候选仅验证 Unity " + VerifiedUnityVersion +
                          "，当前为 " + Application.unityVersion + "；保留 Eagle 顶层与旧入口。";
                return;
            }
            _scheduled = true;
            EditorApplication.delayCall += DelayInitialize;
        }

        private static void DelayInitialize()
        {
            _scheduled = false;
            if (_disposed || _enabled)
                return;
            AttemptAppend();
            if (!_enabled && !_disposed)
            {
                _polling = true;
                EditorApplication.update -= PollForNativeList;
                EditorApplication.update += PollForNativeList;
            }
        }

        private static void AttemptAppend()
        {
            if (_disposed || _enabled)
                return;
            string reason;
            TryEnable(out reason);
        }

        private static void PollForNativeList()
        {
            if (_disposed || _enabled)
            {
                StopPolling();
                return;
            }
            AttemptAppend();
            if (_enabled)
                StopPolling();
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
            if (Application.unityVersion != VerifiedUnityVersion)
            {
                reason = "Unity 版本不是已验证的 " + VerifiedUnityVersion + "。";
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
                               "|" + listField.Name + "|" + draw.Name + "|" + Application.unityVersion;
            return true;
        }

        internal static bool TryEnable(out string reason)
        {
            reason = string.Empty;
            if (_enabled)
                return true;
            if (_disposed)
            {
                reason = "适配器已停用。";
                return false;
            }
            if (!ValidateContract(out reason))
            {
                _status = "停用：" + reason;
                return false;
            }
            IList list = _listField.GetValue(null) as IList;
            if (list == null)
            {
                reason = "等待 Unity 初始化 s_EditorHeaderItemsMethods。";
                _status = reason;
                return false;
            }
            if (_ownDelegate == null)
            {
                MethodInfo callback = typeof(MaterialHeaderEntryAdapter).GetMethod(
                    nameof(DrawHeaderItem), BindingFlags.Static | BindingFlags.NonPublic);
                if (callback == null)
                {
                    reason = "找不到内部回调方法。";
                    _status = "停用：" + reason;
                    return false;
                }
                _ownDelegate = Delegate.CreateDelegate(_delegateType, callback, false);
                if (_ownDelegate == null)
                {
                    reason = "无法把回调绑定为 HeaderItemDelegate。";
                    _status = "停用：" + reason;
                    return false;
                }
            }
            int existing = FindOwnDelegateIndex(list);
            if (existing >= 0)
            {
                _enabled = true;
                _status = "已启用（委托已在原生列表中，未重复追加）。";
                EagleTexturePickerInspectorEntry.SetHeaderAdapterActive(true);
                return true;
            }
            // Append only. Existing native / third-party delegates keep their
            // order and identity; the cache object itself is never replaced.
            list.Add(_ownDelegate);
            _enabled = true;
            _status = "已启用：仅向 Unity 原列表追加 1 个委托；保留原有 " + (list.Count - 1) + " 个。";
            EagleTexturePickerInspectorEntry.SetHeaderAdapterActive(true);
            return true;
        }

        public static void Disable()
        {
            CancelScheduledInitialize();
            StopPolling();
            RemoveOwnDelegate();
            _enabled = false;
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
                new GUIContent("E", "EAGLE：为材质选择贴图槽位并打开纹理工作台。"));
            bool clicked = GUI.Button(rect, content, style);
            if (clicked)
            {
                UnityEngine.Object[] captured = materials;
                EditorApplication.delayCall += () =>
                    EagleTexturePickerInspectorEntry.OpenMaterialHeaderChooser(captured, rect);
            }
            // Always reserve this title-row slot while showing the icon.
            return true;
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

        private static GUIStyle EnsureStyle()
        {
            if (_headerStyle != null)
                return _headerStyle;
            _headerStyle = new GUIStyle(EditorStyles.iconButton);
            _headerStyle.alignment = TextAnchor.MiddleCenter;
            _headerStyle.fontStyle = FontStyle.Bold;
            _headerStyle.fontSize = 11;
            _headerStyle.normal.textColor = new Color(1f, 0.51f, 0f, 1f);
            _headerStyle.hover.textColor = new Color(1f, 0.72f, 0.36f, 1f);
            _headerStyle.active.textColor = new Color(1f, 1f, 1f, 1f);
            return _headerStyle;
        }
    }
}
