using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;

namespace CotlMods.SlowProgression
{
    /// <summary>
    /// The optional F1 window (BepInEx.ConfigurationManager; p1xel8ted's version has the same GUID and property): is it open?
    /// PriceTables asks, so that a half-typed table is not used.
    /// </summary>
    internal static class SettingsWindow
    {
        private const string WindowGuid = "com.bepis.bepinex.configurationmanager";
        private static bool _looked;
        private static Func<bool> _isOpen;

        /// <summary>Never throws. false also when no such window is installed.</summary>
        internal static bool IsOpen()
        {
            try
            {
                if (!_looked)
                {
                    _looked = true;  // first asked from Update: every plugin is loaded by then
                    if (Chainloader.PluginInfos.TryGetValue(WindowGuid, out PluginInfo info) && info.Instance != null)
                    {
                        MethodInfo getter = info.Instance.GetType().GetProperty("DisplayingWindow")?.GetGetMethod();
                        if (getter != null) _isOpen = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), info.Instance, getter);
                        else Plugin.Log.LogWarning("settings window: DisplayingWindow not found; a table counts while it is being typed");
                    }
                }
                return _isOpen != null && _isOpen();
            }
            catch (Exception e)
            {
                _isOpen = null;
                Plugin.Log.LogWarning($"settings window: cannot tell if it is open ({e.GetType().Name}); a table counts while it is being typed");
                return false;
            }
        }
    }
}
