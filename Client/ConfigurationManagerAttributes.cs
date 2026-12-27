namespace MoreCheckmarks
{
    /// <summary>
    /// Tells the F12 menu how to show a setting. The menu finds this class and its fields by name, so mods
    /// carry their own copy. From the ConfigurationManager project, with only the fields used here.
    /// </summary>
    internal sealed class ConfigurationManagerAttributes
    {
        /// <summary>Hidden until "Advanced settings" is ticked.</summary>
        public bool? IsAdvanced;

        /// <summary>A higher number is higher up in its section.</summary>
        public int? Order;
    }
}
