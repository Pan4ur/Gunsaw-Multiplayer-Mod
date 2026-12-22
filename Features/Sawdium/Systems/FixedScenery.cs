using UnityEngine;
using UnityEngine.Rendering;

namespace GunsawMultiplayer.Sawdium;

internal sealed class FixedScenery
{
    private sealed class Cell
    {
        internal Bounds Bounds;
        internal readonly List<SpriteRenderer> Members = new();
        private readonly List<SpriteRenderer> hidden = new();
        private bool shown = true;

        internal void Show(bool visible)
        {
            if (shown == visible) return;
            shown = visible;
            if (visible)
            {
                foreach (var sprite in hidden)
                    if (sprite) sprite.enabled = true;
                hidden.Clear();
                return;
            }
            foreach (var sprite in Members)
            {
                if (!sprite || !sprite.enabled) continue;
                sprite.enabled = false;
                hidden.Add(sprite);
            }
        }
    }

    private readonly Dictionary<Vector2Int, Cell> cells = new();
    private readonly Plane[] planes = new Plane[6];
    private readonly List<Component> components = new();
    private bool ready;
    private Matrix4x4? previous;
    public int Count { get; private set; }

    public void Add(SpriteRenderer sprite)
    {
        if (!sprite.enabled || sprite.forceRenderingOff || !sprite.sprite || !sprite.gameObject.activeInHierarchy) return;
        var transform = sprite.transform;
        var root = transform.parent;
        if (root && (transform.name != "Snow" || root.parent)) return;
        if (!root) root = transform;
        if (root.name is not ("BACKPipe(Clone)" or "BACKPipeStraight(Clone)" or
            "Ladder(Clone)" or "LadderAlt(Clone)" or "Ice(Clone)")) return;
        if (!Passive(root) || root != transform && !Passive(transform)) return;
        var bounds = sprite.bounds;
        var center = bounds.center;
        var key = new Vector2Int(Mathf.FloorToInt(center.x / 16), Mathf.FloorToInt(center.y / 16));
        if (!cells.TryGetValue(key, out var cell)) cells.Add(key, cell = new Cell { Bounds = bounds });
        else cell.Bounds.Encapsulate(bounds);
        cell.Members.Add(sprite);
        Count++;
    }

    private bool Passive(Transform transform)
    {
        transform.GetComponents(components);
        foreach (var component in components)
            if (component is not (Transform or SpriteRenderer or SurfaceType or LevelPartGame or Collider2D))
                return false;
        return true;
    }

    public void Finish()
    {
        components.Clear();
        foreach (var cell in cells.Values) cell.Bounds.Expand(4f);
        ready = cells.Count > 0;
    }

    public void BeforeCamera(ScriptableRenderContext context, Camera camera)
    {
        if (!ready) return;
        if (!camera.orthographic || camera != Camera.main || Camera.allCamerasCount > 1)
        {
            Restore();
            return;
        }
        var matrix = camera.cullingMatrix;
        if (previous.HasValue && matrix.Equals(previous.Value)) return;
        GeometryUtility.CalculateFrustumPlanes(matrix, planes);
        foreach (var cell in cells.Values)
            cell.Show(GeometryUtility.TestPlanesAABB(planes, cell.Bounds));
        previous = matrix;
    }

    public void Restore()
    {
        if (!previous.HasValue) return;
        previous = null;
        foreach (var cell in cells.Values) cell.Show(true);
    }

    public void Clear()
    {
        Restore();
        ready = false;
        components.Clear();
        cells.Clear();
        Count = 0;
    }
}
