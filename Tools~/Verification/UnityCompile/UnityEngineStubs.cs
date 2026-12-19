using System;
using System.Collections.Generic;
using System.Text.Json;

namespace UnityEngine
{
    public class Object
    {
        public string name { get; set; }
        public HideFlags hideFlags { get; set; }
        public static void DestroyImmediate(Object obj) { }
    }

    public class ScriptableObject : Object
    {
        public static T CreateInstance<T>() where T : ScriptableObject, new() { return new T(); }
    }
    public class Component : Object { }
    public class Behaviour : Component { }
    public class MonoBehaviour : Behaviour { }
    public class GameObject : Object
    {
        public GameObject() { }
        public GameObject(string objectName) { this.name = objectName; }
        public T AddComponent<T>() where T : Component, new() { return new T(); }
    }
    public class PropertyAttribute : Attribute { }

    public enum HideFlags { None = 0, HideAndDontSave = 61 }
    public enum TextureFormat { RGBA32 = 4 }
    public enum ScaleMode { StretchToFill = 0, ScaleAndCrop = 1, ScaleToFit = 2 }

    public struct Vector2
    {
        public float x;
        public float y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero { get { return new Vector2(0f, 0f); } }
    }

    public struct Vector3
    {
        public float x;
        public float y;
        public float z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
    }

    public struct Rect
    {
        public float x;
        public float y;
        public float width;
        public float height;
        public float xMin { get { return x; } }
        public float yMin { get { return y; } }
        public float xMax { get { return x + width; } }
        public float yMax { get { return y + height; } }
        public bool Contains(Vector2 point)
        {
            return point.x >= x && point.x < xMax && point.y >= y && point.y < yMax;
        }
        public Rect(float x, float y, float width, float height)
        {
            this.x = x; this.y = y; this.width = width; this.height = height;
        }
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1f)
        {
            this.r = r; this.g = g; this.b = b; this.a = a;
        }
        public static Color white { get { return new Color(1f, 1f, 1f, 1f); } }
    }

    public struct Color32
    {
        public byte r, g, b, a;
        public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; }
    }

    public class Texture : Object
    {
        public int width { get; set; }
        public int height { get; set; }
    }

    public class Texture2D : Texture
    {
        public Texture2D(int width, int height, TextureFormat format, bool mipChain)
        {
            this.width = width; this.height = height;
        }
        public void LoadRawTextureData(byte[] data) { }
        public void Apply(bool updateMipmaps, bool makeNoLongerReadable) { }
        public Color32[] GetPixels32() { return new Color32[width * height]; }
        public void SetPixels32(Color32[] colors) { }
    }

    public static class ImageConversion
    {
        public static byte[] EncodeToPNG(Texture2D texture) { return new byte[64]; }
        public static byte[] EncodeToJPG(Texture2D texture, int quality) { return new byte[64]; }
        public static bool LoadImage(Texture2D texture, byte[] data) { return true; }
    }

    public class Shader : Object
    {
        public readonly List<string> PropertyNames = new List<string>();
        public static Shader Find(string name) { return null; }
        public Shader AddProperty(string propertyName)
        {
            PropertyNames.Add(propertyName);
            return this;
        }
    }

    public class Material : Object
    {
        private readonly Dictionary<string, Texture> _textures = new Dictionary<string, Texture>();
        public Material() { }
        public Material(Shader shader) { this.shader = shader; }
        public Shader shader { get; set; }
        public bool HasProperty(string name)
        {
            return _textures.ContainsKey(name) ||
                   (shader != null && shader.PropertyNames.Contains(name));
        }
        public bool HasProperty(int nameId) { return false; }
        public void SetTexture(string name, Texture value) { _textures[name] = value; }
        public Texture GetTexture(string name)
        {
            Texture value;
            return _textures.TryGetValue(name, out value) ? value : null;
        }
        public Dictionary<string, Texture> CloneTextures() { return new Dictionary<string, Texture>(_textures); }
        public void RestoreTextures(Dictionary<string, Texture> snapshot)
        {
            _textures.Clear();
            foreach (KeyValuePair<string, Texture> pair in snapshot)
                _textures[pair.Key] = pair.Value;
        }
    }

    public static class Mathf
    {
        public static float Max(float a, float b) { return Math.Max(a, b); }
        public static int Max(int a, int b) { return Math.Max(a, b); }
        public static float Min(float a, float b) { return Math.Min(a, b); }
        public static int Min(int a, int b) { return Math.Min(a, b); }
        public static float Clamp(float value, float min, float max) { return Math.Min(max, Math.Max(min, value)); }
        public static int Clamp(int value, int min, int max) { return Math.Min(max, Math.Max(min, value)); }
        public static int FloorToInt(float value) { return (int)Math.Floor(value); }
        public static int CeilToInt(float value) { return (int)Math.Ceiling(value); }
        public static float Round(float value) { return (float)Math.Round(value); }
        public static float Abs(float value) { return Math.Abs(value); }
        public static int RoundToInt(float value) { return (int)Math.Round(value); }
        public static bool Approximately(float a, float b) { return Math.Abs(a - b) < 1e-5f; }
    }

    public static class Application
    {
        public static void OpenURL(string url) { }
        public static string unityVersion { get; set; } = "2023.1.20f1c1";
        private static string s_DataPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "EagleStubProject", "Assets");
        public static string dataPath
        {
            get { return s_DataPath; }
            set { s_DataPath = value; }
        }
        public static string productName { get { return "EagleStubProject"; } }
    }

    public enum GraphicsDeviceType
    {
        Null = 0,
        Direct3D11 = 2
    }

    public static class SystemInfo
    {
        public static GraphicsDeviceType graphicsDeviceType { get; set; } = GraphicsDeviceType.Null;
    }

    public static class Debug
    {
        public static void Log(object message) { }
        public static void LogWarning(object message) { }
        public static void LogError(object message) { }
    }

    public static class JsonUtility
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            IncludeFields = true,
            PropertyNameCaseInsensitive = true
        };
        public static string ToJson(object obj) { return JsonSerializer.Serialize(obj, Options); }
        public static string ToJson(object obj, bool prettyPrint)
        {
            return JsonSerializer.Serialize(obj, new JsonSerializerOptions
            {
                IncludeFields = true,
                PropertyNameCaseInsensitive = true,
                WriteIndented = prettyPrint
            });
        }
        public static T FromJson<T>(string json)
        {
            if (string.IsNullOrEmpty(json))
                return default(T);
            return JsonSerializer.Deserialize<T>(json, Options);
        }
    }

    public enum KeyCode
    {
        None, Return, KeypadEnter, Escape, Space, LeftArrow, RightArrow, UpArrow, DownArrow,
        F, R, T, Alpha1, Alpha4, Backspace
    }

    public sealed class GUIContent
    {
        public static readonly GUIContent none = new GUIContent(string.Empty);
        public GUIContent(string text) { this.text = text; }
        public GUIContent(string text, string tooltip) { this.text = text; this.tooltip = tooltip; }
        public GUIContent(string text, Texture image) { this.text = text; this.image = image; }
        public string text;
        public string tooltip;
        public Texture image;
    }

    public enum FontStyle { Normal, Bold, Italic, BoldAndItalic }
    public enum TextAnchor { UpperLeft, UpperCenter, UpperRight, MiddleLeft, MiddleCenter, MiddleRight, LowerLeft, LowerCenter, LowerRight }

    public class GUIStyleState
    {
        public Color textColor;
    }

    public class GUIStyle
    {
        public int fontSize;
        public FontStyle fontStyle;
        public TextAnchor alignment;
        public bool wordWrap;
        public GUIStyleState normal { get; } = new GUIStyleState();
        public GUIStyleState hover { get; } = new GUIStyleState();
        public GUIStyleState active { get; } = new GUIStyleState();
        public GUIStyle() { }
        public GUIStyle(GUIStyle other) { }
    }

    public sealed class GUILayoutOption { }

    public static class GUI
    {
        public static Color backgroundColor;
        public static bool Button(Rect position, string text, GUIStyle style) { return false; }
        public static bool Button(Rect position, GUIContent content, GUIStyle style) { return false; }
        public static void Label(Rect position, string text, GUIStyle style) { }
        public static void Label(Rect position, GUIContent content, GUIStyle style) { }
        public static void DrawTexture(Rect position, Texture image, ScaleMode scaleMode, bool alphaBlend) { }
        public static void SetNextControlName(string name) { }
        public static string GetNameOfFocusedControl() { return string.Empty; }
    }

    public enum EventType { Repaint, Layout, MouseDown, MouseMove, MouseUp, KeyDown, Ignore, Used }

    public sealed class Event
    {
        public static Event current { get; } = new Event();
        public EventType type;
        public KeyCode keyCode;
        public int button;
        public Vector2 mousePosition;
        public void Use() { }
    }

    public struct Resolution { public int width; public int height; }

    public static class Screen
    {
        public static Resolution currentResolution { get; set; } =
            new Resolution { width = 1920, height = 1080 };
    }

    public static class GUILayout
    {
        public static void FlexibleSpace() { }
        public static bool Button(GUIContent content, GUIStyle style, params GUILayoutOption[] options) { return false; }
        public static GUILayoutOption Width(float width) { return new GUILayoutOption(); }
    }
}
