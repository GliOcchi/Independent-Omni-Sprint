using System;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;

namespace IndependentOmniSprint;

internal static class OptionsMenu
{
    // Optional startup-only reflection keeps Risk Of Options out of runtime dependencies.
    internal static void Register(SprintSettings settings, ManualLogSource log, ConfigEntryBase[] entries = null)
    {
        if (!Chainloader.PluginInfos.TryGetValue("com.rune580.riskofoptions", out var plugin)) return;
        try
        {
            var assembly = plugin.Instance.GetType().Assembly;
            var manager = assembly.GetType("RiskOfOptions.ModSettingsManager", true);
            var add = manager.GetMethods(BindingFlags.Static | BindingFlags.Public).Single(m => m.Name == "AddOption" && m.GetParameters().Length == 3);
            manager.GetMethod("SetModDescription", new[] { typeof(string), typeof(string), typeof(string) })?.Invoke(null,
                new object[] { "Omnidirectional sprint and skill-aware autorun: Automatic, Toggle, Hold or Vanilla. Chrono teleport stays manual by default.", Plugin.Guid, Plugin.Name });
            foreach (ConfigEntryBase entry in entries ?? settings.Entries)
            {
                string option = entry.SettingType == typeof(bool) ? "CheckBoxOption" :
                    entry.SettingType.IsEnum ? "ChoiceOption" : entry.SettingType == typeof(float) ? "FloatFieldOption" : "StringInputFieldOption";
                var type = assembly.GetType("RiskOfOptions.Options." + option, true);
                var constructor = type.GetConstructors().First(c => c.GetParameters().Length == 1 && c.GetParameters()[0].ParameterType.IsInstanceOfType(entry));
                var value = constructor.Invoke(new object[] { entry });
                add.Invoke(null, new[] { value, Plugin.Guid, Plugin.Name });
            }
            log.LogInfo("Risk Of Options menu registered.");
        }
        catch (Exception exception) { log.LogWarning("Options menu unavailable; configuration file remains usable. " + exception); }
    }
}
