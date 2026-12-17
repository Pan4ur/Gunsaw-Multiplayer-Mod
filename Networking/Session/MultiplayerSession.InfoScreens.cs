internal static partial class MultiplayerSession
{
    private static readonly Dictionary<int, WorldInfoScreenTextPacket.Change> infoScreenChanges = new();
    private static int? infoScreenEpoch;
    private static int infoScreenCount;

    internal static void PrepareInfoScreenChanges(int epoch, int count)
    {
        lock (statusLock)
        {
            if (infoScreenEpoch != epoch) infoScreenChanges.Clear();
            infoScreenEpoch = epoch;
            infoScreenCount = count;
        }
    }

    private static void EnqueueInfoScreenChanges(WorldInfoScreenTextPacket packet)
    {
        lock (statusLock)
        {
            if (packet.Epoch != infoScreenEpoch || !IsSnapshotEpochCurrent(packet.Epoch)) return;
            foreach (var change in packet.Changes)
                if (change.Index < infoScreenCount && (!infoScreenChanges.TryGetValue(change.Index, out var previous) || previous.Revision < change.Revision))
                    infoScreenChanges[change.Index] = change;
        }
    }

    internal static WorldInfoScreenTextPacket.Change[] TakeInfoScreenChanges(int epoch)
    {
        lock (statusLock)
        {
            if (epoch != infoScreenEpoch || infoScreenChanges.Count == 0) return [];
            var changes = infoScreenChanges.Values.ToArray();
            infoScreenChanges.Clear();
            return changes;
        }
    }
}
