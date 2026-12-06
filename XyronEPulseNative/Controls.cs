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
            Color trackColor = _value ? Ui.GreenDark : Color.FromArgb(38, 54, 58);
            Color knobColor = _value ? Ui.Green : Color.FromArgb(130, 151, 156);
            using (GraphicsPath path = Ui.RoundedRect(track, Height / 2))
            {
                using (SolidBrush brush = new SolidBrush(trackColor)) g.FillPath(brush, path);
                using (Pen pen = new Pen(_value ? Ui.Green : Ui.Border, 1f)) g.DrawPath(pen, path);
            }
            int knob = Height - 8;
            int x = _value ? Width - knob - 4 : 4;
            using (SolidBrush brush = new SolidBrush(knobColor))
                g.FillEllipse(brush, new Rectangle(x, 4, knob, knob));
            base.OnPaint(e);
        }
    }
}
