using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using RoR2;
using UnityEngine;

namespace IndependentOmniSprint;

internal sealed class AutorunController : IDisposable
{
    private sealed class Player
    {
        internal readonly SprintIntent Intent = new SprintIntent();
        internal CharacterBody Body;
        internal SkillGate Gate;
        internal string Prefab;
        internal bool Faulted;
        internal int Revision = -1;
        internal SprintMode Mode;
    }
    private readonly ConditionalWeakTable<PlayerCharacterMasterController, Player> players = new ConditionalWeakTable<PlayerCharacterMasterController, Player>();
    private readonly List<WeakReference<Player>> contexts = new List<WeakReference<Player>>();
    private readonly ConditionalWeakTable<PlayerCharacterMasterController, Player>.CreateValueCallback createPlayer;
    private readonly SprintSettings settings;
    private readonly ManualLogSource log;
    private readonly ConflictGuard conflicts;

    internal AutorunController(SprintSettings options, ManualLogSource logger)
    { settings = options; log = logger; conflicts = new ConflictGuard(logger); createPlayer = Create; }

    private Player Create(PlayerCharacterMasterController _)
    {
        for (int i = contexts.Count - 1; i >= 0; i--)
            if (!contexts[i].TryGetTarget(out var unused)) contexts.RemoveAt(i);
        var player = new Player(); contexts.Add(new WeakReference<Player>(player)); return player;
    }

    internal bool Filter(bool vanilla, PlayerCharacterMasterController controller, bool held, bool pressed)
    {
        if (!settings.Enabled.Value || !controller || !controller.master || !controller.hasEffectiveAuthority || conflicts.Blocked()) return vanilla;
        var body = controller.master.GetBody();
        var network = controller.networkUser;
        if (!body || !body.inputBank || !network || network.localUser == null) return vanilla;
        var player = players.GetValue(controller, createPlayer);
        try
        {
            if (player.Body != body)
            {
                player.Gate?.Dispose();
                bool remember = settings.RememberToggle.Value && player.Intent.Initialized;
                player.Body = body;
                player.Prefab = BodyCatalog.GetBodyName(body.bodyIndex) ?? body.name.Replace("(Clone)", "");
                player.Gate = null;
                player.Faulted = false;
                player.Revision = -1;
                player.Intent.ResumeAt = 0;
                if (!remember) player.Intent.Initialized = false;
            }
            if (player.Faulted) return vanilla;
            if (player.Revision != settings.Revision)
            {
                player.Mode = settings.ModeFor(player.Prefab);
                player.Intent.Configure(player.Mode, settings.ToggleStartsOn.Value);
                player.Revision = settings.Revision;
                if (settings.Diagnostics.Value) log.LogInfo(player.Prefab + ": sprint mode " + player.Mode);
            }
            var mode = player.Mode;
            if (mode == SprintMode.Vanilla || body.isRemoteOp || body.CheckHandlingConfig(BodyHandlingOption.AllowFlyingControls, false))
                return vanilla;
            var camera = network.cameraRigController;
            // Read movement already admitted by the game's Update/input path instead
            // of rechecking a selected UI object's marker (which UI mods can change).
            bool uiFocused = network.localUser.isUIFocused;
            if (!camera || !camera.isControlAllowed || !body.healthComponent || !body.healthComponent.alive)
            {
                player.Intent.ResumeAt = Time.fixedTime + settings.ResumeDelay.Value;
                return vanilla;
            }
            Vector3 move = body.inputBank.moveVector;
            bool moving = move.sqrMagnitude > settings.MinimumMovementSquared;
            if (uiFocused && !moving) return vanilla;
            if (player.Gate == null) player.Gate = new SkillGate(body, settings);
            var frame = new SprintFrame
            {
                Now = Time.fixedTime, Vanilla = vanilla, Held = held, Pressed = !uiFocused && pressed,
                Moving = moving,
                DirectionAllowed = settings.Omnidirectional.Value || (body.bodyFlags & CharacterBody.BodyFlags.SprintAnyDirection) != 0
            };
            if (!frame.DirectionAllowed)
            {
                var aim = body.inputBank.aimDirection;
                aim.y = 0; move.y = 0;
                frame.DirectionAllowed = Vector3.Dot(aim.normalized, move.normalized) >= 0.5f;
            }
            player.Gate.Inspect(ref frame);
            if (player.Gate.ActivationPauseUntil > player.Intent.ResumeAt)
                player.Intent.ResumeAt = player.Gate.ActivationPauseUntil;
            return SprintPolicy.Decide(player.Intent, mode, frame, settings.ResumeDelay.Value,
                settings.ToggleStartsOn.Value, settings.AllowManualSkillCancel.Value);
        }
        catch (Exception exception)
        {
            player.Faulted = true;
            player.Gate?.Dispose(); player.Gate = null;
            log.LogWarning("Autorun disabled for this body instance; native controls retained: " + exception);
            return vanilla;
        }
    }

    public void Dispose()
    {
        foreach (var reference in contexts)
            if (reference.TryGetTarget(out var player)) player.Gate?.Dispose();
        contexts.Clear();
        conflicts.Dispose();
    }
}
