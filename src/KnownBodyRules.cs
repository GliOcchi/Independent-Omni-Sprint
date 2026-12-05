using System.Reflection;
using BepInEx.Bootstrap;
using RoR2;

namespace IndependentOmniSprint;

internal static class KnownBodyRules
{
    private static BodyIndex enforcer = BodyIndex.None;
    private static BuffIndex shield = BuffIndex.None, energyShield = BuffIndex.None;
    private static BuffIndex watch = BuffIndex.None;

    internal static void Initialize()
    {
        enforcer = BodyCatalog.FindBodyIndex("EnforcerBody");
        watch = BuffCatalog.FindBuffIndex("BuffWatchMetronome");
        if (watch == BuffIndex.None)
        {
            foreach (var info in Chainloader.PluginInfos.Values)
            {
                if (info.Metadata.Name != "Starstorm2" && info.Metadata.Name != "Starstorm 2") continue;
                try { watch = ReadBuff(info.Instance.GetType().Assembly.GetType("SS2.SS2Content+Buffs"), "BuffWatchMetronome"); }
                catch (System.Exception exception) { Plugin.ReportCompatibilityWarning("Watch Metronome metadata unavailable: " + exception.Message); }
            }
        }
        if (!Chainloader.PluginInfos.TryGetValue("com.EnforcerGang.Enforcer", out var plugin)) return;
        try
        {
            var type = plugin.Instance.GetType().Assembly.GetType("Modules.Buffs");
            shield = ReadBuff(type, "protectAndServeBuff");
            energyShield = ReadBuff(type, "energyShieldBuff");
        }
        catch (System.Exception exception) { Plugin.ReportCompatibilityWarning("Enforcer shield adapter unavailable: " + exception.Message); }
    }
    private static BuffIndex ReadBuff(System.Type type, string field)
    {
        var definition = type?.GetField(field, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null) as BuffDef;
        return definition ? definition.buffIndex : BuffIndex.None;
    }
    internal static bool EnforcerShieldActive(CharacterBody body) =>
        enforcer != BodyIndex.None && body.bodyIndex == enforcer &&
        ((shield != BuffIndex.None && body.HasBuff(shield)) || (energyShield != BuffIndex.None && body.HasBuff(energyShield)));
    internal static bool WatchActive(CharacterBody body) => watch != BuffIndex.None && body.HasBuff(watch);
}
