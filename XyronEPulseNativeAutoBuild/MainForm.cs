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
        private const int SidebarWidth = 232;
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
            "Pico → E mantenida → P mantenida",
            "Pico → E tap → P mantenida"
        };

        private MacroConfig _cfg;
        private MacroEngine _engine;
        private NotifyIcon _tray;
        private bool _loading;
        private string _section = "PANEL";
        private readonly List<System.Windows.Forms.Button> _navButtons = new List<System.Windows.Forms.Button>();
        private readonly Dictionary<string, Panel> _sections = new Dictionary<string, Panel>();

        private Panel _content;
        private Panel _panelSection;
        private Panel _macrosSection;
        private Panel _autoBuildSection;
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
        private NumericUpDown _delayNum;
        private NumericUpDown _holdNum;
        private NumericUpDown _maxNum;
        private ToggleSwitch _enabledToggle;
        private ToggleSwitch _onlyToggle;

        // AUTOBUILD
        private ToggleSwitch _autoBuildToggle;
        private System.Windows.Forms.Button _wallCapture;
        private System.Windows.Forms.Button _floorCapture;
        private System.Windows.Forms.Button _roofCapture;
        private System.Windows.Forms.Button _rampCapture;
        private System.Windows.Forms.Button _autoClickCapture;
        private NumericUpDown _autoDelayNum;
        private NumericUpDown _autoRepeatNum;
        private System.Windows.Forms.Label _autoBuildStatus;
        private System.Windows.Forms.Label _macroSummary;

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        public MainForm(string[] args)
        {
            _cfg = MacroConfig.Load();
            Text = "Xyron E-Pulse AutoBuild";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1440, 900);
            MinimumSize = Size;
            MaximumSize = Size;
            BackColor = Ui.Bg;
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
            _adminText.ForeColor = admin ? Ui.Green : Ui.Muted;
            Logger.Write("START v3.0 AUTOBUILD NATIVE admin=" + admin +
                         " trig=" + _cfg.TriggerKey + " sel=" + _cfg.SelectKey +
                         " pick=" + _cfg.PickKey + " autobuild=" + _cfg.AutoBuildEnabled);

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
            // Sidebar
            Panel sidebar = MakePanel(0, 0, SidebarWidth, Height, Ui.Sidebar);
            sidebar.MouseDown += HeaderMouseDown;
            Controls.Add(sidebar);
            AddLabel(sidebar, "XYRON", 24, 24, 176, 34, 21, Ui.Cyan, true);
            AddLabel(sidebar, "T E C H N O L O G I E S", 25, 60, 188, 16, 7.5f, Ui.Muted, true);
            AddLabel(sidebar, "NEXT GEN MACRO ENGINE", 25, 86, 190, 14, 7f, Color.FromArgb(77, 109, 116));

            AddNav(sidebar, "P A N E L", "PANEL", 138);
            AddNav(sidebar, "M A C R O S", "MACROS", 184);
            AddNav(sidebar, "A U T O B U I L D", "AUTOBUILD", 230);
            AddNav(sidebar, "P E R F I L E S", "PERFILES", 276);
            AddNav(sidebar, "A J U S T E S", "AJUSTES", 322);

            AddLabel(sidebar, "1 PERFIL LOCAL", 25, 392, 180, 14, 8f, Ui.Green, true);
            AddLabel(sidebar, "CONFIG NATIVA  ·  SIN AHK", 25, 414, 190, 14, 7.5f, Ui.Muted);
            AddLabel(sidebar, "v3.0 AUTOBUILD", 25, Height - 44, 190, 16, 8f, Ui.Muted);

            // Header
            Panel header = MakePanel(SidebarWidth, 0, Width - SidebarWidth, HeaderHeight, Color.FromArgb(9, 20, 24));
            header.MouseDown += HeaderMouseDown;
            Controls.Add(header);
            _sectionTitle = AddLabel(header, "PANEL", 28, 14, 600, 32, 23, Ui.Text, true);
            _sectionSubtitle = AddLabel(header, "Configura tu macro de edición y autobuild.", 30, 52, 640, 18, 9.5f, Ui.Cyan);

            Panel pill = MakePanel(Width - 238 - 32, 27, 238, 40, Color.FromArgb(14, 36, 25));
            pill.BorderStyle = BorderStyle.FixedSingle;
            header.Controls.Add(pill);
            AddLabel(pill, "●", 12, 6, 18, 24, 11, Ui.Green, true);
            _statusText = AddLabel(pill, "MACROS ACTIVE", 32, 8, 150, 20, 10, Ui.Green, true);
            _adminText = AddLabel(pill, "ADMIN", 186, 8, 44, 20, 8, Ui.Green, true);

            System.Windows.Forms.Button minBtn = Ui.MakeButton("—", Width - SidebarWidth - 96, 29, 36, 36,
                Color.FromArgb(18, 36, 40), Ui.Muted, 12, false);
            System.Windows.Forms.Button closeBtn = Ui.MakeButton("×", Width - SidebarWidth - 52, 29, 36, 36,
                Color.FromArgb(53, 25, 31), Ui.Red, 13, true);
            minBtn.Click += delegate(object s, EventArgs e) { WindowState = FormWindowState.Minimized; };
            closeBtn.Click += delegate(object s, EventArgs e) { ExitApplication(); };
            header.Controls.Add(minBtn);
            header.Controls.Add(closeBtn);

            // Content
            _content = MakePanel(SidebarWidth, HeaderHeight, Width - SidebarWidth, Height - HeaderHeight, Ui.Bg);
            Controls.Add(_content);

            BuildPanelSection();
            BuildMacrosSection();
            BuildAutoBuildSection();
            BuildProfilesSection();
            BuildSettingsSection();

            // Bandeja
            _tray = new NotifyIcon();
            _tray.Icon = SystemIcons.Application;
            _tray.Text = "Xyron E-Pulse AutoBuild";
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
        }

        private void BuildPanelSection()
        {
            _panelSection = MakePanel(24, 20, _content.Width - 48, _content.Height - 40, Ui.Bg);
            _sections["PANEL"] = _panelSection;
            _content.Controls.Add(_panelSection);
            int w = _panelSection.Width;

            // Stats
            string[] statTitles = { "TRIGGER", "SELECT", "PICKAXE", "DELAY", "EVENTS" };
            int cardW = (w - 5 * 12) / 5;
            for (int i = 0; i < statTitles.Length; i++)
            {
                Panel card = MakeCard(12 + i * (cardW + 12), 0, cardW, 88, Ui.Card);
                _panelSection.Controls.Add(card);
                AddLabel(card, statTitles[i], 16, 12, cardW - 32, 14, 7.5f, Ui.Muted, true);
            }
            _statTrigger = AddLabel(_panelSection, "E", 12 + 16, 44, cardW - 32, 32, 20, Ui.Cyan, true);
            _statSelect = AddLabel(_panelSection, "P", 12 + cardW + 12 + 16, 44, cardW - 32, 32, 20, Ui.Cyan, true);
            _statPick = AddLabel(_panelSection, "MMB", 12 + 2 * (cardW + 12) + 16, 46, cardW - 32, 26, 13, Ui.Text, true);
            _statDelay = AddLabel(_panelSection, "1 ms", 12 + 3 * (cardW + 12) + 16, 46, cardW - 32, 26, 13, Ui.Text, true);
            _statEvents = AddLabel(_panelSection, "0", 12 + 4 * (cardW + 12) + 16, 44, cardW - 32, 32, 20, Ui.Green, true);

            // Main card
            Panel main = MakeCard(12, 108, w - 24, 330, Ui.Card);
            _panelSection.Controls.Add(main);
            AddLabel(main, "SINGLE EDIT MACRO", 20, 14, 420, 24, 15, Ui.Text, true);
            AddLabel(main, "Pico → E mantenida → P mantenida hasta soltar E", 20, 40, 560, 16, 9f, Ui.Muted);

            int colW = (main.Width - 60) / 3;
            AddLabel(main, "IN-GAME EDIT / TRIGGER", 20, 72, colW, 14, 7.5f, Ui.Muted, true);
            AddLabel(main, "SELECT KEY", 30 + colW, 72, colW, 14, 7.5f, Ui.Muted, true);
            AddLabel(main, "PICKAXE BUTTON", 40 + 2 * colW, 72, colW, 14, 7.5f, Ui.Muted, true);

            _triggerBtn = Ui.MakeButton("E  ·  CAMBIAR", 20, 90, colW, 38, Ui.Field, Ui.Cyan, 10, true);
            _selectBtn = Ui.MakeButton("P  ·  CAMBIAR", 30 + colW, 90, colW, 38, Ui.Field, Ui.Cyan, 10, true);
            _triggerBtn.Click += TriggerCaptureClick;
            _selectBtn.Click += SelectCaptureClick;
            main.Controls.Add(_triggerBtn);
            main.Controls.Add(_selectBtn);

            // Botón del pico: ahora se puede CAPTURAR, no solo elegir.
            _pickCaptureBtn = Ui.MakeButton("MMB  ·  CAMBIAR", 40 + 2 * colW, 90, colW / 2 - 4, 38, Ui.Field, Ui.Cyan, 9, true);
            _pickNoneBtn = Ui.MakeButton("NINGUNO", 40 + 2 * colW + colW / 2 + 4, 90, colW / 2 - 4, 38,
                Ui.Field, Ui.Muted, 8, true);
            _pickCaptureBtn.Click += PickCaptureClick;
            _pickNoneBtn.Click += delegate(object s, EventArgs e)
            {
                _cfg.PickKey = "none";
                ApplyControls();
            };
            main.Controls.Add(_pickCaptureBtn);
            main.Controls.Add(_pickNoneBtn);

            _pickCombo = Ui.MakeCombo(PickLabels, 0, 40 + 2 * colW, 132, colW, 30);
            _pickCombo.SelectedIndexChanged += PickComboChanged;
            main.Controls.Add(_pickCombo);

            AddLabel(main, "ESPERA (ms)", 20, 172, colW, 14, 7.5f, Ui.Muted, true);
            AddLabel(main, "CLIC PICO (ms)", 30 + colW, 172, colW, 14, 7.5f, Ui.Muted, true);
            AddLabel(main, "SUELTO SEGURO (ms)", 40 + 2 * colW, 172, colW, 14, 7.5f, Ui.Muted, true);
            _delayNum = Ui.MakeNumeric(1, 20, 190, colW, 34);
            _holdNum = Ui.MakeNumeric(1, 30 + colW, 190, colW, 34);
            _maxNum = Ui.MakeNumeric(2000, 40 + 2 * colW, 190, colW, 34);
            _delayNum.ValueChanged += delegate(object s, EventArgs e) { ApplyControls(); };
            _holdNum.ValueChanged += delegate(object s, EventArgs e) { ApplyControls(); };
            _maxNum.ValueChanged += delegate(object s, EventArgs e) { ApplyControls(); };
            main.Controls.Add(_delayNum);
            main.Controls.Add(_holdNum);
            main.Controls.Add(_maxNum);

            AddLabel(main, "ORDEN", 20, 236, colW, 14, 7.5f, Ui.Muted, true);
            AddLabel(main, "ENVÍO", 30 + colW, 236, colW, 14, 7.5f, Ui.Muted, true);
            AddLabel(main, "ESTADO", 40 + 2 * colW, 236, colW, 14, 7.5f, Ui.Muted, true);
            _orderCombo = Ui.MakeCombo(OrderLabels, 0, 20, 254, colW, 34);
            _orderCombo.SelectedIndexChanged += delegate(object s, EventArgs e) { ApplyControls(); };
            TextBox send = new TextBox();
            send.Text = "SendInput (nativo)";
            send.Location = new Point(30 + colW, 254);
            send.Size = new Size(colW, 34);
            send.ReadOnly = true;
            send.BackColor = Ui.Field;
            send.ForeColor = Ui.Text;
            send.Font = Ui.Font(9f, true);
            send.TextAlign = HorizontalAlignment.Center;
            _stateText = AddLabel(main, "LISTO", 40 + 2 * colW, 254, colW, 34, 11, Ui.Green, true);
            main.Controls.Add(_orderCombo);
            main.Controls.Add(send);
            main.Controls.Add(_stateText);

            // Toggles
            _enabledToggle = new ToggleSwitch(true);
            _enabledToggle.Location = new Point(20, 300);
            _onlyToggle = new ToggleSwitch(true);
            _onlyToggle.Location = new Point(300, 300);
            _enabledToggle.ValueChanged += delegate(object s, EventArgs e) { ApplyControls(); };
            _onlyToggle.ValueChanged += delegate(object s, EventArgs e) { ApplyControls(); };
            main.Controls.Add(_enabledToggle);
            main.Controls.Add(_onlyToggle);
            AddLabel(main, "MACRO ACTIVE", 82, 304, 190, 20, 9f, Ui.Text, true);
            AddLabel(main, "SOLO EN FORTNITE", 362, 304, 210, 20, 9f, Ui.Text, true);

            // Bottom actions
            Panel bottom = MakeCard(12, 454, w - 24, 96, Ui.CardAlt);
            _panelSection.Controls.Add(bottom);
            int bx = 20;
            System.Windows.Forms.Button apply = Ui.MakeButton("APLICAR", bx, 24, 130, 40, Ui.Green, Ui.Bg, 9, true); bx += 142;
            System.Windows.Forms.Button reset = Ui.MakeButton("RESTABLECER", bx, 24, 150, 40, Color.FromArgb(19, 40, 45), Ui.Cyan, 9, true); bx += 162;
            System.Windows.Forms.Button test = Ui.MakeButton("PROBAR", bx, 24, 120, 40, Color.FromArgb(19, 40, 45), Ui.Cyan, 9, true); bx += 132;
            System.Windows.Forms.Button hide = Ui.MakeButton("OCULTAR", bx, 24, 120, 40, Color.FromArgb(19, 40, 45), Ui.Text, 9, true); bx += 132;
            System.Windows.Forms.Button elevate = Ui.MakeButton("ELEVAR", bx, 24, 120, 40, Color.FromArgb(19, 40, 45), Ui.Text, 9, true); bx += 132;
            System.Windows.Forms.Button exitBtn = Ui.MakeButton("SALIR", bx, 24, 140, 40, Color.FromArgb(53, 25, 31), Ui.Red, 9, true);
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
            System.Windows.Forms.Label logLink = AddLabel(_panelSection, "ABRIR LOG", w - 108, _panelSection.Height - 34, 90, 20, 8, Ui.Cyan, true);
            logLink.Cursor = Cursors.Hand;
            logLink.Click += delegate(object s, EventArgs e) { OpenLog(); };
        }

        private void BuildMacrosSection()
        {
            _macrosSection = MakePanel(24, 20, _content.Width - 48, _content.Height - 40, Ui.Bg);
            _sections["MACROS"] = _macrosSection;
            _content.Controls.Add(_macrosSection);
            int w = _macrosSection.Width;

            Panel card = MakeCard(12, 12, w - 24, 220, Ui.Card);
            _macrosSection.Controls.Add(card);
            AddLabel(card, "MACROS", 20, 14, 300, 24, 15, Ui.Text, true);
            AddLabel(card, "Estado real de tu macro de edición. No hay apartados decorativos.", 20, 42, w - 60, 16, 9f, Ui.Muted);
            _macroSummary = AddLabel(card, "", 20, 78, w - 60, 60, 10, Ui.Text);
            System.Windows.Forms.Button test = Ui.MakeButton("PROBAR SECUENCIA", 20, 150, 160, 40, Ui.Green, Ui.Bg, 9, true);
            System.Windows.Forms.Button log = Ui.MakeButton("ABRIR LOG", 190, 150, 130, 40, Color.FromArgb(19, 40, 45), Ui.Cyan, 9, true);
            System.Windows.Forms.Button reset = Ui.MakeButton("RESTABLECER", 330, 150, 140, 40, Color.FromArgb(19, 40, 45), Ui.Cyan, 9, true);
            test.Click += delegate(object s, EventArgs e) { _engine.TestSequence(); };
            log.Click += delegate(object s, EventArgs e) { OpenLog(); };
            reset.Click += delegate(object s, EventArgs e) { ResetControls(); };
            card.Controls.Add(test);
            card.Controls.Add(log);
            card.Controls.Add(reset);

            Panel autoLink = MakeCard(12, 252, w - 24, 150, Ui.Card);
            _macrosSection.Controls.Add(autoLink);
            AddLabel(autoLink, "AUTOBUILD", 20, 14, 300, 24, 15, Ui.Text, true);
            AddLabel(autoLink, "Clic automático justo después de pared, suelo, tejado o rampa.", 20, 42, w - 60, 16, 9f, Ui.Muted);
            System.Windows.Forms.Button go = Ui.MakeButton("ABRIR AUTOBUILD", 20, 82, 170, 40, Ui.Green, Ui.Bg, 9, true);
            go.Click += delegate(object s, EventArgs e) { ShowSection("AUTOBUILD"); };
            autoLink.Controls.Add(go);
        }

        private void BuildAutoBuildSection()
        {
            _autoBuildSection = MakePanel(24, 20, _content.Width - 48, _content.Height - 40, Ui.Bg);
            _sections["AUTOBUILD"] = _autoBuildSection;
            _content.Controls.Add(_autoBuildSection);
            int w = _autoBuildSection.Width;

            Panel head = MakeCard(12, 12, w - 24, 104, Ui.Card);
            _autoBuildSection.Controls.Add(head);
            AddLabel(head, "AUTOBUILD", 20, 12, 240, 24, 15, Ui.Text, true);
            AddLabel(head, "En Fortnite, con el modo de construir activo, pulsa tu tecla. El macro la deja pasar y envía un clic justo después.", 20, 38, w - 60, 16, 9f, Ui.Muted);
            AddLabel(head, "Mantén la tecla pulsada para seguir construyendo; se repite el clic hasta que la sueltas.", 20, 58, w - 60, 16, 9f, Ui.Cyan);

            _autoBuildToggle = new ToggleSwitch(false);
            _autoBuildToggle.Location = new Point(w - 24 - 54, 38);
            _autoBuildToggle.ValueChanged += delegate(object s, EventArgs e) { ApplyControls(); };
            head.Controls.Add(_autoBuildToggle);
            AddLabel(head, "ACTIVADO", w - 24 - 150, 44, 90, 20, 9f, Ui.Text, true);
            _autoBuildStatus = AddLabel(head, "", 20, 82, w - 60, 16, 8.5f, Ui.Muted);

            int cardW = (w - 60) / 2;
            int cardH = 190;
            // 4 apartados grandes: pared, suelo, tejado, rampa
            _wallCapture = AddPieceCard("PARED", "wall", _cfg.AutoBuildWallKey, 12, 128, cardW, cardH, Ui.Green);
            _floorCapture = AddPieceCard("SUELO", "floor", _cfg.AutoBuildFloorKey, 36 + cardW, 128, cardW, cardH, Ui.Cyan);
            _roofCapture = AddPieceCard("TEJADO", "roof", _cfg.AutoBuildRoofKey, 12, 128 + cardH + 16, cardW, cardH, Ui.Cyan);
            _rampCapture = AddPieceCard("RAMPA", "ramp", _cfg.AutoBuildRampKey, 36 + cardW, 128 + cardH + 16, cardW, cardH, Ui.Green);

            Panel clickCard = MakeCard(12, 128 + 2 * (cardH + 16), w - 24, 118, Ui.Card);
            _autoBuildSection.Controls.Add(clickCard);
            AddLabel(clickCard, "CLIC DE COLOCAR", 20, 12, 260, 22, 13, Ui.Text, true);
            AddLabel(clickCard, "Botón que el macro pulsa justo después. Por defecto clic izquierdo.", 20, 38, w - 60, 16, 9f, Ui.Muted);
            _autoClickCapture = Ui.MakeButton("LMB  ·  CAMBIAR", 20, 62, 180, 38, Ui.Field, Ui.Cyan, 9, true);
            _autoClickCapture.Click += delegate(object s, EventArgs e)
            {
                if (_engine.Capturing) _engine.CancelCapture();
                else _engine.BeginCapture("autoclick");
            };
            clickCard.Controls.Add(_autoClickCapture);

            AddLabel(clickCard, "ESPERA CLIC (ms)", 230, 48, 150, 14, 7.5f, Ui.Muted, true);
            AddLabel(clickCard, "REPETIR CADA (ms)", 230, 86, 150, 14, 7.5f, Ui.Muted, true);
            _autoDelayNum = Ui.MakeNumeric(1, 390, 44, 120, 32);
            _autoRepeatNum = Ui.MakeNumeric(50, 390, 82, 120, 32);
            _autoDelayNum.ValueChanged += delegate(object s, EventArgs e) { ApplyControls(); };
            _autoRepeatNum.ValueChanged += delegate(object s, EventArgs e) { ApplyControls(); };
            clickCard.Controls.Add(_autoDelayNum);
            clickCard.Controls.Add(_autoRepeatNum);
        }

        private System.Windows.Forms.Button AddPieceCard(string title, string target, string token, int x, int y, int w, int h, Color accent)
        {
            Panel card = MakeCard(x, y, w, h, Ui.Card);
            _autoBuildSection.Controls.Add(card);
            AddLabel(card, title, 18, 14, w - 36, 26, 16, accent, true);
            AddLabel(card, "Tecla / botón de " + title.ToLowerInvariant(), 18, 46, w - 36, 16, 9f, Ui.Muted);
            AddLabel(card, "El macro envía un clic justo después.", 18, 66, w - 36, 16, 8.5f, Ui.Muted);
            System.Windows.Forms.Button cap = Ui.MakeButton(DisplayToken(token) + "  ·  CAMBIAR", 18, 96, w - 36, 42, Ui.Field, accent, 10, true);
            cap.Click += delegate(object s, EventArgs e)
            {
                if (_engine.Capturing) _engine.CancelCapture();
                else _engine.BeginCapture(target);
            };
            card.Controls.Add(cap);
            AddLabel(card, "Mantén pulsado = seguir construyendo", 18, 150, w - 36, 18, 8.5f, Ui.Text, true);
            return cap;
        }

        private void BuildProfilesSection()
        {
            _profilesSection = MakePanel(24, 20, _content.Width - 48, _content.Height - 40, Ui.Bg);
            _sections["PERFILES"] = _profilesSection;
            _content.Controls.Add(_profilesSection);
            int w = _profilesSection.Width;

            Panel card = MakeCard(12, 12, w - 24, 260, Ui.Card);
            _profilesSection.Controls.Add(card);
            AddLabel(card, "PERFILES", 20, 14, 300, 24, 15, Ui.Text, true);
            AddLabel(card, "Perfil local actual. Se guarda en el INI nativo.", 20, 44, w - 60, 16, 9f, Ui.Muted);
            AddLabel(card, "Perfil 1", 20, 84, w - 60, 24, 12, Ui.Text, true);
            AddLabel(card, Logger.Path, 20, 116, w - 60, 18, 8.5f, Ui.Muted);
            AddLabel(card, Ini.Path, 20, 138, w - 60, 18, 8.5f, Ui.Muted);

            System.Windows.Forms.Button save = Ui.MakeButton("GUARDAR PERFIL", 20, 178, 150, 40, Ui.Green, Ui.Bg, 9, true);
            System.Windows.Forms.Button reload = Ui.MakeButton("RECARGAR", 180, 178, 130, 40, Color.FromArgb(19, 40, 45), Ui.Cyan, 9, true);
            System.Windows.Forms.Button reset = Ui.MakeButton("RESTABLECER", 320, 178, 140, 40, Color.FromArgb(19, 40, 45), Ui.Cyan, 9, true);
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
            _sections["AJUSTES"] = _settingsSection;
            _content.Controls.Add(_settingsSection);
            int w = _settingsSection.Width;

            Panel card = MakeCard(12, 12, w - 24, 300, Ui.Card);
            _settingsSection.Controls.Add(card);
            AddLabel(card, "AJUSTES", 20, 14, 300, 24, 15, Ui.Text, true);
            AddLabel(card, "La configuración se aplica y se guarda automáticamente.", 20, 44, w - 60, 16, 9f, Ui.Muted);
            AddLabel(card, "Macro: " + (_cfg.Enabled ? "ACTIVA" : "PAUSADA"), 20, 84, w - 60, 18, 10, Ui.Text, true);
            AddLabel(card, "Autobuild: " + (_cfg.AutoBuildEnabled ? "ACTIVADO" : "DESACTIVADO"), 20, 112, w - 60, 18, 10, Ui.Text, true);
            AddLabel(card, "Solo Fortnite: " + (_cfg.OnlyFortnite ? "SÍ" : "NO"), 20, 140, w - 60, 18, 10, Ui.Text, true);
            AddLabel(card, "Envío nativo: SendInput", 20, 168, w - 60, 18, 10, Ui.Text, true);
            AddLabel(card, "Sin dependencias: no necesita AutoHotkey.", 20, 196, w - 60, 18, 10, Ui.Muted, true);

            System.Windows.Forms.Button goPanel = Ui.MakeButton("VOLVER A PANEL", 20, 238, 150, 40, Ui.Green, Ui.Bg, 9, true);
            System.Windows.Forms.Button goAuto = Ui.MakeButton("ABRIR AUTOBUILD", 180, 238, 170, 40, Color.FromArgb(19, 40, 45), Ui.Cyan, 9, true);
            System.Windows.Forms.Button reset = Ui.MakeButton("RESTABLECER TODO", 360, 238, 160, 40, Color.FromArgb(19, 40, 45), Ui.Cyan, 9, true);
            goPanel.Click += delegate(object s, EventArgs e) { ShowSection("PANEL"); };
            goAuto.Click += delegate(object s, EventArgs e) { ShowSection("AUTOBUILD"); };
            reset.Click += delegate(object s, EventArgs e) { ResetControls(); };
            card.Controls.Add(goPanel);
            card.Controls.Add(goAuto);
            card.Controls.Add(reset);
        }

        private void AddNav(Panel parent, string text, string section, int y)
        {
            System.Windows.Forms.Button b = new System.Windows.Forms.Button();
            b.Text = text;
            b.Location = new Point(14, y);
            b.Size = new Size(SidebarWidth - 28, 36);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = Color.Transparent;
            b.ForeColor = Ui.Muted;
            b.Font = Ui.Font(8.5f, false);
            b.TextAlign = ContentAlignment.MiddleLeft;
            b.Padding = new Padding(14, 0, 0, 0);
            b.Cursor = Cursors.Hand;
            b.Click += delegate(object s, EventArgs e) { ShowSection(section); };
            parent.Controls.Add(b);
            _navButtons.Add(b);
        }

        private void ShowSection(string section)
        {
            _section = section;
            foreach (KeyValuePair<string, Panel> kv in _sections)
                kv.Value.Visible = kv.Key == section;

            _sectionTitle.Text = section == "AUTOBUILD" ? "AUTOBUILD" :
                                 section == "PERFILES" ? "PERFILES" :
                                 section == "AJUSTES" ? "AJUSTES" :
                                 section == "MACROS" ? "MACROS" : "EDIT PULSE";
            _sectionSubtitle.Text = section == "AUTOBUILD"
                ? "Clic automático justo después de pared, suelo, tejado o rampa."
                : section == "PERFILES" ? "Perfil local nativo, sin AutoHotkey."
                : section == "AJUSTES" ? "Configuración guardada en el INI nativo."
                : section == "MACROS" ? "Secuencia de edición y log."
                : "High-speed Fortnite tile edit macro  ·  pico → E → P";

            for (int i = 0; i < _navButtons.Count; i++)
            {
                System.Windows.Forms.Button b = _navButtons[i];
                bool active = b.Text.Replace(" ", "").Equals(section == "AUTOBUILD" ? "AUTOBUILD" : section, StringComparison.OrdinalIgnoreCase);
                b.BackColor = active ? Color.FromArgb(20, 48, 42) : Color.Transparent;
                b.ForeColor = active ? Ui.Green : Ui.Muted;
            }
            RefreshStatus();
        }

        private void AttachEngineEvents()
        {
            _engine.StateChanged += delegate { UiInvoke(RefreshStatus); };
            _engine.EventMessage += delegate(string text) { UiInvoke(delegate { _eventText.Text = text; }); };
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
            _pickCaptureBtn.Text = DisplayToken(_cfg.PickKey) + "  ·  CAMBIAR";
            _pickCombo.SelectedIndex = IndexOfToken(PickTokens, _cfg.PickKey);
            _orderCombo.SelectedIndex = _cfg.Order == 2 ? 1 : 0;
            _delayNum.Value = _cfg.DelayMs;
            _holdNum.Value = _cfg.PulseHoldMs;
            _maxNum.Value = _cfg.MaxHoldMs;
            _enabledToggle.Value = _cfg.Enabled;
            _onlyToggle.Value = _cfg.OnlyFortnite;

            if (_autoBuildToggle != null)
            {
                _autoBuildToggle.Value = _cfg.AutoBuildEnabled;
                _wallCapture.Text = DisplayToken(_cfg.AutoBuildWallKey) + "  ·  CAMBIAR";
                _floorCapture.Text = DisplayToken(_cfg.AutoBuildFloorKey) + "  ·  CAMBIAR";
                _roofCapture.Text = DisplayToken(_cfg.AutoBuildRoofKey) + "  ·  CAMBIAR";
                _rampCapture.Text = DisplayToken(_cfg.AutoBuildRampKey) + "  ·  CAMBIAR";
                _autoClickCapture.Text = DisplayToken(_cfg.AutoBuildClickKey) + "  ·  CAMBIAR";
                _autoDelayNum.Value = _cfg.AutoBuildDelayMs;
                _autoRepeatNum.Value = _cfg.AutoBuildRepeatMs;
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
            _cfg.DelayMs = (int)_delayNum.Value;
            _cfg.PulseHoldMs = (int)_holdNum.Value;
            _cfg.MaxHoldMs = Math.Max(50, (int)_maxNum.Value);
            _cfg.Order = _orderCombo.SelectedIndex == 1 ? 2 : 1;

            if (_autoBuildToggle != null)
            {
                _cfg.AutoBuildEnabled = _autoBuildToggle.Value;
                _cfg.AutoBuildWallKey = NativeInput.NormalizeToken(_cfg.AutoBuildWallKey);
                _cfg.AutoBuildFloorKey = NativeInput.NormalizeToken(_cfg.AutoBuildFloorKey);
                _cfg.AutoBuildRoofKey = NativeInput.NormalizeToken(_cfg.AutoBuildRoofKey);
                _cfg.AutoBuildRampKey = NativeInput.NormalizeToken(_cfg.AutoBuildRampKey);
                _cfg.AutoBuildClickKey = NativeInput.NormalizeToken(_cfg.AutoBuildClickKey);
                _cfg.AutoBuildDelayMs = (int)_autoDelayNum.Value;
                _cfg.AutoBuildRepeatMs = Math.Max(1, (int)_autoRepeatNum.Value);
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
            _pickCaptureBtn.Text = DisplayToken(_cfg.PickKey) + "  ·  CAMBIAR";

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
                    "   Pico: " + DisplayToken(_cfg.PickKey) +
                    "\r\nOrden: " + (_cfg.Order == 1 ? "Pico → E mantenida → P mantenida" : "Pico → E tap → P mantenida") +
                    "   Espera: " + _cfg.DelayMs + " ms   Envío: SendInput";
            }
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

        private static Panel MakePanel(int x, int y, int w, int h, Color back)
        {
            Panel p = new Panel();
            p.Location = new Point(x, y);
            p.Size = new Size(w, h);
            p.BackColor = back;
            p.BorderStyle = BorderStyle.None;
            return p;
        }

        private static Panel MakeCard(int x, int y, int w, int h, Color back)
        {
            Panel p = MakePanel(x, y, w, h, back);
            p.BorderStyle = BorderStyle.FixedSingle;
            Ui.Round(p, 12);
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
