using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace XyronEPulseNative
{
    internal static class Ui
    {
        public static readonly Color Bg = Color.FromArgb(5, 10, 12);
        public static readonly Color Sidebar = Color.FromArgb(7, 15, 18);
        public static readonly Color Card = Color.FromArgb(10, 20, 24);
        public static readonly Color CardAlt = Color.FromArgb(13, 27, 31);
        public static readonly Color Field = Color.FromArgb(6, 14, 17);
        public static readonly Color Border = Color.FromArgb(29, 48, 52);
        public static readonly Color BorderBright = Color.FromArgb(42, 78, 82);
        public static readonly Color Text = Color.FromArgb(232, 246, 247);
        public static readonly Color Muted = Color.FromArgb(127, 154, 163);
        public static readonly Color Green = Color.FromArgb(140, 227, 75);
        public static readonly Color GreenDark = Color.FromArgb(64, 122, 35);
        public static readonly Color Cyan = Color.FromArgb(109, 231, 255);
        public static readonly Color Red = Color.FromArgb(255, 102, 133);

        public static Font Font(float size, bool bold = false)
        {
            return new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);
        }

        public static GraphicsPath RoundedRect(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int r = Math.Max(1, Math.Min(radius, Math.Min(rect.Width / 2, rect.Height / 2)));
            path.AddArc(rect.X, rect.Y, r, r, 180, 90);
            path.AddArc(rect.Right - r, rect.Y, r, r, 270, 90);
            path.AddArc(rect.Right - r, rect.Bottom - r, r, r, 0, 90);
            path.AddArc(rect.X, rect.Bottom - r, r, r, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void Round(Control control, int radius)
        {
            using (GraphicsPath path = RoundedRect(new Rectangle(0, 0, control.Width, control.Height), radius))
            {
                control.Region = new Region(path);
            }
        }

        public static System.Windows.Forms.Label MakeLabel(string text, int x, int y, int w, int h,
            float size, Color color, bool bold = false)
        {
            System.Windows.Forms.Label l = new System.Windows.Forms.Label();
            l.Text = text;
            l.Location = new Point(x, y);
            l.Size = new Size(w, h);
            l.Font = Font(size, bold);
            l.ForeColor = color;
            l.BackColor = Color.Transparent;
            l.AutoEllipsis = true;
            return l;
        }

        public static System.Windows.Forms.Button MakeButton(string text, int x, int y, int w, int h,
            Color fill, Color fore, float size = 9f, bool bold = true)
        {
            System.Windows.Forms.Button b = new System.Windows.Forms.Button();
            b.Text = text;
            b.Location = new Point(x, y);
            b.Size = new Size(w, h);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = fill;
            b.ForeColor = fore;
            b.Font = Font(size, bold);
            b.Cursor = Cursors.Hand;
            b.UseVisualStyleBackColor = false;
            Round(b, 8);
            return b;
        }

        public static ComboBox MakeCombo(string[] items, int selected, int x, int y, int w, int h)
        {
            ComboBox c = new ComboBox();
            c.Items.AddRange(items);
            c.SelectedIndex = selected;
            c.Location = new Point(x, y);
            c.Size = new Size(w, h);
            c.FlatStyle = FlatStyle.Flat;
            c.BackColor = Field;
            c.ForeColor = Text;
            c.Font = Font(9f, true);
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.Cursor = Cursors.Hand;
            return c;
        }

        public static NumericUpDown MakeNumeric(int value, int x, int y, int w, int h)
        {
            NumericUpDown n = new NumericUpDown();
            n.Minimum = 0;
            n.Maximum = 60000;
            n.Value = value;
            n.Location = new Point(x, y);
            n.Size = new Size(w, h);
            n.BackColor = Field;
            n.ForeColor = Text;
            n.Font = Font(9f, true);
            n.BorderStyle = BorderStyle.FixedSingle;
            n.TextAlign = HorizontalAlignment.Center;
            n.Cursor = Cursors.Hand;
            return n;
        }

        public static void PaintCard(Graphics g, Rectangle rect, Color top, Color bottom, Color border, int radius)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = RoundedRect(rect, radius))
            {
                using (LinearGradientBrush brush = new LinearGradientBrush(
                    rect, top, bottom, LinearGradientMode.Vertical))
                {
                    g.FillPath(brush, path);
                }
                using (Pen pen = new Pen(border, 1f))
                {
                    g.DrawPath(pen, path);
                }
            }
        }
    }
}
