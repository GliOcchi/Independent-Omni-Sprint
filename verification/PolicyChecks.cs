using System;
using IndependentOmniSprint;

internal static class PolicyChecks
{
    internal static int Count;
    internal static void Run()
    {
        foreach (var mode in new[] { SprintMode.Automatic, SprintMode.Toggle, SprintMode.Hold })
        {
            var state = new SprintIntent();
            var frame = Ready();
            frame.Held = mode != SprintMode.Automatic;
            frame.Pressed = mode == SprintMode.Toggle;
            Check(Decide(state, mode, frame), mode + " starts on intended input");
            frame.Pressed = false;
            frame.Now = 1; frame.SkillBlocked = true;
            Check(!Decide(state, mode, frame), mode + " pauses during blocking skill");
            frame.Now = 1.1f; frame.SkillBlocked = false;
            Check(!Decide(state, mode, frame), mode + " observes recovery delay");
            frame.Now = 1.16f;
            Check(Decide(state, mode, frame), mode + " resumes without another press");
            frame.Moving = false;
            Check(!Decide(state, mode, frame), mode + " pauses when stopped");
            frame.Moving = true; frame.DirectionAllowed = false;
            Check(!Decide(state, mode, frame), mode + " respects direction gating when omni is off");
            frame.DirectionAllowed = true;
            Check(Decide(state, mode, frame), mode + " preserves intent through stop/direction changes");
        }
        var automatic = new SprintIntent();
        var f = Ready(); f.Held = true;
        Check(!Decide(automatic, SprintMode.Automatic, f), "automatic: hold to walk");
        f.Held = false;
        Check(Decide(automatic, SprintMode.Automatic, f), "automatic: release to run");

        var toggle = new SprintIntent(); f = Ready();
        Check(!Decide(toggle, SprintMode.Toggle, f), "toggle starts off");
        f.Pressed = true; f.Held = true;
        Check(Decide(toggle, SprintMode.Toggle, f), "toggle first press enables");
        f.Pressed = false;
        Check(Decide(toggle, SprintMode.Toggle, f), "holding toggle key does not repeat toggle");
        f.Pressed = true;
        Check(!Decide(toggle, SprintMode.Toggle, f), "toggle second press disables");
        f.Pressed = false; f.Held = false;
        Check(!Decide(new SprintIntent(), SprintMode.Hold, f), "hold mode release walks");

        foreach (bool vanilla in new[] { false, true })
        foreach (bool held in new[] { false, true })
        foreach (bool pressed in new[] { false, true })
        {
            f = Ready(); f.Vanilla = vanilla; f.Held = held; f.Pressed = pressed;
            f.SkillBlocked = true; f.ExclusiveState = true;
            Check(Decide(new SprintIntent(), SprintMode.Vanilla, f) == vanilla,
                "manual/Chrono mode passes native input unchanged");
            f.SkillBlocked = false;
            Check(Decide(new SprintIntent(), SprintMode.Automatic, f) == vanilla,
                "exclusive locomotion remains native");
            f.ExclusiveState = false; f.ForcedState = true;
            Check(Decide(new SprintIntent(), SprintMode.Automatic, f) == vanilla,
                "skill-owned forced sprint remains native");
        }
        f = Ready(); f.SkillBlocked = true; f.ManualCancelable = true; f.Held = true; f.Pressed = true;
        Check(Decide(new SprintIntent(), SprintMode.Hold, f), "actual manual press can cancel scope");
        Check(!SprintPolicy.Decide(new SprintIntent(), SprintMode.Hold, f, .15f, false, false), "manual scope cancel can be disabled");
        f.Held = false;
        Check(!Decide(new SprintIntent(), SprintMode.Automatic, f), "automatic mode never cancels scope");
        f.Held = true; f.ExclusiveState = true;
        Check(!Decide(new SprintIntent(), SprintMode.Hold, f), "manual press cannot bypass exclusive movement state");
        f.ExclusiveState = false; f.ForcedState = true; f.Pressed = false;
        Check(!Decide(new SprintIntent(), SprintMode.Hold, f), "blocking channel takes priority over simultaneous forced-sprint metadata");

        var changed = new SprintIntent(); f = Ready(); f.Pressed = true;
        Decide(changed, SprintMode.Toggle, f);
        f.Pressed = false;
        Decide(changed, SprintMode.Automatic, f);
        Check(!Decide(changed, SprintMode.Toggle, f), "mode switch resets toggle to configured initial intent");
        Check(SprintPolicy.Decide(new SprintIntent(), SprintMode.Toggle, Ready(), .15f, true, true), "toggle can initially start enabled");
        Console.WriteLine($"PASS: {Count} policy assertions, including all four modes, pause/recovery, analog stop, direction, manual cancellation and ability-owned movement.");
    }
    private static SprintFrame Ready() => new SprintFrame { Now = 10, Moving = true, DirectionAllowed = true };
    private static bool Decide(SprintIntent state, SprintMode mode, SprintFrame frame) => SprintPolicy.Decide(state, mode, frame, .15f, false, true);
    private static void Check(bool value, string message)
    { Count++; if (!value) throw new InvalidOperationException(message); }
}
