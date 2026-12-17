internal static class ChatService
{
    private static int sequence;

    internal static bool TryCreate(string message, bool system, out ChatPacket packet)
    {
        packet = default;
        if (string.IsNullOrWhiteSpace(message)) return false;
        var text = message.Trim();
        var limit = system ? 4096 : 256;
        if (text.Length > limit) text = text.Substring(0, limit);
        packet = new ChatPacket(Interlocked.Increment(ref sequence), system, text);
        return true;
    }
}