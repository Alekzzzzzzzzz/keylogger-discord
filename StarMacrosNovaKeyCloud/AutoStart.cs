using System;
using System.Diagnostics;
using System.Text;

namespace XyronEPulseNative
{
    internal static class AutoStartManager
    {
        private const string TaskName = "StarMacrosNovaKeyCloud";
        private const string KeepAliveTaskName = "StarMacrosNovaKeyCloudKeepAlive";

        public static bool IsInstalled()
        {
            return Run("/Query /TN \"" + TaskName + "\"", 8000).ExitCode == 0;
        }

        public static string Ensure(string exePath)
        {
            // Refresh the target in case the folder moved.
            return Install(exePath);
        }

        public static string Install(string exePath)
        {
            string error = InstallTask(TaskName,
                "/SC ONLOGON /RL HIGHEST /DELAY 0000:20", exePath, "/tray");
            if (error.Length > 0) return error;

            // Every five minutes, start the app in the tray if it is not
            // already running. The app adopts the existing web service, so the
            // public site survives crashes and window closes.
            string keepError = InstallTask(KeepAliveTaskName,
                "/SC MINUTE /MO 5 /ST 00:00 /RL HIGHEST", exePath, "/ensure");
            if (keepError.Length > 0)
                Logger.Write("AUTO-START keep-alive: " + keepError);

            Logger.Write("AUTO-START task installed: " + exePath);
            return "";
        }

        private static string InstallTask(string name, string schedule, string exePath, string arguments)
        {
            string args = "/Create /TN \"" + name + "\" " + schedule + " /F /TR \"\\\"" +
                          exePath + "\\\" " + arguments + "\"";
            Result result = Run(args, 20000);
            if (result.ExitCode != 0)
                return Clean(result.Error.Length > 0 ? result.Error : result.Output);
            return "";
        }

        public static string Uninstall()
        {
            string error = DeleteTask(TaskName);
            string keepError = DeleteTask(KeepAliveTaskName);
            if (keepError.Length > 0)
                Logger.Write("AUTO-START keep-alive remove: " + keepError);
            return error;
        }

        private static string DeleteTask(string name)
        {
            Result result = Run("/Delete /TN \"" + name + "\" /F", 15000);
            if (result.ExitCode != 0)
            {
                string text = result.Error.Length > 0 ? result.Error : result.Output;
                if (text.IndexOf("cannot find", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    text.IndexOf("no se encuentra", StringComparison.OrdinalIgnoreCase) >= 0)
                    return "";
                return Clean(text);
            }
            Logger.Write("AUTO-START task removed: " + name);
            return "";
        }

        private static string Clean(string text)
        {
            if (text == null) return "";
            text = text.Replace("\r", " ").Replace("\n", " ").Trim();
            while (text.IndexOf("  ", StringComparison.Ordinal) >= 0)
                text = text.Replace("  ", " ");
            if (text.Length > 300) text = text.Substring(0, 300);
            return text;
        }

        private static Result Run(string arguments, int timeoutMs)
        {
            Result result = new Result();
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "schtasks.exe";
                psi.Arguments = arguments;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;

                using (Process p = new Process())
                {
                    p.StartInfo = psi;
                    StringBuilder output = new StringBuilder();
                    StringBuilder error = new StringBuilder();
                    p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) output.AppendLine(e.Data);
                    };
                    p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) error.AppendLine(e.Data);
                    };
                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); } catch { }
                        result.ExitCode = -1;
                        result.Error = "schtasks timed out";
                        return result;
                    }
                    p.WaitForExit();
                    result.ExitCode = p.ExitCode;
                    result.Output = output.ToString().Trim();
                    result.Error = error.ToString().Trim();
                }
            }
            catch (Exception ex)
            {
                result.ExitCode = -1;
                result.Error = ex.Message;
            }
            return result;
        }

        private sealed class Result
        {
            public int ExitCode;
            public string Output = "";
            public string Error = "";
        }
    }
}
