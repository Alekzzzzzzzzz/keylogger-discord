using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace XyronAI
{
    internal static class Store
    {
        private static readonly object Sync = new object();

        public static string RootDir
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "XyronAI");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string ConversationsDir
        {
            get
            {
                string dir = Path.Combine(RootDir, "conversations");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
        }

        private static string SettingsPath
        {
            get { return Path.Combine(RootDir, "settings.json"); }
        }

        private static JavaScriptSerializer Serializer()
        {
            JavaScriptSerializer s = new JavaScriptSerializer();
            s.MaxJsonLength = int.MaxValue;
            return s;
        }

        private static string Safe(string value, string fallback)
        {
            return string.IsNullOrEmpty(value) ? fallback : value;
        }

        public static AppSettings LoadSettings()
        {
            AppSettings def = new AppSettings();
            try
            {
                if (!File.Exists(SettingsPath)) return def;
                string json = File.ReadAllText(SettingsPath, Encoding.UTF8);
                AppSettings s = Serializer().Deserialize<AppSettings>(json);
                if (s == null) return def;

                s.Provider = Safe(s.Provider, def.Provider);
                s.BaseUrl = Safe(s.BaseUrl, Providers.DefaultUrl(s.Provider));
                s.Model = Safe(s.Model, Providers.DefaultModel(s.Provider));
                if (s.ApiKey == null) s.ApiKey = string.Empty;
                s.SystemPrompt = Safe(s.SystemPrompt, def.SystemPrompt);
                if (s.Temperature < 0 || s.Temperature > 2) s.Temperature = def.Temperature;
                if (s.MaxTokens < 64) s.MaxTokens = def.MaxTokens;
                if (s.ContextMessages < 2) s.ContextMessages = def.ContextMessages;
                if (s.WindowWidth < 800) s.WindowWidth = def.WindowWidth;
                if (s.WindowHeight < 500) s.WindowHeight = def.WindowHeight;
                return s;
            }
            catch
            {
                return def;
            }
        }

        public static void SaveSettings(AppSettings settings)
        {
            if (settings == null) return;
            try
            {
                lock (Sync)
                {
                    string json = Serializer().Serialize(settings);
                    WriteAtomic(SettingsPath, json);
                }
            }
            catch
            {
            }
        }

        public static List<Conversation> LoadConversations()
        {
            List<Conversation> list = new List<Conversation>();
            try
            {
                string[] files = Directory.GetFiles(ConversationsDir, "*.json");
                for (int i = 0; i < files.Length; i++)
                {
                    try
                    {
                        string json = File.ReadAllText(files[i], Encoding.UTF8);
                        Conversation c = Serializer().Deserialize<Conversation>(json);
                        if (c == null) continue;
                        if (c.Messages == null) c.Messages = new List<ChatMessage>();
                        if (string.IsNullOrEmpty(c.Id)) c.Id = Path.GetFileNameWithoutExtension(files[i]);
                        if (string.IsNullOrEmpty(c.Title)) c.Title = "Nuevo chat";
                        for (int m = 0; m < c.Messages.Count; m++)
                        {
                            if (c.Messages[m] == null) continue;
                            if (c.Messages[m].Content == null) c.Messages[m].Content = string.Empty;
                            if (string.IsNullOrEmpty(c.Messages[m].Role)) c.Messages[m].Role = "user";
                            if (c.Messages[m].Time == DateTime.MinValue) c.Messages[m].Time = c.Updated;
                        }
                        c.Messages.RemoveAll(delegate(ChatMessage m)
                        {
                            return m == null || (m.Role == "assistant" && !m.Error && string.IsNullOrEmpty(m.Content));
                        });
                        if (c.Messages.Count == 0) continue;
                        list.Add(c);
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
            list.Sort(delegate(Conversation a, Conversation b) { return b.Updated.CompareTo(a.Updated); });
            return list;
        }

        public static void SaveConversation(Conversation c)
        {
            if (c == null) return;
            try
            {
                lock (Sync)
                {
                    string path = Path.Combine(ConversationsDir, c.Id + ".json");
                    string json = Serializer().Serialize(c);
                    WriteAtomic(path, json);
                }
            }
            catch
            {
            }
        }

        public static void DeleteConversation(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            try
            {
                string path = Path.Combine(ConversationsDir, id + ".json");
                if (File.Exists(path)) File.Delete(path);
            }
            catch
            {
            }
        }

        private static void WriteAtomic(string path, string content)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, content, new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }
    }
}
