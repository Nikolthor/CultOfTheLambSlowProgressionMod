// Copied from BepInEx.ConfigurationManager v19.1 (ConfigurationManagerAttributes.cs, the template the plugin's readme asks
// plugins to copy). ConfigurationManager finds it by class and field names, so it must not be renamed. Without the
// ConfigurationManager plugin installed the tags are simply ignored: the mod does not depend on it.
#pragma warning disable 0169, 0414, 0649
namespace CotlMods.SlowProgression
{
    /// <summary>How a setting is shown in the ConfigurationManager window (F1). Null fields keep the default.</summary>
    internal sealed class ConfigurationManagerAttributes
    {
        public bool? ShowRangeAsPercent;
        public System.Action<BepInEx.Configuration.ConfigEntryBase> CustomDrawer;
        public CustomHotkeyDrawerFunc CustomHotkeyDrawer;
        public delegate void CustomHotkeyDrawerFunc(BepInEx.Configuration.ConfigEntryBase setting, ref bool isCurrentlyAcceptingInput);
        public bool? Browsable;
        public string Category;
        public object DefaultValue;
        public bool? HideDefaultButton;
        public bool? HideSettingName;
        public string Description;
        public string DispName;
        public int? Order;
        public bool? ReadOnly;
        public bool? IsAdvanced;
        public System.Func<object, string> ObjToStr;
        public System.Func<string, object> StrToObj;
    }
}
