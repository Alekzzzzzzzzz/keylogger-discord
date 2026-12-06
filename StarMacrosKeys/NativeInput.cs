using System;
using System.Runtime.InteropServices;
using System.Text;

namespace XyronEPulseNative
{
    internal static class NativeInput
    {
        public const int WH_KEYBOARD_LL = 13;
        public const int WH_MOUSE_LL = 14;

        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int WM_SYSKEYUP = 0x0105;

        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONUP = 0x0202;
        private const int WM_RBUTTONDOWN = 0x0204;
        private const int WM_RBUTTONUP = 0x0205;
        private const int WM_MBUTTONDOWN = 0x0207;
        private const int WM_MBUTTONUP = 0x0208;
        private const int WM_MOUSEWHEEL = 0x020A;
        private const int WM_XBUTTONDOWN = 0x020B;
        private const int WM_XBUTTONUP = 0x020C;

        private const int INPUT_MOUSE = 0;
        private const int INPUT_KEYBOARD = 1;
        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        private const uint MOUSEEVENTF_LEFTUP = 0x0004;
        private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
        private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
        private const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
        private const uint MOUSEEVENTF_MIDDLEUP = 0x0040;
        private const uint MOUSEEVENTF_XDOWN = 0x0080;
        private const uint MOUSEEVENTF_XUP = 0x0100;
        private const uint MOUSEEVENTF_WHEEL = 0x0800;
        private const uint MAPVK_VK_TO_VSC = 0;
        private const uint LLKHF_INJECTED = 0x00000010;

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct INPUTUNION
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public int type;
            public INPUTUNION U;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSLLHOOKSTRUCT
        {
            public POINT pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        public delegate IntPtr KeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
        public delegate IntPtr MouseProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, KeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, MouseProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint uCode, uint uMapType);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, ref INPUT pInputs, int cbSize);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern short GetKeyState(int nVirtKey);

        private static KeyboardProc _keyboardProc;
        private static MouseProc _mouseProc;
        private static IntPtr _keyboardHook = IntPtr.Zero;
        private static IntPtr _mouseHook = IntPtr.Zero;

        public static void Install(KeyboardProc keyboardCallback, MouseProc mouseCallback)
        {
            _keyboardProc = keyboardCallback;
            _mouseProc = mouseCallback;
            IntPtr module = GetModuleHandle(null);
            _keyboardHook = SetWindowsHookEx(WH_KEYBOARD_LL, _keyboardProc, module, 0);
            _mouseHook = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, module, 0);
        }

        public static bool KeyboardInstalled
        {
            get { return _keyboardHook != IntPtr.Zero; }
        }

        public static bool MouseInstalled
        {
            get { return _mouseHook != IntPtr.Zero; }
        }

        private static IntPtr _mainWindow = IntPtr.Zero;

        public static void SetMainWindow(IntPtr handle)
        {
            _mainWindow = handle;
        }

        public static IntPtr CurrentProcessWindow()
        {
            return _mainWindow;
        }

        public static IntPtr ForegroundWindow()
        {
            return GetForegroundWindow();
        }

        public static void Uninstall()
        {
            if (_keyboardHook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_keyboardHook);
                _keyboardHook = IntPtr.Zero;
            }
            if (_mouseHook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_mouseHook);
                _mouseHook = IntPtr.Zero;
            }
        }

        public static IntPtr Next(int nCode, IntPtr wParam, IntPtr lParam)
        {
            return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
        }

        public static int GetVk(IntPtr lParam)
        {
            KBDLLHOOKSTRUCT kb = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
            return (int)kb.vkCode;
        }

        public static bool IsInjected(IntPtr lParam)
        {
            KBDLLHOOKSTRUCT kb = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
            return (kb.flags & LLKHF_INJECTED) != 0;
        }

        public static bool IsRepeat(IntPtr lParam)
        {
            KBDLLHOOKSTRUCT kb = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
            return (kb.flags & 0x40000000) != 0;
        }

        public static bool IsKeyDownMessage(IntPtr wParam)
        {
            int msg = wParam.ToInt32();
            return msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN;
        }

        public static bool IsKeyUpMessage(IntPtr wParam)
        {
            int msg = wParam.ToInt32();
            return msg == WM_KEYUP || msg == WM_SYSKEYUP;
        }

        public static string GetMouseButton(IntPtr wParam, IntPtr lParam, out bool down)
        {
            down = false;
            int msg = wParam.ToInt32();
            MSLLHOOKSTRUCT ms = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));
            switch (msg)
            {
                case WM_LBUTTONDOWN: down = true; return "LButton";
                case WM_LBUTTONUP: return "LButton";
                case WM_RBUTTONDOWN: down = true; return "RButton";
                case WM_RBUTTONUP: return "RButton";
                case WM_MBUTTONDOWN: down = true; return "MButton";
                case WM_MBUTTONUP: return "MButton";
                case WM_XBUTTONDOWN:
                case WM_XBUTTONUP:
                    down = msg == WM_XBUTTONDOWN;
                    uint which = (ms.mouseData >> 16) & 0xFFFF;
                    return which == 1 ? "XButton1" : "XButton2";
                case WM_MOUSEWHEEL:
                    down = true;
                    int delta = (short)((ms.mouseData >> 16) & 0xFFFF);
                    return delta > 0 ? "WheelUp" : "WheelDown";
            }
            return "";
        }

        public static bool IsMouseInjected(IntPtr lParam)
        {
            MSLLHOOKSTRUCT ms = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));
            return (ms.flags & LLKHF_INJECTED) != 0;
        }

        public static int VkFromName(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0;
            string n = name.Trim().ToLowerInvariant();
            switch (n)
            {
                case "space": return 0x20;
                case "enter": return 0x0D;
                case "shift":
                case "lshift": return 0xA0;
                case "rshift": return 0xA1;
                case "ctrl":
                case "control":
                case "lcontrol": return 0xA2;
                case "rcontrol": return 0xA3;
                case "alt":
                case "lalt": return 0xA4;
                case "ralt": return 0xA5;
                case "tab": return 0x09;
                case "esc":
                case "escape": return 0x1B;
                case "backspace": return 0x08;
                case "capslock": return 0x14;
            }
            if (n.Length == 5 && n[0] == 'f' && n[1] >= '1' && n[1] <= '9')
            {
                int num = 0;
                if (int.TryParse(n.Substring(1), out num) && num >= 1 && num <= 24)
                    return 0x6F + num;
            }
            if (n.Length == 1)
            {
                char c = char.ToUpperInvariant(n[0]);
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')) return (int)c;
                if (c == '.') return 0xBE;
                if (c == ',') return 0xBC;
                if (c == '-') return 0xBD;
                if (c == '/') return 0xBF;
                if (c == ';') return 0xBA;
                if (c == '\'') return 0xDE;
                if (c == '[') return 0xDB;
                if (c == ']') return 0xDD;
                if (c == '\\') return 0xDC;
                if (c == '`') return 0xC0;
                if (c == '=') return 0xBB;
            }
            return 0;
        }

        public static string NameFromVk(int vk)
        {
            if (vk >= (int)'A' && vk <= (int)'Z') return ((char)vk).ToString().ToLowerInvariant();
            if (vk >= (int)'0' && vk <= (int)'9') return ((char)vk).ToString();
            switch (vk)
            {
                case 0x20: return "space";
                case 0x0D: return "enter";
                case 0xA0:
                case 0xA1: return "shift";
                case 0xA2:
                case 0xA3: return "ctrl";
                case 0xA4:
                case 0xA5: return "alt";
                case 0x09: return "tab";
                case 0x1B: return "esc";
                case 0x08: return "backspace";
                case 0x14: return "capslock";
                case 0xBE: return ".";
                case 0xBC: return ",";
                case 0xBD: return "-";
                case 0xBF: return "/";
                case 0xBA: return ";";
                case 0xDE: return "'";
                case 0xDB: return "[";
                case 0xDD: return "]";
                case 0xDC: return "\\";
                case 0xC0: return "`";
                case 0xBB: return "=";
            }
            if (vk >= 0x70 && vk <= 0x87) return "f" + (vk - 0x70 + 1);
            return "vk" + vk;
        }

        public static string NormalizeToken(string token)
        {
            if (string.IsNullOrEmpty(token)) return "";
            string t = token.Trim().ToLowerInvariant();
            switch (t)
            {
                case "middle":
                case "mid":
                case "mbutton":
                case "button3":
                case "rueda":
                case "wheel button": return "MButton";
                case "left":
                case "lbutton":
                case "button1": return "LButton";
                case "right":
                case "rbutton":
                case "button2": return "RButton";
                case "x1":
                case "button4":
                case "xbutton1": return "XButton1";
                case "x2":
                case "button5":
                case "xbutton2": return "XButton2";
                case "wheelup":
                case "scrollup": return "WheelUp";
                case "wheeldown":
                case "scrolldown": return "WheelDown";
                case "control": return "ctrl";
                case "escape": return "esc";
                case "lshift":
                case "rshift": return "shift";
                case "lcontrol":
                case "rcontrol": return "ctrl";
                case "lalt":
                case "ralt": return "alt";
            }
            int vk = VkFromName(t);
            return vk > 0 ? NameFromVk(vk) : t;
        }

        public static bool IsMouseToken(string token)
        {
            string n = NormalizeToken(token).ToLowerInvariant();
            return n == "lbutton" || n == "rbutton" || n == "mbutton" ||
                   n == "xbutton1" || n == "xbutton2" || n == "wheelup" || n == "wheeldown";
        }

        public static void SendToken(string token, bool down)
        {
            string n = NormalizeToken(token);
            if (IsMouseToken(n))
                SendMouse(n, down);
            else
                SendKey(VkFromName(n), down);
        }

        public static void SendKey(int vk, bool down)
        {
            if (vk <= 0) return;
            INPUT inp = new INPUT();
            inp.type = INPUT_KEYBOARD;
            inp.U.ki.wVk = (ushort)vk;
            inp.U.ki.wScan = (ushort)MapVirtualKey((uint)vk, MAPVK_VK_TO_VSC);
            inp.U.ki.dwFlags = down ? 0 : KEYEVENTF_KEYUP;
            SendInput(1, ref inp, Marshal.SizeOf(typeof(INPUT)));
        }

        private static void SendMouse(string token, bool down)
        {
            uint flags;
            uint data = 0;
            switch (NormalizeToken(token).ToLowerInvariant())
            {
                case "lbutton": flags = down ? MOUSEEVENTF_LEFTDOWN : MOUSEEVENTF_LEFTUP; break;
                case "rbutton": flags = down ? MOUSEEVENTF_RIGHTDOWN : MOUSEEVENTF_RIGHTUP; break;
                case "xbutton1": flags = down ? MOUSEEVENTF_XDOWN : MOUSEEVENTF_XUP; data = 0x00010000; break;
                case "xbutton2": flags = down ? MOUSEEVENTF_XDOWN : MOUSEEVENTF_XUP; data = 0x00020000; break;
                case "wheelup":
                case "wheeldown":
                    if (!down) return;
                    flags = MOUSEEVENTF_WHEEL;
                    data = token.ToLowerInvariant().EndsWith("up") ? 120u : unchecked((uint)-120);
                    break;
                default: flags = down ? MOUSEEVENTF_MIDDLEDOWN : MOUSEEVENTF_MIDDLEUP; break;
            }
            INPUT inp = new INPUT();
            inp.type = INPUT_MOUSE;
            inp.U.mi.dwFlags = flags;
            inp.U.mi.mouseData = data;
            SendInput(1, ref inp, Marshal.SizeOf(typeof(INPUT)));
        }

        public static bool IsKeyDown(int vk)
        {
            return (GetKeyState(vk) & 0x8000) != 0;
        }

        public static string ForegroundTitle()
        {
            IntPtr h = GetForegroundWindow();
            StringBuilder sb = new StringBuilder(512);
            GetWindowText(h, sb, sb.Capacity);
            return sb.ToString();
        }

        public static string ForegroundProcess()
        {
            IntPtr h = GetForegroundWindow();
            uint pid;
            GetWindowThreadProcessId(h, out pid);
            try
            {
                return System.Diagnostics.Process.GetProcessById((int)pid).ProcessName;
            }
            catch
            {
                return "";
            }
        }
    }
}
