using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yedan.EagleTexturePicker
{
    /// <summary>
    /// Screen-scale backdrop behind straight-alpha RGBA pixels. The checker
    /// never lives in image pixels and never changes source/decoded alpha.
    /// </summary>
    internal sealed class DisplayBackdrop : IDisposable
    {
        public const float CheckerCellLogical = 6f;
        private static readonly byte[] CheckerDark = { 0x35, 0x37, 0x3A, 0xFF };
        private static readonly byte[] CheckerLight = { 0x44, 0x46, 0x4A, 0xFF };
        private readonly VisualElement _target;
        private Texture2D _texture;
        private int _width, _height, _cell;
        private PreviewBackground _mode = (PreviewBackground)(-1);
        private bool _disposed;

        public DisplayBackdrop(VisualElement target)
        {
            _target = target ?? throw new ArgumentNullException(nameof(target));
            _target.style.backgroundImage = new StyleBackground((Texture2D)null);
        }

        public int TextureWidth { get { return _width; } }
        public int TextureHeight { get { return _height; } }
        public int CellPixels { get { return _cell; } }
        public PreviewBackground Mode { get { return _mode; } }
        public Texture2D Texture { get { return _texture; } }

        public bool Update(float logicalWidth, float logicalHeight, float pixelsPerPoint, PreviewBackground mode)
        {
            if (_disposed || float.IsNaN(logicalWidth) || float.IsNaN(logicalHeight) ||
                logicalWidth <= 0f || logicalHeight <= 0f)
                return false;
            float pp = Mathf.Max(1f, pixelsPerPoint);
            int width = Mathf.Max(1, Mathf.CeilToInt(logicalWidth * pp));
            int height = Mathf.Max(1, Mathf.CeilToInt(logicalHeight * pp));
            int cell = Mathf.Max(1, Mathf.RoundToInt(CheckerCellLogical * pp));
            if (width == _width && height == _height && cell == _cell && mode == _mode)
                return false;
            byte[] rgba = mode == PreviewBackground.Checker
                ? BuildCheckerRgba(width, height, cell)
                : BuildSolidRgba(width, height, mode);
            string error;
            Texture2D next = UnityTextureFactory.Create(
                width, height, rgba, "EagleDisplayBackdrop_" + mode, out error);
            if (next == null)
                return false;
            if (_texture != null)
                UnityEngine.Object.DestroyImmediate(_texture);
            _texture = next;
            _width = width;
            _height = height;
            _cell = cell;
            _mode = mode;
            _target.style.backgroundImage = new StyleBackground(_texture);
            return true;
        }

        public static byte[] BuildCheckerRgba(int width, int height, int cellPixels)
        {
            if (width <= 0 || height <= 0 || cellPixels <= 0)
                throw new ArgumentException("棋盘格尺寸与单元必须为正。");
            byte[] data = new byte[width * height * 4];
            int offset = 0;
            for (int y = 0; y < height; y++)
            {
                int row = y / cellPixels;
                for (int x = 0; x < width; x++, offset += 4)
                {
                    byte[] color = (((x / cellPixels) + row) & 1) == 0 ? CheckerDark : CheckerLight;
                    data[offset] = color[0];
                    data[offset + 1] = color[1];
                    data[offset + 2] = color[2];
                    data[offset + 3] = color[3];
                }
            }
            return data;
        }

        public static byte[] BuildSolidRgba(int width, int height, PreviewBackground mode)
        {
            if (width <= 0 || height <= 0)
                throw new ArgumentException("背景尺寸必须为正。");
            byte r, g, b;
            switch (mode)
            {
                // Native Eagle's central PreviewBackground.Dark samples as the
                // same cool charcoal as the center wall (24,25,28), not Unity
                // neutral editor grey #202020.
                case PreviewBackground.Dark: r = 24; g = 25; b = 28; break;
                case PreviewBackground.Mid: r = g = b = 0x80; break;
                case PreviewBackground.Light: r = g = b = 0xD8; break;
                default: r = g = b = 0x35; break;
            }
            byte[] data = new byte[width * height * 4];
            for (int i = 0; i < data.Length; i += 4)
            {
                data[i] = r; data[i + 1] = g; data[i + 2] = b; data[i + 3] = 255;
            }
            return data;
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            if (_texture != null)
                UnityEngine.Object.DestroyImmediate(_texture);
            _texture = null;
        }
    }
}
