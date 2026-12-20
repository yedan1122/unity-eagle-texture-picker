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
        private Material[] _pendingChannelMaterials;
        private readonly List<MaterialChannelGroup> _channelGroups = new List<MaterialChannelGroup>();
        private bool _channelContextActive;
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
            window._pendingChannelMaterials = null;
            window._channelGroups.Clear();
            window._channelContextActive = false;
            if (window._controller != null)
            {
                window._controller.ClearTarget();
                window._view?.ClearMaterialChannels();
            }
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
            window._pendingChannelMaterials = null;
            window._channelGroups.Clear();
            window._channelContextActive = false;
            window._view?.ClearMaterialChannels();
            window.BindTarget(binding);
        }

        /// <summary>
        /// E header entry: open the workbench immediately and show all real
        /// texture slots of the originating material(s) in the right rail.
        /// </summary>
        internal static void OpenForMaterialChannels(UnityEngine.Object[] materials)
        {
            Material[] filtered = MaterialChannelInventory.FilterMaterials(materials);
            if (filtered.Length == 0)
                return;
            EagleTexturePickerWindow window = GetWindow<EagleTexturePickerWindow>(
                false, WindowTitle, true);
            window.minSize = new Vector2(WindowMinWidth, WindowMinHeight);
            window.Show();
            window.Focus();
            window._pendingClearTarget = false;
            window._pendingBinding = null;
            window.ApplyChannelContext(filtered);
        }

        internal static void OpenForMaterialHeaderBinding(UnityTargetBinding binding)
        {
            if (binding == null)
                return;
            OpenAndBind(binding);
        }

        private void BindTarget(UnityTargetBinding binding)
        {
            _pendingChannelMaterials = null;
            _channelGroups.Clear();
            _channelContextActive = false;
            _view?.ClearMaterialChannels();
            if (_controller != null)
                _controller.SetTarget(binding);
            else
                _pendingBinding = binding;
        }

        private void OnEnable()
        {
            // Use the plugin-owned rounded blue frame with a pixel-crisp white E.
            // Unity otherwise shows its generic orange editor-script icon on
            // the window tab and taskbar.
            Texture2D brandIcon = PickerIcons.Get(PickerIconKind.BrandE, EditorGUIUtility.pixelsPerPoint);
            titleContent = new GUIContent(WindowTitle, brandIcon);
            minSize = new Vector2(WindowMinWidth, WindowMinHeight);
        }

        public void CreateGUI()
        {
            CleanupPresentation();
            // Cleanup removes any previous subscription; subscribe once for
            // this live presentation so scene selection drives the rail list.
            Selection.selectionChanged -= OnSceneSelectionChanged;
            Selection.selectionChanged += OnSceneSelectionChanged;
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
            _view.ChannelSelected += OnChannelSelected;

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
            if (_pendingChannelMaterials != null && _pendingChannelMaterials.Length > 0 &&
                _pendingBinding == null && !_pendingClearTarget)
            {
                Material[] pending = _pendingChannelMaterials;
                _pendingChannelMaterials = null;
                ApplyChannelContext(pending);
            }
            _controller.Initialize();
            if (_pendingChooseFolder)
            {
                _pendingChooseFolder = false;
                _controller.ChooseImportFolder();
            }
            SyncUnsavedState();
        }

        private void OnDisable()
        {
            CleanupPresentation();
        }

        private void CleanupPresentation()
        {
            Selection.selectionChanged -= OnSceneSelectionChanged;
            if (_controller != null)
            {
                _controller.SavedForClose -= OnSavedForClose;
                _controller.Changed -= SyncUnsavedState;
            }
            if (_view != null)
            {
                _view.ChannelSelected -= OnChannelSelected;
                _view.Dispose();
            }
            if (_controller != null)
                _controller.Dispose();
            _view = null;
            _controller = null;
            _closeSaveInProgress = false;
            hasUnsavedChanges = false;
            _channelGroups.Clear();
            _channelContextActive = false;
        }

        private void OnSceneSelectionChanged()
        {
            if (_controller == null)
                return;
            GameObject[] gameObjects = Selection.gameObjects;
            Material[] sceneMaterials = MaterialChannelInventory.CollectSceneMaterials(gameObjects);
            if (sceneMaterials.Length > 0)
            {
                ApplyChannelContext(sceneMaterials);
                return;
            }
            Material materialAsset = Selection.activeObject as Material;
            if (materialAsset != null)
            {
                ApplyChannelContext(new UnityEngine.Object[] { materialAsset });
                return;
            }
            // Other asset selections (for example the texture just imported
            // by this workbench) must not erase the current material context.
            if (_channelContextActive)
                ApplyChannelContext(new UnityEngine.Object[0]);
        }

        private void ApplyChannelContext(UnityEngine.Object[] rawMaterials)
        {
            Material[] materials = MaterialChannelInventory.FilterMaterials(rawMaterials);
            if (_controller == null)
            {
                _pendingChannelMaterials = materials;
                return;
            }
            string failure;
            List<MaterialChannelGroup> groups = MaterialChannelInventory.BuildGroups(materials, out failure);
            _channelGroups.Clear();
            _channelGroups.AddRange(groups);
            _channelContextActive = true;
            if (_channelGroups.Count == 0)
            {
                _controller.ClearTarget();
                _view?.SetMaterialChannels(_channelGroups, null, string.Empty,
                    string.IsNullOrEmpty(failure) ? "当前选择没有可用的材质贴图通道。" : failure);
                return;
            }
            MaterialChannelEntry active = MaterialChannelInventory.FindCurrentTarget(
                _channelGroups, _controller.CurrentTarget);
            if (active == null)
                active = MaterialChannelInventory.PickPreferred(_channelGroups);
            if (active != null && MaterialChannelInventory.FindCurrentTarget(
                    _channelGroups, _controller.CurrentTarget) == null)
                BindChannel(active);
            else
                RefreshChannelList(active);
        }

        private void OnChannelSelected(MaterialChannelEntry entry)
        {
            if (_controller == null || entry == null)
                return;
            BindChannel(entry);
        }

        private void BindChannel(MaterialChannelEntry entry)
        {
            if (_controller == null || entry == null || entry.material == null || entry.candidate == null)
                return;
            string failure;
            UnityTargetBinding binding = MaterialHeaderEntryAdapter.CreateMaterialHeaderBinding(
                new UnityEngine.Object[] { entry.material }, entry.candidate, out failure);
            if (binding == null)
            {
                _controller.ShowNotice(string.IsNullOrEmpty(failure)
                    ? "无法绑定这个纹理通道。" : failure);
                RefreshChannelList(null);
                return;
            }
            _controller.SetTarget(binding);
            RefreshChannelList(entry);
        }

        private void RefreshChannelList(MaterialChannelEntry active)
        {
            if (_view == null)
                return;
            _view.SetMaterialChannels(_channelGroups,
                active != null ? active.material : null,
                active != null ? active.propertyName : string.Empty,
                "当前选择没有可用的材质贴图通道。");
        }

        private void SyncUnsavedState()
        {
            if (_controller == null)
            {
                hasUnsavedChanges = false;
                return;
            }
            bool tagsDirty = _controller.IsEditingTags && _controller.IsTagDraftDirty;
            bool trialActive = _controller.IsTrialActive;
            bool dirty = tagsDirty || trialActive;
            if (hasUnsavedChanges != dirty)
                hasUnsavedChanges = dirty;
            if (trialActive)
            {
                saveChangesMessage =
                    "当前有未提交的实时试贴。选择“保存”将确认正式导入并应用到绑定目标；“丢弃”将还原原状态并保留当前候选；“取消”继续试贴。";
            }
            else if (tagsDirty)
            {
                saveChangesMessage =
                    "当前素材的标签草稿尚未保存到 EAGLE。选择“保存”会先验证写回；选择“丢弃”会放弃草稿；选择“取消”留在窗口。";
            }
        }

        public override void SaveChanges()
        {
            if (_controller != null && _controller.IsTrialActive && !_closeApproved)
            {
                if (!_closeSaveInProgress)
                    _ = SaveTrialForCloseAsync();
                return;
            }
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

        private async Task SaveTrialForCloseAsync()
        {
            if (_closeSaveInProgress || _controller == null)
                return;
            _closeSaveInProgress = true;
            try
            {
                await _controller.ApplySelectedAsync();
                if (_controller == null)
                    return;
                ApplyReceipt receipt = _controller.LastReceipt;
                bool committed = receipt != null && receipt.status == ApplyStatus.Completed &&
                                 !_controller.IsTrialActive;
                if (!committed)
                {
                    // Keep the window open so the user can reconcile or
                    // restore explicitly; never replay or silently close.
                    _closeSaveInProgress = false;
                    SyncUnsavedState();
                    return;
                }
                if (_controller.IsEditingTags && _controller.IsTagDraftDirty)
                {
                    _closeSaveInProgress = false;
                    await SaveForCloseAsync();
                    return;
                }
                _closeApproved = true;
                _closeSaveInProgress = false;
                SyncUnsavedState();
                base.SaveChanges();
                Close();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[EAGLE 纹理工作台] 关闭前确认导入试贴失败：" + exception);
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
            {
                _controller.RestoreOriginalTrial();
                _controller.DiscardTagsForClose();
            }
            _closeApproved = true;
            base.DiscardChanges();
            SyncUnsavedState();
        }
    }
}
