using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace XyronEPulseNative
{
    internal static class Ini
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetPrivateProfileString(string lpAppName, string lpKeyName, string lpDefault, StringBuilder lpReturnedString, uint nSize, string lpFileName);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool WritePrivateProfileString(string lpAppName, string lpKeyName, string lpString, string lpFileName);

        public static readonly string Path = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "XyronMacro", "StarMacrosNovaKeyCloud.ini");

        static Ini()
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
        }

        public static string Read(string key, string fallback)
        {
            StringBuilder sb = new StringBuilder(1024);
            GetPrivateProfileString("Macro", key, fallback, sb, (uint)sb.Capacity, Path);
            return sb.ToString();
        }

        public static void Write(string key, string value)
        {
            WritePrivateProfileString("Macro", key, value, Path);
        }

        public static int ReadInt(string key, int fallback)
        {
            int v;
            return int.TryParse(Read(key, fallback.ToString()), out v) ? v : fallback;
        }

        public static bool ReadBool(string key, bool fallback)
        {
            string v = Read(key, fallback ? "1" : "0");
            return v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase);
        }
    }
}


