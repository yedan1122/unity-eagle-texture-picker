using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yedan.EagleTexturePicker
{
    /// <summary>
    /// Existing public entry points (field drawer, Inspector header and Tools
    /// menu) now host the UI Toolkit workbench. Only presentation wiring and
    /// EditorWindow prompts live here.
    /// </summary>
    public sealed class EagleTexturePickerWindow : EditorWindow
    {
        private const string WindowTitle = "EAGLE 纹理工作台";
        private const float WindowMinWidth = 520f;
        private const float WindowMinHeight = 420f;

        private PickerSessionController _controller;
        private PickerMinimalView _view;
        private UnityTargetBinding _pendingBinding;
        private UnityEngine.Object[] _pendingHeaderMaterials;
        private List<MaterialHeaderCandidate> _pendingHeaderCandidates;
        private string _pendingHeaderNotice;
        private bool _pendingChooseFolder;
        private bool _pendingClearTarget;
        private bool _closeSaveInProgress;
        private bool _closeApproved;

        [MenuItem("Eagle/纹理选择器")]
        public static void OpenWindow()
        {
            EagleTexturePickerWindow window = GetWindow<EagleTexturePickerWindow>(
                false, WindowTitle, true);
            window.minSize = new Vector2(WindowMinWidth, WindowMinHeight);
            window.Show();
            window.Focus();
            if (window._controller != null)
                window._controller.ClearTarget();
            else
                window._pendingClearTarget = true;
        }

        [MenuItem("Eagle/设置导入目录…")]
        public static void ChooseImportFolder()
        {
            EagleTexturePickerWindow window = GetWindow<EagleTexturePickerWindow>(
                false, WindowTitle, true);
            window.minSize = new Vector2(WindowMinWidth, WindowMinHeight);
            window.Show();
            window.Focus();
            if (window._controller != null)
                window._controller.ChooseImportFolder();
            else
                window._pendingChooseFolder = true;
        }

        public static void OpenForMaterialProperty(
            UnityEngine.Object[] materials, string propertyName, string label)
        {
            UnityTargetBinding binding = UnityTargetAdapter.CreateMaterialBinding(
                materials, propertyName, label);
            OpenAndBind(binding);
        }

        internal static void OpenForMaterialHeaderChooser(
            UnityEngine.Object[] materials, List<MaterialHeaderCandidate> candidates)
        {
            if (materials == null || materials.Length == 0 || candidates == null || candidates.Count == 0)
                return;
            EagleTexturePickerWindow window = GetWindow<EagleTexturePickerWindow>(
                false, WindowTitle, true);
            window.minSize = new Vector2(WindowMinWidth, WindowMinHeight);
            window._pendingHeaderMaterials = materials;
            window._pendingHeaderCandidates = candidates;
            window.Show();
            window.Focus();
            if (window._view != null)
                window.ShowPendingHeaderChooser();
        }

        private void ShowPendingHeaderChooser()
        {
            if (_view == null || _pendingHeaderMaterials == null || _pendingHeaderCandidates == null)
                return;
            UnityEngine.Object[] materials = _pendingHeaderMaterials;
            List<MaterialHeaderCandidate> candidates = _pendingHeaderCandidates;
            _pendingHeaderMaterials = null;
            _pendingHeaderCandidates = null;
            _view.ShowMaterialHeaderChooser(materials, candidates);
        }

        internal static void ShowMaterialHeaderNotice(string message)
        {
            EagleTexturePickerWindow window = GetWindow<EagleTexturePickerWindow>(
                false, WindowTitle, true);
            window.minSize = new Vector2(WindowMinWidth, WindowMinHeight);
            window._pendingHeaderNotice = string.IsNullOrEmpty(message)
                ? "材质贴图槽位不可用，未修改目标。" : message;
            window.Show();
            window.Focus();
            if (window._view != null)
                window.ShowPendingHeaderNotice();
        }

        private void ShowPendingHeaderNotice()
        {
            if (_view == null || string.IsNullOrEmpty(_pendingHeaderNotice))
                return;
            string message = _pendingHeaderNotice;
            _pendingHeaderNotice = null;
            _view.ShowMaterialHeaderNotice(message);
        }

        public static void OpenForProperty(SerializedProperty property)
        {
            if (property == null)
                throw new ArgumentNullException(nameof(property));
            if (property.propertyType != SerializedPropertyType.ObjectReference)
                throw new ArgumentException(
                    "EAGLE 纹理按钮只能用于对象引用（Texture）字段。", nameof(property));

            SerializedObject serializedObject = property.serializedObject;
            UnityEngine.Object[] targets = serializedObject.targetObjects;
            string owner = targets != null && targets.Length > 0 && targets[0] != null
                ? targets[0].name : "对象";
            string label = targets != null && targets.Length > 1
                ? targets.Length + " 个对象 · " + property.displayName
                : owner + " · " + property.displayName;
            OpenForTargets(targets, property.propertyPath, label);
        }

        public static void OpenForTargets(
            UnityEngine.Object[] targets, string propertyPath, string label)
        {
            UnityTargetBinding binding = UnityTargetAdapter.CreateSerializedBinding(
                targets, propertyPath, label);
            OpenAndBind(binding);
        }

        private static void OpenAndBind(UnityTargetBinding binding)
        {
            EagleTexturePickerWindow window = GetWindow<EagleTexturePickerWindow>(
                false, WindowTitle, true);
            window.minSize = new Vector2(WindowMinWidth, WindowMinHeight);
            window.Show();
            window.Focus();
            window._pendingClearTarget = false;
            window.BindTarget(binding);
        }

        internal static void OpenForMaterialHeaderBinding(UnityTargetBinding binding)
        {
            if (binding == null)
                return;
            OpenAndBind(binding);
        }

        private void BindTarget(UnityTargetBinding binding)
        {
            if (_controller != null)
                _controller.SetTarget(binding);
            else
                _pendingBinding = binding;
        }

        private void OnEnable()
        {
            titleContent = new GUIContent(WindowTitle);
            minSize = new Vector2(WindowMinWidth, WindowMinHeight);
        }

        public void CreateGUI()
        {
            CleanupPresentation();
            _closeApproved = false;
            rootVisualElement.Clear();
            rootVisualElement.style.flexGrow = 1f;

            VisualTreeAsset layout = PickerUiAssets.LoadMinimalWorkbenchLayout();
            if (layout == null)
            {
                var error = new Label(
                    "EAGLE 纹理工作台资源缺失。请完整安装插件（UXML/USS 与 Runtime、Editor 一起），不要只复制 .cs 文件。")
                {
                    name = "eagle-ui-install-error"
                };
                error.style.paddingLeft = 16f;
                error.style.paddingTop = 16f;
                error.style.whiteSpace = WhiteSpace.Normal;
                rootVisualElement.Add(error);
                return;
            }

            var documentRoot = new VisualElement { name = "eagle-workbench-document" };
            documentRoot.style.flexGrow = 1f;
            documentRoot.style.flexShrink = 1f;
            layout.CloneTree(documentRoot);
            rootVisualElement.Add(documentRoot);

            ProjectSettingsStore projectSettings = ProjectSettingsStore.ForCurrentProject();
            var preferences = new PickerPreferencesStore();
            var workspaceStore = WorkspaceStateStore.ForCurrentProject();
            var gateway = new EagleGateway(preferences.Data.endpoint);
            _controller = new PickerSessionController(
                gateway, projectSettings, preferences, workspaceStore);
            _controller.SavedForClose += OnSavedForClose;
            _controller.Changed += SyncUnsavedState;
            var locator = new EagleLocator(gateway);
            _view = new PickerMinimalView(_controller, documentRoot, locator);

            if (_pendingBinding != null)
            {
                _pendingClearTarget = false;
                _controller.SetTarget(_pendingBinding);
                _pendingBinding = null;
            }
            else if (_pendingClearTarget)
            {
                _pendingClearTarget = false;
                _controller.ClearTarget();
            }
            _controller.Initialize();
            if (_pendingChooseFolder)
            {
                _pendingChooseFolder = false;
                _controller.ChooseImportFolder();
            }
            ShowPendingHeaderChooser();
            ShowPendingHeaderNotice();
            SyncUnsavedState();
        }

        private void OnDisable()
        {
            CleanupPresentation();
        }

        private void CleanupPresentation()
        {
            if (_controller != null)
            {
                _controller.SavedForClose -= OnSavedForClose;
                _controller.Changed -= SyncUnsavedState;
            }
            if (_view != null)
                _view.Dispose();
            if (_controller != null)
                _controller.Dispose();
            _view = null;
            _controller = null;
            _pendingHeaderMaterials = null;
            _pendingHeaderCandidates = null;
            _pendingHeaderNotice = null;
            _closeSaveInProgress = false;
            hasUnsavedChanges = false;
        }

        private void SyncUnsavedState()
        {
            if (_controller == null)
            {
                hasUnsavedChanges = false;
                return;
            }
            bool dirty = _controller.IsEditingTags && _controller.IsTagDraftDirty;
            if (hasUnsavedChanges != dirty)
                hasUnsavedChanges = dirty;
            if (dirty)
            {
                saveChangesMessage =
                    "当前素材的标签草稿尚未保存到 EAGLE。选择“保存”会先验证写回；选择“丢弃”会放弃草稿；选择“取消”留在窗口。";
            }
        }

        public override void SaveChanges()
        {
            if (_controller == null || !_controller.IsEditingTags || !_controller.IsTagDraftDirty)
            {
                base.SaveChanges();
                return;
            }
            if (_closeApproved)
            {
                base.SaveChanges();
                return;
            }
            if (!_closeSaveInProgress)
                _ = SaveForCloseAsync();
        }

        private async Task SaveForCloseAsync()
        {
            if (_closeSaveInProgress || _controller == null)
                return;
            _closeSaveInProgress = true;
            try
            {
                await _controller.RequestSaveForCloseAsync();
                if (!_closeApproved && _controller != null)
                    _closeSaveInProgress = false;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[EAGLE 纹理工作台] 关闭前保存标签失败：" + exception);
                if (_controller != null)
                {
                    _closeSaveInProgress = false;
                    SyncUnsavedState();
                }
            }
        }

        private void OnSavedForClose()
        {
            _closeApproved = true;
            _closeSaveInProgress = false;
            SyncUnsavedState();
            base.SaveChanges();
            Close();
        }

        public override void DiscardChanges()
        {
            if (_controller != null)
                _controller.DiscardTagsForClose();
            _closeApproved = true;
            base.DiscardChanges();
            SyncUnsavedState();
        }
    }
}
