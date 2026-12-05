using System;
using System.Diagnostics;
using EntityStates;
using RoR2;
using RoR2.Skills;
using IndependentOmniSprint;

// Synthetic .NET measurements of the production gate, not Unity/Mono frame costs.
internal static class PerformanceChecks
{
    private sealed class Shot : EntityState { }
    internal static void Run()
    {
        var definition = new SkillDef { cancelSprintingOnActivation = true,
            activationState = new ActivationState { stateType = typeof(Shot) } };
        SkillCatalog.allSkillDefs = new[] { definition };
        var body = new CharacterBody { inputBank = new InputBankTest(), skillLocator = new SkillLocator() };
        var locomotion = new EntityStateMachine { Name = "Body", state = new GenericCharacterMain() };
        var weapon = new EntityStateMachine { Name = "Weapon", state = new Shot(), Main = false };
        body.Components.Add(locomotion); body.Components.Add(weapon);
        for (int i = 0; i < 4; i++)
            body.Components.Add(new GenericSkill { stateMachine = weapon, skillDef = definition });
        using var gate = new SkillGate(body, new SprintSettings());
        Measure("idle", gate, weapon, true);
        Measure("active weapon / four dynamic slots", gate, weapon, false);
        MeasureConflicts();
    }
    private static void Measure(string label, SkillGate gate, EntityStateMachine weapon, bool main)
    {
        weapon.Main = main;
        const int iterations = 1000000;
        var frame = new SprintFrame();
        for (int i = 0; i < 100000; i++) { frame = default; gate.Inspect(ref frame); }
        var samples = new double[7];
        var timer = new Stopwatch();
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        for (int sample = 0; sample < samples.Length; sample++)
        {
            timer.Restart();
            for (int i = 0; i < iterations; i++) { frame = default; gate.Inspect(ref frame); }
            timer.Stop();
            samples[sample] = timer.Elapsed.TotalMilliseconds * 1000000 / iterations;
        }
        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
        Array.Sort(samples);
        if (allocated != 0) throw new InvalidOperationException("Steady-state gate allocated " + allocated + " bytes.");
        Console.WriteLine($"BENCH: {label}: median {samples[3]:F2} ns/inspection; range {samples[0]:F2}..{samples[6]:F2}; {allocated} bytes across {iterations * samples.Length} inspections; blocked={frame.SkillBlocked}.");
    }
    private static void MeasureConflicts()
    {
        BepInEx.Bootstrap.Chainloader.PluginInfos.Clear();
        var entries = new BepInEx.Configuration.ConfigEntry<bool>[5];
        var guids = new[] { "revor.SprintImprovements", "com.score.AutoSprint", "com.johnedwa.RTAutoSprintEx", "local.ror2.alwaysautosprint", "modwright.qualityofror2" };
        for (int i = 0; i < guids.Length; i++)
        {
            entries[i] = new BepInEx.Configuration.ConfigEntry<bool> { Value = i == 2 };
            BepInEx.Bootstrap.Chainloader.PluginInfos.Add(guids[i], new BepInEx.Bootstrap.PluginInfo(guids[i], entries[i]));
        }
        var guard = new ConflictGuard(new BepInEx.Logging.ManualLogSource());
        for (int i = 0; i < 100000; i++) guard.Blocked();
        int readsBefore = 0;
        foreach (var entry in entries) readsBefore += entry.Reads;
        var timer = new Stopwatch();
        var samples = new double[7];
        const int iterations = 1000000;
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        for (int sample = 0; sample < samples.Length; sample++)
        {
            timer.Restart();
            for (int i = 0; i < iterations; i++) guard.Blocked();
            timer.Stop();
            samples[sample] = timer.Elapsed.TotalMilliseconds * 1000000 / iterations;
        }
        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
        int reads = -readsBefore;
        foreach (var entry in entries) reads += entry.Reads;
        Array.Sort(samples);
        if (allocated != 0) throw new InvalidOperationException("Steady-state conflict guard allocated " + allocated + " bytes.");
        Console.WriteLine($"BENCH: five installed / disabled conflicts: median {samples[3]:F2} ns/poll; range {samples[0]:F2}..{samples[6]:F2}; {allocated} bytes; {reads} config reads across {iterations * samples.Length} polls.");
        (guard as object as IDisposable)?.Dispose();
        BepInEx.Bootstrap.Chainloader.PluginInfos.Clear();
    }
}
