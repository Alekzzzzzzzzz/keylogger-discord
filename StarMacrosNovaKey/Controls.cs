using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace XyronEPulseNative
{
    internal enum SurfaceStyle
    {
        Content,
        Sidebar,
        Header
    }

    internal static class IconPainter
    {
        public static void Draw(Graphics g, int kind, RectangleF r, Color color, float width)
        {
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen pen = new Pen(color, width))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                float x = r.X, y = r.Y, w = r.Width, h = r.Height;

                switch (kind)
                {
                    case 0: // dashboard
                        DrawRoundRect(g, pen, x + w * .08f, y + h * .08f, w * .36f, h * .36f, 2f);
                        DrawRoundRect(g, pen, x + w * .56f, y + h * .08f, w * .36f, h * .36f, 2f);
                        DrawRoundRect(g, pen, x + w * .08f, y + h * .56f, w * .36f, h * .36f, 2f);
                        DrawRoundRect(g, pen, x + w * .56f, y + h * .56f, w * .36f, h * .36f, 2f);
                        break;
                    case 1: // bolt
                        PointF[] bolt = new PointF[]
                        {
                            new PointF(x + w * .56f, y + h * .02f),
                            new PointF(x + w * .16f, y + h * .56f),
                            new PointF(x + w * .45f, y + h * .56f),
                            new PointF(x + w * .36f, y + h * .98f),
                            new PointF(x + w * .86f, y + h * .38f),
                            new PointF(x + w * .55f, y + h * .38f)
                        };
                        g.DrawPolygon(pen, bolt);
                        break;
                    case 2: // build blocks
                        DrawRoundRect(g, pen, x + w * .04f, y + h * .12f, w * .42f, h * .22f, 2f);
                        DrawRoundRect(g, pen, x + w * .54f, y + h * .12f, w * .42f, h * .22f, 2f);
                        DrawRoundRect(g, pen, x + w * .12f, y + h * .39f, w * .42f, h * .22f, 2f);
                        DrawRoundRect(g, pen, x + w * .62f, y + h * .39f, w * .34f, h * .22f, 2f);
                        DrawRoundRect(g, pen, x + w * .04f, y + h * .66f, w * .56f, h * .22f, 2f);
                        break;
                    case 3: // pickaxe
                        g.DrawLine(pen, x + w * .20f, y + h * .84f, x + w * .64f, y + h * .36f);
                        using (GraphicsPath head = new GraphicsPath())
                        {
                            head.AddBezier(x + w * .38f, y + h * .20f, x + w * .58f, y + h * .02f,
                                           x + w * .88f, y + h * .10f, x + w * .94f, y + h * .34f);
                            head.AddBezier(x + w * .94f, y + h * .34f, x + w * .82f, y + h * .28f,
                                           x + w * .68f, y + h * .30f, x + w * .58f, y + h * .40f);
                            g.DrawPath(pen, head);
                        }
                        break;
                    case 4: // users
                        g.DrawEllipse(pen, x + w * .30f, y + h * .08f, w * .40f, h * .36f);
                        using (GraphicsPath shoulders = new GraphicsPath())
                        {
                            shoulders.AddArc(x + w * .08f, y + h * .48f, w * .84f, h * .74f, 190f, 160f);
                            g.DrawPath(pen, shoulders);
                        }
                        break;
                    case 5: // gear
                        g.DrawEllipse(pen, x + w * .28f, y + h * .28f, w * .44f, h * .44f);
                        for (int i = 0; i < 8; i++)
                        {
                            double a = Math.PI * 2.0 * i / 8.0;
                            float cx = x + w / 2f;
                            float cy = y + h / 2f;
                            float r1 = w * .31f;
                            float r2 = w * .45f;
                            g.DrawLine(pen, cx + (float)Math.Cos(a) * r1, cy + (float)Math.Sin(a) * r1,
                                       cx + (float)Math.Cos(a) * r2, cy + (float)Math.Sin(a) * r2);
                        }
                        break;
                    case 6: // key
                        g.DrawEllipse(pen, x + w * .06f, y + h * .28f, w * .38f, h * .38f);
                        g.DrawLine(pen, x + w * .42f, y + h * .50f, x + w * .94f, y + h * .50f);
                        g.DrawLine(pen, x + w * .78f, y + h * .50f, x + w * .78f, y + h * .72f);
                        g.DrawLine(pen, x + w * .90f, y + h * .50f, x + w * .90f, y + h * .66f);
                        break;
                    case 7: // cursor
                        PointF[] cursor = new PointF[]
                        {
                            new PointF(x + w * .20f, y + h * .08f),
                            new PointF(x + w * .83f, y + h * .52f),
                            new PointF(x + w * .52f, y + h * .58f),
                            new PointF(x + w * .40f, y + h * .90f)
                        };
                        g.DrawPolygon(pen, cursor);
                        break;
                    case 9: // clock
                        g.DrawEllipse(pen, x + w * .08f, y + h * .08f, w * .84f, h * .84f);
                        g.DrawLine(pen, x + w * .50f, y + h * .28f, x + w * .50f, y + h * .52f);
                        g.DrawLine(pen, x + w * .50f, y + h * .52f, x + w * .68f, y + h * .62f);
                        break;
                    case 10: // pulse
                        g.DrawLines(pen, new PointF[]
                        {
                            new PointF(x + w * .02f, y + h * .58f),
                            new PointF(x + w * .24f, y + h * .58f),
                            new PointF(x + w * .36f, y + h * .20f),
                            new PointF(x + w * .52f, y + h * .84f),
                            new PointF(x + w * .66f, y + h * .44f),
                            new PointF(x + w * .78f, y + h * .58f),
                            new PointF(x + w * .98f, y + h * .58f)
                        });
                        break;
                    default:
                        g.DrawEllipse(pen, x + w * .15f, y + h * .15f, w * .70f, h * .70f);
                        break;
                }
            }
            g.SmoothingMode = old;
        }

        private static void DrawRoundRect(Graphics g, Pen pen, float x, float y, float w, float h, float radius)
        {
            using (GraphicsPath path = Ui.Round(new RectangleF(x, y, w, h), radius))
                g.DrawPath(pen, path);
        }

        public static void DrawChevron(Graphics g, RectangleF r, Color color, float width, bool right)
        {
            using (Pen pen = new Pen(color, width))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                float cx = r.X + r.Width / 2f;
                float cy = r.Y + r.Height / 2f;
                float dx = right ? 3f : -3f;
                g.DrawLines(pen, new PointF[]
                {
                    new PointF(cx - dx, cy - 4f),
                    new PointF(cx + dx, cy),
                    new PointF(cx - dx, cy + 4f)
                });
            }
        }
    }

    internal class StarSurface : Panel
    {
        private readonly Random _rand = new Random(20261130);
        private Particle[] _particles;
        private int _frame;

        public SurfaceStyle Style;
        public int ParticleCount;

        public StarSurface(SurfaceStyle style, int particleCount)
        {
            Style = style;
            ParticleCount = particleCount;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Bg;
        }

        private void EnsureParticles()
        {
            if (_particles != null && _particles.Length == ParticleCount) return;
            _particles = new Particle[Math.Max(0, ParticleCount)];
            for (int i = 0; i < _particles.Length; i++)
            {
                _particles[i].X = _rand.NextDouble() * Math.Max(1, Width);
                _particles[i].Y = _rand.NextDouble() * Math.Max(1, Height);
                _particles[i].VX = (_rand.NextDouble() - .5) * .35;
                _particles[i].VY = -(.12 + _rand.NextDouble() * .42);
                _particles[i].R = .8 + _rand.NextDouble() * 1.9;
                _particles[i].A = .18 + _rand.NextDouble() * .52;
            }
        }

        public void Tick()
        {
            if (!Visible) return;
            Form form = FindForm();
            if (form != null && form.WindowState == FormWindowState.Minimized) return;
            EnsureParticles();
            int w = Math.Max(1, ClientSize.Width);
            int h = Math.Max(1, ClientSize.Height);
            for (int i = 0; i < _particles.Length; i++)
            {
                _particles[i].X += _particles[i].VX;
                _particles[i].Y += _particles[i].VY;
                if (_particles[i].Y < -10) { _particles[i].Y = h + 8; _particles[i].X = _rand.NextDouble() * w; }
                if (_particles[i].X < -10) _particles[i].X = w + 8;
                if (_particles[i].X > w + 10) _particles[i].X = -8;
            }
            _frame++;
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = ClientRectangle;
            if (r.Width <= 0 || r.Height <= 0) return;

            Color top = Style == SurfaceStyle.Sidebar ? Color.FromArgb(11, 11, 12) : Color.FromArgb(8, 8, 9);
            Color bottom = Style == SurfaceStyle.Sidebar ? Color.FromArgb(4, 4, 5) : Color.FromArgb(4, 4, 5);
            using (LinearGradientBrush bg = new LinearGradientBrush(r, top, bottom, 90f))
                g.FillRectangle(bg, r);

            if (Style == SurfaceStyle.Content || Style == SurfaceStyle.Sidebar)
            {
                Ui.RadialGlow(g, new RectangleF(r.Width * .52f, -170f, 760f, 520f), Ui.Yellow, Style == SurfaceStyle.Content ? 16 : 10);
                Ui.RadialGlow(g, new RectangleF(-220f, r.Height - 300f, 620f, 480f), Color.FromArgb(255, 178, 0), 12);
            }
            if (Style == SurfaceStyle.Header)
            {
                Ui.RadialGlow(g, new RectangleF(r.Width * .68f, -140f, 560f, 320f), Ui.Yellow, 18);
            }

            if (Style == SurfaceStyle.Sidebar)
            {
                using (Pen line = new Pen(Color.FromArgb(7, 255, 224, 90), 1f))
                {
                    for (int x = -r.Height; x < r.Width; x += 42)
                        g.DrawLine(line, x, r.Height, x + r.Height, 0);
                }
                using (Pen edge = new Pen(Color.FromArgb(38, 255, 214, 0), 1f))
                    g.DrawLine(edge, r.Width - 1, 0, r.Width - 1, r.Height);
            }

            if (Style == SurfaceStyle.Header)
            {
                using (LinearGradientBrush hair = new LinearGradientBrush(
                    new Rectangle(0, r.Height - 1, Math.Max(1, r.Width), 1),
                    Color.FromArgb(90, Ui.Yellow), Color.FromArgb(6, Ui.Yellow), 0f))
                {
                    g.FillRectangle(hair, 0, r.Height - 1, r.Width, 1);
                }
            }

            if (Style == SurfaceStyle.Content)
            {
                using (SolidBrush dot = new SolidBrush(Color.FromArgb(17, 255, 244, 200)))
                {
                    for (int y = 14; y < r.Height; y += 26)
                        for (int x = 14; x < r.Width; x += 26)
                            g.FillEllipse(dot, x, y, 1.2f, 1.2f);
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            EnsureParticles();
            for (int i = 0; i < _particles.Length; i++)
            {
                float x = (float)_particles[i].X;
                float y = (float)_particles[i].Y;
                float rad = (float)_particles[i].R;
                int alpha = (int)(150 * _particles[i].A);
                using (SolidBrush halo = new SolidBrush(Color.FromArgb(Math.Max(5, alpha / 4), Ui.Yellow)))
                    g.FillEllipse(halo, x - rad * 3.4f, y - rad * 3.4f, rad * 6.8f, rad * 6.8f);
                using (SolidBrush core = new SolidBrush(Color.FromArgb(Math.Min(215, alpha + 40), Ui.YellowBright)))
                    g.FillEllipse(core, x - rad, y - rad, rad * 2f, rad * 2f);
            }
        }

        private struct Particle
        {
            public double X, Y, VX, VY, R, A;
        }
    }

    internal class GlowCard : Panel
    {
        private Color _top;
        private Color _bottom;
        private Color _accent;
        private int _radius;
        public bool TechCorners;

        public GlowCard(Color top, Color bottom, Color accent, int radius)
        {
            _top = top;
            _bottom = bottom;
            _accent = accent;
            _radius = radius;
            TechCorners = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        public Color Accent
        {
            get { return _accent; }
            set { _accent = value; Invalidate(); }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Width > 0 && Height > 0) Ui.Round(this, _radius);
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF body = new RectangleF(0.5f, 0.5f, Math.Max(1, Width - 1f), Math.Max(1, Height - 1f));
            using (GraphicsPath path = Ui.Round(body, _radius))
            {
                using (LinearGradientBrush brush = new LinearGradientBrush(body, _top, _bottom, LinearGradientMode.Vertical))
                    g.FillPath(brush, path);
            }
            Ui.RadialGlow(g, new RectangleF(Width - 210f, -90f, 330f, 210f), _accent, 10);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF body = new RectangleF(0.5f, 0.5f, Math.Max(1, Width - 1f), Math.Max(1, Height - 1f));
            using (GraphicsPath path = Ui.Round(body, _radius))
            using (Pen pen = new Pen(Color.FromArgb(95, _accent), 1f))
                g.DrawPath(pen, path);

            using (Pen highlight = new Pen(Color.FromArgb(16, 255, 255, 255), 1f))
                g.DrawLine(highlight, _radius, 1, Width - _radius, 1);

            if (TechCorners)
            {
                using (Pen corner = new Pen(Color.FromArgb(100, _accent), 1.4f))
                {
                    g.DrawLine(corner, Width - 34, 10, Width - 12, 10);
                    g.DrawLine(corner, Width - 12, 10, Width - 12, 30);
                }
            }
        }
    }

    internal class StatCard : Control
    {
        private string _caption = "";
        private string _value = "";
        private int _kind;
        private Color _accent = Ui.Yellow;

        public StatCard(string caption, string value, int kind, Color accent)
        {
            _caption = caption;
            _value = value;
            _kind = kind;
            _accent = accent;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Card;
            Height = 108;
        }

        public string Caption
        {
            get { return _caption; }
            set { _caption = value; Invalidate(); }
        }

        public string Value
        {
            get { return _value; }
            set { if (_value != value) { _value = value; Invalidate(); } }
        }

        public int Kind
        {
            get { return _kind; }
            set { _kind = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF body = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (GraphicsPath path = Ui.Round(body, 14))
            using (LinearGradientBrush brush = new LinearGradientBrush(body, Color.FromArgb(17, 17, 19), Color.FromArgb(8, 8, 9), LinearGradientMode.Vertical))
                g.FillPath(brush, path);

            IconPainter.Draw(g, _kind, new RectangleF(Width - 52, 18, 30, 30), Color.FromArgb(38, _accent), 1.6f);

            using (Font cap = Ui.Font(7.4f, true))
                TextRenderer.DrawText(g, Spaced(_caption), cap,
                    new Rectangle(18, 16, Width - 76, 16), Ui.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            using (Font val = Ui.Display(22f, true))
                TextRenderer.DrawText(g, _value, val,
                    new Rectangle(16, 39, Width - 32, 38), _accent,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

            using (SolidBrush line = new SolidBrush(Color.FromArgb(150, _accent)))
                g.FillRectangle(line, 18, Height - 17, 30, 3);
            using (SolidBrush dot = new SolidBrush(Color.FromArgb(90, _accent)))
                g.FillEllipse(dot, 54, Height - 18, 5, 5);

            using (Pen border = new Pen(Color.FromArgb(54, _accent), 1f))
            using (GraphicsPath path = Ui.Round(body, 14))
                g.DrawPath(border, path);
        }

        private static string Spaced(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            return string.Join(" ", text.ToCharArray());
        }
    }

    internal class StarButton : Control
    {
        public Color Accent = Ui.Yellow;
        public bool Filled;
        public float TextSize = 9f;
        private bool _hover;
        private bool _press;

        public StarButton(string text)
        {
            Text = text;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Field;
            ForeColor = Ui.YellowBright;
            Font = Ui.Font(TextSize, true);
            Cursor = Cursors.Hand;
            Size = new Size(140, 44);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _press = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { _press = true; Invalidate(); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_press) { _press = false; Invalidate(); }
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF body = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            if (_press) body.Offset(0, 1);

            Color top;
            Color bottom;
            Color border;
            Color text;

            if (Filled)
            {
                top = _hover ? Color.FromArgb(255, 240, 90) : Ui.Yellow;
                bottom = _hover ? Ui.Yellow : Color.FromArgb(226, 178, 0);
                border = Color.FromArgb(255, 246, 170);
                text = Color.FromArgb(12, 11, 7);
                Ui.RadialGlow(g, new RectangleF(-30, -30, Width + 60, Height + 60), Ui.Yellow, _hover ? 46 : 24);
            }
            else
            {
                top = _hover ? Color.FromArgb(29, 27, 17) : Color.FromArgb(15, 15, 14);
                bottom = _hover ? Color.FromArgb(19, 18, 12) : Color.FromArgb(9, 9, 9);
                border = Color.FromArgb(_hover ? 150 : 62, Accent);
                text = _hover ? Color.FromArgb(255, 247, 196) : Ui.YellowBright;
            }

            using (GraphicsPath path = Ui.Round(body, 10))
            {
                using (LinearGradientBrush brush = new LinearGradientBrush(body, top, bottom, LinearGradientMode.Vertical))
                    g.FillPath(brush, path);
                using (Pen pen = new Pen(border, 1.2f))
                    g.DrawPath(pen, path);
            }

            using (Font f = Ui.Font(TextSize, true))
                TextRenderer.DrawText(g, Text, f, new Rectangle(4, 0, Width - 8, Height), text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
    }

    internal class KeyTile : Control
    {
        private string _eyebrow = "";
        private string _keyText = "";
        private string _hint = "";
        private bool _hover;

        public Color Accent = Ui.Yellow;

        public KeyTile(string eyebrow, string keyText, string hint)
        {
            _eyebrow = eyebrow;
            _keyText = keyText;
            _hint = hint;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            BackColor = Ui.Card;
            Size = new Size(340, 150);
        }

        public string Eyebrow
        {
            get { return _eyebrow; }
            set { _eyebrow = value; Invalidate(); }
        }

        public string KeyText
        {
            get { return _keyText; }
            set { if (_keyText != value) { _keyText = value; Invalidate(); } }
        }

        public string Hint
        {
            get { return _hint; }
            set { if (_hint != value) { _hint = value; Invalidate(); } }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF body = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (GraphicsPath path = Ui.Round(body, 13))
            using (LinearGradientBrush brush = new LinearGradientBrush(body,
                _hover ? Color.FromArgb(25, 23, 13) : Color.FromArgb(17, 17, 18),
                Color.FromArgb(7, 7, 8), LinearGradientMode.Vertical))
                g.FillPath(brush, path);

            if (_hover)
                Ui.RadialGlow(g, new RectangleF(-70, Height - 130, Width * .9f, 190), Ui.Yellow, 26);

            using (Pen pen = new Pen(Color.FromArgb(_hover ? 190 : 70, Accent), _hover ? 1.5f : 1f))
            using (GraphicsPath path = Ui.Round(body, 13))
                g.DrawPath(pen, path);

            using (SolidBrush bar = new SolidBrush(Color.FromArgb(_hover ? 255 : 150, Accent)))
                g.FillRectangle(bar, 18, 20, 3, 16);

            using (Font eyebrow = Ui.Font(7.4f, true))
                TextRenderer.DrawText(g, Spaced(_eyebrow), eyebrow,
                    new Rectangle(30, 18, Width - 48, 18), Ui.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            using (Font keyFont = Ui.Display(Math.Min(30f, Math.Max(18f, Height * .24f)), true))
            {
                Rectangle keyRect = new Rectangle(18, 36, Width - 36, Height - 74);
                TextRenderer.DrawText(g, _keyText, keyFont, keyRect, Accent,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            }

            using (Font hint = Ui.Font(7.6f, false))
                TextRenderer.DrawText(g, _hint, hint,
                    new Rectangle(19, Height - 33, Width - 38, 18), _hover ? Ui.YellowBright : Ui.Dim,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);

            using (Pen corner = new Pen(Color.FromArgb(_hover ? 120 : 55, Accent), 1.2f))
            {
                g.DrawLine(corner, Width - 31, Height - 12, Width - 13, Height - 12);
                g.DrawLine(corner, Width - 13, Height - 12, Width - 13, Height - 28);
            }
        }

        private static string Spaced(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            return string.Join(" ", text.ToCharArray());
        }
    }

    internal class FlowStrip : Control
    {
        private string[] _keys = new string[0];
        private string[] _labels = new string[0];
        private string _footer = "";
        private bool _online = true;
        private float _phase;
        private string _caption = "";

        public FlowStrip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Card;
            Size = new Size(348, 216);
        }

        public string Caption
        {
            get { return _caption; }
            set { _caption = value; Invalidate(); }
        }

        public void SetFlow(string[] keys, string[] labels, string footer, bool online)
        {
            _keys = keys == null ? new string[0] : keys;
            _labels = labels == null ? new string[0] : labels;
            _footer = footer == null ? "" : footer;
            _online = online;
            Invalidate();
        }

        public void Tick()
        {
            _phase += .1f;
            if (_phase > 1000f) _phase = 0f;
            if (Visible) Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int pad = 16;
            using (LinearGradientBrush outer = new LinearGradientBrush(ClientRectangle,
                Color.FromArgb(20, 19, 14), Color.FromArgb(7, 7, 8), LinearGradientMode.Vertical))
                g.FillRectangle(outer, ClientRectangle);

            RectangleF body = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (GraphicsPath path = Ui.Round(body, 13))
            using (LinearGradientBrush brush = new LinearGradientBrush(body,
                Color.FromArgb(19, 18, 13), Color.FromArgb(7, 7, 8), LinearGradientMode.Vertical))
                g.FillPath(brush, path);
            using (GraphicsPath path = Ui.Round(body, 13))
            using (Pen pen = new Pen(Color.FromArgb(62, Ui.Yellow), 1f))
                g.DrawPath(pen, path);

            float top = 50f;
            using (Font capFont = Ui.Font(6.9f, true))
                TextRenderer.DrawText(g, _caption, capFont, new Rectangle(pad + 2, 14, Width - pad * 2 - 4, 16), Ui.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            int count = Math.Min(_keys.Length, _labels.Length);
            if (count <= 0) return;

            float capH = 56f;
            float gap = count == 3 ? 24f : 40f;
            float capW = (Width - pad * 2f - gap * (count - 1)) / count;

            for (int i = 0; i < count; i++)
            {
                RectangleF cap = new RectangleF(pad + i * (capW + gap), top, capW, capH);
                using (GraphicsPath path = Ui.Round(cap, 11))
                using (LinearGradientBrush brush = new LinearGradientBrush(cap,
                    _online ? Color.FromArgb(28, 25, 14) : Color.FromArgb(19, 19, 21),
                    Color.FromArgb(8, 8, 9), LinearGradientMode.Vertical))
                    g.FillPath(brush, path);
                using (GraphicsPath path = Ui.Round(cap, 11))
                using (Pen pen = new Pen(Color.FromArgb(_online ? 160 : 60, Ui.Yellow), 1.2f))
                    g.DrawPath(pen, path);
                using (SolidBrush bar = new SolidBrush(Color.FromArgb(_online ? 230 : 80, Ui.Yellow)))
                    g.FillRectangle(bar, cap.X + 12, cap.Y + 2, cap.Width - 24, 2);

                float keySize = Math.Min(16.5f, capH * .30f);
                if (_keys[i].Length > 6) keySize *= .70f;
                else if (_keys[i].Length > 4) keySize *= .84f;

                using (Font keyFont = Ui.Display(keySize, true))
                    TextRenderer.DrawText(g, _keys[i], keyFont,
                        new Rectangle((int)cap.X, (int)cap.Y + 4, (int)cap.Width, (int)cap.Height - 5), Ui.YellowBright,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                        TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

                using (Font labelFont = Ui.Font(6.5f, true))
                    TextRenderer.DrawText(g, _labels[i], labelFont,
                        new Rectangle((int)cap.X, (int)cap.Bottom + 8, (int)cap.Width, 14), Ui.Muted,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                        TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

                if (i < count - 1)
                {
                    float ax = cap.Right + gap * .16f;
                    float ay = top + capH / 2f;
                    float len = gap * .56f;
                    using (Pen arrow = new Pen(Color.FromArgb(_online ? 150 : 55, Ui.Yellow), 1.4f))
                    {
                        arrow.StartCap = LineCap.Round;
                        arrow.EndCap = LineCap.Round;
                        g.DrawLine(arrow, ax, ay, ax + len, ay);
                        g.DrawLine(arrow, ax + len - 5f, ay - 4.5f, ax + len, ay);
                        g.DrawLine(arrow, ax + len - 5f, ay + 4.5f, ax + len, ay);
                    }
                }
            }

            float footerY = top + capH + 62f;
            using (Pen hair = new Pen(Color.FromArgb(34, Ui.Yellow), 1f))
                g.DrawLine(hair, pad, footerY - 14, Width - pad, footerY - 14);

            float pulse = (float)((Math.Sin(_phase) + 1.0) * .5);
            using (SolidBrush halo = new SolidBrush(Color.FromArgb((int)(20 + 32 * pulse), Ui.Yellow)))
                g.FillEllipse(halo, pad + 2, footerY + 1, 15, 15);
            using (SolidBrush dot = new SolidBrush(_online ? Ui.Yellow : Ui.Dim))
                g.FillEllipse(dot, pad + 7, footerY + 6, 5, 5);

            using (Font foot = Ui.Font(7.4f, true))
                TextRenderer.DrawText(g, _footer, foot,
                    new Rectangle(pad + 21, (int)footerY, Width - pad * 2 - 23, 18), _online ? Ui.YellowBright : Ui.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }

    internal class ModernToggle : Control
    {
        private bool _value;
        private bool _hover;
        private float _anim;
        private readonly Timer _timer;

        public event EventHandler ValueChanged;

        public ModernToggle(bool value)
        {
            _value = value;
            _anim = value ? 1f : 0f;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Size = new Size(86, 40);
            BackColor = Ui.Field;
            _timer = new Timer();
            _timer.Interval = 15;
            _timer.Tick += delegate
            {
                float target = _value ? 1f : 0f;
                _anim += (target - _anim) * .24f;
                if (Math.Abs(target - _anim) < .004f) { _anim = target; _timer.Stop(); }
                Invalidate();
            };
        }

        public bool Value
        {
            get { return _value; }
            set
            {
                if (_value == value) return;
                _value = value;
                if (!_timer.Enabled) _timer.Start();
                Invalidate();
                EventHandler handler = ValueChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e) { Value = !Value; base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle track = new Rectangle(1, 2, Width - 2, Height - 4);

            Ui.RadialGlow(g, new RectangleF(-16, -18, Width + 32, Height + 36), Ui.Yellow, _value ? 46 : 12);

            using (GraphicsPath path = Ui.Round(track, track.Height / 2f))
            {
                using (LinearGradientBrush brush = new LinearGradientBrush(track,
                    _value ? Color.FromArgb(70, 58, 0) : Color.FromArgb(18, 17, 13),
                    _value ? Color.FromArgb(112, 92, 0) : Color.FromArgb(10, 10, 9),
                    LinearGradientMode.Vertical))
                    g.FillPath(brush, path);
                using (Pen pen = new Pen(_value ? Ui.Yellow : Color.FromArgb(_hover ? 120 : 70, Ui.Muted), 1.2f))
                    g.DrawPath(pen, path);
                if (_value)
                {
                    using (Pen glow = new Pen(Color.FromArgb(70, Ui.Yellow), 3f))
                        g.DrawPath(glow, path);
                }
            }

            int knob = track.Height - 8;
            float kx = track.X + 4 + (track.Width - knob - 8) * _anim;
            float ky = track.Y + 4;
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
                g.FillEllipse(shadow, kx + 1.5f, ky + 2.5f, knob, knob);
            using (SolidBrush knobBrush = new SolidBrush(_value ? Ui.YellowBright : Color.FromArgb(164, 158, 138)))
                g.FillEllipse(knobBrush, kx, ky, knob, knob);
            using (SolidBrush shine = new SolidBrush(Color.FromArgb(95, 255, 255, 255)))
                g.FillEllipse(shine, kx + knob * .24f, ky + knob * .16f, knob * .40f, knob * .26f);

            using (Font f = Ui.Font(7.2f, true))
            {
                string text = _value ? "ON" : "OFF";
                Color color = _value ? Color.FromArgb(20, 18, 8) : Ui.Muted;
                Rectangle textRect = _value
                    ? new Rectangle(10, 0, 30, Height)
                    : new Rectangle(Width - 40, 0, 30, Height);
                TextRenderer.DrawText(g, text, f, textRect, color,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }
    }

    internal class NeonSlider : Control
    {
        private int _min = 1;
        private int _max = 100;
        private int _value = 1;
        private bool _hover;
        private bool _drag;

        public event EventHandler ValueChanged;

        public NeonSlider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Height = 32;
            BackColor = Ui.Card;
        }

        public int Minimum { get { return _min; } set { _min = value; Invalidate(); } }
        public int Maximum { get { return _max; } set { _max = value; Invalidate(); } }

        public int Value
        {
            get { return _value; }
            set
            {
                int v = Math.Max(_min, Math.Min(_max, value));
                if (v == _value) return;
                _value = v;
                Invalidate();
                EventHandler handler = ValueChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        private float Fraction
        {
            get { return _max <= _min ? 0f : (float)(_value - _min) / (float)(_max - _min); }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _drag = true;
                Capture = true;
                SetFromX(e.X);
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_drag) SetFromX(e.X);
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { _drag = false; Capture = false; Invalidate(); }
            base.OnMouseUp(e);
        }

        private void SetFromX(int x)
        {
            int pad = 11;
            float width = Math.Max(1, Width - pad * 2);
            float f = (x - pad) / width;
            f = Math.Max(0f, Math.Min(1f, f));
            Value = _min + (int)Math.Round(f * (_max - _min));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int pad = 11;
            int cy = Height / 2;
            RectangleF rail = new RectangleF(pad, cy - 3f, Width - pad * 2, 6f);
            using (GraphicsPath path = Ui.Round(rail, 3f))
            using (SolidBrush back = new SolidBrush(Color.FromArgb(27, 25, 17)))
                g.FillPath(back, path);

            float tx = pad + Fraction * (Width - pad * 2);
            if (tx > pad)
            {
                RectangleF fill = new RectangleF(pad, cy - 3f, tx - pad, 6f);
                using (GraphicsPath path = Ui.Round(fill, 3f))
                using (LinearGradientBrush brush = new LinearGradientBrush(
                    new RectangleF(pad, cy - 3f, Math.Max(2, tx - pad), 6f),
                    Ui.YellowDeep, Ui.Yellow, LinearGradientMode.Horizontal))
                    g.FillPath(brush, path);
            }

            // tick marks
            using (SolidBrush tick = new SolidBrush(Color.FromArgb(70, Ui.Muted)))
            {
                for (int i = 0; i <= 10; i++)
                {
                    float x = pad + (Width - pad * 2) * i / 10f;
                    g.FillRectangle(tick, x - .5f, cy + 8f, 1f, 3f);
                }
            }

            float r = _hover || _drag ? 9f : 7.5f;
            using (SolidBrush halo = new SolidBrush(Color.FromArgb(_drag ? 100 : 60, Ui.Yellow)))
                g.FillEllipse(halo, tx - r * 2.2f, cy - r * 2.2f, r * 4.4f, r * 4.4f);
            using (SolidBrush thumb = new SolidBrush(Ui.YellowBright))
                g.FillEllipse(thumb, tx - r, cy - r, r * 2f, r * 2f);
            using (SolidBrush center = new SolidBrush(Ui.Yellow))
                g.FillEllipse(center, tx - r * .48f, cy - r * .48f, r * .96f, r * .96f);
        }
    }

    internal class Stepper : Control
    {
        private int _value;
        private int _min;
        private int _max = 60000;
        private int _step = 1;
        private string _suffix = "";
        private bool _hoverLeft;
        private bool _hoverRight;

        public event EventHandler ValueChanged;

        public Stepper()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 38;
            BackColor = Ui.Field;
        }

        public int Minimum { get { return _min; } set { _min = value; } }
        public int Maximum { get { return _max; } set { _max = value; } }
        public int Step { get { return _step; } set { _step = Math.Max(1, value); } }

        public string Suffix
        {
            get { return _suffix; }
            set { _suffix = value; Invalidate(); }
        }

        public int Value
        {
            get { return _value; }
            set
            {
                int v = Math.Max(_min, Math.Min(_max, value));
                if (v == _value) return;
                _value = v;
                Invalidate();
                EventHandler handler = ValueChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool l = e.X < 38;
            bool r = e.X > Width - 38;
            if (l != _hoverLeft || r != _hoverRight) { _hoverLeft = l; _hoverRight = r; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverLeft = false;
            _hoverRight = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (e.X < 38) Value = _value - _step;
                else if (e.X > Width - 38) Value = _value + _step;
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            Value = _value + (e.Delta > 0 ? _step : -_step);
            base.OnMouseWheel(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF body = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (GraphicsPath path = Ui.Round(body, 9))
            using (LinearGradientBrush brush = new LinearGradientBrush(body, Color.FromArgb(16, 16, 15), Color.FromArgb(8, 8, 9), LinearGradientMode.Vertical))
                g.FillPath(brush, path);
            using (Pen pen = new Pen(Color.FromArgb(70, Ui.Border), 1f))
            using (GraphicsPath path = Ui.Round(body, 9))
                g.DrawPath(pen, path);

            if (_hoverLeft) g.FillRectangle(new SolidBrush(Color.FromArgb(18, Ui.Yellow)), 1, 1, 38, Height - 2);
            if (_hoverRight) g.FillRectangle(new SolidBrush(Color.FromArgb(18, Ui.Yellow)), Width - 39, 1, 38, Height - 2);

            IconPainter.DrawChevron(g, new RectangleF(10, 6, 18, 26), _hoverLeft ? Ui.YellowBright : Ui.Muted, 1.6f, false);
            IconPainter.DrawChevron(g, new RectangleF(Width - 28, 6, 18, 26), _hoverRight ? Ui.YellowBright : Ui.Muted, 1.6f, true);

            using (Pen sep = new Pen(Color.FromArgb(36, Ui.Yellow), 1f))
            {
                g.DrawLine(sep, 38, 8, 38, Height - 8);
                g.DrawLine(sep, Width - 38, 8, Width - 38, Height - 8);
            }

            using (Font f = Ui.Font(9.2f, true))
                TextRenderer.DrawText(g, _value + _suffix, f,
                    new Rectangle(42, 0, Width - 84, Height), Ui.Text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    internal class StarCombo : ComboBox
    {
        public StarCombo(string[] items, int selected)
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            ItemHeight = 28;
            DropDownHeight = 240;
            FlatStyle = FlatStyle.Flat;
            BackColor = Ui.Field;
            ForeColor = Ui.Text;
            Font = Ui.Font(9f, false);
            DropDownStyle = ComboBoxStyle.DropDownList;
            Cursor = Cursors.Hand;
            Items.AddRange(items);
            SelectedIndex = selected;
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            using (SolidBrush back = new SolidBrush(selected ? Color.FromArgb(42, 38, 12) : Ui.Field))
                e.Graphics.FillRectangle(back, e.Bounds);
            if (selected)
            {
                using (SolidBrush bar = new SolidBrush(Ui.Yellow))
                    e.Graphics.FillRectangle(bar, e.Bounds.X, e.Bounds.Y + 6, 3, e.Bounds.Height - 12);
            }
            TextRenderer.DrawText(e.Graphics, Items[e.Index].ToString(), Font,
                new Rectangle(e.Bounds.X + 12, e.Bounds.Y, e.Bounds.Width - 16, e.Bounds.Height),
                selected ? Ui.YellowBright : Ui.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
    }

    internal class NavItem : Control
    {
        private bool _active;
        private bool _hover;

        public string SectionKey;
        public int GlyphKind;
        public string IndexLabel;

        public NavItem(string text, string sectionKey, int glyphKind, string indexLabel)
        {
            Text = text;
            SectionKey = sectionKey;
            GlyphKind = glyphKind;
            IndexLabel = indexLabel;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            BackColor = Ui.Sidebar;
            Height = 46;
        }

        public bool Active
        {
            get { return _active; }
            set { if (_active != value) { _active = value; Invalidate(); } }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF body = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);

            if (_active)
            {
                using (GraphicsPath path = Ui.Round(body, 10))
                {
                    using (LinearGradientBrush brush = new LinearGradientBrush(body,
                        Color.FromArgb(38, 34, 15), Color.FromArgb(15, 14, 9), LinearGradientMode.Horizontal))
                        g.FillPath(brush, path);
                    using (Pen pen = new Pen(Color.FromArgb(56, Ui.Yellow), 1f))
                        g.DrawPath(pen, path);
                }
                using (SolidBrush bar = new SolidBrush(Ui.Yellow))
                    g.FillRectangle(bar, 1, Height / 2 - 10, 3, 20);
            }
            else if (_hover)
            {
                using (GraphicsPath path = Ui.Round(body, 10))
                using (SolidBrush brush = new SolidBrush(Color.FromArgb(17, 16, 12)))
                    g.FillPath(brush, path);
            }

            Color icon = _active ? Ui.Yellow : (_hover ? Ui.YellowBright : Ui.Muted);
            IconPainter.Draw(g, GlyphKind, new RectangleF(20, (Height - 18) / 2f, 18, 18), icon, 1.5f);

            using (Font f = Ui.Font(9.2f, true))
                TextRenderer.DrawText(g, Text, f, new Rectangle(50, 0, Width - 86, Height),
                    _active ? Ui.Text : (_hover ? Ui.YellowBright : Color.FromArgb(175, 169, 148)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

            using (Font n = Ui.Display(7f, true))
                TextRenderer.DrawText(g, IndexLabel, n, new Rectangle(Width - 34, 0, 20, Height),
                    _active ? Color.FromArgb(200, Ui.Yellow) : Ui.Dim,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    internal class StatusPill : Control
    {
        private float _phase;
        private bool _online = true;

        public string Caption = "MACROS ACTIVE";
        public string Role = "ADMIN";

        public StatusPill()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Bg;
            Size = new Size(240, 44);
        }

        public bool Online
        {
            get { return _online; }
            set { if (_online != value) { _online = value; Invalidate(); } }
        }

        public void Tick()
        {
            _phase += .11f;
            if (_phase > 1000f) _phase = 0f;
            if (Visible) Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF body = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (GraphicsPath path = Ui.Round(body, body.Height / 2f))
            {
                using (LinearGradientBrush brush = new LinearGradientBrush(body,
                    Color.FromArgb(22, 21, 14), Color.FromArgb(9, 9, 9), LinearGradientMode.Vertical))
                    g.FillPath(brush, path);
                using (Pen pen = new Pen(Color.FromArgb(_online ? 95 : 45, Ui.Yellow), 1f))
                    g.DrawPath(pen, path);
            }

            float pulse = (float)((Math.Sin(_phase) + 1.0) * .5);
            int halo = (int)(20 + 34 * pulse);
            using (SolidBrush outer = new SolidBrush(Color.FromArgb(halo, Ui.Yellow)))
                g.FillEllipse(outer, 13, Height / 2f - 9, 18, 18);
            using (SolidBrush dot = new SolidBrush(_online ? Ui.Yellow : Ui.Dim))
                g.FillEllipse(dot, 19, Height / 2f - 3, 6, 6);

            using (Font cap = Ui.Font(8.2f, true))
                TextRenderer.DrawText(g, Caption, cap, new Rectangle(38, 0, Width - 102, Height),
                    _online ? Ui.YellowBright : Ui.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

            RectangleF role = new RectangleF(Width - 62, Height / 2f - 10, 48, 20);
            using (GraphicsPath path = Ui.Round(role, 6))
            using (SolidBrush brush = new SolidBrush(Color.FromArgb(24, Ui.Yellow)))
                g.FillPath(brush, path);
            using (Font roleFont = Ui.Font(6.6f, true))
                TextRenderer.DrawText(g, Role, roleFont,
                    new Rectangle((int)role.X, (int)role.Y, (int)role.Width, (int)role.Height), Ui.Yellow,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    internal class LanguageSeg : Control
    {
        private int _selected;
        private int _hover = -1;

        public event EventHandler SelectionChanged;

        public LanguageSeg()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Bg;
            Size = new Size(104, 36);
            Cursor = Cursors.Hand;
        }

        public int Selected
        {
            get { return _selected; }
            set { _selected = value == 1 ? 1 : 0; Invalidate(); }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = e.X < Width / 2 ? 0 : 1;
            if (h != _hover) { _hover = h; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                int s = e.X < Width / 2 ? 0 : 1;
                if (s != _selected)
                {
                    _selected = s;
                    Invalidate();
                    EventHandler handler = SelectionChanged;
                    if (handler != null) handler(this, EventArgs.Empty);
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF body = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (GraphicsPath path = Ui.Round(body, body.Height / 2f))
            using (SolidBrush back = new SolidBrush(Color.FromArgb(14, 14, 12)))
                g.FillPath(back, path);
            using (Pen pen = new Pen(Color.FromArgb(65, Ui.Yellow), 1f))
            using (GraphicsPath path = Ui.Round(body, body.Height / 2f))
                g.DrawPath(pen, path);

            string[] labels = { "ES", "EN" };
            for (int i = 0; i < 2; i++)
            {
                RectangleF seg = new RectangleF(3 + i * (Width / 2f - 3), 3, Width / 2f - 5, Height - 6);
                if (_selected == i)
                {
                    using (GraphicsPath path = Ui.Round(seg, seg.Height / 2f))
                    using (LinearGradientBrush brush = new LinearGradientBrush(seg, Ui.Yellow, Color.FromArgb(226, 178, 0), 90f))
                        g.FillPath(brush, path);
                }
                else if (_hover == i)
                {
                    using (GraphicsPath path = Ui.Round(seg, seg.Height / 2f))
                    using (SolidBrush brush = new SolidBrush(Color.FromArgb(26, Ui.Yellow)))
                        g.FillPath(brush, path);
                }
                using (Font f = Ui.Font(7.8f, true))
                    TextRenderer.DrawText(g, labels[i], f,
                        new Rectangle((int)seg.X, (int)seg.Y, (int)seg.Width, (int)seg.Height),
                        _selected == i ? Color.FromArgb(12, 11, 7) : Ui.Muted,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }
}
