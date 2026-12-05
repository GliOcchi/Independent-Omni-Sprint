using System;
using System.Reflection;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using MonoMod.RuntimeDetour;
using EntityStates;
using RoR2;

namespace IndependentOmniSprint;

[BepInPlugin(Guid, Name, Version)]
[BepInDependency("revor.SprintImprovements", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("com.score.AutoSprint", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("com.johnedwa.RTAutoSprintEx", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("local.ror2.alwaysautosprint", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("modwright.qualityofror2", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("com.rune580.riskofoptions", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Guid = "local.IndependentOmniSprint";
    public const string Name = "Independent Omni Sprint";
    public const string Version = "0.2.5";
    private static Plugin instance;
    private SprintSettings settings;
    private AutorunController autorun;
    private ILHook directionHook, inputHook;
    private bool catalogsReady;

    private void CatalogsReady()
    {
        if (catalogsReady) return;
        catalogsReady = true;
        KnownBodyRules.Initialize();
        try
        {
            var entries = new List<ConfigEntryBase>();
            foreach (var survivor in SurvivorCatalog.allSurvivorDefs)
            {
                if (!survivor || !survivor.bodyPrefab) continue;
                var entry = settings.AddSurvivor(survivor.bodyPrefab.name);
                if (entry != null) entries.Add(entry);
            }
            if (entries.Count > 0) OptionsMenu.Register(settings, Logger, entries.ToArray());
            Logger.LogInfo("Per-survivor choices initialized for " + entries.Count + " survivor prefabs.");
        }
        catch (Exception exception) { Logger.LogWarning("Per-survivor menu unavailable; global settings remain active. " + exception); }
    }

    private void Awake()
    {
        instance = this;
        settings = new SprintSettings(Config, Logger);
        try
        {
            var method = typeof(GenericCharacterMain).GetMethod("GatherInputs",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly,
                null, Type.EmptyTypes, null);
            if (method == null || method.ReturnType != typeof(void))
                throw new MissingMethodException("GenericCharacterMain.GatherInputs changed.");
            directionHook = new ILHook(method, il => SprintConePatch.Apply(il, ReadFlags));
            Logger.LogInfo("Sprint direction hook installed.");
        }
        catch (Exception exception) { Logger.LogError("Omnidirectional input inactive: " + exception); }
        try
        {
            autorun = new AutorunController(settings, Logger);
            var method = typeof(PlayerCharacterMasterController).GetMethod("PollButtonInput",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly,
                null, Type.EmptyTypes, null);
            if (method == null || method.ReturnType != typeof(void))
                throw new MissingMethodException("PlayerCharacterMasterController.PollButtonInput changed.");
            inputHook = new ILHook(method, il => AutorunInputPatch.Apply<PlayerCharacterMasterController>(il, Filter));
            Logger.LogInfo("Built-in autorun input hook installed. Select Automatic, Toggle, Hold or Vanilla in settings. Disable other autorun controllers.");
        }
        catch (Exception exception)
        {
            inputHook?.Dispose(); inputHook = null;
            autorun?.Dispose(); autorun = null;
            Logger.LogError("Built-in autorun inactive; native input retained: " + exception);
        }
        OptionsMenu.Register(settings, Logger);
        if (RoR2Application.loadFinished) CatalogsReady();
        else RoR2Application.onLoad += CatalogsReady;
    }

    private static uint ReadFlags(uint flags) => SprintConePatch.ReadFlags(flags,
        instance is not null && instance.settings.DirectionEnabled);

    private static bool Filter(bool vanilla, PlayerCharacterMasterController controller, bool held, bool pressed) =>
        instance?.autorun?.Filter(vanilla, controller, held, pressed) ?? vanilla;

    internal static void ReportCompatibilityWarning(string message) => instance?.Logger.LogWarning(message);

    private void OnDestroy()
    {
        RoR2Application.onLoad -= CatalogsReady;
        inputHook?.Dispose(); inputHook = null;
        directionHook?.Dispose(); directionHook = null;
        autorun?.Dispose(); autorun = null;
        settings?.Dispose();
        if (instance == this) instance = null;
    }
}
