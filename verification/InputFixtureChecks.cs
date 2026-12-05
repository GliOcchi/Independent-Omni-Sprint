using System;
using System.IO;
using System.Linq;
using System.Reflection;
using IndependentOmniSprint;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.Utils;
using TA = Mono.Cecil.TypeAttributes;
using MA = Mono.Cecil.MethodAttributes;
using FA = Mono.Cecil.FieldAttributes;

internal static class InputFixtureChecks
{
    internal static void Run()
    {
        CheckRuntimeCopy();
        RunShape(false);
        RunShape(true);
    }
    private static void RunShape(bool runtimeProxy)
    {
        using var assembly = CreateFixture();
        var method = assembly.MainModule.Types.Single(t => t.Name == "PlayerCharacterMasterController").Methods.Single(m => m.Name == "PollButtonInput");
        if (runtimeProxy) MakeRuntimeProxy(method);
        using (var context = new ILContext(method))
            context.Invoke(il => AutorunInputPatch.Apply<object>(il, InputFixtureCallback.Filter));
        using var stream = new MemoryStream();
        assembly.Write(stream);
        var runtime = Assembly.Load(stream.ToArray());
        var controllerType = runtime.GetType("RoR2.PlayerCharacterMasterController");
        var bankType = runtime.GetType("RoR2.InputBankTest");
        var buttonType = bankType.GetNestedType("ButtonState");
        var poll = controllerType.GetMethod("PollButtonInput");
        var controller = Activator.CreateInstance(controllerType);
        var bank = Activator.CreateInstance(bankType);
        controllerType.GetField("bodyInputs").SetValue(controller, bank);
        int assertions = 0;
        foreach (bool enabled in new[] { false, true })
        foreach (bool vanilla in new[] { false, true })
        foreach (bool held in new[] { false, true })
        foreach (bool pressed in new[] { false, true })
        {
            InputFixtureCallback.Enabled = enabled;
            InputFixtureCallback.Calls = 0;
            buttonType.GetField("Count").SetValue(null, 0);
            controllerType.GetField("Held").SetValue(controller, held);
            controllerType.GetField("Pressed").SetValue(controller, pressed);
            controllerType.GetField("Vanilla").SetValue(controller, vanilla);
            poll.Invoke(runtimeProxy ? null : controller, runtimeProxy ? new[] { controller } : null);
            var button = bankType.GetField("sprint").GetValue(bank);
            Require((bool)buttonType.GetField("Down").GetValue(button) == (enabled ? held ^ pressed : vanilla), "Filtered button value/disabled passthrough");
            Require(InputFixtureCallback.Calls == 1 && (int)buttonType.GetField("Count").GetValue(null) == 1, "Expected exactly one filter and one native button push");
            Require(InputFixtureCallback.Held == held && InputFixtureCallback.Pressed == pressed && ReferenceEquals(InputFixtureCallback.Controller, controller), "Current raw snapshot/controller passed incorrectly");
            assertions += 3;
        }
        Rejection(false); Rejection(true);
        Console.WriteLine($"PASS: {assertions} executable input-fixture assertions ({(runtimeProxy ? "RuntimeDetour static proxy" : "native instance")}): correct stack, held/pressed snapshot, one push, disabled passthrough; invalid targets rejected.");
    }

    private static void CheckRuntimeCopy()
    {
        // Use an untouched original, as ILHook.Context.Refresh does before applying its chain.
        using var original = CreateFixture();
        using var bytes = new MemoryStream();
        original.Write(bytes);
        var method = Assembly.Load(bytes.ToArray()).GetType("RoR2.PlayerCharacterMasterController").GetMethod("PollButtonInput");
        using var copy = new DynamicMethodDefinition(method);
        Require(!copy.Definition.HasThis && copy.Definition.Parameters.Count == 1,
            "RuntimeDetour method-copy signature differs from expected explicit this");
        using var context = new ILContext(copy.Definition);
        context.Invoke(il => AutorunInputPatch.Apply<object>(il, InputFixtureCallback.Filter));
        Console.WriteLine("PASS: production filter patches an actual MonoMod DynamicMethodDefinition copy of an untouched instance fixture.");
    }

    internal static void MakeRuntimeProxy(MethodDefinition method)
    {
        method.HasThis = false;
        method.Attributes |= MA.Static;
        method.Parameters.Insert(0, new ParameterDefinition("self", Mono.Cecil.ParameterAttributes.None, method.DeclaringType));
    }

    private static void Rejection(bool ambiguous)
    {
        using var assembly = CreateFixture();
        var method = assembly.MainModule.Types.Single(t => t.Name == "PlayerCharacterMasterController").Methods.Single(m => m.Name == "PollButtonInput");
        var field = method.Body.Instructions.Single(i => i.OpCode == OpCodes.Ldflda && i.Operand is FieldReference f && f.DeclaringType.FullName == "RoR2.InputBankTest");
        if (ambiguous) method.Body.Instructions.Insert(0, Instruction.Create(OpCodes.Ldflda, (FieldReference)field.Operand));
        else method.Body.Instructions.Remove(field);
        var before = method.Body.Instructions.ToArray();
        using var context = new ILContext(method);
        bool rejected = false;
        try { AutorunInputPatch.Apply<object>(context, InputFixtureCallback.Filter); }
        catch (InvalidOperationException) { rejected = true; }
        Require(rejected && before.SequenceEqual(method.Body.Instructions), "Invalid input shape changed instructions");
    }

    private static AssemblyDefinition CreateFixture()
    {
        var assembly = AssemblyDefinition.CreateAssembly(new AssemblyNameDefinition("InputFixture", new Version(1, 0)), "InputFixture", ModuleKind.Dll);
        var m = assembly.MainModule;
        var obj = m.ImportReference(typeof(object));
        var val = m.ImportReference(typeof(ValueType));
        var boolType = m.ImportReference(typeof(bool));
        var controller = new TypeDefinition("RoR2", "PlayerCharacterMasterController", TA.Public | TA.Class, obj);
        var bank = new TypeDefinition("RoR2", "InputBankTest", TA.Public | TA.Class, obj);
        m.Types.Add(controller); m.Types.Add(bank);
        Constructor(controller, m); Constructor(bank, m);
        var buffer = new TypeDefinition("", "ButtonBuffer", TA.NestedPublic | TA.Sealed | TA.SequentialLayout, val);
        var result = new TypeDefinition("", "PollResult", TA.NestedPublic | TA.Sealed | TA.SequentialLayout, val);
        controller.NestedTypes.Add(buffer); buffer.NestedTypes.Add(result);
        var held = new FieldDefinition("value", FA.Public, boolType);
        var pressed = new FieldDefinition("justPressed", FA.Public, boolType);
        result.Fields.Add(held); result.Fields.Add(pressed);
        var snapshot = new TypeDefinition("Fixtures", "Snapshot", TA.Public | TA.Sealed | TA.SequentialLayout, val);
        m.Types.Add(snapshot);
        var sprintResult = new FieldDefinition("sprint", FA.Public, result); snapshot.Fields.Add(sprintResult);
        var button = new TypeDefinition("", "ButtonState", TA.NestedPublic | TA.Sealed | TA.SequentialLayout, val); bank.NestedTypes.Add(button);
        var down = new FieldDefinition("Down", FA.Public, boolType); button.Fields.Add(down);
        var count = new FieldDefinition("Count", FA.Public | FA.Static, m.ImportReference(typeof(int))); button.Fields.Add(count);
        var sprint = new FieldDefinition("sprint", FA.Public, button); bank.Fields.Add(sprint);
        var inputs = new FieldDefinition("bodyInputs", FA.Public, bank); controller.Fields.Add(inputs);
        var sourceHeld = new FieldDefinition("Held", FA.Public, boolType); controller.Fields.Add(sourceHeld);
        var sourcePressed = new FieldDefinition("Pressed", FA.Public, boolType); controller.Fields.Add(sourcePressed);
        var sourceVanilla = new FieldDefinition("Vanilla", FA.Public, boolType); controller.Fields.Add(sourceVanilla);
        var push = new MethodDefinition("PushState", MA.Public, m.TypeSystem.Void);
        push.Parameters.Add(new ParameterDefinition(boolType)); button.Methods.Add(push);
        var p = push.Body.GetILProcessor();
        p.Emit(OpCodes.Ldarg_0); p.Emit(OpCodes.Ldarg_1); p.Emit(OpCodes.Stfld, down);
        p.Emit(OpCodes.Ldsfld, count); p.Emit(OpCodes.Ldc_I4_1); p.Emit(OpCodes.Add); p.Emit(OpCodes.Stsfld, count); p.Emit(OpCodes.Ret);
        var poll = new MethodDefinition("PollButtonInput", MA.Public, m.TypeSystem.Void); controller.Methods.Add(poll);
        poll.Body.InitLocals = true;
        var local = new VariableDefinition(snapshot); poll.Body.Variables.Add(local);
        var il = poll.Body.GetILProcessor();
        il.Emit(OpCodes.Ldloca, local); il.Emit(OpCodes.Ldflda, sprintResult); il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, sourceHeld); il.Emit(OpCodes.Stfld, held);
        il.Emit(OpCodes.Ldloca, local); il.Emit(OpCodes.Ldflda, sprintResult); il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, sourcePressed); il.Emit(OpCodes.Stfld, pressed);
        il.Emit(OpCodes.Ldloc, local); il.Emit(OpCodes.Ldfld, sprintResult); il.Emit(OpCodes.Ldfld, pressed); il.Emit(OpCodes.Pop);
        il.Emit(OpCodes.Ldloc, local); il.Emit(OpCodes.Ldfld, sprintResult); il.Emit(OpCodes.Ldfld, held); il.Emit(OpCodes.Pop);
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, inputs); il.Emit(OpCodes.Ldflda, sprint);
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, sourceVanilla); il.Emit(OpCodes.Call, push); il.Emit(OpCodes.Ret);
        return assembly;
    }
    private static void Constructor(TypeDefinition type, ModuleDefinition module)
    {
        var ctor = new MethodDefinition(".ctor", MA.Public | MA.SpecialName | MA.RTSpecialName, module.TypeSystem.Void); type.Methods.Add(ctor);
        var il = ctor.Body.GetILProcessor(); il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Call, module.ImportReference(typeof(object).GetConstructor(Type.EmptyTypes))); il.Emit(OpCodes.Ret);
    }
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}

public static class InputFixtureCallback
{
    public static bool Enabled, Held, Pressed;
    public static int Calls;
    public static object Controller;
    public static bool Filter(bool vanilla, object controller, bool held, bool pressed)
    { Calls++; Controller = controller; Held = held; Pressed = pressed; return Enabled ? held ^ pressed : vanilla; }
}
