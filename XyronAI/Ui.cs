using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace XyronAI
{
    public class FlatButton : Control
    {
        private bool _hover;
        private bool _down;

        public Color HoverColor { get; set; }
        public Color PressedColor { get; set; }
        public Color BorderColor { get; set; }
        public int Radius { get; set; }

        public FlatButton()
        {
            SetStyle(ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            HoverColor = Theme.Panel2;
            PressedColor = Theme.Panel;
            BorderColor = Color.Transparent;
            Radius = 9;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            Cursor = Cursors.Hand;
            TabStop = false;
            Height = 32;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color outer = Parent == null ? Theme.Bg : Parent.BackColor;
            using (SolidBrush clear = new SolidBrush(outer)) g.FillRectangle(clear, ClientRectangle);

            Color fill = BackColor;
            if (!Enabled) fill = Theme.Mix(BackColor, outer, 0.55);
            else if (_down) fill = PressedColor;
            else if (_hover) fill = HoverColor;

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.Round(r, Radius))
            {
                using (SolidBrush brush = new SolidBrush(fill)) g.FillPath(brush, path);
                if (BorderColor.A > 0)
                {
                    using (Pen pen = new Pen(BorderColor)) g.DrawPath(pen, path);
                }
            }

            Color text = Enabled ? ForeColor : Theme.Mix(ForeColor, outer, 0.5);
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            _down = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) _down = true;
            Invalidate();
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _down = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Invalidate();
            base.OnEnabledChanged(e);
        }
    }

    public class Chip : Control
    {
        public int MaxTextWidth { get; set; }

        public Chip()
        {
            SetStyle(ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Panel2;
            ForeColor = Theme.Muted;
            Font = Theme.SmallBold;
            Height = 28;
            MaxTextWidth = 190;
            Cursor = Cursors.Hand;
            TabStop = false;
            AutoSize = false;
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            AdjustSize();
            Invalidate();
        }

        private void AdjustSize()
        {
            Size s = GetPreferredSize(Size.Empty);
            Width = s.Width;
            Height = s.Height;
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            int textWidth = TextRenderer.MeasureText(Text == null ? "" : Text, Font).Width;
            if (textWidth > MaxTextWidth) textWidth = MaxTextWidth;
            return new Size(textWidth + 26, 28);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush clear = new SolidBrush(Parent == null ? Theme.Bg : Parent.BackColor))
                g.FillRectangle(clear, ClientRectangle);

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.Round(r, Height / 2))
            {
                using (SolidBrush brush = new SolidBrush(BackColor)) g.FillPath(brush, path);
                using (Pen pen = new Pen(Theme.Border)) g.DrawPath(pen, path);
            }

            TextRenderer.DrawText(g, Text == null ? "" : Text, Font, r, ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    public class DarkCombo : ComboBox
    {
        private IntPtr _editBrush = IntPtr.Zero;

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateSolidBrush(int color);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr obj);

        [DllImport("gdi32.dll")]
        private static extern int SetTextColor(IntPtr hdc, int color);

        [DllImport("gdi32.dll")]
        private static extern int SetBkColor(IntPtr hdc, int color);

        public DarkCombo()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            DropDownStyle = ComboBoxStyle.DropDownList;
            FlatStyle = FlatStyle.Flat;
            BackColor = Theme.Panel2;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            ItemHeight = 24;
            IntegralHeight = false;
            DropDownHeight = 320;
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Items.Count) return;

            Graphics g = e.Graphics;
            bool closed = (e.State & DrawItemState.ComboBoxEdit) != 0;
            bool selected = !closed && (e.State & DrawItemState.Selected) != 0;
            using (SolidBrush back = new SolidBrush(selected ? Theme.AccentDim : Theme.Panel2))
                g.FillRectangle(back, e.Bounds);

            string text = Items[e.Index] == null ? string.Empty : Items[e.Index].ToString();
            Rectangle r = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 12, e.Bounds.Height);
            TextRenderer.DrawText(g, text, Font, r, Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0133 || m.Msg == 0x0134)
            {
                if (_editBrush == IntPtr.Zero)
                    _editBrush = CreateSolidBrush(ColorTranslator.ToWin32(Theme.Panel2));
                SetTextColor(m.WParam, ColorTranslator.ToWin32(Theme.Text));
                SetBkColor(m.WParam, ColorTranslator.ToWin32(Theme.Panel2));
                m.Result = _editBrush;
                return;
            }
            base.WndProc(ref m);
        }

        protected override void Dispose(bool disposing)
        {
            if (_editBrush != IntPtr.Zero)
            {
                DeleteObject(_editBrush);
                _editBrush = IntPtr.Zero;
            }
            base.Dispose(disposing);
        }
    }

    public class ChatListBox : ListBox
    {
        private int _hover = -1;

        public ChatListBox()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            BorderStyle = BorderStyle.None;
            BackColor = Theme.Sidebar;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            ItemHeight = 60;
            IntegralHeight = false;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Items.Count) return;

            Conversation c = Items[e.Index] as Conversation;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            bool selected = (e.State & DrawItemState.Selected) != 0;
            bool hover = e.Index == _hover;

            using (SolidBrush back = new SolidBrush(Theme.Sidebar)) g.FillRectangle(back, e.Bounds);

            Rectangle r = new Rectangle(e.Bounds.X + 1, e.Bounds.Y + 2, e.Bounds.Width - 3, e.Bounds.Height - 5);
            if (selected || hover)
            {
                using (GraphicsPath path = Theme.Round(r, 9))
                using (SolidBrush brush = new SolidBrush(selected ? Theme.Panel2 : Theme.Mix(Theme.Sidebar, Theme.Panel, 0.55)))
                    g.FillPath(brush, path);

                if (selected)
                {
                    using (SolidBrush bar = new SolidBrush(Theme.Accent))
                        g.FillRectangle(bar, r.X + 2, r.Y + 12, 3, r.Height - 24);
                }
            }

            string title = c == null || string.IsNullOrEmpty(c.Title) ? "Nuevo chat" : c.Title;
            int count = c == null ? 0 : c.Messages.Count;
            string sub = c == null ? "" : Fmt.Relative(c.Updated) + "  ·  " + count + (count == 1 ? " mensaje" : " mensajes");

            Rectangle titleRect = new Rectangle(r.X + 14, r.Y + 9, r.Width - 22, 20);
            TextRenderer.DrawText(g, title, Theme.BodyBold, titleRect,
                selected ? Theme.Text : Theme.TextSoft,
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.Left);

            Rectangle subRect = new Rectangle(r.X + 14, r.Y + 31, r.Width - 22, 16);
            TextRenderer.DrawText(g, sub, Theme.Small, subRect, Theme.Dim,
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.Left);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int index = IndexFromPoint(e.Location);
            if (index != _hover)
            {
                _hover = index;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Items.Count == 0)
            {
                TextRenderer.DrawText(e.Graphics, "Todavía no hay chats.\nPulsa «Nuevo chat».",
                    Theme.Small, new Rectangle(10, 20, Width - 20, 50), Theme.Dim,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak);
            }
        }
    }

    public class InputField : Panel
    {
        private readonly bool _multiline;
        private readonly Label _cue;
        private bool _focused;

        public TextBox Box { get; private set; }

        public InputField(bool multiline)
        {
            _multiline = multiline;
            DoubleBuffered = true;
            BackColor = Theme.Panel;
            Padding = multiline ? new Padding(12, 10, 12, 10) : new Padding(0);

            Box = new TextBox();
            Box.BorderStyle = BorderStyle.None;
            Box.BackColor = Theme.Panel;
            Box.ForeColor = Theme.Text;
            Box.Font = multiline ? Theme.BodyLarge : Theme.Body;
            Box.Multiline = multiline;
            if (multiline)
            {
                Box.Dock = DockStyle.Fill;
                Box.ScrollBars = ScrollBars.None;
                Box.AcceptsReturn = true;
            }
            Controls.Add(Box);

            _cue = new Label();
            _cue.AutoSize = false;
            _cue.BackColor = Theme.Panel;
            _cue.ForeColor = Theme.Dim;
            _cue.Font = Box.Font;
            _cue.Text = string.Empty;
            _cue.Visible = false;
            _cue.Cursor = Cursors.IBeam;
            _cue.Click += delegate { Box.Focus(); };
            Controls.Add(_cue);
            _cue.BringToFront();

            Box.TextChanged += delegate { UpdateCue(); };
            Box.GotFocus += delegate { _focused = true; Invalidate(); UpdateCue(); };
            Box.LostFocus += delegate { _focused = false; Invalidate(); UpdateCue(); };
            Click += delegate { Box.Focus(); };
            Resize += delegate { LayoutInner(); };

            LayoutInner();
        }

        public string Placeholder
        {
            get { return _cue.Text; }
            set { _cue.Text = value; UpdateCue(); }
        }

        public string Value
        {
            get { return Box.Text; }
            set { Box.Text = value; }
        }

        public bool UseSystemPasswordChar
        {
            get { return Box.UseSystemPasswordChar; }
            set { Box.UseSystemPasswordChar = value; }
        }

        private void UpdateCue()
        {
            _cue.Visible = Box.TextLength == 0 && !_focused;
        }

        private void LayoutInner()
        {
            if (_multiline)
            {
                _cue.Left = 14;
                _cue.Top = 12;
                _cue.Width = Math.Max(10, Width - 28);
                _cue.Height = 24;
                return;
            }

            int h = Box.PreferredHeight;
            Box.Left = 13;
            Box.Top = Math.Max(0, (Height - h) / 2);
            Box.Width = Math.Max(10, Width - 26);

            _cue.Left = 14;
            _cue.Top = Math.Max(0, (Height - 20) / 2);
            _cue.Width = Math.Max(10, Width - 28);
            _cue.Height = 20;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.Round(r, 10))
            using (Pen pen = new Pen(_focused ? Theme.Accent : Theme.Border))
                e.Graphics.DrawPath(pen, path);
        }
    }

    public class Slider : Control
    {
        private double _min = 0;
        private double _max = 2;
        private double _value = 0.7;
        private bool _dragging;

        public event EventHandler ValueChanged;

        public Slider()
        {
            SetStyle(ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            Height = 26;
            Cursor = Cursors.Hand;
            BackColor = Theme.Bg;
            TabStop = false;
        }

        public double Minimum
        {
            get { return _min; }
            set { _min = value; Invalidate(); }
        }

        public double Maximum
        {
            get { return _max; }
            set { _max = value; Invalidate(); }
        }

        public double Value
        {
            get { return _value; }
            set
            {
                double v = Math.Max(_min, Math.Min(_max, value));
                v = Math.Round(v * 10) / 10.0;
                if (Math.Abs(v - _value) < 0.0001) return;
                _value = v;
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush back = new SolidBrush(Parent == null ? Theme.Bg : Parent.BackColor))
                g.FillRectangle(back, ClientRectangle);

            int pad = 8;
            int cy = Height / 2;
            Rectangle track = new Rectangle(pad, cy - 2, Math.Max(1, Width - pad * 2), 4);

            using (GraphicsPath tp = Theme.Round(track, 2))
            using (SolidBrush tb = new SolidBrush(Theme.Panel2))
                g.FillPath(tb, tp);

            double range = _max - _min;
            double t = range <= 0 ? 0 : (_value - _min) / range;
            int x = track.X + (int)(track.Width * t);

            Rectangle fill = new Rectangle(track.X, track.Y, Math.Max(2, x - track.X), track.Height);
            using (GraphicsPath fp = Theme.Round(fill, 2))
            using (SolidBrush fb = new SolidBrush(Theme.Accent))
                g.FillPath(fb, fp);

            using (SolidBrush thumb = new SolidBrush(Theme.AccentHover))
                g.FillEllipse(thumb, x - 6, cy - 6, 12, 12);
            using (SolidBrush inner = new SolidBrush(Color.White))
                g.FillEllipse(inner, x - 2, cy - 2, 4, 4);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                SetFromX(e.X);
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging) SetFromX(e.X);
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _dragging = false;
            base.OnMouseUp(e);
        }

        private void SetFromX(int x)
        {
            int pad = 8;
            int width = Math.Max(1, Width - pad * 2);
            double t = (double)(x - pad) / width;
            if (t < 0) t = 0;
            if (t > 1) t = 1;
            Value = _min + (_max - _min) * t;
        }
    }

    internal class DarkColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.Panel; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Panel; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Panel; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Panel; } }
        public override Color MenuBorder { get { return Theme.Border; } }
        public override Color MenuItemBorder { get { return Theme.Accent; } }
        public override Color MenuItemSelected { get { return Theme.AccentDim; } }
        public override Color MenuItemSelectedGradientBegin { get { return Theme.AccentDim; } }
        public override Color MenuItemSelectedGradientEnd { get { return Theme.AccentDim; } }
        public override Color MenuItemPressedGradientBegin { get { return Theme.Panel2; } }
        public override Color MenuItemPressedGradientEnd { get { return Theme.Panel2; } }
        public override Color SeparatorDark { get { return Theme.Border; } }
        public override Color SeparatorLight { get { return Theme.Border; } }
    }

    internal static class MenuTheme
    {
        public static void Apply(ContextMenuStrip menu)
        {
            if (menu == null) return;
            menu.Renderer = new ToolStripProfessionalRenderer(new DarkColorTable());
            menu.BackColor = Theme.Panel;
            menu.ForeColor = Theme.Text;
            menu.ShowImageMargin = false;
            menu.Font = Theme.Body;
            menu.Padding = new Padding(2);
            StyleItems(menu.Items);
        }

        private static void StyleItems(ToolStripItemCollection items)
        {
            for (int i = 0; i < items.Count; i++)
            {
                items[i].ForeColor = Theme.Text;
                ToolStripMenuItem item = items[i] as ToolStripMenuItem;
                if (item != null) StyleItems(item.DropDownItems);
            }
        }
    }
}
