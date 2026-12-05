using System;
using System.Collections.Generic;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;

namespace IndependentOmniSprint;

internal sealed class ConflictGuard : IDisposable
{
    private sealed class Other { internal string Name; internal ConfigEntry<bool> Entry; internal bool Inverted; }
    private readonly List<Other> others = new List<Other>();
    private readonly ManualLogSource log;
    private bool previouslyBlocked;
    private bool dirty = true;
    private string activeName;
    internal ConflictGuard(ManualLogSource logger)
    {
        log = logger;
        Add("revor.SprintImprovements", "General", "Enabled");
        Add("com.score.AutoSprint", "General", "Enable Mod");
        Add("com.johnedwa.RTAutoSprintEx", "3) Misc", "DisabledAutoSprinting", true);
        Add("local.ror2.alwaysautosprint", "General", "Enabled");
        Add("modwright.qualityofror2", "Movement", "AutoSprint");
    }
    private void Add(string guid, string section, string key, bool inverted = false)
    {
        if (!Chainloader.PluginInfos.TryGetValue(guid, out var info)) return;
        info.Instance.Config.TryGetEntry(new ConfigDefinition(section, key), out ConfigEntry<bool> entry);
        others.Add(new Other { Name = info.Metadata.Name, Entry = entry, Inverted = inverted });
        if (entry != null) entry.SettingChanged += Changed;
    }
    private void Changed(object sender, EventArgs args) => dirty = true;
    internal bool Blocked()
    {
        // Config changes invalidate the result; normal input polls only read a cached flag.
        if (dirty)
        {
            dirty = false;
            activeName = null;
            foreach (var other in others)
            {
                if (other.Entry != null && other.Entry.Value == other.Inverted) continue;
                activeName = other.Name;
                break;
            }
        }
        bool blocked = activeName != null;
        if (blocked && !previouslyBlocked)
            log.LogWarning("Built-in autorun paused because another autorun controller is active: " + activeName + ". Disable its autorun feature or remove that mod. Omnidirectional input remains independent.");
        else if (!blocked && previouslyBlocked)
            log.LogInfo("Conflicting autorun disabled; built-in autorun can control input now.");
        previouslyBlocked = blocked;
        return blocked;
    }
    public void Dispose()
    {
        foreach (var other in others)
            if (other.Entry != null) other.Entry.SettingChanged -= Changed;
        others.Clear();
    }
}
