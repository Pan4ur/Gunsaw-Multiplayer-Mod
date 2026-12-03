using System.Reflection;
using HarmonyLib;

[HarmonyPatch(typeof(BodyScript), nameof(BodyScript.Damaged))]
internal static class AdvancedLogicLocalWeaponHitPatch
{
    private static void Postfix(BodyScript __instance, bool __runOriginal)
    {
        if (__runOriginal) NetworkAvatarManager.ObserveLocalWeaponHit(__instance);
    }
}

[HarmonyPatch(typeof(BodyWepPickup), "Update")]
internal static class AdvancedLogicWeaponPickupActivityPatch
{
    private static void Prefix(bool ___pickingUp, out bool __state) => __state = ___pickingUp;

    private static void Postfix(BodyScript ___body, bool ___pickingUp, WeaponPreset ___pickupWep, bool __state)
    {
        if (!__state || ___pickingUp || ___body == null || ___body != PlayerScript.player?.bodyScript || ___pickupWep == null)
            return;
        var index = ___pickupWep.slot;
        if (index >= 0 && index < ___body.weapons.Count && ___body.weapons[index] == ___pickupWep)
            LogicTickService.PublishOwnerWeaponActivity(AdvancedWeaponActivity.PickedUp, ___pickupWep.name);
    }
}

[HarmonyPatch]
internal static class AdvancedLogicWeaponDropActivityPatch
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(BodyScript), nameof(BodyScript.DropWeapon));
        yield return AccessTools.Method(typeof(BodyScript), nameof(BodyScript.DropWeaponSingle));
        yield return AccessTools.Method(typeof(BodyScript), nameof(BodyScript.DropAllWeapons));
    }

    private static void Prefix(BodyScript __instance, MethodBase __originalMethod, out string[]? __state)
    {
        __state = null;
        if (__instance == null || __instance != PlayerScript.player?.bodyScript || __instance.weapons == null) return;
        if (__originalMethod.Name == nameof(BodyScript.DropAllWeapons))
        {
            __state = __instance.weapons.Where(preset => preset != null).Select(preset => preset.name).ToArray();
            return;
        }
        if (__instance.unarmed || __instance.weapon == null || __instance.weapon.stats == null) return;
        if (__originalMethod.Name == nameof(BodyScript.DropWeapon) ? __instance.dropWeapon : !__instance.weapon.dismembered)
            __state = [__instance.weapon.stats.name];
    }

    private static void Postfix(string[]? __state, bool __runOriginal)
    {
        if (!__runOriginal || __state == null) return;
        foreach (var weapon in __state)
            LogicTickService.PublishOwnerWeaponActivity(AdvancedWeaponActivity.Dropped, weapon);
    }
}
