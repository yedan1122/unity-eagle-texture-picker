using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityEditor
{
    public enum SerializedPropertyType
    {
        Generic = 0,
        Integer = 1,
        Boolean = 2,
        Float = 3,
        String = 4,
        Color = 5,
        ObjectReference = 6
    }

    public class SerializedProperty
    {
        public SerializedPropertyType propertyType { get; set; }
        public string type { get; set; }
        public bool editable { get; set; }
        public UnityEngine.Object objectReferenceValue { get; set; }
        public string displayName { get; set; }
        public string name { get; set; }
        public string propertyPath { get; set; }
        public SerializedObject serializedObject { get; set; }
        public bool NextVisible(bool enterChildren) { return false; }
    }

    public class SerializedObject
    {
        public SerializedObject(UnityEngine.Object target) { targetObjects = new[] { target }; }
        public SerializedObject(UnityEngine.Object[] targets) { targetObjects = targets ?? new UnityEngine.Object[0]; }
        public UnityEngine.Object[] targetObjects { get; private set; }
        public void Update() { }
        public SerializedProperty FindProperty(string propertyPath) { return null; }
        public SerializedProperty GetIterator() { return new SerializedProperty(); }
        public bool ApplyModifiedProperties() { return true; }
    }

    public class PropertyDrawer
    {
        public FieldInfo fieldInfo { get; set; }
        public virtual void OnGUI(Rect position, SerializedProperty property, GUIContent label) { }
    }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class CustomPropertyDrawer : Attribute
    {
        public CustomPropertyDrawer(Type type) { }
    }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class MenuItem : Attribute
    {
        public string menuItem;
        public MenuItem(string itemName) { menuItem = itemName; }
    }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class InitializeOnLoadAttribute : Attribute { }

    public class Editor : ScriptableObject
    {
        public UnityEngine.Object target { get; set; }
        public UnityEngine.Object[] targets { get; set; }
        public static Action<Editor> finishedDefaultHeaderGUI;
    }

    public static class EditorGUILayout
    {
        public sealed class HorizontalScope : IDisposable
        {
            public HorizontalScope() { }
            public void Dispose() { }
        }
    }

    public static class EditorStyles
    {
        public static GUIStyle miniButton { get; } = new GUIStyle();
        public static GUIStyle iconButton { get; } = new GUIStyle();
        public static GUIStyle boldLabel { get; } = new GUIStyle();
    }

    public static class EditorGUIUtility
    {
        public static bool isProSkin { get { return true; } }
        public static float pixelsPerPoint { get { return 1f; } }
        public static void PingObject(UnityEngine.Object obj) { }
        public static GUIContent IconContent(string name) { return new GUIContent(string.Empty); }
        public static void AddCursorRect(Rect position, MouseCursor cursor) { }
        public static string systemCopyBuffer { get; set; } = string.Empty;
    }
    public enum MouseCursor { Arrow = 0, Link = 4, MoveArrow = 6 }

    public static class EditorGUI
    {
        public static void DrawRect(Rect rect, Color color) { }
        public static void PropertyField(Rect position, SerializedProperty property, GUIContent label, bool includeChildren) { }
        public static GUIContent BeginProperty(Rect totalPosition, GUIContent label, SerializedProperty property) { return label; }
        public static void EndProperty() { }
        public static Rect PrefixLabel(Rect totalPosition, GUIContent label) { return totalPosition; }
        public static void BeginChangeCheck() { }
        public static bool EndChangeCheck() { return false; }
        public static UnityEngine.Object ObjectField(
            Rect position, GUIContent label, UnityEngine.Object obj, Type objType, bool allowSceneObjects) { return obj; }
    }

    public static class GUIUtility
    {
        public static Rect GUIToScreenRect(Rect rect) { return rect; }
    }

    public abstract class PopupWindowContent
    {
        public EditorWindow editorWindow { get; } = new EditorWindow();
        public abstract Vector2 GetWindowSize();
        public abstract void OnGUI(Rect rect);
        public virtual void OnOpen() { }
        public virtual void OnClose() { }
    }

    public static class PopupWindow
    {
        public static void Show(Rect activatorRect, PopupWindowContent content) { }
    }

    public static class EditorUtility
    {
        public static bool IsPersistent(UnityEngine.Object target) { return false; }
        public static void SetDirty(UnityEngine.Object target) { }
        public static bool DisplayDialog(string title, string message, string ok) { return true; }
        public static bool DisplayDialog(string title, string message, string ok, string cancel) { return true; }
        public static int DisplayDialogComplex(string title, string message, string ok, string cancel, string alt)
        {
            return 1;
        }
        public static string OpenFolderPanel(string title, string folder, string defaultName) { return string.Empty; }
    }

    public static class AssetPreview
    {
        public static Texture2D GetAssetPreview(UnityEngine.Object asset) { return null; }
    }

    public static class Undo
    {
        private sealed class MaterialSnapshot
        {
            public Material material;
            public Dictionary<string, Texture> textures;
            public int group;
        }
        private static int s_Group;
        private static readonly List<MaterialSnapshot> s_Stack = new List<MaterialSnapshot>();
        internal static void Reset() { s_Group = 0; s_Stack.Clear(); }
        public static void IncrementCurrentGroup() { s_Group++; }
        public static int GetCurrentGroup() { return s_Group; }
        public static void SetCurrentGroupName(string name) { }
        public static void RegisterCompleteObjectUndo(UnityEngine.Object target, string name)
        {
            var material = target as Material;
            if (material == null)
                return;
            s_Stack.Add(new MaterialSnapshot
            {
                material = material,
                textures = material.CloneTextures(),
                group = s_Group
            });
        }
        public static void RecordObject(UnityEngine.Object target, string name)
        {
            RegisterCompleteObjectUndo(target, name);
        }
        public static void RegisterCompleteObjectUndo(UnityEngine.Object[] targets, string name)
        {
            if (targets == null) return;
            for (int i = 0; i < targets.Length; i++)
                RegisterCompleteObjectUndo(targets[i], name);
        }
        public static void CollapseUndoOperations(int groupIndex) { }
        public static void PerformUndo()
        {
            if (s_Stack.Count == 0) return;
            int group = s_Stack[s_Stack.Count - 1].group;
            for (int i = s_Stack.Count - 1; i >= 0; i--)
            {
                if (s_Stack[i].group != group) break;
                s_Stack[i].material.RestoreTextures(s_Stack[i].textures);
            }
            for (int i = s_Stack.Count - 1; i >= 0; i--)
            {
                if (s_Stack[i].group != group) break;
                s_Stack.RemoveAt(i);
            }
        }
    }

    public static class Selection
    {
        public static UnityEngine.Object activeObject { get; set; }
        public static GameObject[] gameObjects { get; set; } = new GameObject[0];
        public static event Action selectionChanged;
    }

    public static class EditorApplication
    {
        public static Action update;
        public static Action delayCall;
        public static Action<PlayModeStateChange> playModeStateChanged;
        public static string applicationContentsPath { get { return string.Empty; } }
        public static double timeSinceStartup { get { return Environment.TickCount64 / 1000.0; } }
    }

    public enum PlayModeStateChange
    {
        EnteredEditMode = 0, ExitingEditMode = 1, EnteredPlayMode = 2,
        ExitingPlayMode = 3, EnteredPaused = 4, ExitingPaused = 5
    }

    public static class AssemblyReloadEvents
    {
        public static Action beforeAssemblyReload;
    }

    public static class EditorPrefs
    {
        private static readonly Dictionary<string, object> Values = new Dictionary<string, object>();
        public static void Reset() { Values.Clear(); }
        public static string GetString(string key, string defaultValue)
        {
            object value;
            return Values.TryGetValue(key, out value) ? (string)value : defaultValue;
        }
        public static void SetString(string key, string value) { Values[key] = value; }
        public static bool GetBool(string key, bool defaultValue)
        {
            object value;
            return Values.TryGetValue(key, out value) ? (bool)value : defaultValue;
        }
        public static void SetBool(string key, bool value) { Values[key] = value; }
        public static float GetFloat(string key, float defaultValue)
        {
            object value;
            return Values.TryGetValue(key, out value) ? (float)value : defaultValue;
        }
        public static void SetFloat(string key, float value) { Values[key] = value; }
        public static int GetInt(string key, int defaultValue)
        {
            object value;
            return Values.TryGetValue(key, out value) ? (int)value : defaultValue;
        }
        public static void SetInt(string key, int value) { Values[key] = value; }
        public static bool HasKey(string key) { return Values.ContainsKey(key); }
        public static void DeleteKey(string key) { Values.Remove(key); }
    }

    [Flags]
    public enum ImportAssetOptions
    {
        Default = 0,
        ForceUpdate = 1,
        ForceSynchronousImport = 8
    }

    public static class AssetDatabase
    {
        private static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();
        internal static void Reset() { Textures.Clear(); }
        private static string FullPath(string assetPath)
        {
            return Path.GetFullPath(Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")),
                (assetPath ?? string.Empty).Replace('/', Path.DirectorySeparatorChar)));
        }
        public static bool IsValidFolder(string path) { return Directory.Exists(FullPath(path)); }
        public static string AssetPathToGUID(string path) { return "stub-guid-" + path; }
        public static bool DeleteAsset(string path) { return true; }
        public static string CreateFolder(string parentFolder, string newFolderName)
        {
            string full = FullPath(parentFolder + "/" + newFolderName);
            Directory.CreateDirectory(full);
            return "stub-" + newFolderName;
        }
        public static void ImportAsset(string path, ImportAssetOptions options)
        {
            string full = FullPath(path);
            if (!File.Exists(full))
                return;
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false)
            {
                name = Path.GetFileNameWithoutExtension(path)
            };
            Textures[path] = texture;
        }
        public static T LoadAssetAtPath<T>(string assetPath) where T : class
        {
            if (typeof(T) == typeof(Texture2D) && Textures.TryGetValue(assetPath, out Texture2D texture))
                return texture as T;
            if (typeof(T) == typeof(UnityEngine.Object) && Textures.TryGetValue(assetPath, out Texture2D obj))
                return obj as T;
            return null;
        }
        public static string GUIDToAssetPath(string guid) { return string.Empty; }
        public static string[] GetAllAssetPaths() { return new string[0]; }
        public static string GetAssetPath(UnityEngine.Object asset) { return string.Empty; }
        public static string[] FindAssets(string filter) { return new string[0]; }
    }

    public sealed class GenericMenu
    {
        public delegate void MenuFunction();
        public void AddItem(GUIContent content, bool on, MenuFunction func) { }
        public void ShowAsContext() { }
    }

    public static class ShaderUtil
    {
        public enum ShaderPropertyType { Color, Vector, Float, Range, TexEnv }
        public static int GetPropertyCount(Shader shader) { return shader != null ? shader.PropertyNames.Count : 0; }
        public static ShaderPropertyType GetPropertyType(Shader shader, int propertyIndex) { return ShaderPropertyType.TexEnv; }
        public static string GetPropertyName(Shader shader, int propertyIndex)
        {
            return shader != null && propertyIndex >= 0 && propertyIndex < shader.PropertyNames.Count
                ? shader.PropertyNames[propertyIndex] : string.Empty;
        }
        public static string GetPropertyDescription(Shader shader, int propertyIndex) { return GetPropertyName(shader, propertyIndex); }
        public static bool IsShaderPropertyHidden(Shader shader, int propertyIndex) { return false; }
        public static bool IsShaderPropertyNonModifiableTexureProperty(Shader shader, int propertyIndex) { return false; }
        public static UnityEngine.Rendering.TextureDimension GetTexDim(Shader shader, int propertyIndex) { return UnityEngine.Rendering.TextureDimension.Tex2D; }
    }

    public class EditorWindow : ScriptableObject
    {
        public Vector2 minSize { get; set; }
        public Rect position { get; set; }
        public GUIContent titleContent { get; set; }
        public bool hasUnsavedChanges { get; set; }
        public string saveChangesMessage { get; set; }
        public VisualElement rootVisualElement { get; } = new VisualElement();

        public void Show() { }
        public void Focus() { }
        public void Close() { }
        public void Repaint() { }
        public static T GetWindow<T>(bool utility, string title, bool focus) where T : EditorWindow, new()
        {
            return new T();
        }
        public static T GetWindow<T>() where T : EditorWindow, new() { return new T(); }
        public void CreateGUI() { }
        public virtual void SaveChanges() { }
        public virtual void DiscardChanges() { }
    }
}

namespace UnityEditor.SceneManagement
{
    public static class EditorSceneManager
    {
        public static Action<UnityEngine.SceneManagement.Scene, string> sceneSaving;
    }
}
