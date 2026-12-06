using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace XyronAI
{
    internal static class ChatRenderer
    {
        public static void RenderAll(RichTextBox rtb, Conversation conv)
        {
            if (rtb == null) return;

            Native.SuspendRedraw(rtb);
            rtb.SuspendLayout();
            try
            {
                rtb.Clear();
                if (conv == null)
                {
                    Append(rtb, "Selecciona o crea un chat.", Theme.Body, Theme.Dim, Theme.Bg);
                }
                else if (conv.Messages.Count == 0)
                {
                    Append(rtb, "Escribe abajo para empezar.", Theme.Body, Theme.Dim, Theme.Bg);
                }
                else
                {
                    for (int i = 0; i < conv.Messages.Count; i++)
                        RenderMessage(rtb, conv.Messages[i], i == 0);
                }
            }
            finally
            {
                rtb.ResumeLayout();
                Native.ResumeRedraw(rtb);
            }
        }

        public static void AppendStream(RichTextBox rtb, string text)
        {
            Append(rtb, text, Theme.Body, Theme.Text, Theme.Bg);
        }

        private static void RenderMessage(RichTextBox rtb, ChatMessage m, bool first)
        {
            if (m == null) return;

            if (!first) Append(rtb, "\n", Theme.Body, Theme.Text, Theme.Bg);

            Color labelColor;
            string label;
            if (m.Error)
            {
                labelColor = Theme.Red;
                label = "ERROR";
            }
            else if (m.Role == "user")
            {
                labelColor = Theme.Accent;
                label = "TÚ";
            }
            else
            {
                labelColor = Theme.Green;
                label = "IA";
            }

            Append(rtb, label, Theme.SmallBold, labelColor, Theme.Bg);
            string meta = "   " + m.Time.ToString("HH:mm");
            if (!m.Error && m.Role == "assistant" && !string.IsNullOrEmpty(m.Model))
                meta += "   ·   " + Fmt.ShortModel(m.Model);
            Append(rtb, meta, Theme.Small, Theme.Dim, Theme.Bg);
            Append(rtb, "\n", Theme.Body, Theme.Text, Theme.Bg);

            if (m.Error)
            {
                Append(rtb, m.Content == null ? "Error desconocido." : m.Content, Theme.Body, Theme.Red, Theme.Bg);
                Append(rtb, "\n", Theme.Body, Theme.Text, Theme.Bg);
                return;
            }

            RenderMarkdown(rtb, m.Content == null ? string.Empty : m.Content);
            Append(rtb, "\n", Theme.Body, Theme.Text, Theme.Bg);
        }

        private static void RenderMarkdown(RichTextBox rtb, string text)
        {
            string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = normalized.Split('\n');

            bool inCode = false;

            for (int i = 0; i < lines.Length; i++)
            {
                string raw = lines[i];
                string trimmed = raw.Trim();

                if (trimmed.StartsWith("```", StringComparison.Ordinal))
                {
                    if (!inCode)
                    {
                        inCode = true;
                        string lang = trimmed.Substring(3).Trim();
                        if (lang.Length > 0)
                        {
                            Append(rtb, "  " + lang, Theme.Small, Theme.Dim, Theme.Bg);
                            Append(rtb, "\n", Theme.Body, Theme.Text, Theme.Bg);
                        }
                        continue;
                    }

                    inCode = false;
                    Append(rtb, "\n", Theme.Body, Theme.Text, Theme.Bg);
                    continue;
                }

                if (inCode)
                {
                    Append(rtb, "  " + raw + "  ", Theme.Mono, Theme.CodeText, Theme.CodeBg);
                    Append(rtb, "\n", Theme.Body, Theme.Text, Theme.Bg);
                    continue;
                }

                RenderLine(rtb, raw);
            }

            if (inCode)
                Append(rtb, "\n", Theme.Body, Theme.Text, Theme.Bg);
        }

        private static void RenderLine(RichTextBox rtb, string raw)
        {
            string line = raw.TrimEnd();
            string trimmed = line.TrimStart();

            if (trimmed.Length == 0)
            {
                Append(rtb, "\n", Theme.Body, Theme.Text, Theme.Bg);
                return;
            }

            int hashes = 0;
            while (hashes < trimmed.Length && hashes < 6 && trimmed[hashes] == '#') hashes++;
            if (hashes > 0 && hashes < trimmed.Length && trimmed[hashes] == ' ')
            {
                string head = trimmed.Substring(hashes + 1).Trim();
                Font font = hashes <= 1 ? Theme.H1 : (hashes == 2 ? Theme.H2 : Theme.H3);
                Append(rtb, head, font, Theme.Text, Theme.Bg);
                Append(rtb, "\n", Theme.Body, Theme.Text, Theme.Bg);
                return;
            }

            if (trimmed == "---" || trimmed == "***" || trimmed == "___")
            {
                Append(rtb, new string('─', 40), Theme.Small, Theme.Border, Theme.Bg);
                Append(rtb, "\n", Theme.Body, Theme.Text, Theme.Bg);
                return;
            }

            if (trimmed.StartsWith("> ", StringComparison.Ordinal) || trimmed == ">")
            {
                Append(rtb, "│  ", Theme.Body, Theme.Border, Theme.Bg);
                string quote = trimmed.Length > 1 ? trimmed.Substring(2) : string.Empty;
                RenderInline(rtb, quote, Theme.Italic, Theme.Muted, Theme.Bg);
                Append(rtb, "\n", Theme.Body, Theme.Text, Theme.Bg);
                return;
            }

            if ((trimmed.StartsWith("- ", StringComparison.Ordinal) ||
                 trimmed.StartsWith("* ", StringComparison.Ordinal) ||
                 trimmed.StartsWith("+ ", StringComparison.Ordinal)) && trimmed.Length > 2)
            {
                Append(rtb, "•  ", Theme.Body, Theme.Accent, Theme.Bg);
                RenderInline(rtb, trimmed.Substring(2), Theme.Body, Theme.Text, Theme.Bg);
                Append(rtb, "\n", Theme.Body, Theme.Text, Theme.Bg);
                return;
            }

            RenderInline(rtb, line, Theme.Body, Theme.Text, Theme.Bg);
            Append(rtb, "\n", Theme.Body, Theme.Text, Theme.Bg);
        }

        private static void RenderInline(RichTextBox rtb, string text, Font font, Color color, Color back)
        {
            if (string.IsNullOrEmpty(text)) return;

            StringBuilder plain = new StringBuilder();
            int i = 0;

            while (i < text.Length)
            {
                char c = text[i];

                if (c == '`')
                {
                    int end = text.IndexOf('`', i + 1);
                    if (end > i)
                    {
                        Flush(rtb, plain, font, color, back);
                        Append(rtb, text.Substring(i + 1, end - i - 1), Theme.Mono, Theme.CodeText, Theme.CodeBg);
                        i = end + 1;
                        continue;
                    }
                }

                if (c == '*' && i + 1 < text.Length && text[i + 1] == '*')
                {
                    int end = text.IndexOf("**", i + 2, StringComparison.Ordinal);
                    if (end > i + 2)
                    {
                        Flush(rtb, plain, font, color, back);
                        Append(rtb, text.Substring(i + 2, end - i - 2), Theme.BodyBold, color, back);
                        i = end + 2;
                        continue;
                    }
                }

                if (c == '_' && i + 1 < text.Length && text[i + 1] == '_')
                {
                    int end = text.IndexOf("__", i + 2, StringComparison.Ordinal);
                    if (end > i + 2)
                    {
                        Flush(rtb, plain, font, color, back);
                        Append(rtb, text.Substring(i + 2, end - i - 2), Theme.BodyBold, color, back);
                        i = end + 2;
                        continue;
                    }
                }

                if (c == '*' && (i == 0 || char.IsWhiteSpace(text[i - 1])) && i + 1 < text.Length &&
                    !char.IsWhiteSpace(text[i + 1]))
                {
                    int end = text.IndexOf('*', i + 1);
                    if (end > i + 1)
                    {
                        Flush(rtb, plain, font, color, back);
                        Append(rtb, text.Substring(i + 1, end - i - 1), Theme.Italic, color, back);
                        i = end + 1;
                        continue;
                    }
                }

                if (c == '[')
                {
                    int close = text.IndexOf(']', i + 1);
                    if (close > i && close + 1 < text.Length && text[close + 1] == '(')
                    {
                        int paren = text.IndexOf(')', close + 2);
                        if (paren > close)
                        {
                            Flush(rtb, plain, font, color, back);
                            Append(rtb, text.Substring(i + 1, close - i - 1), Theme.BodyBold, Theme.AccentHover, back);
                            i = paren + 1;
                            continue;
                        }
                    }
                }

                plain.Append(c);
                i++;
            }

            Flush(rtb, plain, font, color, back);
        }

        private static void Flush(RichTextBox rtb, StringBuilder sb, Font font, Color color, Color back)
        {
            if (sb.Length == 0) return;
            Append(rtb, sb.ToString(), font, color, back);
            sb.Length = 0;
        }

        private static void Append(RichTextBox rtb, string text, Font font, Color color, Color back)
        {
            if (string.IsNullOrEmpty(text)) return;

            rtb.SelectionStart = rtb.TextLength;
            rtb.SelectionLength = 0;
            rtb.SelectionFont = font;
            rtb.SelectionColor = color;
            rtb.SelectionBackColor = back;
            rtb.AppendText(text);
        }
    }
}
