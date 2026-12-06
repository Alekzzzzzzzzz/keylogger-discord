using System;
using System.Threading;

namespace XyronEPulseNative
{
    internal sealed class MacroEngine : IDisposable
    {
        private readonly object _sync = new object();
        private MacroConfig _cfg;
        private Timer _safety;
        private bool _active;
        private bool _pendingRelease;
        private bool _triggerHeld;
        private bool _selectHeld;
        private bool _capturing;
        private string _captureTarget = "";
        private string _activeTrigger = "e";
        private string _activeSelect = "p";
        private int _fireCount;
        private bool _disposed;
        private string _autoToken = "";
        private readonly ServiceChecker _license;

        public event Action StateChanged;
        public event Action<string> EventMessage;
        public event Action<string, string> CaptureFinished;
        public event Action CaptureCancelled;
        public event Action ExitRequested;

        public MacroEngine(MacroConfig config)
        {
            _cfg = config;
            _license = new ServiceChecker();
            _license.Configure(config.ServiceUrl, config.ServiceKey, config.ServiceRequired);
        }

        public ServiceChecker License
        {
            get { return _license; }
        }

        public int FireCount
        {
            get { lock (_sync) return _fireCount; }
        }

        public bool TriggerHeld
        {
            get { lock (_sync) return _triggerHeld; }
        }

        public bool SelectHeld
        {
            get { lock (_sync) return _selectHeld; }
        }

        public bool Capturing
        {
            get { lock (_sync) return _capturing; }
        }

        public void Start()
        {
            NativeInput.Install(KeyboardHook, MouseHook);
        }

        public void SetConfig(MacroConfig config)
        {
            if (config == null) return;
            _cfg = config;
            _license.Configure(config.ServiceUrl, config.ServiceKey, config.ServiceRequired);
        }

        public void BeginCapture(string target)
        {
            lock (_sync)
            {
                _capturing = true;
                _captureTarget = target ?? "";
            }
            RaiseState();
            RaiseEvent("Pulsa una tecla o botón… ESC cancela");
        }

        public void CancelCapture()
        {
            lock (_sync)
            {
                if (!_capturing) return;
                _capturing = false;
                _captureTarget = "";
            }
            RaiseState();
            Action handler = CaptureCancelled;
            if (handler != null) handler();
        }

        public void ManualTrigger()
        {
            MacroConfig cfg = _cfg;
            Begin(cfg, true);
        }

        public void TestSequence()
        {
            MacroConfig cfg = _cfg;
            if (cfg.ServiceRequired && !_license.IsValid)
            {
                RaiseEvent(cfg.Language == "en" ? "A valid daily key is required" : "Necesitas una clave diaria válida");
                Logger.Write("SERVICIO bloqueado sin clave válida");
                return;
            }
            RaiseEvent("Probando…");
            Logger.Write("TEST secuencia");
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                MacroConfig c = (MacroConfig)state;
                try
                {
                    SendPick(c);
                    Thread.Sleep(c.DelayMs);
                    NativeInput.SendToken(c.SelectKey, true);
                    Thread.Sleep(Math.Max(1, c.DelayMs));
                    NativeInput.SendToken(c.SelectKey, false);
                    RaiseEvent("Prueba enviada");
                }
                catch (Exception ex)
                {
                    Logger.Write("ERROR test: " + ex.Message);
                    RaiseEvent("Error en prueba");
                }
            }, cfg);
        }

        private IntPtr KeyboardHook(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int vk = NativeInput.GetVk(lParam);
                bool injected = NativeInput.IsInjected(lParam);
                MacroConfig cfg = _cfg;

                if (!injected && vk == 0x51 && NativeInput.IsKeyDownMessage(wParam) &&
                    NativeInput.IsKeyDown(0x11) && NativeInput.IsKeyDown(0x12))
                {
                    Action exitHandler = ExitRequested;
                    if (exitHandler != null) exitHandler();
                    return new IntPtr(1);
                }

                if (_capturing && !injected && NativeInput.IsKeyDownMessage(wParam))
                {
                    if (vk == 0x1B)
                    {
                        CancelCapture();
                        return new IntPtr(1);
                    }
                    string token = NativeInput.NameFromVk(vk);
                    FinishCapture(token);
                    return new IntPtr(1);
                }

                // AUTOBUILD: deja pasar la tecla real y añade un clic justo después.
                // Mantener la tecla pulsada repite el clic hasta soltarla.
                if (!injected && cfg.AutoBuildEnabled && NativeInput.IsKeyDownMessage(wParam) &&
                    !NativeInput.IsRepeat(lParam) && CanAutoBuild(cfg))
                {
                    string piece = AutoBuildPieceForKey(cfg, NativeInput.NameFromVk(vk));
                    if (piece != "")
                        StartAutoBuild(piece, cfg);
                }
                else if (!injected && NativeInput.IsKeyUpMessage(wParam))
                {
                    string piece = AutoBuildPieceForKey(cfg, NativeInput.NameFromVk(vk));
                    if (piece != "") StopAutoBuild(piece);
                }

                if (!injected && NativeInput.VkFromName(cfg.TriggerKey) == vk)
                {
                    if (NativeInput.IsKeyDownMessage(wParam) && !NativeInput.IsRepeat(lParam))
                    {
                        if (CanRun(cfg, false))
                        {
                            Begin(cfg, false);
                            return new IntPtr(1);
                        }
                    }
                    else if (NativeInput.IsKeyUpMessage(wParam))
                    {
                        Release();
                        return new IntPtr(1);
                    }
                }
            }
            return NativeInput.Next(nCode, wParam, lParam);
        }

        private IntPtr MouseHook(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                bool down;
                string button = NativeInput.GetMouseButton(wParam, lParam, out down);
                bool injected = NativeInput.IsMouseInjected(lParam);
                MacroConfig cfg = _cfg;

                if (_capturing && button != "" && !injected)
                {
                    if (down)
                    {
                        FinishCapture(NativeInput.NormalizeToken(button));
                    }
                    return new IntPtr(1);
                }

                if (!injected && button != "" && cfg.AutoBuildEnabled && CanAutoBuild(cfg))
                {
                    string piece = AutoBuildPieceForKey(cfg, button);
                    if (piece != "")
                    {
                        if (down) StartAutoBuild(piece, cfg);
                        else StopAutoBuild(piece);
                    }
                }

                if (!injected && button != "" &&
                    string.Equals(NativeInput.NormalizeToken(button),
                                  NativeInput.NormalizeToken(cfg.TriggerKey),
                                  StringComparison.OrdinalIgnoreCase))
                {
                    if (down)
                    {
                        if (CanRun(cfg, false))
                        {
                            Begin(cfg, false);
                            return new IntPtr(1);
                        }
                    }
                    else
                    {
                        Release();
                        return new IntPtr(1);
                    }
                }
            }
            return NativeInput.Next(nCode, wParam, lParam);
        }

        private bool CanAutoBuild(MacroConfig cfg)
        {
            if (NativeInput.ForegroundWindow() == NativeInput.CurrentProcessWindow()) return false;
            if (cfg.OnlyFortnite && !IsFortniteActive()) return false;
            if (cfg.ServiceRequired && !_license.IsValid) return false;

            return true;
        }

        private static string AutoBuildPieceForKey(MacroConfig cfg, string token)
        {
            string n = NativeInput.NormalizeToken(token);
            if (n == "") return "";
            if (string.Equals(n, NativeInput.NormalizeToken(cfg.AutoBuildWallKey), StringComparison.OrdinalIgnoreCase)) return "wall";
            if (string.Equals(n, NativeInput.NormalizeToken(cfg.AutoBuildFloorKey), StringComparison.OrdinalIgnoreCase)) return "floor";
            if (string.Equals(n, NativeInput.NormalizeToken(cfg.AutoBuildRoofKey), StringComparison.OrdinalIgnoreCase)) return "roof";
            if (string.Equals(n, NativeInput.NormalizeToken(cfg.AutoBuildRampKey), StringComparison.OrdinalIgnoreCase)) return "ramp";
            return "";
        }

        private void StartAutoBuild(string piece, MacroConfig cfg)
        {
            lock (_sync)
            {
                if (_autoToken == piece) return;
                _autoToken = piece;
            }
            Logger.Write("AUTOBUILD_DOWN " + piece + " key=" + PieceKey(cfg, piece));
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                AutoBuildLoop(piece, cfg);
            });
        }

        private void StopAutoBuild(string piece)
        {
            lock (_sync)
            {
                if (_autoToken == piece) _autoToken = "";
            }
            Logger.Write("AUTOBUILD_UP " + piece);
        }

        private void AutoBuildLoop(string piece, MacroConfig c)
        {
            Thread.Sleep(c.AutoBuildDelayMs);
            while (IsAutoActive(piece))
            {
                try
                {
                    NativeInput.SendToken(c.AutoBuildClickKey, true);
                    Thread.Sleep(Math.Max(1, c.PulseHoldMs));
                    NativeInput.SendToken(c.AutoBuildClickKey, false);
                    Logger.Write("AUTOBUILD_CLICK " + piece + " + " +
                                 NativeInput.NormalizeToken(c.AutoBuildClickKey));
                }
                catch (Exception ex)
                {
                    Logger.Write("AUTOBUILD_ERROR " + ex.Message);
                }
                Thread.Sleep(c.AutoBuildRepeatMs);
            }
        }

        private bool IsAutoActive(string piece)
        {
            lock (_sync) return _autoToken == piece;
        }

        private static string PieceKey(MacroConfig c, string piece)
        {
            switch (piece)
            {
                case "wall": return NativeInput.NormalizeToken(c.AutoBuildWallKey);
                case "floor": return NativeInput.NormalizeToken(c.AutoBuildFloorKey);
                case "roof": return NativeInput.NormalizeToken(c.AutoBuildRoofKey);
                case "ramp": return NativeInput.NormalizeToken(c.AutoBuildRampKey);
                default: return "";
            }
        }

        private bool CanRun(MacroConfig cfg, bool forced)
        {
            if (!cfg.Enabled && !forced) return false;
            if (!forced && NativeInput.ForegroundWindow() == NativeInput.CurrentProcessWindow()) return false;
            if (cfg.OnlyFortnite && !forced && !IsFortniteActive()) return false;
            if (cfg.ServiceRequired && !_license.IsValid) return false;

            return true;
        }

        private static bool IsFortniteActive()
        {
            string proc = NativeInput.ForegroundProcess();
            if (!string.IsNullOrEmpty(proc) &&
                proc.IndexOf("Fortnite", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            string title = NativeInput.ForegroundTitle();
            return !string.IsNullOrEmpty(title) &&
                   title.IndexOf("Fortnite", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void Begin(MacroConfig cfg, bool forced)
        {
            if (_disposed) return;
            if (!CanRun(cfg, forced)) return;
            lock (_sync)
            {
                if (_active) return;
                _active = true;
                _pendingRelease = false;
                _triggerHeld = false;
                _selectHeld = false;
                _activeTrigger = cfg.TriggerKey;
                _activeSelect = cfg.SelectKey;
                _fireCount++;
            }
            int n = FireCount;
            RaiseEvent("E #" + n);
            Logger.Write("TRIG #" + n + " {" + NativeInput.ForegroundTitle() + "}");
            ThreadPool.QueueUserWorkItem(delegate(object state) { RunSequence((MacroConfig)state); }, cfg);
        }

        private void RunSequence(MacroConfig c)
        {
            bool releaseNow = false;
            try
            {
                SendPick(c);
                Thread.Sleep(c.DelayMs);

                NativeInput.SendToken(_activeTrigger, true);
                lock (_sync) _triggerHeld = true;
                Logger.Write("TRIG_DOWN " + NativeInput.NormalizeToken(_activeTrigger));
                RaiseState();
                Thread.Sleep(c.DelayMs);

                if (c.Order == 2)
                {
                    NativeInput.SendToken(_activeTrigger, false);
                    lock (_sync) _triggerHeld = false;
                    Logger.Write("TRIG tap " + NativeInput.NormalizeToken(_activeTrigger));
                    RaiseState();
                    Thread.Sleep(c.DelayMs);
                }

                NativeInput.SendToken(_activeSelect, true);
                lock (_sync) _selectHeld = true;
                Logger.Write("SEL_DOWN " + NativeInput.NormalizeToken(_activeSelect));
                RaiseState();

                Timer timer = new Timer(SafetyCallback, null, c.MaxHoldMs, Timeout.Infinite);
                lock (_sync) _safety = timer;

                lock (_sync)
                {
                    releaseNow = _pendingRelease;
                    _active = false;
                }
                if (releaseNow) Release();
            }
            catch (Exception ex)
            {
                Logger.Write("ERROR " + ex.Message);
                lock (_sync) _active = false;
                Release();
            }
            RaiseState();
        }

        private void SendPick(MacroConfig c)
        {
            if (!c.AutoPickaxeEnabled)
            {
                Logger.Write("AUTO PICKAXE omitido");
                return;
            }
            if (string.Equals(NativeInput.NormalizeToken(c.PickKey), "none", StringComparison.OrdinalIgnoreCase))
            {
                Logger.Write("AUTO PICKAXE omitido");
                return;
            }
            NativeInput.SendToken(c.PickKey, true);
            if (c.PulseHoldMs > 0) Thread.Sleep(c.PulseHoldMs);
            NativeInput.SendToken(c.PickKey, false);
            Logger.Write("AUTO PICKAXE " + NativeInput.NormalizeToken(c.PickKey) + " " +
                         c.PulseHoldMs + "ms send=SendInput");
        }

        private void SafetyCallback(object state)
        {
            Release();
        }

        public void Release()
        {
            bool doSelect = false;
            bool doTrigger = false;
            string select = _activeSelect;
            string trigger = _activeTrigger;

            lock (_sync)
            {
                if (_active)
                {
                    _pendingRelease = true;
                    return;
                }
                if (_safety != null)
                {
                    _safety.Dispose();
                    _safety = null;
                }
                doSelect = _selectHeld;
                doTrigger = _triggerHeld;
                _selectHeld = false;
                _triggerHeld = false;
            }

            if (doSelect)
            {
                NativeInput.SendToken(select, false);
                Logger.Write("SEL_UP " + NativeInput.NormalizeToken(select));
            }
            if (doTrigger)
            {
                NativeInput.SendToken(trigger, false);
                Logger.Write("TRIG_UP " + NativeInput.NormalizeToken(trigger));
            }
            if (doSelect || doTrigger) RaiseState();
        }

        private void FinishCapture(string token)
        {
            string target;
            lock (_sync)
            {
                target = _captureTarget;
                _capturing = false;
                _captureTarget = "";
            }
            RaiseState();
            Action<string, string> handler = CaptureFinished;
            if (handler != null) handler(target, token);
        }

        private void RaiseEvent(string text)
        {
            Action<string> handler = EventMessage;
            if (handler != null) handler(text);
        }

        private void RaiseState()
        {
            Action handler = StateChanged;
            if (handler != null) handler();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            lock (_sync) _autoToken = "";
            Release();
            NativeInput.Uninstall();
            if (_license != null) _license.Dispose();

        }
    }
}

