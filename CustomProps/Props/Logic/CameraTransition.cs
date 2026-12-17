internal enum CameraCurve : byte { Linear, EaseIn, EaseOut, EaseInOut }

internal readonly struct CameraTransition(uint revision, float duration, CameraCurve curve)
{
    internal readonly uint Revision = revision;
    internal readonly float Duration = duration;
    internal readonly CameraCurve Curve = curve;

    internal static bool ValidDuration(float duration) => duration is >= 0.05f and <= 30f;

    internal bool IsValid => Revision != 0 && ValidDuration(Duration) && Curve <= CameraCurve.EaseInOut;

    internal float Progress(float elapsed) => Progress(elapsed, Duration, Curve);

    internal static float Progress(float elapsed, float duration, CameraCurve curve)
    {
        var t = Math.Max(0f, Math.Min(1f, elapsed / duration));
        return curve switch
        {
            CameraCurve.EaseIn => t * t,
            CameraCurve.EaseOut => t * (2f - t),
            CameraCurve.EaseInOut => t * t * (3f - 2f * t),
            _ => t
        };
    }

    internal void Write(ref PacketWriter writer)
    {
        writer.WriteUInt32(Revision);
        writer.WriteSingle(Duration);
        writer.WriteByte((byte)Curve);
    }

    internal static CameraTransition Read(ref PacketReader reader) =>
        new(reader.ReadUInt32(), reader.ReadSingle(), (CameraCurve)reader.ReadByte());
}
