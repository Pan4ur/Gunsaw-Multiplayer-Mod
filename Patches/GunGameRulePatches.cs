using HarmonyLib;
using System.Reflection.Emit;
using UnityEngine;

[HarmonyPatch(typeof(BodyWepPickup), "Update")]
internal static class GunGamePickupPatch
{
    /*
    [Harmony dif]
    --- BodyWepPickup.Update
    +++ BodyWepPickup.Update (patched)
    @@
    - Input.GetKeyDown(key)
    + GunGameRule.PickupKeyDown(key)
    */
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var pickupKey = AccessTools.Method(typeof(Input), nameof(Input.GetKeyDown), new[] { typeof(KeyCode) });
        var guardedKey = AccessTools.Method(typeof(GunGameRule), nameof(GunGameRule.PickupKeyDown));
        var pickingUp = AccessTools.Field(typeof(BodyWepPickup), "pickingUp");
        var currentDrop = AccessTools.Field(typeof(BodyWepPickup), nameof(BodyWepPickup.curDrop));
        var pickupCandidate = AccessTools.Method(typeof(DroppedWeaponReplication), nameof(DroppedWeaponReplication.PickupCandidate));
        var checkCandidate = false;
        var foundCandidate = false;
        foreach (var instruction in instructions)
        {
            if (!foundCandidate && instruction.LoadsField(pickingUp)) checkCandidate = true;
            if (checkCandidate && instruction.LoadsField(currentDrop))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = pickupCandidate;
                checkCandidate = false;
                foundCandidate = true;
            }
            if (Equals(instruction.operand, pickupKey))
            {
                instruction.opcode = OpCodes.Ldarg_0;
                instruction.operand = null;
                yield return instruction;
                yield return new CodeInstruction(OpCodes.Call, guardedKey);
                continue;
            }
            yield return instruction;
        }
    }
}
