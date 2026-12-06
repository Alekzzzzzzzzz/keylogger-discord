using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace XyronAI
{
    public class MainForm : Form
    {
        private AppSettings _settings;
        private List<Conversation> _conversations;
        private Conversation _current;

        private bool _listLoading;
        private bool _generating;
        private ChatRequest _request;
        private ChatMessage _pending;
        private Conversation _streamConv;
        private int _genId;
        private readonly StringBuilder _streamBuffer = new StringBuilder();
        private readonly object _streamLock = new object();
        private System.Windows.Forms.Timer _streamTimer;

        private TableLayoutPanel _side;
        private ChatListBox _list;
        private FlatButton _newChat;
        private FlatButton _settingsBtn;
        private FlatButton _send;
        private FlatButton _stop;
        private Chip _modelChip;
        private Label _title;
        private Label _subtitle;
        private Label _status;
        private Label _statusRight;
        private Label _count;
        private Label _sideStatus;
        private RichTextBox _chat;
        private InputField _input;
        private Panel _inputRow;
        private ContextMenuStrip _chatMenu;
        private ContextMenuStrip _listMenu;
        private ToolStripMenuItem _miCopySel;
        private ToolStripMenuItem _miCopyAll;
        private ToolStripMenuItem _miRegen;

        private const string WelcomeText =
            "Bienvenido a **XyronAI**.\n\n" +
            "1. Abre **Ajustes** (abajo a la izquierda).\n" +
            "2. Elige proveedor: **OpenRouter**, **OpenAI**, **Ollama** local o uno personalizado.\n" +
            "3. Pega tu API key (en Ollama no hace falta).\n" +
            "4. Pulsa **Cargar modelos**, elige uno y guarda.\n\n" +
            "Con **Ollama** puedes usar modelos locales sin filtros, como `dolphin3` o `llama3.1`.\n\n" +
            "Atajos: **Enter** envía · **Shift+Enter** salto de línea · **Esc** detiene la respuesta.";

        public MainForm()
        {
            _settings = Store.LoadSettings();
            _conversations = Store.LoadConversations();

            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            Text = "XyronAI";
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            MinimumSize = new Size(960, 620);
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;

            try
            {
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                int w = Math.Max(960, Math.Min(_settings.WindowWidth, wa.Width));
                int h = Math.Max(620, Math.Min(_settings.WindowHeight, wa.Height));
                Size = new Size(w, h);
            }
            catch
            {
                Size = new Size(1180, 790);
            }

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
            }

            BuildUi();

            _streamTimer = new System.Windows.Forms.Timer();
            _streamTimer.Interval = 60;
            _streamTimer.Tick += delegate { FlushStream(); };

            Load += MainForm_Load;
            FormClosing += MainForm_FormClosing;
            KeyPreview = true;
            KeyDown += MainForm_KeyDown;
        }

        private void BuildUi()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 2;
            root.RowCount = 1;
            root.BackColor = Theme.Bg;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 262));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.Margin = new Padding(0);
            root.Padding = new Padding(0);

            _side = BuildSidebar();
            TableLayoutPanel main = BuildMain();
            root.Controls.Add(_side, 0, 0);
            root.Controls.Add(main, 1, 0);
            Controls.Add(root);
        }

        private TableLayoutPanel BuildSidebar()
        {
            TableLayoutPanel side = new TableLayoutPanel();
            side.Dock = DockStyle.Fill;
            side.BackColor = Theme.Sidebar;
            side.ColumnCount = 1;
            side.RowCount = 4;
            side.Padding = new Padding(12, 4, 12, 10);
            side.Margin = new Padding(0);
            side.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
            side.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
            side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            side.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));

            Panel brand = new Panel();
            brand.Dock = DockStyle.Fill;
            brand.Margin = new Padding(0);
            brand.BackColor = Theme.Sidebar;
            brand.Paint += Brand_Paint;
            side.Controls.Add(brand, 0, 0);

            _newChat = new FlatButton();
            _newChat.Text = "+   Nuevo chat";
            _newChat.Dock = DockStyle.Fill;
            _newChat.Margin = new Padding(0, 6, 0, 10);
            _newChat.BackColor = Theme.Accent;
            _newChat.HoverColor = Theme.AccentHover;
            _newChat.PressedColor = Theme.AccentDown;
            _newChat.ForeColor = Color.White;
            _newChat.Font = Theme.BodyBold;
            _newChat.Radius = 10;
            _newChat.Click += delegate { NewChat(); };
            side.Controls.Add(_newChat, 0, 1);

            _list = new ChatListBox();
            _list.Dock = DockStyle.Fill;
            _list.Margin = new Padding(0);
            _list.SelectedIndexChanged += List_SelectedIndexChanged;
            _list.MouseDown += List_MouseDown;
            _listMenu = BuildListMenu();
            _list.ContextMenuStrip = _listMenu;
            side.Controls.Add(_list, 0, 2);

            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Fill;
            bottom.Margin = new Padding(0);
            bottom.BackColor = Theme.Sidebar;

            _settingsBtn = new FlatButton();
            _settingsBtn.Text = "Ajustes";
            _settingsBtn.SetBounds(0, 6, 238, 34);
            _settingsBtn.BackColor = Theme.Panel;
            _settingsBtn.HoverColor = Theme.Panel2;
            _settingsBtn.PressedColor = Theme.Bg;
            _settingsBtn.BorderColor = Theme.Border;
            _settingsBtn.ForeColor = Theme.TextSoft;
            _settingsBtn.Radius = 9;
            _settingsBtn.Click += delegate { OpenSettings(); };
            bottom.Controls.Add(_settingsBtn);

            _sideStatus = new Label();
            _sideStatus.Font = Theme.Small;
            _sideStatus.ForeColor = Theme.Dim;
            _sideStatus.BackColor = Theme.Sidebar;
            _sideStatus.AutoEllipsis = true;
            _sideStatus.SetBounds(2, 48, 236, 34);
            bottom.Controls.Add(_sideStatus);

            side.Controls.Add(bottom, 0, 3);
            return side;
        }

        private TableLayoutPanel BuildMain()
        {
            TableLayoutPanel main = new TableLayoutPanel();
            main.Dock = DockStyle.Fill;
            main.BackColor = Theme.Bg;
            main.ColumnCount = 1;
            main.RowCount = 4;
            main.Margin = new Padding(0);
            main.Padding = new Padding(0);
            main.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
            main.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            main.RowStyles.Add(new RowStyle(SizeType.Absolute, 154));
            main.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));

            Panel header = new Panel();
            header.Dock = DockStyle.Fill;
            header.BackColor = Theme.Bg;
            header.Margin = new Padding(0);
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Theme.BorderSoft))
                    e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            };

            _title = new Label();
            _title.Font = Theme.Title;
            _title.ForeColor = Theme.Text;
            _title.BackColor = Theme.Bg;
            _title.AutoEllipsis = true;
            _title.SetBounds(26, 12, 500, 26);

            _subtitle = new Label();
            _subtitle.Font = Theme.Small;
            _subtitle.ForeColor = Theme.Muted;
            _subtitle.BackColor = Theme.Bg;
            _subtitle.AutoEllipsis = true;
            _subtitle.SetBounds(27, 38, 500, 18);

            header.Controls.Add(_title);
            header.Controls.Add(_subtitle);

            FlowLayoutPanel right = new FlowLayoutPanel();
            right.Dock = DockStyle.Right;
            right.Width = 410;
            right.FlowDirection = FlowDirection.RightToLeft;
            right.WrapContents = false;
            right.BackColor = Theme.Bg;
            right.Padding = new Padding(0, 17, 22, 0);
            right.Margin = new Padding(0);

            FlatButton export = GhostButton("Exportar", 80);
            export.Margin = new Padding(8, 0, 0, 0);
            export.Click += delegate { ExportConversation(); };
            right.Controls.Add(export);

            FlatButton regen = GhostButton("Regenerar", 86);
            regen.Margin = new Padding(8, 0, 0, 0);
            regen.Click += delegate { Regenerate(); };
            right.Controls.Add(regen);

            _modelChip = new Chip();
            _modelChip.MaxTextWidth = 160;
            _modelChip.Margin = new Padding(6, 1, 0, 0);
            _modelChip.Click += delegate { OpenSettings(); };
            right.Controls.Add(_modelChip);

            header.Controls.Add(right);

            header.Resize += delegate
            {
                int w = header.ClientSize.Width - right.Width - 40;
                if (w < 120) w = 120;
                _title.Width = w;
                _subtitle.Width = w;
            };

            main.Controls.Add(header, 0, 0);

            Panel chatWrap = new Panel();
            chatWrap.Dock = DockStyle.Fill;
            chatWrap.BackColor = Theme.Bg;
            chatWrap.Padding = new Padding(26, 8, 14, 6);
            chatWrap.Margin = new Padding(0);

            _chat = new RichTextBox();
            _chat.Dock = DockStyle.Fill;
            _chat.BorderStyle = BorderStyle.None;
            _chat.BackColor = Theme.Bg;
            _chat.ForeColor = Theme.Text;
            _chat.Font = Theme.Body;
            _chat.ReadOnly = true;
            _chat.WordWrap = true;
            _chat.DetectUrls = false;
            _chat.ScrollBars = RichTextBoxScrollBars.Vertical;
            _chat.HideSelection = false;
            _chat.ShortcutsEnabled = true;
            _chatMenu = BuildChatMenu();
            _chat.ContextMenuStrip = _chatMenu;
            chatWrap.Controls.Add(_chat);
            main.Controls.Add(chatWrap, 0, 1);

            Panel inputWrap = new Panel();
            inputWrap.Dock = DockStyle.Fill;
            inputWrap.BackColor = Theme.Bg;
            inputWrap.Padding = new Padding(26, 8, 22, 10);
            inputWrap.Margin = new Padding(0);

            _input = new InputField(true);
            _input.Dock = DockStyle.Top;
            _input.Height = 96;
            _input.Placeholder = "Escribe tu mensaje…  (Enter para enviar)";
            _input.Box.KeyDown += Input_KeyDown;
            _input.Box.TextChanged += delegate { UpdateCount(); };
            inputWrap.Controls.Add(_input);

            _inputRow = new Panel();
            _inputRow.Dock = DockStyle.Bottom;
            _inputRow.Height = 38;
            _inputRow.BackColor = Theme.Bg;

            Label hint = new Label();
            hint.Text = "Enter envía  ·  Shift+Enter salto de línea";
            hint.Font = Theme.Small;
            hint.ForeColor = Theme.Dim;
            hint.BackColor = Theme.Bg;
            hint.SetBounds(2, 11, 320, 18);
            _inputRow.Controls.Add(hint);

            _count = new Label();
            _count.Text = "0 car.";
            _count.Font = Theme.Small;
            _count.ForeColor = Theme.Dim;
            _count.BackColor = Theme.Bg;
            _count.TextAlign = ContentAlignment.MiddleRight;
            _count.SetBounds(300, 10, 64, 18);
            _inputRow.Controls.Add(_count);

            _stop = new FlatButton();
            _stop.Text = "Detener";
            _stop.SetBounds(380, 4, 80, 30);
            _stop.BackColor = Theme.Panel2;
            _stop.HoverColor = Theme.Panel;
            _stop.PressedColor = Theme.Bg;
            _stop.BorderColor = Theme.Border;
            _stop.ForeColor = Theme.TextSoft;
            _stop.Radius = 8;
            _stop.Visible = false;
            _stop.Click += delegate { CancelGeneration(); };
            _inputRow.Controls.Add(_stop);

            _send = new FlatButton();
            _send.Text = "Enviar";
            _send.SetBounds(470, 4, 96, 30);
            _send.BackColor = Theme.Accent;
            _send.HoverColor = Theme.AccentHover;
            _send.PressedColor = Theme.AccentDown;
            _send.ForeColor = Color.White;
            _send.Font = Theme.BodyBold;
            _send.Radius = 8;
            _send.Click += delegate { SendMessage(); };
            _inputRow.Controls.Add(_send);

            _inputRow.Resize += delegate { LayoutInputButtons(); };
            inputWrap.Controls.Add(_inputRow);
            main.Controls.Add(inputWrap, 0, 2);

            Panel status = new Panel();
            status.Dock = DockStyle.Fill;
            status.BackColor = Theme.Sidebar;
            status.Margin = new Padding(0);
            status.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Theme.BorderSoft))
                    e.Graphics.DrawLine(pen, 0, 0, status.Width, 0);
            };

            _status = new Label();
            _status.Text = "●  Listo";
            _status.Font = Theme.Small;
            _status.ForeColor = Theme.Muted;
            _status.BackColor = Theme.Sidebar;
            _status.AutoEllipsis = true;
            _status.SetBounds(14, 5, 520, 18);
            status.Controls.Add(_status);

            _statusRight = new Label();
            _statusRight.Font = Theme.Small;
            _statusRight.ForeColor = Theme.Dim;
            _statusRight.BackColor = Theme.Sidebar;
            _statusRight.TextAlign = ContentAlignment.MiddleRight;
            _statusRight.AutoEllipsis = true;
            _statusRight.SetBounds(520, 5, 420, 18);
            status.Controls.Add(_statusRight);
            status.Resize += delegate
            {
                int rw = Math.Min(420, Math.Max(180, status.ClientSize.Width - 320));
                _statusRight.Width = rw;
                _statusRight.Left = status.ClientSize.Width - rw - 14;
                _status.Width = Math.Max(120, _statusRight.Left - 24);
            };

            main.Controls.Add(status, 0, 3);
            return main;
        }

        private FlatButton GhostButton(string text, int width)
        {
            FlatButton b = new FlatButton();
            b.Text = text;
            b.Font = Theme.SmallBold;
            b.BackColor = Theme.Bg;
            b.HoverColor = Theme.Panel2;
            b.PressedColor = Theme.Panel;
            b.ForeColor = Theme.Muted;
            b.Radius = 8;
            b.Size = new Size(width, 30);
            return b;
        }

        private void Brand_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle logo = new Rectangle(0, 18, 38, 38);
            using (GraphicsPath path = Theme.Round(logo, 11))
            using (LinearGradientBrush brush = new LinearGradientBrush(
                new Rectangle(logo.X, logo.Y, logo.Width, logo.Height),
                Theme.Accent, Theme.Cyan, 45f))
            {
                g.FillPath(brush, path);
            }

            TextRenderer.DrawText(g, "X", Theme.Logo, logo, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            TextRenderer.DrawText(g, "XyronAI", Theme.Title, new Point(48, 16), Theme.Text);
            TextRenderer.DrawText(g, "asistente personal", Theme.Small, new Point(49, 40), Theme.Muted);
        }

        private ContextMenuStrip BuildChatMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            _miCopySel = new ToolStripMenuItem("Copiar selección");
            _miCopySel.Click += delegate { CopySelection(); };
            menu.Items.Add(_miCopySel);

            _miCopyAll = new ToolStripMenuItem("Copiar toda la conversación");
            _miCopyAll.Click += delegate { CopyAll(); };
            menu.Items.Add(_miCopyAll);

            menu.Items.Add(new ToolStripSeparator());

            _miRegen = new ToolStripMenuItem("Regenerar última respuesta");
            _miRegen.Click += delegate { Regenerate(); };
            menu.Items.Add(_miRegen);

            ToolStripMenuItem export = new ToolStripMenuItem("Exportar conversación…");
            export.Click += delegate { ExportConversation(); };
            menu.Items.Add(export);

            menu.Opening += delegate
            {
                _miCopySel.Enabled = _chat.SelectionLength > 0;
                _miCopyAll.Enabled = _current != null && _current.Messages.Count > 0;
                _miRegen.Enabled = !_generating && _current != null && _current.Messages.Count > 0;
            };

            MenuTheme.Apply(menu);
            return menu;
        }

        private ContextMenuStrip BuildListMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();

            ToolStripMenuItem rename = new ToolStripMenuItem("Renombrar");
            rename.Click += delegate { RenameSelected(); };
            menu.Items.Add(rename);

            ToolStripMenuItem export = new ToolStripMenuItem("Exportar…");
            export.Click += delegate
            {
                Conversation c = _list.SelectedItem as Conversation;
                if (c != null) ExportConversation(c);
            };
            menu.Items.Add(export);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem delete = new ToolStripMenuItem("Eliminar");
            delete.Click += delegate { DeleteSelected(); };
            menu.Items.Add(delete);

            menu.Opening += delegate
            {
                bool has = _list.SelectedItem != null;
                for (int i = 0; i < menu.Items.Count; i++) menu.Items[i].Enabled = has;
            };

            MenuTheme.Apply(menu);
            return menu;
        }

        private void MainForm_Load(object sender, EventArgs e)
        {
            Native.DarkTitleBar(this);
            Native.DarkScrollbars(_chat);
            Native.DarkScrollbars(_list);

            if (_settings.WindowMaximized) WindowState = FormWindowState.Maximized;

            if (_conversations.Count == 0)
            {
                Conversation c = new Conversation();
                c.Title = "Bienvenido";
                c.Model = _settings.Model;
                ChatMessage welcome = new ChatMessage("assistant", WelcomeText);
                welcome.Model = string.Empty;
                c.Messages.Add(welcome);
                _conversations.Add(c);
                _current = c;
                Store.SaveConversation(c);
            }
            else
            {
                _current = _conversations[0];
            }

            RefreshList();
            RenderChat(true);
            ApplySettingsUi();
            UpdateHeader();
            UpdateStatusRight();
            _input.Focus();
        }

        private void ApplySettingsUi()
        {
            if (_modelChip != null)
            {
                _modelChip.Text = Fmt.ShortModel(_settings.Model);
                _modelChip.MaxTextWidth = 160;
            }
            if (_sideStatus != null)
                _sideStatus.Text = Providers.DisplayName(_settings.Provider) + "\n" + Fmt.ShortModel(_settings.Model);
            UpdateStatusRight();
        }

        private void UpdateHeader()
        {
            if (_current == null)
            {
                _title.Text = "XyronAI";
                _subtitle.Text = "Crea un chat para empezar";
                Text = "XyronAI";
                return;
            }

            _title.Text = _current.Title;
            int n = _current.Messages.Count;
            _subtitle.Text = n + (n == 1 ? " mensaje" : " mensajes") +
                             "   ·   " + Providers.DisplayName(_settings.Provider);
            Text = _current.Title + " — XyronAI";
        }

        private void UpdateStatusRight()
        {
            if (_statusRight == null) return;
            int chars = 0;
            if (_current != null)
            {
                for (int i = 0; i < _current.Messages.Count; i++)
                    chars += _current.Messages[i].Content == null ? 0 : _current.Messages[i].Content.Length;
            }
            _statusRight.Text = Providers.DisplayName(_settings.Provider) + "  ·  " +
                                _settings.Model + "  ·  ~" + Fmt.Tokens(chars) + " tokens";
        }

        private void UpdateCount()
        {
            if (_count == null) return;
            _count.Text = _input.Value.Length + " car.";
            LayoutInputButtons();
        }

        private void LayoutInputButtons()
        {
            if (_inputRow == null || _send == null || _stop == null || _count == null) return;

            int right = _inputRow.ClientSize.Width;
            _send.Left = right - _send.Width;
            int x = _send.Left - 8;

            if (_stop.Visible)
            {
                _stop.Left = x - _stop.Width;
                x = _stop.Left - 8;
            }

            _count.Left = x - _count.Width;
        }

        private void SetStatus(string text, Color color)
        {
            if (_status == null) return;
            _status.Text = "●  " + text;
            _status.ForeColor = color;
        }

        private void RefreshList()
        {
            if (_list == null) return;

            _listLoading = true;
            _conversations.Sort(delegate(Conversation a, Conversation b) { return b.Updated.CompareTo(a.Updated); });
            _list.BeginUpdate();
            _list.Items.Clear();
            for (int i = 0; i < _conversations.Count; i++) _list.Items.Add(_conversations[i]);

            if (_current != null)
            {
                int idx = _conversations.IndexOf(_current);
                if (idx >= 0 && idx < _list.Items.Count) _list.SelectedIndex = idx;
            }

            _list.EndUpdate();
            _listLoading = false;
            UpdateStatusRight();
        }

        private void List_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_listLoading) return;
            Conversation c = _list.SelectedItem as Conversation;
            if (c == null || c == _current) return;

            if (_generating) CancelGeneration();

            _current = c;
            RefreshList();
            UpdateHeader();
            RenderChat(true);
            UpdateStatusRight();
            _input.Focus();
        }

        private void List_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                int idx = _list.IndexFromPoint(e.Location);
                if (idx >= 0) _list.SelectedIndex = idx;
            }
        }

        private void RenderChat(bool toBottom)
        {
            if (_chat == null) return;

            bool atBottom = toBottom || Native.IsAtBottom(_chat);
            double ratio = 0;
            if (!atBottom && _chat.TextLength > 0)
            {
                int idx = Native.FirstVisibleChar(_chat);
                ratio = (double)idx / Math.Max(1, _chat.TextLength);
            }

            ChatRenderer.RenderAll(_chat, _current);

            if (atBottom)
            {
                Native.ScrollToEnd(_chat);
            }
            else if (ratio > 0)
            {
                Native.ScrollToChar(_chat, (int)(ratio * _chat.TextLength));
            }
        }

        private void NewChat()
        {
            if (_generating) CancelGeneration();

            if (_current != null && _current.Messages.Count == 0)
            {
                _input.Focus();
                return;
            }

            Conversation c = new Conversation();
            c.Model = _settings.Model;
            _conversations.Add(c);
            _current = c;

            RefreshList();
            UpdateHeader();
            RenderChat(true);
            UpdateStatusRight();
            SetStatus("Nuevo chat", Theme.Muted);
            _input.Focus();
        }

        private void OpenSettings()
        {
            using (SettingsForm form = new SettingsForm(_settings))
            {
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    form.ApplyTo(_settings);
                    Store.SaveSettings(_settings);
                    ApplySettingsUi();
                    UpdateHeader();
                    SetStatus("Ajustes guardados", Theme.Green);
                }
            }
        }

        private bool EnsureConfigured()
        {
            if (string.IsNullOrEmpty(_settings.Model))
            {
                OpenSettings();
            }

            if (Providers.NeedsKey(_settings.Provider) && string.IsNullOrWhiteSpace(_settings.ApiKey))
            {
                SetStatus("Falta la API key", Theme.Red);
                OpenSettings();
                if (Providers.NeedsKey(_settings.Provider) && string.IsNullOrWhiteSpace(_settings.ApiKey))
                {
                    SetStatus("Falta la API key. Ábrela en Ajustes.", Theme.Red);
                    return false;
                }
            }

            if (string.IsNullOrEmpty(_settings.Model))
            {
                SetStatus("Falta elegir un modelo.", Theme.Red);
                return false;
            }

            return true;
        }

        private void SendMessage()
        {
            if (_generating) return;

            string text = _input.Value.Trim();
            if (text.Length == 0) return;
            if (!EnsureConfigured()) return;

            if (_current == null) NewChat();

            ChatMessage msg = new ChatMessage("user", text);
            _current.Messages.Add(msg);

            if (string.IsNullOrEmpty(_current.Title) || _current.Title == "Nuevo chat" || _current.Title == "Bienvenido")
                _current.Title = Fmt.MakeTitle(text);

            _current.Model = _settings.Model;
            _current.Touch();

            _input.Value = string.Empty;
            _input.Focus();
            UpdateCount();

            RefreshList();
            UpdateHeader();
            RenderChat(true);
            UpdateStatusRight();

            StartGeneration();
        }

        private List<ChatMessage> BuildHistory()
        {
            List<ChatMessage> all = new List<ChatMessage>();
            if (_current == null) return all;

            for (int i = 0; i < _current.Messages.Count; i++)
            {
                ChatMessage m = _current.Messages[i];
                if (m == null || m.Error) continue;
                if (m.Role != "user" && m.Role != "assistant") continue;
                if (string.IsNullOrEmpty(m.Content)) continue;
                if (m == _pending) continue;
                ChatMessage copy = new ChatMessage(m.Role, m.Content);
                copy.Time = m.Time;
                all.Add(copy);
            }

            int start = 0;
            while (start < all.Count && all[start].Role != "user") start++;

            List<ChatMessage> cut = new List<ChatMessage>();
            for (int i = start; i < all.Count; i++) cut.Add(all[i]);

            int max = Math.Max(2, _settings.ContextMessages);
            if (cut.Count > max) cut.RemoveRange(0, cut.Count - max);
            while (cut.Count > 0 && cut[0].Role != "user") cut.RemoveAt(0);

            return cut;
        }

        private void StartGeneration()
        {
            if (_generating || _current == null) return;

            List<ChatMessage> history = BuildHistory();
            if (history.Count == 0) return;

            AppSettings snapshot = _settings.Copy();
            Conversation conv = _current;
            ChatMessage pending = new ChatMessage("assistant", string.Empty);
            pending.Model = snapshot.Model;

            conv.Messages.Add(pending);
            conv.Model = snapshot.Model;
            conv.Touch();

            _pending = pending;
            _streamConv = conv;
            _generating = true;
            _genId++;
            int gen = _genId;

            lock (_streamLock) { _streamBuffer.Length = 0; }

            _request = new ChatRequest(snapshot);
            ChatRequest request = _request;

            UpdateGeneratingUi(true);
            SaveCurrent();
            UpdateHeader();
            RenderChat(true);
            _streamTimer.Start();
            SetStatus("Conectando con " + Providers.DisplayName(snapshot.Provider) + "…", Theme.Amber);

            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                string full = string.Empty;
                string error = null;

                try
                {
                    full = request.Run(history, delegate(string delta)
                    {
                        lock (_streamLock) { _streamBuffer.Append(delta); }
                    });
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }

                try
                {
                    BeginInvoke(new Action(delegate { FinishGeneration(gen, conv, pending, full, error); }));
                }
                catch
                {
                }
            });
        }

        private void FinishGeneration(int gen, Conversation conv, ChatMessage pending, string full, string error)
        {
            if (IsDisposed) return;

            if (gen != _genId)
            {
                if (!string.IsNullOrEmpty(full))
                {
                    pending.Content = full.Trim();
                    Store.SaveConversation(conv);
                }
                return;
            }

            _streamTimer.Stop();
            FlushStream();

            _generating = false;
            _request = null;
            _pending = null;

            string text = full == null ? string.Empty : full.Trim();
            if (error != null && text.Length == 0 && pending.Content != null)
                text = pending.Content.Trim();

            if (error != null)
            {
                if (text.Length > 0)
                {
                    pending.Content = text + "\n\n⚠ " + error;
                }
                else
                {
                    pending.Content = "⚠ " + error;
                    pending.Error = true;
                }
            }
            else
            {
                pending.Content = text.Length > 0 ? text : "(respuesta vacía)";
            }

            pending.Time = DateTime.Now;
            pending.Model = conv.Model;
            conv.Touch();

            SaveCurrent();
            UpdateGeneratingUi(false);
            UpdateHeader();
            RefreshList();
            RenderChat(true);

            if (error != null) SetStatus("Error: " + Fmt.FirstLine(error), Theme.Red);
            else SetStatus("Listo", Theme.Muted);
        }

        private void UpdateGeneratingUi(bool on)
        {
            if (_send != null) _send.Enabled = !on;
            if (_stop != null) _stop.Visible = on;
            LayoutInputButtons();
            if (on) SetStatus("Generando…", Theme.Amber);
        }

        private void FlushStream()
        {
            string chunk;
            lock (_streamLock)
            {
                if (_streamBuffer.Length == 0) return;
                chunk = _streamBuffer.ToString();
                _streamBuffer.Length = 0;
            }

            bool atBottom = _chat != null && Native.IsAtBottom(_chat);
            int anchor = atBottom || _chat == null ? 0 : Native.FirstVisibleChar(_chat);

            if (_pending != null) _pending.Content += chunk;
            if (_chat != null && _streamConv == _current) ChatRenderer.AppendStream(_chat, chunk);

            if (_chat != null)
            {
                if (atBottom) Native.ScrollToEnd(_chat);
                else if (anchor > 0) Native.ScrollToChar(_chat, anchor);

                SetStatus("Generando… " + _chat.TextLength + " caracteres", Theme.Amber);
            }
        }

        private void CancelGeneration()
        {
            if (!_generating) return;

            _genId++;
            ChatRequest req = _request;
            _request = null;
            if (req != null) req.Abort();

            _streamTimer.Stop();
            FlushStream();

            _generating = false;

            if (_pending != null)
            {
                string content = (_pending.Content == null ? string.Empty : _pending.Content).Trim();
                if (content.Length == 0) content = "(detenido)";
                _pending.Content = content;
                _pending.Time = DateTime.Now;
                _pending = null;
            }

            UpdateGeneratingUi(false);
            SaveCurrent();
            UpdateHeader();
            RefreshList();
            RenderChat(false);
            UpdateStatusRight();
            SetStatus("Generación detenida", Theme.Muted);
        }

        private void Regenerate()
        {
            if (_generating || _current == null) return;

            int lastUser = -1;
            for (int i = _current.Messages.Count - 1; i >= 0; i--)
            {
                if (_current.Messages[i].Role == "user")
                {
                    lastUser = i;
                    break;
                }
            }
            if (lastUser < 0) return;

            if (lastUser < _current.Messages.Count - 1)
                _current.Messages.RemoveRange(lastUser + 1, _current.Messages.Count - lastUser - 1);

            _current.Touch();
            SaveCurrent();
            RenderChat(true);
            StartGeneration();
        }

        private void CopySelection()
        {
            if (_chat.SelectionLength > 0)
            {
                try { Clipboard.SetText(_chat.SelectedText); } catch { }
            }
        }

        private string BuildPlainText(Conversation c)
        {
            if (c == null) return string.Empty;
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < c.Messages.Count; i++)
            {
                ChatMessage m = c.Messages[i];
                string who = m.Role == "user" ? "Tú" : "IA";
                sb.Append(who);
                sb.Append(" (");
                sb.Append(m.Time.ToString("HH:mm"));
                sb.AppendLine("):");
                sb.AppendLine(m.Content);
                sb.AppendLine();
            }
            return sb.ToString();
        }

        private void CopyAll()
        {
            try { Clipboard.SetText(BuildPlainText(_current)); } catch { }
            SetStatus("Conversación copiada", Theme.Green);
        }

        private string BuildExport(Conversation c)
        {
            if (c == null) return string.Empty;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# " + c.Title);
            sb.AppendLine();
            sb.AppendLine("**Modelo:** " + (string.IsNullOrEmpty(c.Model) ? _settings.Model : c.Model));
            sb.AppendLine("**Creado:** " + c.Created.ToString("yyyy-MM-dd HH:mm"));
            sb.AppendLine();
            sb.AppendLine("---");
            sb.AppendLine();

            for (int i = 0; i < c.Messages.Count; i++)
            {
                ChatMessage m = c.Messages[i];
                sb.AppendLine(m.Role == "user" ? "## Tú" : "## IA");
                sb.AppendLine();
                sb.AppendLine(m.Content);
                sb.AppendLine();
            }
            return sb.ToString();
        }

        private void ExportConversation()
        {
            ExportConversation(_current);
        }

        private void ExportConversation(Conversation c)
        {
            if (c == null || c.Messages.Count == 0) return;

            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Filter = "Markdown (*.md)|*.md|Texto (*.txt)|*.txt";
                dlg.FileName = SafeFileName(c.Title) + ".md";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    File.WriteAllText(dlg.FileName, BuildExport(c), new UTF8Encoding(false));
                    SetStatus("Exportado: " + Path.GetFileName(dlg.FileName), Theme.Green);
                }
                catch (Exception ex)
                {
                    SetStatus("No se pudo exportar: " + ex.Message, Theme.Red);
                }
            }
        }

        private static string SafeFileName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "conversacion";
            char[] invalid = Path.GetInvalidFileNameChars();
            for (int i = 0; i < invalid.Length; i++) name = name.Replace(invalid[i], '-');
            name = name.Trim();
            if (name.Length == 0) return "conversacion";
            if (name.Length > 60) name = name.Substring(0, 60).Trim();
            return name;
        }

        private void RenameSelected()
        {
            Conversation c = _list.SelectedItem as Conversation;
            if (c == null) return;

            string value;
            if (!Dialogs.Prompt(this, "Renombrar chat", "Nuevo título", c.Title, out value)) return;

            c.Title = value;
            c.Touch();
            Store.SaveConversation(c);
            RefreshList();
            UpdateHeader();
        }

        private void DeleteSelected()
        {
            Conversation c = _list.SelectedItem as Conversation;
            if (c == null) return;

            if (!Dialogs.Confirm(this, "Eliminar chat", "¿Borrar «" + c.Title + "»? Esta acción no se puede deshacer.")) return;

            if (_generating && c == _current) CancelGeneration();

            _conversations.Remove(c);
            Store.DeleteConversation(c.Id);

            if (_current == c)
            {
                _current = _conversations.Count > 0 ? _conversations[0] : null;
                if (_current == null)
                {
                    NewChat();
                    return;
                }
                UpdateHeader();
                RenderChat(true);
            }

            RefreshList();
            UpdateStatusRight();
        }

        private void SaveCurrent()
        {
            if (_current != null && _current.Messages.Count > 0)
                Store.SaveConversation(_current);
        }

        private void Input_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && !e.Shift)
            {
                e.SuppressKeyPress = true;
                SendMessage();
            }
        }

        private void MainForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape && _generating)
            {
                CancelGeneration();
                e.SuppressKeyPress = true;
            }
            else if (e.Control && e.KeyCode == Keys.N)
            {
                NewChat();
                e.SuppressKeyPress = true;
            }
            else if (e.Control && e.KeyCode == Keys.Oemcomma)
            {
                OpenSettings();
                e.SuppressKeyPress = true;
            }
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (_generating) CancelGeneration();

            try
            {
                if (WindowState == FormWindowState.Normal)
                {
                    _settings.WindowWidth = Width;
                    _settings.WindowHeight = Height;
                    _settings.WindowMaximized = false;
                }
                else if (WindowState == FormWindowState.Maximized)
                {
                    _settings.WindowMaximized = true;
                }
                Store.SaveSettings(_settings);
                SaveCurrent();
            }
            catch
            {
            }
        }
    }
}
