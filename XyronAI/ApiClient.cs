using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace XyronAI
{
    internal class ChatRequest
    {
        private readonly AppSettings _settings;
        private readonly object _sync = new object();
        private HttpWebRequest _http;
        private volatile bool _aborted;

        static ChatRequest()
        {
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            }
            catch
            {
            }
        }

        public ChatRequest(AppSettings settings)
        {
            _settings = settings;
        }

        public bool Aborted
        {
            get { return _aborted; }
        }

        public void Abort()
        {
            _aborted = true;
            lock (_sync)
            {
                try
                {
                    if (_http != null) _http.Abort();
                }
                catch
                {
                }
            }
        }

        public string Run(List<ChatMessage> history, Action<string> onDelta)
        {
            string url = Endpoints.Chat(_settings.BaseUrl);
            string json = BuildBody(history);
            HttpWebRequest req = Create(url, "POST", _settings);
            req.ContentType = "application/json";
            req.Accept = _settings.Streaming ? "text/event-stream" : "application/json";
            req.Timeout = 600000;
            req.ReadWriteTimeout = 600000;

            byte[] payload = Encoding.UTF8.GetBytes(json);
            req.ContentLength = payload.Length;

            lock (_sync)
            {
                if (_aborted) return string.Empty;
                _http = req;
            }

            StringBuilder sb = new StringBuilder();

            try
            {
                using (Stream rs = req.GetRequestStream())
                {
                    rs.Write(payload, 0, payload.Length);
                }

                using (WebResponse resp = req.GetResponse())
                {
                    string contentType = resp.ContentType == null ? string.Empty : resp.ContentType;
                    bool sse = _settings.Streaming &&
                               contentType.IndexOf("event-stream", StringComparison.OrdinalIgnoreCase) >= 0;

                    using (Stream stream = resp.GetResponseStream())
                    {
                        if (!sse)
                        {
                            string body;
                            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                                body = reader.ReadToEnd();

                            string text = ParseFull(body);
                            if (!string.IsNullOrEmpty(text))
                            {
                                sb.Append(text);
                                if (onDelta != null) onDelta(text);
                            }
                            return sb.ToString();
                        }

                        using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                        {
                            string line;
                            while ((line = reader.ReadLine()) != null)
                            {
                                if (_aborted) break;
                                if (line.Length == 0) continue;
                                if (line[0] == ':') continue;
                                if (!line.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) continue;

                                string data = line.Substring(5).Trim();
                                if (data.Length == 0) continue;
                                if (data == "[DONE]") break;

                                string delta = ParseDelta(data);
                                if (!string.IsNullOrEmpty(delta))
                                {
                                    sb.Append(delta);
                                    if (onDelta != null) onDelta(delta);
                                }
                            }
                        }
                    }
                }
            }
            catch (WebException we)
            {
                if (_aborted) return sb.ToString();
                throw new Exception(Describe(we));
            }
            catch (IOException)
            {
                if (_aborted) return sb.ToString();
                throw new Exception("Se cortó la conexión con el proveedor.");
            }
            catch (ObjectDisposedException)
            {
                if (_aborted) return sb.ToString();
                throw new Exception("La conexión se cerró inesperadamente.");
            }

            return sb.ToString();
        }

        private string BuildBody(List<ChatMessage> history)
        {
            Dictionary<string, object> root = new Dictionary<string, object>();
            List<object> messages = new List<object>();

            if (!string.IsNullOrEmpty(_settings.SystemPrompt))
            {
                Dictionary<string, object> sys = new Dictionary<string, object>();
                sys["role"] = "system";
                sys["content"] = _settings.SystemPrompt;
                messages.Add(sys);
            }

            for (int i = 0; i < history.Count; i++)
            {
                ChatMessage m = history[i];
                if (m == null) continue;
                if (m.Role != "user" && m.Role != "assistant") continue;
                if (string.IsNullOrEmpty(m.Content)) continue;
                Dictionary<string, object> item = new Dictionary<string, object>();
                item["role"] = m.Role;
                item["content"] = m.Content;
                messages.Add(item);
            }

            root["model"] = _settings.Model;
            root["messages"] = messages;
            root["temperature"] = Math.Round(_settings.Temperature, 2);
            root["max_tokens"] = _settings.MaxTokens;
            root["stream"] = _settings.Streaming;

            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = int.MaxValue;
            return ser.Serialize(root);
        }

        private static HttpWebRequest Create(string url, string method, AppSettings settings)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = method;
            req.UserAgent = "XyronAI/1.0";
            req.KeepAlive = true;
            req.AllowAutoRedirect = true;
            req.ServicePoint.Expect100Continue = false;

            if (!string.IsNullOrEmpty(settings.ApiKey))
                req.Headers["Authorization"] = "Bearer " + settings.ApiKey.Trim();

            if (settings.Provider == "openrouter")
            {
                req.Headers["HTTP-Referer"] = "https://xyron.local";
                req.Headers["X-Title"] = "XyronAI";
            }

            return req;
        }

        public static List<string> FetchModels(AppSettings settings)
        {
            string url = Endpoints.Models(settings.BaseUrl);
            HttpWebRequest req = Create(url, "GET", settings);
            req.Accept = "application/json";
            req.Timeout = 25000;
            req.ReadWriteTimeout = 25000;

            try
            {
                using (WebResponse resp = req.GetResponse())
                using (Stream stream = resp.GetResponseStream())
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                {
                    string body = reader.ReadToEnd();
                    Dictionary<string, object> root = ParseObject(body);

                    List<string> result = new List<string>();
                    HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                    IList data = GetList(root, "data");
                    if (data != null)
                    {
                        for (int i = 0; i < data.Count; i++)
                        {
                            Dictionary<string, object> item = data[i] as Dictionary<string, object>;
                            if (item == null) continue;
                            string id = GetString(item, "id");
                            if (!string.IsNullOrEmpty(id) && seen.Add(id)) result.Add(id);
                        }
                    }

                    IList models = GetList(root, "models");
                    if (models != null)
                    {
                        for (int i = 0; i < models.Count; i++)
                        {
                            Dictionary<string, object> item = models[i] as Dictionary<string, object>;
                            if (item == null) continue;
                            string id = GetString(item, "id");
                            if (string.IsNullOrEmpty(id)) id = GetString(item, "name");
                            if (string.IsNullOrEmpty(id)) id = GetString(item, "model");
                            if (!string.IsNullOrEmpty(id) && seen.Add(id)) result.Add(id);
                        }
                    }

                    if (result.Count == 0)
                        throw new Exception("El proveedor no devolvió modelos. Revisa la URL base y la API key.");

                    result.Sort(StringComparer.OrdinalIgnoreCase);
                    return result;
                }
            }
            catch (WebException we)
            {
                throw new Exception(Describe(we));
            }
            catch (IOException)
            {
                throw new Exception("Se cortó la conexión con el proveedor.");
            }
        }

        private static string ParseFull(string body)
        {
            if (string.IsNullOrEmpty(body))
                throw new Exception("El proveedor devolvió una respuesta vacía.");

            Dictionary<string, object> root = ParseObject(body);
            object err;
            if (root.TryGetValue("error", out err) && err != null)
                throw new Exception(ErrorText(err));

            IList choices = GetList(root, "choices");
            if (choices != null && choices.Count > 0)
            {
                Dictionary<string, object> first = choices[0] as Dictionary<string, object>;
                if (first != null)
                {
                    Dictionary<string, object> message = GetMap(first, "message");
                    if (message != null)
                    {
                        string content = ContentText(message);
                        if (content != null) return content;
                    }
                    string text = GetString(first, "text");
                    if (text != null) return text;
                }
            }

            string response = GetString(root, "response");
            if (response != null) return response;

            throw new Exception("Respuesta inesperada del proveedor.");
        }

        private static string ParseDelta(string data)
        {
            Dictionary<string, object> root = ParseObject(data);
            object err;
            if (root.TryGetValue("error", out err) && err != null)
                throw new Exception(ErrorText(err));

            IList choices = GetList(root, "choices");
            if (choices == null || choices.Count == 0) return null;

            Dictionary<string, object> first = choices[0] as Dictionary<string, object>;
            if (first == null) return null;

            Dictionary<string, object> delta = GetMap(first, "delta");
            if (delta == null) delta = GetMap(first, "message");
            if (delta == null) return null;

            return ContentText(delta);
        }

        private static string ContentText(Dictionary<string, object> message)
        {
            object content;
            if (!message.TryGetValue("content", out content) || content == null) return null;

            string s = content as string;
            if (s != null) return s;

            IList parts = content as IList;
            if (parts != null)
            {
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < parts.Count; i++)
                {
                    Dictionary<string, object> part = parts[i] as Dictionary<string, object>;
                    if (part == null) continue;
                    string t = GetString(part, "text");
                    if (t != null) sb.Append(t);
                }
                return sb.ToString();
            }
            return null;
        }

        private static Dictionary<string, object> ParseObject(string json)
        {
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = int.MaxValue;
                object o = ser.DeserializeObject(json);
                Dictionary<string, object> map = o as Dictionary<string, object>;
                if (map == null) throw new Exception("Formato de respuesta no válido.");
                return map;
            }
            catch (Exception)
            {
                throw new Exception("El proveedor devolvió algo que no es JSON válido.");
            }
        }

        private static IList GetList(Dictionary<string, object> map, string key)
        {
            object o;
            if (!map.TryGetValue(key, out o) || o == null) return null;
            return o as IList;
        }

        private static Dictionary<string, object> GetMap(Dictionary<string, object> map, string key)
        {
            object o;
            if (!map.TryGetValue(key, out o) || o == null) return null;
            return o as Dictionary<string, object>;
        }

        private static string GetString(Dictionary<string, object> map, string key)
        {
            object o;
            if (!map.TryGetValue(key, out o) || o == null) return null;
            return o as string;
        }

        private static string ErrorText(object err)
        {
            Dictionary<string, object> map = err as Dictionary<string, object>;
            if (map != null)
            {
                string message = GetString(map, "message");
                if (!string.IsNullOrEmpty(message)) return message;
                string code = GetString(map, "code");
                if (!string.IsNullOrEmpty(code)) return code;
                return "Error del proveedor.";
            }
            string s = err as string;
            if (!string.IsNullOrEmpty(s)) return s;
            return "Error del proveedor.";
        }

        private static string ExtractError(string body)
        {
            try
            {
                Dictionary<string, object> root = ParseObject(body);
                object err;
                if (root.TryGetValue("error", out err) && err != null) return ErrorText(err);
                string message = GetString(root, "message");
                if (!string.IsNullOrEmpty(message)) return message;
            }
            catch
            {
            }
            return null;
        }

        private static string Describe(WebException we)
        {
            if (we.Status == WebExceptionStatus.Timeout)
                return "Tiempo de espera agotado. El modelo tardó demasiado en responder.";

            if (we.Status == WebExceptionStatus.NameResolutionFailure ||
                we.Status == WebExceptionStatus.ConnectFailure ||
                we.Status == WebExceptionStatus.ProxyNameResolutionFailure ||
                we.Status == WebExceptionStatus.SecureChannelFailure)
                return "No se pudo conectar con el proveedor. Revisa la URL base, la API key y tu conexión.";

            try
            {
                if (we.Response != null)
                {
                    using (Stream rs = we.Response.GetResponseStream())
                    using (StreamReader sr = new StreamReader(rs, Encoding.UTF8))
                    {
                        string body = sr.ReadToEnd();
                        string message = ExtractError(body);
                        if (!string.IsNullOrEmpty(message)) return message;
                    }
                }
            }
            catch
            {
            }

            HttpWebResponse hr = we.Response as HttpWebResponse;
            if (hr != null)
                return "Error HTTP " + (int)hr.StatusCode + " (" + hr.StatusCode + ").";

            return we.Message;
        }
    }

    internal static class Endpoints
    {
        public static string Chat(string baseUrl)
        {
            string b = Clean(baseUrl);
            if (b.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)) return b;
            return b + "/chat/completions";
        }

        public static string Models(string baseUrl)
        {
            string b = Clean(baseUrl);
            if (b.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
                b = b.Substring(0, b.Length - 17);
            if (b.EndsWith("/models", StringComparison.OrdinalIgnoreCase)) return b;
            return b + "/models";
        }

        private static string Clean(string url)
        {
            string b = (url == null ? string.Empty : url.Trim());
            while (b.EndsWith("/")) b = b.Substring(0, b.Length - 1);
            if (b.Length == 0) b = "https://api.openai.com/v1";
            if (!b.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !b.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                b = "https://" + b;
            return b;
        }
    }
}
