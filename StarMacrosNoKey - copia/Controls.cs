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

    internal class ParticleOverlay : Control
    {
        private readonly Random _rand = new Random(20261129);
        private readonly Particle[] _particles;
        private int _frame;

        public ParticleOverlay(int count)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.DoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Enabled = false;
            TabStop = false;
            Dock = DockStyle.Fill;
            _particles = CreateParticles(count, _rand, Width, Height);
        }

        private static Particle[] CreateParticles(int count, Random rand, int w, int h)
        {
            Particle[] ps = new Particle[count];
            for (int i = 0; i < ps.Length; i++)
            {
                ps[i].X = rand.NextDouble() * Math.Max(1, w);
                ps[i].Y = rand.NextDouble() * Math.Max(1, h);
                ps[i].VX = (rand.NextDouble() - .5) * .9;
                ps[i].VY = (rand.NextDouble() - .5) * .9;
                ps[i].R = rand.NextDouble() * 2.4 + .7;
                ps[i].A = rand.NextDouble() * .55 + .18;
            }
            return ps;
        }

        public void Tick()
        {
            _frame++;
            int w = Math.Max(1, Width);
            int h = Math.Max(1, Height);
            for (int i = 0; i < _particles.Length; i++)
            {
                _particles[i].X += _particles[i].VX;
                _particles[i].Y += _particles[i].VY;
                if (_particles[i].X < -12) _particles[i].X = w + 12;
                if (_particles[i].X > w + 12) _particles[i].X = -12;
                if (_particles[i].Y < -12) _particles[i].Y = h + 12;
                if (_particles[i].Y > h + 12) _particles[i].Y = -12;
            }
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            int w = Math.Max(1, Width);
            int h = Math.Max(1, Height);
            for (int i = 0; i < _particles.Length; i++)
            {
                _particles[i].X = _rand.NextDouble() * w;
                _particles[i].Y = _rand.NextDouble() * h;
            }
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // No borrar la capa transparente ni tapar la app.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int i = 0; i < _particles.Length; i++)
            {
                float x = (float)_particles[i].X;
                float y = (float)_particles[i].Y;
                float r = (float)_particles[i].R;
                int alpha = (int)(150 * _particles[i].A);
                // núcleo + halo amarillo
                using (SolidBrush halo = new SolidBrush(Color.FromArgb(Math.Max(8, alpha / 3), Ui.Yellow.R, Ui.Yellow.G, Ui.Yellow.B)))
                    g.FillEllipse(halo, x - r * 3, y - r * 3, r * 6, r * 6);
                using (SolidBrush core = new SolidBrush(Color.FromArgb(Math.Min(230, alpha + 60), Ui.Yellow.R, Ui.Yellow.G, Ui.Yellow.B)))
                    g.FillEllipse(core, x - r, y - r, r * 2, r * 2);
            }
        }

        private struct Particle
        {
            public double X, Y, VX, VY, R, A;
        }
    }

    internal class ToggleSwitch : Control
    {
        private bool _value;
        private bool _hover;
        private float _anim;
        private readonly System.Windows.Forms.Timer _timer;

        public event EventHandler ValueChanged;

        public ToggleSwitch(bool value)
        {
            _value = value;
            _anim = value ? 1f : 0f;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.DoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Size = new Size(104, 48);
            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 15;
            _timer.Tick += delegate(object s, EventArgs e)
            {
                float target = _value ? 1f : 0f;
                _anim += (target - _anim) * .22f;
                if (Math.Abs(target - _anim) < .005f) _anim = target;
                Invalidate();
            };
            _timer.Start();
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

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e) { Value = !Value; Invalidate(); base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle track = new Rectangle(2, 3, Width - 4, Height - 6);
            Color trackColor = _value ? Ui.GreenDark : Color.FromArgb(32, 27, 8);
            Color knobColor = _value ? Ui.YellowBright : Color.FromArgb(168, 154, 91);

            // Halo exterior + track con gradiente.
            using (SolidBrush halo = new SolidBrush(Color.FromArgb(_value ? 55 : 25, Ui.Yellow.R, Ui.Yellow.G, Ui.Yellow.B)))
            using (GraphicsPath haloPath = Ui.RoundedRect(new Rectangle(0, 0, Width, Height), Height / 2))
                g.FillPath(halo, haloPath);

            using (GraphicsPath path = Ui.RoundedRect(track, track.Height / 2))
            {
                using (LinearGradientBrush brush = new LinearGradientBrush(track,
                    _value ? Color.FromArgb(82, 68, 0) : Color.FromArgb(18, 16, 8),
                    _value ? Color.FromArgb(116, 95, 0) : Color.FromArgb(32, 27, 8), LinearGradientMode.Vertical))
                    g.FillPath(brush, path);
                using (Pen pen = new Pen(_value ? Ui.Yellow : Color.FromArgb(104, 88, 36), _hover ? 2f : 1.4f))
                    g.DrawPath(pen, path);
                if (_value || _hover)
                {
                    using (Pen glow = new Pen(Color.FromArgb(_hover ? 130 : 80, Ui.Yellow.R, Ui.Yellow.G, Ui.Yellow.B), 3f))
                        g.DrawPath(glow, path);
                }
            }

            int knob = track.Height - 8;
            float kx = track.X + 4 + (track.Width - knob - 8) * _anim;
            float ky = track.Y + 4;
            // sombra del knob + brillo
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(110, 0, 0, 0)))
                g.FillEllipse(shadow, kx + 2, ky + 3, knob, knob);
            using (SolidBrush knobBrush = new SolidBrush(knobColor))
                g.FillEllipse(knobBrush, kx, ky, knob, knob);
            using (SolidBrush knobShine = new SolidBrush(Color.FromArgb(90, 255, 255, 255)))
                g.FillEllipse(knobShine, kx + knob * .25f, ky + knob * .18f, knob * .42f, knob * .28f);

            using (SolidBrush textBrush = new SolidBrush(_value ? Ui.Black : Ui.Yellow))
            using (Font font = Ui.Font(8f, true))
            {
                string text = _value ? "ON" : "OFF";
                SizeF sz = g.MeasureString(text, font);
                float tx = _value ? 11 : Width - sz.Width - 11;
                g.DrawString(text, font, textBrush, tx, (Height - sz.Height) / 2f);
            }
            base.OnPaint(e);
        }
    }
}
