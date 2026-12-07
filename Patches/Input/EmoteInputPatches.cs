using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

[HarmonyPatch]
internal static class EmoteInputPatches
{
    private static void SetAimRotation(BodyScript value, float rotation)
    {
        if (!PlayerEmotes.HoldsAim(value)) value.armRotation = rotation;
    }

    private static void SetLookPosition(BodyScript value, Vector2 position)
    {
        if (!PlayerEmotes.HoldsAim(value)) value.targetLookPos = position;
    }

    private static void SetFacing(BodyScript value, bool force)
    {
        if (!PlayerEmotes.HoldsAim(value)) value.SwitchDir(force);
    }

    [HarmonyPatch(typeof(PlayerScript), nameof(PlayerScript.Update)), HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> FreezeMenuAim(IEnumerable<CodeInstruction> instructions)
    {
        var rotation = AccessTools.Field(typeof(BodyScript), nameof(BodyScript.armRotation));
        var look = AccessTools.Field(typeof(BodyScript), nameof(BodyScript.targetLookPos));
        var facing = AccessTools.Method(typeof(BodyScript), nameof(BodyScript.SwitchDir));
        var mousePosition = AccessTools.PropertyGetter(typeof(Input), nameof(Input.mousePosition));
        var setAimRotation = AccessTools.Method(typeof(EmoteInputPatches), nameof(SetAimRotation));
        var setLookPosition = AccessTools.Method(typeof(EmoteInputPatches), nameof(SetLookPosition));
        var setFacing = AccessTools.Method(typeof(EmoteInputPatches), nameof(SetFacing));
        var aimMousePosition = AccessTools.Method(typeof(PlayerEmotes), nameof(PlayerEmotes.AimMousePosition));
        foreach (var instruction in instructions)
        {
            var replacement = instruction.StoresField(rotation) ? setAimRotation :
                instruction.StoresField(look) ? setLookPosition :
                instruction.Calls(facing) ? setFacing :
                instruction.Calls(mousePosition) ? aimMousePosition : null;
            if (replacement != null)
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = replacement;
            }

            yield return instruction;
        }
    }

    [HarmonyPatch(typeof(PlayerScript), "LateUpdate"), HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> FreezeMenuAimLate(IEnumerable<CodeInstruction> instructions) =>
        FreezeMenuAim(instructions);

    [HarmonyPatch(typeof(CameraFollow), "LateUpdate"), HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> FreezeCameraAim(IEnumerable<CodeInstruction> instructions) => FreezeMenuAim(instructions);

    [HarmonyPatch(typeof(PlayerScript), nameof(PlayerScript.Update)), HarmonyPrefix]
    private static void BeforePlayerUpdate(PlayerScript __instance, out (bool ScrollSwap, bool RestoreFire) __state)
    {
        __state = (__instance.scrollSwap, false);
        if (PlayerEmotes.CapturesMenuInput)
            __instance.scrollSwap = false;
        if ((PlayerEmotes.CapturesHelpClick || MultiplayerHud.CapturesHeadlessVoteClick) && __instance.keys != null &&
            __instance.keys.TryGetValue("Fire", out var fire) && fire == KeyCode.Mouse0)
        {
            __instance.keys["Fire"] = KeyCode.None;
            __state.RestoreFire = true;
        }
    }

    [HarmonyPatch(typeof(PlayerScript), nameof(PlayerScript.Update)), HarmonyFinalizer]
    private static void AfterPlayerUpdate(PlayerScript __instance, (bool ScrollSwap, bool RestoreFire) __state)
    {
        __instance.scrollSwap = __state.ScrollSwap;
        if (__state.RestoreFire) __instance.keys["Fire"] = KeyCode.Mouse0;
    }
}