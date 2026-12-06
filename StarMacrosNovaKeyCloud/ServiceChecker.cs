using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Threading;

namespace XyronEPulseNative
{
    internal sealed class ServiceChecker : IDisposable
    {
        static ServiceChecker()
        {
            // .NET Framework 4.x no activa TLS 1.2 por defecto; la web de la nube es HTTPS.
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; } catch { }
        }
        // 5 minutos: suficiente para 100 jugadores en el plan gratuito de Cloudflare.
        private const int CheckIntervalMs = 5 * 60 * 1000;
        private readonly object _sync = new object();
        private Timer _timer;
        private string _url = "";
        private string _key = "";
        private bool _required = true;
        private bool _valid;
        private bool _refreshing;
        private DateTime _expiresUtc = DateTime.MinValue;
        private string _lastError = "";

        public event Action Changed;

        public void Configure(string url, string key, bool required)
        {
            string u = (url ?? "").Trim().TrimEnd('/');
            string k = (key ?? "").Trim();
            bool changed;
            lock (_sync)
            {
                changed = _url != u || _key != k || _required != required;
                _url = u;
                _key = k;
                _required = required;
                if (!required)
                {
                    _valid = true;
                    _lastError = "";
                }
                else if (changed)
                {
                    _valid = false;
                    _lastError = "";
                }
                if (_timer == null)
                    _timer = new Timer(delegate { Refresh(); }, null, 0, CheckIntervalMs);
            }
            RefreshAsync();
            Raise();
        }

        public bool Required
        {
            get { lock (_sync) return _required; }
        }

        public bool HasKey
        {
            get { lock (_sync) return _key.Length > 0; }
        }

        public string Key
        {
            get { lock (_sync) return _key; }
        }

        public bool IsValid
        {
            get
            {
                lock (_sync)
                {
                    if (!_required) return true;
                    if (_key.Length == 0) return false;
                    return _valid && _expiresUtc > DateTime.UtcNow;
                }
            }
        }

        public DateTime ExpiresUtc
        {
            get { lock (_sync) return _expiresUtc; }
        }

        public string LastError
        {
            get { lock (_sync) return _lastError; }
        }

        public string StatusText(string language)
        {
            bool english = language == "en";
            lock (_sync)
            {
                if (!_required) return english ? "SERVICE DISABLED" : "SERVICIO DESACTIVADO";
                if (_key.Length == 0) return english ? "NO DAILY KEY" : "SIN CLAVE DIARIA";
                if (!_valid) return english ? "INVALID KEY" : "CLAVE INVÁLIDA";
                if (_expiresUtc <= DateTime.UtcNow) return english ? "EXPIRED KEY" : "CLAVE CADUCADA";
                return (english ? "VALID KEY · EXPIRES " : "CLAVE VÁLIDA · CADUCA ") +
                       _expiresUtc.ToLocalTime().ToString("HH:mm") +
                       (_lastError.Length > 0 ? " · " + _lastError : "");
            }
        }

        public void RefreshAsync()
        {
            ThreadPool.QueueUserWorkItem(delegate { Refresh(); });
        }

        public void Refresh()
        {
            string url;
            string key;
            bool required;
            lock (_sync)
            {
                if (_refreshing) return;
                _refreshing = true;
                url = _url;
                key = _key;
                required = _required;
            }

            bool valid = false;
            DateTime expires = DateTime.MinValue;
            string error = "";

            if (required && url.Length > 0 && key.Length > 0)
            {
                try
                {
                    string body = "key=" + Uri.EscapeDataString(key);
                    byte[] payload = System.Text.Encoding.UTF8.GetBytes(body);
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url + "/api/verify");
                    req.Method = "POST";
                    req.ContentType = "application/x-www-form-urlencoded";
                    req.ContentLength = payload.Length;
                    req.Timeout = 8000;
                    req.ReadWriteTimeout = 8000;
                    req.KeepAlive = false;
                    req.UserAgent = "StarMacrosNovaKeyCloud";
                    using (Stream stream = req.GetRequestStream()) stream.Write(payload, 0, payload.Length);

                    HttpWebResponse resp = null;
                    try
                    {
                        resp = (HttpWebResponse)req.GetResponse();
                    }
                    catch (WebException we)
                    {
                        resp = we.Response as HttpWebResponse;
                        if (resp == null) throw;
                    }

                    using (resp)
                    using (StreamReader reader = new StreamReader(resp.GetResponseStream()))
                    {
                        string json = reader.ReadToEnd();
                        bool saysValid = json.Contains("\"valid\":true") || json.Contains("\"valid\": true") ||
                                         json.Contains("\"ok\":true") || json.Contains("\"ok\": true");
                        string exp = ExtractJsonString(json, "expires_at");
                        DateTime parsed;
                        if (DateTime.TryParse(exp, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out parsed))
                            expires = parsed.ToUniversalTime();
                        else
                            expires = DateTime.UtcNow.AddSeconds(30);

                        valid = saysValid && expires > DateTime.UtcNow;
                        if (!saysValid) error = "servidor rechazó la clave";
                        else if (!valid) error = "clave caducada";
                    }
                }
                catch (Exception ex)
                {
                    valid = false;
                    error = ex.Message;
                }
            }

            lock (_sync)
            {
                _valid = !required || valid;
                _expiresUtc = valid ? expires : DateTime.MinValue;
                _lastError = error;
                _refreshing = false;
            }
            Raise();
        }

        private static string ExtractJsonString(string json, string name)
        {
            if (string.IsNullOrEmpty(json)) return "";
            string quoted = "\"" + name + "\"";
            int i = json.IndexOf(quoted, StringComparison.OrdinalIgnoreCase);
            if (i < 0) return "";
            i += quoted.Length;
            while (i < json.Length && (json[i] == ' ' || json[i] == ':' || json[i] == '\t')) i++;
            if (i >= json.Length || json[i] != '"') return "";
            int start = ++i;
            while (i < json.Length && json[i] != '"') i++;
            return json.Substring(start, i - start);
        }

        private void Raise()
        {
            Action handler = Changed;
            if (handler != null) handler();
        }

        public void Dispose()
        {
            if (_timer != null) _timer.Dispose();
            _timer = null;
        }
    }
}
