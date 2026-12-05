using System;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using EntityStates;
using IndependentOmniSprint;
using RoR2;
using RoR2.Skills;
using UnityEngine;

internal static class ControllerChecks
{
    private sealed class Shot : EntityState { }
    internal static void Run()
    {
        int count = 0;
        void Check(bool value, string message) { count++; if (!value) throw new InvalidOperationException(message); }
        Chainloader.PluginInfos.Clear();
        KnownBodyRules.Watch = false; KnownBodyRules.Shield = false;
        foreach (var mode in new[] { SprintMode.Automatic, SprintMode.Toggle, SprintMode.Hold })
        {
            var definition = new SkillDef { cancelSprintingOnActivation = true,
                activationState = new ActivationState { stateType = typeof(Shot) } };
            SkillCatalog.allSkillDefs = new[] { definition };
            var body = new CharacterBody { inputBank = new InputBankTest { moveVector = new Vector3 { z = 1 } },
                skillLocator = new SkillLocator(), healthComponent = new HealthComponent() };
            var main = new EntityStateMachine { Name = "Body", state = new GenericCharacterMain() };
            var weapon = new EntityStateMachine { Name = "Weapon", state = new Idle() };
            var slot = new GenericSkill { skillDef = definition, stateMachine = weapon };
            body.Components.Add(main); body.Components.Add(weapon); body.Components.Add(slot);
            body.skillLocator.primary = slot;
            var network = new NetworkUser { localUser = new LocalUser(), cameraRigController = new CameraRigController() };
            var player = new PlayerCharacterMasterController { master = new CharacterMaster { Body = body }, networkUser = network };
            var settings = new SprintSettings { Mode = mode };
            using var controller = new AutorunController(settings, new ManualLogSource());
            bool held = mode == SprintMode.Hold;
            Time.fixedTime = 10;
            Check(controller.Filter(false, player, held, mode == SprintMode.Toggle), mode + " initial running intent");
            Check(network.localUser.PassthroughReads == 0, mode + " unfocused input never queries UI passthrough");
            network.localUser.isUIFocused = true;
            body.inputBank.moveVector = default; // Native Update clears movement for blocking menus.
            for (int tick = 1; tick <= 10; tick++)
            {
                Time.fixedTime = 10 + tick * .01f;
                Check(controller.Filter(true, player, held, false), mode + " native sprint retained during UI focus");
            }
            Check(!controller.Filter(false, player, true, true), mode + " UI passes native input and ignores toggle presses");
            network.localUser.isUIFocused = false;
            body.inputBank.moveVector = new Vector3 { z = 1 };
            Time.fixedTime = 10.11f;
            Check(controller.Filter(false, player, held, false), mode + " closing UI resumes immediately without invented recovery delay");
            Check(settings.ModeReads == 1, mode + " unchanged configuration resolves mode once across all polls");

            // A scoreboard explicitly permits body movement even though it owns UI focus.
            network.localUser.isUIFocused = true;
            network.localUser.Passthrough = new RoR2.UI.UIInputPassthrough();
            Time.fixedTime = 11;
            body.inputBank.moveVector = default;
            Check(!controller.Filter(false, player, held, false), mode + " scoreboard stop releases sprint");
            Time.fixedTime = 11.02f;
            body.inputBank.moveVector = new Vector3 { z = 1 };
            Check(controller.Filter(false, player, held, false), mode + " scoreboard restart requests sprint without closing UI");
            Check(controller.Filter(false, player, held, true), mode + " focused scoreboard does not toggle intent on a sprint press");
            weapon.Main = false; weapon.state = new Shot();
            Check(!controller.Filter(true, player, held, false), mode + " scoreboard does not bypass blocking skills");
            weapon.Main = true; weapon.state = new Idle();
            Time.fixedTime = 11.05f;
            Check(!controller.Filter(false, player, held, false), mode + " scoreboard retains genuine skill recovery");
            Time.fixedTime = 11.18f;
            Check(controller.Filter(false, player, held, false), mode + " scoreboard resumes after genuine skill recovery");
            network.localUser.Passthrough.OnlyAllowMovement = false;
            Check(controller.Filter(false, player, held, false), mode + " unrestricted passthrough also permits sprint");
            network.localUser.Passthrough = null;
            Check(controller.Filter(false, player, held, false), mode + " focused UI with native movement does not require a selected-object passthrough marker");
            body.inputBank.moveVector = default;
            Check(!controller.Filter(false, player, held, false), mode + " focused movement stop remains stopped without marker");
            body.inputBank.moveVector = new Vector3 { z = 1 };
            Check(controller.Filter(false, player, held, false), mode + " focused movement restart resumes without marker");
            body.inputBank.moveVector = default;
            Check(!controller.Filter(false, player, held, false), mode + " switching to a blocking menu with native zero movement retains native input");
            network.localUser.isUIFocused = false;
            body.inputBank.moveVector = new Vector3 { z = 1 };
            Check(controller.Filter(false, player, held, false), mode + " closing blocking menu adds no new delay");
            int lookups = network.localUser.PassthroughReads;
            for (int tick = 0; tick < 100; tick++) controller.Filter(false, player, held, false);
            Check(network.localUser.PassthroughReads == lookups, mode + " normal gameplay never looks up UI passthrough");

            // Activation may arrive while the UI is open. Its real deadline must survive.
            Time.fixedTime = 20;
            network.localUser.isUIFocused = true;
            body.inputBank.moveVector = default;
            body.Activate(slot);
            controller.Filter(true, player, held, false);
            Time.fixedTime = 20.05f;
            network.localUser.isUIFocused = false;
            body.inputBank.moveVector = new Vector3 { z = 1 };
            Check(!controller.Filter(false, player, held, false), mode + " UI close preserves genuine skill recovery");
            Time.fixedTime = 20.16f;
            Check(controller.Filter(false, player, held, false), mode + " skill recovery still resumes normally");

            Time.fixedTime = 30;
            network.cameraRigController.isControlAllowed = false;
            Check(controller.Filter(true, player, held, false), mode + " unavailable camera keeps native controls");
            network.cameraRigController.isControlAllowed = true;
            Time.fixedTime = 30.05f;
            Check(!controller.Filter(false, player, held, false), mode + " camera recovery protection retained");
            Time.fixedTime = 30.16f;
            Check(controller.Filter(false, player, held, false), mode + " camera recovery expires normally");

            settings.Mode = SprintMode.Vanilla; settings.Revision++;
            Check(!controller.Filter(false, player, held, true) && settings.ModeReads == 2, mode + " config invalidation applies mode immediately");
            settings.Enabled.Item = false;
            Check(controller.Filter(true, player, false, false), mode + " disabled controller passes native input");
            controller.Dispose();
            Check(body.SubscriberCount == 0, mode + " controller disposes skill gate callback");
        }
        Console.WriteLine($"PASS: {count} production AutorunController assertions using engine/configuration doubles: blocking UI and movement passthrough, scoreboard stop/restart, preserved skill and camera recovery, all three autorun modes, config caching and cleanup.");
    }
}
