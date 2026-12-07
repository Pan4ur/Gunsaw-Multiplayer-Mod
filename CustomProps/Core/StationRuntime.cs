using UnityEngine;

internal abstract class StationRuntime : MonoBehaviour
{
    private const float UseDistanceSquared = 1.5625f;
    private static readonly Dictionary<ulong, StationRuntime> stations = new();

    private ulong id;
    private int cooldown;
    private bool oneTimeUse;
    private int useCount;
    private readonly Dictionary<ushort, int> usedPlayers = new();
    private float readyAt;
    private float requestedAt = -10f;
    private SpriteRenderer? useIcon;

    internal static IEnumerable<StationRuntime> All => stations.Values;
    internal static bool HasCooldowns => stations.Values.Any(station => station != null && station.CooldownRemaining > 0f);
    internal float CooldownRemaining => PermanentCooldown ? 0f : Mathf.Max(0f, readyAt - Time.unscaledTime);
    protected virtual float PromptHeight => 1.2f;
    protected virtual float RadiusSquared => UseDistanceSquared;
    protected virtual bool EpochScoped => false;
    protected virtual bool PermanentCooldown => false;
    protected bool IsCoolingDown => PermanentCooldown ? useCount > 0 : CooldownRemaining > 0f;
    protected bool HasUsePrompt { get; private set; }
    protected SpriteRenderer? UseIcon => useIcon;
    internal Vector3 PromptPosition => transform.position + Vector3.up * PromptHeight;

    protected bool AvailableFor(ushort peerId) =>
        !MultiplayerSession.PropHuntEnabled && !(oneTimeUse && HasUsed(peerId)) && !IsCoolingDown;

    protected virtual bool CanOffer(BodyScript body, ushort peerId) => true;
    protected virtual bool TryAuthorize(BodyScript body, ushort peerId) => true;
    protected virtual Vector2 PositionOf(BodyScript body, ushort peerId) => body.transform.position;

    private bool HasUsed(ushort peerId) =>
        usedPlayers.TryGetValue(peerId, out var usedSession) &&
        TryGetUserSession(peerId, out var session) && usedSession == session;

    private static bool TryGetUserSession(ushort peerId, out int session)
    {
        if (peerId != MultiplayerSession.LocalPeerId)
            return MultiplayerSession.TryGetPeerSession(peerId, out _, out session);

        session = MultiplayerSession.LocalSessionSequence;
        return true;
    }

    internal string CooldownText
    {
        get
        {
            var seconds = (long)Math.Ceiling(CooldownRemaining);
            return $"{seconds / 60:00}:{seconds % 60:00}";
        }
    }

    protected void Configure(bool once, int seconds)
    {
        oneTimeUse = once;
        cooldown = Mathf.Max(0, seconds);
        id = NetworkWireId.FromString(gameObject.name);
        stations[id] = this;
    }

    private static StationRuntime? Nearby()
    {
        var player = PlayerScript.player;
        var body = player == null ? null : player.bodyScript;
        if (body == null || !body.isAlive || !body.IsConsc() || Time.timeScale == 0f || (GameManager.main != null && GameManager.main.paused) || MultiplayerHud.IsTyping ||
            Controls.IsTextInputSelected || ArsenalMenu.IsOpen || PaperNoteMenu.BlocksInput || LogicTickService.HudCapturesInput)
            return null;

        StationRuntime? nearest = null;
        var distance = float.PositiveInfinity;
        foreach (var station in stations.Values)
        {
            if (station == null || !station.isActiveAndEnabled || !station.AvailableFor(MultiplayerSession.LocalPeerId)) continue;
            var squared = ((Vector2)(body.transform.position - station.transform.position)).sqrMagnitude;
            if (!(squared < distance && squared < station.RadiusSquared) || !station.CanOffer(body, MultiplayerSession.LocalPeerId))
                continue;
            
            nearest = station;
            distance = squared;
        }
        return nearest;
    }

    protected virtual void Update()
    {
        if (Nearby() != this || !Input.GetKeyDown(PlayerScript.player.keys["Use"]) || Time.unscaledTime - requestedAt < 0.5f) 
            return;
        
        requestedAt = Time.unscaledTime;
        var epoch = EpochScoped ? (int?)MultiplayerSession.CurrentSceneEpoch : null;
        if (MultiplayerSession.IsConnected && !MultiplayerSession.IsHost)
            MultiplayerSession.Send(new WorldInteractionPacket(EpochScoped ? InteractionType.LogicInteractionUse : InteractionType.StationUse,
                id, sceneEpoch: epoch), MultiplayerSession.HostPeerId);
        else TryUse(id, MultiplayerSession.LocalPeerId, epoch);
    }

    protected virtual void LateUpdate()
    {
        var nearby = HasUsePrompt = Nearby() == this;
        if (useIcon == null)
        {
            var source = PlayerScript.player == null ? null : PlayerScript.player.buttonKeyIcon;
            if (!nearby || source == null) 
                return;
            
            useIcon = Instantiate(source, transform);
            useIcon.gameObject.name = "Use Icon";
            useIcon.gameObject.SetActive(true);
        }
        useIcon.transform.position = PromptPosition;
        useIcon.transform.rotation = Quaternion.identity;
        useIcon.enabled = nearby;
    }

    private bool MatchesEpoch(int? epoch) => EpochScoped == epoch.HasValue
        && (!epoch.HasValue || LogicTickService.IsLoadedMapEpoch(epoch.Value, gameObject.scene.handle));

    internal static void TryUse(ulong stationId, ushort peerId, int? epoch = null)
    {
        if (!LogicTickService.CanSimulate || !stations.TryGetValue(stationId, out var station) || station == null
            || !station.isActiveAndEnabled || !station.MatchesEpoch(epoch) || !station.AvailableFor(peerId))
            return;
        
        var body = BodyFor(peerId);
        if (body == null || !body.isAlive || !body.IsConsc()) return;
        var distance = (station.PositionOf(body, peerId) - (Vector2)station.transform.position).sqrMagnitude;
        if (!(distance <= station.RadiusSquared) || !station.CanOffer(body, peerId) || !station.TryAuthorize(body, peerId)) return;

        var packet = station.UsedPacket(peerId, station.useCount + 1, station.cooldown, true);
        ApplyUsed(packet);
        if (MultiplayerSession.IsConnected) 
            MultiplayerSession.Send(packet);
    }

    internal static void ApplyUsed(WorldInteractionPacket packet)
    {
        if (!stations.TryGetValue(packet.TargetId, out var station) || station == null || !station.MatchesEpoch(packet.SceneEpoch)
            || packet.PreviousAmmo < station.useCount || packet.PreviousAmmo <= 0 ||
            (packet.Manual && packet.PreviousAmmo == station.useCount) || float.IsNaN(packet.Damage) || float.IsInfinity(packet.Damage) || packet.Damage < 0f)
            return;

        station.useCount = packet.PreviousAmmo;
       
        var peerId = (ushort)packet.WeaponSlot;
        var local = peerId == MultiplayerSession.LocalPeerId;
        if (station.oneTimeUse && (packet.Manual || peerId != 0) && (local || MultiplayerSession.IsHosting) &&
            TryGetUserSession(peerId, out var session))
            station.usedPlayers[peerId] = session;
       
        station.readyAt = Time.unscaledTime + packet.Damage;

        if (packet.Manual)
            station.OnUsed(BodyFor(peerId), local);
    }

    protected abstract void OnUsed(BodyScript? body, bool local);

    private static BodyScript? BodyFor(ushort peerId) =>
        peerId == MultiplayerSession.LocalPeerId ? PlayerScript.player?.bodyScript : NetworkAvatarManager.RemoteBodyForPeer(peerId);

    internal static void SendHistory(ushort peerId)
    {
        foreach (var station in stations.Values)
            if (station != null && station.useCount > 0)
                MultiplayerSession.Send(station.UsedPacket(station.HasUsed(peerId) ? peerId : (ushort)0,
                    station.useCount, station.CooldownRemaining, false), peerId);
    }

    private WorldInteractionPacket UsedPacket(ushort peerId, int uses, float remaining, bool manual) =>
        new(EpochScoped ? InteractionType.LogicInteractionUsed : InteractionType.StationUsed, id, weaponSlot: peerId,
            previousAmmo: uses, damage: remaining, manual: manual,
            sceneEpoch: EpochScoped ? MultiplayerSession.CurrentSceneEpoch : null);

    protected virtual void OnDestroy()
    {
        if (stations.TryGetValue(id, out var current) && current == this)
            stations.Remove(id);
    }
}
