using DiscordIPC.Internal;

internal sealed class RigBone
{
    public float x;
    public float y;
    public float angle;
}

internal sealed class Emote
{
    internal string SourceFile { get; set; } = "";
    public int version = 1;
    public string name;
    public float duration = 2;
    public bool loop;
    public bool hideWeapon;
    public bool preserveTail;
    public bool lockHeadAngle = true;
    public string basePose = "pistol";
    public Track[] tracks;
    public Dictionary<string, Track[]> armVariants;

    public static Emote Parse(string text)
    {
        if (text.Length > 2 * 1024 * 1024) 
            throw new InvalidDataException("File exceeds 2 MB");
        
        var root = Object(MiniJson.Deserialize(text, maxDepth: 31, strict: true));
        
        if (Number(root, "version") != 1) 
            throw new InvalidDataException("Unsupported emote version");
        
        var value = new Emote
        {
            version = 1,
            name = Field<string>(root, "name"),
            duration = Number(root, "duration"),
            loop = Field<bool>(root, "loop"),
            hideWeapon = root.ContainsKey("hideWeapon") && Field<bool>(root, "hideWeapon"),
            preserveTail = root.ContainsKey("preserveTail") && Field<bool>(root, "preserveTail"),
            lockHeadAngle = !root.ContainsKey("lockHeadAngle") || Field<bool>(root, "lockHeadAngle"),
            basePose = root.ContainsKey("basePose") ? Field<string>(root, "basePose") : "pistol",
            tracks = ParseTracks(Field<List<object>>(root, "tracks"))
        };
        
        if (root.ContainsKey("armVariants"))
        {
            var variants = Field<Dictionary<string, object>>(root, "armVariants");
            value.armVariants = variants.ToDictionary(pair => pair.Key, pair => ParseTracks(Field<List<object>>(variants, pair.Key)), StringComparer.Ordinal);
        }
        value.Validate();
        return value;
    }

    private static Track[] ParseTracks(List<object> entries) =>
    [
        .. entries.Select(item =>
        {
            var track = Object(item);
            return new Track
            {
                bone = Field<string>(track, "bone"),
                keys =
                [
                    .. Field<List<object>>(track, "keys").Select(entry =>
                    {
                        var key = Object(entry);
                        return new Key
                        {
                            time = Number(key, "time"), x = Number(key, "x"), y = Number(key, "y"),
                            angle = Number(key, "angle")
                        };
                    })
                ]
            };
        })
    ];

    private static bool IsArmBone(string bone) => bone is "arms" or "weapon" or "limb.2" or "limb.3" or "limb.4" or "limb.5" or "limb.6" or "limb.7";

    private static bool IsStance(string stance) => stance is "unarmed" or "pistol" or "rifle";

    internal (string basePose, Track[] tracks) ForArmStance(string stance)
    {
        if (hideWeapon) 
            stance = "unarmed";
        
        if (armVariants != null && armVariants.TryGetValue(stance, out var variant))
            return (stance, [.. tracks.Where(track => !IsArmBone(track.bone)), .. variant]);
        
        return (basePose, tracks);
    }

    private static Dictionary<string, object> Object(object value) => value as Dictionary<string, object> ?? throw new InvalidDataException("Expected JSON object");

    private static T Field<T>(Dictionary<string, object> value, string name)
    {
        if (!value.TryGetValue(name, out var field) || !(field is T result)) throw new InvalidDataException("Missing or invalid field: " + name);
        return result;
    }

    private static float Number(Dictionary<string, object> value, string name)
    {
        if (!value.TryGetValue(name, out var field) || !(field is long or double)) 
            throw new InvalidDataException("Missing or invalid number: " + name);
        
        return Convert.ToSingle(field, System.Globalization.CultureInfo.InvariantCulture);
    }

    public void Validate()
    {
        if (version != 1 || string.IsNullOrWhiteSpace(name) || name.Length > 80 || !Finite(duration) || duration < 0.1f || duration > 120 || !IsStance(basePose))
            throw new InvalidDataException("Invalid emote header");
       
        ValidateTracks(tracks, false);
       
        if (armVariants == null) 
            return;
        
        foreach (var variant in armVariants)
        {
            if (!IsStance(variant.Key)) 
                throw new InvalidDataException("Invalid arm stance");
            
            ValidateTracks(variant.Value, true);
        }
    }

    private void ValidateTracks(Track[] animationTracks, bool armsOnly)
    {
        if (animationTracks == null || animationTracks.Length > 256)
            throw new InvalidDataException("Invalid animation tracks");
        
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var track in animationTracks)
        {
            if (track == null || string.IsNullOrEmpty(track.bone) || track.bone.Length > 100 || (armsOnly && !IsArmBone(track.bone)) || !ids.Add(track.bone) || track.keys == null || track.keys.Length == 0 || track.keys.Length > 4096)
                throw new InvalidDataException("Invalid or duplicate track");
            
            float previous = -1;
            foreach (var key in track.keys)
            {
                if (key == null || !Finite(key.time) || key.time < 0 || key.time > duration || key.time <= previous || !Finite(key.x) || !Finite(key.y) || !Finite(key.angle) || Math.Abs(key.x) > 3 || Math.Abs(key.y) > 3 || Math.Abs(key.angle) > 3600)
                    throw new InvalidDataException("Invalid key in " + track.bone);
                previous = key.time;
            }
        }
    }

    public static bool Finite(float n) => !float.IsNaN(n) && !float.IsInfinity(n);
}

internal sealed class Track
{
    public string bone;
    public Key[] keys;

    public Key Sample(float time)
    {
        if (time <= keys[0].time) return keys[0];
        for (var i = 1; i < keys.Length; i++)
        {
            if (time > keys[i].time) continue;
            var a = keys[i - 1];
            var b = keys[i];
            var t = (time - a.time) / (b.time - a.time);
            return new Key { time = time, x = a.x + (b.x - a.x) * t, y = a.y + (b.y - a.y) * t, angle = a.angle + (b.angle - a.angle) * t };
        }
        return keys[keys.Length - 1];
    }
}

internal sealed class Key
{
    public float time;
    public float x;
    public float y;
    public float angle;
}