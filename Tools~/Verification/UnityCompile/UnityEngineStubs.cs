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
        public static T[] FindObjectsByType<T>(FindObjectsInactive inactive, FindObjectsSortMode sortMode) where T : Object { return new T[0]; }
        public int GetInstanceID() { return 0; }
    }

    public class ScriptableObject : Object
    {
        public static T CreateInstance<T>() where T : ScriptableObject, new() { return new T(); }
    }
    public class Component : Object { }
    public class Behaviour : Component { }
    public class MonoBehaviour : Behaviour { }
    public class Renderer : Component
    {
        public GameObject gameObject { get; } = new GameObject();
        public Material sharedMaterial { get; set; }
        public Material[] sharedMaterials { get; set; } = new Material[0];
        public void GetPropertyBlock(MaterialPropertyBlock block, int materialIndex) { }
        public void SetPropertyBlock(MaterialPropertyBlock block, int materialIndex) { }
    }
    public class MeshRenderer : Renderer { }
    public class SkinnedMeshRenderer : Renderer { }
    public class SpriteRenderer : Renderer { }
    public class ParticleSystemRenderer : Renderer
    {
        public ParticleSystemRenderMode renderMode { get; set; }
    }
    public sealed class MaterialPropertyBlock
    {
        public bool isEmpty { get { return true; } }
        public void SetTexture(string name, Texture value) { }
        public Texture GetTexture(string name) { return null; }
        public void SetColor(string name, Color value) { }
        public Color GetColor(string name) { return new Color(); }
        public void SetFloat(string name, float value) { }
        public float GetFloat(string name) { return 0f; }
        public void SetVector(string name, Vector4 value) { }
        public Vector4 GetVector(string name) { return new Vector4(); }
        public bool HasProperty(string name) { return false; }
        public bool HasColor(string name) { return false; }
        public bool HasVector(string name) { return false; }
        public bool HasFloat(string name) { return false; }
        public bool HasTexture(string name) { return false; }
    }
    public class GameObject : Object
    {
        public UnityEngine.SceneManagement.Scene scene { get; } = new UnityEngine.SceneManagement.Scene();
        public Transform transform { get; } = new Transform();
        public GameObject() { }
        public GameObject(string objectName) { this.name = objectName; }
        public T AddComponent<T>() where T : Component, new() { return new T(); }
        public T GetComponent<T>() where T : Component, new() { return new T(); }
        public T[] GetComponentsInChildren<T>(bool includeInactive) { return new T[0]; }
    }
    public class Transform : Component
    {
        public Vector3 position { get; set; }
        public Quaternion rotation { get; set; }
    }
    public struct Quaternion
    {
        public static Quaternion identity { get { return new Quaternion(); } }
    }
    public class PropertyAttribute : Attribute { }

    public enum HideFlags { None = 0, HideAndDontSave = 61 }
    public enum FindObjectsInactive { Exclude = 0, Include = 1 }
    public enum FindObjectsSortMode { None = 0, InstanceID = 1 }
    public enum TextureFormat { RGBA32 = 4 }
    public enum ScaleMode { StretchToFill = 0, ScaleAndCrop = 1, ScaleToFit = 2 }
    public enum TextClipping { Overflow = 0, Clip = 1 }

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
        public static Vector3 zero { get { return new Vector3(0f, 0f, 0f); } }
    }
    public struct Vector4
    {
        public float x, y, z, w;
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
        public static Color black { get { return new Color(0f, 0f, 0f, 1f); } }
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
        public UnityEngine.Rendering.TextureDimension dimension { get; set; }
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
        public Color GetPixel(int x, int y) { return new Color(); }
        public void ReadPixels(Rect source, int destX, int destY) { }
    }
    public class RenderTexture : Texture
    {
        public RenderTexture(int width, int height, int depth, RenderTextureFormat format) { }
        public bool Create() { return true; }
        public void Release() { }
        public static RenderTexture active { get; set; }
    }
    public enum RenderTextureFormat { ARGB32 = 0 }
    public enum CameraClearFlags { Skybox = 1, SolidColor = 2 }
    public class Camera : Behaviour
    {
        public GameObject gameObject { get; } = new GameObject();
        public bool orthographic { get; set; }
        public float orthographicSize { get; set; }
        public CameraClearFlags clearFlags { get; set; }
        public Color backgroundColor { get; set; }
        public float nearClipPlane { get; set; }
        public float farClipPlane { get; set; }
        public RenderTexture targetTexture { get; set; }
        public Transform transform { get; } = new Transform();
        public void Render() { }
    }
    public class Mesh : Object
    {
        public Vector3[] vertices { get; set; }
        public Vector2[] uv { get; set; }
        public int[] triangles { get; set; }
        public void RecalculateBounds() { }
    }
    public class MeshFilter : Component
    {
        public Mesh sharedMesh { get; set; }
    }
    public enum ParticleSystemSimulationSpace { Local = 0, World = 1 }
    public enum ParticleSystemRenderMode { Billboard = 0 }
    public class ParticleSystem : Component
    {
        public sealed class MainModule
        {
            public bool loop, playOnAwake;
            public float startLifetime, startSpeed, startSize, startRotation;
            public int maxParticles;
            public ParticleSystemSimulationSpace simulationSpace;
        }
        public sealed class EmissionModule
        {
            public bool enabled;
            public float rateOverTime;
            public void SetBursts(ParticleSystem.Burst[] bursts) { }
        }
        public sealed class ShapeModule { public bool enabled; }
        public sealed class Burst { public Burst(float time, int count) { } }
        public MainModule main { get; } = new MainModule();
        public EmissionModule emission { get; } = new EmissionModule();
        public ShapeModule shape { get; } = new ShapeModule();
        public int particleCount { get; set; }
        public float time { get; set; }
        public uint randomSeed { get; set; }
        public bool isPlaying { get; set; }
        public void Simulate(float time, bool restart, bool fixedTimeStep) { }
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
        public static float Clamp01(float value) { return value < 0f ? 0f : value > 1f ? 1f : value; }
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
        public static bool isBatchMode { get; set; } = false;
    }

    public enum GraphicsDeviceType
    {
        Null = 0,
        Direct3D11 = 2
    }

    public static class SystemInfo
    {
        public static GraphicsDeviceType graphicsDeviceType { get; set; } = GraphicsDeviceType.Null;
        public static string operatingSystem { get { return "Windows"; } }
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
        public Texture2D background;
    }

    public class GUIStyle
    {
        public int fontSize;
        public FontStyle fontStyle;
        public TextAnchor alignment;
        public bool wordWrap;
        public TextClipping clipping;
        public GUIStyleState normal { get; } = new GUIStyleState();
        public GUIStyleState hover { get; } = new GUIStyleState();
        public GUIStyleState active { get; } = new GUIStyleState();
        public GUIStyleState focused { get; } = new GUIStyleState();
        public GUIStyleState onNormal { get; } = new GUIStyleState();
        public GUIStyleState onHover { get; } = new GUIStyleState();
        public GUIStyleState onActive { get; } = new GUIStyleState();
        public GUIStyleState onFocused { get; } = new GUIStyleState();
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
        public static void DragWindow(Rect position) { }
    }

    public enum EventType { Repaint, Layout, MouseDown, MouseMove, MouseDrag, MouseUp, KeyDown, Ignore, Used }

    public sealed class Event
    {
        public static Event current { get; } = new Event();
        public EventType type;
        public KeyCode keyCode;
        public int button;
        public Vector2 mousePosition;
        public Vector2 delta;
        public void Use() { }
    }

    public struct Resolution { public int width; public int height; }
    public struct RectInt
    {
        public int x, y, width, height;
    }
    public struct DisplayInfo
    {
        public RectInt workArea;
        public int width, height;
    }

    public static class Screen
    {
        public static Resolution currentResolution { get; set; } =
            new Resolution { width = 1920, height = 1080 };
        public static void GetDisplayLayout(List<DisplayInfo> displayLayout)
        {
            if (displayLayout == null) return;
            displayLayout.Add(new DisplayInfo
            {
                workArea = new RectInt { x = 0, y = 0, width = currentResolution.width, height = currentResolution.height },
                width = currentResolution.width,
                height = currentResolution.height
            });
        }
    }
    public static class Resources
    {
        public static T[] FindObjectsOfTypeAll<T>() where T : Object { return new T[0]; }
    }

    public static class GUILayout
    {
        public static void FlexibleSpace() { }
        public static bool Button(GUIContent content, GUIStyle style, params GUILayoutOption[] options) { return false; }
        public static GUILayoutOption Width(float width) { return new GUILayoutOption(); }
    }
}

namespace UnityEngine.Rendering
{
    public enum TextureDimension
    {
        Unknown = -1, None = 0, Any = 1, Tex2D = 2, Tex3D = 3,
        Cube = 4, Tex2DArray = 5, CubeArray = 6
    }
}

namespace UnityEngine.Profiling
{
    public static class Profiler
    {
        public static long GetTotalAllocatedMemoryLong() { return 0L; }
        public static long GetAllocatedMemoryForGraphicsDriver() { return 0L; }
    }
}

namespace UnityEngine.SceneManagement
{
    public struct Scene
    {
        public bool IsValid() { return true; }
    }
}
