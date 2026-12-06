using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace XyronEPulseNative
{
    internal static class Ui
    {
        public static readonly Color Yellow = Color.FromArgb(255, 214, 0);
        public static readonly Color YellowBright = Color.FromArgb(255, 237, 128);
        public static readonly Color YellowDeep = Color.FromArgb(204, 160, 0);
        public static readonly Color Black = Color.FromArgb(0, 0, 0);
        public static readonly Color Bg = Color.FromArgb(5, 5, 6);
        public static readonly Color Sidebar = Color.FromArgb(8, 8, 9);
        public static readonly Color Card = Color.FromArgb(13, 13, 15);
        public static readonly Color CardAlt = Color.FromArgb(17, 16, 13);
        public static readonly Color Field = Color.FromArgb(9, 9, 10);
        public static readonly Color Border = Color.FromArgb(42, 38, 25);
        public static readonly Color BorderBright = Color.FromArgb(255, 214, 0);
        public static readonly Color Text = Color.FromArgb(247, 243, 228);
        public static readonly Color Muted = Color.FromArgb(150, 144, 122);
        public static readonly Color Dim = Color.FromArgb(96, 92, 79);

        private static string _displayFamily = "Segoe UI";

        static Ui()
        {
            try
            {
                using (InstalledFontCollection fonts = new InstalledFontCollection())
                {
                    for (int i = 0; i < fonts.Families.Length; i++)
                    {
                        if (string.Equals(fonts.Families[i].Name, "Bahnschrift", StringComparison.OrdinalIgnoreCase))
                        {
                            _displayFamily = "Bahnschrift";
                            break;
                        }
                    }
                }
            }
            catch
            {
            }
        }

        public static Font Font(float size, bool bold)
        {
            return new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);
        }

        public static Font Font(float size)
        {
            return Font(size, false);
        }

        public static Font Display(float size, bool bold)
        {
            return new Font(_displayFamily, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);
        }

        public static Font Display(float size)
        {
            return Display(size, true);
        }

        public static Font Mono(float size)
        {
            return new Font("Consolas", size, FontStyle.Regular, GraphicsUnit.Point);
        }

        public static GraphicsPath Round(RectangleF rect, float radius)
        {
            float d = Math.Max(1f, Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height)));
            GraphicsPath path = new GraphicsPath();
            path.AddArc(rect.X, rect.Y, d, d, 180f, 90f);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270f, 90f);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        public static GraphicsPath RoundedRect(Rectangle rect, int radius)
        {
            return Round(new RectangleF(rect.X, rect.Y, rect.Width, rect.Height), radius);
        }

        public static void Round(Control control, int radius)
        {
            Form form = control as Form;
            if (form != null && form.WindowState == FormWindowState.Minimized) return;
            if (control.Width <= 0 || control.Height <= 0) return;
            using (GraphicsPath path = Round(new RectangleF(0, 0, control.Width, control.Height), radius))
            {
                control.Region = new Region(path);
            }
        }

        public static Color Alpha(Color color, int alpha)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), color.R, color.G, color.B);
        }

        public static void FillRound(Graphics g, RectangleF rect, float radius, Color top, Color bottom)
        {
            using (GraphicsPath path = Round(rect, radius))
            using (LinearGradientBrush brush = new LinearGradientBrush(rect, top, bottom, LinearGradientMode.Vertical))
            {
                g.FillPath(brush, path);
            }
        }

        public static void StrokeRound(Graphics g, RectangleF rect, float radius, Color color, float width)
        {
            using (GraphicsPath path = Round(rect, radius))
            using (Pen pen = new Pen(color, width))
            {
                g.DrawPath(pen, path);
            }
        }

        public static void RadialGlow(Graphics g, RectangleF rect, Color color, int centerAlpha)
        {
            if (rect.Width <= 0 || rect.Height <= 0) return;
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(rect);
                using (PathGradientBrush brush = new PathGradientBrush(path))
                {
                    brush.CenterColor = Color.FromArgb(centerAlpha, color.R, color.G, color.B);
                    brush.SurroundColors = new Color[] { Color.FromArgb(0, color.R, color.G, color.B) };
                    g.FillPath(brush, path);
                }
            }
        }

        public static System.Windows.Forms.Label MakeLabel(string text, int x, int y, int w, int h,
            float size, Color color, bool bold)
        {
            System.Windows.Forms.Label l = new System.Windows.Forms.Label();
            l.Text = text;
            l.Location = new Point(x, y);
            l.Size = new Size(w, h);
            l.Font = Font(size, bold);
            l.ForeColor = color;
            l.BackColor = Color.Transparent;
            l.AutoEllipsis = false;
            l.UseMnemonic = false;
            l.UseCompatibleTextRendering = false;
            return l;
        }

        public static System.Windows.Forms.Label MakeLabel(string text, int x, int y, int w, int h,
            float size, Color color)
        {
            return MakeLabel(text, x, y, w, h, size, color, false);
        }

        public static void PaintCard(Graphics g, Rectangle rect, Color top, Color bottom, Color border, int radius)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF body = new RectangleF(0.5f, 0.5f, rect.Width - 1f, rect.Height - 1f);
            using (GraphicsPath path = Round(body, radius))
            {
                using (LinearGradientBrush brush = new LinearGradientBrush(body, top, bottom, LinearGradientMode.Vertical))
                    g.FillPath(brush, path);
                using (Pen pen = new Pen(border, 1f))
                    g.DrawPath(pen, path);
            }
        }
    }
}
