using System;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;

namespace IndependentOmniSprint;

internal static class AutorunInputPatch
{
    // Filter the one existing sprint PushState; never synthesize a second button update.
    internal static void Apply<T>(ILContext il, Func<bool, T, bool, bool, bool> filter)
    {
        // RuntimeDetour presents instance methods as static DMD copies with an
        // explicit controller argument. In either form, arg0 is the controller.
        bool instance = il.Method.HasThis && il.Method.Parameters.Count == 0;
        bool proxy = !il.Method.HasThis && il.Method.Parameters.Count == 1 &&
            il.Method.Parameters[0].ParameterType.FullName == "RoR2.PlayerCharacterMasterController";
        if ((!instance && !proxy) || il.Method.ReturnType.FullName != "System.Void")
            throw new InvalidOperationException("Unexpected native poll method signature: " + il.Method.FullName);
        var code = il.Body.Instructions;
        int pollLocal = -1, pressMatch = -1, sprintAddress = -1, push = -1;
        FieldReference pollSprint = null, pressField = null, heldField = null;
        for (int i = 0; i + 2 < code.Count; i++)
        {
            int candidate = -1;
            if (code[i].MatchLdloc(out candidate) && code[i + 1].OpCode == OpCodes.Ldfld &&
                code[i + 1].Operand is FieldReference field && field.Name == "sprint" &&
                (field.FieldType.FullName == "RoR2.PlayerCharacterMasterController/ButtonBuffer/PollResult" ||
                 (field.DeclaringType is GenericInstanceType container && container.GenericArguments.Count == 1 &&
                  container.GenericArguments[0].FullName == "RoR2.PlayerCharacterMasterController/ButtonBuffer/PollResult")) &&
                code[i + 2].OpCode == OpCodes.Ldfld && code[i + 2].Operand is FieldReference pressed && pressed.Name == "justPressed")
            {
                if (pressMatch >= 0) throw new InvalidOperationException("Ambiguous sprint poll-result read.");
                pressMatch = i;
                pollLocal = candidate;
                pollSprint = field;
                pressField = pressed;
            }
            if (code[i].OpCode == OpCodes.Ldflda && code[i].Operand is FieldReference address &&
                address.DeclaringType.FullName == "RoR2.InputBankTest" && address.Name == "sprint")
            {
                if (sprintAddress >= 0) throw new InvalidOperationException("Ambiguous sprint input write.");
                sprintAddress = i;
            }
            if (code[i].Operand is FieldReference held && held.Name == "value" &&
                held.DeclaringType.FullName == "RoR2.PlayerCharacterMasterController/ButtonBuffer/PollResult") heldField = held;
        }
        if (pollLocal < 0 || sprintAddress < 0 || heldField == null)
            throw new InvalidOperationException($"Native sprint input structure changed (poll={pollLocal}, sprint={sprintAddress}, held={heldField != null}).");
        for (int i = sprintAddress + 1; i < code.Count; i++)
        {
            if (code[i].Operand is MethodReference method && method.DeclaringType.FullName == "RoR2.InputBankTest/ButtonState" && method.Name == "PushState")
            { push = i; break; }
            if (code[i].OpCode == OpCodes.Ldflda && code[i].Operand is FieldReference next && next.DeclaringType.FullName == "RoR2.InputBankTest")
                throw new InvalidOperationException("Sprint write missing before next input button.");
            if (code[i].OpCode.FlowControl == FlowControl.Branch || code[i].OpCode == OpCodes.Ret)
                throw new InvalidOperationException("Unexpected branch before sprint input write.");
        }
        if (push < 0) throw new InvalidOperationException("Native sprint PushState not found.");
        var cursor = new ILCursor(il) { Index = push };
        cursor.Emit(OpCodes.Ldarg_0);
        cursor.Emit(OpCodes.Ldloc, il.Body.Variables[pollLocal]);
        cursor.Emit(OpCodes.Ldfld, pollSprint);
        cursor.Emit(OpCodes.Ldfld, heldField);
        cursor.Emit(OpCodes.Ldloc, il.Body.Variables[pollLocal]);
        cursor.Emit(OpCodes.Ldfld, pollSprint);
        cursor.Emit(OpCodes.Ldfld, pressField);
        cursor.EmitDelegate(filter);
    }
}
