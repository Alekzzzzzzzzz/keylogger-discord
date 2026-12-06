using System;

namespace XyronEPulseNative
{
    internal sealed class MacroConfig
    {
        public bool Enabled;
        public bool OnlyFortnite;
        public string TriggerKey;
        public string SelectKey;
        public string PickKey;
        public bool AutoPickaxeEnabled;
        public int DelayMs;
        public int PulseHoldMs;
        public int MaxHoldMs;
        public int Order;
        public bool AutoBuildEnabled;
        public string AutoBuildWallKey;
        public string AutoBuildFloorKey;
        public string AutoBuildRoofKey;
        public string AutoBuildRampKey;
        public string AutoBuildClickKey;
        public int AutoBuildDelayMs;
        public int AutoBuildRepeatMs;
        public string Language;
        public bool ServiceRequired;
        public string ServiceUrl;
        public string ServiceKey;
        public string LinkvertiseUrl;
        public string MonetizedUrl;
        public bool AutoWebService;
        public bool StartWithWindows;

        public MacroConfig()
        {
            Enabled = true;
            OnlyFortnite = true;
            TriggerKey = "e";
            SelectKey = "p";
            PickKey = "MButton";
            AutoPickaxeEnabled = true;
            DelayMs = 1;
            PulseHoldMs = 1;
            MaxHoldMs = 2000;
            Order = 1;
            AutoBuildEnabled = false;
            AutoBuildWallKey = "q";
            AutoBuildFloorKey = "c";
            AutoBuildRoofKey = "x";
            AutoBuildRampKey = "v";
            AutoBuildClickKey = "LButton";
            AutoBuildDelayMs = 1;
            AutoBuildRepeatMs = 50;
            Language = "es";
            ServiceRequired = true;
            ServiceUrl = "https://star-macros-key.star-macros-nova.workers.dev";
            ServiceKey = "";
            LinkvertiseUrl = "";
            MonetizedUrl = "https://link-hub.net/6490294/Fut7ACJ0rn7A";
            AutoWebService = true;
            StartWithWindows = true;
        }

        public static MacroConfig Load()
        {
            MacroConfig c = new MacroConfig();
            c.Enabled = Ini.ReadBool("Enabled", true);
            c.OnlyFortnite = Ini.ReadBool("OnlyFortnite", true);
            c.TriggerKey = ValidToken(Ini.Read("TriggerKey", "e"), "e");
            c.SelectKey = ValidToken(Ini.Read("SelectKey", "p"), "p");
            c.PickKey = ValidToken(Ini.Read("PickKey", Ini.Read("PulseKey", "MButton")), "MButton");
            c.AutoPickaxeEnabled = Ini.ReadBool("AutoPickaxeEnabled", true);
            c.DelayMs = Clamp(Ini.ReadInt("DelayMs", 1), 1, 100, 1);
            c.PulseHoldMs = Clamp(Ini.ReadInt("HoldMs", 1), 0, 60000, 1);
            c.MaxHoldMs = Clamp(Ini.ReadInt("MaxHoldMs", 2000), 50, 60000, 2000);
            c.Order = Ini.ReadInt("Order", 1) == 2 ? 2 : 1;
            c.AutoBuildEnabled = Ini.ReadBool("AutoBuildEnabled", false);
            c.AutoBuildWallKey = ValidToken(Ini.Read("AutoBuildWallKey", "q"), "q");
            c.AutoBuildFloorKey = ValidToken(Ini.Read("AutoBuildFloorKey", "c"), "c");
            c.AutoBuildRoofKey = ValidToken(Ini.Read("AutoBuildRoofKey", "x"), "x");
            c.AutoBuildRampKey = ValidToken(Ini.Read("AutoBuildRampKey", "v"), "v");
            c.AutoBuildClickKey = ValidToken(Ini.Read("AutoBuildClickKey", "LButton"), "LButton");
            c.AutoBuildDelayMs = Clamp(Ini.ReadInt("AutoBuildDelayMs", 1), 1, 100, 1);
            c.AutoBuildRepeatMs = Clamp(Ini.ReadInt("AutoBuildRepeatMs", 50), 1, 60000, 50);
            c.Language = Ini.Read("Language", "es").Equals("en", StringComparison.OrdinalIgnoreCase) ? "en" : "es";
            c.ServiceRequired = Ini.ReadBool("ServiceRequired", true);
            c.ServiceUrl = TrimSlash(Ini.Read("ServiceUrl", "https://star-macros-key.star-macros-nova.workers.dev"));
            c.ServiceKey = Ini.Read("ServiceKey", "").Trim();
            c.LinkvertiseUrl = Ini.Read("LinkvertiseUrl", "").Trim();
            c.MonetizedUrl = Ini.Read("MonetizedUrl", "https://link-hub.net/6490294/Fut7ACJ0rn7A").Trim();
            c.AutoWebService = Ini.ReadBool("AutoWebService", true);
            c.StartWithWindows = Ini.ReadBool("StartWithWindows", true);
            return c;
        }

        public void Save()
        {
            Ini.Write("Enabled", Enabled ? "1" : "0");
            Ini.Write("OnlyFortnite", OnlyFortnite ? "1" : "0");
            Ini.Write("TriggerKey", TriggerKey);
            Ini.Write("SelectKey", SelectKey);
            Ini.Write("PickKey", PickKey);
            Ini.Write("AutoPickaxeEnabled", AutoPickaxeEnabled ? "1" : "0");
            Ini.Write("DelayMs", DelayMs.ToString());
            Ini.Write("HoldMs", PulseHoldMs.ToString());
            Ini.Write("MaxHoldMs", MaxHoldMs.ToString());
            Ini.Write("Order", Order.ToString());
            Ini.Write("SendMode", "SendInput");
            Ini.Write("AutoBuildEnabled", AutoBuildEnabled ? "1" : "0");
            Ini.Write("AutoBuildWallKey", AutoBuildWallKey);
            Ini.Write("AutoBuildFloorKey", AutoBuildFloorKey);
            Ini.Write("AutoBuildRoofKey", AutoBuildRoofKey);
            Ini.Write("AutoBuildRampKey", AutoBuildRampKey);
            Ini.Write("AutoBuildClickKey", AutoBuildClickKey);
            Ini.Write("AutoBuildDelayMs", AutoBuildDelayMs.ToString());
            Ini.Write("AutoBuildRepeatMs", AutoBuildRepeatMs.ToString());
            Ini.Write("Language", Language);
            Ini.Write("ServiceRequired", ServiceRequired ? "1" : "0");
            Ini.Write("ServiceUrl", ServiceUrl);
            Ini.Write("ServiceKey", ServiceKey);
            Ini.Write("LinkvertiseUrl", LinkvertiseUrl);
            Ini.Write("MonetizedUrl", MonetizedUrl);
            Ini.Write("AutoWebService", AutoWebService ? "1" : "0");
            Ini.Write("StartWithWindows", StartWithWindows ? "1" : "0");
        }

        private static string ValidToken(string token, string fallback)
        {
            string n = NativeInput.NormalizeToken(token);
            if (n == "") return fallback;
            if (n.Equals("none", StringComparison.OrdinalIgnoreCase)) return "none";
            if (!NativeInput.IsMouseToken(n) && NativeInput.VkFromName(n) <= 0) return fallback;
            return n;
        }

        private static int Clamp(int value, int min, int max, int fallback)
        {
            if (value < min || value > max) return fallback;
            return value;
        }

        private static string TrimSlash(string value)
        {
            return (value ?? "").Trim().TrimEnd('/');
        }
    }
}
