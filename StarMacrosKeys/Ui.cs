using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace XyronEPulseNative
{
    internal static class Ui
    {
        public static readonly Color Yellow = Color.FromArgb(255, 214, 0);
        public static readonly Color YellowBright = Color.FromArgb(255, 244, 120);
        public static readonly Color Black = Color.FromArgb(0, 0, 0);
        public static readonly Color Bg = Color.FromArgb(3, 3, 3);
        public static readonly Color Sidebar = Color.FromArgb(5, 5, 5);
        public static readonly Color Card = Color.FromArgb(10, 10, 10);
        public static readonly Color CardAlt = Color.FromArgb(14, 14, 10);
        public static readonly Color Field = Color.FromArgb(7, 7, 7);
        public static readonly Color Border = Color.FromArgb(56, 47, 17);
        public static readonly Color BorderBright = Color.FromArgb(255, 214, 0);
        public static readonly Color Text = Color.FromArgb(255, 250, 220);
        public static readonly Color Muted = Color.FromArgb(168, 154, 91);

        // Nombres heredados para no romper la lógica, pero paleta amarillo/negro.
        public static readonly Color Green = Yellow;
        public static readonly Color GreenDark = Color.FromArgb(92, 75, 0);
        public static readonly Color Cyan = YellowBright;
        public static readonly Color Red = Yellow;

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
            l.AutoEllipsis = false;
            l.UseCompatibleTextRendering = false;
            return l;
        }

        public static System.Windows.Forms.Button MakeButton(string text, int x, int y, int w, int h,
            Color fill, Color fore, float size = 9f, bool bold = true)
        {
            System.Windows.Forms.Button b = new System.Windows.Forms.Button();
            b.Text = text;
            b.Location = new Point(x, y);
            b.Size = new Size(w, h);
            b.MinimumSize = new Size(w, h);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = Yellow;
            b.FlatAppearance.MouseDownBackColor = Color.FromArgb(80, 66, 0);
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(45, 38, 5);
            b.BackColor = fill;
            b.ForeColor = fore;
            b.Font = Font(size, bold);
            b.Cursor = Cursors.Hand;
            b.UseVisualStyleBackColor = false;
            b.UseCompatibleTextRendering = false;
            Round(b, 8);

            Color original = fill;
            b.MouseEnter += delegate(object s, EventArgs e) { b.BackColor = Color.FromArgb(255, 214, 0); b.ForeColor = Black; };
            b.MouseLeave += delegate(object s, EventArgs e) { b.BackColor = original; b.ForeColor = fore; };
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

        public static TrackBar MakeTrack(int value, int min, int max, int x, int y, int w, int h)
        {
            TrackBar t = new TrackBar();
            t.Minimum = min;
            t.Maximum = max;
            t.Value = value;
            t.Location = new Point(x, y);
            t.Size = new Size(w, h);
            t.TickStyle = TickStyle.Both;
            t.TickFrequency = max - min > 10 ? (max - min) / 10 : 1;
            t.SmallChange = 1;
            t.LargeChange = 5;
            t.BackColor = Card;
            t.Cursor = Cursors.Hand;
            return t;
        }

        public static void PaintCard(Graphics g, Rectangle rect, Color top, Color bottom, Color border, int radius)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = RoundedRect(rect, radius))
            {
                using (LinearGradientBrush brush = new LinearGradientBrush(rect, top, bottom, LinearGradientMode.Vertical))
                    g.FillPath(brush, path);
                using (Pen pen = new Pen(border, 1f))
                    g.DrawPath(pen, path);
            }
        }
    }
}
