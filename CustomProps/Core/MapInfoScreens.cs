using TMPro;
using UnityEngine;
using TextChange = WorldInfoScreenTextPacket.Change;

internal static class MapInfoScreens
{
    internal const string Path = "Building/InfoScreen";
    internal readonly struct Screen(Transform root, TextMeshPro label, string uid)
    {
        internal readonly Transform Root = root;
        internal readonly TextMeshPro Label = label;
        internal readonly string Uid = uid;
    }

    internal static readonly List<Screen> Screens = new();
    private static readonly Dictionary<Transform, int> indices = new();
    private static readonly Dictionary<int, TextChange> latest = new();
    private static readonly Dictionary<int, ulong> applied = new();
    private static readonly Dictionary<ushort, (int Session, Dictionary<int, TextChange> Pending)> peers = new();
    private static readonly List<ushort> disconnected = new();
    private static ulong revision;

    internal static void Reset()
    {
        Screens.Clear();
        indices.Clear();
        latest.Clear();
        applied.Clear();
        peers.Clear();
        disconnected.Clear();
        revision = 0;
    }

    internal static void Register(GameObject spawned, LevelPart part)
    {
        indices.Add(spawned.transform, Screens.Count);
        Screens.Add(new Screen(spawned.transform, spawned.GetComponentInChildren<TextMeshPro>(true), MapPartUid.Read(part) ?? ""));
    }

    internal static bool TryGet(Component target, out Screen screen)
    {
        if (target is Transform root && indices.TryGetValue(root, out var index))
        {
            screen = Screens[index];
            return true;
        }
        screen = default;
        return false;
    }

    internal static void SetText(Component target, string text)
    {
        if (!TryGet(target, out var screen) || screen.Label == null)
            throw new InvalidOperationException("InfoScreenText requires an Info Screen prop.");
        if (screen.Label.text == text) return;
        if (MultiplayerSession.IsHost)
        {
            var index = indices[screen.Root];
            var change = new TextChange(index, ++revision, text);
            latest[index] = change;
            foreach (var peer in peers.Values) peer.Pending[index] = change;
        }
        screen.Label.text = text;
    }

    internal static void BeginSync(ushort peerId)
    {
        if (Screens.Count == 0 || !MultiplayerSession.TryGetPeerSession(peerId, out _, out var session)) return;
        peers[peerId] = (session, new Dictionary<int, TextChange>(latest));
    }

    internal static void SendChanges(int epoch)
    {
        disconnected.Clear();
        foreach (var entry in peers)
        {
            var peerId = entry.Key;
            var peer = entry.Value;
            if (!MultiplayerSession.CanReceivePeerState(peerId, peer.Session))
            {
                disconnected.Add(peerId);
                continue;
            }
            if (peer.Pending.Count == 0 || MultiplayerSession.HasPendingReliablePacket(peerId, PacketType.WorldInfoScreenText)) continue;
            var batch = peer.Pending.Values.OrderBy(change => change.Revision).Take(WorldInfoScreenTextPacket.BatchSize).ToArray();
            if (MultiplayerSession.Send(new WorldInfoScreenTextPacket(epoch, batch), peerId, targetSession: peer.Session))
                foreach (var change in batch) peer.Pending.Remove(change.Index);
        }
        foreach (var peer in disconnected) peers.Remove(peer);
    }

    internal static void Apply(TextChange[] updates)
    {
        foreach (var change in updates)
        {
            if ((uint)change.Index >= Screens.Count || !Screens[change.Index].Label
                || applied.TryGetValue(change.Index, out var previous) && previous >= change.Revision) continue;
            applied[change.Index] = change.Revision;
            var label = Screens[change.Index].Label;
            if (label.text != change.Text) label.text = change.Text;
        }
    }
}