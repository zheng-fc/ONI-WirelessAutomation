using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace PairedWirelessSignal
{
    /// <summary>
    /// ONI 官方标准本地化字符串树（默认英文），支持通过 translations/*.po 自动覆盖加载简中及其他语言。
    /// </summary>
    public static class STRINGS
    {
        public static class BUILDINGS
        {
            public static class PREFABS
            {
                public static class PAIREDWIRELESSSENDER
                {
                    public static LocString NAME = "<link=\"PAIREDWIRELESSSENDER\">Wireless Signal Sender</link>";

                    public static LocString DESC =
                        "A compact wireless transmitter that forwards its automation signal remotely to its paired receiver on the same planet.";

                    public static LocString EFFECT =
                        "Transmits automation signals wirelessly with zero latency to a paired Wireless Signal Receiver on the same planet — no long automation wire runs needed.\n\nRequires no power and can be built anywhere on a planet without blocking other buildings. Cannot transmit across asteroids or inside rocket interiors.";

                    public static LocString LOGIC_PORT = "Wireless Signal Input";
                    public static LocString LOGIC_PORT_ACTIVE = "<b>Green Signal</b>: Sends a Green Signal wirelessly to the paired receiver";
                    public static LocString LOGIC_PORT_INACTIVE = "<b>Red Signal</b>: Sends a Red Signal wirelessly to the paired receiver";
                    public static LocString DEFAULT_NAME_FORMAT = "Wireless Sender #{0}";
                }

                public static class PAIREDWIRELESSRECEIVER
                {
                    public static LocString NAME = "<link=\"PAIREDWIRELESSRECEIVER\">Wireless Signal Receiver</link>";

                    public static LocString DESC =
                        "A compact wireless receiver that outputs the automation signal from its paired transmitter on the same planet.";

                    public static LocString EFFECT =
                        "Receives automation signals wirelessly with zero latency from a paired Wireless Signal Sender on the same planet — no long automation wire runs needed.\n\nOutputs a Red Signal whenever unpaired or when its paired sender is deconstructed. Cannot receive signals across asteroids or inside rocket interiors.";

                    public static LocString LOGIC_PORT = "Wireless Signal Output";
                    public static LocString LOGIC_PORT_ACTIVE = "<b>Green Signal</b>: Receiving a Green Signal wirelessly from the paired sender";
                    public static LocString LOGIC_PORT_INACTIVE = "<b>Red Signal</b>: Receiving a Red Signal or currently unpaired";
                    public static LocString DEFAULT_NAME_FORMAT = "Wireless Receiver #{0}";
                }
            }
        }

        public static class BUILDING
        {
            public static class STATUSITEMS
            {
                public static class PAIREDWIRELESS_UNPAIRED
                {
                    public static LocString NAME = "Unpaired";

                    public static LocString TOOLTIP =
                        "This wireless node is not paired yet.\nSelect an available partner on this planet in the side screen to establish a wireless link.";
                }

                public static class PAIREDWIRELESS_PAIRED
                {
                    public static LocString NAME = "Paired: {Target} ({Signal})";

                    public static LocString TOOLTIP =
                        "Wirelessly linked with <b>{Target}</b> on this planet.\nCurrent signal: <b>{Signal}</b>.";
                }

                public static class PAIREDWIRELESS_ROCKET_UNSUPPORTED
                {
                    public static LocString NAME = "Rocket Interior Unsupported";

                    public static LocString TOOLTIP =
                        "Wireless automation only functions within the same planet and cannot operate inside rocket interiors.";
                }
            }
        }

        public static class UI
        {
            public static class UISIDESCREENS
            {
                public static class PAIRED_WIRELESS
                {
                    public static LocString TITLE = "Wireless Automation Pairing";
                    public static LocString HEADER_SENDER = "Select a Wireless Receiver (Same Planet)";
                    public static LocString HEADER_RECEIVER = "Select a Wireless Sender (Same Planet)";
                    public static LocString STATUS_UNPAIRED = "Status: Unpaired — Click an available target below";
                    public static LocString STATUS_PAIRED = "Paired: {0} ({1})";
                    public static LocString STATUS_ROCKET_UNSUPPORTED = "Planet-only: Not supported inside rocket interiors.";
                    public static LocString CANNOT_BUILD_IN_ROCKET = "Cannot be built inside a Rocket Interior";
                    public static LocString SIGNAL_GREEN = "Green";
                    public static LocString SIGNAL_RED = "Red";
                    public static LocString BUTTON_LOCATE = "Locate Partner";
                    public static LocString BUTTON_UNPAIR = "Unpair";
                    public static LocString ROW_PAIRED = "Paired ({0})";
                    public static LocString ROW_AVAILABLE = "Available";
                    public static LocString ROW_UNPAIR_FIRST = "Free (Unpair first)";
                    public static LocString ROW_OCCUPIED = "Occupied: {0}";
                    public static LocString NO_TARGETS_SENDER = "No Wireless Signal Receivers built on this planet yet.";
                    public static LocString NO_TARGETS_RECEIVER = "No Wireless Signal Senders built on this planet yet.";
                }
            }
        }

        private static bool registered;
        private static string loadedPoPath;

        public static void RegisterAndLoadTranslations(string modDir)
        {
            if (!registered)
            {
                registered = true;
                Localization.RegisterForTranslation(typeof(STRINGS));
                RewriteStrings(typeof(STRINGS), null);
                SyncGlobalBuildingStrings();
            }

            string resolvedModDir = !string.IsNullOrEmpty(modDir)
                ? modDir
                : Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);

            Localization.Locale locale = Localization.GetLocale();
            if (locale != null && !string.IsNullOrEmpty(resolvedModDir))
            {
                string translationsDir = Path.Combine(resolvedModDir, "translations");
                string poPath = null;

                if (!string.IsNullOrEmpty(locale.Code))
                {
                    string exactPath = Path.Combine(translationsDir, locale.Code + ".po");
                    if (File.Exists(exactPath))
                    {
                        poPath = exactPath;
                    }
                }

                if (poPath == null
                    && (locale.Lang == Localization.Language.Chinese
                        || (!string.IsNullOrEmpty(locale.Code)
                            && locale.Code.StartsWith("zh", StringComparison.OrdinalIgnoreCase))))
                {
                    string zhFallback = Path.Combine(translationsDir, "zh.po");
                    if (File.Exists(zhFallback))
                    {
                        poPath = zhFallback;
                    }
                }

                if (poPath != null && !string.Equals(loadedPoPath, poPath, StringComparison.OrdinalIgnoreCase))
                {
                    Dictionary<string, string> loadedStrings = Localization.LoadStringsFile(poPath, false);
                    if (loadedStrings != null && loadedStrings.Count > 0)
                    {
                        Localization.OverloadStrings(loadedStrings);
                        RewriteStrings(typeof(STRINGS), loadedStrings);
                        SyncGlobalBuildingStrings();
                        loadedPoPath = poPath;
                        Debug.Log($"[PairedWirelessSignal] Loaded {loadedStrings.Count} translations from {poPath}");
                        return;
                    }
                }
            }

            SyncGlobalBuildingStrings();
        }

        private static void RewriteStrings(Type type, Dictionary<string, string> loadedStrings)
        {
            string nsPrefix = typeof(STRINGS).Namespace + ".";

            foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (field.FieldType != typeof(LocString))
                {
                    continue;
                }

                LocString loc = field.GetValue(null) as LocString;
                if (loc == null || !loc.key.IsValid())
                {
                    continue;
                }

                string keyString = loc.key.String;
                if (loadedStrings != null)
                {
                    if (loadedStrings.TryGetValue(keyString, out string translated))
                    {
                        loc = new LocString(translated, keyString);
                        field.SetValue(null, loc);
                    }
                    else if (!keyString.StartsWith(nsPrefix, StringComparison.Ordinal)
                        && loadedStrings.TryGetValue(nsPrefix + keyString, out translated))
                    {
                        loc = new LocString(translated, keyString);
                        field.SetValue(null, loc);
                    }
                }

                Strings.Add(keyString, loc.text);
            }

            foreach (Type nested in type.GetNestedTypes(BindingFlags.Public | BindingFlags.Static))
            {
                RewriteStrings(nested, loadedStrings);
            }
        }

        private static void SyncGlobalBuildingStrings()
        {
            SyncBuilding(
                WirelessSenderConfig.ID,
                BUILDINGS.PREFABS.PAIREDWIRELESSSENDER.NAME.text,
                BUILDINGS.PREFABS.PAIREDWIRELESSSENDER.DESC.text,
                BUILDINGS.PREFABS.PAIREDWIRELESSSENDER.EFFECT.text);

            SyncBuilding(
                WirelessReceiverConfig.ID,
                BUILDINGS.PREFABS.PAIREDWIRELESSRECEIVER.NAME.text,
                BUILDINGS.PREFABS.PAIREDWIRELESSRECEIVER.DESC.text,
                BUILDINGS.PREFABS.PAIREDWIRELESSRECEIVER.EFFECT.text);
        }

        private static void SyncBuilding(string id, string name, string desc, string effect)
        {
            string upperId = id.ToUpperInvariant();
            Strings.Add($"STRINGS.BUILDINGS.PREFABS.{upperId}.NAME", name);
            Strings.Add($"STRINGS.BUILDINGS.PREFABS.{upperId}.DESC", desc);
            Strings.Add($"STRINGS.BUILDINGS.PREFABS.{upperId}.EFFECT", effect);
        }
    }
}
