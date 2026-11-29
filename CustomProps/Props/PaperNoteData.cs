using System.IO.Compression;
using UnityEngine;

[Serializable]
internal sealed class PaperNoteData
{
    internal const string Path = "Building/Background/BACKPaperNote";
    private const string Prefix = "MP/Note:";
    public string text = "";
    public string thumbnail = "";

    internal static PaperNoteData Read(string? value)
    {
        if (value != null && value.StartsWith(Prefix, StringComparison.Ordinal))
        {
            try
            {
                var data = JsonUtility.FromJson<PaperNoteData>(value.Substring(Prefix.Length));
                if (data != null)
                    return data;
            }
            catch (ArgumentException) { }
        }
        return new PaperNoteData { text = value ?? "" };
    }

    internal string Write() => Prefix + JsonUtility.ToJson(this);
}

internal static class PaperNoteThumbnail
{
    internal const int Width = 54;
    internal const int Height = 114;

    internal static byte[]? Decode(string? code)
    {
        try
        {
            var bytes = Convert.FromBase64String(code ?? "");
            if (bytes.Length < 7 || (bytes[0] & 15) != 8 || bytes[0] >> 4 > 7 || ((bytes[0] << 8) + bytes[1]) % 31 != 0 || (bytes[1] & 32) != 0)
                return null;

            using var input = new MemoryStream(bytes, 2, bytes.Length - 6);
            using var inflater = new DeflateStream(input, CompressionMode.Decompress);
            var raw = new byte[Width * Height];
            var count = 0;
            
            while (count < raw.Length)
            {
                var read = inflater.Read(raw, count, raw.Length - count);
                if (read == 0) break;
                count += read;
            }
            
            if ((count != raw.Length / 2 && count != raw.Length) || inflater.ReadByte() != -1)
                return null;

            uint a = 1, b = 0;
            for (var i = 0; i < count; i++)
            {
                a = (a + raw[i]) % 65521;
                b = (b + a) % 65521;
            }
            
            var end = bytes.Length - 4;
            var checksum = ((uint)bytes[end] << 24) | ((uint)bytes[end + 1] << 16) | ((uint)bytes[end + 2] << 8) | bytes[end + 3];
            if (((b << 16) | a) != checksum)
                return null;

            if (count == raw.Length)
                return Array.TrueForAll(raw, value => value < 16) ? raw : null;

            for (var i = count - 1; i >= 0; i--)
            {
                var pair = raw[i];
                raw[2 * i] = (byte)(pair >> 4);
                raw[2 * i + 1] = (byte)(pair & 15);
            }
            return raw;
        }
        catch (FormatException) { return null; }
        catch (InvalidDataException) { return null; }
        catch (IOException) { return null; }
    }
}