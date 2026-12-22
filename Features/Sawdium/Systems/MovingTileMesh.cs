using UnityEngine;

namespace GunsawMultiplayer.Sawdium;

internal sealed class MovingTileMesh
{
    public readonly MeshRenderer Target;
    public readonly MeshFilter Filter;
    public readonly Mesh Full, Partial;
    private readonly int[] indices;
    private readonly int tileCount;
    private readonly Bounds[] groups;
    private readonly int firstLeaf;
    private readonly Plane[] padded = new Plane[6];
    private readonly List<int> retained = new();
    private bool built, reduced;

    public MovingTileMesh(MeshRenderer target, MeshFilter filter, Mesh full, Mesh partial)
    {
        (Target, Filter, Full, Partial) = (target, filter, full, partial);
        indices = partial.GetIndices(0);
        var vertices = partial.vertices;
        tileCount = indices.Length / 6;
        firstLeaf = Mathf.NextPowerOfTwo(tileCount);
        groups = new Bounds[firstLeaf * 2];
        for (int i = 0; i < tileCount; ++i)
        {
            int offset = i * 6;
            var bounds = new Bounds(vertices[indices[offset]], Vector3.zero);
            for (int j = 1; j < 6; ++j) bounds.Encapsulate(vertices[indices[offset + j]]);
            groups[firstLeaf + i] = bounds;
        }
        for (int i = firstLeaf + tileCount; i < groups.Length; ++i)
            groups[i] = groups[firstLeaf + tileCount - 1];
        for (int i = firstLeaf - 1; i > 0; --i)
        {
            var bounds = groups[i * 2];
            bounds.Encapsulate(groups[i * 2 + 1]);
            groups[i] = bounds;
        }
        Partial.MarkDynamic();
    }

    public void Apply(Plane[] planes)
    {
        bool changed = !built;
        for (int i = 0; i < planes.Length && !changed; ++i)
            changed = !planes[i].normal.Equals(padded[i].normal) || planes[i].distance > padded[i].distance;
        if (changed)
        {
            for (int i = 0; i < planes.Length; ++i)
            {
                padded[i] = planes[i];
                padded[i].distance += 1.5f;
            }
            retained.Clear();
            Collect(1, 0, firstLeaf);
            reduced = retained.Count > 0 && retained.Count < indices.Length;
            if (reduced) Partial.SetTriangles(retained, 0, false);
            built = true;
        }
        if (reduced)
        {
            if (Filter.sharedMesh == Full) Filter.sharedMesh = Partial;
        }
        else
            Restore();
    }

    private void Collect(int node, int start, int end)
    {
        if (start >= tileCount) return;
        var bounds = groups[node];
        var center = bounds.center;
        var extents = bounds.extents;
        bool inside = true;
        foreach (var plane in padded)
        {
            var n = plane.normal;
            float distance = Vector3.Dot(n, center) + plane.distance;
            float radius = Mathf.Abs(n.x) * extents.x + Mathf.Abs(n.y) * extents.y + Mathf.Abs(n.z) * extents.z;
            if (distance < -radius) return;
            inside &= distance >= radius;
        }
        if (inside || end - start == 1)
        {
            int stop = Math.Min(end, tileCount) * 6;
            for (int i = start * 6; i < stop; ++i) retained.Add(indices[i]);
            return;
        }
        int middle = (start + end) / 2;
        Collect(node * 2, start, middle);
        Collect(node * 2 + 1, middle, end);
    }

    public void Restore()
    {
        if (Filter && Filter.sharedMesh == Partial) Filter.sharedMesh = Full;
    }

}
