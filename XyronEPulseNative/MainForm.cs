using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows.Forms;

namespace XyronEPulseNative
{
    internal class MainForm : Form
    {
        private static readonly string[] PickTokens = { "MButton", "LButton", "RButton", "XButton1", "XButton2", "none" };
        private static readonly string[] PickLabels =
        {
            "Rueda / medio (MButton)",
            "Izquierdo (LButton)",
            "Derecho (RButton)",
            "Atrás (XButton1)",
            "Adelante (XButton2)",
            "Ninguno"
        };
        private static readonly string[] OrderLabels =
        {
            "Pico → E mantenida → P mantenida",
            "Pico → E tap → P mantenida"
        };

        private MacroConfig _cfg;
        private MacroEngine _engine;
        private NotifyIcon _tray;
        private bool _loading;

        private RoundedPanel _header;
        private System.Windows.Forms.Label _title;
        private System.Windows.Forms.Label _subtitle;
        private System.Windows.Forms.Label _statusText;
        private System.Windows.Forms.Label _adminText;
        private System.Windows.Forms.Label _eventText;
        private System.Windows.Forms.Label _statTrigger;
        private System.Windows.Forms.Label _statSelect;
        private System.Windows.Forms.Label _statPick;
        private System.Windows.Forms.Label _statDelay;
        private System.Windows.Forms.Label _statEvents;
        private System.Windows.Forms.Label _stateText;

        private System.Windows.Forms.Button _triggerBtn;
        private System.Windows.Forms.Button _selectBtn;
        private System.Windows.Forms.Button _hideBtn;
        private ComboBox _pickCombo;
        private ComboBox _orderCombo;
        private NumericUpDown _delayNum;
        private NumericUpDown _holdNum;
        private NumericUpDown _maxNum;
        private ToggleSwitch _enabledToggle;
        private ToggleSwitch _onlyToggle;

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        public MainForm(string[] args)
        {
            _cfg = MacroConfig.Load();
            Text = "Xyron E-Pulse Native";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1120, 720);
            MinimumSize = Size;
            MaximumSize = Size;
            BackColor = Ui.Bg;
            ForeColor = Ui.Text;
            DoubleBuffered = true;
            KeyPreview = true;

            BuildUi();
            LoadControls();

            _engine = new MacroEngine(_cfg);
            AttachEngineEvents();
            RefreshStatus();
            _engine.Start();

            bool admin = IsAdmin();
            _adminText.Text = admin ? "ADMIN" : "USER";
            _adminText.ForeColor = admin ? Ui.Green : Ui.Muted;
            Logger.Write("START v2.2 NATIVE admin=" + admin +
                         " trig=" + _cfg.TriggerKey + " sel=" + _cfg.SelectKey +
                         " pick=" + _cfg.PickKey);

            if (!NativeInput.KeyboardInstalled || !NativeInput.MouseInstalled)
            {
                _eventText.Text = "ERROR: no se pudieron instalar los hooks";
                Logger.Write("ERROR hooks keyboard=" + NativeInput.KeyboardInstalled +
                             " mouse=" + NativeInput.MouseInstalled);
            }

            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "/selftest", StringComparison.OrdinalIgnoreCase))
                {
                    System.Threading.Timer t = new System.Threading.Timer(
                        delegate(object state) { _engine.ManualTrigger(); }, null, 1000, System.Threading.Timeout.Infinite);
                    break;
                }
            }
        }

        private void BuildUi()
        {
            RoundedPanel sidebar = new RoundedPanel(Ui.Sidebar, Color.FromArgb(5, 12, 14), Ui.Border, 0);
            sidebar.Location = new Point(0, 0);
            sidebar.Size = new Size(220, 720);
            sidebar.MouseDown += HeaderMouseDown;
            Controls.Add(sidebar);

            Controls.Add(Ui.MakeLabel("XYRON", 24, 24, 170, 34, 21, Ui.Cyan, true));
            Controls.Add(Ui.MakeLabel("T E C H N O L O G I E S", 25, 58, 180, 16, 7.5f, Ui.Muted, true));
            Controls.Add(Ui.MakeLabel("NEXT GEN MACRO ENGINE", 25, 86, 180, 14, 7f, Color.FromArgb(77, 109, 116)));

            AddNav("P A N E L", 140, true);
            AddNav("M A C R O S", 186, false);
            AddNav("P E R F I L E S", 232, false);
            AddNav("A J U S T E S", 278, false);
            Controls.Add(Ui.MakeLabel("18 PROFILES", 25, 338, 170, 14, 8f, Ui.Green, true));
            Controls.Add(Ui.MakeLabel("WILD MACROS  ·  SETTINGS", 25, 360, 180, 14, 7.5f, Ui.Muted));
            Controls.Add(Ui.MakeLabel("v2.2  ·  NATIVE BUILD", 25, 676, 180, 16, 8f, Ui.Muted));

            _header = new RoundedPanel(Color.FromArgb(9, 20, 24), Color.FromArgb(7, 16, 19), Ui.Border, 0);
            _header.Location = new Point(220, 0);
            _header.Size = new Size(900, 100);
            _header.MouseDown += HeaderMouseDown;
            Controls.Add(_header);

            _title = Ui.MakeLabel("EDIT PULSE", 250, 18, 520, 36, 27, Ui.Text, true);
            _subtitle = Ui.MakeLabel("High-speed Fortnite tile edit macro  ·  pico → E → P",
                250, 60, 560, 18, 9.5f, Ui.Cyan);
            Controls.Add(_title);
            Controls.Add(_subtitle);

            RoundedPanel pill = new RoundedPanel(Color.FromArgb(14, 36, 25), Color.FromArgb(10, 28, 20), Ui.Green, 16);
            pill.Location = new Point(778, 31);
            pill.Size = new Size(234, 38);
            Controls.Add(pill);
            Controls.Add(Ui.MakeLabel("●", 792, 37, 18, 24, 11, Ui.Green, true));
            _statusText = Ui.MakeLabel("MACROS ACTIVE", 812, 38, 150, 20, 10, Ui.Green, true);
            _adminText = Ui.MakeLabel("ADMIN", 964, 38, 42, 20, 8, Ui.Green, true);
            Controls.Add(_statusText);
            Controls.Add(_adminText);

            System.Windows.Forms.Button minBtn = Ui.MakeButton("—", 1026, 31, 34, 34, Color.FromArgb(18, 36, 40), Ui.Muted, 12, false);
            System.Windows.Forms.Button closeBtn = Ui.MakeButton("×", 1066, 31, 34, 34, Color.FromArgb(53, 25, 31), Ui.Red, 13, true);
            minBtn.Click += delegate(object s, EventArgs e) { WindowState = FormWindowState.Minimized; };
            closeBtn.Click += delegate(object s, EventArgs e) { ExitApplication(); };
            Controls.Add(minBtn);
            Controls.Add(closeBtn);

            string[] statTitles = { "TRIGGER", "SELECT", "PICKAXE", "DELAY", "EVENTS" };
            int[] xs = { 244, 416, 588, 760, 932 };
            for (int i = 0; i < statTitles.Length; i++)
            {
                RoundedPanel card = new RoundedPanel(Ui.Card, Color.FromArgb(8, 17, 20), Ui.Border, 12);
                card.Location = new Point(xs[i], 116);
                card.Size = new Size(160, 92);
                Controls.Add(card);
                Controls.Add(Ui.MakeLabel(statTitles[i], xs[i] + 16, 130, 128, 14, 7.5f, Ui.Muted, true));
            }
            _statTrigger = Ui.MakeLabel("E", xs[0] + 16, 154, 128, 32, 20, Ui.Cyan, true);
            _statSelect = Ui.MakeLabel("P", xs[1] + 16, 154, 128, 32, 20, Ui.Cyan, true);
            _statPick = Ui.MakeLabel("MButton", xs[2] + 16, 158, 128, 26, 13, Ui.Text, true);
            _statDelay = Ui.MakeLabel("1 ms", xs[3] + 16, 158, 128, 26, 13, Ui.Text, true);
            _statEvents = Ui.MakeLabel("0", xs[4] + 16, 154, 128, 32, 20, Ui.Green, true);
            Controls.Add(_statTrigger);
            Controls.Add(_statSelect);
            Controls.Add(_statPick);
            Controls.Add(_statDelay);
            Controls.Add(_statEvents);

            RoundedPanel main = new RoundedPanel(Ui.Card, Color.FromArgb(8, 17, 20), Ui.Border, 16);
            main.Location = new Point(244, 224);
            main.Size = new Size(852, 320);
            Controls.Add(main);
            Controls.Add(Ui.MakeLabel("SINGLE EDIT MACRO", 268, 242, 400, 24, 15, Ui.Text, true));
            Controls.Add(Ui.MakeLabel("Pico → E mantenida → P mantenida hasta soltar E", 268, 268, 560, 16, 9f, Ui.Muted));

            Controls.Add(Ui.MakeLabel("IN-GAME EDIT / TRIGGER", 268, 296, 250, 14, 7.5f, Ui.Muted, true));
            Controls.Add(Ui.MakeLabel("SELECT KEY", 542, 296, 250, 14, 7.5f, Ui.Muted, true));
            Controls.Add(Ui.MakeLabel("PICKAXE BUTTON", 816, 296, 250, 14, 7.5f, Ui.Muted, true));
            _triggerBtn = Ui.MakeButton("E  ·  CAMBIAR", 268, 314, 250, 38, Ui.Field, Ui.Cyan, 10, true);
            _selectBtn = Ui.MakeButton("P  ·  CAMBIAR", 542, 314, 250, 38, Ui.Field, Ui.Cyan, 10, true);
            _pickCombo = Ui.MakeCombo(PickLabels, 0, 816, 314, 250, 38);
            _triggerBtn.Click += TriggerCaptureClick;
            _selectBtn.Click += SelectCaptureClick;
            Controls.Add(_triggerBtn);
            Controls.Add(_selectBtn);
            Controls.Add(_pickCombo);

            Controls.Add(Ui.MakeLabel("ESPERA (ms)", 268, 368, 250, 14, 7.5f, Ui.Muted, true));
            Controls.Add(Ui.MakeLabel("CLIC PICO (ms)", 542, 368, 250, 14, 7.5f, Ui.Muted, true));
            Controls.Add(Ui.MakeLabel("SUELTO SEGURO (ms)", 816, 368, 250, 14, 7.5f, Ui.Muted, true));
            _delayNum = Ui.MakeNumeric(1, 268, 386, 250, 38);
            _holdNum = Ui.MakeNumeric(1, 542, 386, 250, 38);
            _maxNum = Ui.MakeNumeric(2000, 816, 386, 250, 38);
            Controls.Add(_delayNum);
            Controls.Add(_holdNum);
            Controls.Add(_maxNum);

            Controls.Add(Ui.MakeLabel("ORDEN", 268, 440, 250, 14, 7.5f, Ui.Muted, true));
            Controls.Add(Ui.MakeLabel("ENVÍO", 542, 440, 250, 14, 7.5f, Ui.Muted, true));
            Controls.Add(Ui.MakeLabel("ESTADO", 816, 440, 250, 14, 7.5f, Ui.Muted, true));
            _orderCombo = Ui.MakeCombo(OrderLabels, 0, 268, 458, 250, 38);
            TextBox send = new TextBox();
            send.Text = "SendInput (nativo)";
            send.Location = new Point(542, 458);
            send.Size = new Size(250, 38);
            send.ReadOnly = true;
            send.BackColor = Ui.Field;
            send.ForeColor = Ui.Text;
            send.Font = Ui.Font(9f, true);
            send.TextAlign = HorizontalAlignment.Center;
            Controls.Add(send);
            _stateText = Ui.MakeLabel("LISTO", 816, 458, 250, 38, 11, Ui.Green, true);
            Controls.Add(_orderCombo);
            Controls.Add(_stateText);

            _enabledToggle = new ToggleSwitch(true);
            _enabledToggle.Location = new Point(270, 512);
            _onlyToggle = new ToggleSwitch(true);
            _onlyToggle.Location = new Point(560, 512);
            Controls.Add(_enabledToggle);
            Controls.Add(_onlyToggle);
            Controls.Add(Ui.MakeLabel("MACRO ACTIVE", 332, 516, 180, 20, 9f, Ui.Text, true));
            Controls.Add(Ui.MakeLabel("SOLO EN FORTNITE", 622, 516, 200, 20, 9f, Ui.Text, true));

            RoundedPanel bottom = new RoundedPanel(Ui.CardAlt, Color.FromArgb(8, 17, 20), Ui.Border, 16);
            bottom.Location = new Point(244, 560);
            bottom.Size = new Size(852, 132);
            Controls.Add(bottom);

            System.Windows.Forms.Button apply = Ui.MakeButton("APLICAR", 268, 588, 118, 38, Ui.Green, Ui.Bg, 9, true);
            System.Windows.Forms.Button reset = Ui.MakeButton("RESTABLECER", 394, 588, 140, 38, Color.FromArgb(19, 40, 45), Ui.Cyan, 9, true);
            System.Windows.Forms.Button test = Ui.MakeButton("PROBAR", 542, 588, 110, 38, Color.FromArgb(19, 40, 45), Ui.Cyan, 9, true);
            _hideBtn = Ui.MakeButton("OCULTAR", 660, 588, 110, 38, Color.FromArgb(19, 40, 45), Ui.Text, 9, true);
            System.Windows.Forms.Button elevate = Ui.MakeButton("ELEVAR", 778, 588, 110, 38, Color.FromArgb(19, 40, 45), Ui.Text, 9, true);
            System.Windows.Forms.Button exitBtn = Ui.MakeButton("SALIR", 896, 588, 176, 38, Color.FromArgb(53, 25, 31), Ui.Red, 9, true);
            apply.Click += delegate(object s, EventArgs e) { ApplyControls(); };
            reset.Click += delegate(object s, EventArgs e) { ResetControls(); };
            test.Click += delegate(object s, EventArgs e) { _engine.TestSequence(); };
            _hideBtn.Click += delegate(object s, EventArgs e) { HideToTray(); };
            elevate.Click += delegate(object s, EventArgs e) { Elevate(); };
            exitBtn.Click += delegate(object s, EventArgs e) { ExitApplication(); };
            Controls.Add(apply);
            Controls.Add(reset);
            Controls.Add(test);
            Controls.Add(_hideBtn);
            Controls.Add(elevate);
            Controls.Add(exitBtn);

            _eventText = Ui.MakeLabel("Listo. Pulsa E en Fortnite para iniciar.", 268, 640, 720, 20, 9f, Ui.Muted);
            Controls.Add(_eventText);
            System.Windows.Forms.Label logLink = Ui.MakeLabel("ABRIR LOG", 996, 640, 74, 20, 8, Ui.Cyan, true);
            logLink.Cursor = Cursors.Hand;
            logLink.Click += delegate(object s, EventArgs e) { OpenLog(); };
            Controls.Add(logLink);

            Controls.Add(Ui.MakeLabel("XYRON EDIT PULSE  ·  NO AUTOHOTKEY  ·  CTRL+ALT+Q SALE", 244, 700, 600, 14, 7f, Color.FromArgb(63, 90, 96)));

            _tray = new NotifyIcon();
            _tray.Icon = SystemIcons.Application;
            _tray.Text = "Xyron E-Pulse Native";
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Mostrar", null, delegate(object s, EventArgs e) { ShowFromTray(); });
            menu.Items.Add("Salir", null, delegate(object s, EventArgs e) { ExitApplication(); });
            _tray.ContextMenuStrip = menu;
            _tray.DoubleClick += delegate(object s, EventArgs e) { ShowFromTray(); };
            _tray.Visible = true;

            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape && _engine != null && _engine.Capturing)
                    _engine.CancelCapture();
            };

            // En WinForms el índice 0 está delante: envía los fondos detrás de los textos.
            List<Control> panels = new List<Control>();
            foreach (Control c in Controls)
                if (c is RoundedPanel) panels.Add(c);
            for (int i = panels.Count - 1; i >= 0; i--)
                panels[i].SendToBack();
        }

        private void AddNav(string text, int y, bool active)
        {
            System.Windows.Forms.Button b = new System.Windows.Forms.Button();
            b.Text = text;
            b.Location = new Point(14, y);
            b.Size = new Size(192, 36);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = active ? Color.FromArgb(20, 48, 42) : Color.Transparent;
            b.ForeColor = active ? Ui.Green : Ui.Muted;
            b.Font = Ui.Font(9f, active);
            b.TextAlign = ContentAlignment.MiddleLeft;
            b.Padding = new Padding(14, 0, 0, 0);
            b.Cursor = Cursors.Hand;
            Controls.Add(b);
        }

        private void HeaderMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            ReleaseCapture();
            SendMessage(Handle, 0x00A1, new IntPtr(2), IntPtr.Zero);
        }

        private void AttachEngineEvents()
        {
            _engine.StateChanged += delegate { UiInvoke(RefreshStatus); };
            _engine.EventMessage += delegate(string text) { UiInvoke(delegate { _eventText.Text = text; }); };
            _engine.CaptureFinished += delegate(string target, string token)
            {
                UiInvoke(delegate
                {
                    if (target == "trigger") _cfg.TriggerKey = token;
                    else if (target == "select") _cfg.SelectKey = token;
                    _cfg.Save();
                    _engine.SetConfig(_cfg);
                    LoadControls();
                    RefreshStatus();
                    _eventText.Text = "Capturado: " + DisplayToken(token);
                });
            };
            _engine.CaptureCancelled += delegate
            {
                UiInvoke(delegate
                {
                    LoadControls();
                    _eventText.Text = "Captura cancelada";
                });
            };
            _engine.ExitRequested += ExitApplication;
        }

        private void UiInvoke(Action action)
        {
            if (InvokeRequired) BeginInvoke(action);
            else action();
        }

        private void LoadControls()
        {
            _loading = true;
            _triggerBtn.Text = DisplayToken(_cfg.TriggerKey) + "  ·  CAMBIAR";
            _selectBtn.Text = DisplayToken(_cfg.SelectKey) + "  ·  CAMBIAR";
            _pickCombo.SelectedIndex = IndexOfToken(PickTokens, _cfg.PickKey);
            _orderCombo.SelectedIndex = _cfg.Order == 2 ? 1 : 0;
            _delayNum.Value = _cfg.DelayMs;
            _holdNum.Value = _cfg.PulseHoldMs;
            _maxNum.Value = _cfg.MaxHoldMs;
            _enabledToggle.Value = _cfg.Enabled;
            _onlyToggle.Value = _cfg.OnlyFortnite;
            _loading = false;
            RefreshStatus();
        }

        private static int IndexOfToken(string[] tokens, string token)
        {
            string n = NativeInput.NormalizeToken(token).ToLowerInvariant();
            for (int i = 0; i < tokens.Length; i++)
                if (string.Equals(tokens[i].ToLowerInvariant(), n, StringComparison.OrdinalIgnoreCase)) return i;
            return 0;
        }

        private void ApplyControls()
        {
            if (_loading) return;
            _cfg.Enabled = _enabledToggle.Value;
            _cfg.OnlyFortnite = _onlyToggle.Value;
            _cfg.TriggerKey = NativeInput.NormalizeToken(_cfg.TriggerKey);
            _cfg.SelectKey = NativeInput.NormalizeToken(_cfg.SelectKey);
            int pick = _pickCombo.SelectedIndex;
            _cfg.PickKey = (pick >= 0 && pick < PickTokens.Length) ? PickTokens[pick] : "MButton";
            _cfg.DelayMs = (int)_delayNum.Value;
            _cfg.PulseHoldMs = (int)_holdNum.Value;
            _cfg.MaxHoldMs = Math.Max(50, (int)_maxNum.Value);
            _cfg.Order = _orderCombo.SelectedIndex == 1 ? 2 : 1;
            _cfg.Save();
            _engine.SetConfig(_cfg);
            RefreshStatus();
            _eventText.Text = "Aplicado. " + DescribeSequence();
        }

        private void ResetControls()
        {
            _cfg = new MacroConfig();
            _cfg.Save();
            _engine.SetConfig(_cfg);
            LoadControls();
            _eventText.Text = "Valores restablecidos";
        }

        private void RefreshStatus()
        {
            if (_engine == null) return;
            _statusText.Text = _cfg.Enabled ? "MACROS ACTIVE" : "MACROS PAUSED";
            _statusText.ForeColor = _cfg.Enabled ? Ui.Green : Ui.Red;
            _stateText.Text = _engine.SelectHeld ? "P MANTENIDA" :
                              (_engine.TriggerHeld ? "E MANTENIDA" :
                              (_engine.Capturing ? "CAPTURANDO…" : "LISTO"));
            _stateText.ForeColor = _engine.Capturing ? Ui.Cyan :
                                   (_engine.SelectHeld || _engine.TriggerHeld ? Ui.Green : Ui.Text);
            _statTrigger.Text = DisplayToken(_cfg.TriggerKey);
            _statSelect.Text = DisplayToken(_cfg.SelectKey);
            _statPick.Text = DisplayToken(_cfg.PickKey);
            _statDelay.Text = _cfg.DelayMs + " ms";
            _statEvents.Text = _engine.FireCount.ToString();
            _triggerBtn.Text = DisplayToken(_cfg.TriggerKey) + "  ·  CAMBIAR";
            _selectBtn.Text = DisplayToken(_cfg.SelectKey) + "  ·  CAMBIAR";
        }

        private string DescribeSequence()
        {
            return _cfg.Order == 1
                ? "Pico → E mantenida → P mantenida"
                : "Pico → E tap → P mantenida";
        }

        private void TriggerCaptureClick(object sender, EventArgs e)
        {
            if (_engine.Capturing) _engine.CancelCapture();
            else _engine.BeginCapture("trigger");
        }

        private void SelectCaptureClick(object sender, EventArgs e)
        {
            if (_engine.Capturing) _engine.CancelCapture();
            else _engine.BeginCapture("select");
        }

        private static string DisplayToken(string token)
        {
            string n = NativeInput.NormalizeToken(token).ToLowerInvariant();
            switch (n)
            {
                case "lbutton": return "LMB";
                case "rbutton": return "RMB";
                case "mbutton": return "MMB";
                case "xbutton1": return "MOUSE 4";
                case "xbutton2": return "MOUSE 5";
                case "wheelup": return "WHEEL UP";
                case "wheeldown": return "WHEEL DOWN";
                case "none": return "NINGUNO";
                case "space": return "SPACE";
                case "enter": return "ENTER";
                case "esc": return "ESC";
                default: return n.ToUpperInvariant();
            }
        }

        private void HideToTray()
        {
            Hide();
            _tray.ShowBalloonTip(1500, "Xyron E-Pulse", "Oculto en la bandeja.", ToolTipIcon.Info);
        }

        private void ShowFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            BringToFront();
        }

        private void OpenLog()
        {
            try
            {
                if (System.IO.File.Exists(Logger.Path)) Process.Start("notepad.exe", Logger.Path);
                else MessageBox.Show("Sin eventos todavía.", "Xyron E-Pulse", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Xyron E-Pulse", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static bool IsAdmin()
        {
            try
            {
                WindowsIdentity identity = WindowsIdentity.GetCurrent();
                WindowsPrincipal principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }

        private void Elevate()
        {
            if (IsAdmin()) return;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = Application.ExecutablePath;
                psi.Verb = "runas";
                Process.Start(psi);
                ExitApplication();
            }
            catch
            {
            }
        }

        private void ExitApplication()
        {
            UiInvoke(delegate
            {
                try
                {
                    if (_engine != null) _engine.Dispose();
                    if (_tray != null) _tray.Visible = false;
                }
                finally
                {
                    Application.Exit();
                }
            });
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Ui.Round(this, 18);
            NativeInput.SetMainWindow(Handle);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_engine != null) _engine.Dispose();
            if (_tray != null) _tray.Visible = false;
            base.OnFormClosing(e);
        }
    }
}
