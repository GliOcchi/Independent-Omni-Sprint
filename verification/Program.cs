using System;
using System.Linq;
using System.IO;
using IndependentOmniSprint;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;

if (args.Length < 1 || args.Length > 3) throw new ArgumentException("Verify <RoR2.dll> [RiskOfOptions.dll or -] [compiled plugin.dll]");
if (Environment.GetEnvironmentVariable("IOS_BENCHMARK") == "1")
{
    PerformanceChecks.Run();
    if (Environment.GetEnvironmentVariable("IOS_BENCHMARK_ONLY") == "1") return;
}
using var game = AssemblyDefinition.ReadAssembly(args[0]);
var main = game.MainModule.Types.Single(t => t.FullName == "EntityStates.GenericCharacterMain");
Check(main.Methods.Single(m => m.Name == "GatherInputs"), il => SprintConePatch.Apply(il, ReadFlags));
var controller = game.MainModule.Types.Single(t => t.FullName == "RoR2.PlayerCharacterMasterController");
Check(controller.Methods.Single(m => m.Name == "PollButtonInput"), il => AutorunInputPatch.Apply<object>(il, Filter));
using (var proxyGame = AssemblyDefinition.ReadAssembly(args[0]))
{
    var proxy = proxyGame.MainModule.Types.Single(t => t.FullName == "RoR2.PlayerCharacterMasterController").Methods.Single(m => m.Name == "PollButtonInput");
    InputFixtureChecks.MakeRuntimeProxy(proxy);
    Check(proxy, il => AutorunInputPatch.Apply<object>(il, Filter));
    Console.WriteLine("PASS: native input body also patches in RuntimeDetour's explicit-this static signature.");
}
foreach (uint flags in new uint[] { 0, 1, 32, uint.MaxValue })
{
    Require(SprintConePatch.ReadFlags(flags, false) == flags, "Disabled flag passthrough");
    Require((SprintConePatch.ReadFlags(flags, true) & ~32u) == (flags & ~32u), "Unrelated flag preservation");
}
PolicyChecks.Run();
GateChecks.Run();
ConflictChecks.Run();
ControllerChecks.Run();
InputFixtureChecks.Run();
if (args.Length >= 2 && args[1] != "-")
{
    using var options = AssemblyDefinition.ReadAssembly(args[1]);
    foreach (string name in new[] { "CheckBoxOption", "ChoiceOption", "FloatFieldOption", "StringInputFieldOption" })
        Require(options.MainModule.Types.Single(t => t.FullName == "RiskOfOptions.Options." + name).Methods.Any(m => m.IsConstructor && m.IsPublic && m.Parameters.Count == 1), "Options constructor missing: " + name);
    var manager = options.MainModule.Types.Single(t => t.FullName == "RiskOfOptions.ModSettingsManager");
    Require(manager.Methods.Count(m => m.IsPublic && m.IsStatic && m.Name == "AddOption" && m.Parameters.Count == 3) == 1, "Options registration signature changed");
    Console.WriteLine("PASS: optional installed Risk Of Options menu signatures.");
}
if (args.Length == 3)
{
    using var resolver = new DefaultAssemblyResolver();
    resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(args[0])));
    using var plugin = AssemblyDefinition.ReadAssembly(args[2], new ReaderParameters { AssemblyResolver = resolver });
    int count = 0;
    foreach (var member in plugin.MainModule.GetMemberReferences().Where(m => m.DeclaringType.Scope?.Name == "RoR2"))
    {
        count++;
        if (member is MethodReference mr)
        {
            Require(mr.Resolve() != null, "Native method missing: " + mr.FullName);
            Require(mr.Name != "set_isSprinting", "Plugin unexpectedly forces sprint state");
        }
        else if (member is FieldReference fr) Require(fr.Resolve() != null, "Native field missing: " + fr.FullName);
    }
    Require(!plugin.MainModule.AssemblyReferences.Any(a => a.Name == "SprintImprovements" || a.Name == "AutoSprint" || a.Name == "RTAutoSprintEx" || a.Name == "RA2Mod" || a.Name == "RiskOfOptions"), "Unexpected hard mod dependency");
    Console.WriteLine($"PASS: {count} compiled plugin RoR2 member references resolve against installed game; no direct isSprinting setter or hard auto-sprint/survivor/menu assembly dependency.");
}
Console.WriteLine("Offline checks only. No Unity, game session or BepInEx plugin runtime was launched.");

static void Check(MethodDefinition method, Action<ILContext> patch)
{
    using var context = new ILContext(method);
    var before = method.Body.Instructions.ToArray();
    var opcodes = before.Select(i => i.OpCode).ToArray();
    var operands = before.Select(i => i.Operand is Instruction[] targets ? targets.ToArray() : i.Operand).ToArray();
    int pushCount = before.Count(i => i.Operand is MethodReference m && m.Name == "PushState");
    context.Invoke(il => patch(il));
    int previous = -1;
    for (int i = 0; i < before.Length; i++)
    {
        int index = method.Body.Instructions.IndexOf(before[i]);
        Require(index > previous, "Original instruction order changed"); previous = index;
        bool operand = before[i].Operand is Instruction[] targets && operands[i] is Instruction[] old ? targets.SequenceEqual(old) : Equals(before[i].Operand, operands[i]);
        Require(before[i].OpCode == opcodes[i] && operand, "Original instruction/branch changed: " + i);
    }
    var inserted = method.Body.Instructions.Where(i => !before.Contains(i)).ToArray();
    Require(inserted.Count(i => i.OpCode == OpCodes.Call) == 1, "Expected one inserted callback");
    Require(inserted.All(i => i.OpCode != OpCodes.Stfld && i.OpCode != OpCodes.Stsfld), "Unexpected inserted field write");
    Require(method.Body.Instructions.Count(i => i.Operand is MethodReference m && m.Name == "PushState") == pushCount, "Extra input PushState inserted");
    Console.WriteLine($"PASS: {method.FullName}: {before.Length} originals and all branch/switch targets preserved; {inserted.Length} insertions, one callback, no extra button writes.");
}
static uint ReadFlags(uint flags) => SprintConePatch.ReadFlags(flags, true);
static bool Filter(bool vanilla, object controller, bool held, bool pressed) => vanilla;
static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
