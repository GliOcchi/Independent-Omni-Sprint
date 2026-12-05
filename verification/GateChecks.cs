using System;
using EntityStates;
using RoR2;
using RoR2.Skills;
using IndependentOmniSprint;

internal static class GateChecks
{
    private class Shot : EntityState { }
    private class Followup : EntityState { }
    private class Agile : EntityState { }
    private class Dash : EntityState { }
    private class Custom : EntityState { }
    private class AimDerived : HunkMod.SkillStates.Hunk.SteadyAim { }
    private static int count;
    internal static void Run()
    {
        var shoot = new SkillDef { cancelSprintingOnActivation = true, activationState = new ActivationState { stateType = typeof(Shot) } };
        var agile = new SkillDef { activationState = new ActivationState { stateType = typeof(Agile) } };
        var dash = new SkillDef { forceSprintDuringState = true, activationState = new ActivationState { stateType = typeof(Dash) } };
        SkillCatalog.allSkillDefs = new[] { shoot, agile, dash };
        var body = new CharacterBody { inputBank = new InputBankTest(), skillLocator = new SkillLocator() };
        var locomotion = new EntityStateMachine { Name = "Body", state = new GenericCharacterMain() };
        var weapon = new EntityStateMachine { Name = "Weapon", state = new Idle() };
        var slot = new GenericSkill { skillDef = shoot, stateMachine = weapon };
        body.Components.Add(locomotion); body.Components.Add(weapon); body.Components.Add(slot);
        body.skillLocator.primary = slot;
        var options = new SprintSettings();
        using var gate = new SkillGate(body, options);
        Check(body.SubscriberCount == 1, "One authority skill subscription per gate");
        var f = Inspect(gate);
        Check(!f.SkillBlocked && !f.ExclusiveState, "Idle normal movement is safe");
        weapon.Main = false; weapon.state = new Shot();
        Check(Inspect(gate).SkillBlocked, "Catalog non-agile attack blocks automatic sprint");
        // Classification caches must not hide mutable SkillDefs, overrides or machine changes.
        var dynamic = new SkillDef { canceledFromSprinting = true, activationState = new ActivationState { stateType = typeof(Shot) } };
        slot.skillDef = dynamic;
        Check(Inspect(gate).ManualCancelable, "Same-state override is read despite cached classification");
        dynamic.canceledFromSprinting = false;
        Check(!Inspect(gate).ManualCancelable, "Same-definition flag edits remain live");
        dynamic.canceledFromSprinting = true; dynamic.activationState.stateType = typeof(Custom);
        Check(!Inspect(gate).ManualCancelable, "Dynamic activation-state changes remain live");
        dynamic.activationState.stateType = typeof(Shot); slot.stateMachine = locomotion;
        Check(!Inspect(gate).ManualCancelable, "Skill machine reassignment remains live");
        slot.stateMachine = weapon;
        Check(Inspect(gate).ManualCancelable, "Skill machine reassignment back is detected immediately");
        slot.skillDef = shoot;
        body.Activate(slot); weapon.state = new Followup();
        Check(Inspect(gate).SkillBlocked, "Activation latch protects chained successor states");
        weapon.Main = true; weapon.state = new Idle();
        Check(!Inspect(gate).SkillBlocked, "Returning to main clears activation latch");
        body.inputBank.skill1 = new InputBankTest.ButtonState { down = true };
        Check(Inspect(gate).SkillBlocked, "Ready held non-agile skill blocks pending automatic sprint");
        slot.Ready = false;
        Check(!Inspect(gate).SkillBlocked, "Unavailable held skill does not permanently pause sprint");
        slot.Ready = true; shoot.mustKeyPress = true;
        body.inputBank.skill1 = new InputBankTest.ButtonState { down = true, hasPressBeenClaimed = true };
        Check(!Inspect(gate).SkillBlocked, "Consumed must-key-press does not continuously block");
        body.inputBank.skill1 = default;
        slot.skillDef = agile; weapon.state = new Agile(); weapon.Main = false;
        Check(!Inspect(gate).SkillBlocked, "Agile weapon state permits sprint");
        slot.skillDef = dash; weapon.state = new Dash();
        Check(Inspect(gate).ForcedState && !Inspect(gate).SkillBlocked, "Forced-sprint ability remains native");
        locomotion.Main = false; locomotion.state = new Custom();
        Check(Inspect(gate).ExclusiveState, "Custom body movement and stuns remain native");
        locomotion.Main = true; locomotion.state = new GenericCharacterMain();
        slot.skillDef = new SkillDef { canceledFromSprinting = true, activationState = new ActivationState { stateType = typeof(Custom) } };
        weapon.state = new Custom();
        f = Inspect(gate);
        Check(f.SkillBlocked && f.ManualCancelable, "Dynamic skill override protects a sprint-cancelable channel");
        slot.skillDef = agile; weapon.state = new AimDerived();
        f = Inspect(gate);
        Check(f.SkillBlocked && f.ManualCancelable, "HUNK aim subclasses receive conservative protection");
        weapon.state = new Followup();
        options.BlockRules = new[] { typeof(Followup).FullName }; options.Revision++;
        Check(Inspect(gate).SkillBlocked, "Exact custom state exclusion applies live");
        options.BlockRules = new[] { typeof(Followup).FullName.Substring(0, 5) + "*" }; options.Revision++;
        Check(Inspect(gate).SkillBlocked, "Wildcard custom state exclusion applies live");
        options.BlockRules = Array.Empty<string>(); options.Revision++;
        Check(!Inspect(gate).SkillBlocked, "Removing exclusion clears cached classification");
        weapon.Main = true; weapon.state = new Idle(); KnownBodyRules.Shield = true;
        Check(Inspect(gate).SkillBlocked && Inspect(gate).ManualCancelable, "Enforcer shield pauses automation");
        KnownBodyRules.Shield = false;
        slot.skillDef = shoot; weapon.Main = false; weapon.state = new Shot(); KnownBodyRules.Watch = true;
        Check(!Inspect(gate).SkillBlocked, "Watch Metronome pseudo-Agile is preserved for normal non-agile skills");
        slot.skillDef = new SkillDef { canceledFromSprinting = true, activationState = new ActivationState { stateType = typeof(Custom) } }; weapon.state = new Custom();
        Check(Inspect(gate).SkillBlocked, "Watch does not cancel a sprint-sensitive channel");
        slot.skillDef = shoot; weapon.state = new Followup(); options.BlockRules = new[] { typeof(Followup).FullName }; options.Revision++;
        Check(Inspect(gate).SkillBlocked, "Explicit state exclusions remain effective during Watch buff");
        KnownBodyRules.Watch = false; weapon.Main = true; weapon.state = new Idle();
        UnityEngine.Time.fixedTime = 4; slot.skillDef = shoot; body.Activate(slot);
        Check(Math.Abs(gate.ActivationPauseUntil - 4.15f) < .0001f, "Activation recovery uses configured delay");
        gate.Dispose(); gate.Dispose();
        Check(body.SubscriberCount == 0, "Disposal is idempotent and removes authority callback");
        Console.WriteLine($"PASS: {count} production SkillGate assertions using authored engine doubles: non-agile/agile, held/claimed keys, dynamic overrides, chained states, forced sprint, custom locomotion, HUNK aim, Enforcer shield, live exclusions and callback cleanup.");
    }
    private static SprintFrame Inspect(SkillGate gate) { var frame = new SprintFrame(); gate.Inspect(ref frame); return frame; }
    private static void Check(bool condition, string message) { count++; if (!condition) throw new InvalidOperationException(message); }
}
