using System;
using System.IO;
using System.Threading;

namespace XyronEPulseNative
{
    internal enum KeyWebState
    {
        Stopped,
        Starting,
        Online,
        Error
    }

    /// <summary>
    /// Servicio de claves en la nube (Cloudflare Workers + D1).
    /// No arranca Python ni cloudflared: la web está online 24/7 sin el PC.
    /// Esta clase solo expone la URL pública del servicio y su estado.
    /// </summary>
    internal sealed class KeyWebService : IDisposable
    {
        public const int Port = 443;

        private static readonly string DataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XyronMacro");
        public static readonly string KeysPath = Path.Combine(DataDir, "StarMacrosNovaKeyCloud-keys.json");
        public static readonly string PublicUrlFile = Path.Combine(DataDir, "StarMacrosNovaKeyCloud.public-url.txt");

        private readonly object _sync = new object();
        private KeyWebState _state = KeyWebState.Stopped;
        private string _publicUrl = "";
        private string _lastError = "";
        private string _monetizedUrl = "";
        private bool _disposed;

        public event Action Changed;

        public KeyWebState State
        {
            get { lock (_sync) return _state; }
        }

        public bool IsRunning
        {
            get { lock (_sync) return _state == KeyWebState.Online; }
        }

        public string PublicUrl
        {
            get { lock (_sync) return _publicUrl; }
        }

        public string LastError
        {
            get { lock (_sync) return _lastError; }
        }

        public string WebBase
        {
            get { lock (_sync) return _publicUrl.Length > 0 ? _publicUrl : LocalUrl(); }
        }

        public string StartUrl
        {
            // Destino de redirección del macro: la URL base del servicio en la nube.
            get { return WebBase; }
        }

        public string LocalUrl()
        {
            // URL del servicio en la nube configurada en el INI (ServiceUrl).
            // Si no está configurada, se usa la URL pública desplegada por defecto.
            return _serviceUrl.Length > 0 ? _serviceUrl : "https://star-macros-key.star-macros-nova.workers.dev";
        }

        public KeyWebService(string monetizedUrl, string serviceUrl)
        {
            _monetizedUrl = (monetizedUrl ?? "").Trim();
            _serviceUrl = (serviceUrl ?? "").Trim().TrimEnd('/');
            Directory.CreateDirectory(DataDir);
        }

        private string _serviceUrl = "";

        public void SetMonetizedUrl(string url)
        {
            lock (_sync) _monetizedUrl = (url ?? "").Trim();
        }

        public void SetServiceUrl(string url)
        {
            lock (_sync) _serviceUrl = (url ?? "").Trim().TrimEnd('/');
        }

        public void EnsureStarted()
        {
            lock (_sync)
            {
                if (_state == KeyWebState.Online) return;
                _state = KeyWebState.Starting;
                _lastError = "";
            }
            // La web de la nube ya está online: no hay procesos que arrancar.
            lock (_sync)
            {
                _publicUrl = LocalUrl();
                _state = KeyWebState.Online;
                _lastError = "";
            }
            Raise();
            Logger.Write("WEB cloud online: " + _publicUrl);
        }

        public void Restart()
        {
            Stop();
            EnsureStarted();
        }

        public void Stop()
        {
            lock (_sync)
            {
                _state = KeyWebState.Stopped;
                _publicUrl = "";
                _lastError = "";
            }
            Raise();
            Logger.Write("WEB cloud stopped");
        }

        /// <summary>
        /// No-op en la versión cloud: no hay procesos locales que dejar vivos.
        /// </summary>
        public void Detach()
        {
            Logger.Write("WEB cloud detached (no local processes)");
        }

        public bool HealthOk()
        {
            // Salud real: la URL pública configurada. Se valida desde el caller con una petición HTTP.
            lock (_sync) return _state == KeyWebState.Online && _publicUrl.Length > 0;
        }

        private void Raise()
        {
            Action handler = Changed;
            if (handler != null) handler();
        }

        public void Dispose()
        {
            lock (_sync) _disposed = true;
        }
    }
}
