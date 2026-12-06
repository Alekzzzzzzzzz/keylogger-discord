using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows.Forms;

namespace XyronEPulseNative
{
    internal class MainForm : Form
    {
        private const int SidebarWidth = 244;
        private const int HeaderHeight = 96;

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
            "AUTO PICKAXE → E mantenida → P mantenida",
            "AUTO PICKAXE → E tap → P mantenida"
        };

        private MacroConfig _cfg;
        private MacroEngine _engine;
        private NotifyIcon _tray;
        private Icon _appIcon;
        private bool _loading;
        private string _language = "es";
        private string _section = "PANEL";
        private ComboBox _languageCombo;
        private bool _keyDownAttached;
        private readonly List<System.Windows.Forms.Button> _navButtons = new List<System.Windows.Forms.Button>();
        private readonly List<FutureCard> _animationCards = new List<FutureCard>();
        private readonly Dictionary<string, Panel> _sections = new Dictionary<string, Panel>();

        private Panel _content;
        private ParticleOverlay _particleOverlay;
        private Panel _panelSection;
        private Panel _macrosSection;
        private Panel _autoBuildSection;
        private Panel _autoPickaxeSection;
        private Panel _profilesSection;
        private Panel _settingsSection;

        private System.Windows.Forms.Label _sectionTitle;
        private System.Windows.Forms.Label _sectionSubtitle;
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
        private System.Windows.Forms.Button _pickCaptureBtn;
        private System.Windows.Forms.Button _pickNoneBtn;
        private ComboBox _pickCombo;
        private ComboBox _orderCombo;
        private TrackBar _delayTrack;
        private System.Windows.Forms.Label _delayValue;
        private NumericUpDown _holdNum;
        private ToggleSwitch _enabledToggle;
        private ToggleSwitch _onlyToggle;
        private ToggleSwitch _autoPickaxeToggle;

        // AUTOBUILD
        private ToggleSwitch _autoBuildToggle;
        private System.Windows.Forms.Button _wallCapture;
        private System.Windows.Forms.Button _floorCapture;
        private System.Windows.Forms.Button _roofCapture;
        private System.Windows.Forms.Button _rampCapture;
        private System.Windows.Forms.Button _autoClickCapture;
        private TrackBar _autoDelayTrack;
        private System.Windows.Forms.Label _autoDelayValue;
        private NumericUpDown _autoRepeatNum;
        private System.Windows.Forms.Label _autoBuildStatus;
        private System.Windows.Forms.Label _macroSummary;

        // SERVICIO / CLAVES DIARIAS
        private Panel _serviceSection;
        private ToggleSwitch _serviceToggle;
        private TextBox _serviceUrl;
        private TextBox _serviceKey;
        private TextBox _linkvertiseUrl;
        private System.Windows.Forms.Label _serviceStatus;

        private System.Windows.Forms.Timer _animTimer;
        private int _anim;

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        public MainForm(string[] args)
        {
            _cfg = MacroConfig.Load();
            _language = _cfg.Language;
            Text = "StarMacrosKeys";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1480, 920);
            MinimumSize = Size;
            MaximumSize = Size;
            BackColor = Ui.Black;
            ForeColor = Ui.Text;
            DoubleBuffered = true;
            KeyPreview = true;

            BuildUi();
            _engine = new MacroEngine(_cfg);
            AttachEngineEvents();
            _engine.Start();
            LoadControls();
            ShowSection("PANEL");

            bool admin = IsAdmin();
            _adminText.Text = admin ? "ADMIN" : "USER";
            _adminText.ForeColor = admin ? Ui.Yellow : Ui.Muted;
            Logger.Write("START v5.0 StarMacrosKeys admin=" + admin +
                         " trig=" + _cfg.TriggerKey + " sel=" + _cfg.SelectKey +
                         " autoPick=" + _cfg.AutoPickaxeEnabled + " pick=" + _cfg.PickKey +
                         " autobuild=" + _cfg.AutoBuildEnabled);

            if (!NativeInput.KeyboardInstalled || !NativeInput.MouseInstalled)
            {
                _eventText.Text = "ERROR: no se pudieron instalar los hooks";
                Logger.Write("ERROR hooks keyboard=" + NativeInput.KeyboardInstalled +
                             " mouse=" + NativeInput.MouseInstalled);
            }

            _animTimer = new System.Windows.Forms.Timer();
            _animTimer.Interval = 75;
            _animTimer.Tick += delegate(object s, EventArgs e) { AnimationTick(); };
            _animTimer.Start();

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

        private string L(string es, string en)
        {
            return _language == "en" ? en : es;
        }

        private void BuildUi()
        {
            // Sidebar
            Panel sidebar = MakePanel(0, 0, SidebarWidth, Height, Ui.Sidebar);
            sidebar.MouseDown += HeaderMouseDown;
            Controls.Add(sidebar);

            _appIcon = LoadAppIcon();
            Icon = _appIcon;
            PictureBox logo = new PictureBox();
            logo.Location = new Point(24, 18);
            logo.Size = new Size(44, 44);
            logo.SizeMode = PictureBoxSizeMode.Zoom;
            logo.BackColor = Color.Transparent;
            logo.Image = LoadAppImage();
            sidebar.Controls.Add(logo);

            AddLabel(sidebar, "STAR", 78, 22, 150, 32, 22, Ui.Yellow, true);
            AddLabel(sidebar, "MACROS", 78, 52, 150, 28, 19, Ui.YellowBright, true);
            AddLabel(sidebar, "FUTURISTIC  ·  BLACK & YELLOW", 25, 92, 196, 14, 7f, Ui.Muted, true);

            AddNav(sidebar, "P A N E L", "PANEL", 150);
            AddNav(sidebar, "M A C R O S", "MACROS", 198);
            AddNav(sidebar, "A U T O B U I L D", "AUTOBUILD", 246);
            AddNav(sidebar, "A U T O  P I C K A X E", "AUTOPICKAXE", 294);
            AddNav(sidebar, "S E R V I C I O", "SERVICIO", 342);
            AddNav(sidebar, "P E R F I L E S", "PERFILES", 390);
            AddNav(sidebar, "A J U S T E S", "AJUSTES", 438);

            AddLabel(sidebar, "1 PERFIL LOCAL", 25, 502, 196, 14, 8f, Ui.Yellow, true);
            AddLabel(sidebar, "SENDINPUT NATIVO  ·  SIN AHK", 25, 524, 198, 14, 7.5f, Ui.Muted);
            AddLabel(sidebar, "MADE BY ALEKZ", 25, Height - 82, 196, 16, 9, Ui.YellowBright, true);
            System.Windows.Forms.Button discord = Ui.MakeButton("DISCORD", 25, Height - 60, 194, 34, Ui.Field, Ui.YellowBright, 9, true);
            discord.Click += delegate(object s, EventArgs e) { OpenExternal("https://discord.gg/GZPgQEV6Q"); };
            sidebar.Controls.Add(discord);

            // Header
            Panel header = MakePanel(SidebarWidth, 0, Width - SidebarWidth, HeaderHeight, Ui.Black);
            header.MouseDown += HeaderMouseDown;
            Controls.Add(header);
            _sectionTitle = AddLabel(header, "STAR MACROS", 28, 14, 700, 32, 23, Ui.YellowBright, true);
            _sectionSubtitle = AddLabel(header, "Drag edit + autobuild + auto pickaxe.", 30, 54, 760, 18, 9.5f, Ui.Muted);

            int pillW = 224;
            Panel pill = MakePanel(header.Width - pillW - 92, 27, pillW, 42, Color.FromArgb(18, 15, 4));
            pill.BorderStyle = BorderStyle.FixedSingle;
            header.Controls.Add(pill);

            _languageCombo = Ui.MakeCombo(new string[] { "Español", "English" }, _language == "en" ? 1 : 0,
                header.Width - pillW - 92 - 116, 38, 110, 42);
            _languageCombo.SelectedIndexChanged += delegate(object s, EventArgs e)
            {
                if (_loading) return;
                SetLanguage(_languageCombo.SelectedIndex == 1 ? "en" : "es");
            };
            header.Controls.Add(_languageCombo);
            _languageCombo.BringToFront();

            AddLabel(pill, "●", 12, 7, 18, 24, 11, Ui.Yellow, true);
            _statusText = AddLabel(pill, "MACROS ACTIVE", 32, 9, 130, 20, 10, Ui.Yellow, true);
            _adminText = AddLabel(pill, "ADMIN", 168, 9, 48, 20, 8, Ui.Yellow, true);

            System.Windows.Forms.Button minBtn = Ui.MakeButton("—", header.Width - 88, 27, 38, 42, Color.FromArgb(16, 16, 12), Ui.Yellow, 12, false);
            System.Windows.Forms.Button closeBtn = Ui.MakeButton("×", header.Width - 46, 27, 38, 42, Color.FromArgb(24, 16, 4), Ui.Yellow, 13, true);
            minBtn.Click += delegate(object s, EventArgs e) { WindowState = FormWindowState.Minimized; };
            closeBtn.Click += delegate(object s, EventArgs e) { ExitApplication(); };
            header.Controls.Add(minBtn);
            header.Controls.Add(closeBtn);

            _content = MakePanel(SidebarWidth, HeaderHeight, Width - SidebarWidth, Height - HeaderHeight, Ui.Bg);
            _content.AutoScroll = true;
            _content.HorizontalScroll.Enabled = false;
            Controls.Add(_content);

            _particleOverlay = new ParticleOverlay(70);
            _content.Controls.Add(_particleOverlay);
            _particleOverlay.SendToBack();

            BuildPanelSection();
            BuildMacrosSection();
            BuildAutoBuildSection();
            BuildAutoPickaxeSection();
            BuildServiceSection();
            BuildProfilesSection();
            BuildSettingsSection();
            if (_particleOverlay != null) _particleOverlay.SendToBack();

            if (_tray == null)
            {
                _tray = new NotifyIcon();
                _tray.Text = "StarMacrosKeys";
                ContextMenuStrip menu = new ContextMenuStrip();
                menu.Items.Add(L("Mostrar", "Show"), null, delegate(object s, EventArgs e) { ShowFromTray(); });
                menu.Items.Add(L("Salir", "Exit"), null, delegate(object s, EventArgs e) { ExitApplication(); });
                _tray.ContextMenuStrip = menu;
                _tray.DoubleClick += delegate(object s, EventArgs e) { ShowFromTray(); };
                _tray.Visible = true;
            }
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

        private void BuildPanelSection()
        {
            _panelSection = MakePanel(24, 20, _content.Width - 48, _content.Height - 40, Ui.Bg);
            _panelSection.AutoScroll = true;
            _panelSection.HorizontalScroll.Enabled = false;
            _sections["PANEL"] = _panelSection;
            _content.Controls.Add(_panelSection);
            int w = _panelSection.Width;

            string[] statTitles = { "TRIGGER", "SELECT", "AUTO PICKAXE", "DELAY", "EVENTS" };
            int cardW = (w - 5 * 12) / 5;
            for (int i = 0; i < statTitles.Length; i++)
            {
                FutureCard card = MakeCard(12 + i * (cardW + 12), 0, cardW, 88, Ui.Card);
                _panelSection.Controls.Add(card);
                AddLabel(card, statTitles[i], 16, 12, cardW - 32, 14, 7.5f, Ui.Muted, true);
            }
            _statTrigger = AddLabel(_panelSection, "E", 12 + 16, 44, cardW - 32, 32, 16, Ui.YellowBright, true); _statTrigger.TextAlign = ContentAlignment.MiddleCenter; _statTrigger.BringToFront();
            _statSelect = AddLabel(_panelSection, "P", 12 + cardW + 12 + 16, 44, cardW - 32, 32, 16, Ui.YellowBright, true); _statSelect.TextAlign = ContentAlignment.MiddleCenter; _statSelect.BringToFront();
            _statPick = AddLabel(_panelSection, "MMB", 12 + 2 * (cardW + 12) + 16, 46, cardW - 32, 26, 11, Ui.Text, true); _statPick.TextAlign = ContentAlignment.MiddleCenter; _statPick.BringToFront();
            _statDelay = AddLabel(_panelSection, "1 ms", 12 + 3 * (cardW + 12) + 16, 44, cardW - 32, 32, 16, Ui.YellowBright, true); _statDelay.TextAlign = ContentAlignment.MiddleCenter; _statDelay.BringToFront();
            _statEvents = AddLabel(_panelSection, "0", 12 + 4 * (cardW + 12) + 16, 44, cardW - 32, 32, 18, Ui.Yellow, true); _statEvents.TextAlign = ContentAlignment.MiddleCenter; _statEvents.BringToFront();

            FutureCard main = MakeCard(12, 108, w - 24, 326, Ui.Card);
            main.AutoScroll = true;
            main.HorizontalScroll.Enabled = false;
            _panelSection.Controls.Add(main);
            AddLabel(main, "DRAG MACRO", 20, 14, 420, 24, 15, Ui.YellowBright, true);
            AddLabel(main, "AUTO PICKAXE → E mantenida → P mantenida hasta soltar E", 20, 40, 640, 16, 9f, Ui.Muted);

            int colW = (main.Width - 50) / 2;
            AddLabel(main, "IN-GAME EDIT / TRIGGER", 20, 72, colW, 14, 7.5f, Ui.Muted, true);
            AddLabel(main, "SELECT KEY", 30 + colW, 72, colW, 14, 7.5f, Ui.Muted, true);
            _triggerBtn = Ui.MakeButton("E  ·  CAMBIAR", 20, 90, colW, 46, Ui.Field, Ui.YellowBright, 10, true);
            _selectBtn = Ui.MakeButton("P  ·  CAMBIAR", 30 + colW, 90, colW, 46, Ui.Field, Ui.YellowBright, 10, true);
            _triggerBtn.Click += TriggerCaptureClick;
            _selectBtn.Click += SelectCaptureClick;
            main.Controls.Add(_triggerBtn);
            main.Controls.Add(_selectBtn);

            AddLabel(main, "DELAY ACCIONES (ms)", 20, 156, colW, 14, 7.5f, Ui.Muted, true);
            _delayTrack = Ui.MakeTrack(1, 1, 100, 20, 178, colW - 120, 48);
            _delayTrack.ValueChanged += delegate(object s, EventArgs e) { ApplyControls(); };
            _delayValue = AddLabel(main, "1 ms", 20 + colW - 100, 184, 88, 22, 11, Ui.YellowBright, true);
            AddLabel(main, "← 1", 20, 222, 50, 14, 8f, Ui.Muted);
            AddLabel(main, "100 →", colW - 32, 222, 60, 14, 8f, Ui.Muted);
            main.Controls.Add(_delayTrack);

            AddLabel(main, "ORDEN", 30 + colW, 156, colW, 14, 7.5f, Ui.Muted, true);
            _orderCombo = Ui.MakeCombo(OrderLabels, 0, 30 + colW, 178, colW, 46);
            _orderCombo.SelectedIndexChanged += delegate(object s, EventArgs e) { ApplyControls(); };
            main.Controls.Add(_orderCombo);

            AddLabel(main, "ENVÍO", 20, 244, colW, 14, 7.5f, Ui.Muted, true);
            AddLabel(main, "ESTADO", 30 + colW, 244, colW, 14, 7.5f, Ui.Muted, true);
            TextBox send = new TextBox();
            send.Text = "SendInput (nativo)";
            send.Location = new Point(20, 262);
            send.Size = new Size(colW, 44);
            send.ReadOnly = true;
            send.BackColor = Ui.Field;
            send.ForeColor = Ui.YellowBright;
            send.Font = Ui.Font(9f, true);
            send.TextAlign = HorizontalAlignment.Center;
            _stateText = AddLabel(main, "LISTO", 30 + colW, 262, colW, 44, 11, Ui.Yellow, true);
            main.Controls.Add(send);
            main.Controls.Add(_stateText);

            _enabledToggle = new ToggleSwitch(true);
            _enabledToggle.Location = new Point(20, 312);
            _onlyToggle = new ToggleSwitch(true);
            _onlyToggle.Location = new Point(320, 312);
            _enabledToggle.ValueChanged += delegate(object s, EventArgs e) { ApplyControls(); };
            _onlyToggle.ValueChanged += delegate(object s, EventArgs e) { ApplyControls(); };
            main.Controls.Add(_enabledToggle);
            main.Controls.Add(_onlyToggle);
            _enabledToggle.BringToFront();
            _onlyToggle.BringToFront();
            AddLabel(main, "MACRO ACTIVE", 82, 316, 190, 20, 9f, Ui.Text, true);
            AddLabel(main, "SOLO EN FORTNITE", 382, 316, 210, 20, 9f, Ui.Text, true);

            FutureCard bottom = MakeCard(12, 452, w - 24, 112, Ui.CardAlt);
            _panelSection.Controls.Add(bottom);
            int bx = 20;
            System.Windows.Forms.Button apply = Ui.MakeButton("APLICAR", bx, 28, 140, 46, Ui.Yellow, Ui.Black, 9, true); bx += 152;
            System.Windows.Forms.Button reset = Ui.MakeButton("RESTABLECER", bx, 28, 160, 46, Ui.Field, Ui.Yellow, 9, true); bx += 172;
            System.Windows.Forms.Button test = Ui.MakeButton("PROBAR", bx, 28, 130, 46, Ui.Field, Ui.YellowBright, 9, true); bx += 142;
            System.Windows.Forms.Button hide = Ui.MakeButton("OCULTAR", bx, 28, 130, 46, Ui.Field, Ui.Yellow, 9, true); bx += 142;
            System.Windows.Forms.Button elevate = Ui.MakeButton("ELEVAR", bx, 28, 130, 46, Ui.Field, Ui.Yellow, 9, true); bx += 142;
            System.Windows.Forms.Button exitBtn = Ui.MakeButton("SALIR", bx, 28, 150, 46, Ui.Field, Ui.Yellow, 9, true);
            apply.Click += delegate(object s, EventArgs e) { ApplyControls(); };
            reset.Click += delegate(object s, EventArgs e) { ResetControls(); };
            test.Click += delegate(object s, EventArgs e) { _engine.TestSequence(); };
            hide.Click += delegate(object s, EventArgs e) { HideToTray(); };
            elevate.Click += delegate(object s, EventArgs e) { Elevate(); };
            exitBtn.Click += delegate(object s, EventArgs e) { ExitApplication(); };
            bottom.Controls.Add(apply);
            bottom.Controls.Add(reset);
            bottom.Controls.Add(test);
            bottom.Controls.Add(hide);
            bottom.Controls.Add(elevate);
            bottom.Controls.Add(exitBtn);

            _eventText = AddLabel(_panelSection, "Listo. Pulsa E en Fortnite para iniciar.", 16, _panelSection.Height - 34, w - 150, 20, 9f, Ui.Muted);
            System.Windows.Forms.Label logLink = AddLabel(_panelSection, "ABRIR LOG", w - 108, _panelSection.Height - 34, 90, 20, 8, Ui.YellowBright, true);
            logLink.Cursor = Cursors.Hand;
            logLink.Click += delegate(object s, EventArgs e) { OpenLog(); };
        }

        private void BuildMacrosSection()
        {
            _macrosSection = MakePanel(24, 20, _content.Width - 48, _content.Height - 40, Ui.Bg);
            _macrosSection.AutoScroll = true;
            _macrosSection.HorizontalScroll.Enabled = false;
            _sections["MACROS"] = _macrosSection;
            _content.Controls.Add(_macrosSection);
            int w = _macrosSection.Width;

            FutureCard card = MakeCard(12, 12, w - 24, 240, Ui.Card);
            _macrosSection.Controls.Add(card);
            AddLabel(card, "MACROS", 20, 14, 300, 24, 15, Ui.YellowBright, true);
            AddLabel(card, "Estado real. Nada decorativo.", 20, 42, w - 60, 16, 9f, Ui.Muted);
            _macroSummary = AddLabel(card, "", 20, 78, w - 60, 60, 10, Ui.Text);
            System.Windows.Forms.Button test = Ui.MakeButton("PROBAR SECUENCIA", 20, 154, 190, 46, Ui.Yellow, Ui.Black, 9, true);
            System.Windows.Forms.Button log = Ui.MakeButton("ABRIR LOG", 222, 154, 150, 46, Ui.Field, Ui.Yellow, 9, true);
            System.Windows.Forms.Button reset = Ui.MakeButton("RESTABLECER", 382, 154, 160, 46, Ui.Field, Ui.Yellow, 9, true);
            test.Click += delegate(object s, EventArgs e) { _engine.TestSequence(); };
            log.Click += delegate(object s, EventArgs e) { OpenLog(); };
            reset.Click += delegate(object s, EventArgs e) { ResetControls(); };
            card.Controls.Add(test);
            card.Controls.Add(log);
            card.Controls.Add(reset);
        }

        private void BuildAutoPickaxeSection()
        {
            _autoPickaxeSection = MakePanel(24, 20, _content.Width - 48, _content.Height - 40, Ui.Bg);
            _autoPickaxeSection.AutoScroll = true;
            _autoPickaxeSection.HorizontalScroll.Enabled = false;
            _sections["AUTOPICKAXE"] = _autoPickaxeSection;
            _content.Controls.Add(_autoPickaxeSection);
            int w = _autoPickaxeSection.Width;

            FutureCard card = MakeCard(12, 12, w - 24, 330, Ui.Card);
            _autoPickaxeSection.Controls.Add(card);
            AddLabel(card, "AUTO PICKAXE", 20, 14, 300, 24, 15, Ui.YellowBright, true);
            AddLabel(card, "Saca el pico justo antes de la edición. Activable y desactivable por separado.", 20, 44, w - 60, 16, 9f, Ui.Muted);

            _autoPickaxeToggle = new ToggleSwitch(true);
            _autoPickaxeToggle.Location = new Point(w - 24 - 104 - 16, 28);
            _autoPickaxeToggle.ValueChanged += delegate(object s, EventArgs e) { ApplyControls(); };
            card.Controls.Add(_autoPickaxeToggle);
            _autoPickaxeToggle.BringToFront();
            AddLabel(card, "AUTO PICKAXE ACTIVATED", 132, 40, 180, 20, 9f, Ui.Text, true);

            int colW = (card.Width - 60) / 2;
            AddLabel(card, "BOTÓN / TECLA DEL PICO", 20, 92, colW, 14, 7.5f, Ui.Muted, true);
            AddLabel(card, "SELECTOR RÁPIDO", 30 + colW, 92, colW, 14, 7.5f, Ui.Muted, true);
            _pickCaptureBtn = Ui.MakeButton("MMB  ·  CAMBIAR", 20, 112, colW, 48, Ui.Field, Ui.YellowBright, 10, true);
            _pickCaptureBtn.TextAlign = ContentAlignment.MiddleCenter; _pickCaptureBtn.Padding = new Padding(4); _pickCaptureBtn.ForeColor = Ui.YellowBright; _pickCaptureBtn.Visible = true; _pickCaptureBtn.Click += PickCaptureClick;
            card.Controls.Add(_pickCaptureBtn);
            _pickCombo = Ui.MakeCombo(PickLabels, 0, 30 + colW, 112, colW, 48);
            _pickCombo.SelectedIndexChanged += PickComboChanged;
            card.Controls.Add(_pickCombo);

            _pickNoneBtn = Ui.MakeButton("NINGUNO", 30 + colW, 174, colW, 42, Ui.Field, Ui.Yellow, 9, true);
            _pickNoneBtn.Click += delegate(object s, EventArgs e) { _cfg.PickKey = "none"; ApplyControls(); };
            card.Controls.Add(_pickNoneBtn);

            AddLabel(card, "CLIC PICO / PULSE HOLD (ms)", 20, 178, colW, 14, 7.5f, Ui.Muted, true);
            _holdNum = Ui.MakeNumeric(1, 20, 198, colW, 42);
            _holdNum.ValueChanged += delegate(object s, EventArgs e) { ApplyControls(); };
            card.Controls.Add(_holdNum);

            AddLabel(card, "Captura cualquier tecla o botón de ratón. ESC cancela.", 20, 254, w - 60, 16, 9f, Ui.Muted);
            AddLabel(card, "Si AUTO PICKAXE está desactivado, la macro de edición no manda clic al pico.", 20, 278, w - 60, 16, 9f, Ui.Yellow, true);
        }

        private void BuildAutoBuildSection()
        {
            _autoBuildSection = MakePanel(24, 20, _content.Width - 48, _content.Height - 40, Ui.Bg);
            _autoBuildSection.AutoScroll = true;
            _autoBuildSection.HorizontalScroll.Enabled = false;
            _sections["AUTOBUILD"] = _autoBuildSection;
            _content.Controls.Add(_autoBuildSection);
            int w = _autoBuildSection.Width;

            FutureCard head = MakeCard(12, 12, w - 24, 104, Ui.Card);
            _autoBuildSection.Controls.Add(head);
            AddLabel(head, "AUTOBUILD", 20, 12, 240, 24, 15, Ui.YellowBright, true);
            AddLabel(head, "Con el modo de construir activo, pulsa tu tecla. El macro la deja pasar y envía un clic justo después.", 20, 38, w - 60, 16, 9f, Ui.Muted);
            AddLabel(head, "Mantén pulsado para seguir construyendo; se repite hasta soltar.", 20, 58, w - 60, 16, 9f, Ui.Yellow);

            _autoBuildToggle = new ToggleSwitch(false);
            _autoBuildToggle.Location = new Point(w - 24 - 104 - 16, 32);
            _autoBuildToggle.ValueChanged += delegate(object s, EventArgs e) { ApplyControls(); };
            head.Controls.Add(_autoBuildToggle);
            _autoBuildToggle.BringToFront();
            AddLabel(head, "ACTIVADO", 132, 44, 90, 20, 9f, Ui.Text, true);
            _autoBuildStatus = AddLabel(head, "", 20, 82, w - 60, 16, 8.5f, Ui.Muted);

            int cardW = (w - 60) / 2;
            int cardH = 206;
            _wallCapture = AddPieceCard("PARED", "wall", _cfg.AutoBuildWallKey, 12, 128, cardW, cardH, Ui.Yellow);
            _floorCapture = AddPieceCard("SUELO", "floor", _cfg.AutoBuildFloorKey, 36 + cardW, 128, cardW, cardH, Ui.YellowBright);
            _roofCapture = AddPieceCard("TEJADO", "roof", _cfg.AutoBuildRoofKey, 12, 128 + cardH + 16, cardW, cardH, Ui.YellowBright);
            _rampCapture = AddPieceCard("RAMPA", "ramp", _cfg.AutoBuildRampKey, 36 + cardW, 128 + cardH + 16, cardW, cardH, Ui.Yellow);

            FutureCard clickCard = MakeCard(12, 128 + 2 * (cardH + 16), w - 24, 148, Ui.Card);
            _autoBuildSection.Controls.Add(clickCard);
            AddLabel(clickCard, "CLIC DE COLOCAR", 20, 12, 260, 22, 13, Ui.YellowBright, true);
            AddLabel(clickCard, "Botón que el macro pulsa justo después. Por defecto clic izquierdo.", 20, 38, w - 60, 16, 9f, Ui.Muted);
            _autoClickCapture = Ui.MakeButton("LMB  ·  CAMBIAR", 20, 66, 230, 46, Ui.Field, Ui.YellowBright, 10, true);
            _autoClickCapture.Click += delegate(object s, EventArgs e)
            {
                if (_engine.Capturing) _engine.CancelCapture();
                else _engine.BeginCapture("autoclick");
            };
            clickCard.Controls.Add(_autoClickCapture);

            AddLabel(clickCard, "ESPERA CLIC (ms)", 280, 52, 150, 14, 7.5f, Ui.Muted, true);
            _autoDelayTrack = Ui.MakeTrack(1, 1, 100, 280, 72, 250, 46);
            _autoDelayTrack.ValueChanged += delegate(object s, EventArgs e) { ApplyControls(); };
            _autoDelayValue = AddLabel(clickCard, "1 ms", 540, 78, 90, 22, 11, Ui.YellowBright, true);
            clickCard.Controls.Add(_autoDelayTrack);

            AddLabel(clickCard, "REPETIR CADA (ms)", 650, 52, 150, 14, 7.5f, Ui.Muted, true);
            _autoRepeatNum = Ui.MakeNumeric(50, 650, 72, 120, 44);
            _autoRepeatNum.ValueChanged += delegate(object s, EventArgs e) { ApplyControls(); };
            clickCard.Controls.Add(_autoRepeatNum);
        }

        private System.Windows.Forms.Button AddPieceCard(string title, string target, string token, int x, int y, int w, int h, Color accent)
        {
            FutureCard card = MakeCard(x, y, w, h, Ui.Card);
            _autoBuildSection.Controls.Add(card);
            AddLabel(card, title, 18, 14, w - 36, 26, 16, accent, true);
            AddLabel(card, "Tecla / botón de " + title.ToLowerInvariant(), 18, 46, w - 36, 16, 9f, Ui.Muted);
            AddLabel(card, "El macro envía un clic justo después.", 18, 66, w - 36, 16, 8.5f, Ui.Muted);
            System.Windows.Forms.Button cap = Ui.MakeButton(DisplayToken(token) + "  ·  CAMBIAR", 18, 98, w - 36, 50, Ui.Field, accent, 10, true);
            cap.MinimumSize = new Size(w - 36, 50); cap.TextAlign = ContentAlignment.MiddleCenter; cap.Padding = new Padding(4); cap.ForeColor = accent; cap.Visible = true; cap.BringToFront();
            cap.Click += delegate(object s, EventArgs e)
            {
                if (_engine.Capturing) _engine.CancelCapture();
                else _engine.BeginCapture(target);
            };
            card.Controls.Add(cap);
            AddLabel(card, "Mantén pulsado = seguir construyendo", 18, 164, w - 36, 18, 8.5f, Ui.Text, true);
            return cap;
        }

        private void BuildServiceSection()
        {
            _serviceSection = MakePanel(24, 20, _content.Width - 48, _content.Height - 40, Ui.Bg);
            _serviceSection.AutoScroll = true;
            _serviceSection.HorizontalScroll.Enabled = false;
            _sections["SERVICIO"] = _serviceSection;
            _content.Controls.Add(_serviceSection);
            int w = _serviceSection.Width;

            FutureCard card = MakeCard(12, 12, w - 24, 420, Ui.Card);
            _serviceSection.Controls.Add(card);
            AddLabel(card, "SERVICIO / CLAVES DIARIAS", 20, 14, 420, 24, 15, Ui.YellowBright, true);
            AddLabel(card, "El macro se bloquea sin una clave válida. La clave caduca cada día.", 20, 44, w - 60, 16, 9f, Ui.Muted);

            _serviceToggle = new ToggleSwitch(_cfg.ServiceRequired);
            _serviceToggle.Location = new Point(w - 24 - 104 - 16, 26);
            _serviceToggle.ValueChanged += delegate(object s, EventArgs e) { ApplyControls(); };
            card.Controls.Add(_serviceToggle);
            _serviceToggle.BringToFront();
            AddLabel(card, "SERVICIO ACTIVADO", 132, 40, 140, 20, 9f, Ui.Text, true);

            AddLabel(card, "ABRIR LINKVERTISE", 20, 92, w - 60, 14, 7.5f, Ui.Muted, true);
            _linkvertiseUrl = new TextBox();
            _linkvertiseUrl.Text = _cfg.LinkvertiseUrl;
            _linkvertiseUrl.Location = new Point(20, 110);
            _linkvertiseUrl.Size = new Size(w - 240, 46);
            _linkvertiseUrl.BackColor = Ui.Field;
            _linkvertiseUrl.ForeColor = Ui.YellowBright;
            _linkvertiseUrl.Font = Ui.Font(10f, true);
            _linkvertiseUrl.BorderStyle = BorderStyle.FixedSingle;
            card.Controls.Add(_linkvertiseUrl);

            System.Windows.Forms.Button openLink = Ui.MakeButton("ABRIR LINKVERTISE", w - 200, 110, 170, 46, Ui.Yellow, Ui.Black, 10, true);
            openLink.Click += delegate(object s, EventArgs e) { OpenLinkvertise(); };
            card.Controls.Add(openLink);
            openLink.BringToFront();

            AddLabel(card, "URL DEL SERVIDOR", 20, 178, w - 60, 14, 7.5f, Ui.Muted, true);
            _serviceUrl = new TextBox();
            _serviceUrl.Text = _cfg.ServiceUrl;
            _serviceUrl.Location = new Point(20, 196);
            _serviceUrl.Size = new Size(w - 240, 46);
            _serviceUrl.BackColor = Ui.Field;
            _serviceUrl.ForeColor = Ui.YellowBright;
            _serviceUrl.Font = Ui.Font(10f, true);
            _serviceUrl.BorderStyle = BorderStyle.FixedSingle;
            card.Controls.Add(_serviceUrl);

            System.Windows.Forms.Button getKey = Ui.MakeButton("OBTENER CLAVE", w - 200, 196, 170, 46, Ui.Field, Ui.YellowBright, 10, true);
            getKey.Click += delegate(object s, EventArgs e) { OpenDailyKeyPage(); };
            card.Controls.Add(getKey);
            getKey.BringToFront();

            AddLabel(card, "CLAVE DIARIA (QR O CÓDIGO)", 20, 262, w - 60, 14, 7.5f, Ui.Muted, true);
            _serviceKey = new TextBox();
            _serviceKey.Text = _cfg.ServiceKey;
            _serviceKey.Location = new Point(20, 280);
            _serviceKey.Size = new Size(w - 240, 46);
            _serviceKey.BackColor = Ui.Field;
            _serviceKey.ForeColor = Ui.YellowBright;
            _serviceKey.Font = Ui.Font(10f, true);
            _serviceKey.BorderStyle = BorderStyle.FixedSingle;
            card.Controls.Add(_serviceKey);

            System.Windows.Forms.Button check = Ui.MakeButton("CHECK KEY", w - 200, 280, 170, 46, Ui.Yellow, Ui.Black, 10, true);
            check.Click += delegate(object s, EventArgs e) { ApplyControls(); _engine.License.RefreshAsync(); };
            card.Controls.Add(check);
            check.BringToFront();

            _serviceStatus = AddLabel(card, "SIN CLAVE DIARIA", 20, 350, w - 60, 20, 10, Ui.Yellow, true);
            AddLabel(card, "Cada día se necesita otra clave. Escanear el QR copia la clave `SM-...`.", 20, 378, w - 60, 16, 9f, Ui.Muted);
        }

        private void BuildProfilesSection()
        {
            _profilesSection = MakePanel(24, 20, _content.Width - 48, _content.Height - 40, Ui.Bg);
            _profilesSection.AutoScroll = true;
            _profilesSection.HorizontalScroll.Enabled = false;
            _sections["PERFILES"] = _profilesSection;
            _content.Controls.Add(_profilesSection);
            int w = _profilesSection.Width;

            FutureCard card = MakeCard(12, 12, w - 24, 280, Ui.Card);
            _profilesSection.Controls.Add(card);
            AddLabel(card, "PERFILES", 20, 14, 300, 24, 15, Ui.YellowBright, true);
            AddLabel(card, "Perfil local actual. Se guarda en el INI nativo.", 20, 44, w - 60, 16, 9f, Ui.Muted);
            AddLabel(card, "Perfil 1", 20, 84, w - 60, 24, 12, Ui.Text, true);
            AddLabel(card, Logger.Path, 20, 116, w - 60, 18, 8.5f, Ui.Muted);
            AddLabel(card, Ini.Path, 20, 138, w - 60, 18, 8.5f, Ui.Muted);

            System.Windows.Forms.Button save = Ui.MakeButton("GUARDAR PERFIL", 20, 184, 180, 46, Ui.Yellow, Ui.Black, 9, true);
            System.Windows.Forms.Button reload = Ui.MakeButton("RECARGAR", 210, 184, 150, 46, Ui.Field, Ui.Yellow, 9, true);
            System.Windows.Forms.Button reset = Ui.MakeButton("RESTABLECER", 370, 184, 160, 46, Ui.Field, Ui.Yellow, 9, true);
            save.Click += delegate(object s, EventArgs e) { ApplyControls(); _cfg.Save(); _eventText.Text = "Perfil guardado"; };
            reload.Click += delegate(object s, EventArgs e) { _cfg = MacroConfig.Load(); _engine.SetConfig(_cfg); LoadControls(); _eventText.Text = "Perfil recargado"; };
            reset.Click += delegate(object s, EventArgs e) { ResetControls(); };
            card.Controls.Add(save);
            card.Controls.Add(reload);
            card.Controls.Add(reset);
        }

        private void BuildSettingsSection()
        {
            _settingsSection = MakePanel(24, 20, _content.Width - 48, _content.Height - 40, Ui.Bg);
            _settingsSection.AutoScroll = true;
            _settingsSection.HorizontalScroll.Enabled = false;
            _sections["AJUSTES"] = _settingsSection;
            _content.Controls.Add(_settingsSection);
            int w = _settingsSection.Width;

            FutureCard card = MakeCard(12, 12, w - 24, 320, Ui.Card);
            _settingsSection.Controls.Add(card);
            AddLabel(card, "AJUSTES", 20, 14, 300, 24, 15, Ui.YellowBright, true);
            AddLabel(card, "La configuración se aplica y guarda automáticamente.", 20, 44, w - 60, 16, 9f, Ui.Muted);
            AddLabel(card, "Macro: " + (_cfg.Enabled ? "ACTIVA" : "PAUSADA"), 20, 84, w - 60, 18, 10, Ui.Text, true);
            AddLabel(card, "Auto pickaxe: " + (_cfg.AutoPickaxeEnabled ? "ACTIVADO" : "DESACTIVADO"), 20, 112, w - 60, 18, 10, Ui.Text, true);
            AddLabel(card, "Autobuild: " + (_cfg.AutoBuildEnabled ? "ACTIVADO" : "DESACTIVADO"), 20, 140, w - 60, 18, 10, Ui.Text, true);
            AddLabel(card, "Solo Fortnite: " + (_cfg.OnlyFortnite ? "SÍ" : "NO"), 20, 168, w - 60, 18, 10, Ui.Text, true);
            AddLabel(card, "Envío nativo: SendInput", 20, 196, w - 60, 18, 10, Ui.Text, true);
            AddLabel(card, "Sin dependencias: no necesita AutoHotkey.", 20, 224, w - 60, 18, 10, Ui.Muted, true);

            System.Windows.Forms.Button goPanel = Ui.MakeButton("VOLVER A PANEL", 20, 262, 180, 46, Ui.Yellow, Ui.Black, 9, true);
            System.Windows.Forms.Button goAuto = Ui.MakeButton("ABRIR AUTOBUILD", 210, 262, 200, 46, Ui.Field, Ui.Yellow, 9, true);
            System.Windows.Forms.Button reset = Ui.MakeButton("RESTABLECER TODO", 420, 262, 200, 46, Ui.Field, Ui.Yellow, 9, true);
            goPanel.Click += delegate(object s, EventArgs e) { ShowSection("PANEL"); };
            goAuto.Click += delegate(object s, EventArgs e) { ShowSection("AUTOBUILD"); };
            reset.Click += delegate(object s, EventArgs e) { ResetControls(); };
            card.Controls.Add(goPanel);
            card.Controls.Add(goAuto);
            card.Controls.Add(reset);
        }

        private void SetLanguage(string language)
        {
            _language = language == "en" ? "en" : "es";
            _cfg.Language = _language;
            _cfg.Save();
            if (_engine != null) _engine.SetConfig(_cfg);
            RebuildUi();
        }

        private void RebuildUi()
        {
            string section = _section;
            _loading = true;
            _animationCards.Clear();
            _navButtons.Clear();
            _sections.Clear();
            Controls.Clear();
            _panelSection = null;
            _macrosSection = null;
            _autoBuildSection = null;
            _autoPickaxeSection = null;
            _serviceSection = null;
            _profilesSection = null;
            _settingsSection = null;
            _eventText = null;
            _particleOverlay = null;
            BuildUi();
            _loading = false;
            LoadControls();
            ShowSection(section);
            if (_language == "en") ApplyEnglishToControls(Controls);
            if (_languageCombo != null)
            {
                _loading = true;
                _languageCombo.SelectedIndex = _language == "en" ? 1 : 0;
                _loading = false;
            }
            NativeInput.SetMainWindow(Handle);
            Ui.Round(this, 18);
        }

        private static void ApplyEnglishToControls(Control.ControlCollection controls)
        {
            foreach (Control c in controls)
            {
                if (c is System.Windows.Forms.Label || c is System.Windows.Forms.Button)
                {
                    string t = c.Text;
                    if (t == "STAR") { }
                    else if (t == "P A N E L") c.Text = "PANEL";
                    else if (t == "M A C R O S") c.Text = "MACROS";
                    else if (t == "A U T O B U I L D") c.Text = "AUTOBUILD";
                    else if (t == "A U T O  P I C K A X E") c.Text = "AUTO PICKAXE";
                    else if (t == "S E R V I C I O") c.Text = "SERVICE";
                    else if (t == "P E R F I L E S") c.Text = "PROFILES";
                    else if (t == "A J U S T E S") c.Text = "SETTINGS";
                    else if (t == "SERVICIO / CLAVES DIARIAS") c.Text = "SERVICE / DAILY KEYS";
                    else if (t == "SERVICIO ACTIVADO") c.Text = "SERVICE ENABLED";
                    else if (t == "ABRIR LINKVERTISE") c.Text = "OPEN LINKVERTISE";
                    else if (t == "OBTENER CLAVE") c.Text = "GET KEY";
                    else if (t == "CHECK KEY") c.Text = "CHECK KEY";
                    else if (t == "CLAVE DIARIA (QR O CÓDIGO)") c.Text = "DAILY KEY (QR OR CODE)";
                    else if (t == "SIN CLAVE DIARIA") c.Text = "NO DAILY KEY";
                    else if (t == "DRAG MACRO") c.Text = "DRAG MACRO";
                    else if (t == "SINGLE EDIT MACRO") c.Text = "DRAG MACRO";
                    else if (t == "AUTO PICKAXE") c.Text = "AUTO PICKAXE";
                    else if (t == "AUTO PICKAXE ACTIVATED") c.Text = "AUTO PICKAXE ACTIVATED";
                    else if (t == "MACRO ACTIVE") c.Text = "MACRO ACTIVE";
                    else if (t == "SOLO EN FORTNITE") c.Text = "FORTNITE ONLY";
                    else if (t == "APLICAR") c.Text = "APPLY";
                    else if (t == "RESTABLECER") c.Text = "RESET";
                    else if (t == "RESTABLECER TODO") c.Text = "RESET ALL";
                    else if (t == "PROBAR") c.Text = "TEST";
                    else if (t == "PROBAR SECUENCIA") c.Text = "TEST SEQUENCE";
                    else if (t == "OCULTAR") c.Text = "HIDE";
                    else if (t == "ELEVAR") c.Text = "ELEVATE";
                    else if (t == "SALIR") c.Text = "EXIT";
                    else if (t == "ABRIR LOG") c.Text = "OPEN LOG";
                    else if (t == "PARED") c.Text = "WALL";
                    else if (t == "SUELO") c.Text = "FLOOR";
                    else if (t == "TEJADO") c.Text = "ROOF";
                    else if (t == "RAMPA") c.Text = "RAMP";
                    else if (t == "CAMBIAR") c.Text = "CHANGE";
                    else if (t.EndsWith("· CAMBIAR")) c.Text = t.Substring(0, t.Length - 9) + "· CHANGE";
                    else if (t == "ORDEN") c.Text = "ORDER";
                    else if (t == "ENVÍO") c.Text = "SEND";
                    else if (t == "ESTADO") c.Text = "STATUS";
                    else if (t == "LISTO") c.Text = "READY";
                    else if (t == "SendInput (nativo)") c.Text = "SendInput (native)";
                    else if (t == "MACROS ACTIVE") c.Text = "MACROS ACTIVE";
                    else if (t == "MACROS PAUSED") c.Text = "MACROS PAUSED";
                    else if (t == "CAPTURANDO…") c.Text = "CAPTURING…";
                    else if (t == "PERFIL LOCAL") c.Text = "LOCAL PROFILE";
                    else if (t == "GUARDAR PERFIL") c.Text = "SAVE PROFILE";
                    else if (t == "RECARGAR") c.Text = "RELOAD";
                    else if (t == "VOLVER A PANEL") c.Text = "BACK TO PANEL";
                    else if (t == "ABRIR AUTOBUILD") c.Text = "OPEN AUTOBUILD";
                }
                if (c.Controls.Count > 0) ApplyEnglishToControls(c.Controls);
            }
        }

        private void AddNav(Panel parent, string text, string section, int y)
        {
            System.Windows.Forms.Button b = new System.Windows.Forms.Button();
            b.Text = text;
            b.Location = new Point(14, y);
            b.Size = new Size(SidebarWidth - 28, 38);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = Color.FromArgb(80, 65, 12);
            b.BackColor = Color.Transparent;
            b.ForeColor = Ui.Muted;
            b.Font = Ui.Font(8.5f, true);
            b.TextAlign = ContentAlignment.MiddleLeft;
            b.Padding = new Padding(14, 0, 0, 0);
            b.Cursor = Cursors.Hand;
            b.Click += delegate(object s, EventArgs e) { ShowSection(section); };
            b.MouseEnter += delegate(object s, EventArgs e) { b.BackColor = Color.FromArgb(30, 26, 8); b.ForeColor = Ui.YellowBright; };
            b.MouseLeave += delegate(object s, EventArgs e) { b.BackColor = (_section == section) ? Color.FromArgb(30, 26, 8) : Color.Transparent; b.ForeColor = (_section == section) ? Ui.Yellow : Ui.Muted; };
            parent.Controls.Add(b);
            _navButtons.Add(b);
        }

        private void ShowSection(string section)
        {
            _section = section;
            foreach (KeyValuePair<string, Panel> kv in _sections)
                kv.Value.Visible = kv.Key == section;

            _sectionTitle.Text = section == "AUTOBUILD" ? "AUTOBUILD" :
                                 section == "AUTOPICKAXE" ? "AUTO PICKAXE" :
                                 section == "SERVICIO" ? "SERVICIO / CLAVES" :
                                 section == "PERFILES" ? "PERFILES" :
                                 section == "AJUSTES" ? "AJUSTES" :
                                 section == "MACROS" ? "MACROS" : "STAR MACROS";
            _sectionSubtitle.Text = section == "AUTOBUILD"
                ? "Clic automático justo después de pared, suelo, tejado o rampa."
                : section == "AUTOPICKAXE" ? "Saca el pico justo antes de la edición. Activable y desactivable."
                : section == "SERVICIO" ? "Clave diaria, QR, Linkvertise y servidor."
                : section == "PERFILES" ? "Perfil local nativo, sin AutoHotkey."
                : section == "AJUSTES" ? "Configuración guardada en el INI nativo."
                : section == "MACROS" ? "Secuencia de edición y log."
                : "Drag edit + autobuild + auto pickaxe.  •  by Alekz";

            for (int i = 0; i < _navButtons.Count; i++)
            {
                System.Windows.Forms.Button b = _navButtons[i];
                bool active = b.Text.Replace(" ", "").Equals(section, StringComparison.OrdinalIgnoreCase);
                b.BackColor = active ? Color.FromArgb(30, 26, 8) : Color.Transparent;
                b.ForeColor = active ? Ui.Yellow : Ui.Muted;
                b.FlatAppearance.BorderColor = active ? Ui.Yellow : Color.FromArgb(80, 65, 12);
            }
            RefreshStatus();
        }

        private void AnimationTick()
        {
            _anim++;
            if (_particleOverlay != null) _particleOverlay.Tick();
            for (int i = 0; i < _animationCards.Count; i++)
            {
                _animationCards[i].AnimationFrame = _anim + i * 3;
                _animationCards[i].Invalidate();
            }
            if (_statusText != null && _cfg != null)
                _statusText.ForeColor = _anim % 2 == 0 ? Ui.Yellow : Ui.YellowBright;
        }

        private void AttachEngineEvents()
        {
            _engine.StateChanged += delegate { UiInvoke(RefreshStatus); };
            _engine.EventMessage += delegate(string text) { UiInvoke(delegate { if (_eventText != null) _eventText.Text = text; }); };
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
                    _eventText.Text = "Capturado: " + DisplayToken(token);
                });
            };
            _engine.CaptureCancelled += delegate
            {
                UiInvoke(delegate { LoadControls(); _eventText.Text = "Captura cancelada"; });
            };
            _engine.ExitRequested += ExitApplication;
            _engine.License.Changed += delegate { UiInvoke(RefreshStatus); };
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
            _delayTrack.Value = Math.Max(1, Math.Min(100, _cfg.DelayMs));
            _delayValue.Text = _delayTrack.Value + " ms";
            _orderCombo.SelectedIndex = _cfg.Order == 2 ? 1 : 0;
            _enabledToggle.Value = _cfg.Enabled;
            _onlyToggle.Value = _cfg.OnlyFortnite;

            if (_autoPickaxeToggle != null)
            {
                _autoPickaxeToggle.Value = _cfg.AutoPickaxeEnabled;
                _pickCaptureBtn.Text = DisplayToken(_cfg.PickKey) + "  ·  CAMBIAR";
                _pickCombo.SelectedIndex = IndexOfToken(PickTokens, _cfg.PickKey);
                _holdNum.Value = _cfg.PulseHoldMs;
            }

            if (_autoBuildToggle != null)
            {
                _autoBuildToggle.Value = _cfg.AutoBuildEnabled;
                _wallCapture.Text = DisplayToken(_cfg.AutoBuildWallKey) + "  ·  CAMBIAR";
                _floorCapture.Text = DisplayToken(_cfg.AutoBuildFloorKey) + "  ·  CAMBIAR";
                _roofCapture.Text = DisplayToken(_cfg.AutoBuildRoofKey) + "  ·  CAMBIAR";
                _rampCapture.Text = DisplayToken(_cfg.AutoBuildRampKey) + "  ·  CAMBIAR";
                _autoClickCapture.Text = DisplayToken(_cfg.AutoBuildClickKey) + "  ·  CAMBIAR";
                _autoDelayTrack.Value = Math.Max(1, Math.Min(100, _cfg.AutoBuildDelayMs));
                _autoDelayValue.Text = _autoDelayTrack.Value + " ms";
                _autoRepeatNum.Value = _cfg.AutoBuildRepeatMs;
            }
            if (_serviceToggle != null)
            {
                _serviceToggle.Value = _cfg.ServiceRequired;
                _serviceUrl.Text = _cfg.ServiceUrl;
                _serviceKey.Text = _cfg.ServiceKey;
                _linkvertiseUrl.Text = _cfg.LinkvertiseUrl;
            }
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

        private void ApplyControls()
        {
            if (_loading || _engine == null) return;
            _cfg.Enabled = _enabledToggle.Value;
            _cfg.OnlyFortnite = _onlyToggle.Value;
            _cfg.TriggerKey = NativeInput.NormalizeToken(_cfg.TriggerKey);
            _cfg.SelectKey = NativeInput.NormalizeToken(_cfg.SelectKey);
            _cfg.PickKey = NativeInput.NormalizeToken(_cfg.PickKey);
            if (_cfg.PickKey == "") _cfg.PickKey = "MButton";
            _cfg.DelayMs = _delayTrack.Value;
            _cfg.PulseHoldMs = (int)_holdNum.Value;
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
                _cfg.AutoBuildDelayMs = _autoDelayTrack.Value;
                _cfg.AutoBuildRepeatMs = Math.Max(1, (int)_autoRepeatNum.Value);
            }

            if (_serviceToggle != null)
            {
                _cfg.ServiceRequired = _serviceToggle.Value;
                _cfg.ServiceUrl = _serviceUrl.Text.Trim().TrimEnd('/');
                _cfg.ServiceKey = _serviceKey.Text.Trim();
                _cfg.LinkvertiseUrl = _linkvertiseUrl.Text.Trim();
            }

            _cfg.Save();
            _engine.SetConfig(_cfg);
            RefreshStatus();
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
            _stateText.Text = _engine.SelectHeld ? "P MANTENIDA" :
                              (_engine.TriggerHeld ? "E MANTENIDA" :
                              (_engine.Capturing ? "CAPTURANDO…" : "LISTO"));
            _stateText.ForeColor = _engine.Capturing ? Ui.YellowBright : (_engine.SelectHeld || _engine.TriggerHeld ? Ui.Yellow : Ui.Text);
            _statTrigger.Text = DisplayToken(_cfg.TriggerKey);
            _statSelect.Text = DisplayToken(_cfg.SelectKey);
            _statPick.Text = DisplayToken(_cfg.PickKey);
            _statDelay.Text = _cfg.DelayMs + " ms";
            _statEvents.Text = _engine.FireCount.ToString();
            _triggerBtn.Text = DisplayToken(_cfg.TriggerKey) + "  ·  CAMBIAR";
            _selectBtn.Text = DisplayToken(_cfg.SelectKey) + "  ·  CAMBIAR";
            if (_delayValue != null) _delayValue.Text = _delayTrack.Value + " ms";
            if (_autoDelayValue != null) _autoDelayValue.Text = _autoDelayTrack.Value + " ms";
            if (_pickCaptureBtn != null) _pickCaptureBtn.Text = DisplayToken(_cfg.PickKey) + "  ·  CAMBIAR";

            if (_autoBuildStatus != null)
            {
                _autoBuildStatus.Text = (_cfg.AutoBuildEnabled ? "ACTIVADO" : "DESACTIVADO") +
                    "  ·  " + DisplayToken(_cfg.AutoBuildWallKey) + "/" +
                    DisplayToken(_cfg.AutoBuildFloorKey) + "/" +
                    DisplayToken(_cfg.AutoBuildRoofKey) + "/" +
                    DisplayToken(_cfg.AutoBuildRampKey) + " → " +
                    DisplayToken(_cfg.AutoBuildClickKey);
            }
            if (_macroSummary != null)
            {
                _macroSummary.Text = "Disparador: " + DisplayToken(_cfg.TriggerKey) +
                    "   Selección: " + DisplayToken(_cfg.SelectKey) +
                    "   Auto pickaxe: " + (_cfg.AutoPickaxeEnabled ? "ON" : "OFF") +
                    "\r\nOrden: " + (_cfg.Order == 1 ? "E mantenida → P mantenida" : "E tap → P mantenida") +
                    "   Delay: " + _cfg.DelayMs + " ms   Envío: SendInput" +
                    "\r\nServicio: " + _engine.License.StatusText;
            }
            if (_serviceStatus != null) _serviceStatus.Text = _engine.License.StatusText;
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
            return new Bitmap(44, 44);
        }

        private static Panel MakePanel(int x, int y, int w, int h, Color back)
        {
            Panel p = new Panel();
            p.Location = new Point(x, y);
            p.Size = new Size(w, h);
            p.BackColor = back;
            p.BorderStyle = BorderStyle.None;
            return p;
        }

        private FutureCard MakeCard(int x, int y, int w, int h, Color back)
        {
            FutureCard p = new FutureCard(back, Ui.Border);
            p.Location = new Point(x, y);
            p.Size = new Size(w, h);
            _animationCards.Add(p);
            return p;
        }

        private static System.Windows.Forms.Label AddLabel(Control parent, string text, int x, int y, int w, int h,
            float size, Color color, bool bold = false)
        {
            System.Windows.Forms.Label l = Ui.MakeLabel(text, x, y, w, h, size, color, bold);
            parent.Controls.Add(l);
            return l;
        }

        private void HeaderMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            ReleaseCapture();
            SendMessage(Handle, 0x00A1, new IntPtr(2), IntPtr.Zero);
        }

        private void OpenLinkvertise()
        {
            ApplyControls();
            string url = _linkvertiseUrl.Text.Trim();
            if (url == "") url = _cfg.ServiceUrl + "/start";
            OpenExternal(url);
        }

        private void OpenDailyKeyPage()
        {
            ApplyControls();
            string url = _cfg.ServiceUrl + "/start";
            OpenExternal(url);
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
                MessageBox.Show(ex.Message, "StarMacrosKeys", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void HideToTray()
        {
            Hide();
            _tray.ShowBalloonTip(1500, "StarMacrosKeys", "Oculto en la bandeja.", ToolTipIcon.Info);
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
                else MessageBox.Show("Sin eventos todavía.", "StarMacrosKeys", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "StarMacrosKeys", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
            Ui.Round(this, 18);
            NativeInput.SetMainWindow(Handle);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_animTimer != null) _animTimer.Stop();
            if (_engine != null) _engine.Dispose();
            if (_tray != null) _tray.Visible = false;
            base.OnFormClosing(e);
        }
    }
}

