using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace XyronEPulseNative
{
    internal class MainForm : Form
    {
        private const int SidebarWidth = 264;
        private const int HeaderHeight = 100;
        private const int WindowWidth = 1480;
        private const int WindowHeight = 920;

        private static readonly string[] PickTokens = { "MButton", "LButton", "RButton", "XButton1", "XButton2", "none" };

        private MacroConfig _cfg;
        private MacroEngine _engine;
        private KeyWebService _web;
        private NotifyIcon _tray;
        private Icon _appIcon;
        private bool _isAdmin;
        private bool _loading;
        private bool _keyDownAttached;
        private bool _startHidden;
        private bool _exitRequested;
        private bool _testMode;
        private string _language = "es";
        private string _section = "PANEL";

        private readonly List<NavItem> _navItems = new List<NavItem>();
        private readonly Dictionary<string, Panel> _sections = new Dictionary<string, Panel>();
        private readonly List<StarSurface> _surfaces = new List<StarSurface>();

        private Panel _content;
        private Label _sectionTitle;
        private Label _sectionSubtitle;
        private StatusPill _statusPill;
        private LanguageSeg _languageSeg;

        private Panel _panelSection;
        private Panel _serviceSection;
        private Panel _macrosSection;
        private Panel _autoBuildSection;
        private Panel _autoPickaxeSection;
        private Panel _profilesSection;
        private Panel _settingsSection;

        private StatusPill _webPill;
        private Label _webHint;
        private Label _webPublic;
        private Label _webLocal;
        private Label _keyStatus;
        private Label _keyExpiry;
        private TextBox _keyBox;
        private TextBox _monetizedBox;
        private ModernToggle _serviceRequiredToggle;
        private ModernToggle _autoWebToggle;
        private ModernToggle _startupToggle;
        private Timer _webOpenTimer;

        private StatCard _statTrigger;
        private StatCard _statSelect;
        private StatCard _statPick;
        private StatCard _statDelay;
        private StatCard _statEvents;
        private Label _heroState;
        private Label _eventText;
        private Label _macroEventText;
        private Label _stateText;
        private Label _delayValue;
        private Label _autoDelayValue;
        private Label _macroSummary;
        private FlowStrip _macrosFlow;
        private Label _logPreview;
        private Label _autoBuildStatus;

        private KeyTile _triggerTile;
        private KeyTile _selectTile;
        private KeyTile _pickTile;
        private KeyTile _wallTile;
        private KeyTile _floorTile;
        private KeyTile _roofTile;
        private KeyTile _rampTile;
        private KeyTile _autoClickTile;

        private NeonSlider _delaySlider;
        private NeonSlider _autoDelaySlider;
        private StarCombo _orderCombo;
        private StarCombo _pickCombo;
        private Stepper _holdStepper;
        private Stepper _repeatStepper;

        private ModernToggle _enabledToggle;
        private ModernToggle _onlyToggle;
        private ModernToggle _autoPickaxeToggle;
        private ModernToggle _autoBuildToggle;

        private Label _settingsMacro;
        private Label _settingsFortnite;
        private Label _settingsPick;
        private Label _settingsBuild;
        private Label _settingsSend;

        private Timer _animTimer;
        private int _anim;

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        public MainForm(string[] args)
        {
            _cfg = MacroConfig.Load();
            _language = _cfg.Language;
            _isAdmin = IsAdmin();
            _testMode = Path.GetFileNameWithoutExtension(Application.ExecutablePath)
                .IndexOf("_test", StringComparison.OrdinalIgnoreCase) >= 0;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "/tray", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(args[i], "/ensure", StringComparison.OrdinalIgnoreCase))
                    _startHidden = true;
            }

            Text = "StarMacrosNovaKey";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(WindowWidth, WindowHeight);
            MinimumSize = Size;
            MaximumSize = Size;
            BackColor = Ui.Black;
            ForeColor = Ui.Text;
            DoubleBuffered = true;
            KeyPreview = true;

            BuildUi();
            _engine = new MacroEngine(_cfg);
            _engine.License.Changed += delegate { UiInvoke(RefreshStatus); };
            AttachEngineEvents();
            _engine.Start();
            _web = new KeyWebService(_cfg.MonetizedUrl);
            _web.Changed += delegate { UiInvoke(RefreshStatus); };
            LoadControls();
            ShowSection("PANEL");

            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] != null && args[i].StartsWith("/section=", StringComparison.OrdinalIgnoreCase))
                {
                    ShowSection(args[i].Substring("/section=".Length).ToUpperInvariant());
                }
                else if (string.Equals(args[i], "/uitest", StringComparison.OrdinalIgnoreCase))
                {
                    TopMost = true;
                }
            }

            Logger.Write("START v7.0 StarMacrosNovaKey admin=" + _isAdmin +
                         " trig=" + _cfg.TriggerKey + " sel=" + _cfg.SelectKey +
                         " autoPick=" + _cfg.AutoPickaxeEnabled + " pick=" + _cfg.PickKey +
                         " autobuild=" + _cfg.AutoBuildEnabled +
                         " web=" + _cfg.AutoWebService + " windowsStart=" + _cfg.StartWithWindows);

            if (!NativeInput.KeyboardInstalled || !NativeInput.MouseInstalled)
            {
                _eventText.Text = "ERROR: no se pudieron instalar los hooks";
                Logger.Write("ERROR hooks keyboard=" + NativeInput.KeyboardInstalled +
                             " mouse=" + NativeInput.MouseInstalled);
            }

            if (_cfg.AutoWebService)
                _web.EnsureStarted();
            SyncWindowsStart();

            _animTimer = new Timer();
            _animTimer.Interval = 45;
            _animTimer.Tick += delegate { AnimationTick(); };
            _animTimer.Start();

            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "/selftest", StringComparison.OrdinalIgnoreCase))
                {
                    System.Threading.Timer t = new System.Threading.Timer(
                        delegate { _engine.ManualTrigger(); }, null, 1000, System.Threading.Timeout.Infinite);
                    break;
                }
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_startHidden)
            {
                Hide();
                Logger.Write("START hidden in tray");
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x20000;
                return cp;
            }
        }

        private string L(string es, string en)
        {
            return _language == "en" ? en : es;
        }

        private bool En
        {
            get { return _language == "en"; }
        }

        private void BuildUi()
        {
            BuildSidebar();
            BuildHeader();

            _content = new Panel();
            _content.Location = new Point(SidebarWidth, HeaderHeight);
            _content.Size = new Size(WindowWidth - SidebarWidth, WindowHeight - HeaderHeight);
            _content.BackColor = Ui.Bg;
            _content.AutoScroll = true;
            _content.HorizontalScroll.Enabled = false;
            Controls.Add(_content);

            BuildPanelSection();
            BuildServiceSection();
            BuildMacrosSection();
            BuildAutoBuildSection();
            BuildAutoPickaxeSection();
            BuildProfilesSection();
            BuildSettingsSection();

            if (_tray == null)
            {
                _tray = new NotifyIcon();
                _tray.Text = "StarMacrosNovaKey";
                _tray.DoubleClick += delegate { ShowFromTray(); };
                _tray.Visible = true;
            }
            if (_tray.ContextMenuStrip != null) _tray.ContextMenuStrip.Dispose();
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add(L("Mostrar", "Show"), null, delegate { ShowFromTray(); });
            menu.Items.Add(L("Abrir web", "Open web"), null, delegate { OpenWeb(); });
            menu.Items.Add(L("Copiar enlace", "Copy link"), null, delegate { CopyWebLink(); });
            menu.Items.Add(L("Salir (la web sigue)", "Exit (site stays)"), null, delegate { ExitApplication(); });
            _tray.ContextMenuStrip = menu;
            _tray.Icon = _appIcon;

            if (!_keyDownAttached)
            {
                _keyDownAttached = true;
                KeyDown += delegate(object s, KeyEventArgs e)
                {
                    if (e.KeyCode == Keys.Escape && _engine != null && _engine.Capturing)
                        _engine.CancelCapture();
                };
            }
        }

        private void BuildSidebar()
        {
            StarSurface side = new StarSurface(SurfaceStyle.Sidebar, 22);
            side.Location = new Point(0, 0);
            side.Size = new Size(SidebarWidth, WindowHeight);
            side.MouseDown += HeaderMouseDown;
            Controls.Add(side);
            _surfaces.Add(side);

            _appIcon = LoadAppIcon();
            Icon = _appIcon;

            PictureBox logo = new PictureBox();
            logo.Location = new Point(26, 24);
            logo.Size = new Size(54, 54);
            logo.SizeMode = PictureBoxSizeMode.Zoom;
            logo.BackColor = Color.Transparent;
            logo.Image = LoadAppImage();
            side.Controls.Add(logo);

            AddDisplay(side, "STAR", 94, 20, 150, 34, 21f, Ui.Yellow);
            AddDisplay(side, "MACROS", 96, 51, 150, 22, 10.5f, Ui.Text);
            AddLabel(side, "N O V A   K E Y   //   v7", 96, 76, 160, 14, 6.8f, Ui.Dim, true);

            Panel hair = new Panel();
            hair.Location = new Point(24, 112);
            hair.Size = new Size(216, 1);
            hair.BackColor = Color.FromArgb(38, Ui.Yellow);
            side.Controls.Add(hair);

            AddNav(side, L("PANEL", "DASHBOARD"), "PANEL", 0, "01", 136);
            AddNav(side, L("SERVICIO", "SERVICE"), "SERVICIO", 6, "02", 180);
            AddNav(side, "MACROS", "MACROS", 1, "03", 224);
            AddNav(side, "AUTOBUILD", "AUTOBUILD", 2, "04", 268);
            AddNav(side, "AUTO PICKAXE", "AUTOPICKAXE", 3, "05", 312);
            AddNav(side, L("PERFILES", "PROFILES"), "PERFILES", 4, "06", 356);
            AddNav(side, L("AJUSTES", "SETTINGS"), "AJUSTES", 5, "07", 400);

            AddLabel(side, "R U N T I M E", 24, 452, 216, 14, 7f, Ui.Muted, true);

            GlowCard runtime = new GlowCard(Color.FromArgb(18, 18, 17), Color.FromArgb(8, 8, 8), Ui.Border, 13);
            runtime.Location = new Point(18, 474);
            runtime.Size = new Size(228, 130);
            side.Controls.Add(runtime);

            AddLabel(runtime, L("MOTOR", "ENGINE"), 18, 16, 190, 14, 6.8f, Ui.Muted, true);
            AddDisplay(runtime, "STAR ENGINE", 18, 34, 194, 24, 11.5f, Ui.Yellow);
            AddLabel(runtime, "SendInput  ·  native", 18, 62, 194, 16, 8f, Ui.Text);
            AddLabel(runtime, "Low latency  ·  no AHK", 18, 82, 194, 16, 7.2f, Ui.Dim);
            AddLabel(runtime, _isAdmin ? "ADMIN ACCESS" : "USER MODE", 18, 104, 194, 14, 6.8f, Ui.YellowDeep, true);

            AddDisplay(side, "MADE BY ALEKZ", 24, 618, 216, 20, 9.2f, Ui.YellowBright);

            StarButton discord = new StarButton("DISCORD");
            discord.Accent = Ui.Yellow;
            discord.Filled = false;
            discord.TextSize = 8.6f;
            discord.Location = new Point(18, 646);
            discord.Size = new Size(228, 42);
            discord.Click += delegate { OpenExternal("https://discord.gg/GZPgQEV6Q"); };
            side.Controls.Add(discord);
            AddLabel(side, "discord.gg/GZPgQEV6Q", 24, 692, 216, 14, 6.6f, Ui.Dim);

            GlowCard warning = new GlowCard(Color.FromArgb(19, 17, 9), Color.FromArgb(9, 9, 8), Ui.Yellow, 12);
            warning.Location = new Point(18, 720);
            warning.Size = new Size(228, 112);
            warning.TechCorners = false;
            side.Controls.Add(warning);
            AddLabel(warning, L("AVISO", "NOTICE"), 16, 14, 196, 14, 7f, Ui.Yellow, true);
            AddLabel(warning, L("Usar macros puede infringir las normas del juego. Úsalo bajo tu responsabilidad.",
                               "Using macros may violate the game's rules. Use at your own risk."),
                16, 34, 196, 66, 7.1f, Ui.Muted);

            AddLabel(side, "STAR ENGINE  ©  2026  ·  v7.0", 24, 884, 216, 16, 6.6f, Ui.Dim, true);
        }

        private void AddNav(Control parent, string text, string section, int glyph, string index, int y)
        {
            NavItem item = new NavItem(text, section, glyph, index);
            item.Location = new Point(14, y);
            item.Size = new Size(SidebarWidth - 28, 44);
            item.Click += delegate { ShowSection(section); };
            parent.Controls.Add(item);
            _navItems.Add(item);
        }

        private void BuildHeader()
        {
            StarSurface header = new StarSurface(SurfaceStyle.Header, 0);
            header.Location = new Point(SidebarWidth, 0);
            header.Size = new Size(WindowWidth - SidebarWidth, HeaderHeight);
            header.MouseDown += HeaderMouseDown;
            Controls.Add(header);
            _surfaces.Add(header);

            _sectionTitle = AddDisplay(header, "STAR MACROS", 32, 20, 680, 36, 21f, Ui.Text);
            _sectionSubtitle = AddLabel(header, "", 34, 58, 680, 18, 8.8f, Ui.Muted);

            _languageSeg = new LanguageSeg();
            _languageSeg.Location = new Point(724, 32);
            _languageSeg.Size = new Size(104, 36);
            _languageSeg.Selected = En ? 1 : 0;
            _languageSeg.SelectionChanged += delegate
            {
                if (_loading) return;
                int selected = _languageSeg.Selected;
                BeginInvoke((MethodInvoker)delegate { SetLanguage(selected == 1 ? "en" : "es"); });
            };
            header.Controls.Add(_languageSeg);

            _statusPill = new StatusPill();
            _statusPill.Location = new Point(840, 28);
            _statusPill.Size = new Size(240, 44);
            _statusPill.Role = _isAdmin ? "ADMIN" : "USER";
            _statusPill.Caption = _cfg.Enabled ? "MACROS ACTIVE" : "MACROS PAUSED";
            _statusPill.Online = _cfg.Enabled;
            header.Controls.Add(_statusPill);

            StarButton minBtn = new StarButton("—");
            minBtn.TextSize = 11f;
            minBtn.Filled = false;
            minBtn.Location = new Point(1096, 30);
            minBtn.Size = new Size(42, 40);
            minBtn.Click += delegate { WindowState = FormWindowState.Minimized; };
            header.Controls.Add(minBtn);

            StarButton closeBtn = new StarButton("×");
            closeBtn.TextSize = 14f;
            closeBtn.Filled = false;
            closeBtn.Location = new Point(1146, 30);
            closeBtn.Size = new Size(42, 40);
            closeBtn.Click += delegate { HideToTray(); };
            header.Controls.Add(closeBtn);
        }

        private Panel NewSection(string key)
        {
            StarSurface surface = new StarSurface(SurfaceStyle.Content, 34);
            surface.Location = new Point(0, 0);
            surface.Size = new Size(_content.ClientSize.Width, _content.ClientSize.Height);
            surface.AutoScroll = true;
            surface.HorizontalScroll.Enabled = false;
            surface.BackColor = Ui.Bg;
            _surfaces.Add(surface);
            _sections[key] = surface;
            _content.Controls.Add(surface);
            return surface;
        }

        private void BuildPanelSection()
        {
            _panelSection = NewSection("PANEL");
            int w = 1164;

            GlowCard hero = MakeCard(26, 22, w, 168, Ui.Yellow);
            _panelSection.Controls.Add(hero);
            AddLabel(hero, "S T A R   E N G I N E   //   D R A G   E D I T   S U I T E", 30, 20, 700, 16, 6.9f, Ui.Muted, true);
            AddDisplay(hero, "DRAG MACRO", 28, 38, 700, 54, 29f, Ui.YellowBright);
            AddLabel(hero, L("Edición instantánea con E y P. Autobuild y auto pickaxe integrados.",
                             "Instant edit with E and P. Autobuild and auto pickaxe built in."),
                30, 98, 640, 22, 9.2f, Ui.Text);

            Panel divider = new Panel();
            divider.Location = new Point(750, 26);
            divider.Size = new Size(1, 112);
            divider.BackColor = Color.FromArgb(45, Ui.Yellow);
            hero.Controls.Add(divider);

            AddLabel(hero, L("ESTADO DEL MOTOR", "ENGINE STATUS"), 780, 24, 300, 14, 6.8f, Ui.Muted, true);
            _heroState = AddDisplay(hero, "LISTO", 778, 40, 330, 40, 21f, Ui.Yellow);
            AddLabel(hero, "NATIVE INPUT  //  SENDINPUT", 780, 82, 330, 14, 6.8f, Ui.Dim, true);

            StarButton test = new StarButton(L("PROBAR", "TEST"));
            test.Filled = false;
            test.TextSize = 8.6f;
            test.Location = new Point(780, 112);
            test.Size = new Size(168, 40);
            test.Click += delegate { if (_engine != null) _engine.TestSequence(); };
            hero.Controls.Add(test);

            StarButton apply = new StarButton(L("APLICAR", "APPLY"));
            apply.Filled = true;
            apply.TextSize = 8.8f;
            apply.Location = new Point(958, 112);
            apply.Size = new Size(174, 40);
            apply.Click += delegate { ApplyFromUi(); };
            hero.Controls.Add(apply);

            int cardW = 222;
            int[] xs = { 26, 261, 496, 731, 966 };
            _statTrigger = AddStatCard(xs[0], 206, cardW, L("DISPARADOR", "TRIGGER"), DisplayToken(_cfg.TriggerKey), 6);
            _statSelect = AddStatCard(xs[1], 206, cardW, L("SELECCIÓN", "SELECT"), DisplayToken(_cfg.SelectKey), 7);
            _statPick = AddStatCard(xs[2], 206, cardW, "PICKAXE", DisplayToken(_cfg.PickKey), 3);
            _statDelay = AddStatCard(xs[3], 206, cardW, "DELAY", _cfg.DelayMs + " ms", 9);
            _statEvents = AddStatCard(xs[4], 206, cardW, "EVENTS", "0", 10);

            GlowCard editor = MakeCard(26, 330, w, 356, Ui.Border);
            _panelSection.Controls.Add(editor);
            AddLabel(editor, "E D I T   S E Q U E N C E", 28, 18, 500, 14, 6.9f, Ui.Muted, true);
            AddDisplay(editor, L("TECLAS Y TEMPORIZACIÓN", "KEYS & TIMING"), 28, 34, 700, 30, 15.5f, Ui.Text);
            AddLabel(editor, L("Haz clic en una tecla para reasignarla al instante.",
                              "Click a key to rebind it instantly."),
                28, 64, 700, 18, 8.6f, Ui.Muted);

            _triggerTile = new KeyTile(L("TRIGGER", "TRIGGER"), DisplayToken(_cfg.TriggerKey), L("CLIC PARA CAMBIAR", "CLICK TO REBIND"));
            _triggerTile.Accent = Ui.Yellow;
            _triggerTile.Location = new Point(28, 96);
            _triggerTile.Size = new Size(340, 150);
            _triggerTile.Click += TriggerCaptureClick;
            editor.Controls.Add(_triggerTile);

            _selectTile = new KeyTile(L("SELECT", "SELECT"), DisplayToken(_cfg.SelectKey), L("CLIC PARA CAMBIAR", "CLICK TO REBIND"));
            _selectTile.Accent = Ui.YellowBright;
            _selectTile.Location = new Point(382, 96);
            _selectTile.Size = new Size(340, 150);
            _selectTile.Click += SelectCaptureClick;
            editor.Controls.Add(_selectTile);

            AddLabel(editor, "DELAY (MS)", 742, 92, 160, 14, 6.8f, Ui.Muted, true);
            _delayValue = AddDisplay(editor, _cfg.DelayMs + " ms", 1030, 80, 106, 30, 17f, Ui.Yellow);
            _delayValue.TextAlign = ContentAlignment.MiddleRight;
            _delaySlider = new NeonSlider();
            _delaySlider.Minimum = 1;
            _delaySlider.Maximum = 100;
            _delaySlider.Value = _cfg.DelayMs;
            _delaySlider.Location = new Point(742, 112);
            _delaySlider.Size = new Size(394, 32);
            _delaySlider.ValueChanged += delegate { if (!_loading) ApplyControls(); };
            editor.Controls.Add(_delaySlider);
            AddLabel(editor, "1 ms  —  100 ms", 742, 148, 250, 14, 6.8f, Ui.Dim);

            AddLabel(editor, L("ORDEN", "ORDER"), 742, 170, 160, 14, 6.8f, Ui.Muted, true);
            string[] orderLabels = En
                ? new string[] { "AUTO PICKAXE → E hold → P hold", "AUTO PICKAXE → E tap → P hold" }
                : new string[] { "AUTO PICKAXE → E mantenida → P mantenida", "AUTO PICKAXE → E tap → P mantenida" };
            _orderCombo = new StarCombo(orderLabels, _cfg.Order == 2 ? 1 : 0);
            _orderCombo.Location = new Point(742, 190);
            _orderCombo.Size = new Size(394, 36);
            _orderCombo.SelectedIndexChanged += delegate { if (!_loading) ApplyControls(); };
            editor.Controls.Add(_orderCombo);

            AddLabel(editor, L("ESTADO", "STATUS"), 742, 242, 74, 16, 6.8f, Ui.Muted, true);
            _stateText = AddDisplay(editor, L("LISTO", "READY"), 818, 232, 318, 30, 12f, Ui.Yellow);

            Panel sep = new Panel();
            sep.Location = new Point(28, 266);
            sep.Size = new Size(1108, 1);
            sep.BackColor = Color.FromArgb(34, Ui.Yellow);
            editor.Controls.Add(sep);

            _enabledToggle = new ModernToggle(_cfg.Enabled);
            _enabledToggle.Location = new Point(28, 282);
            _enabledToggle.ValueChanged += delegate { if (!_loading) ApplyControls(); };
            editor.Controls.Add(_enabledToggle);
            AddLabel(editor, "MACRO ACTIVE", 126, 282, 260, 18, 9.2f, Ui.Text, true);
            AddLabel(editor, L("Activa o pausa la secuencia global.", "Enable or pause the global sequence."),
                126, 302, 270, 28, 7.5f, Ui.Muted);

            _onlyToggle = new ModernToggle(_cfg.OnlyFortnite);
            _onlyToggle.Location = new Point(430, 282);
            _onlyToggle.ValueChanged += delegate { if (!_loading) ApplyControls(); };
            editor.Controls.Add(_onlyToggle);
            AddLabel(editor, L("SOLO EN FORTNITE", "FORTNITE ONLY"), 528, 282, 260, 18, 9.2f, Ui.Text, true);
            AddLabel(editor, L("Solo responde dentro del juego.", "Only responds inside the game."),
                528, 302, 270, 28, 7.5f, Ui.Muted);

            AddLabel(editor, "SENDINPUT", 900, 284, 220, 16, 7f, Ui.Dim, true);
            AddLabel(editor, L("Nativo  ·  sin AutoHotkey", "Native  ·  no AutoHotkey"),
                900, 304, 220, 18, 7.6f, Ui.Muted);

            GlowCard actions = MakeCard(26, 702, w, 76, Ui.Border);
            _panelSection.Controls.Add(actions);
            StarButton apply2 = new StarButton(L("APLICAR", "APPLY"));
            apply2.Filled = true;
            apply2.TextSize = 8.7f;
            apply2.Location = new Point(22, 16);
            apply2.Size = new Size(150, 44);
            apply2.Click += delegate { ApplyFromUi(); };
            actions.Controls.Add(apply2);

            StarButton test2 = new StarButton(L("PROBAR", "TEST"));
            test2.Filled = false;
            test2.TextSize = 8.7f;
            test2.Location = new Point(184, 16);
            test2.Size = new Size(140, 44);
            test2.Click += delegate { if (_engine != null) _engine.TestSequence(); };
            actions.Controls.Add(test2);

            StarButton reset = new StarButton(L("RESTABLECER", "RESET"));
            reset.Filled = false;
            reset.TextSize = 8.7f;
            reset.Location = new Point(336, 16);
            reset.Size = new Size(150, 44);
            reset.Click += delegate { ResetControls(); };
            actions.Controls.Add(reset);

            StarButton hide = new StarButton(L("OCULTAR", "HIDE"));
            hide.Filled = false;
            hide.TextSize = 8.7f;
            hide.Location = new Point(498, 16);
            hide.Size = new Size(130, 44);
            hide.Click += delegate { HideToTray(); };
            actions.Controls.Add(hide);

            StarButton elevate = new StarButton(L("ELEVAR", "ELEVATE"));
            elevate.Filled = false;
            elevate.TextSize = 8.7f;
            elevate.Location = new Point(640, 16);
            elevate.Size = new Size(130, 44);
            elevate.Click += delegate { Elevate(); };
            actions.Controls.Add(elevate);

            StarButton exit = new StarButton(L("SALIR", "EXIT"));
            exit.Filled = false;
            exit.TextSize = 8.7f;
            exit.Location = new Point(782, 16);
            exit.Size = new Size(120, 44);
            exit.Click += delegate { ExitApplication(); };
            actions.Controls.Add(exit);

            Label version = AddLabel(actions, "NOVA v7.0", 1040, 28, 100, 20, 7.5f, Ui.Dim, true);
            version.TextAlign = ContentAlignment.MiddleRight;

            _eventText = AddLabel(_panelSection, L("Listo. Pulsa E en Fortnite para iniciar.",
                                                   "Ready. Press E in Fortnite to start."),
                28, 788, 980, 20, 8f, Ui.Muted);

            Label logLink = AddLabel(_panelSection, L("ABRIR LOG", "OPEN LOG"), 1050, 788, 120, 20, 7.6f, Ui.YellowBright, true);
            logLink.TextAlign = ContentAlignment.MiddleRight;
            logLink.Cursor = Cursors.Hand;
            logLink.Click += delegate { OpenLog(); };
        }

        private void BuildServiceSection()
        {
            _serviceSection = NewSection("SERVICIO");
            int w = 1164;

            GlowCard hero = MakeCard(26, 22, w, 220, Ui.Yellow);
            _serviceSection.Controls.Add(hero);
            AddLabel(hero, "W E B   K E Y   S E R V I C E", 28, 18, 700, 14, 6.9f, Ui.Muted, true);
            AddDisplay(hero, L("SERVICIO DE CLAVES", "KEY SERVICE"), 28, 34, 700, 36, 21f, Ui.YellowBright);
            AddLabel(hero, L("La web y el túnel se inician solos. No hay que ejecutar ningún .bat.",
                             "The site and tunnel start on their own. No .bat to run."),
                28, 72, 720, 18, 8.6f, Ui.Muted);

            _webPill = new StatusPill();
            _webPill.Location = new Point(790, 26);
            _webPill.Size = new Size(348, 48);
            _webPill.Role = "WEB";
            _webPill.Caption = "DETENIDO";
            _webPill.Online = false;
            hero.Controls.Add(_webPill);
            _webHint = AddLabel(hero, "", 790, 82, 350, 22, 7.2f, Ui.Dim);

            AddLabel(hero, L("ENLACE PÚBLICO", "PUBLIC LINK"), 28, 104, 300, 14, 6.8f, Ui.Muted, true);
            _webPublic = AddMono(hero, L("Se genera al arrancar el túnel…", "Generated when the tunnel starts…"),
                28, 122, 742, 22, 9.2f, Ui.Yellow);
            AddLabel(hero, L("SERVIDOR LOCAL", "LOCAL SERVER"), 28, 152, 300, 14, 6.8f, Ui.Muted, true);
            _webLocal = AddMono(hero, LocalWebUrl(), 28, 170, 742, 22, 9.2f, Ui.Text);

            StarButton open = new StarButton(L("ABRIR WEB", "OPEN WEB"));
            open.Filled = true;
            open.TextSize = 8.3f;
            open.Location = new Point(790, 112);
            open.Size = new Size(168, 42);
            open.Click += delegate { OpenWeb(); };
            hero.Controls.Add(open);

            StarButton copy = new StarButton(L("COPIAR ENLACE", "COPY LINK"));
            copy.Filled = false;
            copy.TextSize = 8.1f;
            copy.Location = new Point(970, 112);
            copy.Size = new Size(168, 42);
            copy.Click += delegate { CopyWebLink(); };
            hero.Controls.Add(copy);

            StarButton restart = new StarButton(L("REINICIAR", "RESTART"));
            restart.Filled = false;
            restart.TextSize = 8.3f;
            restart.Location = new Point(790, 162);
            restart.Size = new Size(168, 42);
            restart.Click += delegate
            {
                if (_web == null) return;
                _web.Restart();
                SetEvent(L("Reiniciando la web…", "Restarting the site…"));
            };
            hero.Controls.Add(restart);

            StarButton stop = new StarButton(L("DETENER", "STOP"));
            stop.Filled = false;
            stop.TextSize = 8.3f;
            stop.Location = new Point(970, 162);
            stop.Size = new Size(168, 42);
            stop.Click += delegate
            {
                if (_web == null) return;
                _web.Stop();
                SetEvent(L("Web detenida. Pulsa ABRIR WEB para arrancarla.", "Site stopped. Press OPEN WEB to start it."));
            };
            hero.Controls.Add(stop);

            GlowCard keyCard = MakeCard(26, 260, w, 318, Ui.Border);
            _serviceSection.Controls.Add(keyCard);
            AddLabel(keyCard, "D A I L Y   A C C E S S", 28, 18, 600, 14, 6.9f, Ui.Muted, true);
            AddDisplay(keyCard, L("CLAVE DIARIA", "DAILY KEY"), 28, 34, 600, 34, 19f, Ui.YellowBright);
            AddLabel(keyCard, L("Pega la clave emitida por la web y verifícala contra el servidor local.",
                                "Paste the key issued by the site and verify it against the local server."),
                28, 70, 740, 18, 8.5f, Ui.Muted);

            _serviceRequiredToggle = new ModernToggle(_cfg.ServiceRequired);
            _serviceRequiredToggle.Location = new Point(1050, 30);
            _serviceRequiredToggle.ValueChanged += delegate { if (!_loading) ApplyControls(); };
            keyCard.Controls.Add(_serviceRequiredToggle);
            AddLabel(keyCard, L("SERVICIO OBLIGATORIO", "SERVICE REQUIRED"), 830, 28, 220, 16, 8.2f, Ui.Text, true);
            AddLabel(keyCard, L("Bloquea el macro sin clave válida.", "Blocks the macro without a valid key."),
                830, 46, 230, 18, 7.2f, Ui.Muted);

            AddLabel(keyCard, L("CLAVE DIARIA (SM-…)", "DAILY KEY (SM-…)"), 28, 94, 500, 14, 6.8f, Ui.Muted, true);
            _keyBox = AddInput(keyCard, _cfg.ServiceKey, 28, 112, 640, 46, 10.6f);
            _keyBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; CheckDailyKey(); }
            };

            StarButton paste = new StarButton(L("PEGAR", "PASTE"));
            paste.Filled = false;
            paste.TextSize = 8.2f;
            paste.Location = new Point(678, 112);
            paste.Size = new Size(76, 46);
            paste.Click += delegate { PasteDailyKey(); };
            keyCard.Controls.Add(paste);

            StarButton check = new StarButton("CHECK KEY");
            check.Filled = true;
            check.TextSize = 8.4f;
            check.Location = new Point(764, 112);
            check.Size = new Size(168, 46);
            check.Click += delegate { CheckDailyKey(); };
            keyCard.Controls.Add(check);

            StarButton get = new StarButton(L("OBTENER CLAVE", "GET KEY"));
            get.Filled = false;
            get.TextSize = 8.3f;
            get.Location = new Point(940, 112);
            get.Size = new Size(196, 46);
            get.Click += delegate { OpenKeyPage(); };
            keyCard.Controls.Add(get);

            _keyStatus = AddDisplay(keyCard, "", 28, 176, 1000, 26, 12.5f, Ui.Yellow);
            _keyExpiry = AddLabel(keyCard, "", 28, 204, 1040, 18, 7.6f, Ui.Muted);

            Panel sep = new Panel();
            sep.Location = new Point(28, 238);
            sep.Size = new Size(1108, 1);
            sep.BackColor = Color.FromArgb(34, Ui.Yellow);
            keyCard.Controls.Add(sep);

            StarButton qr = new StarButton(L("VER QR", "VIEW QR"));
            qr.Filled = false;
            qr.TextSize = 8.2f;
            qr.Location = new Point(28, 252);
            qr.Size = new Size(140, 42);
            qr.Click += delegate { OpenKeyQr(); };
            keyCard.Controls.Add(qr);

            StarButton copyKey = new StarButton(L("COPIAR CLAVE", "COPY KEY"));
            copyKey.Filled = false;
            copyKey.TextSize = 8.2f;
            copyKey.Location = new Point(180, 252);
            copyKey.Size = new Size(170, 42);
            copyKey.Click += delegate { CopyDailyKey(); };
            keyCard.Controls.Add(copyKey);

            StarButton folder = new StarButton(L("ABRIR CARPETA", "OPEN FOLDER"));
            folder.Filled = false;
            folder.TextSize = 8.2f;
            folder.Location = new Point(362, 252);
            folder.Size = new Size(180, 42);
            folder.Click += delegate { OpenKeysFolder(); };
            keyCard.Controls.Add(folder);

            AddLabel(keyCard, L("La clave se guarda en tu perfil y se revalida cada 5 segundos.",
                                "The key is stored in your profile and revalidated every 5 seconds."),
                566, 264, 580, 18, 7.2f, Ui.Dim);

            GlowCard auto = MakeCard(26, 596, w, 244, Ui.Border);
            _serviceSection.Controls.Add(auto);
            AddLabel(auto, "A U T O M A T I O N", 28, 18, 600, 14, 6.9f, Ui.Muted, true);
            AddDisplay(auto, L("ARRANQUE AUTOMÁTICO", "AUTOMATIC START"), 28, 34, 600, 30, 15.5f, Ui.Text);
            AddLabel(auto, L("La web sigue online al cerrar la ventana. Windows reabre Nova sola si se cierra o falla.",
                             "The site stays online when the window closes. Windows reopens Nova automatically if it closes or crashes."),
                28, 64, 1040, 18, 8.2f, Ui.Muted);

            _autoWebToggle = new ModernToggle(_cfg.AutoWebService);
            _autoWebToggle.Location = new Point(28, 94);
            _autoWebToggle.ValueChanged += delegate
            {
                if (_loading || _web == null) return;
                _cfg.AutoWebService = _autoWebToggle.Value;
                _cfg.Save();
                if (_cfg.AutoWebService)
                {
                    _web.EnsureStarted();
                    SetEvent(L("Web automática activada", "Automatic site enabled"));
                }
                else
                {
                    _web.Stop();
                    SetEvent(L("Web automática desactivada", "Automatic site disabled"));
                }
            };
            auto.Controls.Add(_autoWebToggle);
            AddLabel(auto, L("WEB AUTOMÁTICA", "AUTOMATIC SITE"), 126, 94, 380, 18, 9f, Ui.Text, true);
            AddLabel(auto, L("Arranca la web y el túnel al abrir el programa.", "Starts the site and tunnel when the app opens."),
                126, 114, 380, 18, 7.3f, Ui.Muted);

            _startupToggle = new ModernToggle(_cfg.StartWithWindows);
            _startupToggle.Location = new Point(600, 94);
            _startupToggle.ValueChanged += delegate { if (!_loading) ToggleWindowsStart(); };
            auto.Controls.Add(_startupToggle);
            AddLabel(auto, L("INICIAR CON WINDOWS", "START WITH WINDOWS"), 698, 94, 400, 18, 9f, Ui.Text, true);
            AddLabel(auto, L("Abre Nova en la bandeja al iniciar sesión, sin UAC.", "Opens Nova in the tray at sign-in, without UAC."),
                698, 114, 420, 18, 7.3f, Ui.Muted);

            AddLabel(auto, L("ENLACE MONETIZADO (OPCIONAL)", "MONETIZED LINK (OPTIONAL)"), 28, 148, 500, 14, 6.8f, Ui.Muted, true);
            _monetizedBox = AddInput(auto, _cfg.MonetizedUrl, 28, 166, 790, 38, 8.6f);
            StarButton saveLink = new StarButton(L("GUARDAR", "SAVE"));
            saveLink.Filled = false;
            saveLink.TextSize = 8.2f;
            saveLink.Location = new Point(834, 166);
            saveLink.Size = new Size(160, 38);
            saveLink.Click += delegate { SaveMonetized(); };
            auto.Controls.Add(saveLink);

            StarButton openLink = new StarButton(L("ABRIR", "OPEN"));
            openLink.Filled = false;
            openLink.TextSize = 8.2f;
            openLink.Location = new Point(1006, 166);
            openLink.Size = new Size(130, 38);
            openLink.Click += delegate { OpenMonetized(); };
            auto.Controls.Add(openLink);

            AddLabel(auto, L("Este enlace se abre desde /start. Si está vacío, la web emite la clave directamente.",
                             "This link opens from /start. If empty, the site issues the key directly."),
                28, 216, 1080, 18, 7.1f, Ui.Dim);
        }

        private string LocalWebUrl()
        {
            return "http://127.0.0.1:" + KeyWebService.Port.ToString();
        }

        private Label AddMono(Control parent, string text, int x, int y, int w, int h, float size, Color color)
        {
            Label l = new Label();
            l.Text = text;
            l.Location = new Point(x, y);
            l.Size = new Size(w, h);
            l.Font = Ui.Mono(size);
            l.ForeColor = color;
            l.BackColor = Color.Transparent;
            l.AutoEllipsis = true;
            l.UseMnemonic = false;
            l.UseCompatibleTextRendering = false;
            parent.Controls.Add(l);
            return l;
        }

        private TextBox AddInput(Control parent, string text, int x, int y, int w, int h, float size)
        {
            Panel frame = new Panel();
            frame.Location = new Point(x, y);
            frame.Size = new Size(w, h);
            frame.BackColor = Ui.Field;
            parent.Controls.Add(frame);
            Ui.Round(frame, 10);

            TextBox box = new TextBox();
            box.Text = text ?? "";
            box.BorderStyle = BorderStyle.None;
            box.BackColor = Ui.Field;
            box.ForeColor = Ui.YellowBright;
            box.Font = Ui.Mono(size);
            box.Location = new Point(12, Math.Max(4, (h - box.PreferredHeight) / 2));
            box.Width = w - 24;
            frame.Controls.Add(box);
            frame.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (System.Drawing.Drawing2D.GraphicsPath path =
                    Ui.Round(new RectangleF(0.5f, 0.5f, frame.Width - 1f, frame.Height - 1f), 10))
                using (Pen pen = new Pen(box.Focused ? Ui.Yellow : Color.FromArgb(95, Ui.Yellow), 1.2f))
                    e.Graphics.DrawPath(pen, path);
            };
            box.Enter += delegate { frame.Invalidate(); };
            box.Leave += delegate { frame.Invalidate(); };
            return box;
        }

        private StatCard AddStatCard(int x, int y, int w, string caption, string value, int kind)
        {
            StatCard card = new StatCard(caption, value, kind, Ui.Yellow);
            card.Location = new Point(x, y);
            card.Size = new Size(w, 108);
            _panelSection.Controls.Add(card);
            return card;
        }

        private void BuildMacrosSection()
        {
            _macrosSection = NewSection("MACROS");
            int w = 1164;

            GlowCard card = MakeCard(26, 22, w, 252, Ui.Border);
            _macrosSection.Controls.Add(card);
            AddLabel(card, "S E Q U E N C E   E N G I N E", 28, 18, 500, 14, 6.9f, Ui.Muted, true);
            AddDisplay(card, "MACROS", 28, 34, 400, 34, 20f, Ui.YellowBright);
            AddLabel(card, L("Estado real del motor. Sin elementos decorativos.",
                             "Real engine status. Nothing decorative."),
                28, 70, 900, 18, 8.6f, Ui.Muted);

            _macroSummary = AddLabel(card, "", 28, 104, 722, 62, 9.3f, Ui.Text);

            _macrosFlow = new FlowStrip();
            _macrosFlow.Location = new Point(798, 18);
            _macrosFlow.Size = new Size(348, 216);
            _macrosFlow.Caption = L("F L U J O   D E   E J E C U C I Ó N", "E X E C U T I O N   F L O W");
            card.Controls.Add(_macrosFlow);

            StarButton test = new StarButton(L("PROBAR SECUENCIA", "TEST SEQUENCE"));
            test.Filled = true;
            test.TextSize = 8.6f;
            test.Location = new Point(28, 190);
            test.Size = new Size(200, 44);
            test.Click += delegate { if (_engine != null) _engine.TestSequence(); };
            card.Controls.Add(test);

            StarButton log = new StarButton(L("ABRIR LOG", "OPEN LOG"));
            log.Filled = false;
            log.TextSize = 8.6f;
            log.Location = new Point(240, 190);
            log.Size = new Size(160, 44);
            log.Click += delegate { OpenLog(); };
            card.Controls.Add(log);

            StarButton reset = new StarButton(L("RESTABLECER", "RESET"));
            reset.Filled = false;
            reset.TextSize = 8.6f;
            reset.Location = new Point(412, 190);
            reset.Size = new Size(170, 44);
            reset.Click += delegate { ResetControls(); };
            card.Controls.Add(reset);

            GlowCard diag = MakeCard(26, 292, w, 250, Ui.Border);
            _macrosSection.Controls.Add(diag);
            AddDisplay(diag, L("DIAGNÓSTICO", "DIAGNOSTICS"), 28, 22, 500, 26, 13.5f, Ui.Text);
            AddLabel(diag, "—  " + L("Hook global de teclado y ratón", "Global keyboard and mouse hook"), 28, 62, 800, 18, 8.6f, Ui.Muted);
            AddLabel(diag, "—  " + L("Detección de la ventana de Fortnite", "Fortnite window detection"), 28, 88, 800, 18, 8.6f, Ui.Muted);
            AddLabel(diag, "—  " + L("Secuencia E / P con pulsación nativa", "E / P sequence with native hold"), 28, 114, 800, 18, 8.6f, Ui.Muted);
            AddLabel(diag, "—  " + L("100% C#  ·  sin AutoHotkey", "100% C#  ·  no AutoHotkey"), 28, 140, 800, 18, 8.6f, Ui.Muted);
            AddLabel(diag, L("ÚLTIMO EVENTO", "LAST EVENT"), 28, 180, 200, 14, 6.8f, Ui.Dim, true);
            _macroEventText = AddLabel(diag, L("Sin eventos todavía.", "No events yet."), 28, 198, 1108, 32, 8.8f, Ui.Yellow);

            GlowCard logCard = MakeCard(26, 566, w, 230, Ui.Border);
            _macrosSection.Controls.Add(logCard);
            AddLabel(logCard, "L I V E   L O G", 28, 18, 500, 14, 6.9f, Ui.Muted, true);
            AddDisplay(logCard, L("REGISTRO DE ACTIVIDAD", "ACTIVITY LOG"), 28, 34, 700, 26, 13.5f, Ui.Text);
            AddLabel(logCard, L("Últimas líneas del archivo de registro.",
                               "Latest lines from the log file."),
                28, 66, 700, 18, 7.6f, Ui.Muted);

            StarButton openLog = new StarButton(L("ABRIR ARCHIVO", "OPEN FILE"));
            openLog.Filled = false;
            openLog.TextSize = 8.2f;
            openLog.Location = new Point(938, 24);
            openLog.Size = new Size(198, 38);
            openLog.Click += delegate { OpenLog(); };
            logCard.Controls.Add(openLog);

            GlowCard console = new GlowCard(Color.FromArgb(9, 9, 10), Color.FromArgb(6, 6, 7), Color.FromArgb(40, Ui.Yellow), 9);
            console.TechCorners = false;
            console.Location = new Point(28, 92);
            console.Size = new Size(1108, 118);
            logCard.Controls.Add(console);

            _logPreview = new Label();
            _logPreview.Location = new Point(16, 12);
            _logPreview.Size = new Size(1076, 96);
            _logPreview.Font = Ui.Mono(8f);
            _logPreview.ForeColor = Ui.Muted;
            _logPreview.BackColor = Color.Transparent;
            _logPreview.AutoEllipsis = false;
            _logPreview.UseCompatibleTextRendering = false;
            console.Controls.Add(_logPreview);
        }

        private void BuildAutoPickaxeSection()
        {
            _autoPickaxeSection = NewSection("AUTOPICKAXE");
            int w = 1164;

            GlowCard head = MakeCard(26, 22, w, 126, Ui.Border);
            _autoPickaxeSection.Controls.Add(head);
            AddLabel(head, "T O O L   S W I T C H", 28, 18, 500, 14, 6.8f, Ui.Muted, true);
            AddDisplay(head, "AUTO PICKAXE", 28, 34, 500, 34, 19f, Ui.YellowBright);
            AddLabel(head, L("Saca el pico justo antes de la edición. Activable por separado.",
                             "Switch to the pickaxe right before editing. Independently toggleable."),
                28, 72, 820, 18, 8.6f, Ui.Muted);

            _autoPickaxeToggle = new ModernToggle(_cfg.AutoPickaxeEnabled);
            _autoPickaxeToggle.Location = new Point(1046, 42);
            _autoPickaxeToggle.ValueChanged += delegate { if (!_loading) ApplyControls(); };
            head.Controls.Add(_autoPickaxeToggle);
            AddLabel(head, L("ACTIVADO", "ENABLED"), 936, 54, 100, 18, 7.2f, Ui.Muted, true).TextAlign = ContentAlignment.MiddleRight;

            GlowCard card = MakeCard(26, 164, w, 250, Ui.Border);
            _autoPickaxeSection.Controls.Add(card);

            _pickTile = new KeyTile("PICK KEY", DisplayToken(_cfg.PickKey), L("CLIC PARA CAMBIAR", "CLICK TO REBIND"));
            _pickTile.Accent = Ui.YellowBright;
            _pickTile.Location = new Point(28, 28);
            _pickTile.Size = new Size(320, 184);
            _pickTile.Click += PickCaptureClick;
            card.Controls.Add(_pickTile);

            AddLabel(card, L("SELECTOR RÁPIDO", "QUICK SELECTOR"), 380, 36, 320, 14, 6.8f, Ui.Muted, true);
            _pickCombo = new StarCombo(BuildPickLabels(), IndexOfToken(PickTokens, _cfg.PickKey));
            _pickCombo.Location = new Point(380, 58);
            _pickCombo.Size = new Size(394, 36);
            _pickCombo.SelectedIndexChanged += PickComboChanged;
            card.Controls.Add(_pickCombo);

            AddLabel(card, L("PULSE HOLD (MS)", "PULSE HOLD (MS)"), 380, 112, 220, 14, 6.8f, Ui.Muted, true);
            _holdStepper = new Stepper();
            _holdStepper.Minimum = 0;
            _holdStepper.Maximum = 60000;
            _holdStepper.Suffix = " ms";
            _holdStepper.Value = _cfg.PulseHoldMs;
            _holdStepper.Location = new Point(380, 134);
            _holdStepper.Size = new Size(160, 38);
            _holdStepper.ValueChanged += delegate { if (!_loading) ApplyControls(); };
            card.Controls.Add(_holdStepper);

            AddLabel(card, L("Captura cualquier tecla o botón de ratón. ESC cancela.",
                             "Capture any key or mouse button. ESC cancels."),
                580, 122, 556, 20, 8.2f, Ui.Muted);
            AddLabel(card, L("Si está desactivado, la secuencia no usa el pico.",
                             "When disabled, the sequence does not use the pickaxe."),
                580, 150, 556, 20, 8.2f, Ui.Yellow);
            AddLabel(card, L("AUTO PICKAXE se ejecuta justo antes de la edición.",
                             "AUTO PICKAXE runs right before the edit."),
                28, 220, 1000, 18, 7.6f, Ui.Dim);

            GlowCard guide = MakeCard(26, 440, w, 178, Ui.Border);
            _autoPickaxeSection.Controls.Add(guide);
            AddLabel(guide, "S E Q U E N C E   N O T E S", 28, 18, 500, 14, 6.9f, Ui.Muted, true);
            AddDisplay(guide, L("CÓMO FUNCIONA", "HOW IT WORKS"), 28, 34, 600, 26, 13.5f, Ui.Text);

            AddDisplay(guide, "01", 28, 74, 42, 26, 13f, Ui.Yellow);
            AddLabel(guide, L("DISPARO", "TRIGGER"), 78, 74, 290, 22, 9.2f, Ui.Text, true);
            AddLabel(guide, L("Pulsas tu tecla de disparo y empieza la secuencia de edición.",
                              "You press your trigger key and the edit sequence begins."),
                78, 100, 290, 50, 8.2f, Ui.Muted);

            AddDisplay(guide, "02", 400, 74, 42, 26, 13f, Ui.Yellow);
            AddLabel(guide, L("CAMBIO AL PICO", "PICKAXE SWAP"), 450, 74, 290, 22, 9.2f, Ui.Text, true);
            AddLabel(guide, L("El motor pulsa tu botón de pico justo antes de editar.",
                              "The engine presses your pickaxe button right before editing."),
                450, 100, 290, 50, 8.2f, Ui.Muted);

            AddDisplay(guide, "03", 772, 74, 42, 26, 13f, Ui.Yellow);
            AddLabel(guide, L("EDICIÓN", "EDIT"), 822, 74, 290, 22, 9.2f, Ui.Text, true);
            AddLabel(guide, L("Las teclas E y P se mantienen hasta que sueltas.",
                              "The E and P keys are held until you release."),
                822, 100, 290, 50, 8.2f, Ui.Muted);

            Panel stepOne = new Panel();
            stepOne.Location = new Point(380, 76);
            stepOne.Size = new Size(1, 64);
            stepOne.BackColor = Color.FromArgb(40, Ui.Yellow);
            guide.Controls.Add(stepOne);

            Panel stepTwo = new Panel();
            stepTwo.Location = new Point(752, 76);
            stepTwo.Size = new Size(1, 64);
            stepTwo.BackColor = Color.FromArgb(40, Ui.Yellow);
            guide.Controls.Add(stepTwo);

            AddLabel(guide, L("El pico no vuelve a tu arma automáticamente.",
                              "The pickaxe does not switch back to your weapon automatically."),
                28, 150, 1000, 18, 7.4f, Ui.Dim);
        }

        private string[] BuildPickLabels()
        {
            return En
                ? new string[] { "Wheel / middle (MButton)", "Left (LButton)", "Right (RButton)", "Back (XButton1)", "Forward (XButton2)", "None" }
                : new string[] { "Rueda / medio (MButton)", "Izquierdo (LButton)", "Derecho (RButton)", "Atrás (XButton1)", "Adelante (XButton2)", "Ninguno" };
        }

        private void BuildAutoBuildSection()
        {
            _autoBuildSection = NewSection("AUTOBUILD");
            int w = 1164;

            GlowCard head = MakeCard(26, 22, w, 128, Ui.Border);
            _autoBuildSection.Controls.Add(head);
            AddLabel(head, "B U I L D   A U T O M A T I O N", 28, 16, 500, 14, 6.8f, Ui.Muted, true);
            AddDisplay(head, "AUTOBUILD", 28, 32, 500, 34, 19f, Ui.YellowBright);
            AddLabel(head, L("Pulsa tu tecla de construcción: el macro la deja pasar y envía un clic justo después.",
                             "Press your build key: the macro lets it through and sends a click right after."),
                28, 70, 960, 18, 8.6f, Ui.Muted);

            _autoBuildToggle = new ModernToggle(_cfg.AutoBuildEnabled);
            _autoBuildToggle.Location = new Point(1046, 42);
            _autoBuildToggle.ValueChanged += delegate { if (!_loading) ApplyControls(); };
            head.Controls.Add(_autoBuildToggle);
            AddLabel(head, L("ACTIVADO", "ENABLED"), 936, 54, 100, 18, 7.2f, Ui.Muted, true).TextAlign = ContentAlignment.MiddleRight;

            _autoBuildStatus = AddLabel(head, "", 28, 98, 980, 18, 7.2f, Ui.Dim);

            _wallTile = AddPieceTile(L("PARED", "WALL"), L("Tecla / botón de pared", "Wall key / button"), "wall", _cfg.AutoBuildWallKey, 26, 164, Ui.Yellow);
            _floorTile = AddPieceTile(L("SUELO", "FLOOR"), L("Tecla / botón de suelo", "Floor key / button"), "floor", _cfg.AutoBuildFloorKey, 320, 164, Ui.YellowBright);
            _roofTile = AddPieceTile(L("TEJADO", "ROOF"), L("Tecla / botón de tejado", "Roof key / button"), "roof", _cfg.AutoBuildRoofKey, 614, 164, Ui.YellowBright);
            _rampTile = AddPieceTile(L("RAMPA", "RAMP"), L("Tecla / botón de rampa", "Ramp key / button"), "ramp", _cfg.AutoBuildRampKey, 908, 164, Ui.Yellow);

            GlowCard place = MakeCard(26, 386, w, 190, Ui.Border);
            _autoBuildSection.Controls.Add(place);
            AddLabel(place, "P L A C E M E N T", 28, 14, 400, 14, 6.8f, Ui.Muted, true);
            AddDisplay(place, L("CLIC DE COLOCAR", "PLACEMENT CLICK"), 28, 30, 270, 26, 13.5f, Ui.Text);

            _autoClickTile = new KeyTile("CLICK", DisplayToken(_cfg.AutoBuildClickKey), L("CLIC PARA CAMBIAR", "CLICK TO REBIND"));
            _autoClickTile.Accent = Ui.Yellow;
            _autoClickTile.Location = new Point(28, 62);
            _autoClickTile.Size = new Size(250, 108);
            _autoClickTile.Click += delegate
            {
                if (_engine.Capturing) _engine.CancelCapture();
                else _engine.BeginCapture("autoclick");
            };
            place.Controls.Add(_autoClickTile);

            AddLabel(place, L("ESPERA CLIC (MS)", "CLICK DELAY (MS)"), 310, 44, 300, 14, 6.8f, Ui.Muted, true);
            _autoDelaySlider = new NeonSlider();
            _autoDelaySlider.Minimum = 1;
            _autoDelaySlider.Maximum = 100;
            _autoDelaySlider.Value = _cfg.AutoBuildDelayMs;
            _autoDelaySlider.Location = new Point(310, 66);
            _autoDelaySlider.Size = new Size(380, 32);
            _autoDelaySlider.ValueChanged += delegate { if (!_loading) ApplyControls(); };
            place.Controls.Add(_autoDelaySlider);
            _autoDelayValue = AddDisplay(place, _cfg.AutoBuildDelayMs + " ms", 692, 58, 86, 28, 15f, Ui.Yellow);
            _autoDelayValue.TextAlign = ContentAlignment.MiddleRight;

            AddLabel(place, L("REPETIR CADA (MS)", "REPEAT EVERY (MS)"), 814, 44, 300, 14, 6.8f, Ui.Muted, true);
            _repeatStepper = new Stepper();
            _repeatStepper.Minimum = 1;
            _repeatStepper.Maximum = 60000;
            _repeatStepper.Suffix = " ms";
            _repeatStepper.Value = _cfg.AutoBuildRepeatMs;
            _repeatStepper.Location = new Point(814, 66);
            _repeatStepper.Size = new Size(150, 38);
            _repeatStepper.ValueChanged += delegate { if (!_loading) ApplyControls(); };
            place.Controls.Add(_repeatStepper);

            AddLabel(place, L("Mantén pulsado para seguir construyendo; se repite hasta soltar.",
                              "Hold the key to keep building; it repeats until you release."),
                310, 126, 700, 24, 7.8f, Ui.Dim);
        }

        private KeyTile AddPieceTile(string title, string subtitle, string target, string token, int x, int y, Color accent)
        {
            KeyTile tile = new KeyTile(title, DisplayToken(token), L("CLIC PARA CAMBIAR", "CLICK TO REBIND"));
            tile.Accent = accent;
            tile.Location = new Point(x, y);
            tile.Size = new Size(280, 190);
            string captureTarget = target;
            tile.Click += delegate
            {
                if (_engine.Capturing) _engine.CancelCapture();
                else _engine.BeginCapture(captureTarget);
            };
            _autoBuildSection.Controls.Add(tile);
            AddLabel(_autoBuildSection, subtitle, x + 2, y + 194, 276, 14, 7.2f, Ui.Dim);
            return tile;
        }

        private void BuildProfilesSection()
        {
            _profilesSection = NewSection("PERFILES");
            int w = 1164;

            GlowCard card = MakeCard(26, 22, w, 320, Ui.Border);
            _profilesSection.Controls.Add(card);
            AddLabel(card, "L O C A L   P R O F I L E", 28, 18, 500, 14, 6.9f, Ui.Muted, true);
            AddDisplay(card, L("PERFILES", "PROFILES"), 28, 34, 500, 34, 20f, Ui.YellowBright);
            AddLabel(card, L("Un único perfil local, guardado en tu perfil de Windows.",
                             "A single local profile, stored in your Windows profile."),
                28, 70, 900, 18, 8.6f, Ui.Muted);

            AddLabel(card, L("PERFIL ACTIVO", "ACTIVE PROFILE"), 28, 108, 280, 14, 6.8f, Ui.Muted, true);
            AddDisplay(card, "LOCAL 01", 28, 126, 280, 30, 15f, Ui.Yellow);
            AddLabel(card, L("ARCHIVO INI", "INI FILE"), 360, 108, 700, 14, 6.8f, Ui.Muted, true);
            AddLabel(card, Ini.Path, 360, 128, 760, 18, 8.2f, Ui.Text);
            AddLabel(card, L("REGISTRO", "LOG FILE"), 28, 176, 280, 14, 6.8f, Ui.Muted, true);
            AddLabel(card, Logger.Path, 28, 196, 1060, 18, 8.2f, Ui.Text);

            StarButton save = new StarButton(L("GUARDAR PERFIL", "SAVE PROFILE"));
            save.Filled = true;
            save.TextSize = 8.6f;
            save.Location = new Point(28, 244);
            save.Size = new Size(190, 44);
            save.Click += delegate { ApplyControls(); _cfg.Save(); SetEvent(L("Perfil guardado", "Profile saved")); };
            card.Controls.Add(save);

            StarButton reload = new StarButton(L("RECARGAR", "RELOAD"));
            reload.Filled = false;
            reload.TextSize = 8.6f;
            reload.Location = new Point(230, 244);
            reload.Size = new Size(150, 44);
            reload.Click += delegate
            {
                _cfg = MacroConfig.Load();
                _engine.SetConfig(_cfg);
                LoadControls();
                SetEvent(L("Perfil recargado", "Profile reloaded"));
            };
            card.Controls.Add(reload);

            StarButton reset = new StarButton(L("RESTABLECER", "RESET"));
            reset.Filled = false;
            reset.TextSize = 8.6f;
            reset.Location = new Point(392, 244);
            reset.Size = new Size(160, 44);
            reset.Click += delegate { ResetControls(); };
            card.Controls.Add(reset);

            GlowCard info = MakeCard(26, 362, w, 150, Ui.Border);
            _profilesSection.Controls.Add(info);
            AddDisplay(info, L("PORTABILIDAD", "PORTABILITY"), 28, 22, 500, 26, 13f, Ui.Text);
            AddLabel(info, L("Todo se guarda en StarMacrosNovaKey.ini dentro de %APPDATA%\\XyronMacro. No hay cuentas, servidores ni dependencias externas.",
                             "Everything is stored in StarMacrosNovaKey.ini inside %APPDATA%\\XyronMacro. No accounts, servers or external dependencies."),
                28, 58, 1080, 24, 8.6f, Ui.Muted);
            AddLabel(info, L("Puedes copiar tu perfil a otro PC para conservar la configuración.",
                             "You can copy your profile to another PC to keep your settings."),
                28, 92, 780, 20, 8.4f, Ui.Yellow);

            StarButton folder = new StarButton(L("ABRIR CARPETA", "OPEN FOLDER"));
            folder.Filled = false;
            folder.TextSize = 8.2f;
            folder.Location = new Point(930, 86);
            folder.Size = new Size(206, 38);
            folder.Click += delegate { OpenProfileFolder(); };
            info.Controls.Add(folder);
        }

        private void BuildSettingsSection()
        {
            _settingsSection = NewSection("AJUSTES");
            int w = 1164;

            GlowCard card = MakeCard(26, 22, w, 342, Ui.Border);
            _settingsSection.Controls.Add(card);
            AddLabel(card, "C O N F I G U R A T I O N", 28, 18, 500, 14, 6.9f, Ui.Muted, true);
            AddDisplay(card, L("AJUSTES", "SETTINGS"), 28, 34, 500, 34, 20f, Ui.YellowBright);
            AddLabel(card, L("La configuración se aplica y guarda automáticamente.",
                             "Configuration is applied and saved automatically."),
                28, 70, 900, 18, 8.6f, Ui.Muted);

            _settingsMacro = AddSettingRow(card, L("MACRO", "MACRO"), 92);
            _settingsFortnite = AddSettingRow(card, L("SOLO EN FORTNITE", "FORTNITE ONLY"), 132);
            _settingsPick = AddSettingRow(card, "AUTO PICKAXE", 172);
            _settingsBuild = AddSettingRow(card, "AUTOBUILD", 212);
            _settingsSend = AddSettingRow(card, L("ENVÍO", "SEND MODE"), 252);

            StarButton goPanel = new StarButton(L("VOLVER A PANEL", "BACK TO DASHBOARD"));
            goPanel.Filled = true;
            goPanel.TextSize = 8.5f;
            goPanel.Location = new Point(28, 288);
            goPanel.Size = new Size(200, 42);
            goPanel.Click += delegate { ShowSection("PANEL"); };
            card.Controls.Add(goPanel);

            StarButton goAuto = new StarButton(L("ABRIR AUTOBUILD", "OPEN AUTOBUILD"));
            goAuto.Filled = false;
            goAuto.TextSize = 8.5f;
            goAuto.Location = new Point(240, 288);
            goAuto.Size = new Size(200, 42);
            goAuto.Click += delegate { ShowSection("AUTOBUILD"); };
            card.Controls.Add(goAuto);

            StarButton reset = new StarButton(L("RESTABLECER TODO", "RESET ALL"));
            reset.Filled = false;
            reset.TextSize = 8.5f;
            reset.Location = new Point(452, 288);
            reset.Size = new Size(200, 42);
            reset.Click += delegate { ResetControls(); };
            card.Controls.Add(reset);

            GlowCard warning = MakeCard(26, 384, w, 132, Ui.Yellow);
            warning.TechCorners = false;
            _settingsSection.Controls.Add(warning);
            AddDisplay(warning, L("AVISO IMPORTANTE", "IMPORTANT NOTICE"), 28, 20, 600, 26, 12.5f, Ui.Yellow);
            AddLabel(warning, L("Usar macros puede infringir las normas de Fortnite y provocar sanciones en tu cuenta.",
                               "Using macros may violate Fortnite's rules and lead to penalties on your account."),
                28, 54, 1080, 22, 8.6f, Ui.Text);
            AddLabel(warning, L("Este software se proporciona tal cual, sin garantías. Úsalo bajo tu propia responsabilidad.",
                               "This software is provided as is, without warranty. Use it at your own risk."),
                28, 82, 1080, 22, 8.2f, Ui.Muted);
            AddLabel(warning, "MADE BY ALEKZ  ·  discord.gg/GZPgQEV6Q", 28, 104, 600, 18, 7.2f, Ui.Dim, true);

            GlowCard tips = MakeCard(26, 540, w, 178, Ui.Border);
            _settingsSection.Controls.Add(tips);
            AddLabel(tips, "S H O R T C U T S   //   T I P S", 28, 18, 500, 14, 6.9f, Ui.Muted, true);
            AddDisplay(tips, L("ATAJOS Y CONSEJOS", "SHORTCUTS & TIPS"), 28, 34, 600, 26, 13.5f, Ui.Text);
            AddLabel(tips, "—  " + L("ESC cancela la captura de teclas en curso.", "ESC cancels the key capture in progress."),
                28, 78, 700, 18, 8.3f, Ui.Muted);
            AddLabel(tips, "—  " + L("OCULTAR mantiene el macro activo en la bandeja.", "HIDE keeps the macro running in the tray."),
                28, 104, 700, 18, 8.3f, Ui.Muted);
            AddLabel(tips, "—  " + L("Como administrador, Fortnite recibe todas las pulsaciones.", "As administrator, Fortnite receives every key press."),
                28, 130, 700, 18, 8.3f, Ui.Muted);

            Panel tipDivider = new Panel();
            tipDivider.Location = new Point(760, 26);
            tipDivider.Size = new Size(1, 128);
            tipDivider.BackColor = Color.FromArgb(42, Ui.Yellow);
            tips.Controls.Add(tipDivider);

            AddLabel(tips, L("TECLA DE EMERGENCIA", "EMERGENCY KEY"), 796, 34, 330, 14, 6.8f, Ui.Muted, true);
            AddDisplay(tips, "ESC", 794, 48, 330, 48, 27f, Ui.Yellow);
            AddLabel(tips, L("Cancela la captura y deja el motor listo.", "Cancels capture and leaves the engine ready."),
                796, 100, 330, 36, 7.5f, Ui.Muted);
        }

        private Label AddSettingRow(Control parent, string caption, int y)
        {
            AddLabel(parent, caption, 28, y, 260, 14, 6.8f, Ui.Muted, true);
            Label value = AddDisplay(parent, "", 300, y - 4, 760, 24, 10.5f, Ui.Text);
            return value;
        }

        private void SetLanguage(string language)
        {
            string target = language == "en" ? "en" : "es";
            if (_language == target)
            {
                if (_languageSeg != null) _languageSeg.Selected = En ? 1 : 0;
                return;
            }
            _language = target;
            _cfg.Language = target;
            _cfg.Save();
            if (_engine != null) _engine.SetConfig(_cfg);
            RebuildUi();
        }

        private void RebuildUi()
        {
            string section = _section;
            _loading = true;
            while (Controls.Count > 0) Controls[0].Dispose();
            _navItems.Clear();
            _sections.Clear();
            _surfaces.Clear();
            _sectionTitle = null;
            _sectionSubtitle = null;
            _statusPill = null;
            _languageSeg = null;
            _panelSection = null;
            _macrosSection = null;
            _autoBuildSection = null;
            _autoPickaxeSection = null;
            _profilesSection = null;
            _settingsSection = null;
            _serviceSection = null;
            _eventText = null;
            _macroEventText = null;
            _heroState = null;
            _stateText = null;
            _macroSummary = null;
            _macrosFlow = null;
            _logPreview = null;
            _autoBuildStatus = null;
            _settingsMacro = null;
            _settingsFortnite = null;
            _settingsPick = null;
            _settingsBuild = null;
            _settingsSend = null;
            _webPill = null;
            _webHint = null;
            _webPublic = null;
            _webLocal = null;
            _keyStatus = null;
            _keyExpiry = null;
            _keyBox = null;
            _monetizedBox = null;
            _serviceRequiredToggle = null;
            _autoWebToggle = null;
            _startupToggle = null;

            BuildUi();
            _loading = false;
            LoadControls();
            ShowSection(section);
            NativeInput.SetMainWindow(Handle);
        }

        private void ShowSection(string section)
        {
            _section = section;
            foreach (KeyValuePair<string, Panel> kv in _sections)
                kv.Value.Visible = kv.Key == section;

            if (_sectionTitle != null) _sectionTitle.Text = SectionTitle(section);
            if (_sectionSubtitle != null) _sectionSubtitle.Text = SectionSubtitle(section);

            for (int i = 0; i < _navItems.Count; i++)
                _navItems[i].Active = _navItems[i].SectionKey == section;

            RefreshStatus();
        }

        private string SectionTitle(string section)
        {
            switch (section)
            {
                case "SERVICIO": return L("SERVICIO", "SERVICE");
                case "MACROS": return "MACROS";
                case "AUTOBUILD": return "AUTOBUILD";
                case "AUTOPICKAXE": return "AUTO PICKAXE";
                case "PERFILES": return L("PERFILES", "PROFILES");
                case "AJUSTES": return L("AJUSTES", "SETTINGS");
                default: return "STAR MACROS";
            }
        }

        private string SectionSubtitle(string section)
        {
            switch (section)
            {
                case "SERVICIO": return L("Clave diaria, web pública y arranque automático.", "Daily key, public site and automatic startup.");
                case "MACROS": return L("Secuencia, diagnóstico y registro de actividad.", "Sequence, diagnostics and activity log.");
                case "AUTOBUILD": return L("Un clic automático después de cada construcción.", "Automatic click right after every build piece.");
                case "AUTOPICKAXE": return L("Cambia al pico justo antes de editar.", "Switch to the pickaxe right before editing.");
                case "PERFILES": return L("Perfil local guardado en tu perfil de Windows.", "Local profile stored in your Windows profile.");
                case "AJUSTES": return L("Configuración, seguridad y aviso de uso.", "Settings, safety and usage notice.");
                default: return L("Edición instantánea, autobuild y auto pickaxe. Motor nativo sin AutoHotkey.",
                                 "Instant edit, autobuild and auto pickaxe. Native engine, no AutoHotkey.");
            }
        }

        private void AnimationTick()
        {
            _anim++;
            for (int i = 0; i < _surfaces.Count; i++)
                _surfaces[i].Tick();
            if (_statusPill != null) _statusPill.Tick();
            if (_webPill != null) _webPill.Tick();
            if (_macrosFlow != null) _macrosFlow.Tick();
        }

        private void AttachEngineEvents()
        {
            _engine.StateChanged += delegate { UiInvoke(RefreshStatus); };
            _engine.EventMessage += delegate(string text) { UiInvoke(delegate { SetEvent(text); }); };
            _engine.CaptureFinished += delegate(string target, string token)
            {
                UiInvoke(delegate
                {
                    token = NativeInput.NormalizeToken(token);
                    if (target == "trigger") _cfg.TriggerKey = token;
                    else if (target == "select") _cfg.SelectKey = token;
                    else if (target == "pick") _cfg.PickKey = token;
                    else if (target == "wall") _cfg.AutoBuildWallKey = token;
                    else if (target == "floor") _cfg.AutoBuildFloorKey = token;
                    else if (target == "roof") _cfg.AutoBuildRoofKey = token;
                    else if (target == "ramp") _cfg.AutoBuildRampKey = token;
                    else if (target == "autoclick") _cfg.AutoBuildClickKey = token;
                    _cfg.Save();
                    _engine.SetConfig(_cfg);
                    LoadControls();
                    SetEvent(L("Capturado: ", "Captured: ") + DisplayToken(token));
                });
            };
            _engine.CaptureCancelled += delegate
            {
                UiInvoke(delegate
                {
                    LoadControls();
                    SetEvent(L("Captura cancelada", "Capture cancelled"));
                });
            };
            _engine.ExitRequested += ExitApplication;
        }

        private void SetEvent(string text)
        {
            if (_eventText != null) _eventText.Text = text;
            if (_macroEventText != null) _macroEventText.Text = text;
        }

        private void RefreshLogPreview()
        {
            if (_logPreview == null) return;
            string text = "";
            try
            {
                if (File.Exists(Logger.Path))
                {
                    string[] lines = File.ReadAllLines(Logger.Path);
                    int start = Math.Max(0, lines.Length - 6);
                    StringBuilder sb = new StringBuilder();
                    for (int i = start; i < lines.Length; i++)
                    {
                        if (string.IsNullOrEmpty(lines[i])) continue;
                        if (sb.Length > 0) sb.Append("\r\n");
                        sb.Append(lines[i]);
                    }
                    text = sb.ToString();
                }
            }
            catch
            {
            }
            if (text.Length == 0)
                text = L("No hay actividad registrada todavía.", "No activity logged yet.");
            _logPreview.Text = text;
        }

        private void UiInvoke(Action action)
        {
            if (action == null || IsDisposed) return;
            if (!IsHandleCreated) return;
            if (InvokeRequired) BeginInvoke(action);
            else action();
        }

        private void LoadControls()
        {
            _loading = true;

            if (_triggerTile != null) _triggerTile.KeyText = DisplayToken(_cfg.TriggerKey);
            if (_selectTile != null) _selectTile.KeyText = DisplayToken(_cfg.SelectKey);
            if (_pickTile != null) _pickTile.KeyText = DisplayToken(_cfg.PickKey);
            if (_wallTile != null) _wallTile.KeyText = DisplayToken(_cfg.AutoBuildWallKey);
            if (_floorTile != null) _floorTile.KeyText = DisplayToken(_cfg.AutoBuildFloorKey);
            if (_roofTile != null) _roofTile.KeyText = DisplayToken(_cfg.AutoBuildRoofKey);
            if (_rampTile != null) _rampTile.KeyText = DisplayToken(_cfg.AutoBuildRampKey);
            if (_autoClickTile != null) _autoClickTile.KeyText = DisplayToken(_cfg.AutoBuildClickKey);

            if (_delaySlider != null) _delaySlider.Value = Math.Max(1, Math.Min(100, _cfg.DelayMs));
            if (_delayValue != null) _delayValue.Text = _cfg.DelayMs + " ms";
            if (_orderCombo != null) _orderCombo.SelectedIndex = _cfg.Order == 2 ? 1 : 0;
            if (_enabledToggle != null) _enabledToggle.Value = _cfg.Enabled;
            if (_onlyToggle != null) _onlyToggle.Value = _cfg.OnlyFortnite;

            if (_autoPickaxeToggle != null) _autoPickaxeToggle.Value = _cfg.AutoPickaxeEnabled;
            if (_pickCombo != null) _pickCombo.SelectedIndex = IndexOfToken(PickTokens, _cfg.PickKey);
            if (_holdStepper != null) _holdStepper.Value = _cfg.PulseHoldMs;

            if (_autoBuildToggle != null) _autoBuildToggle.Value = _cfg.AutoBuildEnabled;
            if (_autoDelaySlider != null) _autoDelaySlider.Value = Math.Max(1, Math.Min(100, _cfg.AutoBuildDelayMs));
            if (_autoDelayValue != null) _autoDelayValue.Text = _cfg.AutoBuildDelayMs + " ms";
            if (_repeatStepper != null) _repeatStepper.Value = _cfg.AutoBuildRepeatMs;

            if (_keyBox != null) _keyBox.Text = _cfg.ServiceKey;
            if (_monetizedBox != null) _monetizedBox.Text = _cfg.MonetizedUrl;
            if (_serviceRequiredToggle != null) _serviceRequiredToggle.Value = _cfg.ServiceRequired;
            if (_autoWebToggle != null) _autoWebToggle.Value = _cfg.AutoWebService;
            if (_startupToggle != null) _startupToggle.Value = _cfg.StartWithWindows;

            _loading = false;
            RefreshStatus();
        }

        private static int IndexOfToken(string[] tokens, string token)
        {
            string n = NativeInput.NormalizeToken(token).ToLowerInvariant();
            for (int i = 0; i < tokens.Length; i++)
                if (string.Equals(tokens[i].ToLowerInvariant(), n, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        private void ApplyFromUi()
        {
            ApplyControls();
            SetEvent(L("Cambios aplicados y guardados", "Changes applied and saved"));
        }

        private void ApplyControls()
        {
            if (_loading || _engine == null) return;

            _cfg.Enabled = _enabledToggle.Value;
            _cfg.OnlyFortnite = _onlyToggle.Value;
            _cfg.TriggerKey = NativeInput.NormalizeToken(_cfg.TriggerKey);
            _cfg.SelectKey = NativeInput.NormalizeToken(_cfg.SelectKey);
            _cfg.PickKey = NativeInput.NormalizeToken(_cfg.PickKey);
            if (_cfg.PickKey == "") _cfg.PickKey = "MButton";
            _cfg.DelayMs = _delaySlider.Value;
            _cfg.PulseHoldMs = _holdStepper.Value;
            _cfg.Order = _orderCombo.SelectedIndex == 1 ? 2 : 1;

            if (_autoPickaxeToggle != null) _cfg.AutoPickaxeEnabled = _autoPickaxeToggle.Value;

            if (_autoBuildToggle != null)
            {
                _cfg.AutoBuildEnabled = _autoBuildToggle.Value;
                _cfg.AutoBuildWallKey = NativeInput.NormalizeToken(_cfg.AutoBuildWallKey);
                _cfg.AutoBuildFloorKey = NativeInput.NormalizeToken(_cfg.AutoBuildFloorKey);
                _cfg.AutoBuildRoofKey = NativeInput.NormalizeToken(_cfg.AutoBuildRoofKey);
                _cfg.AutoBuildRampKey = NativeInput.NormalizeToken(_cfg.AutoBuildRampKey);
                _cfg.AutoBuildClickKey = NativeInput.NormalizeToken(_cfg.AutoBuildClickKey);
                _cfg.AutoBuildDelayMs = _autoDelaySlider.Value;
                _cfg.AutoBuildRepeatMs = Math.Max(1, _repeatStepper.Value);
            }

            if (_serviceRequiredToggle != null) _cfg.ServiceRequired = _serviceRequiredToggle.Value;
            if (_autoWebToggle != null) _cfg.AutoWebService = _autoWebToggle.Value;
            if (_startupToggle != null) _cfg.StartWithWindows = _startupToggle.Value;

            _cfg.Save();
            _engine.SetConfig(_cfg);
            RefreshStatus();
        }

        private void ResetControls()
        {
            string language = _language;
            _cfg = new MacroConfig();
            _cfg.Language = language;
            _cfg.Save();
            _engine.SetConfig(_cfg);
            LoadControls();
            SetEvent(L("Valores restablecidos", "Values reset"));
        }

        private void RefreshStatus()
        {
            if (_engine == null) return;

            bool enabled = _cfg.Enabled;
            bool licensed = _engine.License.IsValid;
            if (_statusPill != null)
            {
                if (!licensed)
                {
                    _statusPill.Caption = L("CLAVE REQUERIDA", "KEY REQUIRED");
                    _statusPill.Online = false;
                }
                else
                {
                    _statusPill.Caption = enabled ? "MACROS ACTIVE" : "MACROS PAUSED";
                    _statusPill.Online = enabled;
                }
                _statusPill.Invalidate();
            }

            string state = _engine.SelectHeld ? L("EDITANDO", "EDITING") :
                           (_engine.TriggerHeld ? L("ARMADO", "ARMED") :
                           (_engine.Capturing ? L("CAPTURANDO", "CAPTURING") : L("LISTO", "READY")));

            if (_heroState != null)
            {
                _heroState.Text = state;
                _heroState.ForeColor = _engine.Capturing ? Ui.YellowBright :
                                       (_engine.SelectHeld || _engine.TriggerHeld ? Ui.Yellow : Ui.Text);
            }
            if (_stateText != null)
            {
                _stateText.Text = state;
                _stateText.ForeColor = _engine.Capturing ? Ui.YellowBright :
                                       (_engine.SelectHeld || _engine.TriggerHeld ? Ui.Yellow : Ui.Text);
            }

            if (_statTrigger != null) _statTrigger.Value = DisplayToken(_cfg.TriggerKey);
            if (_statSelect != null) _statSelect.Value = DisplayToken(_cfg.SelectKey);
            if (_statPick != null) _statPick.Value = DisplayToken(_cfg.PickKey);
            if (_statDelay != null) _statDelay.Value = _cfg.DelayMs + " ms";
            if (_statEvents != null) _statEvents.Value = _engine.FireCount.ToString();

            if (_triggerTile != null) _triggerTile.KeyText = DisplayToken(_cfg.TriggerKey);
            if (_selectTile != null) _selectTile.KeyText = DisplayToken(_cfg.SelectKey);
            if (_pickTile != null) _pickTile.KeyText = DisplayToken(_cfg.PickKey);
            if (_delayValue != null) _delayValue.Text = _delaySlider.Value + " ms";
            if (_autoDelayValue != null) _autoDelayValue.Text = _autoDelaySlider.Value + " ms";

            if (_autoBuildStatus != null)
            {
                _autoBuildStatus.Text = (_cfg.AutoBuildEnabled ? L("ACTIVADO", "ENABLED") : L("DESACTIVADO", "DISABLED")) +
                    "  ·  " + DisplayToken(_cfg.AutoBuildWallKey) + " / " + DisplayToken(_cfg.AutoBuildFloorKey) +
                    " / " + DisplayToken(_cfg.AutoBuildRoofKey) + " / " + DisplayToken(_cfg.AutoBuildRampKey) +
                    "  →  " + DisplayToken(_cfg.AutoBuildClickKey);
            }

            if (_macroSummary != null)
            {
                _macroSummary.Text = L("Disparador", "Trigger") + ": " + DisplayToken(_cfg.TriggerKey) +
                    "     " + L("Selección", "Select") + ": " + DisplayToken(_cfg.SelectKey) +
                    "     Auto pickaxe: " + (_cfg.AutoPickaxeEnabled ? "ON" : "OFF") +
                    "\r\n" + L("Orden", "Order") + ": " + (_cfg.Order == 1
                        ? L("E mantenida → P mantenida", "E hold → P hold")
                        : L("E tap → P mantenida", "E tap → P hold")) +
                    "     Delay: " + _cfg.DelayMs + " ms     " + L("Envío", "Send") + ": SendInput  ·  EVENTS: " + _engine.FireCount;
            }

            if (_macrosFlow != null)
            {
                string pickLabel = L("PICO", "PICK");
                string triggerLabel = L("DISPARADOR", "TRIGGER");
                string selectLabel = L("SELECCIÓN", "SELECT");
                if (_cfg.AutoPickaxeEnabled)
                {
                    _macrosFlow.SetFlow(
                        new string[] { DisplayToken(_cfg.PickKey), DisplayToken(_cfg.TriggerKey), DisplayToken(_cfg.SelectKey) },
                        new string[] { pickLabel, triggerLabel, selectLabel },
                        state + "   ·   " + _engine.FireCount + " EVENTS", enabled);
                }
                else
                {
                    _macrosFlow.SetFlow(
                        new string[] { DisplayToken(_cfg.TriggerKey), DisplayToken(_cfg.SelectKey) },
                        new string[] { triggerLabel, selectLabel },
                        state + "   ·   " + _engine.FireCount + " EVENTS", enabled);
                }
            }

            if (_settingsMacro != null)
                _settingsMacro.Text = _cfg.Enabled ? L("ACTIVA", "ACTIVE") : L("PAUSADA", "PAUSED");
            if (_settingsFortnite != null)
                _settingsFortnite.Text = _cfg.OnlyFortnite ? L("SÍ", "YES") : "NO";
            if (_settingsPick != null)
                _settingsPick.Text = _cfg.AutoPickaxeEnabled ? L("ACTIVADO", "ENABLED") : L("DESACTIVADO", "DISABLED");
            if (_settingsBuild != null)
                _settingsBuild.Text = _cfg.AutoBuildEnabled ? L("ACTIVADO", "ENABLED") : L("DESACTIVADO", "DISABLED");
            if (_settingsSend != null)
                _settingsSend.Text = L("SendInput nativo", "Native SendInput");

            if (_webPill != null && _web != null)
            {
                KeyWebState webState = _web.State;
                bool online = webState == KeyWebState.Online;
                string caption;
                string hint;
                switch (webState)
                {
                    case KeyWebState.Starting:
                        caption = L("WEB INICIANDO", "WEB STARTING");
                        hint = L("Abriendo túnel y servidor…", "Opening tunnel and server…");
                        break;
                    case KeyWebState.Downloading:
                        caption = L("DESCARGANDO", "DOWNLOADING");
                        hint = L("Descargando cloudflared…", "Downloading cloudflared…");
                        break;
                    case KeyWebState.Online:
                        caption = "WEB ONLINE";
                        hint = _web.PublicUrl.Length > 0
                            ? L("Túnel y servidor listos.", "Tunnel and server ready.")
                            : L("Servidor local activo (túnel no disponible).",
                                "Local server running (tunnel unavailable).");
                        break;
                    case KeyWebState.Restarting:
                        caption = L("RECONECTANDO", "RECONNECTING");
                        hint = L("El servicio se reinicia solo…", "The service is restarting…");
                        break;
                    case KeyWebState.Error:
                        caption = "WEB ERROR";
                        hint = _web.LastError;
                        break;
                    default:
                        caption = L("WEB DETENIDA", "WEB STOPPED");
                        hint = L("Pulsa ABRIR WEB para encenderla.", "Press OPEN WEB to start it.");
                        break;
                }
                _webPill.Caption = caption;
                _webPill.Online = online;
                _webPill.Invalidate();
                if (_webHint != null) _webHint.Text = hint;
                if (_webPublic != null)
                {
                    string publicUrl = _web.PublicUrl;
                    _webPublic.Text = publicUrl.Length > 0
                        ? publicUrl
                        : (webState == KeyWebState.Online
                            ? L("No disponible · servidor local activo", "Not available · local server running")
                            : L("Se genera al arrancar el túnel…", "Generated when the tunnel starts…"));
                }
                if (_webLocal != null) _webLocal.Text = LocalWebUrl();
            }

            ServiceChecker license = _engine.License;
            if (_keyStatus != null)
            {
                _keyStatus.Text = license.StatusText(_language);
                _keyStatus.ForeColor = license.IsValid ? Ui.YellowBright : Ui.Muted;
            }
            if (_keyExpiry != null)
            {
                if (license.IsValid)
                {
                    _keyExpiry.Text = L("Verificada contra el servidor local · caduca ",
                                        "Verified against the local server · expires ") +
                                      license.ExpiresUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
                }
                else if (license.LastError.Length > 0)
                {
                    _keyExpiry.Text = L("Error del servidor: ", "Server error: ") + license.LastError;
                }
                else if (license.Required && !license.HasKey)
                {
                    _keyExpiry.Text = L("Sin clave. Abre la web, obtén tu clave diaria y pégala aquí.",
                                        "No key. Open the site, get your daily key and paste it here.");
                }
                else
                {
                    _keyExpiry.Text = L("La clave se revalida cada 5 segundos.", "The key is revalidated every 5 seconds.");
                }
            }

            if (_logPreview != null && _section == "MACROS")
                RefreshLogPreview();
        }

        private void PickComboChanged(object sender, EventArgs e)
        {
            if (_loading) return;
            int idx = _pickCombo.SelectedIndex;
            if (idx >= 0 && idx < PickTokens.Length)
            {
                _cfg.PickKey = PickTokens[idx];
                ApplyControls();
            }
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

        private void PickCaptureClick(object sender, EventArgs e)
        {
            if (_engine.Capturing) _engine.CancelCapture();
            else _engine.BeginCapture("pick");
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

        private static Icon LoadAppIcon()
        {
            try
            {
                string exePath = Application.ExecutablePath;
                Icon embedded = Icon.ExtractAssociatedIcon(exePath);
                if (embedded != null) return embedded;
            }
            catch
            {
            }

            string iconPath = Path.Combine(Application.StartupPath, "Assets", "StarMacros.ico");
            if (File.Exists(iconPath)) return new Icon(iconPath);
            return SystemIcons.Application;
        }

        private Image LoadAppImage()
        {
            try
            {
                Stream stream = typeof(MainForm).Assembly.GetManifestResourceStream("StarMacros.png");
                if (stream != null)
                {
                    Image img = Image.FromStream(stream);
                    return img;
                }
            }
            catch
            {
            }

            string pngPath = Path.Combine(Application.StartupPath, "Assets", "StarMacros.png");
            if (File.Exists(pngPath)) return Image.FromFile(pngPath);
            if (_appIcon != null) return _appIcon.ToBitmap();
            return new Bitmap(54, 54);
        }

        private GlowCard MakeCard(int x, int y, int w, int h, Color accent)
        {
            GlowCard card = new GlowCard(Color.FromArgb(17, 17, 19), Color.FromArgb(7, 7, 8), accent, 16);
            card.Location = new Point(x, y);
            card.Size = new Size(w, h);
            return card;
        }

        private Label AddLabel(Control parent, string text, int x, int y, int w, int h,
            float size, Color color)
        {
            Label l = Ui.MakeLabel(text, x, y, w, h, size, color, false);
            parent.Controls.Add(l);
            return l;
        }

        private Label AddLabel(Control parent, string text, int x, int y, int w, int h,
            float size, Color color, bool bold)
        {
            Label l = Ui.MakeLabel(text, x, y, w, h, size, color, bold);
            parent.Controls.Add(l);
            return l;
        }

        private Label AddDisplay(Control parent, string text, int x, int y, int w, int h,
            float size, Color color)
        {
            Label l = new Label();
            l.Text = text;
            l.Location = new Point(x, y);
            l.Size = new Size(w, h);
            l.Font = Ui.Display(size, true);
            l.ForeColor = color;
            l.BackColor = Color.Transparent;
            l.AutoEllipsis = false;
            l.UseMnemonic = false;
            l.UseCompatibleTextRendering = false;
            parent.Controls.Add(l);
            return l;
        }

        private void HeaderMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            ReleaseCapture();
            SendMessage(Handle, 0x00A1, new IntPtr(2), IntPtr.Zero);
        }

        private void OpenProfileFolder()
        {
            try
            {
                Process.Start("explorer.exe", "\"" + Path.GetDirectoryName(Ini.Path) + "\"");
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "StarMacrosNovaKey", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OpenExternal(string url)
        {
            try
            {
                if (url == "") return;
                Process.Start(url);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "StarMacrosNovaKey", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OpenWeb()
        {
            if (_web == null) return;
            if (_web.IsRunning)
            {
                OpenExternal(_web.StartUrl);
                return;
            }
            _web.EnsureStarted();
            SetEvent(L("Iniciando la web y el túnel…", "Starting the site and tunnel…"));
            WaitForWebThen(delegate { OpenExternal(_web.StartUrl); });
        }

        private void OpenKeyPage()
        {
            OpenWeb();
        }

        private void WaitForWebThen(Action action)
        {
            if (_web == null) return;
            if (_web.IsRunning)
            {
                action();
                return;
            }
            if (_webOpenTimer != null)
            {
                _webOpenTimer.Stop();
                _webOpenTimer.Dispose();
                _webOpenTimer = null;
            }
            Timer timer = new Timer();
            _webOpenTimer = timer;
            timer.Interval = 600;
            int ticks = 0;
            timer.Tick += delegate
            {
                ticks++;
                if (_web != null && _web.IsRunning)
                {
                    timer.Stop();
                    timer.Dispose();
                    if (_webOpenTimer == timer) _webOpenTimer = null;
                    action();
                }
                else if (ticks > 100)
                {
                    timer.Stop();
                    timer.Dispose();
                    if (_webOpenTimer == timer) _webOpenTimer = null;
                    SetEvent(L("La web tarda en arrancar. Revisa el estado del servicio.",
                               "The site is taking too long to start. Check the service status."));
                }
            };
            timer.Start();
        }

        private void CopyWebLink()
        {
            string link = "";
            if (_web != null && _web.PublicUrl.Length > 0) link = _web.StartUrl;
            if (link.Length == 0)
            {
                try
                {
                    if (File.Exists(KeyWebService.PublicUrlFile))
                    {
                        string[] lines = File.ReadAllLines(KeyWebService.PublicUrlFile);
                        for (int i = 0; i < lines.Length; i++)
                        {
                            string line = lines[i].Trim();
                            if (line.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                            {
                                link = line.TrimEnd('/') + "/start";
                                break;
                            }
                        }
                    }
                }
                catch
                {
                }
            }
            if (link.Length == 0) link = LocalWebUrl() + "/start";
            try
            {
                Clipboard.SetText(link);
                SetEvent(L("Enlace copiado: ", "Link copied: ") + link);
            }
            catch (Exception ex)
            {
                SetEvent(L("No se pudo copiar el enlace: ", "Could not copy the link: ") + ex.Message);
            }
        }

        private void CheckDailyKey()
        {
            if (_engine == null) return;
            string key = _keyBox != null ? _keyBox.Text.Trim().ToUpperInvariant() : _cfg.ServiceKey;
            if (key.Length == 0)
            {
                _cfg.ServiceKey = "";
                _cfg.Save();
                _engine.SetConfig(_cfg);
                _engine.License.RefreshAsync();
                SetEvent(L("Clave borrada. El macro queda bloqueado.", "Key cleared. The macro is now locked."));
                RefreshStatus();
                return;
            }
            if (!Regex.IsMatch(key, "^SM-[0-9]{8}-[A-F0-9]{8}$"))
            {
                SetEvent(L("Formato no válido. La clave debe ser SM-AAAAMMDD-XXXXXXXX.",
                           "Invalid format. The key must be SM-YYYYMMDD-XXXXXXXX."));
                return;
            }
            _cfg.ServiceKey = key;
            _cfg.Save();
            if (_keyBox != null) _keyBox.Text = key;
            _engine.SetConfig(_cfg);
            _engine.License.RefreshAsync();
            SetEvent(L("Verificando la clave contra el servidor local…",
                       "Checking the key against the local server…"));
            RefreshStatus();
        }

        private void PasteDailyKey()
        {
            try
            {
                string text = Clipboard.GetText().Trim();
                if (text.Length == 0)
                {
                    SetEvent(L("El portapapeles está vacío.", "The clipboard is empty."));
                    return;
                }
                if (_keyBox != null) _keyBox.Text = text;
                CheckDailyKey();
            }
            catch (Exception ex)
            {
                SetEvent(L("No se pudo pegar: ", "Could not paste: ") + ex.Message);
            }
        }

        private void CopyDailyKey()
        {
            string key = _keyBox != null ? _keyBox.Text.Trim() : _cfg.ServiceKey;
            if (key.Length == 0)
            {
                SetEvent(L("Todavía no hay una clave para copiar.", "There is no key to copy yet."));
                return;
            }
            try
            {
                Clipboard.SetText(key);
                SetEvent(L("Clave copiada al portapapeles.", "Key copied to the clipboard."));
            }
            catch (Exception ex)
            {
                SetEvent(L("No se pudo copiar la clave: ", "Could not copy the key: ") + ex.Message);
            }
        }

        private void OpenKeyQr()
        {
            string key = _keyBox != null ? _keyBox.Text.Trim().ToUpperInvariant() : _cfg.ServiceKey;
            if (key.Length == 0)
            {
                SetEvent(L("Obtén primero tu clave diaria en la web.", "Get your daily key on the site first."));
                OpenWeb();
                return;
            }
            if (_web == null) return;
            _web.EnsureStarted();
            WaitForWebThen(delegate
            {
                OpenExternal(_web.WebBase + "/qr/" + Uri.EscapeDataString(key) + ".svg");
            });
        }

        private void OpenKeysFolder()
        {
            try
            {
                string dir = Path.GetDirectoryName(KeyWebService.KeysPath);
                Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", "\"" + dir + "\"");
            }
            catch (Exception ex)
            {
                SetEvent(L("No se pudo abrir la carpeta: ", "Could not open the folder: ") + ex.Message);
            }
        }

        private void SaveMonetized()
        {
            if (_web == null) return;
            string url = _monetizedBox != null ? _monetizedBox.Text.Trim() : _cfg.MonetizedUrl;
            _cfg.MonetizedUrl = url;
            _cfg.Save();
            _web.SetMonetizedUrl(url);
            if (_web.State != KeyWebState.Stopped && _web.State != KeyWebState.Error)
            {
                _web.Restart();
                SetEvent(L("Enlace guardado. Reiniciando la web para aplicarlo…",
                           "Link saved. Restarting the site to apply it…"));
            }
            else
            {
                SetEvent(L("Enlace guardado.", "Link saved."));
            }
        }

        private void OpenMonetized()
        {
            string url = _monetizedBox != null ? _monetizedBox.Text.Trim() : _cfg.MonetizedUrl;
            if (url.Length == 0)
            {
                OpenWeb();
                return;
            }
            OpenExternal(url);
        }

        private void ToggleWindowsStart()
        {
            if (_loading) return;
            bool value = _startupToggle != null && _startupToggle.Value;
            _cfg.StartWithWindows = value;
            _cfg.Save();
            if (_testMode)
            {
                SetEvent(value
                    ? L("Inicio con Windows activado (modo prueba).", "Start with Windows enabled (test mode).")
                    : L("Inicio con Windows desactivado (modo prueba).", "Start with Windows disabled (test mode)."));
                return;
            }

            string error = value
                ? AutoStartManager.Install(Application.ExecutablePath)
                : AutoStartManager.Uninstall();
            if (error.Length > 0)
            {
                _loading = true;
                if (_startupToggle != null) _startupToggle.Value = !value;
                _loading = false;
                _cfg.StartWithWindows = !value;
                _cfg.Save();
                SetEvent(L("Windows no permitió cambiar el inicio automático: ",
                           "Windows could not change the automatic start: ") + error);
                return;
            }
            SetEvent(value
                ? L("Nova se abrirá en la bandeja al iniciar sesión.", "Nova will open in the tray at sign-in.")
                : L("Inicio con Windows desactivado.", "Start with Windows disabled."));
        }

        private void SyncWindowsStart()
        {
            if (_startupToggle != null && _startupToggle.Value != _cfg.StartWithWindows)
            {
                _loading = true;
                _startupToggle.Value = _cfg.StartWithWindows;
                _loading = false;
            }
            if (_testMode) return;
            try
            {
                string error = _cfg.StartWithWindows
                    ? AutoStartManager.Install(Application.ExecutablePath)
                    : AutoStartManager.Uninstall();
                if (error.Length > 0) Logger.Write("AUTO-START: " + error);
            }
            catch (Exception ex)
            {
                Logger.Write("AUTO-START exception: " + ex.Message);
            }
        }

        private void HideToTray()
        {
            Hide();
            _tray.ShowBalloonTip(1500, "StarMacrosNovaKey",
                L("Sigue en la bandeja. La web continúa online.", "Still in the tray. The site stays online."),
                ToolTipIcon.Info);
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
                if (File.Exists(Logger.Path)) Process.Start("notepad.exe", Logger.Path);
                else MessageBox.Show(L("Sin eventos todavía.", "No events yet."), "StarMacrosNovaKey",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "StarMacrosNovaKey", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
            _exitRequested = true;
            UiInvoke(delegate
            {
                try
                {
                    if (_animTimer != null) _animTimer.Stop();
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
            Ui.Round(this, 22);
            NativeInput.SetMainWindow(Handle);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Ui.Round(this, 22);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            Logger.Write("CLOSE reason=" + e.CloseReason.ToString() + " exit=" + _exitRequested);
            if (!_exitRequested && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }
            if (_animTimer != null) _animTimer.Stop();
            if (_webOpenTimer != null)
            {
                _webOpenTimer.Stop();
                _webOpenTimer.Dispose();
                _webOpenTimer = null;
            }
            if (_web != null)
            {
                _web.Dispose();
                _web = null;
            }
            if (_engine != null)
            {
                _engine.Dispose();
                _engine = null;
            }
            if (_tray != null) _tray.Visible = false;
            base.OnFormClosing(e);
        }
    }
}
