// Authored doubles for conflict detection; no BepInEx/Unity runtime is loaded.
using System;
using System.Collections.Generic;

namespace BepInEx.Configuration
{
    public sealed class ConfigEntry<T>
    {
        private T value;
        public int Reads;
        public event EventHandler SettingChanged;
        public int Subscribers => SettingChanged?.GetInvocationList().Length ?? 0;
        public T Value { get { Reads++; return value; } set { this.value = value; SettingChanged?.Invoke(this, EventArgs.Empty); } }
    }
    public sealed class ConfigDefinition { public ConfigDefinition(string section, string key) { } }
    public sealed class ConfigFile
    {
        public ConfigEntry<bool> Entry;
        public bool TryGetEntry(ConfigDefinition _, out ConfigEntry<bool> entry) { entry = Entry; return entry != null; }
    }
}
namespace BepInEx.Logging
{
    public sealed class ManualLogSource
    {
        public int Warnings, Infos;
        public void LogWarning(object _) => Warnings++;
        public void LogInfo(object _) => Infos++;
    }
}
namespace BepInEx.Bootstrap
{
    public sealed class PluginInfo
    {
        public sealed class Plugin { public readonly Configuration.ConfigFile Config = new Configuration.ConfigFile(); }
        public sealed class Info { public string Name; }
        public readonly Plugin Instance = new Plugin();
        public readonly Info Metadata = new Info();
        public PluginInfo(string name, Configuration.ConfigEntry<bool> entry) { Metadata.Name = name; Instance.Config.Entry = entry; }
    }
    public static class Chainloader { public static readonly Dictionary<string, PluginInfo> PluginInfos = new Dictionary<string, PluginInfo>(); }
}
