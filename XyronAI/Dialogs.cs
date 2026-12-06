using System;
using System.Drawing;
using System.Windows.Forms;

namespace XyronAI
{
    internal static class Dialogs
    {
        public static bool Prompt(IWin32Window owner, string title, string label, string initial, out string value)
        {
            using (PromptDialog dlg = new PromptDialog(title, label, initial))
            {
                bool ok = dlg.ShowDialog(owner) == DialogResult.OK;
                value = ok ? dlg.Value : null;
                return ok;
            }
        }

        public static bool Confirm(IWin32Window owner, string title, string message)
        {
            using (ConfirmDialog dlg = new ConfirmDialog(title, message, false))
            {
                return dlg.ShowDialog(owner) == DialogResult.OK;
            }
        }

        public static void Info(IWin32Window owner, string title, string message)
        {
            using (ConfirmDialog dlg = new ConfirmDialog(title, message, true))
            {
                dlg.ShowDialog(owner);
            }
        }
    }

    internal class PromptDialog : Form
    {
        private readonly InputField _field;

        public string Value
        {
            get { return _field.Value.Trim(); }
        }

        public PromptDialog(string title, string label, string initial)
        {
            Text = title;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            KeyPreview = true;
            ClientSize = new Size(450, 208);

            Label heading = new Label();
            heading.Text = title;
            heading.Font = Theme.Title;
            heading.ForeColor = Theme.Text;
            heading.BackColor = Theme.Bg;
            heading.SetBounds(22, 16, 400, 26);
            Controls.Add(heading);

            Panel line = new Panel();
            line.BackColor = Theme.BorderSoft;
            line.SetBounds(0, 52, ClientSize.Width, 1);
            Controls.Add(line);

            Label text = new Label();
            text.Text = label;
            text.Font = Theme.Body;
            text.ForeColor = Theme.Muted;
            text.BackColor = Theme.Bg;
            text.SetBounds(22, 72, 400, 22);
            Controls.Add(text);

            _field = new InputField(false);
            _field.SetBounds(22, 98, 406, 40);
            _field.Value = initial;
            Controls.Add(_field);

            FlatButton cancel = MakeButton("Cancelar", false);
            cancel.SetBounds(242, 158, 94, 34);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(cancel);

            FlatButton ok = MakeButton("Aceptar", true);
            ok.SetBounds(344, 158, 84, 34);
            ok.Click += delegate { Accept(); };
            Controls.Add(ok);

            AcceptButton = null;
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
                else if (e.KeyCode == Keys.Enter)
                {
                    Accept();
                    e.SuppressKeyPress = true;
                }
            };

            Shown += delegate { _field.Box.Focus(); _field.Box.SelectAll(); };
        }

        private void Accept()
        {
            if (_field.Value.Trim().Length == 0)
            {
                _field.Box.Focus();
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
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

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.DarkTitleBar(this);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Native.DarkTitleBar(this);
        }
    }

    internal class ConfirmDialog : Form
    {
        private readonly bool _infoOnly;

        public ConfirmDialog(string title, string message, bool infoOnly)
        {
            _infoOnly = infoOnly;
            Text = title;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            KeyPreview = true;
            ClientSize = new Size(470, 232);

            Label heading = new Label();
            heading.Text = title;
            heading.Font = Theme.Title;
            heading.ForeColor = Theme.Text;
            heading.BackColor = Theme.Bg;
            heading.SetBounds(22, 16, 420, 26);
            Controls.Add(heading);

            Panel line = new Panel();
            line.BackColor = Theme.BorderSoft;
            line.SetBounds(0, 52, ClientSize.Width, 1);
            Controls.Add(line);

            Label text = new Label();
            text.Text = message;
            text.Font = Theme.Body;
            text.ForeColor = Theme.TextSoft;
            text.BackColor = Theme.Bg;
            text.SetBounds(22, 72, 426, 90);
            Controls.Add(text);

            if (infoOnly)
            {
                FlatButton ok = MakeButton("Entendido", true);
                ok.SetBounds(354, 178, 94, 34);
                ok.Click += delegate { DialogResult = DialogResult.OK; Close(); };
                Controls.Add(ok);
            }
            else
            {
                FlatButton cancel = MakeButton("Cancelar", false);
                cancel.SetBounds(252, 178, 94, 34);
                cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
                Controls.Add(cancel);

                FlatButton yes = MakeButton("Sí", true);
                yes.SetBounds(354, 178, 94, 34);
                yes.Click += delegate { DialogResult = DialogResult.OK; Close(); };
                Controls.Add(yes);
            }

            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
                else if (e.KeyCode == Keys.Enter && !infoOnly)
                {
                    DialogResult = DialogResult.OK;
                    Close();
                    e.SuppressKeyPress = true;
                }
            };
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

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.DarkTitleBar(this);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Native.DarkTitleBar(this);
        }
    }
}
