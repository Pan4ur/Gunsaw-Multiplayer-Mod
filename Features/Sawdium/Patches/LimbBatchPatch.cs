using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace GunsawMultiplayer.Sawdium;

[HarmonyPatch(typeof(BodyScript), "Start")]
internal static class LimbBatchPatch
{
    private sealed class Body
    {
        internal readonly BodyScript Owner;
        internal readonly Material Original;
        internal readonly Part[] Parts;
        internal bool Active;

        internal Body(BodyScript body)
        {
            Owner = body;
            Original = body.limbMat;
            var sprites = body.GetComponentsInChildren<SpriteRenderer>(true).AsEnumerable();
            if (body.tails != null)
                sprites = sprites.Concat(body.tails.Where(t => t).SelectMany(t => t.GetComponentsInChildren<SpriteRenderer>(true)));
            Parts = sprites.Where(r => r.sharedMaterial == Original).Distinct()
                .Select(r => new Part(r, Original)).ToArray();
        }

        internal void Restore()
        {
            if (!Active) return;
            foreach (var part in Parts) part.Select(false);
            Active = false;
        }
    }

    private sealed class Part
    {
        internal readonly SpriteRenderer Renderer;
        internal readonly Material Original;
        internal float Left, Right, Top, Bottom;
        internal Part? Previous;
        internal Part First;
        internal bool Blocked;
        private bool shared;

        internal Part(SpriteRenderer renderer, Material original)
        {
            Renderer = renderer;
            Original = original;
            First = this;
        }

        internal void Select(bool useCommon)
        {
            if (shared == useCommon) return;
            if (Renderer && Renderer.sharedMaterial == (shared ? common : Original))
            {
                Renderer.sharedMaterial = useCommon ? common : Original;
                shared = useCommon;
            }
            else shared = false;
        }
    }

    private static readonly List<Body> bodies = new();
    private static readonly Dictionary<int, Part> orders = new();
    private static readonly List<Body> visible = new();
    private static Material? common;
    private static Shader? shader;
    private static readonly int Snow = Shader.PropertyToID("SnowIntensity");
    private static readonly int Burn = Shader.PropertyToID("BurnIntensity");

    public static void Install(ManualLogSource log)
    {
        try
        {
            SawdiumHarmony.Instance.PatchAll(typeof(LimbBatchPatch));
        }
        catch (Exception error)
        {
            Uninstall();
            log.LogWarning($"[Limb batch] unavailable: {error.Message}");
        }
    }

    [HarmonyPostfix]
    private static void Register(BodyScript __instance)
    {
        if (!__instance.limbMat || __instance.limbMat.shader.name != "Shader Graphs/SnowLimb") return;
        shader = __instance.limbMat.shader;
        var body = new Body(__instance);
        if (body.Parts.Length != 0) bodies.Add(body);
    }

    public static void Clear()
    {
        Restore();
        bodies.Clear();
        orders.Clear();
        visible.Clear();
        if (common) UnityEngine.Object.Destroy(common);
        common = null;
        shader = null;
    }

    public static void Uninstall()
    {
        SawdiumHarmony.Unpatch(typeof(LimbBatchPatch));
        Clear();
    }

    internal static Material? AtlasSource(SpriteRenderer renderer, Material? material)
    {
        if (common is null || !ReferenceEquals(material, common)) return material;
        foreach (var body in visible)
            foreach (var part in body.Parts)
                if (ReferenceEquals(part.Renderer, renderer))
                {
                    part.Select(false);
                    return part.Original;
                }
        return material;
    }

    public static void Begin(ScriptableRenderContext context, Camera camera)
    {
        orders.Clear();
        if (bodies.Count < 2) { Restore(); return; }
        var view = camera.worldToCameraMatrix;
        if (!camera.orthographic || view.m02 != 0 || view.m12 != 0 || camera != Camera.main || !ResourceManager.main)
        {
            Restore();
            return;
        }
        var stock = ResourceManager.main.snowMat;
        if (!stock || stock.shader != shader) { Restore(); return; }
        visible.Clear();
        for (int i = bodies.Count - 1; i >= 0; i--)
        {
            var body = bodies[i];
            var anchor = body.Parts[0].Renderer;
            if (!body.Owner || !ReferenceEquals(body.Owner.limbMat, body.Original) || !body.Original || !anchor)
            {
                body.Restore();
                bodies.RemoveAt(i);
                continue;
            }
            if (anchor.isVisible) visible.Add(body);
            else body.Restore();
        }
        if (visible.Count < 2)
        {
            if (visible.Count == 1) visible[0].Restore();
            return;
        }
        if (!common) common = new Material(stock) { hideFlags = HideFlags.HideAndDontSave };
        int crc = common!.ComputeCRC();
        float snow = common.GetFloat(Snow), burn = common.GetFloat(Burn);
        int eligible = 0;
        foreach (var body in visible)
        {
            var source = body.Original;
            bool matches = source.GetFloat(Snow) == snow && source.GetFloat(Burn) == burn &&
                source.shader == shader && source.ComputeCRC() == crc;
            if (matches) eligible++;
            body.Active = true;
            foreach (var part in body.Parts)
            {
                var sprite = part.Renderer;
                if (!sprite) continue;
                var bounds = sprite.bounds;
                int order = sprite.sortingOrder;
                var min = bounds.min;
                var max = bounds.max;
                part.Left = min.x;
                part.Right = max.x + .05f;
                part.Bottom = min.y;
                part.Top = max.y + .05f;
                part.Blocked = !matches;
                orders.TryGetValue(order, out part.Previous);
                part.First = part.Previous != null && ReferenceEquals(part.Previous.Original, source) ? part.Previous.First : part;
                for (var other = part.Previous; other != null; other = other.Previous)
                {
                    if (part.Left > other.Right || part.Right < other.Left ||
                        part.Bottom > other.Top || part.Top < other.Bottom || part.First == other.First) continue;
                    part.First.Blocked = other.First.Blocked = true;
                }
                orders[order] = part;
            }
        }
        foreach (var last in orders.Values)
        {
            for (Part? part = last; part != null;)
            {
                part.Select(eligible >= 2 && !part.First.Blocked);
                var previous = part.Previous;
                part.Previous = null;
                part.First = part;
                part = previous;
            }
        }
    }

    public static void Restore()
    {
        foreach (var body in bodies) body.Restore();
    }
}
