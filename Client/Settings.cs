using System;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP.Configuration;
using MoreCheckmarks.Game;
using MoreCheckmarks.Rules;
using UnityEngine;

namespace MoreCheckmarks
{
    /// <summary>
    /// The settings of the F12 menu. They are read for every item drawn, so every value is cached here and
    /// read again only when a setting changes.
    /// </summary>
    internal static class Settings
    {
        private const string Look = "1. Look";
        private const string Counts = "2. What counts";
        private const string Uses = "3. Uses";
        private const string Advanced = "4. Advanced";

        private static ConfigEntry<MarkStyle> _style;
        private static ConfigEntry<TooltipMode> _tooltip;
        private static ConfigEntry<KeyboardShortcut> _detailsKey;
        private static ConfigEntry<KeyboardShortcut> _pageKey;
        private static ConfigEntry<LookAhead> _lookAhead;
        private static ConfigEntry<FirMode> _fir;
        private static ConfigEntry<UseMode> _quests;
        private static ConfigEntry<UseMode> _hideout;
        private static ConfigEntry<UseMode> _wishlist;
        private static ConfigEntry<UseMode> _crafts;
        private static ConfigEntry<UseMode> _barters;
        private static ConfigEntry<WhichWins> _whichWins;
        private static ConfigEntry<bool> _debugLog;

        // Both are indexed by MarkColor.
        private static readonly ConfigEntry<Color>[] ColorEntries =
            new ConfigEntry<Color>[Enum.GetValues<MarkColor>().Length];
        private static readonly Color[] Colors = new Color[ColorEntries.Length];

        private static KeyCode _mainKey;
        private static KeyCode[] _modifiers = Array.Empty<KeyCode>();
        private static KeyCode _pageMainKey;
        private static KeyCode[] _pageModifiers = Array.Empty<KeyCode>();

        /// <summary>Counts down while binding, so that the menu keeps the order of binding.</summary>
        private static int _order = 100;

        /// <summary>A new instance after every change. Never write to it.</summary>
        public static RuleSettings Rules { get; private set; } = new RuleSettings();

        public static bool DebugLog { get; private set; }

        /// <summary>
        /// A setting has changed and the values here are up to date. Comes on the thread that set the value, which
        /// need not be the main thread.
        /// </summary>
        public static event Action Changed;

        public static Color ColorOf(MarkColor c) => Colors[(int)c];

        /// <summary>
        /// Not KeyboardShortcut.IsPressed, which says no as soon as any other key is down. Call on the main
        /// thread only.
        /// </summary>
        public static bool DetailsKeyHeld()
        {
            return _mainKey != KeyCode.None && UnityInput.Current.GetKey(_mainKey) && AreHeld(_modifiers);
        }

        /// <summary>Whether the key of the item page went down in this frame. Call on the main thread only.</summary>
        public static bool PageKeyPressed() =>
            _pageMainKey != KeyCode.None && UnityInput.Current.GetKeyDown(_pageMainKey) && AreHeld(_pageModifiers);

        private static bool AreHeld(KeyCode[] keys)
        {
            foreach (var key in keys)
            {
                if (!UnityInput.Current.GetKey(key)) return false;
            }

            return true;
        }

        public static void Bind(ConfigFile file)
        {
            var d = new RuleSettings();

            _style = Add(file, Look, "Checkmarks show", d.Style,
                "\"When you need it\" colours a checkmark by whether you need the item now or later. " +
                "\"Why, then when\" colours it by quest or hideout, solid for now and outline for later.");
            _tooltip = Add(file, Look, "Tooltip", d.Tooltip,
                "How much the tooltip of a checkmark lists. " +
                "\"Clean\" shows the full list only while you hold the details key.");
            _detailsKey = Add(file, Look, "Details key", new KeyboardShortcut(KeyCode.LeftAlt),
                "Hold this key over any item to see everything it is used for.");
            if (!IsUsable(_detailsKey.Value)) _detailsKey.Value = (KeyboardShortcut)_detailsKey.DefaultValue;

            _pageKey = Add(file, Look, "Item page key", new KeyboardShortcut(KeyCode.J),
                "Press this key over any item to open a page with everything about it: quests and the way to them, " +
                "crafts, barters and how to get it. It is also in the right-click menu as \"Details\".");
            if (!IsUsable(_pageKey.Value)) _pageKey.Value = (KeyboardShortcut)_pageKey.DefaultValue;

            _lookAhead = Add(file, Counts, "Look ahead", d.LookAhead,
                "\"Now and later\" also counts quests and hideout levels you cannot work on yet. " +
                "\"Now only\" leaves them out, and also crafts above the level of your hideout area and barters " +
                "above your loyalty level with the trader.");
            _fir = Add(file, Counts, "Found in raid", d.Fir,
                "\"Follow each need\" counts only found-in-raid items where a need asks for them. " +
                "\"Ignore\" counts every copy.");

            _quests = Add(file, Uses, "Quests", d.Quests,
                "What quests give an item. " +
                "\"Tooltip only\" lists them without a checkmark or a \"would do\" outline. " +
                "\"Off\" and \"Tooltip only\" also hide the game's own checkmark on special quest items and on " +
                "weapons that fit a quest.");
            _hideout = Add(file, Uses, "Hideout", d.Hideout,
                "What hideout upgrades give an item. \"Tooltip only\" lists them without a checkmark.");
            _wishlist = Add(file, Uses, "Wishlist", d.Wishlist,
                "What your wishlist gives an item. \"Tooltip only\" lists it without a checkmark.");
            _crafts = Add(file, Uses, "Crafts", d.Crafts,
                "What hideout crafts give an item. " +
                "\"Tooltip only\" gives no checkmark: hold the details key over the item to see them.");
            _barters = Add(file, Uses, "Barters", d.Barters,
                "What trader barters give an item. " +
                "\"Tooltip only\" gives no checkmark: hold the details key over the item to see them.");

            _whichWins = Add(file, Advanced, "Which wins", d.WhichWins,
                "Which use decides the checkmark of an item with several.", true);
            AddColor(file, MarkColor.Now, "Now colour", 0xFFB52E,
                "Items you need now, with \"When you need it\". In both styles also the \"would do\" outline: " +
                "items that would do for a quest that takes any of several.");
            AddColor(file, MarkColor.Later, "Later colour", 0x93A3B1,
                "Items you need later, with \"When you need it\".");
            AddColor(file, MarkColor.Enough, "Enough colour", 0x5FD35F, "Items you already have enough of.");
            AddColor(file, MarkColor.Wishlist, "Wishlist colour", 0x4FC3FF, "Items on your wishlist.");
            AddColor(file, MarkColor.Quest, "Quest colour", 0xFFD83D,
                "Items for a quest, with \"Why, then when\".");
            AddColor(file, MarkColor.Hideout, "Hideout colour", 0xFF6F61,
                "Items for the hideout, with \"Why, then when\".");
            AddColor(file, MarkColor.Craft, "Craft colour", 0x00FFFF, "Items used only in crafts.");
            AddColor(file, MarkColor.Barter, "Barter colour", 0xFF00FF, "Items used only in barters.");
            AddColor(file, MarkColor.FoundInRaid, "Found in raid colour", 0xE8E8E8,
                "Found-in-raid items that you do not need.");
            _debugLog = Add(file, Advanced, "Debug log", false,
                "Write what the mod is doing to the BepInEx log, to help find a problem.", true);

            Read();
            file.SettingChanged += OnSettingChanged;
        }

        private static ConfigEntry<T> Add<T>(ConfigFile file, string section, string key, T value,
            string description, bool advanced = false) =>
            file.Bind(section, key, value, new ConfigDescription(description, null,
                new ConfigurationManagerAttributes { IsAdvanced = advanced, Order = _order-- }));

        private static void AddColor(ConfigFile file, MarkColor color, string key, int rgb, string description)
        {
            var value = new Color((rgb >> 16) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
            ColorEntries[(int)color] = Add(file, Advanced, key, value, description, true);
        }

        /// <summary>
        /// A text in the config file that is no key is read as an empty shortcut. A key that was taken away on
        /// purpose is read as "None", and stays that way.
        /// </summary>
        private static bool IsUsable(KeyboardShortcut key) =>
            key.Serialize().Length > 0 && Enum.IsDefined(key.MainKey) && key.Modifiers.All(Enum.IsDefined);

        /// <summary>The config file also takes a number for a choice, so it can hold one that does not exist.</summary>
        private static T Choice<T>(ConfigEntry<T> entry) where T : struct, Enum =>
            Enum.IsDefined(entry.Value) ? entry.Value : (T)entry.DefaultValue;

        /// <summary>The colour as a text tag takes it. Not with the game's own method: see Changed for the thread.</summary>
        private static string TagOf(MarkColor color)
        {
            var c = ColorOf(color);
            return "#" + Part(c.r) + Part(c.g) + Part(c.b);

            string Part(float share) => ((int)Math.Round(Math.Clamp(share, 0f, 1f) * 255)).ToString("X2");
        }

        private static void Read()
        {
            for (var i = 0; i < Colors.Length; i++) Colors[i] = ColorEntries[i].Value;

            Rules = new RuleSettings
            {
                Style = Choice(_style),
                Tooltip = Choice(_tooltip),
                LookAhead = Choice(_lookAhead),
                Fir = Choice(_fir),
                WhichWins = Choice(_whichWins),
                Quests = Choice(_quests),
                Hideout = Choice(_hideout),
                Wishlist = Choice(_wishlist),
                Crafts = Choice(_crafts),
                Barters = Choice(_barters),
                NowColor = TagOf(MarkColor.Now),
                LaterColor = TagOf(MarkColor.Later),
                EnoughColor = TagOf(MarkColor.Enough)
            };

            var shortcut = _detailsKey.Value;
            _mainKey = shortcut.MainKey;
            _modifiers = shortcut.Modifiers.ToArray();
            shortcut = _pageKey.Value;
            _pageMainKey = shortcut.MainKey;
            _pageModifiers = shortcut.Modifiers.ToArray();
            DebugLog = _debugLog.Value;
        }

        private static void OnSettingChanged(object sender, SettingChangedEventArgs e)
        {
            Read();

            // A colour changes with every step of its slider, and can be seen on the screen.
            if (DebugLog && e.ChangedSetting.SettingType != typeof(Color))
            {
                var r = Rules;
                Plugin.LogSource.LogInfo(
                    $"Setting {e.ChangedSetting.Definition.Key} is now {e.ChangedSetting.GetSerializedValue()}. " +
                    $"Rules: Style={r.Style}, Tooltip={r.Tooltip}, LookAhead={r.LookAhead}, Fir={r.Fir}, " +
                    $"WhichWins={r.WhichWins}, Quests={r.Quests}, Hideout={r.Hideout}, Wishlist={r.Wishlist}, " +
                    $"Crafts={r.Crafts}, Barters={r.Barters}");
            }

            var changed = Changed;
            if (changed == null) return;

            foreach (var subscriber in changed.GetInvocationList())
            {
                try
                {
                    ((Action)subscriber)();
                }
                catch (Exception ex)
                {
                    Tracker.LogOnce("Could not use a changed setting", ex);
                }
            }
        }
    }
}
