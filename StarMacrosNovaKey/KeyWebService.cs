using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace XyronEPulseNative
{
    internal enum KeyWebState
    {
        Stopped,
        Starting,
        Downloading,
        Online,
        Restarting,
        Error
    }

    internal sealed class KeyWebService : IDisposable
    {
        public const int Port = 8787;

        private static readonly string DataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XyronMacro");
        public static readonly string KeysPath = Path.Combine(DataDir, "StarMacrosNovaKey-keys.json");
        public static readonly string PublicUrlFile = Path.Combine(DataDir, "StarMacrosNovaKey.public-url.txt");
        private static readonly string PidFile = Path.Combine(DataDir, "StarMacrosNovaKey.web.pids");

        private readonly object _sync = new object();
        private Process _tunnel;
        private Process _server;
        private System.Threading.Timer _watchdog;
        private System.Threading.Timer _retry;
        private KeyWebState _state = KeyWebState.Stopped;
        private string _publicUrl = "";
        private string _lastError = "";
        private string _monetizedUrl = "";
        private bool _autoStart;
        private bool _starting;
        private bool _disposed;
        private bool _adopted;
        private int _generation;
        private int _autoRestarts;
        private int _watchdogTicks;
        private int _publicFailures;
        private bool _tunnelRetryBusy;
        private int _tunnelRetryCount;
        private DateTime _nextTunnelRetry = DateTime.MinValue;
        private readonly ManualResetEvent _urlReady = new ManualResetEvent(false);
        private readonly StringBuilder _tunnelTail = new StringBuilder();
        private readonly StringBuilder _serverTail = new StringBuilder();
        private string _tunnelUrl = "";

        public event Action Changed;

        public KeyWebService(string monetizedUrl)
        {
            _monetizedUrl = (monetizedUrl ?? "").Trim();
            Directory.CreateDirectory(DataDir);
        }

        public KeyWebState State
        {
            get { lock (_sync) return _state; }
        }

        public bool IsRunning
        {
            get { lock (_sync) return _state == KeyWebState.Online; }
        }

        public string PublicUrl
        {
            get { lock (_sync) return _publicUrl; }
        }

        public string LocalUrl
        {
            get { return "http://127.0.0.1:" + Port.ToString(); }
        }

        public string LastError
        {
            get { lock (_sync) return _lastError; }
        }

        public string WebBase
        {
            get
            {
                lock (_sync)
                {
                    return _publicUrl.Length > 0 ? _publicUrl : LocalUrl;
                }
            }
        }

        public string StartUrl
        {
            get { return WebBase + "/start"; }
        }

        public void SetMonetizedUrl(string url)
        {
            lock (_sync) _monetizedUrl = (url ?? "").Trim();
        }

        public void EnsureStarted()
        {
            int gen;
            lock (_sync)
            {
                _autoStart = true;
                if (_starting || _state == KeyWebState.Online) return;
                DisposeRetryLocked();
                _starting = true;
                _state = KeyWebState.Starting;
                _lastError = "";
                _tunnelRetryBusy = false;
                _tunnelRetryCount = 0;
                _nextTunnelRetry = DateTime.MinValue;
                _generation++;
                gen = _generation;
            }
            Logger.Write("WEB start requested");
            Raise();
            ThreadPool.QueueUserWorkItem(delegate { StartInternal(gen); });
        }

        public void Restart()
        {
            Stop();
            EnsureStarted();
        }

        public void Stop()
        {
            lock (_sync)
            {
                _generation++;
                _autoStart = false;
                _starting = false;
                _state = KeyWebState.Stopped;
                _publicUrl = "";
                _lastError = "";
                _adopted = false;
                _publicFailures = 0;
                _tunnelRetryBusy = false;
                _tunnelRetryCount = 0;
                _nextTunnelRetry = DateTime.MinValue;
                DisposeRetryLocked();
            }
            StopWatchdog();
            StopProcesses();
            KillStaleProcesses();
            KillOrphanTunnels();
            if (PortOpen()) KillPortOwner();
            try
            {
                if (File.Exists(PublicUrlFile)) File.Delete(PublicUrlFile);
            }
            catch
            {
            }
            Raise();
            Logger.Write("WEB stopped");
        }

        /// <summary>
        /// Stops monitoring without killing the server/tunnel. Used when the
        /// window closes so the site can stay online in the background.
        /// </summary>
        public void Detach()
        {
            lock (_sync)
            {
                _generation++;
                _autoStart = false;
                _starting = false;
                _state = KeyWebState.Stopped;
                _publicUrl = "";
                _lastError = "";
                _adopted = false;
                _publicFailures = 0;
                _tunnelRetryBusy = false;
                _tunnelRetryCount = 0;
                _nextTunnelRetry = DateTime.MinValue;
                DisposeRetryLocked();
            }
            StopWatchdog();
            Logger.Write("WEB detached (left running)");
        }

        private bool IsCurrent(int gen)
        {
            lock (_sync) return !_disposed && _generation == gen && _autoStart;
        }

        private void StartInternal(int gen)
        {
            try
            {
                // If the site is already healthy (for example after the window
                // was closed or the app crashed), keep that instance instead of
                // restarting it and changing the public link.
                if (TryAdopt(gen)) return;

                KillStaleProcesses();
                KillOrphanTunnels();
                if (!IsCurrent(gen)) return;

                if (PortOpen())
                {
                    if (HealthOk() && TryAdopt(gen)) return;
                    KillPortOwner();
                }
                if (PortOpen())
                    throw new Exception("Port " + Port.ToString() + " is already in use by another program.");

                string script = EnsureScript();
                if (script.Length == 0)
                    throw new Exception("key_service.py not found (key-service folder or embedded resource).");

                string cloudflared = "";
                try
                {
                    cloudflared = EnsureCloudflared(gen);
                }
                catch (Exception ex)
                {
                    Logger.Write("WEB tunnel unavailable: " + ex.Message);
                }
                if (!IsCurrent(gen)) return;

                string python;
                string pythonPrefix;
                if (!FindPython(out python, out pythonPrefix))
                    throw new Exception("Python 3 was not found. Install Python 3.10+ or add python.exe to PATH.");

                string publicUrl = "";
                if (cloudflared.Length > 0)
                {
                    Logger.Write("WEB tunnel=" + cloudflared + " python=" + python);
                    try
                    {
                        StartTunnel(cloudflared, gen);
                        publicUrl = WaitForPublicUrl(gen);
                    }
                    catch (Exception ex)
                    {
                        StopTunnelOnly();
                        if (!IsCurrent(gen)) return;
                        Logger.Write("WEB tunnel failed, using local server: " + ex.Message);
                    }
                }
                else
                {
                    Logger.Write("WEB tunnel skipped, using local server. python=" + python);
                }

                string baseUrl = publicUrl.Length > 0 ? publicUrl : LocalUrl;
                Logger.Write("WEB base=" + baseUrl);
                StartServer(python, pythonPrefix, script, baseUrl, gen);
                if (!WaitForHealth(gen, 35)) return;

                lock (_sync)
                {
                    if (!IsCurrent(gen)) return;
                    _state = KeyWebState.Online;
                    _starting = false;
                    _publicUrl = publicUrl;
                    _lastError = "";
                    _autoRestarts = 0;
                    _tunnelRetryBusy = false;
                    _tunnelRetryCount = 0;
                    _nextTunnelRetry = publicUrl.Length > 0
                        ? DateTime.MinValue
                        : DateTime.UtcNow.AddSeconds(60);
                }
                WritePublicUrl(publicUrl);
                WritePidFile();
                StartWatchdog();
                Logger.Write("WEB online " + baseUrl);
                Raise();
            }
            catch (Exception ex)
            {
                if (!IsCurrent(gen)) return;
                lock (_sync)
                {
                    _state = KeyWebState.Error;
                    _starting = false;
                    _lastError = ex.Message;
                    _publicUrl = "";
                    _adopted = false;
                }
                StopProcesses();
                Logger.Write("WEB error: " + ex.Message);
                Raise();
                ScheduleRetry();
            }
        }

        private void StartTunnel(string cloudflared, int gen)
        {
            AppendTail(_tunnelTail, "starting tunnel");
            lock (_sync) _tunnelUrl = "";
            _urlReady.Reset();

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = cloudflared;
            psi.Arguments = "tunnel --url http://127.0.0.1:" + Port.ToString() + " --protocol http2 --no-autoupdate";
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.WindowStyle = ProcessWindowStyle.Hidden;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;

            Process p = new Process();
            p.StartInfo = psi;
            p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { OnTunnelLine(e.Data); };
            p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { OnTunnelLine(e.Data); };
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            lock (_sync) _tunnel = p;

            if (!IsCurrent(gen)) throw new Exception("start cancelled");
        }

        private void OnTunnelLine(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            AppendTail(_tunnelTail, line);
            Match match = Regex.Match(line, "https://[a-zA-Z0-9\\-]+\\.trycloudflare\\.com");
            if (match.Success)
            {
                lock (_sync) _tunnelUrl = match.Value;
                _urlReady.Set();
            }
            else if (line.IndexOf("ERR", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     line.IndexOf("failed", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Logger.Write("WEB tunnel: " + line);
            }
        }

        private string WaitForPublicUrl(int gen)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(35);
            while (DateTime.UtcNow < deadline)
            {
                if (!IsCurrent(gen)) throw new Exception("start cancelled");
                if (_urlReady.WaitOne(400))
                {
                    lock (_sync)
                    {
                        if (_tunnelUrl.Length > 0) return _tunnelUrl;
                    }
                }
                Process tunnel;
                lock (_sync) tunnel = _tunnel;
                if (tunnel == null || tunnel.HasExited)
                    throw new Exception("cloudflared closed before creating the tunnel. " + Tail(_tunnelTail));
            }
            throw new Exception("Timeout waiting for the cloudflared public URL. " + Tail(_tunnelTail));
        }

        private void StartServer(string python, string prefix, string script, string publicUrl, int gen)
        {
            AppendTail(_serverTail, "starting python");
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = python;
            psi.Arguments = prefix + "-u \"" + script + "\"";
            psi.WorkingDirectory = Path.GetDirectoryName(script);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.WindowStyle = ProcessWindowStyle.Hidden;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.EnvironmentVariables["PORT"] = Port.ToString();
            psi.EnvironmentVariables["HOST"] = "127.0.0.1";
            psi.EnvironmentVariables["BASE_URL"] = publicUrl;
            psi.EnvironmentVariables["LINKVERTISE_RETURN_URL"] = publicUrl;
            psi.EnvironmentVariables["START_REQUIRED"] = "1";
            psi.EnvironmentVariables["KEYS_FILE"] = KeysPath;
            psi.EnvironmentVariables["LOG_FILE"] = Path.Combine(DataDir, "StarMacrosNovaKey-web.log");
            psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
            psi.EnvironmentVariables["PYTHONUNBUFFERED"] = "1";
            psi.EnvironmentVariables["PYTHONUTF8"] = "1";
            string monetized;
            lock (_sync) monetized = _monetizedUrl;
            if (monetized.Length > 0) psi.EnvironmentVariables["LINKVERTISE_URL"] = monetized;

            Process p = new Process();
            p.StartInfo = psi;
            p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { OnServerLine(e.Data); };
            p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { OnServerLine(e.Data); };
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            lock (_sync) _server = p;

            if (!IsCurrent(gen)) throw new Exception("start cancelled");
        }

        private void OnServerLine(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            AppendTail(_serverTail, line);
            if (line.IndexOf("Traceback", StringComparison.OrdinalIgnoreCase) >= 0 ||
                line.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0 ||
                line.IndexOf("listening", StringComparison.OrdinalIgnoreCase) >= 0 ||
                line.IndexOf("Keys file", StringComparison.OrdinalIgnoreCase) >= 0 ||
                line.IndexOf("START_REQUIRED", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Logger.Write("WEB py: " + line);
            }
        }

        private bool WaitForHealth(int gen, int seconds)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(seconds);
            while (DateTime.UtcNow < deadline)
            {
                if (!IsCurrent(gen))
                {
                    StopProcesses();
                    return false;
                }
                if (HealthOk()) return true;
                Process server;
                lock (_sync) server = _server;
                if (server == null || server.HasExited)
                    throw new Exception("The key service closed on startup. " + Tail(_serverTail));
                Thread.Sleep(350);
            }
            throw new Exception("Timeout waiting for the local key service. " + Tail(_serverTail));
        }

        public static bool HealthOk()
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + Port.ToString() + "/health");
                req.Method = "GET";
                req.Timeout = 1500;
                req.ReadWriteTimeout = 1500;
                req.KeepAlive = false;
                req.Proxy = null;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader reader = new StreamReader(resp.GetResponseStream()))
                {
                    string body = reader.ReadToEnd();
                    return body.IndexOf("StarMacrosNovaKey", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           body.IndexOf("\"ok\": true", StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch
            {
                return false;
            }
        }

        private static bool PortOpen()
        {
            try
            {
                using (TcpClient client = new TcpClient())
                {
                    IAsyncResult ar = client.BeginConnect("127.0.0.1", Port, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(350)) return false;
                    client.EndConnect(ar);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private string EnsureScript()
        {
            try
            {
                Stream embedded = typeof(KeyWebService).Assembly.GetManifestResourceStream("key_service.py");
                if (embedded != null)
                {
                    string dir = Path.Combine(DataDir, "key-service");
                    Directory.CreateDirectory(dir);
                    string target = Path.Combine(dir, "key_service.py");
                    using (embedded)
                    using (FileStream fs = new FileStream(target, FileMode.Create, FileAccess.Write))
                    {
                        embedded.CopyTo(fs);
                    }
                    return target;
                }
            }
            catch (Exception ex)
            {
                Logger.Write("WEB script extract error: " + ex.Message);
            }

            string[] candidates = new string[]
            {
                Path.Combine(Application.StartupPath, "key-service", "key_service.py"),
                Path.Combine(ParentDir(Application.StartupPath), "key-service", "key_service.py"),
                Path.Combine(DataDir, "key-service", "key_service.py")
            };
            for (int i = 0; i < candidates.Length; i++)
                if (File.Exists(candidates[i])) return candidates[i];
            return "";
        }

        private string EnsureCloudflared(int gen)
        {
            string[] candidates = new string[]
            {
                Path.Combine(Application.StartupPath, "tools", "cloudflared.exe"),
                Path.Combine(ParentDir(Application.StartupPath), "tools", "cloudflared.exe"),
                Path.Combine(DataDir, "tools", "cloudflared.exe"),
                Path.Combine(Application.StartupPath, "cloudflared.exe")
            };
            for (int i = 0; i < candidates.Length; i++)
                if (File.Exists(candidates[i])) return candidates[i];

            lock (_sync)
            {
                _state = KeyWebState.Downloading;
                _lastError = "";
            }
            Raise();
            Logger.Write("WEB downloading cloudflared");
            try
            {
                string dir = Path.Combine(DataDir, "tools");
                Directory.CreateDirectory(dir);
                string target = Path.Combine(dir, "cloudflared.exe");
                string tmp = target + ".part";
                if (File.Exists(tmp)) File.Delete(tmp);
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
                }
                catch
                {
                }
                using (WebClient client = new WebClient())
                {
                    client.Headers.Add("User-Agent", "StarMacrosNovaKey/7.0");
                    client.DownloadFile("https://github.com/cloudflare/cloudflared/releases/latest/download/cloudflared-windows-amd64.exe", tmp);
                }
                if (!IsCurrent(gen))
                {
                    try { File.Delete(tmp); } catch { }
                    return "";
                }
                if (File.Exists(target)) File.Delete(target);
                File.Move(tmp, target);
                return target;
            }
            catch (Exception ex)
            {
                Logger.Write("WEB download error: " + ex.Message);
                throw new Exception("cloudflared.exe is missing and the automatic download failed: " + ex.Message);
            }
        }

        private static bool FindPython(out string exe, out string prefix)
        {
            exe = "";
            prefix = "";
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

            string[] roots = new string[]
            {
                Path.Combine(local, "Programs", "Python"),
                programFiles,
                programFilesX86
            };
            for (int r = 0; r < roots.Length; r++)
            {
                try
                {
                    if (!Directory.Exists(roots[r])) continue;
                    string[] dirs = Directory.GetDirectories(roots[r], "Python*");
                    Array.Sort(dirs);
                    Array.Reverse(dirs);
                    for (int i = 0; i < dirs.Length; i++)
                    {
                        string p = Path.Combine(dirs[i], "python.exe");
                        if (File.Exists(p))
                        {
                            exe = p;
                            return true;
                        }
                    }
                }
                catch
                {
                }
            }

            try
            {
                string path = Environment.GetEnvironmentVariable("PATH") ?? "";
                string[] parts = path.Split(';');
                for (int i = 0; i < parts.Length; i++)
                {
                    string dir = parts[i].Trim().Trim('"');
                    if (dir.Length == 0) continue;
                    if (dir.IndexOf("WindowsApps", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    string p = Path.Combine(dir, "python.exe");
                    if (File.Exists(p))
                    {
                        exe = p;
                        return true;
                    }
                }
            }
            catch
            {
            }

            string py = Path.Combine(local, "Programs", "Python", "Launcher", "py.exe");
            if (File.Exists(py))
            {
                exe = py;
                prefix = "-3 ";
                return true;
            }
            return false;
        }

        private void StartWatchdog()
        {
            StopWatchdog();
            lock (_sync)
            {
                if (_disposed || !_autoStart) return;
                _watchdog = new System.Threading.Timer(WatchdogTick, null, 4000, 4000);
            }
        }

        private void StopWatchdog()
        {
            System.Threading.Timer t;
            lock (_sync)
            {
                t = _watchdog;
                _watchdog = null;
            }
            if (t != null) t.Dispose();
        }

        private void WatchdogTick(object state)
        {
            if (_disposed) return;

            bool adopted;
            bool dead = false;
            bool retryTunnel = false;
            int gen = 0;
            lock (_sync)
            {
                if (_starting || _tunnelRetryBusy || _state != KeyWebState.Online) return;
                adopted = _adopted;
                if (!adopted)
                {
                    dead = _server == null || _server.HasExited ||
                           (_tunnel != null && _tunnel.HasExited);
                }
                else
                {
                    dead = _tunnel != null && _tunnel.HasExited;
                }

                // A local-only site (for example while Cloudflare is rate
                // limiting quick tunnels) keeps retrying in the background
                // without interrupting the server that is already online.
                if (!dead && _publicUrl.Length == 0 &&
                    DateTime.UtcNow >= _nextTunnelRetry)
                {
                    _tunnelRetryBusy = true;
                    retryTunnel = true;
                    gen = _generation;
                }
            }

            if (retryTunnel)
            {
                ThreadPool.QueueUserWorkItem(delegate { RetryTunnel(gen); });
                return;
            }

            if (adopted)
            {
                if (!HealthOk())
                {
                    Logger.Write("WEB watchdog: adopted service stopped responding");
                    MarkRestarting("The web service stopped unexpectedly. Reconnecting…");
                    ScheduleRetry();
                    return;
                }
                CheckPublicUrl();
                return;
            }

            if (!dead)
            {
                CheckPublicUrl();
                return;
            }

            Logger.Write("WEB watchdog: a child process stopped");
            MarkRestarting("The web service stopped unexpectedly. Reconnecting…");
            StopProcesses();
            ScheduleRetry();
        }

        private void RetryTunnel(int gen)
        {
            bool switchingServer = false;
            try
            {
                if (!IsCurrent(gen)) return;

                string cloudflared = EnsureCloudflared(gen);
                if (cloudflared.Length == 0)
                    throw new Exception("cloudflared was not found.");

                Logger.Write("WEB tunnel retry started");
                StartTunnel(cloudflared, gen);
                string url = WaitForPublicUrl(gen);
                if (url.Length == 0)
                    throw new Exception("cloudflared did not return a public URL.");
                if (!IsCurrent(gen)) return;

                // The tunnel is up. Restart only the local Python server so it
                // uses the new public URL for Linkvertise return links.
                lock (_sync) _starting = true;
                switchingServer = true;
                KillPortOwner();
                if (PortOpen())
                    throw new Exception("Port " + Port.ToString() + " is still in use.");
                if (!IsCurrent(gen)) return;

                string python;
                string pythonPrefix;
                if (!FindPython(out python, out pythonPrefix))
                    throw new Exception("Python 3 was not found.");
                string script = EnsureScript();
                if (script.Length == 0)
                    throw new Exception("key_service.py was not found.");

                StartServer(python, pythonPrefix, script, url, gen);
                if (!WaitForHealth(gen, 35))
                    throw new Exception("The key service did not respond after the tunnel upgrade.");

                lock (_sync)
                {
                    if (!IsCurrent(gen)) return;
                    _state = KeyWebState.Online;
                    _starting = false;
                    _publicUrl = url;
                    _lastError = "";
                    _adopted = false;
                    _publicFailures = 0;
                    _tunnelRetryCount = 0;
                    _nextTunnelRetry = DateTime.MinValue;
                    _tunnelRetryBusy = false;
                }
                WritePublicUrl(url);
                WritePidFile();
                StartWatchdog();
                Logger.Write("WEB tunnel restored " + url);
                Raise();
            }
            catch (Exception ex)
            {
                if (!IsCurrent(gen))
                {
                    lock (_sync) _tunnelRetryBusy = false;
                    return;
                }

                if (switchingServer)
                {
                    StopProcesses();
                    lock (_sync)
                    {
                        _state = KeyWebState.Error;
                        _starting = false;
                        _lastError = ex.Message;
                        _publicUrl = "";
                        _adopted = false;
                        _tunnelRetryBusy = false;
                    }
                    Logger.Write("WEB tunnel upgrade failed: " + ex.Message);
                    Raise();
                    ScheduleRetry();
                    return;
                }

                // The tunnel failed but the local site is still healthy. Keep
                // it online and try again later with a longer delay.
                StopTunnelOnly();
                lock (_sync)
                {
                    _tunnelRetryBusy = false;
                    _tunnelRetryCount++;
                    int delay = 60 * (1 << Math.Min(_tunnelRetryCount - 1, 4));
                    if (delay > 900) delay = 900;
                    _nextTunnelRetry = DateTime.UtcNow.AddSeconds(delay);
                }
                Logger.Write("WEB tunnel retry failed: " + ex.Message +
                             " (local site stays online)");
            }
        }

        private void CheckPublicUrl()
        {
            bool check;
            string url;
            lock (_sync)
            {
                _watchdogTicks++;
                check = _watchdogTicks >= 15 && _publicUrl.Length > 0;
                if (_watchdogTicks >= 15) _watchdogTicks = 0;
                url = _publicUrl;
            }
            if (!check) return;

            if (PublicUrlHealthy(url))
            {
                lock (_sync) _publicFailures = 0;
                return;
            }

            int failures;
            lock (_sync) failures = ++_publicFailures;
            Logger.Write("WEB watchdog: public link check failed (" + failures.ToString() + "/2)");
            if (failures < 2) return;

            MarkRestarting("The public link stopped responding. Reconnecting…");
            StopProcesses();
            ScheduleRetry();
        }

        private void MarkRestarting(string message)
        {
            lock (_sync)
            {
                if (_disposed) return;
                _state = KeyWebState.Restarting;
                _starting = false;
                _lastError = message;
                _publicUrl = "";
                _adopted = false;
                _publicFailures = 0;
                _watchdogTicks = 0;
            }
            Raise();
        }

        private void ScheduleRetry()
        {
            lock (_sync)
            {
                if (_disposed || !_autoStart || _state == KeyWebState.Online) return;
                if (_retry != null) return;
                _autoRestarts++;
                int delay = 5000 + _autoRestarts * 5000;
                if (delay > 60000) delay = 60000;
                _retry = new System.Threading.Timer(delegate
                {
                    lock (_sync)
                    {
                        if (_retry != null)
                        {
                            _retry.Dispose();
                            _retry = null;
                        }
                    }
                    if (_disposed || !_autoStart) return;
                    EnsureStarted();
                }, null, delay, System.Threading.Timeout.Infinite);
                Logger.Write("WEB retry scheduled in " + (delay / 1000).ToString() + "s");
            }
        }

        private void DisposeRetryLocked()
        {
            if (_retry != null)
            {
                _retry.Dispose();
                _retry = null;
            }
        }

        private bool TryAdopt(int gen)
        {
            if (!HealthOk()) return false;

            // A healthy local server can be adopted even when no tunnel URL is
            // available (for example while Cloudflare is rate-limiting). This
            // keeps the local site online across app restarts.
            string publicUrl = ReadPublicUrl();
            if (publicUrl.Length > 0 && !PublicUrlHealthy(publicUrl))
            {
                Thread.Sleep(700);
                if (!PublicUrlHealthy(publicUrl)) return false;
            }

            lock (_sync)
            {
                if (!IsCurrent(gen)) return false;
                _state = KeyWebState.Online;
                _starting = false;
                _publicUrl = publicUrl;
                _lastError = "";
                _adopted = true;
                _publicFailures = 0;
                _watchdogTicks = 0;
                _autoRestarts = 0;
                _tunnelRetryBusy = false;
                _tunnelRetryCount = 0;
                _nextTunnelRetry = publicUrl.Length > 0
                    ? DateTime.MinValue
                    : DateTime.UtcNow.AddSeconds(60);
            }
            StartWatchdog();
            Logger.Write("WEB adopted existing service " +
                         (publicUrl.Length > 0 ? publicUrl : LocalUrl));
            Raise();
            return true;
        }

        private static string ReadPublicUrl()
        {
            string local = "";
            try
            {
                if (!File.Exists(PublicUrlFile)) return "";
                string[] lines = File.ReadAllLines(PublicUrlFile);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                        return line.TrimEnd('/');
                    if (local.Length == 0 &&
                        line.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                        local = line.TrimEnd('/');
                }
            }
            catch
            {
            }
            return local;
        }

        private static bool PublicUrlHealthy(string url)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url.TrimEnd('/') + "/api/status");
                req.Method = "GET";
                req.Timeout = 6000;
                req.ReadWriteTimeout = 6000;
                req.KeepAlive = false;
                req.Proxy = null;
                req.UserAgent = "StarMacrosNovaKey/7.0";
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader reader = new StreamReader(resp.GetResponseStream()))
                {
                    string body = reader.ReadToEnd();
                    return (int)resp.StatusCode >= 200 && (int)resp.StatusCode < 300 &&
                           (body.IndexOf("\"ok\": true", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            body.IndexOf("StarMacrosNovaKey", StringComparison.OrdinalIgnoreCase) >= 0);
                }
            }
            catch
            {
                return false;
            }
        }

        private void KillOrphanTunnels()
        {
            Process[] all = null;
            try { all = Process.GetProcessesByName("cloudflared"); }
            catch { return; }
            for (int i = 0; i < all.Length; i++)
            {
                Process p = all[i];
                try
                {
                    Process current;
                    lock (_sync) current = _tunnel;
                    if (current != null && current.Id == p.Id) continue;

                    string path = p.MainModule.FileName;
                    if (path.IndexOf("StarMacrosNovaKey", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        KillTree(p);
                        Logger.Write("WEB orphan tunnel killed pid=" + p.Id.ToString());
                    }
                }
                catch
                {
                }
            }
        }

        private void KillPortOwner()
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "netstat.exe";
                psi.Arguments = "-ano -p tcp";
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process p = Process.Start(psi))
                {
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(4000);
                    string[] lines = output.Split('\n');
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string line = lines[i].Trim();
                        if (line.Length == 0) continue;
                        if (line.IndexOf(":8787", StringComparison.Ordinal) < 0) continue;
                        if (line.IndexOf("LISTENING", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        string[] parts = line.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length < 5) continue;
                        int pid;
                        if (!int.TryParse(parts[parts.Length - 1], out pid)) continue;
                        try
                        {
                            Process owner = Process.GetProcessById(pid);
                            string name = owner.ProcessName.ToLowerInvariant();
                            if (name.IndexOf("python") >= 0 || name.IndexOf("cloudflared") >= 0)
                            {
                                KillTree(owner);
                                Logger.Write("WEB port owner killed pid=" + pid.ToString() + " name=" + name);
                            }
                        }
                        catch
                        {
                        }
                    }
                }
            }
            catch
            {
            }

            DateTime deadline = DateTime.UtcNow.AddSeconds(5);
            while (DateTime.UtcNow < deadline && PortOpen())
                Thread.Sleep(250);
        }

        private void StopProcesses()
        {
            Process tunnel;
            Process server;
            lock (_sync)
            {
                tunnel = _tunnel;
                server = _server;
                _tunnel = null;
                _server = null;
            }
            KillTree(server);
            KillTree(tunnel);
            try
            {
                if (File.Exists(PidFile)) File.Delete(PidFile);
            }
            catch
            {
            }
        }

        private void StopTunnelOnly()
        {
            Process tunnel;
            lock (_sync)
            {
                tunnel = _tunnel;
                _tunnel = null;
                _tunnelUrl = "";
            }
            KillTree(tunnel);
        }

        private void KillStaleProcesses()
        {
            try
            {
                if (!File.Exists(PidFile)) return;
                string[] lines = File.ReadAllLines(PidFile);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    int pid;
                    if (!int.TryParse(line.Substring(eq + 1).Trim(), out pid)) continue;
                    try
                    {
                        Process p = Process.GetProcessById(pid);
                        string name = p.ProcessName.ToLowerInvariant();
                        if (name.IndexOf("python") >= 0 || name.IndexOf("cloudflared") >= 0)
                        {
                            KillTree(p);
                            Logger.Write("WEB stale process killed pid=" + pid.ToString());
                        }
                    }
                    catch
                    {
                    }
                }
                File.Delete(PidFile);
            }
            catch
            {
            }
        }

        private static void KillTree(Process p)
        {
            if (p == null) return;
            try
            {
                if (p.HasExited) return;
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "taskkill.exe";
                psi.Arguments = "/PID " + p.Id.ToString() + " /T /F";
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process killer = Process.Start(psi))
                {
                    if (killer != null) killer.WaitForExit(3000);
                }
            }
            catch
            {
                try { p.Kill(); } catch { }
            }
        }

        private void WritePidFile()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                lock (_sync)
                {
                    if (_server != null && !_server.HasExited) sb.AppendLine("server=" + _server.Id.ToString());
                    if (_tunnel != null && !_tunnel.HasExited) sb.AppendLine("tunnel=" + _tunnel.Id.ToString());
                }
                File.WriteAllText(PidFile, sb.ToString());
            }
            catch
            {
            }
        }

        private static void WritePublicUrl(string publicUrl)
        {
            try
            {
                if (string.IsNullOrEmpty(publicUrl))
                {
                    if (File.Exists(PublicUrlFile)) File.Delete(PublicUrlFile);
                    return;
                }
                File.WriteAllText(PublicUrlFile,
                    publicUrl + Environment.NewLine +
                    publicUrl + "/claim" + Environment.NewLine +
                    publicUrl + "/start" + Environment.NewLine +
                    publicUrl + "/api/verify" + Environment.NewLine);
            }
            catch
            {
            }
        }

        private static string ParentDir(string dir)
        {
            try
            {
                DirectoryInfo parent = Directory.GetParent(dir);
                return parent == null ? dir : parent.FullName;
            }
            catch
            {
                return dir;
            }
        }

        private static void AppendTail(StringBuilder sb, string line)
        {
            lock (sb)
            {
                sb.AppendLine(line);
                if (sb.Length > 5000) sb.Remove(0, sb.Length - 5000);
            }
        }

        private static string Tail(StringBuilder sb)
        {
            lock (sb)
            {
                return sb.ToString().Trim();
            }
        }

        private void Raise()
        {
            Action handler = Changed;
            if (handler != null)
            {
                try { handler(); }
                catch { }
            }
        }

        public void Dispose()
        {
            lock (_sync) _disposed = true;
            // Leave the web/tunnel running when the window closes. The next
            // start adopts the healthy instance and the keep-alive task brings
            // the window back if it was closed.
            Detach();
            _urlReady.Close();
        }
    }
}
