using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    internal sealed class DecodedImage
    {
        public int width;
        public int height;
        public byte[] rgbaBottomUp;

        public long EstimatedPixelBytes
        {
            get { return rgbaBottomUp == null ? 0L : rgbaBottomUp.LongLength; }
        }
    }

    internal interface IImageDecoder
    {
        bool TryDecode(byte[] sourceBytes, int maxDimension, out DecodedImage image, out string error);
    }

    /// <summary>
    /// Decodes EAGLE previews/originals with the FreeImage library shipped by
    /// the Windows Unity Editor. This is the isolated adapter for that platform
    /// dependency; no other service contains P/Invoke declarations.
    /// </summary>
    internal sealed class FreeImageDecoder : IImageDecoder
    {
        private const string FreeImageLibrary = "FreeImage";
        private const int FreeImageFilterBilinear = 2;
        private const long MaximumDecodedPixels = 32L * 1024 * 1024;
        private static readonly object s_LoadLock = new object();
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
        private static extern IntPtr FreeImage_Rescale(
            IntPtr dib, int newWidth, int newHeight, int filter);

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

        public static void EnsureLoaded()
        {
            if (s_TriedLoad)
                return;
            lock (s_LoadLock)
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
                    // P/Invoke can still resolve an already loaded FreeImage.
                }
            }
        }

        public static void ResetForTests()
        {
            lock (s_LoadLock)
                s_TriedLoad = false;
        }

        public bool TryDecode(
            byte[] sourceBytes, int maxDimension,
            out DecodedImage image, out string error)
        {
            image = null;
            error = null;
            if (sourceBytes == null || sourceBytes.Length < 12)
            {
                error = "图像数据为空或过短。";
                return false;
            }

            EnsureLoaded();
            GCHandle handle = default(GCHandle);
            IntPtr memory = IntPtr.Zero;
            IntPtr dib = IntPtr.Zero;
            IntPtr dib32 = IntPtr.Zero;
            try
            {
                handle = GCHandle.Alloc(sourceBytes, GCHandleType.Pinned);
                memory = FreeImage_OpenMemory(handle.AddrOfPinnedObject(), (uint)sourceBytes.Length);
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

                int sourceWidth = checked((int)FreeImage_GetWidth(dib));
                int sourceHeight = checked((int)FreeImage_GetHeight(dib));
                if (sourceWidth <= 0 || sourceHeight <= 0)
                {
                    error = "图像尺寸无效。";
                    return false;
                }
                long sourcePixels = (long)sourceWidth * sourceHeight;
                // Fit previews may read a larger source only to rescale it to a
                // bounded output. Full-resolution (maxDimension == 0) requests
                // must already obey the preview budget before decoding.
                long sourcePixelLimit = maxDimension > 0
                    ? 128L * 1024 * 1024 : MaximumDecodedPixels;
                if (sourcePixels > sourcePixelLimit)
                {
                    error = "图像尺寸过大（" + sourceWidth + "×" + sourceHeight +
                            "），超过预览解码保护上限。";
                    return false;
                }

                if (maxDimension > 0 && (sourceWidth > maxDimension || sourceHeight > maxDimension))
                {
                    double scale = Math.Min(
                        maxDimension / (double)sourceWidth,
                        maxDimension / (double)sourceHeight);
                    int targetWidth = Math.Max(1, (int)Math.Round(sourceWidth * scale));
                    int targetHeight = Math.Max(1, (int)Math.Round(sourceHeight * scale));
                    IntPtr scaled = FreeImage_Rescale(dib, targetWidth, targetHeight, FreeImageFilterBilinear);
                    if (scaled != IntPtr.Zero)
                    {
                        FreeImage_Unload(dib);
                        dib = scaled;
                    }
                }

                dib32 = FreeImage_ConvertTo32Bits(dib);
                if (dib32 == IntPtr.Zero)
                {
                    error = "FreeImage 无法将图像转换为 32 位 RGBA。";
                    return false;
                }
                int width = checked((int)FreeImage_GetWidth(dib32));
                int height = checked((int)FreeImage_GetHeight(dib32));
                int pitch = checked((int)FreeImage_GetPitch(dib32));
                IntPtr bits = FreeImage_GetBits(dib32);
                if (width <= 0 || height <= 0 || bits == IntPtr.Zero || pitch < width * 4)
                {
                    error = "FreeImage 返回了无效的像素缓冲区。";
                    return false;
                }

                var raw = new byte[checked(pitch * height)];
                Marshal.Copy(bits, raw, 0, raw.Length);
                byte[] rgba;
                if (pitch == width * 4)
                {
                    rgba = raw;
                }
                else
                {
                    rgba = new byte[checked(width * height * 4)];
                    int rowBytes = width * 4;
                    for (int y = 0; y < height; y++)
                        Buffer.BlockCopy(raw, y * pitch, rgba, y * rowBytes, rowBytes);
                }
                image = new DecodedImage { width = width, height = height, rgbaBottomUp = rgba };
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
                if (dib != IntPtr.Zero)
                    FreeImage_Unload(dib);
                if (memory != IntPtr.Zero)
                    FreeImage_CloseMemory(memory);
                if (handle.IsAllocated)
                    handle.Free();
            }
        }
    }

    internal static class UnityTextureFactory
    {
        public static Texture2D Create(
            int width, int height, byte[] rgbaBottomUp, string name, out string error)
        {
            error = null;
            if (width <= 0 || height <= 0 || rgbaBottomUp == null ||
                rgbaBottomUp.LongLength < (long)width * height * 4)
            {
                error = "图像像素数据无效。";
                return null;
            }
            Texture2D texture = null;
            try
            {
                texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                texture.LoadRawTextureData(rgbaBottomUp);
                texture.Apply(false, true);
                texture.name = name ?? "EaglePreview";
                texture.hideFlags = HideFlags.HideAndDontSave;
                return texture;
            }
            catch (Exception exception)
            {
                if (texture != null)
                    UnityEngine.Object.DestroyImmediate(texture);
                error = "创建 Unity 预览纹理失败：" + exception.Message;
                return null;
            }
        }

        public static void Destroy(ref Texture2D texture)
        {
            if (texture != null)
                UnityEngine.Object.DestroyImmediate(texture);
            texture = null;
        }
    }
}
