using System;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    /// <summary>
    /// 给一个 Texture / Texture2D 字段增加 “EAGLE” 按钮。
    /// 点击按钮会在 EAGLE 素材库中搜索并选择纹理。
    /// </summary>
    [AttributeUsage(AttributeTargets.Field, Inherited = true, AllowMultiple = false)]
    public sealed class EagleTextureAttribute : PropertyAttribute
    {
    }
}
