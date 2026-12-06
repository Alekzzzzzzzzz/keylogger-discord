using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace XyronEPulseNative
{
    internal class RoundedPanel : Panel
    {
        private Color _top;
        private Color _bottom;
        private Color _border;
        private int _radius;

        public RoundedPanel(Color top, Color bottom, Color border, int radius)
        {
            _top = top;
            _bottom = bottom;
            _border = border;
            _radius = radius;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.DoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Ui.Round(this, _radius);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Ui.PaintCard(e.Graphics, new Rectangle(0, 0, Width, Height), _top, _bottom, _border, _radius);
            base.OnPaint(e);
        }
    }

    internal class FutureCard : Panel
    {
        public int AnimationFrame;

        public FutureCard(Color back, Color border)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.DoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = back;
            // border se conserva para compatibilidad.
            Tag = border;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle body = new Rectangle(1, 1, Width - 3, Height - 3);
            Color border = Tag is Color ? (Color)Tag : Ui.Border;

            // Sombra + glow futurista.
            using (GraphicsPath shadowPath = Ui.RoundedRect(new Rectangle(4, 5, Width - 5, Height - 5), 12))
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
                g.FillPath(shadow, shadowPath);

            Ui.PaintCard(g, body, Ui.Card, Ui.Black, border, 12);

            int scanY = AnimationFrame % Math.Max(1, Height - 6);
            using (Pen pen = new Pen(Color.FromArgb(45, Ui.Yellow.R, Ui.Yellow.G, Ui.Yellow.B), 1f))
                g.DrawLine(pen, 5, scanY + 2, Width - 6, scanY + 2);

            base.OnPaint(e);
        }
    }

    internal class ToggleSwitch : Control
    {
        private bool _value;

        public event EventHandler ValueChanged;

        public ToggleSwitch(bool value)
        {
            _value = value;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.DoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Size = new Size(54, 28);
        }

        public bool Value
        {
            get { return _value; }
            set
            {
                if (_value == value) return;
                _value = value;
                Invalidate();
                EventHandler handler = ValueChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        protected override void OnClick(EventArgs e)
        {
            Value = !Value;
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle track = new Rectangle(0, 0, Width, Height);
            Color trackColor = _value ? Ui.GreenDark : Color.FromArgb(38, 32, 10);
            Color knobColor = _value ? Ui.Yellow : Ui.Muted;
            using (GraphicsPath path = Ui.RoundedRect(track, Height / 2))
            {
                using (SolidBrush brush = new SolidBrush(trackColor)) g.FillPath(brush, path);
                using (Pen pen = new Pen(_value ? Ui.Yellow : Ui.Border, 1f)) g.DrawPath(pen, path);
            }
            int knob = Height - 8;
            int x = _value ? Width - knob - 4 : 4;
            using (SolidBrush brush = new SolidBrush(knobColor))
                g.FillEllipse(brush, new Rectangle(x, 4, knob, knob));
            base.OnPaint(e);
        }
    }
}
