using System;
#if UNITY_EDITOR_WIN
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
#endif

namespace Yedan.EagleTexturePicker
{
    /// <summary>
    /// Unity 2023.1 added an OS-drawn caption above the existing Unity tab
    /// strip for floating Windows EditorWindows (the title was shown twice).
    /// Unity 2022.3 used a single integrated tab/title row. Remove only the
    /// redundant native caption from this plugin's own top-level window on
    /// Windows 2023.1+, keeping WS_THICKFRAME and Unity's own tab strip.
    /// No-op for docked windows and other platforms.
    /// </summary>
    internal static class PickerNativeWindowChrome
    {
        internal const long WsCaption = 0x00C00000L;
        internal const long WsThickFrame = 0x00040000L;

        internal static long FramelessWindowStyle(long style)
        {
            return style & ~WsCaption;
        }

        internal static bool IsFramelessStyle(long style)
        {
            return (style & WsCaption) == 0L;
        }

#if UNITY_EDITOR_WIN
        private const uint SwpFrameChanged = 0x0020;
        private const uint SwpNoSize = 0x0001;
        private const uint SwpNoMove = 0x0002;
        private const uint SwpNoZOrder = 0x0004;
        private const uint SwpNoActivate = 0x0010;

        private delegate bool EnumWindowsCallback(IntPtr hwnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int maxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hwnd, StringBuilder text, int maxCount);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(
            IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

        internal static IntPtr FindWorkbenchWindow(string title, ref IntPtr cached)
        {
            if (string.IsNullOrEmpty(title))
                return IntPtr.Zero;
            uint currentProcessId = (uint)Process.GetCurrentProcess().Id;
            if (cached != IntPtr.Zero && IsWindow(cached) && MatchesWorkbench(cached, title, currentProcessId))
                return cached;
            cached = IntPtr.Zero;
            IntPtr found = IntPtr.Zero;
            EnumWindows((hwnd, ignored) =>
            {
                if (MatchesWorkbench(hwnd, title, currentProcessId))
                {
                    found = hwnd;
                    return false;
                }
                return true;
            }, IntPtr.Zero);
            cached = found;
            return found;
        }

        private static bool MatchesWorkbench(IntPtr hwnd, string title, uint currentProcessId)
        {
            if (!IsWindowVisible(hwnd))
                return false;
            uint processId;
            GetWindowThreadProcessId(hwnd, out processId);
            if (processId != currentProcessId)
                return false;
            var className = new StringBuilder(64);
            if (GetClassName(hwnd, className, className.Capacity) <= 0 ||
                !string.Equals(className.ToString(), "UnityContainerWndClass", StringComparison.Ordinal))
                return false;
            var windowText = new StringBuilder(256);
            if (GetWindowText(hwnd, windowText, windowText.Capacity) <= 0)
                return false;
            return windowText.ToString().StartsWith(title, StringComparison.Ordinal);
        }

        internal static bool StripNativeCaption(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd))
                return false;
            long style = GetWindowLongPtr(hwnd, -16).ToInt64();
            if (IsFramelessStyle(style))
                return true;
            long frameless = FramelessWindowStyle(style);
            SetWindowLongPtr(hwnd, -16, new IntPtr(frameless));
            // SetWindowLongPtr can return zero even on success; verify the
            // actual style and ask DWM to recalculate the non-client frame.
            SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
                SwpFrameChanged | SwpNoSize | SwpNoMove | SwpNoZOrder | SwpNoActivate);
            long actual = GetWindowLongPtr(hwnd, -16).ToInt64();
            return IsFramelessStyle(actual);
        }
#endif
    }
}
