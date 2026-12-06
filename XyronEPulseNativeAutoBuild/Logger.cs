using System;
using System.IO;

namespace XyronEPulseNative
{
    internal static class Logger
    {
        public static readonly string Path = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "XyronMacro", "EditPulseNativeAutoBuild.log");

        static Logger()
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
        }

        public static void Write(string text)
        {
            try
            {
                File.AppendAllText(Path,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + text + Environment.NewLine);
            }
            catch
            {
            }
        }
    }
}
