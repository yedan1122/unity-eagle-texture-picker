using System;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    /// <summary>
    /// Marks a Texture or Texture2D field so the Unity Inspector can open the
    /// EAGLE texture picker beside it. Keep this attribute in a runtime assembly
    /// so ordinary MonoBehaviour / ScriptableObject components can compile it.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field, Inherited = true, AllowMultiple = false)]
    public sealed class EagleTextureAttribute : PropertyAttribute
    {
    }
}
