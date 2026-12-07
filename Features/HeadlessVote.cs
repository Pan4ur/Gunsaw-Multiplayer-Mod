internal sealed class HeadlessVote
{
    internal const int DurationSeconds = 30;

    internal readonly int Id;
    internal readonly PeerState Proposer;
    internal readonly string Target;
    internal readonly string Action;
    internal readonly double EndsAt;
    private readonly Dictionary<PeerState, bool> ballots = new();

    internal HeadlessVote(int id, PeerState proposer, string target, string action, double now)
    {
        Id = id;
        Proposer = proposer;
        Target = target;
        Action = action;
        EndsAt = now + DurationSeconds;
        ballots.Add(proposer, true);
    }

    internal bool TryCast(int id, PeerState voter, bool yes, double now)
    {
        if (id != Id || now >= EndsAt || ballots.ContainsKey(voter)) return false;
        ballots.Add(voter, yes);
        return true;
    }

    internal (ushort Yes, ushort No, ushort Needed) Count(PeerState[] connected)
    {
        ushort yes = 0, no = 0;
        foreach (var voter in connected)
        {
            if (!ballots.TryGetValue(voter, out var choice))
                continue;
            
            if (choice)
                yes++;
            else
                no++;
        }
        return (yes, no, (ushort)(connected.Length / 2 + 1));
    }
}