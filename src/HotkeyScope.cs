using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using PDFXEdit;

namespace PreciseSelect
{
    /// <summary>
    /// 快捷键只在编辑器处于前台且焦点不在输入区时生效；录入期间只接受本插件设置窗口内的按键。
    /// </summary>
    internal static class HotkeyScope
    {
        private const uint MenuModeFlags = 0x1C;

        internal static bool CanTrigger(IPXV_Inst instance)
        {
            if (instance == null)
                return false;
            try
            {
                var ui = instance.GetExtension("UIX") as IUIX_Inst;
                if (ui == null || ui.IsModalDisplayed() || ui.IsAppModalDisplayed() || ui.IsPopupDisplayed())
                    return false;

                GuiThreadInfo nativeFocus;
                uint nativeThread;
                if (!TryGetFocus(out nativeFocus, out nativeThread) || nativeFocus.Caret != IntPtr.Zero)
                    return false;
                if (!IsOwnProcessWindow(nativeFocus.Focus) || IsNativeTextInput(nativeFocus.Focus))
                    return false;

                var document = instance.ActiveDoc;
                var view = instance.ActivePagesView;
                if (document == null || view == null || view.Doc == null || document.ActiveTextEditor != null)
                    return false;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        internal static bool CanCapture(Form owner)
        {
            try
            {
                if (owner == null || owner.IsDisposed || !owner.IsHandleCreated || !owner.Visible ||
                    !owner.Enabled || !owner.ContainsFocus)
                    return false;
                GuiThreadInfo nativeFocus;
                uint nativeThread;
                if (!TryGetFocus(out nativeFocus, out nativeThread))
                    return false;
                IntPtr window = owner.Handle;
                return nativeFocus.Focus == window || IsChild(window, nativeFocus.Focus);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool IsOwnProcessWindow(IntPtr window)
        {
            if (window == IntPtr.Zero)
                return false;
            uint process;
            GetWindowThreadProcessId(window, out process);
            return process == GetCurrentProcessId();
        }

        private static bool TryGetFocus(out GuiThreadInfo focus, out uint thread)
        {
            focus = new GuiThreadInfo();
            focus.Size = (uint)Marshal.SizeOf(typeof(GuiThreadInfo));
            thread = 0;
            IntPtr foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero)
                return false;
            uint process;
            thread = GetWindowThreadProcessId(foreground, out process);
            return thread != 0 && GetGUIThreadInfo(thread, ref focus) &&
                focus.Focus != IntPtr.Zero && (focus.Flags & MenuModeFlags) == 0;
        }

        private static bool IsNativeTextInput(IntPtr window)
        {
            var name = new StringBuilder(256);
            if (GetClassName(window, name, name.Capacity) == 0)
                return true;
            string className = name.ToString();
            return className.Equals("Edit", StringComparison.OrdinalIgnoreCase) ||
                className.StartsWith("RichEdit", StringComparison.OrdinalIgnoreCase) ||
                className.IndexOf(".EDIT.", StringComparison.OrdinalIgnoreCase) >= 0 ||
                className.IndexOf(".RichEdit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                className.Equals("Scintilla", StringComparison.OrdinalIgnoreCase);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct GuiThreadInfo
        {
            internal uint Size;
            internal uint Flags;
            internal IntPtr Active;
            internal IntPtr Focus;
            internal IntPtr Capture;
            internal IntPtr MenuOwner;
            internal IntPtr MoveSize;
            internal IntPtr Caret;
            internal NativeRect CaretRect;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            internal int Left;
            internal int Top;
            internal int Right;
            internal int Bottom;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsChild(IntPtr parent, IntPtr child);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int GetClassName(IntPtr window, StringBuilder name, int length);
    }
}
