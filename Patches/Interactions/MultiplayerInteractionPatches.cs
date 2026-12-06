using HarmonyLib;
using UnityEngine;

[HarmonyPatch(typeof(QDoorOpen), "Update")]
internal static class ClientProximityDoorPatch
{
    private static bool Prefix(QDoorOpen __instance)
    {
        if (!MultiplayerSession.IsConnected || MultiplayerSession.IsHost) return true;
        if (!Input.GetKeyDown(KeyCode.Q)) return false;
        var player = PlayerScript.player;
        var body = player == null ? null : player.bodyScript;
        if (body != null && body.isAlive && __instance != null &&
            ((Vector2)body.transform.position - (Vector2)__instance.transform.position).sqrMagnitude < 784f &&
            GunsawMultiplayerPlugin.World != null)
            GunsawMultiplayerPlugin.World.QueueDoorActivation(__instance);
        return false;
    }
}

[HarmonyPatch(typeof(ActivateZoneScript), "OnTriggerEnter2D")]
internal static class ClientActivationZonePatch
{
    private static bool Prefix(ActivateZoneScript __instance, Collider2D collision)
    {
        if (!MultiplayerSession.IsConnected || MultiplayerSession.IsHost) return true;
        var player = PlayerScript.player;
        var body = player == null ? null : player.bodyScript;
        if (__instance == null || collision == null || body == null ||
            collision.transform.root != body.transform.root) return false;
        if (GunsawMultiplayerPlugin.World != null)
            GunsawMultiplayerPlugin.World.QueueZoneActivation(__instance);
        return false;
    }
}

[HarmonyPatch(typeof(ActivateZoneScript), "OnTriggerEnter2D")]
internal static class HostActivationZonePatch
{
    private static bool Prefix(ActivateZoneScript __instance, Collider2D collision)
    {
        if (!MultiplayerSession.IsConnected || !MultiplayerSession.IsHost) return true;

        var npcBody = collision?.GetComponent<BodyScript>() ?? collision?.GetComponent<LimbScript>()?.body;
        if (npcBody != null && NpcReplication.IsHostNpc(npcBody))
            return true;

        var body = PlayerScript.player == null ? null : PlayerScript.player.bodyScript;
        if (__instance == null || collision == null || body == null || collision.transform.root != body.transform.root)
            return false;
        
        GunsawMultiplayerPlugin.World?.ActivateLocalZone(__instance, false);
        return false;
    }
}

[HarmonyPatch(typeof(WeaponScript), "DoWound")]
internal static class MultiplayerPlayerWoundPatch
{
    private static void Prefix(LimbScript limb,
        out NetworkAvatarManager.TargetScreenEffectState __state)
    {
        __state = NetworkAvatarManager.BeginTargetScreenEffect(limb == null ? null : limb.body);
    }

    private static void Postfix(WeaponScript __instance, LimbScript limb, Vector2 hitpoint,
        Vector2 dir, GameObject splash)
    {
        NetworkAvatarManager.RecordRemoteWound(__instance, limb, hitpoint, dir, splash);
    }

    private static Exception Finalizer(Exception __exception,
        NetworkAvatarManager.TargetScreenEffectState __state)
    {
        NetworkAvatarManager.EndTargetScreenEffect(__state);
        return __exception;
    }
}

[HarmonyPatch(typeof(VehiclePart), "Start")]
internal static class MultiplayerVehiclePartStartPatch
{
    private static void Postfix(VehiclePart __instance) => NetworkAvatarManager.IgnoreRemoteVehicleCollisions(__instance.rb);
}

[HarmonyPatch(typeof(VehiclePart), "OnCollisionEnter2D")]
internal static class MultiplayerVehicleCollisionPatch
{
    private static bool Prefix(VehiclePart __instance, Collision2D col)
    {
        if (!MultiplayerSession.IsConnected) return true;
        if (__instance == null || col == null || col.contactCount == 0)
            return false;
        var isHost = MultiplayerSession.IsHost;
        if (__instance.isWheel || __instance.vehicle == null) return isHost;
        var hitBody = col.collider == null ? null : col.collider.GetComponentInParent<BodyScript>();
        if (hitBody == null && col.collider != null)
            hitBody = col.collider.GetComponentInParent<LimbScript>()?.body;
        if (hitBody != null && hitBody.inVehicle && hitBody.curVehicle == __instance.vehicle) return false;
        var normal = col.GetContact(0).normal;
        var impact = Mathf.Abs(Vector3.Dot(col.relativeVelocity, normal));
        if (!isHost)
        {
            var localPlayer = PlayerScript.player?.bodyScript;
            if (__instance.dmgcooldown > 0f || localPlayer == null || !localPlayer.isAlive ||
                col.collider == null || col.collider.transform.root != localPlayer.transform.root) return false;

            __instance.dmgcooldown = 0.3f;
            if (!(impact > 6f)) return false;

            var world = GunsawMultiplayerPlugin.World;
            world?.QueueVehicleDamage(__instance, impact, true, CaptureContact(__instance.rb, col));
            var velocity = __instance.rb.velocity;
            if (world != null && world.bodies.renderedVelocities.TryGetValue(__instance.rb, out var renderedVelocity))
                velocity = renderedVelocity;
            if (hitBody == localPlayer && __instance.doBodyDamage && __instance.health > 0f && velocity.sqrMagnitude > 36f)
            {
                var position = __instance.transform.position;
                NetworkAvatarManager.ApplyVehicleImpact(localPlayer, new VehicleImpactPacket(impact, position.x, position.y, true));
            }
            return false;
        }
        if (__instance.dmgcooldown <= 0f && __instance.doBodyDamage && __instance.health > 0f && impact > 6f)
            NetworkAvatarManager.RouteVehicleImpact(hitBody, impact, __instance.transform.position, -normal * impact);
        var localBody = PlayerScript.player?.bodyScript;
        if (impact > 28f)
        {
            if (KartPassengers.IsProtectedPassenger(localBody) && localBody.curVehicle == __instance.vehicle)
                localBody.ExitVehicle();
            NetworkAvatarManager.EjectRemoteVehicleOccupants(__instance.vehicle);
        }
        return true;
    }

    private static VehicleCollisionContact? CaptureContact(Rigidbody2D body, Collision2D collision)
    {
        if (WorldBodyReplication.IsDetachedVehiclePart(body)) return null;

        var impulse = Vector2.zero;
        var weightedPoint = Vector2.zero;
        var totalNormalImpulse = 0f;
        var playerCenter = (Vector2)collision.collider.bounds.center;
        for (var index = 0; index < collision.contactCount; index++)
        {
            var contact = collision.GetContact(index);
            var direction = Vector2.Dot(contact.normal, contact.point - playerCenter) >= 0f ? contact.normal : -contact.normal;
            impulse += direction * contact.normalImpulse;
            weightedPoint += contact.point * contact.normalImpulse;
            totalNormalImpulse += contact.normalImpulse;
        }

        if (!(totalNormalImpulse > 0f)) return null;
        var inverseRotation = Quaternion.Euler(0f, 0f, -body.rotation);
        var localPoint = (Vector2)(inverseRotation * (weightedPoint / totalNormalImpulse - body.position));
        var localImpulse = (Vector2)(inverseRotation * impulse);
        return new VehicleCollisionContact(localPoint.x, localPoint.y, localImpulse.x, localImpulse.y);
    }
}

[HarmonyPatch(typeof(VehiclePart), "Damage")]
internal static class ClientVehicleDamagePatch
{
    private static bool Prefix(VehiclePart __instance, float dmg)
    {
        if (!MultiplayerSession.IsConnected || MultiplayerSession.IsHost) return true;
        if (__instance != null && dmg > 0f && GunsawMultiplayerPlugin.World != null)
            GunsawMultiplayerPlugin.World.QueueVehicleDamage(__instance, dmg, false);
        return false;
    }
}

[HarmonyPatch(typeof(DroneScript), "Damage")]
internal static class ClientDroneDamagePatch
{
    private static bool Prefix(DroneScript __instance, float dmg)
    {
        if (!MultiplayerSession.IsConnected || MultiplayerSession.IsHost) return true;
        if (__instance != null && dmg > 0f && GunsawMultiplayerPlugin.World != null)
            GunsawMultiplayerPlugin.World.QueueDroneDamage(__instance, dmg);
        return false;
    }
}

[HarmonyPatch(typeof(DroneScript), "OnCollisionEnter2D")]
internal static class ClientDroneCollisionPatch
{
    private static bool Prefix(DroneScript __instance, Collision2D col)
    {
        if (!MultiplayerSession.IsConnected || MultiplayerSession.IsHost) return true;
        if (__instance == null || col == null || col.contactCount == 0) return false;
        var body = __instance.GetComponent<Rigidbody2D>();
        var impact = Mathf.Abs(col.relativeVelocity.magnitude *
            Mathf.Abs(Vector3.Dot(col.relativeVelocity.normalized, col.GetContact(0).normal)));
        BodyScript hitBody;
        if (col.gameObject.TryGetComponent(out hitBody) &&
            hitBody.controlState == BodyScript.RagdollState.FullControl)
        {
            if (impact > 6f)
            {
                hitBody.lastMoveDir = Vector2.Lerp(hitBody.lastMoveDir,
                    body != null ? body.velocity : Vector2.zero, 0.5f);
                hitBody.shockTime = 1f;
                hitBody.EnterHalfControl();
                if (__instance.hitSound != null) Sound.Play(__instance.hitSound, __instance.transform.position);
            }
        }
        else if (col.gameObject.GetComponent<LimbScript>() == null && impact > 5f &&
            __instance.impactSound != null)
        {
            Sound.Play(__instance.impactSound, __instance.transform.position);
        }
        return false;
    }
}

[HarmonyPatch(typeof(LimbScript), "OnCollisionEnter2D")]
internal static class RemoteVehicleLimbCollisionPatch
{
    private static bool Prefix(LimbScript __instance)
    {
        return __instance == null || !NetworkAvatarManager.IsRemoteReplicaBody(__instance.body);
    }
}
