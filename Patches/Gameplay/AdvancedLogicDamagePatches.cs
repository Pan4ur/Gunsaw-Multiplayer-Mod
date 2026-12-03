using System.Reflection.Emit;
using HarmonyLib;

[HarmonyPatch(typeof(WeaponScript), "Shoot")]
internal static class AdvancedLogicDamagePatch
{
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var health = AccessTools.Field(typeof(BodyScript), nameof(BodyScript.health));
        var isCritical = AccessTools.Field(typeof(LimbScript), nameof(LimbScript.isCritical));
        var damaged = AccessTools.Method(typeof(BodyScript), nameof(BodyScript.Damaged));
        var setHealth = AccessTools.Method(typeof(NetworkAvatarManager), nameof(NetworkAvatarManager.SetShotHealth));
        var report = AccessTools.Method(typeof(NetworkAvatarManager), nameof(NetworkAvatarManager.ReportShotDamage));
        var code = instructions.ToList();
        for (var index = 0; index < code.Count; index++)
        {
            var instruction = code[index];
            if (instruction.opcode == OpCodes.Stfld && Equals(instruction.operand, health))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = setHealth;
            }
            if (index + 1 >= code.Count || !instruction.LoadsField(isCritical) || !code[index + 1].Calls(damaged)) continue;
            instruction.opcode = OpCodes.Nop;
            instruction.operand = null;
            code[index + 1].opcode = OpCodes.Call;
            code[index + 1].operand = report;
        }
        return code;
    }
}
