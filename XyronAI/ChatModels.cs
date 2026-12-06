using System;
using System.Collections.Generic;

namespace XyronAI
{
    public class ChatMessage
    {
        public string Role { get; set; }
        public string Content { get; set; }
        public string Model { get; set; }
        public DateTime Time { get; set; }
        public bool Error { get; set; }

        public ChatMessage()
        {
            Role = "user";
            Content = string.Empty;
            Model = string.Empty;
            Time = DateTime.Now;
        }

        public ChatMessage(string role, string content)
            : this()
        {
            Role = role;
            Content = content == null ? string.Empty : content;
        }
    }

    public class Conversation
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public DateTime Created { get; set; }
        public DateTime Updated { get; set; }
        public string Model { get; set; }
        public List<ChatMessage> Messages { get; set; }

        public Conversation()
        {
            Id = Guid.NewGuid().ToString("N");
            Title = "Nuevo chat";
            Created = DateTime.Now;
            Updated = DateTime.Now;
            Model = string.Empty;
            Messages = new List<ChatMessage>();
        }

        public void Touch()
        {
            Updated = DateTime.Now;
        }
    }

    public class AppSettings
    {
        public string Provider { get; set; }
        public string BaseUrl { get; set; }
        public string ApiKey { get; set; }
        public string Model { get; set; }
        public double Temperature { get; set; }
        public int MaxTokens { get; set; }
        public int ContextMessages { get; set; }
        public bool Streaming { get; set; }
        public string SystemPrompt { get; set; }
        public int WindowWidth { get; set; }
        public int WindowHeight { get; set; }
        public bool WindowMaximized { get; set; }

        public AppSettings()
        {
            Provider = "openrouter";
            BaseUrl = "https://openrouter.ai/api/v1";
            ApiKey = string.Empty;
            Model = "openrouter/auto";
            Temperature = 0.7;
            MaxTokens = 2048;
            ContextMessages = 30;
            Streaming = true;
            SystemPrompt =
                "Eres XyronAI, un asistente de IA directo, técnico y útil. " +
                "Respondes en el idioma del usuario, con precisión y sin rodeos. " +
                "Cuando te pidan código, das código completo y funcional. " +
                "Si algo es ambiguo, preguntas solo lo mínimo necesario. " +
                "No inventas datos: si no sabes algo, lo dices.";
            WindowWidth = 1180;
            WindowHeight = 790;
            WindowMaximized = false;
        }

        public AppSettings Copy()
        {
            AppSettings s = new AppSettings();
            s.Provider = Provider;
            s.BaseUrl = BaseUrl;
            s.ApiKey = ApiKey;
            s.Model = Model;
            s.Temperature = Temperature;
            s.MaxTokens = MaxTokens;
            s.ContextMessages = ContextMessages;
            s.Streaming = Streaming;
            s.SystemPrompt = SystemPrompt;
            s.WindowWidth = WindowWidth;
            s.WindowHeight = WindowHeight;
            s.WindowMaximized = WindowMaximized;
            return s;
        }
    }
}
