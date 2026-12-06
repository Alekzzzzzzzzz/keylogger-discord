using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace XyronAI
{
    internal class SettingsForm : Form
    {
        private readonly AppSettings _source;
        private readonly Panel _body;
        private readonly DarkCombo _provider;
        private readonly InputField _url;
        private readonly InputField _key;
        private readonly CheckBox _showKey;
        private readonly DarkCombo _model;
        private readonly FlatButton _loadModels;
        private readonly Label _testStatus;
        private readonly Slider _temperature;
        private readonly Label _tempValue;
        private readonly NumericUpDown _maxTokens;
        private readonly NumericUpDown _context;
        private readonly InputField _system;
        private readonly CheckBox _streaming;

        private bool _loading;
        private int _y;

        public SettingsForm(AppSettings settings)
        {
            _source = settings;
            _loading = true;

            Text = "Ajustes · XyronAI";
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);

            int height = 816;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            if (height > wa.Height - 60) height = wa.Height - 60;
            ClientSize = new Size(660, height);

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 72;
            header.BackColor = Theme.Bg;
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Theme.BorderSoft))
                    e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            };

            Label title = new Label();
            title.Text = "Ajustes";
            title.Font = Theme.Title;
            title.ForeColor = Theme.Text;
            title.BackColor = Theme.Bg;
            title.SetBounds(26, 14, 300, 26);
            header.Controls.Add(title);

            Label subtitle = new Label();
            subtitle.Text = "Proveedor, modelo y comportamiento del asistente";
            subtitle.Font = Theme.Small;
            subtitle.ForeColor = Theme.Muted;
            subtitle.BackColor = Theme.Bg;
            subtitle.SetBounds(27, 42, 500, 18);
            header.Controls.Add(subtitle);

            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = 70;
            footer.BackColor = Theme.Sidebar;
            footer.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Theme.BorderSoft))
                    e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
            };

            FlatButton cancel = MakeButton("Cancelar", false);
            cancel.SetBounds(430, 18, 96, 34);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            footer.Controls.Add(cancel);

            FlatButton save = MakeButton("Guardar", true);
            save.SetBounds(534, 18, 100, 34);
            save.Click += delegate { Save(); };
            footer.Controls.Add(save);

            Label footNote = new Label();
            footNote.Text = "Los cambios se aplican al instante en los próximos mensajes.";
            footNote.Font = Theme.Small;
            footNote.ForeColor = Theme.Dim;
            footNote.BackColor = Theme.Sidebar;
            footNote.SetBounds(26, 27, 380, 18);
            footer.Controls.Add(footNote);

            _body = new Panel();
            _body.Dock = DockStyle.Fill;
            _body.BackColor = Theme.Bg;
            _body.AutoScroll = true;

            Controls.Add(_body);
            Controls.Add(footer);
            Controls.Add(header);

            _y = 6;

            AddSection("Proveedor");
            _provider = new DarkCombo();
            _provider.SetBounds(26, _y, 580, 30);
            for (int i = 0; i < Providers.Names.Length; i++) _provider.Items.Add(Providers.Names[i]);
            _provider.SelectedIndex = Providers.IndexOf(settings.Provider);
            _provider.SelectedIndexChanged += delegate { ProviderChanged(); };
            _body.Controls.Add(_provider);
            _y += 42;

            AddSection("URL base");
            _url = new InputField(false);
            _url.SetBounds(26, _y, 580, 40);
            _url.Placeholder = "https://openrouter.ai/api/v1";
            _url.Value = settings.BaseUrl;
            _body.Controls.Add(_url);
            _y += 52;

            AddSection("API key");
            _showKey = new CheckBox();
            _showKey.Text = "Mostrar";
            _showKey.Font = Theme.Small;
            _showKey.ForeColor = Theme.Muted;
            _showKey.BackColor = Theme.Bg;
            _showKey.FlatStyle = FlatStyle.Flat;
            _showKey.SetBounds(530, _y - 24, 76, 20);
            _showKey.CheckedChanged += delegate { _key.UseSystemPasswordChar = !_showKey.Checked; };
            _body.Controls.Add(_showKey);

            _key = new InputField(false);
            _key.SetBounds(26, _y, 580, 40);
            _key.UseSystemPasswordChar = true;
            _key.Value = settings.ApiKey;
            _body.Controls.Add(_key);
            _y += 52;

            AddSection("Modelo");
            _model = new DarkCombo();
            _model.DropDownStyle = ComboBoxStyle.DropDown;
            _model.SetBounds(26, _y, 400, 30);
            _body.Controls.Add(_model);

            _loadModels = new FlatButton();
            _loadModels.Text = "Cargar modelos";
            _loadModels.Font = Theme.BodyBold;
            _loadModels.BackColor = Theme.Panel2;
            _loadModels.HoverColor = Theme.Panel;
            _loadModels.PressedColor = Theme.Bg;
            _loadModels.BorderColor = Theme.Border;
            _loadModels.SetBounds(438, _y, 168, 30);
            _loadModels.Click += delegate { LoadModels(); };
            _body.Controls.Add(_loadModels);
            _y += 42;

            _testStatus = new Label();
            _testStatus.Text = "Pulsa «Cargar modelos» para comprobar la conexión.";
            _testStatus.Font = Theme.Small;
            _testStatus.ForeColor = Theme.Dim;
            _testStatus.BackColor = Theme.Bg;
            _testStatus.AutoEllipsis = true;
            _testStatus.SetBounds(26, _y, 580, 18);
            _body.Controls.Add(_testStatus);
            _y += 34;

            AddSection("Creatividad");
            _tempValue = new Label();
            _tempValue.Font = Theme.SmallBold;
            _tempValue.ForeColor = Theme.AccentHover;
            _tempValue.BackColor = Theme.Bg;
            _tempValue.TextAlign = ContentAlignment.MiddleRight;
            _tempValue.SetBounds(526, _y - 24, 80, 18);
            _body.Controls.Add(_tempValue);

            _temperature = new Slider();
            _temperature.SetBounds(26, _y, 580, 26);
            _temperature.Minimum = 0;
            _temperature.Maximum = 2;
            _temperature.Value = settings.Temperature;
            _temperature.ValueChanged += delegate
            {
                _tempValue.Text = Fmt.Number(_temperature.Value);
            };
            _body.Controls.Add(_temperature);
            _y += 28;

            Label tempHint = new Label();
            tempHint.Text = "0 = respuestas precisas  ·  2 = más creatividad";
            tempHint.Font = Theme.Small;
            tempHint.ForeColor = Theme.Dim;
            tempHint.BackColor = Theme.Bg;
            tempHint.SetBounds(26, _y, 580, 18);
            _body.Controls.Add(tempHint);
            _y += 32;

            Label tokensLabel = AddSection("Máx. tokens");
            tokensLabel.Width = 180;
            Label contextLabel = new Label();
            contextLabel.Text = "MENSAJES DE CONTEXTO";
            contextLabel.Font = Theme.Label;
            contextLabel.ForeColor = Theme.Dim;
            contextLabel.BackColor = Theme.Bg;
            contextLabel.SetBounds(246, _y - 24, 300, 18);
            _body.Controls.Add(contextLabel);

            _maxTokens = new NumericUpDown();
            _maxTokens.BackColor = Theme.Panel2;
            _maxTokens.ForeColor = Theme.Text;
            _maxTokens.BorderStyle = BorderStyle.FixedSingle;
            _maxTokens.Font = Theme.Body;
            _maxTokens.Minimum = 64;
            _maxTokens.Maximum = 200000;
            _maxTokens.Increment = 256;
            _maxTokens.Value = Clamp(settings.MaxTokens, 64, 200000);
            _maxTokens.SetBounds(26, _y, 180, 28);
            _body.Controls.Add(_maxTokens);

            _context = new NumericUpDown();
            _context.BackColor = Theme.Panel2;
            _context.ForeColor = Theme.Text;
            _context.BorderStyle = BorderStyle.FixedSingle;
            _context.Font = Theme.Body;
            _context.Minimum = 2;
            _context.Maximum = 200;
            _context.Increment = 2;
            _context.Value = Clamp(settings.ContextMessages, 2, 200);
            _context.SetBounds(246, _y, 160, 28);
            _body.Controls.Add(_context);
            _y += 46;

            AddSection("Prompt del sistema");
            _system = new InputField(true);
            _system.SetBounds(26, _y, 580, 128);
            _system.Placeholder = "Instrucciones que definen cómo responde la IA…";
            _system.Value = settings.SystemPrompt;
            _body.Controls.Add(_system);
            _y += 140;

            _streaming = new CheckBox();
            _streaming.Text = "Respuestas en streaming (se muestran mientras se escriben)";
            _streaming.Font = Theme.Body;
            _streaming.ForeColor = Theme.TextSoft;
            _streaming.BackColor = Theme.Bg;
            _streaming.FlatStyle = FlatStyle.Flat;
            _streaming.Checked = settings.Streaming;
            _streaming.SetBounds(26, _y, 580, 24);
            _body.Controls.Add(_streaming);
            _y += 34;

            _tempValue.Text = Fmt.Number(_temperature.Value);
            FillModels(settings.Model);
            UpdateKeyHint();

            _loading = false;
            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
            };
        }

        private static decimal Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private string SelectedProvider()
        {
            int i = _provider.SelectedIndex;
            if (i < 0 || i >= Providers.Ids.Length) return "custom";
            return Providers.Ids[i];
        }

        private Label AddSection(string text)
        {
            Label label = new Label();
            label.Text = text.ToUpperInvariant();
            label.Font = Theme.Label;
            label.ForeColor = Theme.Dim;
            label.BackColor = Theme.Bg;
            label.SetBounds(26, _y, 420, 18);
            _body.Controls.Add(label);
            _y += 24;
            return label;
        }

        private static FlatButton MakeButton(string text, bool accent)
        {
            FlatButton b = new FlatButton();
            b.Text = text;
            b.Font = Theme.BodyBold;
            b.Radius = 8;
            if (accent)
            {
                b.BackColor = Theme.Accent;
                b.HoverColor = Theme.AccentHover;
                b.PressedColor = Theme.AccentDown;
                b.ForeColor = Color.White;
            }
            else
            {
                b.BackColor = Theme.Panel2;
                b.HoverColor = Theme.Panel;
                b.PressedColor = Theme.Bg;
                b.ForeColor = Theme.Text;
            }
            return b;
        }

        private void FillModels(string current)
        {
            string provider = SelectedProvider();
            _model.Items.Clear();
            string[] presets = Providers.Presets(provider);
            for (int i = 0; i < presets.Length; i++)
                if (!string.IsNullOrEmpty(presets[i])) _model.Items.Add(presets[i]);

            if (!string.IsNullOrEmpty(current) && !_model.Items.Contains(current))
                _model.Items.Insert(0, current);

            _model.Text = string.IsNullOrEmpty(current) ? Providers.DefaultModel(provider) : current;
        }

        private void ProviderChanged()
        {
            if (_loading) return;
            string provider = SelectedProvider();
            _url.Value = Providers.DefaultUrl(provider);
            _key.Value = string.Empty;
            FillModels(Providers.DefaultModel(provider));
            UpdateKeyHint();
            _testStatus.Text = "Pulsa «Cargar modelos» para comprobar la conexión.";
            _testStatus.ForeColor = Theme.Dim;
        }

        private void UpdateKeyHint()
        {
            string provider = SelectedProvider();
            if (provider == "ollama")
            {
                _key.Placeholder = "No hace falta para Ollama local";
                _key.Box.Enabled = true;
            }
            else if (Providers.NeedsKey(provider))
            {
                _key.Placeholder = "Pega aquí tu API key";
                _key.Box.Enabled = true;
            }
            else
            {
                _key.Placeholder = "Opcional, según tu servidor";
                _key.Box.Enabled = true;
            }
        }

        private AppSettings Collect()
        {
            AppSettings s = new AppSettings();
            s.Provider = SelectedProvider();
            s.BaseUrl = _url.Value.Trim();
            s.ApiKey = _key.Value.Trim();
            s.Model = _model.Text.Trim();
            s.Temperature = _temperature.Value;
            s.MaxTokens = (int)_maxTokens.Value;
            s.ContextMessages = (int)_context.Value;
            s.SystemPrompt = _system.Value;
            s.Streaming = _streaming.Checked;
            return s;
        }

        public void ApplyTo(AppSettings target)
        {
            AppSettings s = Collect();
            target.Provider = s.Provider;
            target.BaseUrl = s.BaseUrl;
            target.ApiKey = s.ApiKey;
            target.Model = s.Model;
            target.Temperature = s.Temperature;
            target.MaxTokens = s.MaxTokens;
            target.ContextMessages = s.ContextMessages;
            target.SystemPrompt = s.SystemPrompt;
            target.Streaming = s.Streaming;
        }

        private void Save()
        {
            string provider = SelectedProvider();
            if (_url.Value.Trim().Length == 0)
            {
                ShowError("La URL base no puede estar vacía.");
                return;
            }
            if (_model.Text.Trim().Length == 0)
            {
                ShowError("Escribe o elige un modelo.");
                return;
            }
            if (Providers.NeedsKey(provider) && _key.Value.Trim().Length == 0)
            {
                ShowError("Falta la API key del proveedor.");
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        private void ShowError(string message)
        {
            _testStatus.Text = message;
            _testStatus.ForeColor = Theme.Red;
        }

        private void LoadModels()
        {
            AppSettings snapshot = Collect();
            _loadModels.Enabled = false;
            _loadModels.Text = "Cargando…";
            _testStatus.Text = "Conectando con " + Providers.DisplayName(snapshot.Provider) + "…";
            _testStatus.ForeColor = Theme.Amber;

            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                List<string> models = null;
                string error = null;
                try
                {
                    models = ChatRequest.FetchModels(snapshot);
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }

                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        _loadModels.Enabled = true;
                        _loadModels.Text = "Cargar modelos";

                        if (error != null)
                        {
                            _testStatus.Text = error;
                            _testStatus.ForeColor = Theme.Red;
                            return;
                        }

                        string current = _model.Text.Trim();
                        _model.Items.Clear();
                        int max = Math.Min(models.Count, 600);
                        for (int i = 0; i < max; i++) _model.Items.Add(models[i]);
                        if (current.Length > 0 && !_model.Items.Contains(current))
                            _model.Items.Insert(0, current);
                        _model.Text = current;

                        _testStatus.Text = "Conexión OK · " + models.Count + " modelos disponibles";
                        _testStatus.ForeColor = Theme.Green;
                    }));
                }
                catch
                {
                }
            });
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.DarkTitleBar(this);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Native.DarkTitleBar(this);
            Native.DarkScrollbars(_body);
        }
    }
}
