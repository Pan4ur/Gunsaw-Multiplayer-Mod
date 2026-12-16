using UnityEngine;

internal sealed class FrozenCrateIndex
{
    internal sealed class Crate(Rigidbody2D body, BoxCollider2D collider)
    {
        internal readonly Rigidbody2D Body = body;
        internal readonly int Id = body.GetInstanceID();
        internal BoxCollider2D Collider = collider;
        internal Vector2 Position;
        internal float Radius;
        internal float RadiusSquared;
        internal bool Frozen;
    }

    private static readonly IComparer<Crate> compareX = Comparer<Crate>.Create((a, b) => Compare(a.Position.x, b.Position.x, a.Id, b.Id));
    private static readonly IComparer<Crate> compareY = Comparer<Crate>.Create((a, b) => Compare(a.Position.y, b.Position.y, a.Id, b.Id));
    private readonly List<Crate> byX = new();
    private readonly List<Crate> byY = new();
    private readonly SortedSet<(float Radius, int Id)> radii = new();

    internal int Count => byX.Count;

    internal void Update(Crate crate, Vector2 position, float radius, bool frozen)
    {
        if (crate.Position.Equals(position) && crate.Radius == radius && crate.Frozen == frozen) return;
        if (crate.Frozen)
        {
            byX.RemoveAt(byX.BinarySearch(crate, compareX));
            byY.RemoveAt(byY.BinarySearch(crate, compareY));
            radii.Remove((crate.Radius, crate.Id));
        }

        crate.Position = position;
        crate.Radius = radius;
        crate.RadiusSquared = radius * radius;
        crate.Frozen = frozen;
        if (frozen)
        {
            byX.Insert(~byX.BinarySearch(crate, compareX), crate);
            byY.Insert(~byY.BinarySearch(crate, compareY), crate);
            radii.Add((radius, crate.Id));
        }
    }

    internal void Clear()
    {
        byX.Clear();
        byY.Clear();
        radii.Clear();
    }

    internal (List<Crate> Crates, int Start, int End) Candidates(Vector2 origin, Vector2 direction, float distance)
    {
        var radius = radii.Max.Radius;
        var dx = direction.x == 0f ? 0f : direction.x * distance;
        var dy = direction.y == 0f ? 0f : direction.y * distance;
        var x = Range(byX, true, origin.x, dx, radius);
        var y = Range(byY, false, origin.y, dy, radius);
        return x.End - x.Start <= y.End - y.Start ? (byX, x.Start, x.End) : (byY, y.Start, y.End);
    }

    private static (int Start, int End) Range(List<Crate> crates, bool xAxis, float start, float delta, float radius)
    {
        var lower = start + Mathf.Min(0f, delta) - radius;
        var upper = start + Mathf.Max(0f, delta) + radius;
        return (Bound(crates, xAxis, lower, false), Bound(crates, xAxis, upper, true));
    }

    private static int Bound(List<Crate> crates, bool xAxis, float value, bool upper)
    {
        var low = 0;
        var high = crates.Count;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            var position = crates[middle].Position;
            var coordinate = xAxis ? position.x : position.y;
            
            if (coordinate < value || (upper && coordinate == value))
                low = middle + 1;
            else 
                high = middle;
        }
        return low;
    }

    private static int Compare(float first, float second, int firstId, int secondId)
    {
        var compare = first.CompareTo(second);
        return compare == 0 ? firstId.CompareTo(secondId) : compare;
    }
}