namespace IndependentOmniSprint;

public enum SprintMode { Automatic, Toggle, Hold, Vanilla }

internal sealed class SprintIntent
{
    internal bool Initialized;
    internal SprintMode Mode;
    internal bool ToggleOn;
    internal float ResumeAt;

    internal void Configure(SprintMode mode, bool initiallyOn)
    {
        if (Initialized && Mode == mode) return;
        Initialized = true;
        Mode = mode;
        ToggleOn = initiallyOn;
        ResumeAt = 0;
    }
}

internal struct SprintFrame
{
    internal float Now;
    internal bool Vanilla, Held, Pressed, Moving, DirectionAllowed;
    internal bool SkillBlocked, ExclusiveState, ForcedState, ManualCancelable;
}

// Pure input policy: no Unity calls, state changes, animation edits or sprint setters.
internal static class SprintPolicy
{
    internal static bool Decide(SprintIntent intent, SprintMode mode, in SprintFrame frame,
        float resumeDelay, bool initiallyOn, bool manualSkillCancel)
    {
        intent.Configure(mode, initiallyOn);
        if (mode == SprintMode.Vanilla) return frame.Vanilla;
        if (mode == SprintMode.Toggle && frame.Pressed) intent.ToggleOn = !intent.ToggleOn;
        bool wanted = mode == SprintMode.Automatic ? !frame.Held :
            mode == SprintMode.Hold ? frame.Held : intent.ToggleOn;

        if (frame.SkillBlocked)
        {
            intent.ResumeAt = frame.Now + resumeDelay;
            // Only an actual user press may cancel an interruptible scope/channel.
            return !frame.ExclusiveState && wanted && frame.Moving && frame.DirectionAllowed && frame.ManualCancelable &&
                frame.Pressed && mode != SprintMode.Automatic && manualSkillCancel;
        }
        if (frame.ExclusiveState || frame.ForcedState)
        {
            intent.ResumeAt = frame.Now + resumeDelay;
            // Movement skills own their state and intentional forced sprint.
            return frame.Vanilla;
        }
        if (!wanted || !frame.Moving || !frame.DirectionAllowed) return false;
        if (frame.Pressed && mode != SprintMode.Automatic) return true;
        return frame.Now >= intent.ResumeAt;
    }
}
