using System;
using System.Collections.Generic;
using EntityStates;
using RoR2;
using RoR2.Skills;

namespace IndependentOmniSprint;

[Flags]
internal enum SkillTraits { None = 0, Blocks = 1, Cancelable = 2, Forced = 4, Hard = 8 }

internal sealed class SkillGate : IDisposable
{
    private sealed class Machine
    {
        internal EntityStateMachine Value;
        internal SkillTraits Latched;
        internal Type StateType;
        internal SkillTraits CachedTraits;
    }
    private readonly CharacterBody body;
    private readonly SprintSettings settings;
    private readonly Machine[] machines;
    private readonly GenericSkill[] skills;
    private readonly EntityStateMachine bodyMachine;
    private readonly Dictionary<Type, SkillTraits> stateTraits = new Dictionary<Type, SkillTraits>();
    private readonly List<KeyValuePair<Type, SkillTraits>> catalog = new List<KeyValuePair<Type, SkillTraits>>();
    private int revision = -1;
    private bool disposed;
    internal float ActivationPauseUntil;

    internal SkillGate(CharacterBody owner, SprintSettings options)
    {
        body = owner;
        settings = options;
        skills = body.GetComponents<GenericSkill>();
        var components = body.GetComponents<EntityStateMachine>();
        machines = new Machine[components.Length];
        for (int i = 0; i < components.Length; i++) machines[i] = new Machine { Value = components[i] };
        bodyMachine = EntityStateMachine.FindByCustomName(body.gameObject, "Body");
        foreach (var definition in SkillCatalog.allSkillDefs)
        {
            if (!definition) continue;
            var type = definition.activationState.stateType;
            if (type != null && type != typeof(Idle) && !typeof(GenericCharacterMain).IsAssignableFrom(type))
                catalog.Add(new KeyValuePair<Type, SkillTraits>(type, Traits(definition)));
        }
        body.onSkillActivatedAuthority += Activated;
    }

    private static SkillTraits Traits(SkillDef definition)
    {
        SkillTraits traits = SkillTraits.None;
        if (definition.cancelSprintingOnActivation || definition.canceledFromSprinting) traits |= SkillTraits.Blocks;
        if (definition.canceledFromSprinting) traits |= SkillTraits.Cancelable;
        if (definition.forceSprintDuringState && !definition.canceledFromSprinting) traits |= SkillTraits.Forced;
        return traits;
    }

    private void Activated(GenericSkill slot)
    {
        if (!slot || !slot.skillDef) return;
        var traits = Traits(slot.skillDef);
        if ((traits & SkillTraits.Blocks) != 0 && (!KnownBodyRules.WatchActive(body) || slot.skillDef.canceledFromSprinting))
            ActivationPauseUntil = UnityEngine.Time.fixedTime + settings.ResumeDelay.Value;
        foreach (var machine in machines)
            if (machine.Value == slot.stateMachine) { machine.Latched |= traits; return; }
    }

    private SkillTraits ForType(Type type)
    {
        if (stateTraits.TryGetValue(type, out var cached)) return cached;
        SkillTraits traits = SkillTraits.None;
        foreach (var pair in catalog)
            if (pair.Key.IsAssignableFrom(type)) traits |= pair.Value;
        for (Type current = type; current != null; current = current.BaseType)
            if (current.FullName == "HunkMod.SkillStates.Hunk.SteadyAim") traits |= SkillTraits.Blocks | SkillTraits.Cancelable | SkillTraits.Hard;
        string name = type.FullName ?? type.Name;
        foreach (string rule in settings.BlockRules)
        {
            bool match = rule.EndsWith("*", StringComparison.Ordinal)
                ? name.StartsWith(rule.Substring(0, rule.Length - 1), StringComparison.Ordinal) : name == rule;
            if (match) traits |= SkillTraits.Blocks | SkillTraits.Hard;
        }
        stateTraits[type] = traits;
        return traits;
    }

    internal void Inspect(ref SprintFrame frame)
    {
        if (revision != settings.Revision)
        {
            revision = settings.Revision;
            stateTraits.Clear();
            foreach (var machine in machines) machine.StateType = null;
        }
        // Unknown or busy locomotion remains under native control, including stuns.
        frame.ExclusiveState = !bodyMachine || !bodyMachine.IsInMainState() || bodyMachine.HasPendingState();
        bool watch = KnownBodyRules.WatchActive(body);
        foreach (var machine in machines)
        {
            var value = machine.Value;
            if (!value || value.state == null) continue;
            if (value.IsInMainState() && !value.HasPendingState()) { machine.Latched = SkillTraits.None; continue; }
            var type = value.state.GetType();
            if (machine.StateType != type)
            {
                machine.StateType = type;
                machine.CachedTraits = ForType(type);
            }
            SkillTraits traits = machine.Latched | machine.CachedTraits;
            // Dynamic overrides are read directly; do not mutate skill definitions.
            foreach (var slot in skills)
            {
                if (!slot || slot.stateMachine != value) continue;
                var definition = slot.skillDef;
                if (definition && definition.GetActivationState(slot).stateType == type)
                    traits |= Traits(definition);
            }
            // SS2's buff grants pseudo-Agile only to skills not canceled by sprint.
            if (watch && (traits & (SkillTraits.Cancelable | SkillTraits.Hard)) == 0) traits &= ~SkillTraits.Blocks;
            if ((traits & SkillTraits.Forced) != 0 && (traits & SkillTraits.Cancelable) == 0)
                frame.ForcedState = true;
            else if ((traits & SkillTraits.Blocks) != 0)
            {
                frame.SkillBlocked = true;
                frame.ManualCancelable |= (traits & SkillTraits.Cancelable) != 0;
            }
        }
        var locator = body.skillLocator;
        var input = body.inputBank;
        if (!locator || !input) return;
        Pending(locator.primary, input.skill1, watch, ref frame);
        Pending(locator.secondary, input.skill2, watch, ref frame);
        Pending(locator.utility, input.skill3, watch, ref frame);
        Pending(locator.special, input.skill4, watch, ref frame);
        if (KnownBodyRules.EnforcerShieldActive(body))
        {
            frame.SkillBlocked = true;
            frame.ManualCancelable = true;
        }
    }

    private static void Pending(GenericSkill slot, InputBankTest.ButtonState button, bool watch, ref SprintFrame frame)
    {
        // Most buttons are released. Avoid Unity object/definition checks in that case.
        if (!button.down || !slot) return;
        var def = slot.skillDef;
        if (!def) return;
        if (watch && !def.canceledFromSprinting) return;
        if (def.forceSprintDuringState || (!def.cancelSprintingOnActivation && !def.canceledFromSprinting)) return;
        if ((!def.mustKeyPress || !button.hasPressBeenClaimed) && slot.IsReady()) frame.SkillBlocked = true;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (body) body.onSkillActivatedAuthority -= Activated;
    }
}
