using UnityEngine;
using UnityEngine.Experimental.Rendering.Universal;
using UnityEngine.Rendering;
using System.Runtime.CompilerServices;
using Mesh = UnityEngine.Mesh;

internal sealed class RestrictedHeadlampMesh
{
    private static readonly List<Occluder> occluders = [];
    private static readonly Dictionary<Collider2D, Occluder> geometryCache = new();
    private static readonly Dictionary<Light2D, RestrictedHeadlampMesh> registeredLights = new();
    private static readonly Dictionary<int, bool> excludedHierarchy = new();
    private static readonly List<int> hierarchyPath = [];
    private static Occluder?[] frameRecords = [];
    private static long geometryRevision;
    private static readonly Vector2[] capsuleArc = Enumerable.Range(0, 17).Select(index =>
    {
        var angle = index * Mathf.PI / 16f;
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    }).ToArray();
    private const float SurfaceFadeDepth = 0.32f;
    private static Material? surfaceFadeMaterial;
    private static bool surfaceFadeLoaded;
    private readonly List<(Vector2 Start, Vector2 End, Occluder Owner, Segment Source)> localSegments = new();
    private readonly HeadlampVisibilityEnvelope envelope = new();
    private readonly HeadlampVisibilityEnvelope exits = new();
    private readonly List<Vector3> vertices = new();
    private readonly List<int> triangles = new();
    private readonly List<int> fadeTriangles = new();
    private readonly List<Color> colors = new();
    private readonly List<Vector2> uvs = new();
    private Mesh? mesh;
    private Mesh? renderMesh;
    private Transform? ignoredRoot;
    private Vector2 origin;
    private Quaternion rotation;
    private Quaternion inverseRotation;
    private float radius;
    private int preparedFrame = -1;
    private float halfWidth;
    private float bottom;
    private List<Occluder> nearby = new();
    private List<Occluder> previousNearby = new();
    private bool prepared;
    private float previousAngle;
    private long previousGeometryRevision;
    private bool reportedError;

    private readonly struct Segment(Vector2 start, Vector2 end, bool solid)
    {
        internal readonly Vector2 Start = start;
        internal readonly Vector2 End = end;
        internal readonly bool Solid = solid;
    }

    private sealed class Occluder
    {
        internal Collider2D Collider = null!;
        internal Transform Transform = null!;
        internal bool TransparentScenery;
        internal SpriteRenderer? TiledRenderer;
        internal Sprite? TiledSprite;
        internal Vector2 TiledPivot;
        internal uint ShapeHash;
        internal Vector2 CircleCenter;
        internal float CircleRadius;
        internal long Revision;
        internal Matrix4x4 Matrix;
        internal Bounds BoxBounds;
        internal Bounds TiledBounds;
        internal readonly List<Segment> Segments = new();
        internal Vector2 Min = new(float.PositiveInfinity, float.PositiveInfinity);
        internal Vector2 Max = new(float.NegativeInfinity, float.NegativeInfinity);

        internal void Add(Vector2 start, Vector2 end, bool solid)
        {
            if (start == end || float.IsNaN(start.x) || float.IsNaN(start.y) || float.IsNaN(end.x) || float.IsNaN(end.y) ||
                float.IsInfinity(start.x) || float.IsInfinity(start.y) || float.IsInfinity(end.x) || float.IsInfinity(end.y))
                return;
            Segments.Add(new Segment(start, end, solid));
            Min.x = Mathf.Min(Min.x, Mathf.Min(start.x, end.x));
            Min.y = Mathf.Min(Min.y, Mathf.Min(start.y, end.y));
            Max.x = Mathf.Max(Max.x, Mathf.Max(start.x, end.x));
            Max.y = Mathf.Max(Max.y, Mathf.Max(start.y, end.y));
        }

        internal bool Contains(Vector2 point)
        {
            if (point.x < Min.x || point.x > Max.x || point.y < Min.y || point.y > Max.y)
                return false;
            EnsureSegments();
            var inside = false;
            foreach (var segment in Segments)
            {
                var a = segment.Start;
                var b = segment.End;
                var edge = b - a;
                var offset = point - a;
                if (Mathf.Abs(Cross(edge, offset)) <= 0.000001f * edge.magnitude &&
                    Vector2.Dot(offset, edge) >= 0f && Vector2.Dot(point - b, edge) <= 0f)
                    return true;
                if (!segment.Solid)
                    continue;
                if ((a.y > point.y) != (b.y > point.y) && point.x < a.x + (b.x - a.x) * (point.y - a.y) / (b.y - a.y))
                    inside = !inside;
            }
            return inside;
        }

        internal bool Intersects(Vector2 min, Vector2 max) =>
            Min.x <= max.x && Max.x >= min.x && Min.y <= max.y && Max.y >= min.y;

        internal void EnsureSegments()
        {
            if (Segments.Count != 0)
                return;
            if (Collider is CircleCollider2D && CircleRadius > 0f)
                AddCapsule(this, CircleCenter, Vector2.up, 0f, CircleRadius);
            else if (Collider is BoxCollider2D)
            {
                AddRectangle(this, Matrix, BoxBounds.min, BoxBounds.max);
            }
        }
    }

    internal static void BeginFrame()
    {
        occluders.Clear();
        excludedHierarchy.Clear();
        foreach (var lamp in BlackoutRule.GetLevelLampRoots())
            excludedHierarchy[lamp.GetInstanceID()] = true;
        var colliders = UnityEngine.Object.FindObjectsOfType<Collider2D>();
        if (frameRecords.Length < colliders.Length)
            Array.Resize(ref frameRecords, colliders.Length);
        for (var index = 0; index < colliders.Length; index++)
        {
            var collider = colliders[index];
            var geometry = frameRecords[index];
            if (geometry != null && !ReferenceEquals(geometry.Collider, collider))
                geometry = null;
            if (geometry is { TransparentScenery: true })
                continue;
            if (!BlocksLight(collider))
            {
                frameRecords[index] = geometry;
                continue;
            }
            if (geometry == null)
                geometryCache.TryGetValue(collider, out geometry);
            if (geometry == null)
            {
                geometry = new Occluder
                {
                    Collider = collider, Transform = collider.transform, CircleRadius = -1f,
                    TransparentScenery = BlackoutRule.IsTransparentScenery(collider)
                };
                geometryCache.Add(collider, geometry);
            }
            frameRecords[index] = geometry;
            var transform = geometry.Transform;
            if (geometry.TransparentScenery || IsExcludedHierarchy(transform))
                continue;
            if (collider is CircleCollider2D circle)
            {
                UpdateCircle(circle, geometry);
                continue;
            }
            var matrix = transform.localToWorldMatrix;
            var hash = collider.GetShapeHash();
            SpriteRenderer? tiled = null;
            if (collider is BoxCollider2D { autoTiling: true })
            {
                tiled = geometry.TiledRenderer;
                if (tiled == null)
                    tiled = collider.GetComponent<SpriteRenderer>();
            }
            geometry.TiledRenderer = tiled;
            var tiledBounds = GetTiledBounds(tiled, geometry);
            if (geometry.Revision == 0 || hash == 0 || geometry.ShapeHash != hash ||
                !SameTransform(geometry.Matrix, matrix) || !geometry.TiledBounds.Equals(tiledBounds))
            {
                geometry.ShapeHash = hash;
                geometry.Matrix = matrix;
                geometry.TiledBounds = tiledBounds;
                geometry.Revision = ++geometryRevision;
                geometry.Segments.Clear();
                geometry.Min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
                geometry.Max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
                if (collider is BoxCollider2D box)
                {
                    if (tiledBounds.size.x > 0f && tiledBounds.size.y > 0f)
                        geometry.BoxBounds = tiledBounds;
                    else
                    {
                        var boxScale = transform.lossyScale;
                        var boxRadius = box.edgeRadius * Mathf.Max(Mathf.Abs(boxScale.x), Mathf.Abs(boxScale.y));
                        var half = box.size * 0.5f + new Vector2(boxRadius / Mathf.Max(Mathf.Abs(boxScale.x), 0.00001f),
                            boxRadius / Mathf.Max(Mathf.Abs(boxScale.y), 0.00001f));
                        geometry.BoxBounds = new Bounds(box.offset, half * 2f);
                    }
                    ExtendBounds(geometry, geometry.BoxBounds);
                }
                else
                    AddCollider(geometry, collider);
            }
            if (geometry.Segments.Count != 0 || collider is BoxCollider2D)
                occluders.Add(geometry);
        }
        Array.Clear(frameRecords, colliders.Length, frameRecords.Length - colliders.Length);

        foreach (var collider in geometryCache.Keys.Where(collider => collider == null).ToArray())
            geometryCache.Remove(collider);
    }

    private static void UpdateCircle(CircleCollider2D circle, Occluder geometry)
    {
        var transform = geometry.Transform;
        var scale = transform.lossyScale;
        var radius = circle.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
        var center = (Vector2)transform.TransformPoint(circle.offset);
        if (geometry.CircleRadius != radius || !geometry.CircleCenter.Equals(center))
        {
            geometry.CircleRadius = radius;
            geometry.CircleCenter = center;
            geometry.Revision = ++geometryRevision;
            geometry.Segments.Clear();
            var extent = Vector2.one * (radius / Mathf.Cos(Mathf.PI / 32f));
            geometry.Min = center - extent;
            geometry.Max = center + extent;
        }
        if (radius > 0f)
            occluders.Add(geometry);
    }

    private static bool IsExcludedHierarchy(Transform transform)
    {
        hierarchyPath.Clear();
        var excluded = false;
        for (var current = transform; current != null; current = current.parent)
        {
            var id = current.GetInstanceID();
            if (excludedHierarchy.TryGetValue(id, out excluded))
                break;
            hierarchyPath.Add(id);
            if (current.TryGetComponent<BodyScript>(out _) || current.TryGetComponent<DroppedWeapon>(out _))
            {
                excluded = true;
                break;
            }
        }
        foreach (var current in hierarchyPath)
            excludedHierarchy.Add(current, excluded);
        return excluded;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool SameTransform(in Matrix4x4 a, in Matrix4x4 b) =>
        a.m00 == b.m00 && a.m10 == b.m10 && a.m20 == b.m20 &&
        a.m01 == b.m01 && a.m11 == b.m11 && a.m21 == b.m21 &&
        a.m02 == b.m02 && a.m12 == b.m12 && a.m22 == b.m22 &&
        a.m03 == b.m03 && a.m13 == b.m13 && a.m23 == b.m23;

    internal static void ClearGeometry()
    {
        geometryCache.Clear();
        occluders.Clear();
        excludedHierarchy.Clear();
        hierarchyPath.Clear();
        Array.Clear(frameRecords, 0, frameRecords.Length);
    }

    internal void Register(Light2D light, bool restricted, Transform? ignoredRoot = null)
    {
        if (light == null)
            return;
        if (!restricted || light.lightType != Light2D.LightType.Point)
        {
            Restore(light);
            return;
        }
        this.ignoredRoot = ignoredRoot;
        registeredLights[light] = this;
    }

    private void Prepare(Light2D light)
    {
        var position = light.transform.position;
        var range = light.pointLightOuterRadius;
        var currentRotation = light.transform.rotation;
        var angle = light.pointLightOuterAngle;
        if (range <= 0f)
        {
            renderMesh = null;
            prepared = false;
            return;
        }
        if (preparedFrame == Time.frameCount && prepared && origin.Equals((Vector2)position) &&
            radius == range && rotation.Equals(currentRotation) && previousAngle == angle)
            return;
        preparedFrame = Time.frameCount;
        var halfAngle = angle * 0.5f * Mathf.Deg2Rad;
        halfWidth = halfAngle < Mathf.PI * 0.5f ? Mathf.Max(0.001f, Mathf.Sin(halfAngle)) : 1f;
        bottom = Mathf.Min(0f, Mathf.Cos(halfAngle));
        var coneBounds = new Bounds(position, Vector3.zero);
        coneBounds.Encapsulate(position + currentRotation * new Vector3(-halfWidth * range, bottom * range));
        coneBounds.Encapsulate(position + currentRotation * new Vector3(halfWidth * range, bottom * range));
        coneBounds.Encapsulate(position + currentRotation * new Vector3(-halfWidth * range, range));
        coneBounds.Encapsulate(position + currentRotation * new Vector3(halfWidth * range, range));
        var coneMin = (Vector2)coneBounds.min;
        var coneMax = (Vector2)coneBounds.max;
        var nearbyRevision = 0L;
        nearby.Clear();
        foreach (var geometry in occluders)
            if (geometry.Intersects(coneMin, coneMax) && (ignoredRoot == null || !geometry.Collider.transform.IsChildOf(ignoredRoot)))
            {
                nearby.Add(geometry);
                nearbyRevision = Math.Max(nearbyRevision, geometry.Revision);
            }

        if (prepared && origin.Equals((Vector2)position) && radius == range && rotation.Equals(currentRotation) &&
            previousAngle == angle && previousGeometryRevision == nearbyRevision && nearby.SequenceEqual(previousNearby))
            return;

        prepared = true;
        origin = position;
        radius = range;
        rotation = currentRotation;
        inverseRotation = Quaternion.Inverse(currentRotation);
        previousAngle = angle;
        previousGeometryRevision = nearbyRevision;
        (nearby, previousNearby) = (previousNearby, nearby);
        if (previousNearby.Count == 0)
        {
            renderMesh = null;
            return;
        }
        PrepareMesh();
        try
        {
            BuildMesh(light);
            reportedError = false;
        }
        catch (Exception exception)
        {
            mesh!.Clear();
            prepared = false;
            if (!reportedError)
                GunsawMultiplayerPlugin.LogInfo($"Restricted light geometry failed: {exception}");
            reportedError = true;
        }
    }

    private void BuildMesh(Light2D light)
    {
        localSegments.Clear();
        foreach (var geometry in previousNearby)
        {
            geometry.EnsureSegments();
            if (geometry.Contains(origin))
                return;
            foreach (var segment in geometry.Segments)
                AddLocalSegment(geometry, segment);
        }

        if (localSegments.Count == 0)
        {
            renderMesh = null;
            return;
        }

        vertices.Clear();
        triangles.Clear();
        fadeTriangles.Clear();
        colors.Clear();
        uvs.Clear();
        AddVertex(Vector2.zero);
        var halfAngle = Math.Min(180d, previousAngle * 0.5d);
        var innerRadiusScale = 1f / Mathf.Max(0.001f, 1f - light.pointLightInnerRadius / radius);
        var angularScale = 1f / Mathf.Max(0.001f, previousAngle - light.pointLightInnerAngle);
        var hasShadows = false;
        for (var sector = -2; sector <= 2; sector++)
        {
            var centerAngle = sector * 90d;
            var start = Math.Max(-halfAngle, centerAngle - 45d);
            var end = Math.Min(halfAngle, centerAngle + 45d);
            if (end <= start)
                continue;

            var min = Math.Tan((start - centerAngle) * Math.PI / 180d);
            var max = Math.Tan((end - centerAngle) * Math.PI / 180d);
            envelope.Reset(min, max);
            for (var index = 0; index < localSegments.Count; index++)
            {
                var segment = localSegments[index];
                var a = ToSector(segment.Start, sector);
                var b = ToSector(segment.End, sector);
                hasShadows |= envelope.AddSegment(a.x, a.y, b.x, b.y, segment.Source.Solid ? index : -1);
            }

            foreach (var span in envelope.Calculate())
            {
                var startPoint = FromSector(span.Start, span.At(span.Start), sector);
                var endPoint = FromSector(span.End, span.At(span.End), sector);
                if (Cross(startPoint, endPoint) >= 0f)
                    continue;
                var first = vertices.Count;
                AddVertex(startPoint);
                AddVertex(endPoint);
                triangles.Add(0);
                triangles.Add(first);
                triangles.Add(first + 1);
                if (span.Segment >= 0)
                    AddSurfaceBand(span, sector, innerRadiusScale, angularScale);
            }
        }

        if (!hasShadows)
        {
            renderMesh = null;
            return;
        }

        mesh!.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(triangles, 0, false);
        mesh.SetTriangles(fadeTriangles, 1, false);
        mesh.RecalculateBounds();
    }

    private void AddSurfaceBand(HeadlampVisibilityEnvelope.Span entry, int sector, float innerRadiusScale, float angularScale)
    {
        var front = localSegments[entry.Segment];
        exits.Reset(entry.Start, entry.End);
        foreach (var edge in front.Owner.Segments)
        {
            if (edge.Solid != front.Source.Solid ||
                edge.Start.Equals(front.Source.Start) && edge.End.Equals(front.Source.End))
                continue;
            var a = ToSector(ToLocal(edge.Start), sector);
            var b = ToSector(ToLocal(edge.End), sector);
            exits.AddSegment(a.x, a.y, b.x, b.y);
        }

        foreach (var exit in exits.Calculate())
        {
            var slices = Math.Max(1, (int)Math.Ceiling((exit.End - exit.Start) / 0.1d));
            for (var slice = 0; slice < slices; slice++)
            {
                var low = exit.Start + (exit.End - exit.Start) * slice / slices;
                var high = exit.Start + (exit.End - exit.Start) * (slice + 1) / slices;
                var start = FromSector(low, entry.At(low), sector);
                var end = FromSector(high, entry.At(high), sector);
                var farStart = FadeEnd(start, FromSector(low, exit.At(low), sector));
                var farEnd = FadeEnd(end, FromSector(high, exit.At(high), sector));
                if (farStart.Equals(start) && farEnd.Equals(end))
                    continue;
                var index = vertices.Count;
                AddVertex(start, SurfaceAttenuation(start, innerRadiusScale, angularScale));
                AddVertex(end, SurfaceAttenuation(end, innerRadiusScale, angularScale));
                AddVertex(farStart, 0f);
                AddVertex(farEnd, 0f);
                fadeTriangles.Add(index);
                fadeTriangles.Add(index + 2);
                fadeTriangles.Add(index + 1);
                fadeTriangles.Add(index + 1);
                fadeTriangles.Add(index + 2);
                fadeTriangles.Add(index + 3);
            }
        }
    }

    private float SurfaceAttenuation(Vector2 point, float innerRadiusScale, float angularScale)
    {
        var distance = point.magnitude;
        var radial = Mathf.Clamp01((1f - distance) * innerRadiusScale);
        var outer = previousAngle;
        if (outer >= 360f || distance == 0f)
            return radial;
        var angle = Mathf.Atan2(Mathf.Abs(point.x), point.y) * Mathf.Rad2Deg * 2f;
        return radial * Mathf.Clamp01((outer - angle) * angularScale);
    }

    private Vector2 FadeEnd(Vector2 start, Vector2 exit)
    {
        var delta = exit - start;
        return Vector2.Dot(start, delta) > 0f ? start + Vector2.ClampMagnitude(delta, SurfaceFadeDepth / radius) : start;
    }

    private void AddVertex(Vector2 point, float fade = 1f)
    {
        vertices.Add(new Vector3(point.x, point.y, 0f));
        colors.Add(new Color(0f, 0f, 0f, fade));
        uvs.Add(Vector2.zero);
    }

    private static Vector2 ToSector(Vector2 point, int sector)
    {
        switch (sector)
        {
            case -1: return new Vector2(point.y, -point.x);
            case 1: return new Vector2(-point.y, point.x);
            case 0: return point;
            default: return -point;
        }
    }

    private static Vector2 FromSector(double angle, double inverseDistance, int sector)
    {
        var distance = 1d / Math.Max(1d, inverseDistance);
        return ToSector(new Vector2((float)(angle * distance), (float)distance), -sector);
    }

    private void PrepareMesh()
    {
        if (mesh == null)
        {
            mesh = new Mesh { name = "MP Restricted Headlamp", indexFormat = IndexFormat.UInt32 };
            mesh.MarkDynamic();
        }
        renderMesh = mesh;
        mesh.Clear();
    }

    internal void Restore(Light2D light)
    {
        prepared = false;
        preparedFrame = -1;
        nearby.Clear();
        previousNearby.Clear();
        if (!ReferenceEquals(light, null))
            registeredLights.Remove(light);
        renderMesh = null;
        if (mesh == null)
            return;
        UnityEngine.Object.Destroy(mesh);
        mesh = null;
    }

    internal static Mesh GetRenderMesh(Light2D light, Mesh fallback)
    {
        if (!registeredLights.TryGetValue(light, out var restricted))
            return fallback;
        restricted.Prepare(light);
        return restricted.renderMesh ?? fallback;
    }

    internal static void DrawSurfaceFade(CommandBuffer commands, Light2D light, Mesh restricted, Material lightMaterial)
    {
        if (restricted.subMeshCount < 2 || restricted.GetIndexCount(1) == 0 ||
            !lightMaterial.IsKeywordEnabled("USE_ADDITIVE_BLENDING") || light.lightCookieSprite != null ||
            light.normalMapQuality != Light2D.NormalMapQuality.Disabled)
            return;

        if (!surfaceFadeLoaded)
        {
            surfaceFadeLoaded = true;
            var shader = Shader.Find("Hidden/Light2D-Shape");
            if (shader != null && shader.isSupported)
            {
                surfaceFadeMaterial = new Material(shader);
                surfaceFadeMaterial.EnableKeyword("USE_ADDITIVE_BLENDING");
                surfaceFadeMaterial.SetFloat("_SrcBlend", (float)BlendMode.One);
                surfaceFadeMaterial.SetFloat("_DstBlend", (float)BlendMode.One);
            }
        }

        if (surfaceFadeMaterial != null)
        {
            var matrix = Matrix4x4.TRS(light.transform.position, light.transform.rotation, Vector3.one * light.pointLightOuterRadius);
            commands.DrawMesh(restricted, matrix, surfaceFadeMaterial, 1, 0);
        }
    }

    private static bool BlocksLight(Collider2D collider) => collider != null && collider.enabled &&
        !collider.isTrigger && !collider.usedByComposite &&
        (!collider.usedByEffector || !(collider.GetComponent<PlatformEffector2D>() is { isActiveAndEnabled: true, useOneWay: true }));

    internal static bool HasLineOfSight(Vector2 from, Vector2 to)
    {
        var min = Vector2.Min(from, to);
        var max = Vector2.Max(from, to);
        var ray = to - from;
        foreach (var geometry in occluders)
        {
            if (!geometry.Intersects(min, max))
                continue;
            geometry.EnsureSegments();
            if (geometry.Contains(from))
                return false;
            foreach (var segment in geometry.Segments)
            {
                var edge = segment.End - segment.Start;
                var offset = segment.Start - from;
                var denominator = Cross(ray, edge);
                if (denominator == 0f)
                    continue;
                var distance = Cross(offset, edge) / denominator;
                var alongEdge = Cross(offset, ray) / denominator;
                if (distance >= 0f && distance <= 1f && alongEdge >= 0f && alongEdge <= 1f)
                    return false;
            }
        }
        return true;
    }

    private static void AddCollider(Occluder geometry, Collider2D collider)
    {
        switch (collider)
        {
            case PolygonCollider2D shape:
                for (var path = 0; path < shape.pathCount; path++)
                    AddPath(geometry, shape, shape.GetPath(path), true, true);
                break;
            case EdgeCollider2D edge:
                AddPath(geometry, edge, edge.points, false, false, edge.edgeRadius);
                break;
            case CompositeCollider2D composite:
                for (var path = 0; path < composite.pathCount; path++)
                {
                    var points = new Vector2[composite.GetPathPointCount(path)];
                    composite.GetPath(path, points);
                    AddPath(geometry, composite, points, true, composite.geometryType == CompositeCollider2D.GeometryType.Polygons, composite.edgeRadius);
                }
                break;
            case CapsuleCollider2D capsule:
                var capsuleScale = capsule.transform.lossyScale;
                var size = Vector2.Scale(capsule.size, new Vector2(Mathf.Abs(capsuleScale.x), Mathf.Abs(capsuleScale.y)));
                var vertical = capsule.direction == CapsuleDirection2D.Vertical;
                var length = vertical ? size.y : size.x;
                var width = vertical ? size.x : size.y;
                var capsuleRadius = width * 0.5f;
                AddCapsule(geometry, capsule.transform.TransformPoint(capsule.offset),
                    vertical ? capsule.transform.up : capsule.transform.right, Mathf.Max(0f, length * 0.5f - capsuleRadius), capsuleRadius);
                break;
            default:
                var min = (Vector2)collider.bounds.min;
                var max = (Vector2)collider.bounds.max;
                geometry.Add(min, new Vector2(max.x, min.y), true);
                geometry.Add(new Vector2(max.x, min.y), max, true);
                geometry.Add(max, new Vector2(min.x, max.y), true);
                geometry.Add(new Vector2(min.x, max.y), min, true);
                break;
        }
    }

    private static Bounds GetTiledBounds(SpriteRenderer? renderer, Occluder geometry)
    {
        if (renderer == null || renderer.drawMode == SpriteDrawMode.Simple)
            return default;
        var sprite = renderer.sprite;
        if (sprite == null)
            return default;
        var size = renderer.size;
        if (!ReferenceEquals(sprite, geometry.TiledSprite))
        {
            var pivot = sprite.pivot;
            var rect = sprite.rect;
            geometry.TiledSprite = sprite;
            geometry.TiledPivot = new Vector2(pivot.x / rect.width, pivot.y / rect.height);
        }
        var center = Vector2.Scale(size, new Vector2(0.5f, 0.5f) - geometry.TiledPivot);
        if (renderer.flipX)
            center.x = -center.x;
        if (renderer.flipY)
            center.y = -center.y;
        return new Bounds(center, size);
    }

    private static void ExtendBounds(Occluder geometry, Bounds local)
    {
        var matrix = geometry.Matrix;
        var min = local.min;
        var max = local.max;
        var bottomLeft = (Vector2)matrix.MultiplyPoint3x4(min);
        var bottomRight = (Vector2)matrix.MultiplyPoint3x4(new Vector2(max.x, min.y));
        var topRight = (Vector2)matrix.MultiplyPoint3x4(max);
        var topLeft = (Vector2)matrix.MultiplyPoint3x4(new Vector2(min.x, max.y));
        geometry.Min = Vector2.Min(geometry.Min, Vector2.Min(Vector2.Min(bottomLeft, bottomRight), Vector2.Min(topRight, topLeft)));
        geometry.Max = Vector2.Max(geometry.Max, Vector2.Max(Vector2.Max(bottomLeft, bottomRight), Vector2.Max(topRight, topLeft)));
    }

    private static void AddRectangle(Occluder geometry, Matrix4x4 matrix, Vector2 min, Vector2 max)
    {
        var bottomLeft = (Vector2)matrix.MultiplyPoint3x4(min);
        var bottomRight = (Vector2)matrix.MultiplyPoint3x4(new Vector2(max.x, min.y));
        var topRight = (Vector2)matrix.MultiplyPoint3x4(max);
        var topLeft = (Vector2)matrix.MultiplyPoint3x4(new Vector2(min.x, max.y));
        geometry.Add(bottomLeft, bottomRight, true);
        geometry.Add(bottomRight, topRight, true);
        geometry.Add(topRight, topLeft, true);
        geometry.Add(topLeft, bottomLeft, true);
    }

    private static void AddPath(Occluder geometry, Collider2D collider, Vector2[] points, bool closed, bool solid, float edgeRadius = 0f)
    {
        if (points.Length < 2)
            return;
        var transform = collider.transform;
        var scale = transform.lossyScale;
        var worldRadius = edgeRadius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
        var previous = (Vector2)transform.TransformPoint(points[0] + collider.offset);
        for (var index = 1; index < points.Length; index++)
        {
            var next = (Vector2)transform.TransformPoint(points[index] + collider.offset);
            AddPathSegment(geometry, previous, next, solid, worldRadius);
            previous = next;
        }
        if (closed)
            AddPathSegment(geometry, previous, transform.TransformPoint(points[0] + collider.offset), solid, worldRadius);
    }

    private static void AddPathSegment(Occluder geometry, Vector2 start, Vector2 end, bool solid, float radius)
    {
        geometry.Add(start, end, solid);
        if (radius > 0f && start != end)
        {
            var delta = end - start;
            AddCapsule(geometry, (start + end) * 0.5f, delta.normalized, delta.magnitude * 0.5f, radius);
        }
    }

    private static void AddCapsule(Occluder geometry, Vector2 center, Vector2 axis, float halfLength, float radius)
    {
        var sideways = new Vector2(-axis.y, axis.x);
        var outerRadius = radius / Mathf.Cos(Mathf.PI / 32f);
        var axisOffset = axis * halfLength;
        var top = center + axisOffset;
        var bottom = center - axisOffset;
        var first = top + sideways * outerRadius;
        var previous = first;
        for (var index = 1; index <= 16; index++)
        {
            var arc = capsuleArc[index];
            var next = top + (sideways * arc.x + axis * arc.y) * outerRadius;
            geometry.Add(previous, next, true);
            previous = next;
        }
        for (var index = 0; index <= 16; index++)
        {
            var arc = capsuleArc[index];
            var next = bottom - (sideways * arc.x + axis * arc.y) * outerRadius;
            geometry.Add(previous, next, true);
            previous = next;
        }
        geometry.Add(previous, first, true);
    }

    private Vector2 ToLocal(Vector2 point) => (Vector2)(inverseRotation * (Vector3)(point - origin)) / radius;

    private void AddLocalSegment(Occluder geometry, Segment segment)
    {
        if (Mathf.Max(segment.Start.x, segment.End.x) < origin.x - radius ||
            Mathf.Min(segment.Start.x, segment.End.x) > origin.x + radius ||
            Mathf.Max(segment.Start.y, segment.End.y) < origin.y - radius ||
            Mathf.Min(segment.Start.y, segment.End.y) > origin.y + radius)
            return;
        var a = ToLocal(segment.Start);
        var b = ToLocal(segment.End);
        if (Mathf.Max(a.x, b.x) < -halfWidth || Mathf.Min(a.x, b.x) > halfWidth ||
            Mathf.Max(a.y, b.y) < bottom || Mathf.Min(a.y, b.y) > 1f)
            return;
        var edge = b - a;
        var length = edge.sqrMagnitude;
        if (length == 0f)
            return;
        var closest = a + edge * Mathf.Clamp01(-Vector2.Dot(a, edge) / length);
        if (closest.sqrMagnitude <= 1f)
            localSegments.Add((a, b, geometry, segment));
    }

    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
}