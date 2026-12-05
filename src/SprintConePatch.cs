using System;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;

namespace IndependentOmniSprint;

// Kept independent of Unity so the actual manipulator can be checked offline.
internal static class SprintConePatch
{
    internal const int SprintAnyDirection = 0x20;

    internal static uint ReadFlags(uint flags, bool enabled) =>
        enabled ? flags | SprintAnyDirection : flags;

    internal static void Apply(ILContext il, Func<uint, uint> readFlags)
    {
        var instructions = il.Body.Instructions;
        int match = -1;
        for (int i = 0; i + 2 < instructions.Count; i++)
        {
            if (instructions[i].OpCode != OpCodes.Ldfld ||
                !(instructions[i].Operand is FieldReference field) ||
                field.DeclaringType.FullName != "RoR2.CharacterBody" ||
                field.Name != "bodyFlags" ||
                !instructions[i + 1].MatchLdcI4(SprintAnyDirection) ||
                instructions[i + 2].OpCode != OpCodes.And)
                continue;

            if (match >= 0)
                throw new InvalidOperationException("Ambiguous sprint flag check; refusing to patch.");
            match = i;
        }

        // Validate before changing anything. Unknown game versions remain unmodified.
        if (match < 0)
            throw new InvalidOperationException("Sprint flag check not found; refusing to patch.");

        var cursor = new ILCursor(il) { Index = match + 1 };
        cursor.EmitDelegate(readFlags);
    }
}
