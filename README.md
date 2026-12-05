# Independent Omni Sprint

Version **0.2.5** — omnidirectional sprint and a standalone, skill-aware autorun controller for Risk of Rain 2 / BepInEx 5.

This version replaces the need for SprintImprovements or another auto-sprint controller. No other sprint mod, R2API, survivor mod, or options-menu mod is required. Risk Of Options adds an optional in-game settings menu.

## Install or update in Gale

1. Disable **SprintImprovements**, the original **theMilkmen-OmniSprint**, and other auto-sprint controllers in this profile. If QualityOfRoR2 is installed, disable its integrated AutoSprint feature.
2. Import **IndependentOmniSprint-0.2.5-Gale.zip** as a local mod. Importing the same package name replaces the previous local version.
3. On your next normal game launch, choose your settings under **Settings > Mod Options > Independent Omni Sprint** when Risk Of Options is installed, or edit `BepInEx/config/local.IndependentOmniSprint.cfg`.

The ZIP has `manifest.json`, `README.md`, `icon.png`, and `IndependentOmniSprint.dll` directly at its root. Do not wrap them in another folder when repacking. Do not install the source ZIP or compiler reference assemblies as plugins.

No installed profile or existing mod configuration was changed while preparing this release. This is a local package with no public repository or Thunderstore listing yet.

## Four control modes

| Mode | Controls |
| --- | --- |
| **Automatic** (initial default) | Run whenever movement and skills permit it. Hold your normal sprint key to walk. |
| **Toggle** | Press sprint to switch running intent on or off. Skills and stopping pause running without clearing that intent. |
| **Hold** | Run while holding the normal sprint key, subject to skill and movement restrictions. |
| **Vanilla** | Leave the game's native sprint input unchanged. Omnidirectional permission is a separate setting. |

Keyboard and controller use the existing game binding. The current polled held/pressed values are read before the game's single sprint-button update; no second button update is generated.

## Global and per-survivor options

The global mode applies to every supported body unless overridden. After the survivor catalog loads, **Survivor Modes** exposes one dropdown per installed survivor prefab. `Inherit` uses the global mode and built-in exceptions; a specific mode overrides it. Prefab names are stable keys, such as `RA2ChronoBody` and `HunkBody`.

Settings include:

- Enable/disable the plugin, and enable/disable omnidirectional sprint separately.
- Automatic, Toggle, Hold, or Vanilla controls.
- Recovery delay after blocking skills/states (default **0.15 s**, range 0–2 s).
- Analog movement threshold (default **0.55**); native movement thresholds still apply.
- Toggle's initial intent, and whether to retain it across body changes while the same player controller persists.
- Whether an actual sprint-key press in Toggle/Hold may cancel an interruptible scope/channel. Automatic recovery never performs that cancellation.
- Manual Chrono teleport, per-survivor modes, additional body-mode overrides, and extra blocked state names.
- Optional body-setup logging; no per-frame diagnostic logging.

Changes apply live when an in-game config manager updates the entries. Otherwise save the file and restart normally. Disabling this plugin leaves native input and direction decisions unchanged; it does not remove intrinsic flags granted by the survivor or other mods.

```ini
[General]
Enabled = true

[Movement]
Omnidirectional = true

[Autorun]
Mode = Automatic
ResumeDelay = 0.15
MinimumMovement = 0.55
ToggleStartsOn = false
RememberToggleAcrossBodies = true

[Skills]
AllowManualSprintCancel = true

[Compatibility]
ChronoManualSprint = true
BodyModeOverrides =
BlockedStates =

[Diagnostics]
LogBodySetup = false

# Generated for installed survivors; example only:
[Survivor Modes]
RA2ChronoBody = Inherit
HunkBody = Inherit
```

Advanced `BodyModeOverrides` uses comma-separated exact prefab names, e.g. `HunkBody=Hold,RA2ChronoBody=Vanilla`. `BlockedStates` accepts full state type names; a trailing `*` matches a name prefix. Per-survivor dropdown choices take priority over the advanced override string, then the Chrono exception, then the global mode. Invalid override entries are ignored with a warning.

## Skill and movement protection

The controller reads skill sprint flags, current/queued state machines, ready held skill buttons, and authority-side skill activation events. An activation latch protects chained follow-up states until their machine returns to its main state. Agile weapon skills can keep running; sprint-sensitive skills pause automatic input, then resume after the recovery delay. Dynamic skill overrides are inspected as well.

Busy or unfamiliar body locomotion, stuns, remote-operated bodies, and flying controls remain under native control. Dead bodies, blocking UI, and unavailable camera controls do not receive automatic running decisions. Skills can still deliberately force sprint or cancel it through their own native logic: this plugin does **not** intercept `isSprinting` setters, change speed, make skills Agile, edit camera/animator parameters, or replace survivor state machines.

While UI is focused, autorun follows the movement vector already supplied to the body by the game's input path, including movement allowed with Tab open. It no longer rejects that movement because the selected UI object lacks a `UIInputPassthrough` component. In Automatic mode, stopping and starting movement again can resume sprint without closing Tab. Toggle retains its existing intent. The game's native button suppression still applies while UI has focus; the plugin does not read raw keys or manufacture toggle presses to bypass it. Hold mode uses the sprint input that the game makes available.

When focused UI has no movement above the configured threshold, sprint input stays native. The plugin does not supply movement to bypass a menu. UI focus does not start or extend the skill recovery timer. On closing blocking UI, running resumes on the next eligible input poll without an extra UI-induced pause. Genuine skill recovery, buffs, camera and locomotion restrictions are still checked when movement passes through UI. No UI component lookup, scene search, additional hook or background update is added. The movement vector follows the game's normal Update/FixedUpdate ordering; this is not a separate raw-input permission check.

### Known survivor and item cases

- **Chrono Legionnaire / Red Alert:** `RA2ChronoBody` inherits **Vanilla** by default because sprint activates teleport. With Red Alert's default release setting, hold sprint to aim the projection and release it to teleport. Other survivors keep autorun. An explicit per-survivor override can change this behavior.
- **HUNK:** SteadyAim and derived aim states receive conservative skill protection. Aim/camera controls and weapon-specific sprint restrictions remain HUNK's responsibility.
- **Enforcer mod 3.11.10:** native shield buffs pause automatic sprint requests so autorun does not automatically cancel the shield stance. Shield removal, skill behavior, and any actual manual sprint cancellation remain under the survivor's control.
- **Starstorm 2 / Watch Metronome:** direction permission does not depend on a persistent body flag. While its buff is active, normal eligible non-agile weapon skills retain the item's pseudo-Agile behavior; sprint-cancelable channels and explicit state exclusions remain protected. SS2's effects and animation handling are not replaced.

## Other auto-sprint mods

Use one controller. This version no longer installs the old adapters into SprintImprovements: it controls its own native input path.

If an active known controller is detected (SprintImprovements, score AutoSprint, RTAutoSprintEx, Always Auto Sprint, or QualityOfRoR2 AutoSprint), this plugin pauses **its own autorun** and logs the conflicting controller. Omnidirectional permission remains independent. The other mod's configuration is never changed automatically. Unknown controllers may still conflict, so disable overlapping features explicitly.

## Performance and failure handling

The native hooks validate their input structure before modification. Missing or ambiguous targets leave the affected feature inactive with an error. Autorun failures for a body instance fall back to native controls and log once instead of retrying every frame. Hooks and authority callbacks are removed on teardown.

Components and skill metadata are cached per body. Each state machine reuses its current type classification until its type or configuration changes. Effective survivor modes, squared movement thresholds and the global direction switch are cached; live setting changes invalidate the relevant values. Conflict detection rereads other controllers' configuration only after a change event. Its subscriptions are removed on teardown.

Dynamic SkillDefs, activation-state overrides, machine assignments, held buttons and buffs are still inspected live. No polling intervals, recovery timers or skill protections were relaxed. Configuration parsing and menu reflection occur outside the normal input loop; no scene scans, continuous flag restoration, or routine per-frame logging are added.

The 0.2.2 optimization pass used synthetic .NET 8 measurements with authored engine/configuration doubles: active-weapon inspection fell from 35.65 to 20.81 ns and a five-controller conflict check fell from 8.21 to 1.98 ns. Idle inspection measured 9.50 versus 8.91 ns. Each scenario used seven samples of one million calls after warmup with tiered compilation disabled. Both measured versions allocated zero managed bytes within those loops. These numbers concern isolated routines, not the whole controller or game: they do not measure Unity's native calls, Mono performance, frame time, FPS or total CPU usage. See `PERFORMANCE.md` and the raw measurements in the source archive.

## Validation and limits

Release compilation passed with zero errors/warnings. Offline checks preserved all original instructions and branch targets in the installed game's `GatherInputs` and `PollButtonInput`; no extra button push was added. There are **300 assertions** covering the production decision policy, skill gate, conflict guard and autorun controller with authored doubles, and executable synthetic input methods. Checks include focused movement and stop/restart without a selected-object passthrough marker, zero-movement blocking UI, preserved skill/camera recovery, same-state skill overrides, live conflict changes and cleanup. The no-marker movement regression fails against unchanged 0.2.4 and passes with the fix. This demonstrates the code-path defect in a fixture; it is not a runtime capture of the user's failing Tab state. The installed profile was confirmed to have loaded 0.2.4 successfully in Automatic mode. Optional menu signatures and 54 direct RoR2 member references were checked against installed libraries. A separate-directory build produced an identical DLL. The verifier also checks an actual MonoMod method copy, not just a method read from the game file.

These are offline checks, not gameplay tests. This autorun release was not loaded in Unity/BepInEx or tested in a live game or multiplayer. The user's earlier HUNK success was with the older direction-only version. No user test session is requested.

Custom survivors can implement sprint directly as an ability or conceal state transitions outside normal SkillDefs. Such cases may need a Vanilla override, state exclusion, or a future adapter. This release provides generic skill handling and known exceptions; it does not claim universal compatibility with every mod. Multiplayer input ownership and native networking are retained, but live co-op remains unverified.

## Build from the source archive

Requires **.NET SDK 8.0.427**, pinned in `global.json`. Run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

The output is `artifacts/IndependentOmniSprint.dll`. Direct/transitive dependencies are locked by version and package content hash; the first restore needs NuGet.org and the BepInEx feed. Game reference assemblies and loader libraries are compilation dependencies only, not plugin payloads.

Optional offline checks against your installed libraries:

```powershell
.\build.ps1 -GameAssembly 'X:\Steam\steamapps\common\Risk of Rain 2\Risk of Rain 2_Data\Managed\RoR2.dll' -OptionsAssembly 'X:\profile\BepInEx\plugins\RiskOfOptions\RiskOfOptions.dll'
```

`OptionsAssembly` is optional. Verification does not launch the game. See `VALIDATION.txt` in the source archive for the exact build hash and coverage.

## Changelog

### 0.2.5

- Use the body's existing movement input during UI focus instead of requiring a passthrough component on the currently selected UI object.
- Allow focused movement and stop/restart even if scoreboard selection changes or a UI mod supplies movement through another path.
- Preserve native input when focused UI supplies no movement, and retain skill/camera/locomotion protections and native button suppression.
- Remove the UI component lookup from the autorun loop; add no-marker movement regression checks.

### 0.2.4

- Respect native UI movement passthrough so Automatic sprint can resume after stopping with Tab still open.
- Keep blocking menus under native control and preserve native button suppression and toggle intent while focused.
- Continue checking skill, buff, locomotion and camera restrictions during scoreboard movement.
- Add scoreboard stop/restart, blocking-menu transition and UI-lookup regression coverage.

### 0.2.3

- Stop treating UI focus as a new blocking-skill cooldown, removing the artificial recovery pause after closing a focused scoreboard/menu.
- Preserve genuine skill deadlines, native input during UI focus and camera/locomotion protection.
- Add 66 production-controller regression assertions covering UI transitions, all three autorun modes, existing recovery protections, configuration caching and cleanup.

### 0.2.2

- Cache other autorun controllers' enabled state, updating on configuration change events.
- Cache effective survivor mode, squared movement threshold and global direction permission.
- Reuse state-machine type classifications and reduce repeated Unity object checks while keeping dynamic skill decisions live.
- Add cache invalidation, mutable skill and conflict-subscription regression coverage, plus opt-in synthetic timing/allocation measurements.
- Preserve all control modes, recovery timers and skill protections.

### 0.2.1

- Fix autorun hook installation when RuntimeDetour presents an instance method as a static copy with an explicit controller argument.
- Verify both native-instance and runtime-proxy input methods with executable fixtures.
- Initialize per-survivor options and known buff rules through the game load callback, without relying on attribute discovery.
- Retain existing user settings, including Toggle mode.


### 0.2.0

- Add standalone Automatic, Toggle, Hold and Vanilla modes.
- Add optional Risk Of Options controls and generated per-survivor choices.
- Add skill/state-aware pause and recovery, chained-state protection, analog threshold, and configurable manual skill cancellation.
- Include Chrono, HUNK aim, Enforcer shield and Watch Metronome handling.
- Pause built-in autorun when another known autorun is active.
- Remove the runtime integration dependency on SprintImprovements; no original auto-sprint implementation is bundled.

### 0.1.2

- Keep Chrono teleport manual when using SprintImprovements.

### 0.1.1

- Add SprintImprovements directional recovery compatibility.

### 0.1.0

- Initial independent omnidirectional input implementation.

## License

Newly authored source is MIT licensed. No third-party mod implementation, game DLL, or third-party artwork is bundled.
