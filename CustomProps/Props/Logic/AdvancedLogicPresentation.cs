using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed partial class AdvancedLogicPresentation
{
    private const int MaxInstances = 32;
    private const int MaxIds = 128;
    private readonly Transform root;
    private readonly HashSet<(AdvancedPresentationKind Kind, int Id)> slots = new();
    private readonly Dictionary<(AdvancedPresentationKind Kind, int Id), Item> items = new();
    private readonly List<(AdvancedPresentationKind Kind, int Id)> expiredItems = new();
    private readonly Dictionary<ushort, View> views = new();
    private readonly List<ushort> expiredViews = new();
    private readonly Dictionary<AdvancedLogicPlayerRef, CameraState> personalCameras = new();
    private readonly List<AdvancedLogicPlayerRef> expiredCameras = new();
    private readonly View localView = new(0, 0);
    private CameraState globalCamera;
    private uint revision;
    private float syncAt;
    private bool readySent;
    private (int Epoch, int Session)? clientView;
    private int scene;
    private int epoch;

    internal AdvancedLogicPresentation(Transform root) => this.root = root;

    internal void ShowMessage(AdvancedLogicPlayerRef player, string text, Color32 color, float seconds)
    {
        if (text.Length > 192) text = text.Substring(0, char.IsHighSurrogate(text[191]) ? 191 : 192);
        var rgba = (uint)color.r | ((uint)color.g << 8) | ((uint)color.b << 16) | ((uint)color.a << 24);
        var packet = new AdvancedPresentationPacket(MultiplayerSession.CurrentSceneEpoch, player.Session,
            AdvancedPresentationKind.Message, revision: ++revision, generation: rgba, a: seconds, text: text);
        Deliver(player, player.Peer == MultiplayerSession.LocalPeerId, packet);
    }

    private sealed class Item
    {
        internal AdvancedLogicValue Recipient;
        internal AdvancedLogicValue Subject;
        internal string? Text;
        internal Vector2 Position;
        internal float Expires;
        internal float Started;
        internal byte Flags;
        internal byte Asset;
        internal uint Version;
        internal uint Generation;
        internal float A;
        internal float B;
        internal bool IsOneShot => (Flags & AdvancedPresentationPacket.Loop) == 0;
    }

    private struct CameraState
    {
        internal byte Flags;
        internal Vector2 Position;
        internal AdvancedLogicValue Target;
        internal float Zoom;
        internal uint Reset;
    }

    private sealed class View
    {
        internal readonly int Session;
        internal readonly uint FirstRevision;
        internal readonly Dictionary<(AdvancedPresentationKind Kind, int Id), uint> Sent = new();
        internal (byte Flags, Vector2 Position, float Zoom, uint Reset) Camera;

        internal View(int session, uint firstRevision)
        {
            Session = session;
            FirstRevision = firstRevision;
        }
    }

    internal void Apply(AdvancedLogicUnityWorld world, AdvancedLogicNode node, AdvancedLogicValue first,
        AdvancedLogicValue second, AdvancedLogicValue third)
    {
        if (node.Kind == AdvancedLogicKind.PlayerModel)
        {
            if (first.Player is not AdvancedLogicPlayerRef player || !world.IsValid(first))
                throw new InvalidOperationException("Player Model requires a current player reference.");
            if (PropHuntSystem.Enabled)
                throw new InvalidOperationException("Player Model requires the scripted map to control appearance.");
            var modelKey = (AdvancedPresentationKind.PlayerModel, (int)player.Peer);
            if (node.Operation == "RESTORE")
            {
                items.Remove(modelKey);
                return;
            }
            if ((!items.ContainsKey(modelKey) && items.Count >= MaxInstances) || (!slots.Contains(modelKey) && slots.Count >= MaxIds))
                throw new InvalidOperationException("Presentation limit reached.");
            var modelName = second.String;
            if (!WorldCratePrefabIds.IsVanilla(modelName) || FindPlayerModel(modelName) == null)
                throw new InvalidOperationException("Unknown built-in crate model.");
            slots.Add(modelKey);
            items[modelKey] = new Item
            {
                Subject = first, Text = modelName, Expires = float.PositiveInfinity,
                Flags = AdvancedPresentationPacket.Active, Version = ++revision, Generation = revision
            };
            return;
        }
        if (node.Kind == AdvancedLogicKind.Camera)
        {
            RequireRecipient(world, first);
            ApplyCamera(world, node.Operation, first, second, third);
            return;
        }

        var kind = node.Kind == AdvancedLogicKind.Sound ? AdvancedPresentationKind.Sound : AdvancedPresentationKind.Effect;
        var key = (kind, node.PresentationId);
        items.TryGetValue(key, out var item);
        if (node.Operation is "PLAY" or "CREATE")
        {
            RequireRecipient(world, first);
            if (node.Operation == "CREATE" && item != null)
                throw new InvalidOperationException("The effect already exists.");
            if ((item == null && items.Count >= MaxInstances) || (!slots.Contains(key) && slots.Count >= MaxIds))
                throw new InvalidOperationException("Sound and effect limit reached.");
            var needsPosition = kind == AdvancedPresentationKind.Effect
                || (node.PresentationFlags & AdvancedPresentationPacket.Spatial) != 0;
            var position = needsPosition ? ReadPosition(second) : default;
            var lifetime = kind == AdvancedPresentationKind.Effect ? ReadNumber(third, 0.15f, 30) : 30;
            var now = Time.unscaledTime;
            slots.Add(key);
            items[key] = new Item
            {
                Recipient = first, Position = position, Flags = node.PresentationFlags, Asset = node.PresentationAsset,
                Started = now,
                Expires = kind == AdvancedPresentationKind.Sound && (node.PresentationFlags & AdvancedPresentationPacket.Loop) != 0
                    ? float.PositiveInfinity : now + lifetime,
                Version = ++revision, Generation = revision, A = 1, B = 1
            };
            return;
        }

        if (item == null) throw new InvalidOperationException("The sound or effect does not exist.");
        if (node.Operation is "STOP" or "DESTROY")
        {
            items.Remove(key);
            return;
        }
        var volume = node.Operation == "SETVOLUME";
        var amount = volume ? ReadNumber(first, 0, 1) : ReadNumber(first, 0.25f, 3);
        if (volume ? item.A == amount : item.B == amount) return;
        if (volume) item.A = amount;
        else item.B = amount;
        item.Version = ++revision;
    }

    private void ApplyCamera(AdvancedLogicUnityWorld world, string operation, AdvancedLogicValue recipient,
        AdvancedLogicValue value, AdvancedLogicValue duration)
    {
        var player = recipient.Player;
        if (operation == "SHAKE")
        {
            var strength = ReadNumber(value, 0, 1.5f);
            var seconds = ReadNumber(duration, 0.05f, 3);
            var number = ++revision;
            var currentEpoch = MultiplayerSession.CurrentSceneEpoch;
            foreach (var pair in views)
                if (MultiplayerSession.CanReceivePeerState(pair.Key, pair.Value.Session)
                    && (!player.HasValue || player.Value.Peer == pair.Key && player.Value.Session == pair.Value.Session))
                    MultiplayerSession.Send(new AdvancedPresentationPacket(currentEpoch, pair.Value.Session,
                        AdvancedPresentationKind.Shake, revision: number, a: strength, b: seconds),
                        pair.Key, targetSession: pair.Value.Session);
            if (!HeadlessLobbyService.IsHeadlessMode
                && (!player.HasValue || player.Value.Peer == MultiplayerSession.LocalPeerId))
                Receive(new AdvancedPresentationPacket(currentEpoch, MultiplayerSession.LocalSessionSequence,
                    AdvancedPresentationKind.Shake, revision: number, a: strength, b: seconds));
            return;
        }

        var next = player is AdvancedLogicPlayerRef target && personalCameras.TryGetValue(target, out var current)
            ? current : globalCamera;
        switch (operation)
        {
            case "RESET":
                next = new CameraState { Reset = ++revision };
                break;
            case "SETPOSITION":
                next.Position = ReadPosition(value);
                next.Target = default;
                next.Flags = (byte)((next.Flags | AdvancedPresentationPacket.Active) & ~AdvancedPresentationPacket.Follow);
                break;
            case "FOLLOWENTITY":
                if (!world.TryPresentationPosition(value, out next.Position))
                    throw new InvalidOperationException("Follow Entity needs a current player, NPC or entity with a body.");
                next.Target = value;
                next.Flags |= AdvancedPresentationPacket.Active | AdvancedPresentationPacket.Follow;
                break;
            case "SETZOOM":
                next.Zoom = ReadNumber(value, 2, 30);
                next.Flags |= AdvancedPresentationPacket.Zoom;
                break;
        }
        if (player is AdvancedLogicPlayerRef reference) personalCameras[reference] = next;
        else
        {
            globalCamera = next;
            personalCameras.Clear();
        }
    }

    internal void ResetCamera()
    {
        globalCamera = new CameraState { Reset = ++revision };
        personalCameras.Clear();
    }

    private static void RequireRecipient(AdvancedLogicUnityWorld world, AdvancedLogicValue value)
    {
        if (value.Type != AdvancedLogicType.Null && (!value.Player.HasValue || !world.IsValid(value)))
            throw new InvalidOperationException("Recipient must be null (all) or a current PlayerRef.");
    }

    private static float ReadNumber(AdvancedLogicValue value, float min, float max)
    {
        var number = value.Number;
        if (!(number >= min && number <= max))
            throw new InvalidOperationException(FormattableString.Invariant($"Value must be between {min} and {max}."));
        return (float)number;
    }

    private static Vector2 ReadPosition(AdvancedLogicValue value)
    {
        var position = value.Vector;
        if (!AdvancedPresentationPacket.ValidPosition(position))
            throw new InvalidOperationException("Position is outside the supported scene bounds.");
        return position;
    }

    internal void Update(AdvancedLogicUnityWorld world)
    {
        scene = SceneManager.GetActiveScene().handle;
        epoch = MultiplayerSession.CurrentSceneEpoch;
        if (!LogicTickService.IsLoadedMapEpoch(epoch, scene)) return;
        var now = Time.unscaledTime;
        var session = MultiplayerSession.LocalSessionSequence;
        if (!LogicTickService.CanSimulate)
        {
            if (clientView != (epoch, session))
            {
                clientView = (epoch, session);
                Dispose();
                readySent = false;
                syncAt = 0;
            }
            if (!readySent && now >= syncAt)
            {
                readySent = MultiplayerSession.Send(new AdvancedPresentationPacket(epoch, session, AdvancedPresentationKind.Ready),
                    MultiplayerSession.HostPeerId);
                syncAt = now + 1;
            }
            for (var index = 0; index < 64 && MultiplayerSession.TryTakeAdvancedPresentation(out _, out var packet); index++)
                if (packet.Epoch == epoch && packet.Session == session) Receive(packet);
        }
        else
        {
            for (var index = 0; index < 32 && MultiplayerSession.TryTakeAdvancedPresentation(out var peer, out var packet); index++)
                if (packet.Kind == AdvancedPresentationKind.Ready && packet.Epoch == epoch
                    && MultiplayerSession.CanReceivePeerState(peer, packet.Session)
                    && (!views.TryGetValue(peer, out var previous) || previous.Session != packet.Session))
                    views[peer] = new View(packet.Session, revision);
            if (now >= syncAt)
            {
                syncAt = now + 0.1f;
                Synchronize(world, now);
            }
        }
        PruneClient(now);
        UpdatePlayerModels(now);
    }

    private void Synchronize(AdvancedLogicUnityWorld world, float now)
    {
        foreach (var pair in items)
            if (pair.Value.Expires <= now || pair.Value.Recipient.Player.HasValue && !world.IsValid(pair.Value.Recipient)
                || pair.Value.Subject.Player.HasValue && !world.IsValid(pair.Value.Subject))
                expiredItems.Add(pair.Key);
        foreach (var key in expiredItems) items.Remove(key);
        expiredItems.Clear();
        foreach (var pair in personalCameras)
            if (!world.IsValid(new AdvancedLogicValue(pair.Key))) expiredCameras.Add(pair.Key);
        foreach (var key in expiredCameras) personalCameras.Remove(key);
        expiredCameras.Clear();

        if (!HeadlessLobbyService.IsHeadlessMode && world.CapturePlayer(MultiplayerSession.LocalPeerId).Player is AdvancedLogicPlayerRef local)
            SynchronizeView(world, local, localView, now, true);
        foreach (var pair in views)
        {
            var player = world.CapturePlayer(pair.Key).Player;
            if (!player.HasValue || player.Value.Session != pair.Value.Session) expiredViews.Add(pair.Key);
            else SynchronizeView(world, player.Value, pair.Value, now, false);
        }
        foreach (var peer in expiredViews) views.Remove(peer);
        expiredViews.Clear();
    }

    private void SynchronizeView(AdvancedLogicUnityWorld world, AdvancedLogicPlayerRef player, View view, float now, bool local)
    {
        var selected = personalCameras.TryGetValue(player, out var personal) ? personal : globalCamera;
        if ((selected.Flags & AdvancedPresentationPacket.Follow) != 0 && !world.TryPresentationPosition(selected.Target, out selected.Position))
            selected.Flags = (byte)(selected.Flags & ~(AdvancedPresentationPacket.Active | AdvancedPresentationPacket.Follow));
        var signature = (selected.Flags, selected.Position, selected.Zoom, selected.Reset);
        if (view.Camera.Flags != signature.Flags || view.Camera.Zoom != signature.Zoom || view.Camera.Reset != signature.Reset
            || (view.Camera.Position - signature.Position).sqrMagnitude >= 0.0004f)
        {
            var packet = new AdvancedPresentationPacket(epoch, player.Session, AdvancedPresentationKind.Camera,
                revision: ++revision, generation: selected.Reset, flags: selected.Flags, position: selected.Position, a: selected.Zoom);
            if (Deliver(player, local, packet))
                view.Camera = signature;
        }
        foreach (var key in slots)
        {
            var seen = view.Sent.TryGetValue(key, out var version);
            var visible = items.TryGetValue(key, out var item)
                && (!item.Recipient.Player.HasValue || item.Recipient.Player.Value.Equals(player))
                && (key.Kind != AdvancedPresentationKind.Sound || !item.IsOneShot || local
                    || seen || item.Generation > view.FirstRevision || now - item.Started < 0.5f);
            if (visible ? seen && version == item!.Version : !seen) continue;
            var snapshot = visible
                ? new AdvancedPresentationPacket(epoch, player.Session, key.Kind, key.Id, ++revision, item!.Generation,
                    item.Flags, item.Asset, item.Position, key.Kind == AdvancedPresentationKind.Effect ? item.Expires - now : item.A,
                    key.Kind == AdvancedPresentationKind.Effect ? 0 : item.B, item.Text)
                : new AdvancedPresentationPacket(epoch, player.Session, key.Kind, key.Id, ++revision);
            if (!Deliver(player, local, snapshot)) continue;
            if (visible) view.Sent[key] = item!.Version;
            else view.Sent.Remove(key);
        }
    }

    private bool Deliver(AdvancedLogicPlayerRef player, bool local, AdvancedPresentationPacket packet)
    {
        if (!local) return MultiplayerSession.Send(packet, player.Peer, targetSession: player.Session);
        Receive(packet);
        return true;
    }
}
