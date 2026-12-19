using System;
using System.Linq;
using UnityEngine;
using Yedan.EagleTexturePicker;

public sealed class EaglePlayerBoundaryProbe : MonoBehaviour
{
    [EagleTexture] public Texture2D probeTexture;
}

public static class EaglePlayerBoundaryProbeRunner
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Run()
    {
        try
        {
            var field = typeof(EaglePlayerBoundaryProbe).GetField("probeTexture");
            bool hasAttribute = field != null &&
                field.GetCustomAttributes(typeof(EagleTextureAttribute), false)
                    .OfType<EagleTextureAttribute>().Any();
            string editorType = Type.GetType("UnityEditor.Editor, UnityEditor") == null ? "absent" : "present";
            string[] yedanAssemblies = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetName().Name)
                .Where(name => name.StartsWith("Yedan.", StringComparison.Ordinal))
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();
            bool pass = hasAttribute &&
                        editorType == "absent" &&
                        yedanAssemblies.Length == 1 &&
                        yedanAssemblies[0] == "Yedan.EagleTexturePicker.Annotations";
            Debug.Log(
                "EAGLE_PLAYER_BOUNDARY " + (pass ? "PASS" : "FAIL") +
                " hasAttribute=" + hasAttribute +
                " editorType=" + editorType +
                " yedanAssemblies=" + string.Join(",", yedanAssemblies) +
                " unityVersion=" + Application.unityVersion +
                " platform=" + Application.platform);
            Application.Quit(pass ? 0 : 2);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            Application.Quit(3);
        }
    }
}
