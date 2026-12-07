using UnityEngine;
using UnityEngine.SceneManagement;

internal static class AdvancedLogicPlayerActions
{
    private static int receivedScene = int.MinValue;
    private static int receivedEpoch = int.MinValue;
    private static int receivedSession;
    private static long lastId;
    private static AdvancedPlayerActionStatus lastStatus;
    private static Dictionary<string, WeaponPreset>? weapons;
    internal static string? RespawnCharacterPrefab { get; private set; }

    internal static void ResetMap()
    {
        receivedScene = int.MinValue;
        lastId = 0;
        weapons = null;
        RespawnCharacterPrefab = null;
        LocalPlayerReplication.ClearMapLives();
        ObserverSystem.ClearScriptedState();
        AdvancedLogicOwnerModifiers.Clear();
    }

    internal static void PumpNetwork()
    {
        for (var index = 0; index < 32 && MultiplayerSession.TryTakeAdvancedPlayerAction(out var peer, out var packet); index++)
        {
            if (packet.IsResult)
            {
                if (MultiplayerSession.IsHost) LogicTickService.ReceivePlayerActionResult(peer, packet);
                continue;
            }
            if (!MultiplayerSession.IsHost && peer == MultiplayerSession.HostPeerId
                && packet.TargetSession == MultiplayerSession.LocalSessionSequence)
            {
                var result = ApplyIncoming(packet);
                try { MultiplayerSession.Send(packet.Reply(result), peer); }
                catch (IOException) { }
            }
        }
    }

    private static AdvancedPlayerActionStatus ApplyIncoming(AdvancedPlayerActionPacket packet)
    {
        var scene = SceneManager.GetActiveScene().handle;
        if (!LogicTickService.IsLoadedMapEpoch(packet.Epoch, scene)) return AdvancedPlayerActionStatus.Stale;
        if (receivedScene != scene || receivedEpoch != packet.Epoch || receivedSession != packet.TargetSession)
        {
            receivedScene = scene;
            receivedEpoch = packet.Epoch;
            receivedSession = packet.TargetSession;
            lastId = 0;
        }
        if (packet.Id < lastId) return AdvancedPlayerActionStatus.Stale;
        if (packet.Id == lastId) return lastStatus;
        lastId = packet.Id;
        var body = PlayerScript.player?.bodyScript;
        lastStatus = body != null && body.gameObject.scene.handle == scene ? Apply(body, packet) : AdvancedPlayerActionStatus.InvalidTarget;
        return lastStatus;
    }

    internal static AdvancedPlayerActionStatus Apply(BodyScript body, AdvancedPlayerActionPacket packet)
    {
        if (body == null || !body.isAlive && AdvancedLogicPlayerOperations.RequiresLivingBody(packet.Operation, packet.Text))
            return AdvancedPlayerActionStatus.InvalidTarget;
        try
        {
            switch (packet.Operation)
            {
                case AdvancedPlayerOperation.Teleport:
                    if (packet.Number is not (0 or 1)) return AdvancedPlayerActionStatus.InvalidArgument;
                    NetworkAvatarManager.TeleportOwnedBody(body, ParseVector(packet.Text, 100000), packet.Number == 1,
                        showEffects: MultiplayerSession.IsConnected && !MultiplayerSession.IsHost);
                    return AdvancedPlayerActionStatus.Applied;
                case AdvancedPlayerOperation.SetVelocity:
                    return AdvancedLogicUnityWorld.SetCharacterVelocity(body, ParseVector(packet.Text, 10000))
                        ? AdvancedPlayerActionStatus.Applied : AdvancedPlayerActionStatus.Blocked;
                case AdvancedPlayerOperation.SetRotation:
                    if (!(packet.Number >= -36000 && packet.Number <= 36000)) return AdvancedPlayerActionStatus.InvalidArgument;
                    AdvancedLogicUnityWorld.SetCharacterRotation(body, packet.Number);
                    return AdvancedPlayerActionStatus.Applied;
                case AdvancedPlayerOperation.SetAngularVelocity:
                    if (!(packet.Number >= -10000 && packet.Number <= 10000)) return AdvancedPlayerActionStatus.InvalidArgument;
                    return AdvancedLogicUnityWorld.SetCharacterAngularVelocity(body, packet.Number)
                        ? AdvancedPlayerActionStatus.Applied : AdvancedPlayerActionStatus.Blocked;
                case AdvancedPlayerOperation.Damage:
                    if (!IsHealthAmount(packet.Number)) return AdvancedPlayerActionStatus.InvalidArgument;
                    if (!IsCurrentSource(packet)) return AdvancedPlayerActionStatus.Stale;
                    Action? attributeDamage = packet.SourcePeer != 0 ? () => RecordScriptedSource(body, packet) : null;
                    if (packet.Text.Length != 0) return DamageBodyPart(body, packet.Text, packet.Number, attributeDamage, packet.SourcePeer);
                    var oldHealth = body.health;
                    NetworkAvatarManager.ApplyPlayerDamage(body, PlayerDamagePacket.Damage(packet.Number, false),
                        allowDeathTrigger: false, beforeApply: attributeDamage, scriptedSource: packet.SourcePeer, evaluateMapDamage: false);
                    return body.health < oldHealth || !body.isAlive ? AdvancedPlayerActionStatus.Applied : AdvancedPlayerActionStatus.Blocked;
                case AdvancedPlayerOperation.Heal:
                    if (!IsHealthAmount(packet.Number)) return AdvancedPlayerActionStatus.InvalidArgument;
                    if (body.health < body.maxHealth) body.health = Mathf.Min(body.maxHealth, body.health + packet.Number);
                    return AdvancedPlayerActionStatus.Applied;
                case AdvancedPlayerOperation.Kill:
                    var cause = PlayerDeathCause.Unknown;
                    if (packet.Text.Length != 0 && (!Enum.TryParse<PlayerDeathCause>(packet.Text, true, out cause)
                        || !string.Equals(cause.ToString(), packet.Text, StringComparison.OrdinalIgnoreCase)))
                        return AdvancedPlayerActionStatus.InvalidArgument;
                    if (!IsCurrentSource(packet)) return AdvancedPlayerActionStatus.Stale;
                    Action? attributeKill = packet.SourcePeer != 0 || packet.Text.Length != 0
                        ? () => RecordScriptedSource(body, packet, packet.Text.Length != 0 ? cause : (PlayerDeathCause?)null) : null;
                    NetworkAvatarManager.ApplyPlayerDamage(body, PlayerDamagePacket.Damage(PlayerDamagePacket.TriggerDeathDamage, false),
                        beforeApply: attributeKill, evaluateMapDeath: false);
                    return body.isAlive ? AdvancedPlayerActionStatus.Blocked : AdvancedPlayerActionStatus.Applied;
                case AdvancedPlayerOperation.SetHealth:
                    if (!IsHealthAmount(packet.Number)) return AdvancedPlayerActionStatus.InvalidArgument;
                    body.health = Mathf.Min(body.maxHealth, packet.Number);
                    return AdvancedPlayerActionStatus.Applied;
                case AdvancedPlayerOperation.ApplyImpulse:
                    var impulse = ParseVector(packet.Text, 10000);
                    if (body.rb == null || !body.rb.simulated || body.rb.bodyType != RigidbodyType2D.Dynamic)
                        return AdvancedPlayerActionStatus.Blocked;
                    body.rb.AddForce(impulse, ForceMode2D.Impulse);
                    return AdvancedPlayerActionStatus.Applied;
                case AdvancedPlayerOperation.ExitVehicle:
                    if (body.inVehicle) body.ExitVehicle();
                    return body.inVehicle ? AdvancedPlayerActionStatus.Blocked : AdvancedPlayerActionStatus.Applied;
                case AdvancedPlayerOperation.SetConsciousness:
                    if (packet.Number is not (0 or 1)) return AdvancedPlayerActionStatus.InvalidArgument;
                    if (packet.Number == 0)
                    {
                        body.stamina = 0;
                        body.EnterNoControl();
                    }
                    else
                    {
                        body.stamina = Mathf.Max(body.stamina, 1);
                        body.EnterFullControl();
                    }
                    return body.IsConsc() == (packet.Number == 1) ? AdvancedPlayerActionStatus.Applied : AdvancedPlayerActionStatus.Blocked;
                case AdvancedPlayerOperation.SetObserver:
                    if (packet.Number is not (0 or 1)) return AdvancedPlayerActionStatus.InvalidArgument;
                    return ObserverSystem.SetFromMap(body, packet.Number == 1)
                        ? AdvancedPlayerActionStatus.Applied : AdvancedPlayerActionStatus.Blocked;
                case AdvancedPlayerOperation.GiveItem:
                case AdvancedPlayerOperation.RemoveItem:
                    return ApplyItem(body, packet);
                case AdvancedPlayerOperation.SetLives:
                    var lives = (int)packet.Number;
                    if (lives != packet.Number || lives is < 0 or > ushort.MaxValue) return AdvancedPlayerActionStatus.InvalidArgument;
                    return LocalPlayerReplication.SetLivesFromMap(body, lives)
                        ? AdvancedPlayerActionStatus.Applied : AdvancedPlayerActionStatus.Blocked;
                case AdvancedPlayerOperation.SetModifier:
                    if (!AdvancedPlayerModifiers.TryParse(packet.Text, out var modifier)
                        || !AdvancedPlayerModifiers.Valid(modifier, packet.Number)) return AdvancedPlayerActionStatus.InvalidArgument;
                    AdvancedLogicOwnerModifiers.Set(body, modifier, packet.Number);
                    return AdvancedPlayerActionStatus.Applied;
                case AdvancedPlayerOperation.DamageBodyPart:
                    return DamageBodyPart(body, packet.Text, packet.Number);
                case AdvancedPlayerOperation.RestoreBody:
                    return LocalPlayerReplication.RestoreBodyFromMap(body)
                        ? AdvancedPlayerActionStatus.Applied : AdvancedPlayerActionStatus.Blocked;
                case AdvancedPlayerOperation.ForceRelease:
                    PlayerScript.player?.levit?.UnGrab();
                    return AdvancedPlayerActionStatus.Applied;
                case AdvancedPlayerOperation.ChangeSpecies:
                    if (MultiplayerSession.IsActive && !MultiplayerSession.AllowSwap)
                        return AdvancedPlayerActionStatus.Blocked;
                    if (!NetworkAvatarManager.TryResolveCharacterPrefab(packet.Text, out var prefab, out _))
                        return AdvancedPlayerActionStatus.InvalidArgument;
                    if (!LocalPlayerReplication.ChangeSpeciesFromMap(body, prefab))
                        return AdvancedPlayerActionStatus.Blocked;
                    RespawnCharacterPrefab = prefab;
                    return AdvancedPlayerActionStatus.Applied;
                case AdvancedPlayerOperation.Respawn:
                    var position = packet.Text.Length == 0 ? (Vector2?)null : ParseVector(packet.Text, 100000);
                    return LocalPlayerReplication.RespawnFromMap(body, position)
                        ? AdvancedPlayerActionStatus.Applied : AdvancedPlayerActionStatus.Blocked;
                default:
                    return ApplyInventory(body, packet);
            }
        }
        catch (Exception failure)
        {
            GunsawMultiplayerPlugin.LogInfo($"Advanced Logic player action {packet.Operation} failed: {failure.Message}");
            return AdvancedPlayerActionStatus.Blocked;
        }
    }

    internal static bool IsHealthAmount(float amount) => amount > 0 && amount <= AdvancedPlayerActionPacket.MaxHealthAmount;

    private static bool IsCurrentSource(AdvancedPlayerActionPacket packet) => packet.SourcePeer == 0
        || packet.SourcePeer != MultiplayerSession.LocalPeerId && MultiplayerSession.CanReceivePeerState(packet.SourcePeer, packet.SourceSession);

    private static void RecordScriptedSource(BodyScript body, AdvancedPlayerActionPacket packet, PlayerDeathCause? cause = null)
    {
        var source = packet.SourcePeer;
        if (cause.HasValue) NetworkAvatarManager.RecordEnvironmentalDeathCause(body, cause.Value);
        if (source != 0)
            NetworkAvatarManager.RecordNetworkPlayerDamageSource(body, PlayerDamagePacket.Damage(
                0, false, true, source, MultiplayerSession.PlayerName(source), ""));
    }

    private static AdvancedPlayerActionStatus DamageBodyPart(BodyScript body, string part, float amount,
        Action? beforeApply = null, ushort source = 0)
    {
        if (!IsHealthAmount(amount) || body.limbs == null) return AdvancedPlayerActionStatus.InvalidArgument;
        var limb = int.TryParse(part, out var index)
            ? index >= 0 && index < body.limbs.Count ? body.limbs[index] : null
            : body.limbs.FirstOrDefault(candidate => candidate != null && (string.Equals(candidate.name, part, StringComparison.OrdinalIgnoreCase)
                || candidate.isCritical && string.Equals(part, "head", StringComparison.OrdinalIgnoreCase)));
        if (limb == null || limb.dismembered || limb.passer == null || limb.passer.relevantDismember == null)
            return AdvancedPlayerActionStatus.InvalidArgument;
        var health = body.health;
        NetworkAvatarManager.ApplyPlayerDamage(body,
            PlayerDamagePacket.Damage(amount, limb.isCritical, limbIndex: NetworkAvatarManager.LimbIndex(body, limb)),
            allowDeathTrigger: false, beforeApply: beforeApply, scriptedSource: source, evaluateMapDamage: false);
        if (body.health >= health && body.isAlive) return AdvancedPlayerActionStatus.Blocked;
        var dismember = limb.passer.relevantDismember;
        if (dismember != null) dismember.currentDamage += Mathf.Max(0, health - body.health);
        return AdvancedPlayerActionStatus.Applied;
    }

    internal static Vector2 ParseVector(string text, float limit)
    {
        var vector = new AdvancedLogicValue(text).ConvertTo(AdvancedLogicType.Vector2).Vector;
        if (Mathf.Abs(vector.x) > limit || Mathf.Abs(vector.y) > limit)
            throw new InvalidOperationException("The vector exceeds the player action limit.");
        return vector;
    }

    private static AdvancedPlayerActionStatus ApplyItem(BodyScript body, AdvancedPlayerActionPacket packet)
    {
        var count = (int)packet.Number;
        if (count != packet.Number || count <= 0 || count > AdvancedPlayerActionPacket.MaxAmmoAmount)
            return AdvancedPlayerActionStatus.InvalidArgument;
        var give = packet.Operation == AdvancedPlayerOperation.GiveItem;
        if (!packet.Text.StartsWith("ammo:", StringComparison.OrdinalIgnoreCase))
        {
            if (count != 1) return AdvancedPlayerActionStatus.InvalidArgument;
            return ApplyInventory(body, new AdvancedPlayerActionPacket(packet.Epoch, packet.TargetSession, packet.Id,
                give ? AdvancedPlayerOperation.GiveWeapon : AdvancedPlayerOperation.RemoveWeapon, 0, packet.Text));
        }
        var kind = packet.Text.Substring(5).ToUpperInvariant() switch
        {
            "PISTOL" => 0,
            "RIFLE" => 1,
            "HEAVY" => 2,
            "GRENADE" => 3,
            _ => -1
        };
        var index = LobbyAmmoRules.GetAmmoType(kind);
        if (index < 0) return AdvancedPlayerActionStatus.InvalidArgument;
        body.ammoAmount ??= new List<int>();
        while (body.ammoAmount.Count <= index) body.ammoAmount.Add(0);
        body.ammoAmount[index] = (int)Math.Max(0, Math.Min(LobbyAmmoRules.MaxAmount,
            (long)body.ammoAmount[index] + (give ? count : -count)));
        if (PlayerScript.player != null && PlayerScript.player.bodyScript == body)
            PlayerScript.player.BodyAmmoChanged();
        return AdvancedPlayerActionStatus.Applied;
    }

    private static AdvancedPlayerActionStatus ApplyInventory(BodyScript body, AdvancedPlayerActionPacket packet)
    {
        if (body.weapon == null) return AdvancedPlayerActionStatus.InvalidTarget;
        LocalPlayerReplication.EnsureRespawnWeaponSlots(body);
        switch (packet.Operation)
        {
            case AdvancedPlayerOperation.GiveWeapon:
                if (FindWeapon(packet.Text) is not WeaponPreset weapon) return AdvancedPlayerActionStatus.WeaponUnavailable;
                if (weapon.slot < 0 || weapon.slot >= AdvancedPlayerActionPacket.MaxWeapons) return AdvancedPlayerActionStatus.WeaponUnavailable;
                if (body.weapon.dismembered) return AdvancedPlayerActionStatus.Blocked;
                SetSlot(body, weapon.slot, weapon);
                body.ChangeWeapon(weapon.slot);
                break;
            case AdvancedPlayerOperation.RemoveWeapon:
                var remove = FindSlot(body, packet.Text);
                if (remove < 0) return AdvancedPlayerActionStatus.WeaponUnavailable;
                SetSlot(body, remove, null);
                if (!body.unarmed && body.currentWeapon == remove) EquipFirst(body);
                break;
            case AdvancedPlayerOperation.EquipWeapon:
                var equip = FindSlot(body, packet.Text);
                if (equip < 0) return AdvancedPlayerActionStatus.WeaponUnavailable;
                if (body.weapon.dismembered) return AdvancedPlayerActionStatus.Blocked;
                body.ChangeWeapon(equip);
                break;
            case AdvancedPlayerOperation.SetAmmo:
                var slot = FindSlot(body, packet.Text);
                if (slot < 0) return AdvancedPlayerActionStatus.WeaponUnavailable;
                if (packet.Number < 0 || packet.Number > AdvancedPlayerActionPacket.MaxAmmoAmount || packet.Number != (int)packet.Number)
                    return AdvancedPlayerActionStatus.InvalidArgument;
                var ammo = Mathf.Clamp((int)packet.Number, 0, body.weapons[slot].magSize);
                if (!body.unarmed && slot == body.currentWeapon)
                {
                    if (body.weapon.isReloading) body.weapon.CancelReload();
                    body.weapon.ammo = ammo;
                }
                body.weaponAmmos[slot] = ammo;
                break;
            case AdvancedPlayerOperation.SetLoadout:
                var names = packet.Text.Length == 0 ? [] : packet.Text.Split('\n');
                if (names.Length > AdvancedPlayerActionPacket.MaxWeapons) return AdvancedPlayerActionStatus.InvalidArgument;
                var presets = new WeaponPreset?[names.Length];
                for (var index = 0; index < names.Length; index++)
                {
                    if (names[index].Length == 0) continue;
                    presets[index] = FindWeapon(names[index]);
                    if (presets[index] == null) return AdvancedPlayerActionStatus.WeaponUnavailable;
                }
                if (body.weapon.dismembered && presets.Any(preset => preset != null)) return AdvancedPlayerActionStatus.Blocked;
                for (var index = 0; index < body.weapons.Count; index++)
                    SetSlot(body, index, index < presets.Length ? presets[index] : null);
                EquipFirst(body);
                break;
            case AdvancedPlayerOperation.ClearInventory:
                for (var index = 0; index < body.weapons.Count; index++) SetSlot(body, index, null);
                for (var index = 0; index < (body.ammoAmount?.Count ?? 0); index++) body.ammoAmount![index] = 0;
                body.ChangeToUnarmed();
                break;
            default:
                return AdvancedPlayerActionStatus.InvalidArgument;
        }
        if (PlayerScript.player is PlayerScript player && player.bodyScript == body)
        {
            LocalPlayerReplication.EnsurePlayerAmmoDisplaySlots(player);
            player.BodyAmmoChanged();
        }
        return AdvancedPlayerActionStatus.Applied;
    }

    private static WeaponPreset? FindWeapon(string name)
    {
        if (!AdvancedPlayerActionPacket.IsShortName(name)) return null;
        weapons ??= WeaponPresetProvider.AllWeapons().ToDictionary(preset => preset.name, StringComparer.OrdinalIgnoreCase);
        return weapons.TryGetValue(name, out var preset) && preset != null ? preset : null;
    }

    private static int FindSlot(BodyScript body, string name)
    {
        if (!AdvancedPlayerActionPacket.IsShortName(name)) return -1;
        for (var index = 0; index < body.weapons.Count; index++)
            if (body.weapons[index] is WeaponPreset weapon && weapon != null && string.Equals(weapon.name, name, StringComparison.OrdinalIgnoreCase))
                return index;
        return -1;
    }

    private static void SetSlot(BodyScript body, int index, WeaponPreset? weapon)
    {
        body.weapons[index] = weapon!;
        body.weaponAmmos[index] = weapon == null ? 0 : weapon.magSize;
    }

    private static void EquipFirst(BodyScript body)
    {
        if (!body.weapon.dismembered)
            for (var index = 0; index < body.weapons.Count; index++)
                if (body.weapons[index] != null)
                {
                    body.ChangeWeapon(index);
                    return;
                }
        body.ChangeToUnarmed();
    }
}
