using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace XyronAI
{
    internal static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(15, 17, 23);
        public static readonly Color Sidebar = Color.FromArgb(20, 22, 31);
        public static readonly Color Panel = Color.FromArgb(24, 27, 37);
        public static readonly Color Panel2 = Color.FromArgb(30, 34, 48);
        public static readonly Color Border = Color.FromArgb(38, 43, 58);
        public static readonly Color BorderSoft = Color.FromArgb(30, 34, 46);
        public static readonly Color Text = Color.FromArgb(230, 233, 242);
        public static readonly Color TextSoft = Color.FromArgb(205, 210, 224);
        public static readonly Color Muted = Color.FromArgb(138, 144, 166);
        public static readonly Color Dim = Color.FromArgb(100, 106, 128);
        public static readonly Color Accent = Color.FromArgb(124, 92, 255);
        public static readonly Color AccentHover = Color.FromArgb(142, 114, 255);
        public static readonly Color AccentDown = Color.FromArgb(101, 72, 222);
        public static readonly Color AccentDim = Color.FromArgb(58, 47, 107);
        public static readonly Color Green = Color.FromArgb(52, 211, 153);
        public static readonly Color Red = Color.FromArgb(248, 113, 113);
        public static readonly Color Amber = Color.FromArgb(251, 191, 36);
        public static readonly Color Cyan = Color.FromArgb(64, 200, 255);
        public static readonly Color CodeBg = Color.FromArgb(16, 19, 27);
        public static readonly Color CodeText = Color.FromArgb(201, 209, 227);

        public static readonly Font Body = new Font("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font BodyLarge = new Font("Segoe UI", 10.5f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font BodyBold = new Font("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font Italic = new Font("Segoe UI", 10f, FontStyle.Italic, GraphicsUnit.Point);
        public static readonly Font Small = new Font("Segoe UI", 8.25f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font SmallBold = new Font("Segoe UI", 8.25f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font Label = new Font("Segoe UI", 8.5f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font Title = new Font("Segoe UI Semibold", 12f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font Logo = new Font("Segoe UI Semibold", 15f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font H1 = new Font("Segoe UI Semibold", 14.5f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font H2 = new Font("Segoe UI Semibold", 12.75f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font H3 = new Font("Segoe UI Semibold", 11.25f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font Mono = new Font("Consolas", 9.5f, FontStyle.Regular, GraphicsUnit.Point);

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 1)
            {
                p.AddRectangle(r);
                return p;
            }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d - 1, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d - 1, r.Bottom - d - 1, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d - 1, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static Color Mix(Color a, Color b, double t)
        {
            if (t < 0) t = 0;
            if (t > 1) t = 1;
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }
    }
}
