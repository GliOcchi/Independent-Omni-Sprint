using System;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using IndependentOmniSprint;

internal static class ConflictChecks
{
    internal static void Run()
    {
        int count = 0;
        void Check(bool value, string message) { count++; if (!value) throw new InvalidOperationException(message); }
        Chainloader.PluginInfos.Clear();
        var first = new ConfigEntry<bool>();
        var second = new ConfigEntry<bool> { Value = true }; // inverted: true means disabled
        Chainloader.PluginInfos.Add("revor.SprintImprovements", new PluginInfo("First", first));
        Chainloader.PluginInfos.Add("com.johnedwa.RTAutoSprintEx", new PluginInfo("Second", second));
        var log = new ManualLogSource();
        var guard = new ConflictGuard(log);
        Check(!guard.Blocked(), "Both controllers disabled");
        int reads = first.Reads + second.Reads;
        for (int i = 0; i < 10000; i++) guard.Blocked();
        Check(first.Reads + second.Reads == reads, "Steady input polls never read other mod configuration");
        first.Value = true;
        Check(guard.Blocked() && log.Warnings == 1, "Normal controller change invalidates immediately");
        for (int i = 0; i < 10000; i++) guard.Blocked();
        Check(log.Warnings == 1, "No repeated warnings while blocked");
        first.Value = false;
        Check(!guard.Blocked() && log.Infos == 1, "Disabling conflict restores own control immediately");
        second.Value = false;
        Check(guard.Blocked(), "Inverted controller change invalidates immediately");
        first.Value = true; second.Value = true;
        Check(guard.Blocked(), "Another enabled controller still blocks");
        first.Value = false;
        Check(!guard.Blocked(), "All conflicts cleared");
        guard.Dispose(); guard.Dispose();
        Check(first.Subscribers == 0 && second.Subscribers == 0, "All config subscriptions removed on disposal");
        Chainloader.PluginInfos.Clear();
        Chainloader.PluginInfos.Add("revor.SprintImprovements", new PluginInfo("Unknown config", null));
        using var unknown = new ConflictGuard(new ManualLogSource());
        Check(unknown.Blocked(), "Missing config remains conservatively blocked");
        Chainloader.PluginInfos.Clear();
        Console.WriteLine($"PASS: {count} production ConflictGuard assertions using configuration doubles, including 20000 cached polls, live normal/inverted config changes, missing config and cleanup.");
    }
}
