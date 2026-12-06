namespace XyronEPulseNative
{
    internal sealed class MacroConfig
    {
        public bool Enabled;
        public bool OnlyFortnite;
        public string TriggerKey;
        public string SelectKey;
        public string PickKey;
        public int DelayMs;
        public int PulseHoldMs;
        public int MaxHoldMs;
        public int Order;

        public MacroConfig()
        {
            Enabled = true;
            OnlyFortnite = true;
            TriggerKey = "e";
            SelectKey = "p";
            PickKey = "MButton";
            DelayMs = 1;
            PulseHoldMs = 1;
            MaxHoldMs = 2000;
            Order = 1;
        }

        public static MacroConfig Load()
        {
            MacroConfig c = new MacroConfig();
            c.Enabled = Ini.ReadBool("Enabled", true);
            c.OnlyFortnite = Ini.ReadBool("OnlyFortnite", true);
            c.TriggerKey = ValidToken(Ini.Read("TriggerKey", "e"), "e");
            c.SelectKey = ValidToken(Ini.Read("SelectKey", "p"), "p");
            c.PickKey = ValidToken(Ini.Read("PickKey", Ini.Read("PulseKey", "MButton")), "MButton");
            c.DelayMs = Clamp(Ini.ReadInt("DelayMs", 1), 0, 60000, 1);
            c.PulseHoldMs = Clamp(Ini.ReadInt("HoldMs", 1), 0, 60000, 1);
            c.MaxHoldMs = Clamp(Ini.ReadInt("MaxHoldMs", 2000), 50, 60000, 2000);
            c.Order = Ini.ReadInt("Order", 1) == 2 ? 2 : 1;
            return c;
        }

        public void Save()
        {
            Ini.Write("Enabled", Enabled ? "1" : "0");
            Ini.Write("OnlyFortnite", OnlyFortnite ? "1" : "0");
            Ini.Write("TriggerKey", TriggerKey);
            Ini.Write("SelectKey", SelectKey);
            Ini.Write("PickKey", PickKey);
            Ini.Write("DelayMs", DelayMs.ToString());
            Ini.Write("HoldMs", PulseHoldMs.ToString());
            Ini.Write("MaxHoldMs", MaxHoldMs.ToString());
            Ini.Write("Order", Order.ToString());
            Ini.Write("SendMode", "SendInput");
        }

        private static string ValidToken(string token, string fallback)
        {
            string n = NativeInput.NormalizeToken(token);
            if (n == "") return fallback;
            if (!NativeInput.IsMouseToken(n) && NativeInput.VkFromName(n) <= 0) return fallback;
            return n;
        }

        private static int Clamp(int value, int min, int max, int fallback)
        {
            if (value < min || value > max) return fallback;
            return value;
        }
    }
}
