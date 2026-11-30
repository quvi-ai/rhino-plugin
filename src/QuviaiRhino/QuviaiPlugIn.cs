using System;
using System.Reflection;
using Quviai.Rhino.Api;
using Quviai.Rhino.UI;
using Rhino;
using Rhino.PlugIns;

namespace Quviai.Rhino
{
    /// <summary>QUVIAI for Rhino. Rhinoceros is a registered trademark of Robert McNeel &amp; Associates.</summary>
    [System.Runtime.InteropServices.Guid("5b7e1f2c-4a1d-4c55-9a0e-3c2f6a9d8e71")]
    public sealed class QuviaiPlugIn : PlugIn
    {
        private const string KeyAccess = "access_token";
        private const string KeyRefresh = "refresh_token";
        private const string KeyBaseUrl = "base_url";

        public QuviaiPlugIn()
        {
            Instance = this;
        }

        public static QuviaiPlugIn? Instance { get; private set; }

        public override PlugInLoadTime LoadTime => PlugInLoadTime.AtStartup;

        private QuviClient? _client;

        /// <summary>The shared API client; tokens are persisted in this plug-in's Rhino settings.</summary>
        public QuviClient Client
        {
            get
            {
                if (_client != null) return _client;
                var c = new QuviClient(BaseUrl, Settings.GetString(KeyAccess, ""), Settings.GetString(KeyRefresh, ""));
                c.TokensChanged += (access, refresh) =>
                {
                    Settings.SetString(KeyAccess, access ?? "");
                    Settings.SetString(KeyRefresh, refresh ?? "");
                    SaveSettings();
                };
                _client = c;
                return c;
            }
        }

        /// <summary>Advanced: API server address (default https://quvi.ai).</summary>
        public string BaseUrl
        {
            get => Settings.GetString(KeyBaseUrl, QuviClient.DefaultBaseUrl);
            set
            {
                Settings.SetString(KeyBaseUrl, string.IsNullOrWhiteSpace(value) ? QuviClient.DefaultBaseUrl : value.Trim());
                _client = null;
            }
        }

        /// <summary>Remembered panel options (prompt, style, …) per user.</summary>
        public string GetOption(string key, string fallback) => Settings.GetString("opt_" + key, fallback);

        public void SetOption(string key, string value) => Settings.SetString("opt_" + key, value ?? "");

        protected override LoadReturnCode OnLoad(ref string errorMessage)
        {
            try
            {
                global::Rhino.UI.Panels.RegisterPanel(this, typeof(QuviaiPanel), "QUVIAI", Icons.PanelIcon());
            }
            catch (Exception ex)
            {
                RhinoApp.WriteLine("QUVIAI: could not register panel: " + ex.Message);
            }
            return LoadReturnCode.Success;
        }
    }
}
