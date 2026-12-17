using HarmonyLib;
using UnityEngine;

[HarmonyPatch(typeof(ObjectUnloader), "CheckDistance")]
internal static class MultiplayerObjectUnloaderPatch
{
    private static bool Prefix(ObjectUnloader __instance)
    {
        return !LoadDistanceSystem.TryApplyObjectUnloader(__instance);
    }

    private static void Postfix(ObjectUnloader __instance)
    {
        LoadDistanceSystem.ApplyClientObjectUnloader(__instance);
    }
}

[HarmonyPatch(typeof(BodyScript), "FixedUpdate")]
internal static class MultiplayerNpcBodyFixedUpdateCullPatch
{
    private static bool Prefix(BodyScript __instance, out (bool Enabled, Vector2 Point)? __state)
    {
        __state = null;
        if (!LoadDistanceSystem.ShouldTickNpc(__instance)) return false;
        AdvancedLogicNpcMovement.ApplyGuidance(__instance);
        __state = AdvancedLogicNpcLook.Apply(__instance);
        return true;
    }

    private static Exception? Finalizer(BodyScript __instance, (bool Enabled, Vector2 Point)? __state, Exception? __exception)
    {
        if (__state is { } previous)
        {
            __instance.customLook = previous.Enabled;
            __instance.customLookPos = previous.Point;
        }
        return __exception;
    }
}

[HarmonyPatch(typeof(BodyScript), "EnterHalfControl")]
internal static class NpcHalfControlCulledStatePatch
{
    private static void Postfix(BodyScript __instance)
    {
        LoadDistanceSystem.MemorizeNpcHalfControl(__instance);
    }
}

[HarmonyPatch(typeof(BodyScript), "Update")]
internal static class MultiplayerNpcBodyUpdateCullPatch
{
    private static bool Prefix(BodyScript __instance)
    {
        return LoadDistanceSystem.ShouldTickNpc(__instance);
    }
}

[HarmonyPatch(typeof(LimbScript), "FixedUpdate")]
internal static class MultiplayerNpcLimbFixedUpdateCullPatch
{
    private static bool Prefix(LimbScript __instance)
    {
        return __instance == null || LoadDistanceSystem.ShouldTickNpc(__instance.body);
    }
}

[HarmonyPatch(typeof(DroppedWeapon), "Awake")]
internal static class MultiplayerDroppedWeaponAmmoIconPatch
{
    private static void Postfix(DroppedWeapon __instance)
    {
        WeaponPropRespawnSystem.TrackWeapon(__instance);
        if (!MultiplayerSession.IsInLobby || __instance == null) return;
        var icon = __instance.transform.Find("myAmmo");
        if (icon == null) return;
        icon.localPosition = Vector3.up * 0.6f;
        icon.localRotation = Quaternion.identity;
    }
}

[HarmonyPatch(typeof(CrateScript), "FixedUpdate")]
internal static class MultiplayerCrateTickCullPatch
{
    private static bool Prefix(CrateScript __instance)
    {
        return LoadDistanceSystem.ShouldTickWorld(__instance);
    }
}

[HarmonyPatch(typeof(MiniCrateSpawner), "Update")]
internal static class MultiplayerCrateSpawnerTickCullPatch
{
    private static bool Prefix(MiniCrateSpawner __instance, ref float ___curSpawnCool)
    {
        if (!MultiplayerSession.IsInLobby) return true;
        if (!LoadDistanceSystem.ShouldTickWorld(__instance)) return false;

        ___curSpawnCool -= Time.deltaTime;
        if (___curSpawnCool >= 0f || __instance.spawnCool == 0f) return false;

        ___curSpawnCool = __instance.spawnCool;
        TrySpawn(__instance);
        return false;
    }

    internal static void TrySpawn(MiniCrateSpawner spawner)
    {
        if (spawner == null || spawner.spawnPrefab == null)
            return;

        foreach (var collider in Physics2D.OverlapCircleAll(spawner.transform.position, 0.5f, LayerMask.GetMask("Ground")))
            if (collider.gameObject != spawner.gameObject)
                return;

        var renderer = spawner.GetComponent<SpriteRenderer>();
        if (renderer == null || !renderer.enabled) 
            return;

        var spawned = UnityEngine.Object.Instantiate(spawner.spawnPrefab, spawner.transform.position, spawner.transform.rotation);
        if (spawned == null)
            return;
            
        spawned.AddComponent<RuntimeSpawnedCrate>();
        GunsawMultiplayerPlugin.World.bodies.RegisterRuntimeWorldBodies(spawned);
    }
}

[HarmonyPatch(typeof(DroppedWeapon), "Update")]
internal static class MultiplayerDroppedWeaponTickCullPatch
{
    private static bool Prefix(DroppedWeapon __instance)
    {
        return LoadDistanceSystem.ShouldTickWorld(__instance);
    }
}

[HarmonyPatch(typeof(DoorScript), "FixedUpdate")]
internal static class MultiplayerDoorTickCullPatch
{
    private static bool Prefix(DoorScript __instance, bool ___hasStopped)
    {
        return !___hasStopped || LoadDistanceSystem.ShouldTickWorld(__instance);
    }
}

[HarmonyPatch(typeof(SawScript), "Update")]
internal static class MultiplayerSawTickCullPatch
{
    private static bool Prefix(SawScript __instance)
    {
        return LoadDistanceSystem.ShouldTickWorld(__instance);
    }
}

[HarmonyPatch(typeof(CustJoint), "FixedUpdate")]
internal static class MultiplayerJointTickCullPatch
{
    private static bool Prefix(CustJoint __instance)
    {
        return LoadDistanceSystem.ShouldTickWorld(__instance);
    }
}

[HarmonyPatch(typeof(FireScript), "Awake")]
internal static class MultiplayerFireRegistrationPatch
{
    private static void Postfix(FireScript __instance)
    {
        WorldReplication.RegisterRuntimeWorldFire(__instance);
    }
}
