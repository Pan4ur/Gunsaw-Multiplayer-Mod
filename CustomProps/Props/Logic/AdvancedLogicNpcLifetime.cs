using HarmonyLib;
using UnityEngine;

internal sealed class AdvancedLogicNpcLifetime : MonoBehaviour
{
    private AdvancedLogicRuntime? runtime;
    private AdvancedLogicValue npc;

    internal void Bind(AdvancedLogicRuntime owner, AdvancedLogicValue target)
    {
        runtime = owner;
        npc = target;
    }

    private void OnDestroy() => runtime?.QueueNpcEvent("DESTROYED", npc, new AdvancedLogicValue((Vector2)transform.position));
}

[HarmonyPatch(typeof(BodyScript), "Start")]
internal static class AdvancedLogicOfflineNpcStartPatch
{
    private static void Postfix(BodyScript __instance)
    {
        if (!MultiplayerSession.IsActive) LogicTickService.PublishNpcActivity("SPAWNED", __instance);
    }
}

[HarmonyPatch(typeof(BodyScript), nameof(BodyScript.Damaged))]
internal static class AdvancedLogicNpcDamagedPatch
{
    [HarmonyPriority(Priority.Last)]
    private static void Prefix(BodyScript __instance)
    {
        if (__instance.isAlive) LogicTickService.PublishNpcActivity("DAMAGED", __instance);
    }
}

[HarmonyPatch(typeof(BodyScript), nameof(BodyScript.Death))]
internal static class AdvancedLogicNpcDeathPatch
{
    private static void Prefix(BodyScript __instance, out bool __state) => __state = __instance.isAlive;

    private static void Postfix(BodyScript __instance, bool __state)
    {
        if (__state && !__instance.isAlive) LogicTickService.PublishNpcActivity("KILLED", __instance);
    }
}
