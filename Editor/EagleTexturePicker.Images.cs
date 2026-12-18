using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    /// <summary>
    /// Decode Eagle previews and original images with the FreeImage.dll that
    /// ships inside the Unity Editor. This handles Eagle's WebP thumbnails
    /// (named *_thumbnail.png), BMP, TGA, DDS, PSD, and CMYK JPEG files that
    /// Texture2D.LoadImage cannot read by itself.
    /// </summary>
    internal static class EagleImageDecoder
    {
        private const string FreeImageLibrary = "FreeImage";
        private const int FreeImageFilterBilinear = 2;
        private static bool s_TriedLoad;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibrary(string libraryPath);

        [DllImport(FreeImageLibrary, CallingConvention = CallingConvention.StdCall)]
        private static extern IntPtr FreeImage_OpenMemory(IntPtr data, uint sizeInBytes);

        [DllImport(FreeImageLibrary, CallingConvention = CallingConvention.StdCall)]
        private static extern void FreeImage_CloseMemory(IntPtr memory);

        [DllImport(FreeImageLibrary, CallingConvention = CallingConvention.StdCall)]
        private static extern int FreeImage_GetFileTypeFromMemory(IntPtr memory, int size);

        [DllImport(FreeImageLibrary, CallingConvention = CallingConvention.StdCall)]
        private static extern IntPtr FreeImage_LoadFromMemory(int format, IntPtr memory, int flags);

        [DllImport(FreeImageLibrary, CallingConvention = CallingConvention.StdCall)]
        private static extern IntPtr FreeImage_Rescale(IntPtr dib, int newWidth, int newHeight, int filter);

        [DllImport(FreeImageLibrary, CallingConvention = CallingConvention.StdCall)]
        private static extern IntPtr FreeImage_ConvertTo32Bits(IntPtr dib);

        [DllImport(FreeImageLibrary, CallingConvention = CallingConvention.StdCall)]
        private static extern uint FreeImage_GetWidth(IntPtr dib);

        [DllImport(FreeImageLibrary, CallingConvention = CallingConvention.StdCall)]
        private static extern uint FreeImage_GetHeight(IntPtr dib);

        [DllImport(FreeImageLibrary, CallingConvention = CallingConvention.StdCall)]
        private static extern uint FreeImage_GetPitch(IntPtr dib);

        [DllImport(FreeImageLibrary, CallingConvention = CallingConvention.StdCall)]
        private static extern IntPtr FreeImage_GetBits(IntPtr dib);

        [DllImport(FreeImageLibrary, CallingConvention = CallingConvention.StdCall)]
        private static extern void FreeImage_Unload(IntPtr dib);

        internal static bool TryDecodeTexture(
            byte[] sourceBytes, int maxDimension, out Texture2D texture, out string error)
        {
            texture = null;
            error = null;
            int width;
            int height;
            byte[] pixels;
            if (!TryDecodeRgba(sourceBytes, maxDimension, out width, out height, out pixels, out error))
                return false;

            return TryCreateTexture(width, height, pixels, out texture, out error);
        }

        internal static bool TryCreateTexture(
            int width, int height, byte[] rgbaBottomUp, out Texture2D texture, out string error)
        {
            texture = null;
            error = null;
            if (width <= 0 || height <= 0 || rgbaBottomUp == null ||
                (long)rgbaBottomUp.Length < (long)width * height * 4)
            {
                error = "图像像素数据无效。";
                return false;
            }

            try
            {
                texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                texture.LoadRawTextureData(rgbaBottomUp);
                texture.Apply(false, false);
                return true;
            }
            catch (Exception exception)
            {
                if (texture != null)
                    UnityEngine.Object.DestroyImmediate(texture);
                texture = null;
                error = "创建 Unity 预览纹理失败：" + exception.Message;
                return false;
            }
        }

        internal static bool TryDecodeRgba(
            byte[] sourceBytes, int maxDimension,
            out int width, out int height, out byte[] rgbaBottomUp, out string error)
        {
            width = 0;
            height = 0;
            rgbaBottomUp = null;
            error = null;

            if (sourceBytes == null || sourceBytes.Length < 12)
            {
                error = "图像数据为空或过短。";
                return false;
            }

            EnsureFreeImageLoaded();

            GCHandle handle = default(GCHandle);
            IntPtr memory = IntPtr.Zero;
            IntPtr dib = IntPtr.Zero;
            IntPtr scaled = IntPtr.Zero;
            IntPtr dib32 = IntPtr.Zero;
            try
            {
                handle = GCHandle.Alloc(sourceBytes, GCHandleType.Pinned);
                IntPtr dataPointer = handle.AddrOfPinnedObject();
                memory = FreeImage_OpenMemory(dataPointer, (uint)sourceBytes.Length);
                if (memory == IntPtr.Zero)
                {
                    error = "FreeImage 无法打开图像内存。";
                    return false;
                }

                int format = FreeImage_GetFileTypeFromMemory(memory, 0);
                if (format < 0)
                {
                    error = "FreeImage 无法识别图像格式。";
                    return false;
                }

                dib = FreeImage_LoadFromMemory(format, memory, 0);
                if (dib == IntPtr.Zero)
                {
                    error = "FreeImage 加载图像失败。";
                    return false;
                }

                int sourceWidth = (int)FreeImage_GetWidth(dib);
                int sourceHeight = (int)FreeImage_GetHeight(dib);
                if (sourceWidth <= 0 || sourceHeight <= 0)
                {
                    error = "图像尺寸无效。";
                    return false;
                }
                if ((long)sourceWidth * sourceHeight > 128L * 1024 * 1024)
                {
                    error = "图像尺寸过大（" + sourceWidth + "×" + sourceHeight + "）。";
                    return false;
                }

                if (maxDimension > 0 && (sourceWidth > maxDimension || sourceHeight > maxDimension))
                {
                    double scale = Math.Min(
                        maxDimension / (double)sourceWidth,
                        maxDimension / (double)sourceHeight);
                    int targetWidth = Math.Max(1, (int)Math.Round(sourceWidth * scale));
                    int targetHeight = Math.Max(1, (int)Math.Round(sourceHeight * scale));
                    scaled = FreeImage_Rescale(dib, targetWidth, targetHeight, FreeImageFilterBilinear);
                    if (scaled != IntPtr.Zero)
                    {
                        FreeImage_Unload(dib);
                        dib = scaled;
                        scaled = IntPtr.Zero;
                    }
                }

                dib32 = FreeImage_ConvertTo32Bits(dib);
                if (dib32 == IntPtr.Zero)
                {
                    error = "FreeImage 无法将图像转换为 32 位 RGBA。";
                    return false;
                }

                int w = (int)FreeImage_GetWidth(dib32);
                int h = (int)FreeImage_GetHeight(dib32);
                int pitch = (int)FreeImage_GetPitch(dib32);
                IntPtr bits = FreeImage_GetBits(dib32);
                if (w <= 0 || h <= 0 || bits == IntPtr.Zero || pitch < w * 4)
                {
                    error = "FreeImage 返回了无效的像素缓冲区。";
                    return false;
                }

                var raw = new byte[checked(pitch * h)];
                Marshal.Copy(bits, raw, 0, raw.Length);

                // Format 3.18 returns RGBA scanlines that are already bottom-up,
                // matching Unity. When there is no row padding, reuse the copied
                // buffer instead of allocating and copying the same pixels twice.
                if (pitch == w * 4)
                {
                    width = w;
                    height = h;
                    rgbaBottomUp = raw;
                    return true;
                }

                // Padded rows: only keep the visible width.
                var pixels = new byte[checked(w * h * 4)];
                int rowBytes = w * 4;
                for (int y = 0; y < h; y++)
                    Buffer.BlockCopy(raw, y * pitch, pixels, y * rowBytes, rowBytes);

                width = w;
                height = h;
                rgbaBottomUp = pixels;
                return true;
            }
            catch (DllNotFoundException exception)
            {
                error = "找不到 Unity 自带的 FreeImage.dll：" + exception.Message;
                return false;
            }
            catch (EntryPointNotFoundException exception)
            {
                error = "当前 Unity 的 FreeImage.dll 缺少所需导出函数：" + exception.Message;
                return false;
            }
            catch (BadImageFormatException exception)
            {
                error = "FreeImage.dll 与当前 Editor 架构不兼容：" + exception.Message;
                return false;
            }
            catch (Exception exception)
            {
                error = "图像解码失败：" + exception.Message;
                return false;
            }
            finally
            {
                if (dib32 != IntPtr.Zero)
                    FreeImage_Unload(dib32);
                if (scaled != IntPtr.Zero)
                    FreeImage_Unload(scaled);
                if (dib != IntPtr.Zero)
                    FreeImage_Unload(dib);
                if (memory != IntPtr.Zero)
                    FreeImage_CloseMemory(memory);
                if (handle.IsAllocated)
                    handle.Free();
            }
        }

        internal static void EnsureFreeImageLoaded()
        {
            if (s_TriedLoad)
                return;
            s_TriedLoad = true;

            try
            {
                string contents = EditorApplication.applicationContentsPath;
                string[] candidates =
                {
                    Path.GetFullPath(Path.Combine(contents, "..", "FreeImage.dll")),
                    Path.Combine(contents, "FreeImage.dll")
                };
                for (int i = 0; i < candidates.Length; i++)
                {
                    if (File.Exists(candidates[i]))
                    {
                        LoadLibrary(candidates[i]);
                        break;
                    }
                }
            }
            catch (Exception)
            {
                // The P/Invoke below can still resolve an already loaded FreeImage.
            }
        }
    }
}
