using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using BepInEx.Logging;

namespace IndependentOmniSprint;

public enum SurvivorSprintMode { Inherit, Automatic, Toggle, Hold, Vanilla }

internal sealed class SprintSettings
{
    internal readonly ConfigEntry<bool> Enabled, Omnidirectional, ChronoManual;
    internal readonly ConfigEntry<bool> ToggleStartsOn, RememberToggle, AllowManualSkillCancel;
    internal readonly ConfigEntry<SprintMode> Mode;
    internal readonly ConfigEntry<float> ResumeDelay, MinimumMovement;
    internal readonly ConfigEntry<string> BodyModes, BlockedStates;
    internal readonly ConfigEntry<bool> Diagnostics;
    internal readonly ConfigEntryBase[] Entries;
    internal int Revision { get; private set; }
    internal float MinimumMovementSquared { get; private set; }
    internal bool DirectionEnabled { get; private set; }
    internal Dictionary<string, SprintMode> Overrides { get; private set; }
    internal string[] BlockRules { get; private set; }
    private readonly Dictionary<string, ConfigEntry<SurvivorSprintMode>> survivorModes = new Dictionary<string, ConfigEntry<SurvivorSprintMode>>(StringComparer.Ordinal);
    private readonly ManualLogSource log;
    private readonly ConfigFile file;

    internal SprintSettings(ConfigFile config, ManualLogSource logger)
    {
        log = logger;
        file = config;
        Enabled = config.Bind("General", "Enabled", true, "Enable this plugin. Off leaves native input and direction checks unchanged.");
        Omnidirectional = config.Bind("Movement", "Omnidirectional", true, "Allow sprint in every direction. Independent of the autorun mode.");
        Mode = config.Bind("Autorun", "Mode", SprintMode.Automatic, "Automatic: run when safe, hold sprint to walk. Toggle: press to switch intent. Hold: hold to run. Vanilla: native controls.");
        ResumeDelay = config.Bind("Autorun", "ResumeDelay", 0.15f, new ConfigDescription("Seconds to wait after a blocking skill/state ends.", new AcceptableValueRange<float>(0f, 2f)));
        MinimumMovement = config.Bind("Autorun", "MinimumMovement", 0.55f, new ConfigDescription("Movement magnitude required to request sprint. Supports analog input; native movement thresholds still apply.", new AcceptableValueRange<float>(0.05f, 1f)));
        ToggleStartsOn = config.Bind("Autorun", "ToggleStartsOn", false, "Initial intent when entering Toggle mode.");
        RememberToggle = config.Bind("Autorun", "RememberToggleAcrossBodies", true, "Keep toggle intent across respawns/body changes while the same player controller persists.");
        AllowManualSkillCancel = config.Bind("Skills", "AllowManualSprintCancel", true, "In Toggle/Hold mode only, an actual sprint-key press can cancel a scope or sprint-cancelable skill, as native input can. Automatic recovery never does this.");
        ChronoManual = config.Bind("Compatibility", "ChronoManualSprint", true, "Keep Chrono Legionnaire teleport on native manual sprint controls. Explicit BodyModeOverrides take priority.");
        BodyModes = config.Bind("Compatibility", "BodyModeOverrides", "", "Comma-separated prefab=mode entries, e.g. RA2ChronoBody=Vanilla,HunkBody=Hold. Modes: Automatic, Toggle, Hold, Vanilla. Exact prefab names; case sensitive.");
        BlockedStates = config.Bind("Compatibility", "BlockedStates", "", "Extra states that must not receive automatic sprint. Comma-separated full type names; suffix * matches a type-name prefix. No skill flags are edited.");
        Diagnostics = config.Bind("Diagnostics", "LogBodySetup", false, "Log each controlled body's prefab and effective mode when its setup changes. No per-frame logging.");
        Entries = new ConfigEntryBase[] { Enabled, Omnidirectional, Mode, ResumeDelay, MinimumMovement,
            ToggleStartsOn, RememberToggle, AllowManualSkillCancel, ChronoManual, BodyModes, BlockedStates, Diagnostics };
        file.SettingChanged += Changed;
        Rebuild();
    }

    private void Changed(object sender, EventArgs args) => Rebuild();
    private void Rebuild()
    {
        if (!Enum.IsDefined(typeof(SprintMode), Mode.Value)) Mode.Value = SprintMode.Automatic;
        if (float.IsNaN(ResumeDelay.Value) || float.IsInfinity(ResumeDelay.Value)) ResumeDelay.Value = 0.15f;
        if (float.IsNaN(MinimumMovement.Value) || float.IsInfinity(MinimumMovement.Value)) MinimumMovement.Value = 0.55f;
        MinimumMovementSquared = MinimumMovement.Value * MinimumMovement.Value;
        DirectionEnabled = Enabled.Value && Omnidirectional.Value;
        var parsed = new Dictionary<string, SprintMode>(StringComparer.Ordinal);
        foreach (string raw in BodyModes.Value.Split(','))
        {
            string rule = raw.Trim();
            if (rule.Length == 0) continue;
            int equals = rule.IndexOf('=');
            if (equals > 0 && Enum.TryParse(rule.Substring(equals + 1).Trim(), true, out SprintMode mode) && Enum.IsDefined(typeof(SprintMode), mode))
                parsed[rule.Substring(0, equals).Trim()] = mode;
            else log.LogWarning("Ignoring invalid BodyModeOverrides entry: " + rule);
        }
        Overrides = parsed;
        var rules = new List<string>();
        foreach (string raw in BlockedStates.Value.Split(','))
            if (raw.Trim().Length > 0) rules.Add(raw.Trim());
        BlockRules = rules.ToArray();
        Revision++;
    }

    internal SprintMode ModeFor(string prefab)
    {
        if (survivorModes.TryGetValue(prefab, out var entry) && (int)entry.Value >= 1 && (int)entry.Value <= 4)
            return (SprintMode)((int)entry.Value - 1);
        if (Overrides.TryGetValue(prefab, out var mode)) return mode;
        if (ChronoManual.Value && prefab == "RA2ChronoBody") return SprintMode.Vanilla;
        return Mode.Value;
    }

    internal ConfigEntryBase AddSurvivor(string prefab)
    {
        if (survivorModes.ContainsKey(prefab)) return null;
        var entry = file.Bind("Survivor Modes", prefab, SurvivorSprintMode.Inherit,
            "Choose controls for this survivor. Inherit uses global settings and built-in safety exceptions. Vanilla gives native manual input; omnidirectional permission is separate. Explicit survivor choices override BodyModeOverrides.");
        survivorModes.Add(prefab, entry);
        Revision++;
        return entry;
    }
    internal void Dispose()
    {
        file.SettingChanged -= Changed;
    }
}
