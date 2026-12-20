using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yedan.EagleTexturePicker
{
    /// <summary>
    /// Resolves the workbench layout by stable asset GUID, so both UPM package
    /// installs and complete Assets installs work without assembly-relative paths.
    /// </summary>
    internal static class PickerUiAssets
    {
        public const string WorkbenchUxmlGuid = "e061e0a6006046c1a6800a5f40ec9a01";
        public const string WorkbenchUssGuid = "e061e0a6006046c1a6800a5f40ec9a02";
        public const string MinimalWorkbenchUxmlGuid = "7103f0eaf4f241d1b60540a530583199";
        public const string PickerThemeUssGuid = "e061e0a6006046c1a6800a5f40ec9a06";

        public static VisualTreeAsset LoadMinimalWorkbenchLayout()
        {
            string path = AssetDatabase.GUIDToAssetPath(MinimalWorkbenchUxmlGuid);
            if (string.IsNullOrEmpty(path))
            {
                Debug.LogError("[Eagle Texture Bridge] 找不到极简工作台 UXML 资源 GUID " +
                               MinimalWorkbenchUxmlGuid + "。请完整安装插件。");
                return null;
            }
            VisualTreeAsset asset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(path);
            if (asset == null)
                Debug.LogError("[Eagle Texture Bridge] 无法加载极简工作台 UXML 资源：" + path);
            return asset;
        }

        public static VisualTreeAsset LoadWorkbenchLayout()
        {
            string path = AssetDatabase.GUIDToAssetPath(WorkbenchUxmlGuid);
            if (string.IsNullOrEmpty(path))
            {
                Debug.LogError("[Eagle Texture Bridge] 找不到 UXML 资源 GUID " + WorkbenchUxmlGuid +
                               "。请完整安装插件，不要只复制 .cs 文件。");
                return null;
            }
            VisualTreeAsset asset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(path);
            if (asset == null)
            {
                Debug.LogError("[Eagle Texture Bridge] 无法加载 UXML 资源：" + path);
            }
            return asset;
        }

        public static string WorkbenchUssPath
        {
            get { return AssetDatabase.GUIDToAssetPath(WorkbenchUssGuid); }
        }
    }
}
