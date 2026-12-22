using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

[HarmonyPatch(typeof(LimbScript), "OnCollisionStay2D")]
internal static class LimbCrateCollisionPatch
{
    private static void Postfix(LimbScript __instance, Collision2D collision)
    {
       GunsawMultiplayerPlugin.World?.QueuePush(__instance, collision);
    }
}

[HarmonyPatch(typeof(GameObject), MethodType.Constructor, new[] { typeof(string), typeof(Type[]) })]
internal static class BloodPropCreationPatch
{
    private static void Postfix(GameObject __instance)
    {
        LevelCleanupSystem.Register(__instance);
        if (BlackoutRule.IsApplied) 
            BlackoutRule.RegisterBloodProp(__instance);
    }
}

[HarmonyPatch(typeof(BodyScript), "OnCollisionEnter2D")]
internal static class BodyCrateCollisionPatch
{
    private static void Postfix(BodyScript __instance, Collision2D collision)
    {
        if (GunsawMultiplayerPlugin.World != null)
            GunsawMultiplayerPlugin.World.QueueBodyPush(__instance, collision);
    }
}

[HarmonyPatch(typeof(BodyScript), "FixedUpdate")]
internal static class LeglessBodyStandGuardPatch
{
    private static void Prefix(BodyScript __instance)
    {
        if (MultiplayerSession.IsActive && __instance != null && __instance.isPlayer && __instance.isAlive && __instance.noLegs)
            __instance.shockTime = Mathf.Max(__instance.shockTime, 0.5f);
    }
}

[HarmonyPatch(typeof(LevitatorScript), "FixedUpdate")]
internal static class ClientLevitatorPropPatch
{
    private static bool Prefix(LevitatorScript __instance)
    {
        if (__instance == null) return false;
        if (ShouldReleaseGrab(__instance))
        {
            __instance.UnGrab();
            return false;
        }
        NetworkAvatarManager.ValidateRemoteGrab(__instance);
        return PropHuntGravityPatch.Tick(__instance);
    }

    private static void Postfix(LevitatorScript __instance)
    {
        if (PropHuntSystem.Enabled)
            PropHuntSystem.TickGravityPenalty(__instance);
        if (GunsawMultiplayerPlugin.World != null)
            GunsawMultiplayerPlugin.World.QueueLevitated(__instance.currentlyLevitating);
        NetworkAvatarManager.QueueRemoteGrab(__instance);
        NetworkAvatarManager.ReplicateTelekinesis(__instance);
        NpcReplication.QueueClientCorpseGrab(__instance);
    }

    internal static bool ShouldReleaseGrab(LevitatorScript levitator)
    {
        if (!MultiplayerSession.IsInLobby) return false;
        var body = levitator.refBody;
        return body != null && (!body.isAlive ||
            (GameManager.main != null && GameManager.main.hardMode && !body.IsConsc()));
    }
}

[HarmonyPatch(typeof(CrystalTongue), "FixedUpdate")]
internal static class ClientCrystalTonguePropPatch
{
    private static void Postfix(CrystalTongue __instance)
    {
        if (__instance == null || __instance.tongueProgress >= 1f || __instance.pullTrans == null ||
            GunsawMultiplayerPlugin.World == null) return;
        GunsawMultiplayerPlugin.World.QueueLevitated(__instance.pullTrans.GetComponent<Rigidbody2D>());
    }
}

[HarmonyPatch(typeof(CrystalTongue), "Tongue")]
internal static class ClientCrystalTongueRemotePlayerPatch
{
    private static void Postfix(CrystalTongue __instance)
    {
        if (!MultiplayerSession.IsConnected || __instance == null || __instance.tongueProgress >= 1f ||
            __instance.pullTrans != null) return;
        var body = __instance.GetComponent<BodyScript>();
        var player = PlayerScript.player;
        if (body == null || player == null || body != player.bodyScript || body.headTransform == null) return;
        var origin = (Vector2)body.headTransform.position;
        var direction = body.targetLookPos - origin;
        var distance = direction.magnitude;
        if (distance < 0.0001f) return;
        direction /= distance;
        var closestDistance = 13f;
        Collider2D closestCollider = null;
        Vector2 closestPoint = Vector2.zero;
        foreach (var remote in NetworkAvatarManager.RemotePlayers())
        {
            if (remote.Body == null) continue;
            foreach (var collider in remote.Body.GetComponentsInChildren<Collider2D>(true))
            {
                if (collider == null) continue;
                if (!TryHitBounds(origin, direction, collider.bounds, out var hitDistance) || hitDistance >= closestDistance)
                    continue;
                closestDistance = hitDistance;
                closestCollider = collider;
                closestPoint = origin + direction * hitDistance;
            }
        }
        if (closestCollider == null) return;
        __instance.pullTrans = closestCollider.transform;
        __instance.pullPos = closestCollider.transform.InverseTransformPoint(closestPoint);
    }

    private static bool TryHitBounds(Vector2 origin, Vector2 direction, Bounds bounds, out float hitDistance)
    {
        var enter = 0f;
        var exit = 13f;
        if (!ClipAxis(origin.x, direction.x, bounds.min.x, bounds.max.x, ref enter, ref exit) ||
            !ClipAxis(origin.y, direction.y, bounds.min.y, bounds.max.y, ref enter, ref exit))
        {
            hitDistance = 0f;
            return false;
        }
        hitDistance = enter;
        return true;
    }

    private static bool ClipAxis(float origin, float direction, float minimum, float maximum, ref float enter, ref float exit)
    {
        if (Mathf.Abs(direction) < 0.00001f) return origin >= minimum && origin <= maximum;
        var first = (minimum - origin) / direction;
        var second = (maximum - origin) / direction;
        if (first > second)
            (first, second) = (second, first);
        
        enter = Mathf.Max(enter, first);
        exit = Mathf.Min(exit, second);
        return enter <= exit && exit >= 0f;
    }
}

[HarmonyPatch(typeof(LevitatorScript), "TryGrab")]
internal static class MultiplayerPlayerGrabPatch
{
    private static bool Prefix(LevitatorScript __instance)
    {
        if (__instance == null) return false;
        if (!ClientLevitatorPropPatch.ShouldReleaseGrab(__instance)) return true;
        __instance.UnGrab();
        return false;
    }

    private static void Postfix(LevitatorScript __instance)
    {
        if (__instance == null || ClientLevitatorPropPatch.ShouldReleaseGrab(__instance)) return;
        NetworkAvatarManager.TryGrabRemotePlayer(__instance);
        NetworkAvatarManager.ValidateRemoteGrab(__instance);
        NpcReplication.TryGrabClientCorpse(__instance);
    }
}

[HarmonyPatch(typeof(PlayerScript), "Update")]
internal static class MultiplayerPlayerSlowmoPatch
{
    private static bool Prefix(PlayerScript __instance, out MultiplayerTimeControl.SlowmoKeyState __state)
    {
        __state = default(MultiplayerTimeControl.SlowmoKeyState);
        if (__instance != null) SawTuner.Apply(__instance.bodyScript);
        if (__instance == PlayerScript.player && __instance?.bodyScript is BodyScript ownerBody && ownerBody != null)
            AdvancedLogicOwnerModifiers.ApplyToNewBody(ownerBody);
        if (MultiplayerSession.IsActive && __instance != null)
            LobbyHealthRule.Apply(__instance.bodyScript, MultiplayerSession.HealthFactor);
        if (MultiplayerSession.IsActive && __instance != null)
            LobbyRegenRule.Apply(__instance.bodyScript, MultiplayerSession.RegenFactor);
        if (MultiplayerSession.IsInLobby)
        {
            LocalPlayerReplication.EnsureLocalPlayerSingleton();
            if (!LocalPlayerReplication.PrepareLocalPlayerUpdate(__instance))
                return false;
        }

        MultiplayerTimeControl.KeepMultiplayerActive();
        __state = MultiplayerTimeControl.BeginPlayerUpdate(__instance);
        if (MultiplayerHud.IsTyping)
        {
            var pl = __instance;
            var body = pl == null ? null : pl.bodyScript;
            if (pl != null && body != null && body.maxHealth > 0f && !float.IsNaN(body.maxHealth) && !float.IsInfinity(body.maxHealth))
            {
                if (float.IsNaN(pl.curHealthShow) || float.IsInfinity(pl.curHealthShow)) pl.curHealthShow = body.health;
                if (float.IsNaN(pl.curStaminaShow) || float.IsInfinity(pl.curStaminaShow)) pl.curStaminaShow = body.stamina;
                pl.curHealthShow = Mathf.Lerp(pl.curHealthShow, body.health, 8f * Time.deltaTime);
                pl.curStaminaShow = Mathf.Lerp(pl.curStaminaShow, body.stamina, 8f * Time.deltaTime);

                if (pl.healthText != null)
                    pl.healthText.text = pl.curHealthShow > 0f ? Mathf.Round(Mathf.Clamp01(pl.curHealthShow / body.maxHealth) * 100f) + "%" : "--";

                if (pl.staminaText != null)
                    pl.staminaText.text = pl.curStaminaShow > 0f ? Mathf.Round(Mathf.Clamp01(pl.curStaminaShow / body.maxHealth) * 100f) + "%" : "K/O";
            }

            return false;
        }
        return (__instance != PlayerScript.player || AdvancedLogicOwnerModifiers.InputAllowed && !LogicTickService.HudCapturesInput)
            && !MultiplayerHud.IsTyping && !MultiplayerLobbyUi.IsOpenInGame && !ArsenalMenu.IsOpen && !PaperNoteMenu.BlocksInput && !TeamSystem.BlocksPlayerInput && !PropHuntSystem.BlocksInput;
    }

    private static Exception Finalizer(PlayerScript __instance, Exception __exception, MultiplayerTimeControl.SlowmoKeyState __state)
    {
        MultiplayerTimeControl.EndPlayerUpdate(__instance, __state);
        return __exception;
    }

    private static void Postfix(PlayerScript __instance)
    {
        LocalPlayerReplication.SuppressSpectatorDeathEffects(__instance);
    }
}

[HarmonyPatch(typeof(GameManager), "Update")]
internal static class MultiplayerGameManagerFocusPatch
{
    private static readonly HashSet<int> initializedAiObjects = new HashSet<int>();
    private static readonly ConditionalWeakTable<AIScript, object> distanceDisabledAi = new();
    private static readonly object distanceDisabledMarker = new();
    private static int initializedAiScene = int.MinValue;

    internal static IEnumerable<BodyScript> DistanceDisabledNpcBodies()
    {
        if (GameManager.main == null || GameManager.main.ais == null) yield break;

        foreach (var ai in GameManager.main.ais)
            if (ai != null && !ai.gameObject.activeSelf && distanceDisabledAi.TryGetValue(ai, out _))
                yield return ai.body;
    }

    private static void Prefix()
    {
        var scene = SceneManager.GetActiveScene().handle;
        if (scene != initializedAiScene)
        {
            initializedAiScene = scene;
            initializedAiObjects.Clear();
        }
        LoadDistanceSystem.Apply();
        MultiplayerTimeControl.KeepMultiplayerActive();
    }

    private static void Postfix()
    {
        LoadDistanceSystem.Apply();
    }

    /*
    [Harmony dif]
    --- GameManager.Update
    +++ GameManager.Update (patched)
    @@
    - gameObject.SetActive(requested)
    + MultiplayerGameManagerFocusPatch.SetAiActive(gameObject, requested)
    (first two calls)
    */
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var setActive = AccessTools.Method(typeof(GameObject), nameof(GameObject.SetActive), new[] { typeof(bool) });
        var replacement = AccessTools.Method(typeof(MultiplayerGameManagerFocusPatch), nameof(SetAiActive));
        var aiSetActiveCalls = 0;
        foreach (var instruction in instructions)
        {
            if (aiSetActiveCalls < 2 && instruction.Calls(setActive))
            {
                instruction.operand = replacement;
                aiSetActiveCalls++;
            }
            yield return instruction;
        }
    }

    private static void SetAiActive(GameObject gameObject, bool requested)
    {
        if (gameObject == null) return;
        if (MultiplayerSession.IsConnected && !initializedAiObjects.Add(gameObject.GetInstanceID())) return;
        if (gameObject.activeSelf == requested) return;

        if (gameObject.TryGetComponent<AIScript>(out var ai))
        {
            distanceDisabledAi.Remove(ai);
            if (!requested) distanceDisabledAi.Add(ai, distanceDisabledMarker);
        }

        gameObject.SetActive(requested);
    }
}

[HarmonyPatch(typeof(GameManager), "MainMenu")]
internal static class MultiplayerClientMainMenuPatch
{
    private static void Prefix()
    {
        var localEditor = LevelEditorReplication.IsLocalEditor;
        if (MultiplayerSession.IsHosting)
            MultiplayerSession.EndHostCustomLevel("LevelSelect");

        if (SceneLoader.main != null)
        {
            SceneLoader.main.levelEditString = "";
            SceneLoader.main.hadEditorWarning = false;
        }

        if (localEditor)
        {
            GunsawMultiplayerPlugin.Instance?.EndLocalLevelEditing();
            return;
        }
        
        if (!MultiplayerSession.IsConnected || MultiplayerSession.IsHosting) return;
        GunsawMultiplayerPlugin.Instance?.LeaveLobby();
    }
}

[HarmonyPatch(typeof(GameManager), "BackToEditor")]
internal static class MultiplayerBackToEditorRedirectPatch
{
    private static bool Prefix()
    {
        if (LevelEditorReplication.IsLocalEditor) return true;
        if (!MultiplayerSession.IsConnected) return true;

        if (MultiplayerSession.IsHosting)
            MultiplayerSession.EndHostCustomLevel("LevelSelect");
        if (SceneLoader.main != null)
        {
            SceneLoader.main.levelEditString = "";
            SceneLoader.main.hadEditorWarning = false;
            SceneLoader.main.LoadScene("LevelSelect");
        }
        else SceneManager.LoadScene("LevelSelect");
        if (MultiplayerSession.IsConnected && !MultiplayerSession.IsHosting)
            GunsawMultiplayerPlugin.Instance?.LeaveLobby();
        return false;
    }
}

internal static class CustomLevelSpawnSelection
{
    private static int selectionDepth;
    private static GameObject selectedSpawn;
    private static readonly List<SpawnPoint> spawnPoints = new List<SpawnPoint>();
    private static int spawnScene = int.MinValue;

    internal static void Begin()
    {
        if (selectionDepth++ == 0)
        {
            selectedSpawn = null;
            spawnPoints.Clear();
            spawnScene = SceneManager.GetActiveScene().handle;
        }
    }

    internal static void End()
    {
        if (selectionDepth > 0) selectionDepth--;
        if (selectionDepth == 0) selectedSpawn = null;
    }

    internal static void ReplacePlayerSpawn(ref GameObject result)
    {
        if (selectionDepth == 0) return;
        if (selectedSpawn == null)
        {
            var spawns = GameObject.FindGameObjectsWithTag("PlayerSpawn");
            if (spawns == null || spawns.Length == 0) return;
            foreach (var spawn in spawns)
                AddSpawnPoint(spawn);
            selectedSpawn = SelectSpawn(spawns);
        }
        result = selectedSpawn;
    }

    internal static void Capture(Level level)
    {
        if (level == null || level.parts == null) return;
        spawnPoints.Clear();
        foreach (var part in level.parts)
            if (part != null && part.path == "Building/PlayerSpawn")
                spawnPoints.Add(new SpawnPoint(part.pos, part.team));
        spawnScene = SceneManager.GetActiveScene().handle;
    }

    internal static bool TryGetRandomSpawnPosition(out Vector3 position)
    {
        position = default(Vector3);
        if (spawnScene != SceneManager.GetActiveScene().handle) return false;
        if (spawnPoints.Count == 0)
        {
            foreach (var spawn in GameObject.FindGameObjectsWithTag("PlayerSpawn"))
                AddSpawnPoint(spawn);
        }
        if (spawnPoints.Count == 0) return false;
        var candidates = new List<SpawnPoint>();
        var hasTeamSpawn = false;
        foreach (var spawn in spawnPoints)
        {
            if (string.IsNullOrWhiteSpace(spawn.Team)) continue;
            hasTeamSpawn = true;
            if (TeamSystem.MatchesSpawnTeam(MultiplayerSession.LocalPeerId, spawn.Team)) candidates.Add(spawn);
        }
        if (TeamSystem.Enabled && hasTeamSpawn && candidates.Count == 0)
            foreach (var spawn in spawnPoints)
                if (string.IsNullOrWhiteSpace(spawn.Team)) candidates.Add(spawn);
        if (!TeamSystem.Enabled || !hasTeamSpawn || candidates.Count == 0) candidates = spawnPoints;
        position = candidates[UnityEngine.Random.Range(0, candidates.Count)].Position;
        return true;
    }

    private static void AddSpawnPoint(GameObject spawn)
    {
        if (spawn == null) return;
        var levelPart = spawn.GetComponent<LevelPartGame>();
        spawnPoints.Add(new SpawnPoint(spawn.transform.position,
            levelPart == null || levelPart.part == null ? "" : levelPart.part.team));
    }

    private static GameObject SelectSpawn(IList<GameObject> spawns)
    {
        var candidates = new List<GameObject>();
        var hasTeamSpawn = false;
        foreach (var spawn in spawns)
        {
            if (spawn == null) continue;
            var levelPart = spawn.GetComponent<LevelPartGame>();
            var team = levelPart == null || levelPart.part == null ? "" : levelPart.part.team;
            if (string.IsNullOrWhiteSpace(team)) continue;
            hasTeamSpawn = true;
            if (TeamSystem.MatchesSpawnTeam(MultiplayerSession.LocalPeerId, team)) candidates.Add(spawn);
        }
        if (TeamSystem.Enabled && hasTeamSpawn && candidates.Count == 0)
            foreach (var spawn in spawns)
            {
                if (spawn == null) continue;
                var levelPart = spawn.GetComponent<LevelPartGame>();
                var team = levelPart == null || levelPart.part == null ? "" : levelPart.part.team;
                if (string.IsNullOrWhiteSpace(team)) candidates.Add(spawn);
            }
        if (!TeamSystem.Enabled || !hasTeamSpawn || candidates.Count == 0)
            foreach (var spawn in spawns)
                if (spawn != null) candidates.Add(spawn);
        return candidates.Count == 0 ? null : candidates[UnityEngine.Random.Range(0, candidates.Count)];
    }

    private readonly struct SpawnPoint
    {
        internal readonly Vector3 Position;
        internal readonly string Team;

        internal SpawnPoint(Vector3 position, string team)
        {
            Position = position;
            Team = team ?? "";
        }
    }
}

[HarmonyPatch(typeof(LevelLoader), "Start")]
internal static class MultiplayerCustomLevelSpawnScopePatch
{
    private static void Prefix(out bool __state)
    {
        __state = MultiplayerSession.IsHosting || MultiplayerSession.IsConnected;
        if (__state) CustomLevelSpawnSelection.Begin();
    }

    private static Exception Finalizer(Level ___level, bool __state, Exception __exception)
    {
        if (__state)
        {
            CustomLevelSpawnSelection.Capture(___level);
            CustomLevelSpawnSelection.End();
        }
        return __exception;
    }
}

[HarmonyPatch(typeof(LevelLoader), "Start")]
internal static class MultiplayerLevelLoaderWorldRegistrationPatch
{
    private static void Postfix()
    {
        WorldReplication.Instance?.RegisterLevelLoaderWorldObjects();
    }
}

[HarmonyPatch(typeof(GameObject), "FindGameObjectWithTag", new[] { typeof(string) })]
internal static class MultiplayerCustomLevelSpawnLookupPatch
{
    private static void Postfix(string tag, ref GameObject __result)
    {
        if (tag == "PlayerSpawn") CustomLevelSpawnSelection.ReplacePlayerSpawn(ref __result);
    }
}

[HarmonyPatch(typeof(ResourceManager), "Awake")]
internal static class MultiplayerResourceLoadDistancePatch
{
    private static void Postfix()
    {
        LoadDistanceSystem.Apply();
    }
}

[HarmonyPatch(typeof(GameManager), "Switch")]
internal static class MultiplayerVanillaBodySwitchPatch
{
    private static bool Prefix(LimbScript limb)
    {
        if (!MultiplayerSession.IsInLobby) return true;
        var player = PlayerScript.player;
        if (player != null && player.bodyScript != null && !player.bodyScript.isAlive) return false;
        if (limb != null && limb.body != null) limb.body.GetComponent<SawTunerBodyState>()?.RestoreNpc();
        return true;
    }
}

[HarmonyPatch(typeof(GameManager), "IsOnscreen", new[] { typeof(BodyScript) })]
internal static class MultiplayerNpcOnScreenPatch
{
    private static void Postfix(BodyScript body, ref bool __result)
    {
        if (body != null && MultiplayerSession.IsHosting && !body.isPlayer)
        {
            body.onScreen = true;
            __result = true;
        }
    }
}

[HarmonyPatch(typeof(LimbScript), "OnWillRenderObject")]
internal static class MultiplayerLimbAnimationPatch
{
    /*
    [Harmony dif]
    --- LimbScript.OnWillRenderObject
    +++ LimbScript.OnWillRenderObject (patched)
    @@
    - Application.isFocused
    + MultiplayerLimbAnimationPatch.AllowAnimation()
    */
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var original = AccessTools.PropertyGetter(typeof(Application), nameof(Application.isFocused));
        var replacement = AccessTools.Method(typeof(MultiplayerLimbAnimationPatch), nameof(AllowAnimation));
        
        foreach (var i in instructions)
        {
            if (i.Calls(original))
            {
                i.opcode = OpCodes.Call;
                i.operand = replacement;
            }
            yield return i;
        }
    }

    private static bool AllowAnimation() => NpcReplication.IsEvaluatingAuthoritativePose || Application.isFocused;

    private static bool Prefix(LimbScript __instance)
    {
        var body = __instance == null ? null : __instance.body;
        if (body == null || NpcReplication.IsClientProxy(body) || NetworkAvatarManager.IsRemoteAvatarBody(body))
            return false;

        if (NpcReplication.IsHostNpc(body)) return NpcReplication.IsEvaluatingAuthoritativePose;
        return true;
    }
}

[HarmonyPatch(typeof(ScreenFXManager), "Update")]
internal static class MultiplayerScreenTimePatch
{
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var original = AccessTools.Field(typeof(GameManager), nameof(GameManager.paused));
        var replacement = AccessTools.Method(typeof(MultiplayerTimeControl), nameof(MultiplayerTimeControl.ShouldPauseSimulation));

        foreach (var i in instructions)
        {
            if (i.LoadsField(original))
            {
                i.opcode = OpCodes.Call;
                i.operand = replacement;
            }
            yield return i;
        }
    }

    private static void Prefix(ScreenFXManager __instance)
    {
        MultiplayerTimeControl.SuppressTimeSlowdown(__instance);
    }

    private static void Postfix(ScreenFXManager __instance)
    {
        MultiplayerTimeControl.SuppressTimeSlowdown(__instance);
    }
}

[HarmonyPatch(typeof(ScreenFXManager), "OnKill")]
internal static class MultiplayerNpcKillScreenEffectPatch
{
    private static bool Prefix()
    {
        return NetworkAvatarManager.AllowNpcKillScreenEffect();
    }
}

[HarmonyPatch(typeof(CameraFollow), "CreateScreenCrack")]
internal static class MultiplayerPvpScreenCrackPatch
{
    private static bool Prefix()
    {
        return !NetworkAvatarManager.SuppressLocalShotScreenCrack();
    }
}

[HarmonyPatch(typeof(CameraFollow), "CreateBloodSplat")]
internal static class MultiplayerTargetBloodSplatPatch
{
    private static bool Prefix()
    {
        return true;
    }
}

[HarmonyPatch(typeof(CameraFollow), "AddOffset")]
internal static class MultiplayerTargetCameraOffsetPatch
{
    private static bool Prefix()
    {
        return !NetworkAvatarManager.SuppressTargetedScreenEffect();
    }
}

[HarmonyPatch(typeof(CameraFollow), "AddRot")]
internal static class MultiplayerTargetCameraRotationPatch
{
    private static bool Prefix()
    {
        return !NetworkAvatarManager.SuppressTargetedScreenEffect();
    }
}

[HarmonyPatch(typeof(CameraFollow), "Update")]
internal static class MultiplayerTargetCameraShakeUpdatePatch
{
    private static void Prefix(CameraFollow __instance)
    {
        NetworkAvatarManager.ClearSuppressedCameraShake(__instance);
    }
}

internal static class MultiplayerTimeControl
{
    internal sealed class SlowmoKeyState
    {
        internal Dictionary<string, KeyCode> Keys;
        internal KeyCode Key;
        internal bool Restore;
    }

    internal static SlowmoKeyState BeginPlayerUpdate(PlayerScript player)
    {
        var state = new SlowmoKeyState();
        if (!MultiplayerSession.IsInLobby || player == null) return state;
        state.Keys = player.keys;
        if (state.Keys != null && state.Keys.TryGetValue("Slowmo", out state.Key))
        {
            state.Restore = true;
            state.Keys["Slowmo"] = KeyCode.None;
        }
        if (DisablePlayerSlowmo(player)) ResetSlowmoContrast(ScreenFXManager.main);
        ForceNormalTime();
        return state;
    }

    internal static void EndPlayerUpdate(PlayerScript player, SlowmoKeyState state)
    {
        if (state != null && state.Restore && state.Keys != null)
        {
            state.Keys["Slowmo"] = state.Key;
            state.Restore = false;
        }
        if (!MultiplayerSession.IsInLobby) return;
        if (DisablePlayerSlowmo(player)) ResetSlowmoContrast(ScreenFXManager.main);
        ForceNormalTime();
    }

    internal static void SuppressTimeSlowdown(ScreenFXManager screen)
    {
        if (!MultiplayerSession.IsInLobby) return;
        ClearSlowdown(screen);
    }

    internal static void ClearSlowdown(ScreenFXManager screen)
    {
        if (screen != null)
        {
            screen.slowmoTime = 0f;
            screen.fullStopTime = 0f;
            screen.slowmo = false;
        }
        if (DisablePlayerSlowmo(PlayerScript.player)) ResetSlowmoContrast(screen);
        ForceNormalTime();
    }

    internal static void KeepMultiplayerActive()
    {
        if (!MultiplayerSession.IsInLobby || Application.isFocused) return;
        var manager = GameManager.main;
        if (manager != null && !IsPauseMenuOpen(manager)) manager.paused = false;
        Time.timeScale = 1f;
    }

    internal static bool ShouldPauseSimulation(GameManager manager) =>
        manager != null && manager.paused && (!IsPauseMenuOpen(manager) || !MultiplayerSession.IsInLobby);

    private static bool IsPauseMenuOpen(GameManager manager) =>
        manager.pauseMenu != null && manager.pauseMenu.activeSelf;

    private static bool DisablePlayerSlowmo(PlayerScript player)
    {
        if (player == null) return false;
        var wasInSlowmo = player.inSlowmo;
        player.inSlowmo = false;
        var source = player.slowmoSource;
        if (source != null && source.isPlaying) source.Stop();
        var secondaryBar = player.secondarySlowmoBarImage;
        if (secondaryBar != null && secondaryBar.transform.parent != null)
            secondaryBar.transform.parent.gameObject.SetActive(false);
        return wasInSlowmo;
    }

    private static void ResetSlowmoContrast(ScreenFXManager screen)
    {
        var manager = GameManager.main;
        if (screen != null && manager != null)
            screen.contrastAmount = -manager.fogIntensity * 45f;
    }

    private static void ForceNormalTime()
    {
        if (!ShouldPauseSimulation(GameManager.main)) Time.timeScale = 1f;
    }
}

[HarmonyPatch(typeof(CrateScript), "Damage")]
internal static class ClientCrateDamagePatch
{
    private sealed class CrateDebrisCapture
    {
        internal readonly HashSet<int> ExistingBodies = new HashSet<int>();
    }

    private static bool Prefix(CrateScript __instance, float dmg, out CrateDebrisCapture __state)
    {
        __state = null;
        if (!MultiplayerSession.IsInLobby) return true;
        
        if (GunsawMultiplayerPlugin.World != null &&
            GunsawMultiplayerPlugin.World.TryProtectNetworkCrateDebrisDamage(__instance, dmg)) return false;
        
        if (MultiplayerSession.IsHost)
        {
            if (__instance != null && __instance.breakType == CrateScript.BreakType.None &&
                __instance.objOnDestroy != null && __instance.health - dmg <= 0f)
            {
                __state = new CrateDebrisCapture();
                foreach (var body in UnityEngine.Object.FindObjectsOfType<Rigidbody2D>())
                    if (body != null) __state.ExistingBodies.Add(body.GetInstanceID());
            }
            return true;
        }

        if (GunsawMultiplayerPlugin.World != null)
        {
            var body = __instance.GetComponent<Rigidbody2D>();
            if (body != null && (body.simulated || NetworkAvatarManager.activeShotState?.Weapon == null))
                GunsawMultiplayerPlugin.World.QueueLevitated(body);
            GunsawMultiplayerPlugin.World.QueueDamage(__instance, dmg);
        }
        return false;
    }

    private static void Postfix(CrateScript __instance, CrateDebrisCapture __state)
    {
        if (MultiplayerSession.IsHosting)
        {
            if (__state == null || GunsawMultiplayerPlugin.World == null) return;
            var created = new List<Rigidbody2D>();
            foreach (var body in UnityEngine.Object.FindObjectsOfType<Rigidbody2D>())
                if (body != null && !__state.ExistingBodies.Contains(body.GetInstanceID())) created.Add(body);
            GunsawMultiplayerPlugin.World.RegisterDestroyedCrateDebris(__instance, created.ToArray());
        }
    }
}

[HarmonyPatch(typeof(CrateScript), "FixedUpdate")]
internal static class CrateFixedUpdateInitializationPatch
{
    private static bool Prefix(Rigidbody2D ___rb, AudioSource ___scrapeSource)
    {
        return ___rb != null && ___scrapeSource != null;
    }
}

[HarmonyPatch(typeof(DroppedWeapon), nameof(DroppedWeapon.ChangeWeapon))]
internal static class HostDroppedWeaponRegistrationPatch
{
    private static void Postfix(DroppedWeapon __instance)
    {
        if (__instance != null) 
            BlackoutRule.ApplyToObject(__instance.gameObject);
        
        if (DroppedWeaponCleanupSystem.DropDepth > 0)
            DroppedWeaponCleanupSystem.Register(__instance);
        
        if (MultiplayerSession.IsConnected && MultiplayerSession.IsHost)
            WorldReplication.Instance.weapons.RegisterDroppedWeapon(__instance);
    }
}

[HarmonyPatch(typeof(CrateScript), "OnWillRenderObject")]
internal static class ClientPalletDebrisAutoBreakPatch
{
    private static bool Prefix(CrateScript __instance)
    {
        if (!MultiplayerSession.IsInLobby || GunsawMultiplayerPlugin.World == null) return true;
        return !GunsawMultiplayerPlugin.World.IsNetworkCrateDebris(__instance);
    }
}

[HarmonyPatch(typeof(ButtonScript), "Activated")]
internal static class MultiplayerWorldButtonPatch
{
    private static bool Prefix(ButtonScript __instance)
    {
        if (!MultiplayerSession.IsConnected || MultiplayerSession.IsHost) return true;
        GunsawMultiplayerPlugin.World?.QueueButtonActivation(__instance);
        return false;
    }

    private static void Postfix(ButtonScript __instance)
    {
        if (MultiplayerSession.IsConnected && MultiplayerSession.IsHost && __instance != null && __instance.activateOnce) 
            return;
        
        GunsawMultiplayerPlugin.World?.NotifyButtonActivated(__instance);
    }
}

[HarmonyPatch(typeof(ButtonScript), "Activated")]
internal static class MultiplayerOneTimeButtonPatch
{
    private static bool Prefix(ButtonScript __instance)
    {
        if (!MultiplayerSession.IsConnected || !MultiplayerSession.IsHost || __instance == null || !__instance.activateOnce)
            return true;
            
        return !OneTimeButtonReactivation.TryHandleActivation(__instance);
    }
}

[HarmonyPatch(typeof(BodyScript), "Damaged")]
internal static class ClientNpcDamagePatch
{
    private static bool Prefix(BodyScript __instance, bool isCrit, out NetworkAvatarManager.TargetScreenEffectState __state)
    {
        __state = NetworkAvatarManager.BeginTargetScreenEffect(__instance);
        if (PropHuntVitals.BlockHunterDamage(__instance))
            return false;
            
        if (KartPassengers.IsProtectedPassenger(__instance))
            return false;
        
        NetworkAvatarManager.RecordLocalShotDamage(__instance);
        NetworkAvatarManager.RecordDamageSource(__instance);
        NetworkAvatarManager.TryCreateLocalKillBloodSplat(__instance);
        
        if (NetworkAvatarManager.HandleHostRemoteDamaged(__instance, isCrit))
            return false;
        
        return !NpcReplication.HandleClientDamaged(__instance, isCrit);
    }

    private static Exception Finalizer(Exception __exception, NetworkAvatarManager.TargetScreenEffectState __state)
    {
        NetworkAvatarManager.EndTargetScreenEffect(__state);
        return __exception;
    }
}

[HarmonyPatch(typeof(BodyScript), "Death")]
internal static class ClientNpcDeathPatch
{
    private static bool Prefix(BodyScript __instance)
    {
        if (PropHuntVitals.BlockHunterDamage(__instance))
            return false;
            
        NetworkAvatarManager.CaptureDeathCause(__instance);
        if (MultiplayerSession.IsInLobby && __instance != null && __instance.isPlayer)
            __instance.dropWeapon = false;
        if (LocalPlayerReplication.BlockLocalRespawnDeath(__instance)) return false;
        if (NetworkAvatarManager.HandleHostRemoteDeath(__instance)) return false;
        NpcReplication.PrepareAuthoritativeNpcDeath(__instance);
        if (NpcReplication.HandleClientDeath(__instance)) return false;
        NetworkAvatarManager.RouteNpcKillScreenEffect(__instance);
        return true;
    }

    private static void Postfix(BodyScript __instance)
    {
        if (PropHuntSystem.IsProtectedHunter(__instance))
            return;
            
        var localPlayer = PlayerScript.player;
        if (localPlayer != null && localPlayer.bodyScript == __instance)
            LogicTickService.ObservePlayerLifecycle(MultiplayerSession.LocalPeerId, __instance);
        if (MultiplayerSession.IsInLobby && __instance != null && __instance.isPlayer && localPlayer != null && localPlayer.bodyScript == __instance)
            __instance.DropAllWeapons();
        
        GunGameRule.RecordDeath(__instance);
        NetworkAvatarManager.EndNpcKillScreenEffect(__instance);
        Announce(__instance);
    }

    private static Exception Finalizer(BodyScript __instance, Exception __exception)
    {
        NetworkAvatarManager.EndNpcKillScreenEffect(__instance);
        return __exception;
    }

    internal static void Announce(BodyScript __instance, bool allowRemoteReplica = false, PlayerDeathCause deathCause = PlayerDeathCause.Unknown)
    {
        if ((!MultiplayerSession.IsConnected && !MultiplayerSession.IsHosting) || __instance == null ||
            NetworkAvatarManager.IsCreatingRemoteAvatar() ||
            (!allowRemoteReplica && NetworkAvatarManager.IsRemoteReplicaBody(__instance)) ||
            (!__instance.isPlayer && !NpcReplication.IsHostNpc(__instance)) ||
            !NetworkAvatarManager.BeginDeathAnnouncement(__instance)) return;
        ScoreboardSystem.RecordHostNpcKill(__instance);
        var localPlayer = PlayerScript.player;
        if (!MultiplayerSession.IsHosting && (localPlayer == null || localPlayer.bodyScript != __instance)) return;
        var victimName = DeathDisplayName(__instance);
        var killer = NetworkAvatarManager.DamageSourceFor(__instance);
        var killerPeerId = NetworkAvatarManager.DamageSourcePeerIdFor(__instance);
        if (deathCause == PlayerDeathCause.Unknown)
            deathCause = NetworkAvatarManager.DeathCauseFor(__instance);
        var weaponName = NetworkAvatarManager.DamageWeaponFor(__instance);
        if (MultiplayerSession.IsHosting && __instance.isPlayer && localPlayer != null &&
            localPlayer.bodyScript == __instance && killerPeerId != 0)
            ScoreboardSystem.RecordHostPvpKill(killerPeerId, MultiplayerSession.LocalPeerId, weaponName, deathCause);
        if (MultiplayerSession.IsHosting && __instance.isPlayer && killerPeerId != 0)
            NetworkAvatarManager.RoutePlayerKillScreenEffect(killerPeerId);
        var killerName = killer == null ? NetworkAvatarManager.DamageSourceNameFor(__instance) : DeathDisplayName(killer);
        if (!MultiplayerSession.IsHosting && __instance.isPlayer)
        {
            MultiplayerSession.Send(new PlayerKillPacket(killerPeerId, MultiplayerSession.CurrentSceneEpoch, weaponName, deathCause, killerName ?? ""), MultiplayerSession.HostPeerId);
            return;
        }
        KillMessageService.Announce(deathCause, victimName, killerName, weaponName);
    }

    private static string DeathDisplayName(BodyScript body)
    {
        if (body == null) return "Environment";
        if (body.isPlayer)
        {
            var localPlayer = PlayerScript.player;
            if (localPlayer != null && body == localPlayer.bodyScript)
                return MultiplayerSession.LocalPlayerName;
            var remoteName = NetworkAvatarManager.RemoteNameForBody(body);
            return string.IsNullOrEmpty(remoteName) ? "Player" : remoteName;
        }
        var characterName = body.characterName;
        if (!string.IsNullOrWhiteSpace(characterName)) return characterName.Trim();
        var objectName = body.gameObject == null ? "Bot" : body.gameObject.name;
        objectName = objectName.Replace("(Clone)", "").Trim();
        return string.IsNullOrEmpty(objectName) ? "Bot" : objectName;
    }
}

[HarmonyPatch(typeof(BodyScript), "DropWeapon")]
internal static class ClientNpcDropWeaponPatch
{
    private static bool Prefix(BodyScript __instance, out bool __state)
    {
        __state = __instance != null && __instance.dropWeapon && !__instance.unarmed;
        if (NetworkAvatarManager.BlockNetworkPlayerDrop(__instance, false)) return false;
        return !NpcReplication.BlockClientWeaponDrop(__instance);
    }

    private static void Postfix(BodyScript __instance, bool __state)
    {
        if (__state) LocalPlayerReplication.ConsumeLocalDeathWeapon(__instance, false);
    }
}

[HarmonyPatch(typeof(BodyScript), "DropWeaponSingle")]
internal static class ClientNpcDropWeaponSinglePatch
{
    private static bool Prefix(BodyScript __instance)
    {
        if (WorldReplication.Instance.weapons.QueueLocalWeaponDrop(__instance))
        {
            NetworkAvatarManager.BlockNetworkPlayerDrop(__instance, false);
            return false;
        }
        if (NetworkAvatarManager.BlockNetworkPlayerDrop(__instance, false)) return false;
        return !NpcReplication.BlockClientWeaponDrop(__instance);
    }
}

[HarmonyPatch(typeof(BodyScript), "DropAllWeapons")]
internal static class ClientNpcDropAllWeaponsPatch
{
    private static bool Prefix(BodyScript __instance)
    {
        if (NetworkAvatarManager.BlockNetworkPlayerDrop(__instance, true)) return false;
        return !NpcReplication.BlockClientWeaponDrop(__instance);
    }
}

[HarmonyPatch(typeof(LimbScript), "OnCollisionEnter2D")]
internal static class ClientNpcLimbCollisionPatch
{
    private static bool Prefix(LimbScript __instance)
    {
        return __instance == null ||
            (!NpcReplication.IsClientProxy(__instance.body) && !NetworkAvatarManager.IsRemoteAvatarBody(__instance.body));
    }
}

[HarmonyPatch(typeof(SawScript), "OnCollisionEnter2D")]
internal static class ClientSawCollisionEnterPatch
{
    private static bool Prefix(SawScript __instance, Collision2D collision)
    {
        NetworkAvatarManager.RecordSawDamage(__instance, collision);
        return ClientSawCollisionPatch.ShouldRun(__instance, collision);
    }
}

[HarmonyPatch(typeof(SawScript), "OnCollisionStay2D")]
internal static class ClientSawCollisionStayPatch
{
    private static bool Prefix(SawScript __instance, Collision2D collision)
    {
        NetworkAvatarManager.RecordSawDamage(__instance, collision);
        return ClientSawCollisionPatch.ShouldRun(__instance, collision);
    }
}

[HarmonyPatch(typeof(WaterScript), "OnTriggerStay2D")]
internal static class AcidDeathCausePatch
{
    private static bool Prefix(WaterScript __instance, Collider2D collision)
    {
        if (MultiplayerSession.IsHost && collision != null)
        {
            var limb = collision.GetComponent<LimbScript>();
            var body = limb == null ? collision.GetComponent<BodyScript>() : limb.body;
            if (NetworkAvatarManager.IsRemoteAvatarBody(body)) return false;
        }
        NetworkAvatarManager.RecordAcidDamage(__instance, collision);
        return true;
    }
}

[HarmonyPatch(typeof(Incinerator), "OnTriggerStay2D")]
internal static class IncineratorDeathCausePatch
{
    private static void Prefix(Incinerator __instance, Collider2D collision)
    {
        NetworkAvatarManager.RecordIncineratorDamage(__instance, collision);
    }
}

[HarmonyPatch]
internal static class DuneEatPatch
{
    private static System.Reflection.MethodBase TargetMethod() =>
        AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(AnglerScript), nameof(AnglerScript.Eat)));

    /*
    [Harmony dif]
    --- AnglerScript.Eat
    +++ AnglerScript.Eat (patched)
    @@
    - DismemberManager[] componentsInChildren = bod.GetComponentsInChildren<DismemberManager>();
    + DismemberManager[] componentsInChildren = DuneEatReplication.YummyParts(bod);
    @@
    - componentsInChildren[0].currentDamage = 1E+12f;
    + if (!DuneEatReplication.TryBite(componentsInChildren[0], 1E+12f, this, bod))
    +     yield break;
    @@
    - body.health = Mathf.Clamp(body.health, 0f, 100f);
    + body.health = Mathf.Clamp(body.health, 0f, body.maxHealth);
    */
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
        System.Reflection.MethodBase __originalMethod)
    {
        var codes = instructions.ToList();
        var partCount = codes.FindIndex(code => code.opcode == OpCodes.Ldlen);
        if (partCount < 0 || partCount + 1 >= codes.Count ||
            (codes[partCount + 1].opcode != OpCodes.Brfalse && codes[partCount + 1].opcode != OpCodes.Brfalse_S))
            throw new InvalidOperationException("Dune bite body part check not found.");
        var skipBite = codes[partCount + 1].operand;
        codes[partCount + 1].opcode = OpCodes.Brfalse;
        var eaterField = AccessTools.Field(__originalMethod.DeclaringType, "<>4__this");
        var victimField = AccessTools.Field(__originalMethod.DeclaringType, "bod");
        var damageField = AccessTools.Field(typeof(DismemberManager), nameof(DismemberManager.currentDamage));
        var clamp = AccessTools.Method(typeof(Mathf), nameof(Mathf.Clamp), [typeof(float), typeof(float), typeof(float)]);
        var partsPatched = 0;
        var bitePatched = 0;
        var healthPatched = 0;
        for (var i = 0; i < codes.Count; i++)
        {
            var code = codes[i];
            if (code.operand is System.Reflection.MethodInfo method && method.Name == nameof(Component.GetComponentsInChildren) &&
                method.ReturnType == typeof(DismemberManager[]) && method.GetParameters().Length == 0)
            {
                code.opcode = OpCodes.Call;
                code.operand = AccessTools.Method(typeof(DuneEatReplication), nameof(DuneEatReplication.YummyParts));
                partsPatched++;
            }

            if (code.StoresField(damageField))
            {
                yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(code).MoveBlocksFrom(code);
                yield return new CodeInstruction(OpCodes.Ldfld, eaterField);
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Ldfld, victimField);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(DuneEatReplication), nameof(DuneEatReplication.TryBite)));
                yield return new CodeInstruction(OpCodes.Brfalse, skipBite);
                bitePatched++;
                continue;
            }
            if (code.opcode == OpCodes.Ldc_R4 && Equals(code.operand, 100f) && i + 1 < codes.Count && codes[i + 1].Calls(clamp))
            {
                yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(code).MoveBlocksFrom(code);
                yield return new CodeInstruction(OpCodes.Ldfld, eaterField);
                yield return new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(typeof(AnglerScript), "body"));
                yield return new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(typeof(BodyScript), nameof(BodyScript.maxHealth)));
                healthPatched++;
                continue;
            }
            yield return code;
        }
    }
}

[HarmonyPatch(typeof(Incinerator), "OnTriggerEnter2D")]
internal static class IncineratorPartCleanupPatch
{
    private static void Postfix(Collider2D collision)
    {
        var limb = collision == null ? null : collision.GetComponent<LimbScript>();
        var body = limb == null ? null : limb.body;
        if (body == null || body.isPlayer || body.gameObject.activeSelf) return;

        foreach (var detachedLimb in UnityEngine.Object.FindObjectsOfType<LimbScript>())
            if (detachedLimb != null && detachedLimb.body == body)
                detachedLimb.gameObject.SetActive(false);

        if (body.tails == null) return;
        foreach (var tail in body.tails)
            if (tail != null && !tail.IsChildOf(body.transform))
                tail.gameObject.SetActive(false);
    }
}

[HarmonyPatch(typeof(BloodBars), "FixedUpdate")]
internal static class MultiplayerDamageBarsPatch
{
    private static void Prefix(BloodBars __instance)
    {
        var player = PlayerScript.player;
        if (!MultiplayerSession.IsConnected || __instance == null || player == null ||
            __instance.body != player.bodyScript) return;

        __instance.constTreshold = float.NegativeInfinity;
    }
}

internal static class ClientSawCollisionPatch
{
    internal static bool ShouldRun(SawScript saw, Collision2D collision)
    {
        if (!MultiplayerSession.IsConnected || MultiplayerSession.IsHost) return true;
        var player = PlayerScript.player;
        if (saw == null || collision == null || player == null || player.bodyScript == null) return false;
        var collider = collision.collider;
        var hitBody = collider == null ? null : collider.GetComponentInParent<BodyScript>();
        return hitBody == player.bodyScript;
    }
}

[HarmonyPatch(typeof(DroppedWeapon), "PickupWeapon")]
internal static class ClientDroppedWeaponPickupPatch
{
    private static bool Prefix(DroppedWeapon __instance, BodyScript body)
    {
        if (MultiplayerSession.IsActive && !MultiplayerSession.WeaponPickupEnabled && body != null && body.isPlayer)
            return false;
        if (body != null && GunsawMultiplayerPlugin.World != null)
            GunsawMultiplayerPlugin.World.weapons.QueueWeaponInteraction(__instance, body, InteractionType.WeaponPickup);
        return true;
    }
}

[HarmonyPatch(typeof(DroppedWeapon), "AmmoGet")]
internal static class ClientDroppedWeaponAmmoPatch
{
    private static readonly Dictionary<int, float> pendingWeapons = new ();
    private static readonly List<int> expiredWeapons = [];

    private static bool Prefix(DroppedWeapon __instance, BodyScript body) {
        if (WorldReplication.Instance?.weapons.IsPickupReserved(__instance) == true) return false;
        if (!MultiplayerSession.IsConnected || MultiplayerSession.IsHost) {
            pendingWeapons.Clear();
            return true;
        }

        if (__instance == null || body == null)
            return false;

        var player = PlayerScript.player;
        
        if (player == null || player.bodyScript != body)
            return false;

        var world = GunsawMultiplayerPlugin.World;

        if (world == null)
            return false;

        var now = Time.unscaledTime;

        RemoveExpiredWeapons(now);

        var weaponId = __instance.GetInstanceID();

        if (pendingWeapons.ContainsKey(weaponId))
        {
            pendingWeapons[weaponId] = now + 5f;
            return false;
        }

        pendingWeapons[weaponId] = now + 5f;

        __instance.pickupCool = -1f;
        world.weapons.QueueWeaponInteraction(__instance, body, InteractionType.WeaponAmmoGet);

        return true;
    }

    private static void RemoveExpiredWeapons(float now)
    {
        expiredWeapons.Clear();

        foreach (var pair in pendingWeapons)
        {
            if (pair.Value <= now)
                expiredWeapons.Add(pair.Key);
        }

        for (var i = 0; i < expiredWeapons.Count; i++)
            pendingWeapons.Remove(expiredWeapons[i]);

        expiredWeapons.Clear();
    }
}

[HarmonyPatch(typeof(SpecialTrigger), "Activate")]
internal static class SpecialTriggerActivatePatch
{
    /*
    [Harmony dif]
    --- SpecialTrigger.Activate
    +++ SpecialTrigger.Activate (patched)
    @@
      GameManager.main.EnableAllAis();
    + NetworkAvatarManager.BroadcastDeathByTrigger(text);
    @@ second EnableAllAis call
      GameManager.main.EnableAllAis();
    + NetworkAvatarManager.BroadcastHalfControlByTrigger(text, number);
    */
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var enableAllAis = AccessTools.Method(typeof(GameManager), nameof(GameManager.EnableAllAis));

        var broadcastDeath = AccessTools.Method(typeof(NetworkAvatarManager), nameof(NetworkAvatarManager.BroadcastDeathByTrigger));
        var broadcastHalfControl = AccessTools.Method(typeof(NetworkAvatarManager), nameof(NetworkAvatarManager.BroadcastHalfControlByTrigger));

        var textField = AccessTools.Field(typeof(SpecialTrigger), nameof(SpecialTrigger.text));
        var numberField = AccessTools.Field(typeof(SpecialTrigger), nameof(SpecialTrigger.number));

        var enableAllAisCount = 0;

        foreach (var instruction in instructions)
        {
            yield return instruction;

            if (!instruction.Calls(enableAllAis))
                continue;

            enableAllAisCount++;

            if (enableAllAisCount == 1)
            {
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Ldfld, textField);
                yield return new CodeInstruction(OpCodes.Call, broadcastDeath);
            }
            else if (enableAllAisCount == 2)
            {
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Ldfld, textField);
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Ldfld, numberField);
                yield return new CodeInstruction(OpCodes.Call, broadcastHalfControl);
            }
        }
    }
}

[HarmonyPatch(typeof(Chatter), "Say")]
internal static class MultiplayerNpcChatterPatch
{
    private static bool Prefix(Chatter __instance, int prior, ref int ___curPriority, ref float ___curShowTime, out bool __state)
    {
        __state = prior > ___curPriority || ___curShowTime < 0f;
        if (!MultiplayerSession.IsConnected) return true;
        return MultiplayerSession.IsHost || NpcReplication.AllowRemoteNpcSpeech();
    }

    private static void Postfix(Chatter __instance, string textt, int prior, float time, bool __state)
    {
        if (__state && MultiplayerSession.IsConnected && MultiplayerSession.IsHost)
            NpcReplication.ReplicateNpcSpeech(__instance, textt, prior, time);
    }
}

[HarmonyPatch(typeof(WeaponScript), "Shoot")]
internal static class MultiplayerWeaponShotPatch
{
    [HarmonyPriority(Priority.First)]
    private static bool Prefix(WeaponScript __instance, out NetworkAvatarManager.ShotState __state)
    {
        __state = NetworkAvatarManager.BeginWeaponShot(__instance);
        return !MultiplayerSession.IsConnected || MultiplayerSession.IsHost || __instance == null 
               || (__instance.GetComponentInParent<NpcNetworkReplica>() == null && !NpcReplication.IsClientProxy(__instance.body));
    }

    private static Exception Finalizer(Exception __exception, NetworkAvatarManager.ShotState __state)
    {
        NetworkAvatarManager.CompleteWeaponShot(__state, __exception == null);
        return __exception;
    }
    
    /*
    [Harmony dif]
    --- WeaponScript.Shoot
    +++ WeaponScript.Shoot (patched)
    @@
    - rigidbody.AddForceAtPosition(force, position, mode)
    + NetworkAvatarManager.AddForceAtPositionWithPropAuthority(rigidbody, force, position, mode)
    - Sound.Play(...)
    + NetworkAvatarManager.PlayPlayerActionSound(...)
    @@ lamp destruction
    + WorldReplication.NotifyShotLamp(raycastHit2D2);
    */
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var patched = new List<CodeInstruction>(instructions);
        var original = AccessTools.Method(typeof(Rigidbody2D), nameof(Rigidbody2D.AddForceAtPosition), new[] { typeof(Vector2), typeof(Vector2), typeof(ForceMode2D) });

        var replacement = AccessTools.Method(typeof(NetworkAvatarManager), nameof(NetworkAvatarManager.AddForceAtPositionWithPropAuthority));
        var soundReplacement = AccessTools.Method(typeof(NetworkAvatarManager), nameof(NetworkAvatarManager.PlayPlayerActionSound));
        var compareTag = AccessTools.Method(typeof(GameObject), nameof(GameObject.CompareTag), new[] { typeof(string) });
        var notifyLamp = AccessTools.Method(typeof(WorldReplication), nameof(WorldReplication.NotifyShotLamp));
        var destroy = AccessTools.Method(typeof(UnityEngine.Object), nameof(UnityEngine.Object.Destroy), new[] { typeof(UnityEngine.Object) });

        for (var index = 3; index < patched.Count - 2; index++)
        {
            var instruction = patched[index];
            if (instruction.Calls(original))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = replacement;
            }
            else if (instruction.operand is System.Reflection.MethodInfo method && method.DeclaringType == typeof(Sound) && method.Name == nameof(Sound.Play))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = soundReplacement;
            }
            if (!instruction.Calls(destroy) || index < 9 ||
                patched[index - 6].opcode != OpCodes.Ldstr || (string)patched[index - 6].operand != "Lamp" ||
                !patched[index - 5].Calls(compareTag) ||
                patched[index - 4].opcode != OpCodes.Brfalse && patched[index - 4].opcode != OpCodes.Brfalse_S)
                continue;
            var local = patched[index - 3];
            if (local.opcode != OpCodes.Ldloca && local.opcode != OpCodes.Ldloca_S) continue;
            patched.Insert(index - 3, new CodeInstruction(OpCodes.Ldloc, local.operand));
            patched.Insert(index - 2, new CodeInstruction(OpCodes.Call, notifyLamp));
            break;
        }
        return patched;
    }
}

[HarmonyPatch(typeof(BodyScript), "KickDelayed")]
internal static class MultiplayerPlayerKickDelayedPatch
{
    private static bool Prefix(BodyScript __instance, out NetworkAvatarManager.ShotState __state)
    {
        __state = NetworkAvatarManager.BeginMeleeAttack(__instance);
        NetworkAvatarManager.BeginPlayerSound(__instance);
        return !PropHuntSystem.IsProp(__instance);
    }

    private static Exception Finalizer(Exception __exception, NetworkAvatarManager.ShotState __state, BodyScript __instance)
    {
        NetworkAvatarManager.EndMeleeAttack(__state);
        NetworkAvatarManager.EndPlayerSound(__instance);
        return __exception;
    }

    /*
    [Harmony dif]
    --- BodyScript.KickDelayed
    +++ BodyScript.KickDelayed (patched)
    @@
    - rigidbody.AddForce(force, mode)
    + NetworkAvatarManager.AddForceWithPropAuthority(rigidbody, force, mode)
    - Sound.Play(...)
    + NetworkAvatarManager.PlayPlayerActionSound(...)
    */
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var original = AccessTools.Method(typeof(Rigidbody2D), nameof(Rigidbody2D.AddForce), new[] { typeof(Vector2), typeof(ForceMode2D) });
        var replacement = AccessTools.Method(typeof(NetworkAvatarManager), nameof(NetworkAvatarManager.AddForceWithPropAuthority));
        var soundReplacement = AccessTools.Method(typeof(NetworkAvatarManager), nameof(NetworkAvatarManager.PlayPlayerActionSound));

        foreach (var instruction in instructions)
        {
            if (instruction.Calls(original))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = replacement;
            }
            else if (instruction.operand is System.Reflection.MethodInfo method && method.DeclaringType == typeof(Sound) && method.Name == nameof(Sound.Play))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = soundReplacement;
            }

            yield return instruction;
        }
    }
}

[HarmonyPatch]
internal static class MultiplayerWeaponEffectPatch
{
    private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(AnimatedBodyScript), nameof(AnimatedBodyScript.DoCasing));
        yield return AccessTools.Method(typeof(AnimatedBodyScript), nameof(AnimatedBodyScript.DropMag));
    }

    private static void Prefix(AnimatedBodyScript __instance, System.Reflection.MethodBase __originalMethod)
    {
        var mag = __originalMethod.Name == nameof(AnimatedBodyScript.DropMag);
        if (!MultiplayerSession.IsConnected || __instance == null) return;
        var body = __instance.GetComponentInParent<BodyScript>();
        var player = PlayerScript.player;
        if (body == null || player == null || body != player.bodyScript || body.weapon == null) return;
        if (mag && (!body.weapon.isReloading || CustomWeaponsCompatibility.SuppressMagazine(body.weapon.stats))) return;
        MultiplayerSession.Send(new ReloadEffectPacket(mag));
    }
}

[HarmonyPatch(typeof(WeaponScript), nameof(WeaponScript.RefillAmmo))]
internal static class AdvancedLogicWeaponReloadPatch
{
    private static void Prefix(WeaponScript __instance, out int __state) => __state = __instance.ammo;

    private static void Postfix(WeaponScript __instance, int __state)
    {
        if (__instance.ammo <= __state || __instance.body == null || __instance.body != PlayerScript.player?.bodyScript
            || __instance.stats == null) return;
        LogicTickService.PublishOwnerWeaponActivity(AdvancedWeaponActivity.Reloaded, __instance.stats.name);
    }
}

[HarmonyPatch(typeof(VelvetScript), "Shoot")]
internal static class MultiplayerVelvetWebPatch
{
    private static void Postfix(VelvetScript __instance)
    {
        NetworkAvatarManager.ReplicateVelvetWeb(__instance);
    }
}

[HarmonyPatch(typeof(TeleportZone), "Activate")]
internal static class MultiplayerTeleportZonePatch
{
    private static void Prefix(TeleportZone __instance, int idd,
        out (List<NetworkAvatarManager.SuppressedTeleportBody> Suppressed, BodyScript? Body, Vector3 Position) __state)
    {
        NetworkAvatarManager.ReplicateTeleportZone(__instance, idd);
        var body = MultiplayerSession.IsInLobby ? PlayerScript.player?.bodyScript : null;
        __state = (NetworkAvatarManager.SuppressRemoteTeleportEffects(__instance, idd), body,
            body == null ? default : body.transform.position);
    }

    private static void Postfix((List<NetworkAvatarManager.SuppressedTeleportBody> Suppressed, BodyScript? Body, Vector3 Position) __state)
    {
        NetworkAvatarManager.RestoreRemoteTeleportEffects(__state.Suppressed);
        if (__state.Body != null && __state.Body.transform.position != __state.Position)
            LocalPlayerReplication.MarkPositionChanged();
    }
}

[HarmonyPatch(typeof(BodyScript), "Kick")]
internal static class MultiplayerPlayerKickPatch
{
    private static bool Prefix(BodyScript __instance, out NetworkAvatarManager.ShotState __state)
    {
        __state = NetworkAvatarManager.BeginMeleeAttack(__instance);
        NetworkAvatarManager.BeginPlayerSound(__instance);
        return !PropHuntSystem.IsProp(__instance);
    }

    private static Exception Finalizer(Exception __exception, NetworkAvatarManager.ShotState __state, BodyScript __instance)
    {
        NetworkAvatarManager.EndMeleeAttack(__state);
        NetworkAvatarManager.EndPlayerSound(__instance);
        return __exception;
    }
    
    /*
    [Harmony dif]
    --- BodyScript.Kick
    +++ BodyScript.Kick (patched)
    @@
    - rigidbody.AddForce(force, mode)
    + NetworkAvatarManager.AddForceWithPropAuthority(rigidbody, force, mode)
    - Sound.Play(...)
    + NetworkAvatarManager.PlayPlayerActionSound(...)
    */
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var original = AccessTools.Method(
            typeof(Rigidbody2D),
            nameof(Rigidbody2D.AddForce),
            new[]
            {
                typeof(Vector2),
                typeof(ForceMode2D)
            });

        var replacement = AccessTools.Method(typeof(NetworkAvatarManager), nameof(NetworkAvatarManager.AddForceWithPropAuthority));
        var soundReplacement = AccessTools.Method(typeof(NetworkAvatarManager), nameof(NetworkAvatarManager.PlayPlayerActionSound));

        foreach (var instruction in instructions)
        {
            if (instruction.Calls(original))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = replacement;
            }
            else if (instruction.operand is System.Reflection.MethodInfo method && method.DeclaringType == typeof(Sound) && method.Name == nameof(Sound.Play))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = soundReplacement;
            }

            yield return instruction;
        }
    }
}

[HarmonyPatch(typeof(AIScript), "FixedUpdate")]
internal static class MultiplayerNpcTargetPatch
{
    /*
    [Harmony dif]
    --- AIScript.FixedUpdate
    +++ AIScript.FixedUpdate (patched)
    @@
    - left.team != right.team
    + NetworkAvatarManager.NpcTeamsDiffer(left, right)
    */
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var original = AccessTools.Field(typeof(BodyScript), nameof(BodyScript.team));
        var inequalityOp = AccessTools.Method(typeof(string), "op_Inequality");
        var replacement = AccessTools.Method(typeof(NetworkAvatarManager), nameof(NetworkAvatarManager.NpcTeamsDiffer));
        
        foreach (var i in instructions)
        {
            if (i.LoadsField(original))
            {
                i.opcode = OpCodes.Nop; // nop
                i.operand = null;
            }
            else if (i.Calls(inequalityOp)) 
                i.operand = replacement;
            
            yield return i;
        }
    }

    private static bool Prefix(AIScript __instance)
    {
        if (__instance == null || !LoadDistanceSystem.ShouldTickNpc(__instance.body)) return false;
        NetworkAvatarManager.PrepareNpcTarget(__instance);
        return true;
    }
}

[HarmonyPatch(typeof(BodyScript), nameof(BodyScript.SwitchDir))]
internal static class AdvancedLogicNpcGuidanceFacingPatch
{
    private static bool Prefix(BodyScript __instance) =>
        AdvancedLogicNpcLook.CanTurn(__instance) ?? AdvancedLogicNpcMovement.CanTurn(__instance);
}

[HarmonyPatch(typeof(AIScript), "Update")]
internal static class MultiplayerAllyPvpTargetPatch
{
    private static void Prefix(AIScript __instance)
    {
        if (__instance == null) return;
        var body = __instance.body;
        var target = __instance.targetBody;
        if (!MultiplayerSession.IsConnected || !MultiplayerSession.PvpEnabled || body == null ||
            (!body.wasAlly && body.team != "goodguys") || target == null || !target.isPlayer) return;
        __instance.targetBody = null;
        __instance.alerted = false;
        __instance.seesPlayer = false;
        __instance.susness = 0f;
        __instance.timeSinceLastSeen = 50f;
        __instance.timeSinceFirstSaw = 0f;
    }
}

[HarmonyPatch(typeof(CarverCamo), "Update")]
internal static class MultiplayerVoyagerPvpVisualPatch
{
    private static void Postfix(CarverCamo __instance)
    {
        if (__instance == null) return;
        var body = __instance.GetComponent<BodyScript>();
        VoyagerBody.UpdatePvpVoyagerVisuals(body, Time.deltaTime);
    }
}

[HarmonyPatch(typeof(GrenadeScript), "SetBody")]
internal static class MultiplayerGrenadeOwnerPatch
{
    private static void Postfix(GrenadeScript __instance, BodyScript body)
    {
        NetworkAvatarManager.ConfigureProjectileCollisions(__instance, body);
    }
}

[HarmonyPatch(typeof(RocketProjectile), "SetBody")]
internal static class MultiplayerRocketOwnerPatch
{
    private static void Postfix(RocketProjectile __instance, BodyScript body)
    {
        NetworkAvatarManager.ConfigureProjectileCollisions(__instance, body);
    }
}

[HarmonyPatch(typeof(RocketProjectile), "Update")]
internal static class MultiplayerRocketUpdatePatch
{
    private static void Prefix(RocketProjectile __instance, out RocketProjectile __state)
    {
        __state = NetworkAvatarManager.BeginRocketUpdate(__instance);
    }

    private static Exception Finalizer(Exception __exception, RocketProjectile __state)
    {
        NetworkAvatarManager.EndRocketUpdate(__state);
        return __exception;
    }
}

[HarmonyPatch(typeof(ExplosionHandler), "CreateExplosion")]
internal static class MultiplayerExplosionPatch
{
    /*
    [Harmony dif]
    --- ExplosionHandler.CreateExplosion
    +++ ExplosionHandler.CreateExplosion (patched)
    @@
    - Physics2D.OverlapCircleAll(point, radius)
    + NetworkAvatarManager.ExcludeHostFromExplosion(Physics2D.OverlapCircleAll(point, radius))
    */
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var original = AccessTools.Method(typeof(Physics2D), nameof(Physics2D.OverlapCircleAll), new[] { typeof(Vector2), typeof(float) });
        var replacement = AccessTools.Method(typeof(NetworkAvatarManager), nameof(NetworkAvatarManager.ExcludeHostFromExplosion));
        
        foreach (var i in instructions)
        {
            yield return i;
            if (i.Calls(original))
                yield return new CodeInstruction(OpCodes.Call, replacement);
        }
    }

    private static void Prefix(GameObject explosionObj, Vector2 pos, float range, float force, ref float damage, ref int fireAmount, out NetworkAvatarManager.ShotState __state)
    {
        var projectile = NetworkAvatarManager.ResolveExplosionProjectile(explosionObj);
        if (MultiplayerSession.IsInLobby && projectile != null && (projectile.GetComponentInChildren<RocketProjectile>(true) != null || projectile.GetComponentInChildren<GrenadeScript>(true) != null))
             damage *= 2f; // Not vanilla but fun
        if (NetworkAvatarManager.ShouldSuppressClientProjectileFires(projectile)) fireAmount = 0;
        __state = NetworkAvatarManager.BeginProjectileExplosion(projectile);
        NetworkAvatarManager.ReplicateProjectileImpact(projectile, pos);
        var barrel = explosionObj == null ? null : explosionObj.GetComponent<CrateScript>();
        NetworkAvatarManager.ReplicateExplosion(explosionObj, pos, range, force, barrel != null && barrel.breakType == CrateScript.BreakType.Explode);
    }

    private static Exception Finalizer(Exception __exception, NetworkAvatarManager.ShotState __state, BodyScript __instance)
    {
        NetworkAvatarManager.EndWeaponShot(__state);
        return __exception;
    }
}

[HarmonyPatch(typeof(ExplosionHandler), "CreateExplosion")]
internal static class ExplosionCrackLifetimePatch
{
    private static void DestroyCrack(UnityEngine.Object crack)
    {
        if (MultiplayerSession.IsInLobby) UnityEngine.Object.Destroy(crack, LevelCleanupSystem.TraceLifetime);
    }

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) {
        var destroy = AccessTools.Method(typeof(ExplosionCrackLifetimePatch), nameof(DestroyCrack));
        var foundPrefab = false;

        foreach (var instruction in instructions)
        {
            yield return instruction;

            if (instruction.opcode == OpCodes.Ldstr && instruction.operand is string path && (path == "Spawnables/BackgroundCrack" || path == "Spawnables/FloorCrack"))
            {
                foundPrefab = true;
                continue;
            }

            if (!foundPrefab)
                continue;

            if (instruction.Calls(AccessTools.Method(typeof(UnityEngine.Object), nameof(UnityEngine.Object.Instantiate), new[] { typeof(UnityEngine.Object), typeof(Vector3), typeof(Quaternion) })))
            {
                yield return new CodeInstruction(OpCodes.Dup);
                yield return new CodeInstruction(OpCodes.Call, destroy);

                foundPrefab = false;
            }
        }
    }
}

[HarmonyPatch(typeof(PlayerScript), "DoBodyMouseOver")]
internal static class RemotePlayerMouseOverPatch
{
    private static bool Prefix(PlayerScript __instance, BodyScript body)
    {
        if (body == null || body.GetComponentInParent<NetworkReplica>() == null) return true;
        if (__instance != null && __instance.mouseOverText != null)
            __instance.mouseOverText.color = Color.clear;
        return false;
    }
}

[HarmonyPatch(typeof(Chatter), "AllyDied")]
internal static class NetworkChatterAllyDiedPatch
{
    private static bool Prefix(Chatter __instance)
    {
        return __instance != null && __instance.body != null && __instance.ai != null &&
            __instance.GetComponentInParent<NetworkReplica>() == null;
    }
}

[HarmonyPatch(typeof(Chatter), "Died")]
internal static class NetworkChatterDiedPatch
{
    private static bool Prefix(Chatter __instance)
    {
        return __instance != null && __instance.body != null && __instance.ai != null;
    }
}

[HarmonyPatch(typeof(SceneLoader), "LoadScene")]
internal static class HostSceneReloadNotifyPatch
{
    private static void Prefix(string scene)
    {
        if (MultiplayerSession.IsHosting && scene != "LevelLoader")
            MultiplayerSession.EndHostCustomLevel(scene);
    }

    private static void Postfix(string scene)
    {
        if (!MultiplayerSession.IsHosting) return;
        if (scene != SceneManager.GetActiveScene().name) return;
        MultiplayerSession.NotifyHostSceneReload(scene);
    }
}

[HarmonyPatch(typeof(GameManager), "Restart")]
internal static class ClientRestartAsDeathPatch
{
    private static bool Prefix()
    {
        return LocalPlayerReplication.HandleClientRestart();
    }
}

[HarmonyPatch(typeof(PlayerScript), "Update")]
internal static class ClientRestartKeyPatch
{
    private static void Prefix(PlayerScript __instance)
    {
        if (!MultiplayerSession.IsConnected || MultiplayerSession.IsHost || __instance == null ||
            GameManager.main == null || GameManager.main.paused || MultiplayerLobbyUi.IsOpenInGame || __instance.keys == null
            || LogicTickService.HudCapturesInput) return;
        KeyCode restartKey;
        if (!__instance.keys.TryGetValue("Restart", out restartKey) || !Input.GetKeyDown(restartKey)) return;
        LocalPlayerReplication.KillLocalPlayer(PlayerDeathCause.SelfKill);
        ClientRestartSceneLoadPatch.SuppressNextLoad();
    }
}

[HarmonyPatch(typeof(SceneLoader), "LoadScene")]
internal static class ClientRestartSceneLoadPatch
{
    private static bool suppressNextLoad;

    internal static void SuppressNextLoad()
    {
        suppressNextLoad = true;
    }

    private static bool Prefix()
    {
        if (!suppressNextLoad) return true;
        suppressNextLoad = false;
        return false;
    }
}

[HarmonyPatch(typeof(AnimatedBodyScript), "DoStepSound")]
internal static class AnimatedBodyStepSoundSafetyPatch
{
    private static bool Prefix(AnimatedBodyScript __instance, ref BodyScript ___body)
    {
        if (___body == null && __instance != null)
            ___body = __instance.GetComponentInParent<BodyScript>();
        return ___body != null;
    }
}

[HarmonyPatch(typeof(MissionManager), "EnemyKilled")]
internal static class ClientMissionEnemyCountPatch
{
    private static bool Prefix()
    {
        return !MultiplayerSession.IsConnected || MultiplayerSession.IsHost;
    }
}

[HarmonyPatch(typeof(BodyScript), "DoStepSound")]
internal static class MultiplayerStepSoundPatch
{
    private static void Postfix(BodyScript __instance, SType ___currentSurface)
    {
        NetworkAvatarManager.ReplicateFootstep(__instance, ___currentSurface);
    }
}

[HarmonyPatch(typeof(AnimatedBodyScript), "DoSound")]
internal static class MultiplayerAnimatedSoundPatch
{
    private static void Postfix(AnimatedBodyScript __instance, string name, bool __runOriginal)
    {
        if (__runOriginal) NetworkAvatarManager.ReplicateAnimatedSound(__instance, name);
    }
}

[HarmonyPatch(typeof(DroppedWeapon), "PickupWeapon")]
internal static class MultiplayerWeaponPickupSoundPatch
{
    private static void Postfix(BodyScript body) => NetworkAvatarManager.ReplicateWeaponPickup(body);
}

[HarmonyPatch(typeof(BodyScript), "DoGrunt")]
internal static class MultiplayerPainSoundPatch
{
    private static void Prefix(BodyScript __instance, out bool __state)
    {
        __state = __instance != null && GameManager.main != null && GameManager.main.whinesEnabled &&
            __instance.painNoises != null && __instance.painNoises.Count > 0 &&
            __instance.screamTime < 0f && __instance.IsConsc();
    }

    private static void Postfix(BodyScript __instance, bool __state)
    {
        if (__state) NetworkAvatarManager.ReplicatePain(__instance);
    }
}

[HarmonyPatch(typeof(BodyScript), "DoScream")]
internal static class MultiplayerDeathSoundPatch
{
    private static void Prefix(BodyScript __instance, out bool __state)
    {
        __state = __instance != null && __instance.deathNoises != null && __instance.deathNoises.Count > 0;
    }

    private static void Postfix(BodyScript __instance, bool __state)
    {
        if (__state) NetworkAvatarManager.ReplicateScream(__instance);
    }
}
