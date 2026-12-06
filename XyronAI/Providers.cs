using System;
using System.Collections.Generic;

namespace XyronAI
{
    internal static class Providers
    {
        public static readonly string[] Ids = { "openrouter", "openai", "ollama", "custom" };
        public static readonly string[] Names =
        {
            "OpenRouter",
            "OpenAI",
            "Ollama (local)",
            "Personalizado (compatible OpenAI)"
        };

        public static string DisplayName(string id)
        {
            for (int i = 0; i < Ids.Length; i++)
                if (Ids[i] == id) return Names[i];
            return "Personalizado";
        }

        public static bool NeedsKey(string id)
        {
            return id == "openrouter" || id == "openai";
        }

        public static string DefaultUrl(string id)
        {
            if (id == "openai") return "https://api.openai.com/v1";
            if (id == "ollama") return "http://localhost:11434/v1";
            if (id == "openrouter") return "https://openrouter.ai/api/v1";
            return "https://api.openai.com/v1";
        }

        public static string DefaultModel(string id)
        {
            if (id == "openai") return "gpt-4o-mini";
            if (id == "ollama") return "llama3.1";
            if (id == "custom") return string.Empty;
            return "openrouter/auto";
        }

        public static string[] Presets(string id)
        {
            if (id == "openai")
                return new string[] { "gpt-4o-mini", "gpt-4.1-mini", "gpt-4.1" };

            if (id == "ollama")
                return new string[] { "llama3.1", "qwen2.5:14b", "dolphin3", "mistral-nemo", "gemma2:9b" };

            if (id == "custom")
                return new string[] { "" };

            return new string[]
            {
                "openrouter/auto",
                "openai/gpt-6.2-sol",
                "anthropic/claude-sonnet-5.5",
                "google/gemini-4-neon",
                "deepseek/deepseek-v4.1-flash",
                "x-ai/grok-4.7",
                "qwen/qwen4-max",
                "meta-llama/llama-3.3-70b-instruct"
            };
        }

        public static int IndexOf(string id)
        {
            for (int i = 0; i < Ids.Length; i++)
                if (Ids[i] == id) return i;
            return 3;
        }
    }

    internal static class Fmt
    {
        public static string ShortModel(string model)
        {
            if (string.IsNullOrEmpty(model)) return "sin modelo";
            int slash = model.LastIndexOf('/');
            if (slash >= 0 && slash + 1 < model.Length) return model.Substring(slash + 1);
            return model;
        }

        public static string Relative(DateTime t)
        {
            TimeSpan d = DateTime.Now - t;
            if (d.TotalSeconds < 60) return "ahora";
            if (d.TotalMinutes < 60) return "hace " + (int)d.TotalMinutes + " min";
            if (d.TotalHours < 24) return "hace " + (int)d.TotalHours + " h";
            if (d.TotalHours < 48) return "ayer";
            if (d.TotalDays < 7) return "hace " + (int)d.TotalDays + " días";
            return t.ToString("dd MMM");
        }

        public static string MakeTitle(string text)
        {
            if (string.IsNullOrEmpty(text)) return "Nuevo chat";
            string one = text.Replace("\r", " ").Replace("\n", " ").Trim();
            while (one.IndexOf("  ") >= 0) one = one.Replace("  ", " ");
            if (one.Length > 44) one = one.Substring(0, 44).TrimEnd() + "…";
            return one.Length == 0 ? "Nuevo chat" : one;
        }

        public static string FirstLine(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            int i = text.IndexOf('\n');
            string line = i >= 0 ? text.Substring(0, i) : text;
            return line.Trim();
        }

        public static string Tokens(int chars)
        {
            int t = chars / 4;
            if (t < 1000) return t.ToString();
            return (t / 1000.0).ToString("0.0") + "k";
        }

        public static string Number(double value)
        {
            return value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
