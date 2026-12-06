using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace XyronAI
{
    internal static class Native
    {
        private const int WM_SETREDRAW = 0x000B;
        private const int SB_VERT = 1;

        [StructLayout(LayoutKind.Sequential)]
        private struct SCROLLINFO
        {
            public uint cbSize;
            public uint fMask;
            public int nMin;
            public int nMax;
            public uint nPage;
            public int nPos;
            public int nTrackPos;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool GetScrollInfo(IntPtr hwnd, int bar, ref SCROLLINFO si);

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string subAppName, string subIdList);

        [DllImport("uxtheme.dll", EntryPoint = "#135")]
        private static extern int SetPreferredAppMode(int appMode);

        [DllImport("uxtheme.dll", EntryPoint = "#133")]
        private static extern bool AllowDarkModeForWindow(IntPtr hWnd, bool allow);

        private delegate bool EnumChildProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumChildWindows(IntPtr parent, EnumChildProc callback, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder name, int maxCount);

        public static void SuspendRedraw(Control c)
        {
            if (c != null && c.IsHandleCreated) SendMessage(c.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
        }

        public static void ResumeRedraw(Control c)
        {
            if (c == null || !c.IsHandleCreated) return;
            SendMessage(c.Handle, WM_SETREDRAW, new IntPtr(1), IntPtr.Zero);
            c.Invalidate();
        }

        public static bool IsAtBottom(RichTextBox rtb)
        {
            if (rtb == null || !rtb.IsHandleCreated) return true;
            SCROLLINFO si = new SCROLLINFO();
            si.cbSize = (uint)Marshal.SizeOf(typeof(SCROLLINFO));
            si.fMask = 0x17;
            if (!GetScrollInfo(rtb.Handle, SB_VERT, ref si)) return true;
            int bottom = si.nMax - (int)si.nPage + 1;
            return si.nPos >= bottom - 8;
        }

        public static void ScrollToEnd(RichTextBox rtb)
        {
            if (rtb == null) return;
            rtb.SelectionStart = rtb.TextLength;
            rtb.SelectionLength = 0;
            rtb.ScrollToCaret();
        }

        public static void EnableDarkMode()
        {
            try
            {
                SetPreferredAppMode(2);
            }
            catch
            {
            }
        }

        public static void DarkTitleBar(Form f)
        {
            if (f == null) return;
            try
            {
                try { AllowDarkModeForWindow(f.Handle, true); }
                catch { }
                int on = 1;
                if (DwmSetWindowAttribute(f.Handle, 20, ref on, sizeof(int)) != 0)
                    DwmSetWindowAttribute(f.Handle, 19, ref on, sizeof(int));
            }
            catch
            {
            }
        }

        public static void DarkScrollbars(Control c)
        {
            if (c == null) return;
            try
            {
                SetWindowTheme(c.Handle, "DarkMode_Explorer", null);
                EnumChildWindows(c.Handle, delegate(IntPtr h, IntPtr l)
                {
                    StringBuilder name = new StringBuilder(64);
                    GetClassName(h, name, name.Capacity);
                    if (name.ToString() == "ScrollBar")
                        SetWindowTheme(h, "DarkMode_Explorer", null);
                    return true;
                }, IntPtr.Zero);
            }
            catch
            {
            }
        }

        public static int FirstVisibleChar(RichTextBox rtb)
        {
            if (rtb == null || rtb.TextLength == 0) return 0;
            try
            {
                return rtb.GetCharIndexFromPosition(new Point(4, 4));
            }
            catch
            {
                return 0;
            }
        }

        public static void ScrollToChar(RichTextBox rtb, int index)
        {
            if (rtb == null) return;
            if (index < 0) index = 0;
            if (index > rtb.TextLength) index = rtb.TextLength;
            rtb.SelectionStart = index;
            rtb.SelectionLength = 0;
            rtb.ScrollToCaret();
        }
    }
}
