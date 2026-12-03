using UnityEngine;

internal static class ObserverSystem
{
    private static int pendingActivation;
    private static int pendingDeath;
    private static bool applyingActivation;
    private static bool suppressObserverError;
    private static bool observerActive;
    private static PlayerScript? scriptedPlayer;
    private static BodyScript? scriptedBody;
    private static Vector3 scriptedOrigin;
    private static Quaternion scriptedRotation;
    private static bool suppressStatesUntilActivation;
    private static readonly object stateLock = new();
    private static ObserverStatePacket latestState;
    private static bool hasState;

    internal static bool AllowActivation()
    {
        if (MultiplayerSession.IsActive && !applyingActivation && !MultiplayerSession.AllowObserver) return false;
        ClearScriptedState();
        if (!MultiplayerSession.IsActive || applyingActivation) return true;
        MultiplayerSession.Send(new ObserverEventPacket(), MultiplayerSession.IsHost ? (ushort)0 : MultiplayerSession.HostPeerId);
        return true;
    }

    internal static bool SetFromMap(BodyScript body, bool active)
    {
        var player = PlayerScript.player;
        if (player == null || player.bodyScript != body || player.observer == null) return false;
        if (!active)
        {
            ClearScriptedState();
            return !player.observed;
        }
        if (!body.isAlive || !MultiplayerSession.AllowObserver) return false;
        if (player.observed) return scriptedPlayer == player && scriptedBody == body;

        scriptedPlayer = player;
        scriptedBody = body;
        scriptedOrigin = player.observer.position;
        scriptedRotation = player.observer.rotation;
        player.observer.position = body.transform.position + Vector3.up * 20f;
        player.observed = true;
        return true;
    }

    internal static bool IsScripted(PlayerScript player) => scriptedPlayer != null && scriptedPlayer == player;

    internal static void ClearScriptedState()
    {
        var player = scriptedPlayer;
        scriptedPlayer = null;
        scriptedBody = null;
        if (player == null) return;
        player.observed = false;
        if (player.observer != null) player.observer.SetPositionAndRotation(scriptedOrigin, scriptedRotation);
    }

    internal static void ResetActivationSequence()
    {
        if (PlayerScript.player != null) PlayerScript.player.sequence2Index = 0;
    }

    internal static void QueueActivation()
    {
        suppressStatesUntilActivation = false;
        if (MultiplayerSession.AllowObserver) Interlocked.Exchange(ref pendingActivation, 1);
    }

    internal static void QueueDeath() => Interlocked.Exchange(ref pendingDeath, 1);

    internal static void QueueState(ObserverStatePacket state)
    {
        if (suppressStatesUntilActivation && state.Active) return;
        if (!state.Active)
        {
            ResetForLevelChange();
            return;
        }
        lock (stateLock)
        {
            latestState = state;
            hasState = true;
            if (state.Active) Interlocked.Exchange(ref pendingActivation, 1);
        }
    }

    internal static void SendCurrentState(ushort peerId)
    {
        if (!MultiplayerSession.IsHost || peerId == 0) return;
        lock (stateLock)
            MultiplayerSession.Send(new ObserverStatePacket(latestState.PositionX, latestState.PositionY,
                latestState.Rotation, observerActive), peerId);
    }

    internal static void BeginOriginalActivation() => suppressObserverError = MultiplayerSession.IsInLobby;
    internal static void EndOriginalActivation() => suppressObserverError = false;
    internal static bool SuppressError(object message) => suppressObserverError && message is string text && text == "why did you do that";

    internal static void MarkActive()
    {
        if (PlayerScript.player != null && PlayerScript.player.observed) observerActive = true;
    }

    internal static void BroadcastResetForLevelChange()
    {
        if (MultiplayerSession.IsHost) MultiplayerSession.Send(new ObserverStatePacket(0f, 0f, 0f, false));
        ResetForLevelChange();
    }

    internal static void ResetForLevelChange(bool suppressStates = true)
    {
        ClearScriptedState();
        Interlocked.Exchange(ref pendingActivation, 0);
        Interlocked.Exchange(ref pendingDeath, 0);
        observerActive = false;
        suppressStatesUntilActivation = suppressStates;
        lock (stateLock) hasState = false;
        if (PlayerScript.player != null) PlayerScript.player.observed = false;
        Application.targetFrameRate = -1;
    }

    internal static void Tick()
    {
        if (!MultiplayerSession.IsActive)
        {
            Interlocked.Exchange(ref pendingActivation, 0);
            Interlocked.Exchange(ref pendingDeath, 0);
            observerActive = false;
            lock (stateLock) hasState = false;
            return;
        }
        if (Interlocked.Exchange(ref pendingDeath, 0) != 0)
        {
            var body = PlayerScript.player == null ? null : PlayerScript.player.bodyScript;
            if (body != null && body.isAlive)
            {
                NetworkAvatarManager.RecordEnvironmentalDeathCause(body, PlayerDeathCause.Observer);
                body.Death();
            }
        }
        if (Interlocked.CompareExchange(ref pendingActivation, 0, 0) == 0) return;
        var player = PlayerScript.player;
        if (player == null) return;
        Interlocked.Exchange(ref pendingActivation, 0);
        applyingActivation = true;
        try { player.Observify(); }
        finally { applyingActivation = false; }
        observerActive = player.observed;
        Application.targetFrameRate = -1;
    }

    internal static void UpdateTarget(PlayerScript player)
    {
        if (IsScripted(player))
        {
            if (scriptedBody == null || player.bodyScript != scriptedBody || !scriptedBody.isAlive
                || player.observer == null || !MultiplayerSession.AllowObserver)
                ClearScriptedState();
            else if (Chase(player.observer, scriptedBody.transform.position) < 1f)
            {
                var body = scriptedBody;
                ClearScriptedState();
                NetworkAvatarManager.RecordEnvironmentalDeathCause(body, PlayerDeathCause.Observer);
                body.Death();
            }
            return;
        }
        if (!MultiplayerSession.IsActive || player == null || !player.observed || player.observer == null) return;
        if (!MultiplayerSession.IsHost)
        {
            lock (stateLock)
            {
                if (!hasState) return;
                player.observer.position = new Vector3(latestState.PositionX, latestState.PositionY, player.observer.position.z);
                player.observer.eulerAngles = new Vector3(0f, 0f, latestState.Rotation);
            }
            return;
        }
        var replica = FindNearestReplica(player.bodyScript, player.observer);
        var target = replica == null ? player.bodyScript : replica.remoteBody;
        if (target == null) return;
        var targetPosition = replica == null
            ? target.transform.position
            : new Vector3(replica.lastAuthoritativePosition.x, replica.lastAuthoritativePosition.y,
                target.transform.position.z);
        var distanceSquared = Chase(player.observer, targetPosition);
    
        var state = new ObserverStatePacket(player.observer.position.x, player.observer.position.y,
            player.observer.eulerAngles.z, true);
        lock (stateLock)
        {
            latestState = state;
            hasState = true;
        }
        MultiplayerSession.Send(state);
      
        if (!MultiplayerSession.IsHost || distanceSquared >= 1f) return;
        
        if (target == PlayerScript.player.bodyScript && target.isAlive)
        {
         
            NetworkAvatarManager.RecordEnvironmentalDeathCause(target, PlayerDeathCause.Observer);
            target.Death();
            return;
        }
        
        if (replica != null) MultiplayerSession.Send(new ObserverKillPacket(), replica.remotePeerId);
    }

    private static float Chase(Transform observer, Vector3 position)
    {
        observer.position = Vector3.MoveTowards(observer.position, position, Time.unscaledDeltaTime * 3f);
        var direction = (Vector2)position - (Vector2)observer.position;
        if (direction.sqrMagnitude > 0.0001f)
            observer.eulerAngles = new Vector3(0f, 0f, Mathf.Atan2(direction.x, -direction.y) * Mathf.Rad2Deg - 90f);
        return direction.sqrMagnitude;
    }

    internal static bool AllowQuit()
    {
        if (!MultiplayerSession.IsActive || PlayerScript.player == null || !PlayerScript.player.observed
            || IsScripted(PlayerScript.player)) return true;
        return false;
    }

    private static NetworkAvatarReplication FindNearestReplica(BodyScript localBody, Transform observer)
    {
        if (observer == null) return null;
        var closestDistance = localBody != null && localBody.isAlive
            ? ((Vector2)localBody.transform.position - (Vector2)observer.position).sqrMagnitude
            : float.MaxValue;
        NetworkAvatarReplication closest = null;
        foreach (var replica in NetworkAvatarManager.replicas.Values)
        {
            var body = replica == null ? null : replica.remoteBody;
            if (body == null || !body.isAlive || !body.gameObject.activeInHierarchy || replica.remotePeerId == 0) continue;
            var position = replica.hasAuthoritativePosition
                ? replica.lastAuthoritativePosition
                : (Vector2)body.transform.position;
            var distance = (position - (Vector2)observer.position).sqrMagnitude;
            if (distance >= closestDistance) continue;
            closest = replica;
            closestDistance = distance;
        }
        return closest;
    }
}
