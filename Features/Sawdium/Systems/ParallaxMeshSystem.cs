using BepInEx.Logging;
using System.Collections;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Sprites;

namespace GunsawMultiplayer.Sawdium;

internal sealed class ParallaxMeshSystem : IDisposable
{
    private const double MinimumEstimatedQuads = 32.0;
    private static readonly int MainTextureId = Shader.PropertyToID("_MainTex");
    private static readonly int RendererColorId = Shader.PropertyToID("_RendererColor");
    private static readonly int FlipId = Shader.PropertyToID("_Flip");

    private readonly ManualLogSource log;
    private readonly bool preserveSecondaryTextures;
    internal readonly FixedScenery Scenery = new();
    private readonly List<Entry> entries = new List<Entry>();
    private readonly MaterialPropertyBlock propertyBlock = new();
    private readonly Dictionary<(Material, Texture, MaterialOverrides), MaterialBinding> materialBindings = new();
    private float nextSyncTime;
    private float nextFullSyncTime;

    public ParallaxMeshSystem(ManualLogSource log, bool preserveSecondaryTextures)
    {
        this.log = log;
        this.preserveSecondaryTextures = preserveSecondaryTextures;
    }

    public IEnumerator Rebuild(Scene scene)
    {
        Dispose();
        Stopwatch stopwatch = Stopwatch.StartNew();
        Stopwatch frameWork = Stopwatch.StartNew();
        int quads = 0;
        int waterQuads = 0;
        int sharedMaterialMeshes = 0;
        int materialBoundMeshes = 0;
        int propertyBlockMeshes = 0;
        int secondarySprites = 0;
        Dictionary<string, int> shaderCounts = new();

        SpriteRenderer[] renderers = Resources.FindObjectsOfTypeAll<SpriteRenderer>();
        yield return null;
        frameWork.Restart();
        List<SpriteRenderer> eligible = new();
        bool collectScenery = GameManager.main && !LevelEditor.main;
        foreach (SpriteRenderer renderer in renderers)
        {
            if (frameWork.Elapsed.TotalMilliseconds >= 3)
            {
                yield return null;
                frameWork.Restart();
            }
            if (IsEligible(renderer, scene))
                eligible.Add(renderer);
            else if (collectScenery && renderer != null && renderer.gameObject.scene == scene)
                Scenery.Add(renderer);
        }
        Scenery.Finish();
        SpriteRenderer[] candidates = eligible.Where(renderer => renderer != null)
            .OrderByDescending(EstimatedTileQuads).ToArray();

        foreach (SpriteRenderer source in candidates)
        {
            if (frameWork.Elapsed.TotalMilliseconds >= 3)
            {
                yield return null;
                frameWork.Restart();
            }
            if (!IsEligible(source, scene))
                continue;
            if (preserveSecondaryTextures && DynamicAtlasSystem.GetSecondaryTexture(source.sprite) != null)
            {
                secondarySprites++;
                continue;
            }
            try
            {
                propertyBlock.Clear();
                source.GetPropertyBlock(propertyBlock);
                bool bindMaterial = CanBindMaterial(source, propertyBlock);
                bool usesVertexColor = bindMaterial || !source.sharedMaterial.HasProperty(RendererColorId);
                Mesh mesh = BuildMesh(source, out int meshQuads, usesVertexColor);
                GameObject cacheObject = new GameObject(source.name + " [Sawdium Tiled Cache]")
                {
                    layer = source.gameObject.layer,
                    hideFlags = HideFlags.HideAndDontSave
                };
                cacheObject.transform.SetParent(source.transform, false);

                MeshFilter filter = cacheObject.AddComponent<MeshFilter>();
                filter.sharedMesh = mesh;
                MeshRenderer target = cacheObject.AddComponent<MeshRenderer>();
                CopyRendererSettings(source, target);
                target.sharedMaterial = source.sharedMaterial;

                if (!propertyBlock.isEmpty)
                    propertyBlockMeshes++;
                string shaderName = source.sharedMaterial.shader.name;
                shaderCounts.TryGetValue(shaderName, out int shaderCount);
                shaderCounts[shaderName] = shaderCount + 1;
                if (CanUseSharedMaterial(source, propertyBlock))
                {
                    sharedMaterialMeshes++;
                }
                else if (bindMaterial)
                {
                    target.sharedMaterial = GetBoundMaterial(source.sharedMaterial, source.sprite.texture, propertyBlock);
                    materialBoundMeshes++;
                }
                else
                {
                    propertyBlock.SetTexture(MainTextureId, source.sprite.texture);
                    propertyBlock.SetColor(RendererColorId, usesVertexColor ? Color.white : source.color);
                    propertyBlock.SetVector(FlipId, Vector4.one);
                    target.SetPropertyBlock(propertyBlock);
                }

                entries.Add(new Entry(
                    source,
                    cacheObject,
                    mesh,
                    target,
                    source.enabled,
                    HasParallaxOwner(source.transform),
                    usesVertexColor));
                source.enabled = false;
                quads += meshQuads;
                if (source.GetComponentInParent<WaterScript>() != null)
                    waterQuads += meshQuads;
            }
            catch (Exception exception)
            {
                log.LogWarning($"[Tiled mesh cache] skipped '{HierarchyPath(source.transform)}': {exception.Message}");
            }
        }

        stopwatch.Stop();
        log.LogInfo(
            $"[Tiled mesh cache] scene='{scene.name}': renderers={entries.Count}/{candidates.Length}, " +
            $"fixed scenery={Scenery.Count}, persistent quads={quads:N0}, water quads={waterQuads:N0}, shared-material meshes={sharedMaterialMeshes}, " +
            $"original secondary-textured sprites={secondarySprites}, " +
            $"material-bound meshes={materialBoundMeshes}, material bindings={materialBindings.Count}, " +
            $"source property blocks={propertyBlockMeshes}, shaders=[{string.Join(", ", shaderCounts.Select(pair => pair.Key + ":" + pair.Value))}], " +
            $"indices={quads * 6:N0}, build={stopwatch.Elapsed.TotalMilliseconds:F1} ms.");
    }

    public void Tick()
    {
        if (Time.unscaledTime < nextSyncTime)
            return;
        nextSyncTime = Time.unscaledTime + 0.05f;
        bool includeStaticEntries = Time.unscaledTime >= nextFullSyncTime;
        if (includeStaticEntries)
            nextFullSyncTime = Time.unscaledTime + 0.25f;

        for (int index = entries.Count - 1; index >= 0; index--)
        {
            Entry entry = entries[index];
            if (!entry.RequiresFrequentSync && !includeStaticEntries)
                continue;

            if (entry.Source == null || entry.CacheObject == null || entry.Target == null)
            {
                if (entry.Source != null)
                    entry.Source.enabled = entry.WasEnabled;
                if (entry.Mesh != null)
                    UnityEngine.Object.Destroy(entry.Mesh);
                entries.RemoveAt(index);
                continue;
            }

            if (!entry.GeometryStillMatches())
            {
                entry.Source.enabled = entry.WasEnabled;
                UnityEngine.Object.Destroy(entry.CacheObject);
                UnityEngine.Object.Destroy(entry.Mesh);
                entries.RemoveAt(index);
                log.LogInfo($"[Tiled mesh cache] restored changed renderer '{HierarchyPath(entry.Source.transform)}'.");
                continue;
            }

            Material material = entry.Source.sharedMaterial;
            if (entry.LastMaterial != material)
            {
                entry.Target.sharedMaterial = material;
                entry.LastMaterial = material;
            }

            Color color = entry.Source.color;
            Texture texture = entry.InitialSprite.texture;
            if (entry.LastColor != color || entry.LastTexture != texture)
            {
                propertyBlock.Clear();
                entry.Source.GetPropertyBlock(propertyBlock);
                propertyBlock.SetTexture(MainTextureId, texture);
                propertyBlock.SetColor(RendererColorId, color);
                propertyBlock.SetVector(FlipId, Vector4.one);
                entry.Target.SetPropertyBlock(propertyBlock);
                entry.LastColor = color;
                entry.LastTexture = texture;
            }

            SyncRendererSettings(entry);
        }
    }

    public void Dispose()
    {
        Scenery.Clear();
        foreach (Entry entry in entries)
        {
            if (entry.Source != null)
                entry.Source.enabled = entry.WasEnabled;
            if (entry.CacheObject != null)
                UnityEngine.Object.Destroy(entry.CacheObject);
            if (entry.Mesh != null)
                UnityEngine.Object.Destroy(entry.Mesh);
        }

        entries.Clear();
        foreach (MaterialBinding binding in materialBindings.Values)
            UnityEngine.Object.Destroy(binding.Material);
        materialBindings.Clear();
    }

    public void SyncMaterials()
    {
        foreach (MaterialBinding binding in materialBindings.Values)
            binding.Refresh();
    }

    private Material GetBoundMaterial(Material source, Texture texture, MaterialPropertyBlock block)
    {
        MaterialOverrides overrides = new(source.shader, block);
        var key = (source, texture, overrides);
        if (!materialBindings.TryGetValue(key, out var binding))
        {
            binding = new MaterialBinding(source, texture, overrides);
            materialBindings.Add(key, binding);
        }
        return binding.Material;
    }

    private static bool CanBindMaterial(SpriteRenderer source, MaterialPropertyBlock block) =>
        (block.isEmpty || IsAuditedSpriteShader(source.sharedMaterial.shader)) &&
        source.sharedMaterial.HasProperty(MainTextureId) &&
        (!source.sharedMaterial.HasProperty(RendererColorId) || source.color.Equals(Color.white) ||
         IsAuditedSpriteShader(source.sharedMaterial.shader));

    private static bool IsAuditedSpriteShader(Shader shader) => shader.name is
        "Universal Render Pipeline/2D/Sprite-Lit-Default" or
        "Universal Render Pipeline/2D/Sprite-Unlit-Default" or
        "Shader Graphs/JPSpliteLit" or "Shader Graphs/CloudShader" or
        "Shader Graphs/WaterOil" or "Shader Graphs/WaterOilDistort";

    private static bool IsEligible(SpriteRenderer renderer, Scene scene) =>
        renderer != null &&
        renderer.gameObject.scene == scene &&
        renderer.gameObject.activeInHierarchy &&
        renderer.enabled &&
        renderer.sprite != null &&
        renderer.sharedMaterial != null &&
        renderer.drawMode == SpriteDrawMode.Tiled &&
        renderer.tileMode == SpriteTileMode.Continuous &&
        renderer.maskInteraction == SpriteMaskInteraction.None &&
        !renderer.flipX &&
        !renderer.flipY &&
        !renderer.sprite.packed &&
        renderer.sprite.associatedAlphaSplitTexture == null &&
        renderer.GetComponentInParent<SortingGroup>() == null &&
        (HasParallaxOwner(renderer.transform) || HasConservativeStaticOwner(renderer.transform)) &&
        EstimatedTileQuads(renderer) >= MinimumEstimatedQuads;

    private static bool CanUseSharedMaterial(SpriteRenderer source, MaterialPropertyBlock block)
    {
        Material material = source.sharedMaterial;
        return material.shader.name == "Shader Graphs/WaterOilDistort" &&
               block.isEmpty &&
               !material.HasProperty(RendererColorId) &&
               (!material.HasProperty(MainTextureId) || material.GetTexture(MainTextureId) == source.sprite.texture) &&
               (!material.HasProperty(FlipId) || material.GetVector(FlipId).Equals(Vector4.one));
    }

    private static bool HasParallaxOwner(Transform transform)
    {
        Transform? current = transform;
        while (current != null)
        {
            if (current.GetComponent<Parallax>() != null)
                return true;
            current = current.parent;
        }

        return false;
    }

    private static bool HasConservativeStaticOwner(Transform transform)
    {
        Transform? current = transform;
        while (current != null)
        {
            if (current.GetComponent<Rigidbody2D>() != null ||
                current.GetComponent<Animator>() != null ||
                current.GetComponent<Animation>() != null)
                return false;

            foreach (MonoBehaviour component in current.GetComponents<MonoBehaviour>())
            {
                if (component == null)
                    continue;

                if (component is SurfaceType or LevelPartGame or WaterScript)
                    continue;

                return false;
            }

            current = current.parent;
        }

        return true;
    }

    private static double EstimatedTileQuads(SpriteRenderer renderer)
    {
        Sprite sprite = renderer.sprite;
        if (sprite == null || sprite.pixelsPerUnit <= 0f)
            return 0;

        Vector4 border = sprite.border;
        float tileWidth = (sprite.rect.width - border.x - border.z) / sprite.pixelsPerUnit;
        float tileHeight = (sprite.rect.height - border.y - border.w) / sprite.pixelsPerUnit;
        if (tileWidth <= 0f || tileHeight <= 0f)
            return 0;

        float innerWidth = Math.Max(0f, renderer.size.x - (border.x + border.z) / sprite.pixelsPerUnit);
        float innerHeight = Math.Max(0f, renderer.size.y - (border.y + border.w) / sprite.pixelsPerUnit);
        double columns = Math.Max(1.0, Math.Ceiling(innerWidth / tileWidth));
        double rows = Math.Max(1.0, Math.Ceiling(innerHeight / tileHeight));
        return columns * rows +
               (border.y > 0f ? columns : 0.0) +
               (border.w > 0f ? columns : 0.0) +
               (border.x > 0f ? rows : 0.0) +
               (border.z > 0f ? rows : 0.0);
    }

    internal IEnumerator CollectRenderTiles(List<MovingTileMesh> tiles, List<(MeshRenderer Target, SpriteRenderer Source)> transparentTiles)
    {
        foreach (var entry in entries.ToArray())
        {
            var target = entry.Target;
            var source = entry.Source;
            var full = entry.Mesh;
            if (!target || !target.enabled || !source || !full || !target.sharedMaterial ||
                target.sharedMaterial.shader.name != CloudOcclusion.DefaultLitSprite || !entry.GeometryStillMatches())
                continue;
            if (entry.UsesVertexColor && entry.LastColor.a == 0f)
                transparentTiles.Add((target, source));
            if (full.subMeshCount != 1 || full.GetIndexCount(0) < 384) continue;

            var partial = CreateMesh(source, out _, entry.UsesVertexColor);
            if (partial.vertexCount != full.vertexCount || partial.GetIndexCount(0) != full.GetIndexCount(0) || partial.bounds != full.bounds)
            {
                UnityEngine.Object.Destroy(partial);
                continue;
            }
            tiles.Add(new MovingTileMesh(target, target.GetComponent<MeshFilter>(), full, partial));
            if (tiles.Count % 5 == 0) yield return null;
        }
    }

    private static Mesh BuildMesh(SpriteRenderer renderer, out int quadCount, bool bakeColor = false)
    {
        var mesh = CreateMesh(renderer, out quadCount, bakeColor);
        mesh.UploadMeshData(true);
        return mesh;
    }

    private static Mesh CreateMesh(SpriteRenderer renderer, out int quadCount, bool bakeColor)
    {
        Sprite sprite = renderer.sprite;
        float pixelsPerUnit = sprite.pixelsPerUnit;
        Vector4 outer = DataUtility.GetOuterUV(sprite);
        Vector4 inner = DataUtility.GetInnerUV(sprite);
        Vector4 borderPixels = sprite.border;
        Bounds bounds = GetLocalBounds(renderer);
        float width = bounds.size.x;
        float height = bounds.size.y;

        Vector4 border = new Vector4(
            borderPixels.x / pixelsPerUnit,
            borderPixels.y / pixelsPerUnit,
            borderPixels.z / pixelsPerUnit,
            borderPixels.w / pixelsPerUnit);
        AdjustBorders(ref border, width, height);

        float tileWidth = (sprite.rect.width - borderPixels.x - borderPixels.z) / pixelsPerUnit;
        float tileHeight = (sprite.rect.height - borderPixels.y - borderPixels.w) / pixelsPerUnit;
        if (tileWidth <= 0f)
            tileWidth = Math.Max(0.0001f, width - border.x - border.z);
        if (tileHeight <= 0f)
            tileHeight = Math.Max(0.0001f, height - border.y - border.w);

        float minX = bounds.min.x;
        float minY = bounds.min.y;
        float innerMinX = minX + border.x;
        float innerMaxX = bounds.max.x - border.z;
        float innerMinY = minY + border.y;
        float innerMaxY = bounds.max.y - border.w;
        int columns = Math.Max(1, Mathf.CeilToInt((innerMaxX - innerMinX) / tileWidth));
        int rows = Math.Max(1, Mathf.CeilToInt((innerMaxY - innerMinY) / tileHeight));

        int estimatedQuads = columns * rows +
                             (border.y > 0f ? columns : 0) +
                             (border.w > 0f ? columns : 0) +
                             (border.x > 0f ? rows : 0) +
                             (border.z > 0f ? rows : 0) + 4;
        List<Vector3> vertices = new List<Vector3>(estimatedQuads * 4);
        List<Vector2> uvs = new List<Vector2>(estimatedQuads * 4);
        List<Color32> colors = new List<Color32>(estimatedQuads * 4);
        List<Vector3> normals = new List<Vector3>(estimatedQuads * 4);
        List<Vector4> tangents = new List<Vector4>(estimatedQuads * 4);
        List<int> indices = new List<int>(estimatedQuads * 6);

        for (int row = 0; row < rows; row++)
        {
            float y0 = innerMinY + row * tileHeight;
            float y1Unclamped = y0 + tileHeight;
            float y1 = Math.Min(y1Unclamped, innerMaxY);
            float uvY = Mathf.Lerp(inner.y, inner.w, (y1 - y0) / tileHeight);
            for (int column = 0; column < columns; column++)
            {
                float x0 = innerMinX + column * tileWidth;
                float x1Unclamped = x0 + tileWidth;
                float x1 = Math.Min(x1Unclamped, innerMaxX);
                float uvX = Mathf.Lerp(inner.x, inner.z, (x1 - x0) / tileWidth);
                AddQuad(vertices, uvs, colors, normals, tangents, indices,
                    x0, y0, x1, y1, inner.x, inner.y, uvX, uvY);
            }
        }

        if (border.x > 0f)
            for (int row = 0; row < rows; row++)
            {
                float y0 = innerMinY + row * tileHeight;
                float y1 = Math.Min(y0 + tileHeight, innerMaxY);
                float uvY = Mathf.Lerp(inner.y, inner.w, (y1 - y0) / tileHeight);
                AddQuad(vertices, uvs, colors, normals, tangents, indices,
                    minX, y0, innerMinX, y1, outer.x, inner.y, inner.x, uvY);
            }

        if (border.z > 0f)
            for (int row = 0; row < rows; row++)
            {
                float y0 = innerMinY + row * tileHeight;
                float y1 = Math.Min(y0 + tileHeight, innerMaxY);
                float uvY = Mathf.Lerp(inner.y, inner.w, (y1 - y0) / tileHeight);
                AddQuad(vertices, uvs, colors, normals, tangents, indices,
                    innerMaxX, y0, bounds.max.x, y1, inner.z, inner.y, outer.z, uvY);
            }

        if (border.y > 0f)
            for (int column = 0; column < columns; column++)
            {
                float x0 = innerMinX + column * tileWidth;
                float x1 = Math.Min(x0 + tileWidth, innerMaxX);
                float uvX = Mathf.Lerp(inner.x, inner.z, (x1 - x0) / tileWidth);
                AddQuad(vertices, uvs, colors, normals, tangents, indices,
                    x0, minY, x1, innerMinY, inner.x, outer.y, uvX, inner.y);
            }

        if (border.w > 0f)
            for (int column = 0; column < columns; column++)
            {
                float x0 = innerMinX + column * tileWidth;
                float x1 = Math.Min(x0 + tileWidth, innerMaxX);
                float uvX = Mathf.Lerp(inner.x, inner.z, (x1 - x0) / tileWidth);
                AddQuad(vertices, uvs, colors, normals, tangents, indices,
                    x0, innerMaxY, x1, bounds.max.y, inner.x, inner.w, uvX, outer.w);
            }

        if (border.x > 0f && border.y > 0f)
            AddQuad(vertices, uvs, colors, normals, tangents, indices,
                minX, minY, innerMinX, innerMinY, outer.x, outer.y, inner.x, inner.y);
        if (border.z > 0f && border.y > 0f)
            AddQuad(vertices, uvs, colors, normals, tangents, indices,
                innerMaxX, minY, bounds.max.x, innerMinY, inner.z, outer.y, outer.z, inner.y);
        if (border.x > 0f && border.w > 0f)
            AddQuad(vertices, uvs, colors, normals, tangents, indices,
                minX, innerMaxY, innerMinX, bounds.max.y, outer.x, inner.w, inner.x, outer.w);
        if (border.z > 0f && border.w > 0f)
            AddQuad(vertices, uvs, colors, normals, tangents, indices,
                innerMaxX, innerMaxY, bounds.max.x, bounds.max.y, inner.z, inner.w, outer.z, outer.w);

        Mesh mesh = new Mesh
        {
            name = renderer.name + " [Sawdium Tiled Cache]",
            hideFlags = HideFlags.HideAndDontSave,
            indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16
        };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        if (bakeColor || !renderer.sharedMaterial.HasProperty(RendererColorId))
            for (int index = 0; index < colors.Count; index++)
                colors[index] = renderer.color;
        mesh.SetColors(colors);
        mesh.SetNormals(normals);
        mesh.SetTangents(tangents);
        mesh.SetTriangles(indices, 0, false);
        mesh.bounds = bounds;
        quadCount = indices.Count / 6;
        return mesh;
    }

    private static Bounds GetLocalBounds(SpriteRenderer renderer)
        => renderer.GetSpriteBounds();

    private static void AdjustBorders(ref Vector4 border, float width, float height)
    {
        float horizontal = border.x + border.z;
        if (horizontal > width && horizontal > 0f)
        {
            float scale = width / horizontal;
            border.x *= scale;
            border.z *= scale;
        }

        float vertical = border.y + border.w;
        if (vertical > height && vertical > 0f)
        {
            float scale = height / vertical;
            border.y *= scale;
            border.w *= scale;
        }
    }

    private static void AddQuad(
        List<Vector3> vertices,
        List<Vector2> uvs,
        List<Color32> colors,
        List<Vector3> normals,
        List<Vector4> tangents,
        List<int> indices,
        float x0,
        float y0,
        float x1,
        float y1,
        float u0,
        float v0,
        float u1,
        float v1)
    {
        if (x1 <= x0 || y1 <= y0)
            return;

        int start = vertices.Count;
        vertices.Add(new Vector3(x0, y0, 0f));
        vertices.Add(new Vector3(x0, y1, 0f));
        vertices.Add(new Vector3(x1, y1, 0f));
        vertices.Add(new Vector3(x1, y0, 0f));
        uvs.Add(new Vector2(u0, v0));
        uvs.Add(new Vector2(u0, v1));
        uvs.Add(new Vector2(u1, v1));
        uvs.Add(new Vector2(u1, v0));
        Color32 white = new Color32(255, 255, 255, 255);
        for (int index = 0; index < 4; index++)
        {
            colors.Add(white);
            normals.Add(Vector3.back);
            tangents.Add(new Vector4(1f, 0f, 0f, -1f));
        }

        indices.Add(start);
        indices.Add(start + 1);
        indices.Add(start + 2);
        indices.Add(start + 2);
        indices.Add(start + 3);
        indices.Add(start);
    }

    private static void CopyRendererSettings(SpriteRenderer source, MeshRenderer target)
    {
        target.sortingLayerID = source.sortingLayerID;
        target.sortingOrder = source.sortingOrder;
        target.renderingLayerMask = source.renderingLayerMask;
        target.shadowCastingMode = source.shadowCastingMode;
        target.receiveShadows = source.receiveShadows;
        target.lightProbeUsage = source.lightProbeUsage;
        target.reflectionProbeUsage = source.reflectionProbeUsage;
        target.probeAnchor = source.probeAnchor;
        target.motionVectorGenerationMode = source.motionVectorGenerationMode;
        target.allowOcclusionWhenDynamic = source.allowOcclusionWhenDynamic;
    }

    private static void SyncRendererSettings(Entry entry)
    {
        int layer = entry.Source.sortingLayerID;
        int order = entry.Source.sortingOrder;
        uint mask = entry.Source.renderingLayerMask;
        if (entry.LastSortingLayer != layer)
        {
            entry.Target.sortingLayerID = layer;
            entry.LastSortingLayer = layer;
        }
        if (entry.LastSortingOrder != order)
        {
            entry.Target.sortingOrder = order;
            entry.LastSortingOrder = order;
        }
        if (entry.LastRenderingMask != mask)
        {
            entry.Target.renderingLayerMask = mask;
            entry.LastRenderingMask = mask;
        }
    }

    private static string HierarchyPath(Transform transform)
    {
        List<string> parts = new List<string>();
        Transform? current = transform;
        while (current != null)
        {
            parts.Add(current.name);
            current = current.parent;
        }

        parts.Reverse();
        return string.Join("/", parts);
    }

    private sealed class MaterialOverrides : IEquatable<MaterialOverrides>
    {
        private readonly (int Id, ShaderPropertyType Type, Vector4 Value, Texture? Texture)[] properties;

        public MaterialOverrides(Shader shader, MaterialPropertyBlock block)
        {
            List<(int, ShaderPropertyType, Vector4, Texture?)> values = new();
            for (int index = 0; index < shader.GetPropertyCount(); index++)
            {
                int id = shader.GetPropertyNameId(index);
                if (id != MainTextureId && id != RendererColorId && id != FlipId && block.HasProperty(id))
                {
                    ShaderPropertyType type = shader.GetPropertyType(index);
                    if (type == ShaderPropertyType.Texture)
                        values.Add((id, type, default, block.GetTexture(id)));
                    else if (type is ShaderPropertyType.Color or ShaderPropertyType.Vector)
                        values.Add((id, type, block.GetVector(id), null));
                    else
                        values.Add((id, type, new Vector4(block.GetFloat(id), 0f, 0f, 0f), null));
                }
                if (shader.GetPropertyType(index) == ShaderPropertyType.Texture)
                {
                    int transformId = Shader.PropertyToID(shader.GetPropertyName(index) + "_ST");
                    if (block.HasVector(transformId))
                        values.Add((transformId, ShaderPropertyType.Vector, block.GetVector(transformId), null));
                }
            }
            properties = values.ToArray();
        }

        public void Apply(Material material)
        {
            foreach (var property in properties)
            {
                if (property.Type == ShaderPropertyType.Texture)
                    material.SetTexture(property.Id, property.Texture);
                else if (property.Type is ShaderPropertyType.Color or ShaderPropertyType.Vector)
                    material.SetVector(property.Id, property.Value);
                else
                    material.SetFloat(property.Id, property.Value.x);
            }
        }

        public bool Equals(MaterialOverrides? other) =>
            other != null && properties.SequenceEqual(other.properties);

        public override bool Equals(object? other) => other is MaterialOverrides values && Equals(values);

        public override int GetHashCode()
        {
            int hash = 17;
            foreach (var property in properties)
                hash = unchecked(hash * 31 + property.GetHashCode());
            return hash;
        }
    }

    private sealed class MaterialBinding
    {
        private readonly Material source;
        private readonly Texture texture;
        private readonly MaterialOverrides overrides;
        private int crc;
        public readonly Material Material;

        public MaterialBinding(Material source, Texture texture, MaterialOverrides overrides)
        {
            this.source = source;
            this.texture = texture;
            this.overrides = overrides;
            Material = new Material(source)
            {
                name = source.name + " [Sawdium Mesh]",
                hideFlags = HideFlags.HideAndDontSave
            };
            BindProperties();
            crc = source.ComputeCRC();
        }

        public void Refresh()
        {
            if (source == null)
                return;
            int current = source.ComputeCRC();
            if (current == crc)
                return;
            if (Material.shader != source.shader)
                Material.shader = source.shader;
            Material.CopyPropertiesFromMaterial(source);
            BindProperties();
            crc = current;
        }

        private void BindProperties()
        {
            if (Material.HasProperty(MainTextureId))
                Material.SetTexture(MainTextureId, texture);
            if (Material.HasProperty(RendererColorId))
                Material.SetColor(RendererColorId, Color.white);
            if (Material.HasProperty(FlipId))
                Material.SetVector(FlipId, Vector4.one);
            overrides.Apply(Material);
        }
    }

    private sealed class Entry
    {
        public readonly SpriteRenderer Source;
        public readonly GameObject CacheObject;
        public readonly Mesh Mesh;
        public readonly MeshRenderer Target;
        public readonly bool WasEnabled;
        public readonly bool RequiresFrequentSync;
        public readonly Sprite InitialSprite;
        public readonly Vector2 InitialSize;
        public readonly Material InitialMaterial;
        public readonly bool UsesVertexColor;
        public Color LastColor;
        public Texture LastTexture;
        public Material LastMaterial;
        public int LastSortingLayer;
        public int LastSortingOrder;
        public uint LastRenderingMask;

        public Entry(
            SpriteRenderer source,
            GameObject cacheObject,
            Mesh mesh,
            MeshRenderer target,
            bool wasEnabled,
            bool requiresFrequentSync,
            bool usesVertexColor)
        {
            Source = source;
            CacheObject = cacheObject;
            Mesh = mesh;
            Target = target;
            WasEnabled = wasEnabled;
            RequiresFrequentSync = requiresFrequentSync;
            InitialSprite = source.sprite;
            InitialSize = source.size;
            InitialMaterial = source.sharedMaterial;
            UsesVertexColor = usesVertexColor;
            LastColor = source.color;
            LastTexture = source.sprite.texture;
            LastMaterial = source.sharedMaterial;
            LastSortingLayer = source.sortingLayerID;
            LastSortingOrder = source.sortingOrder;
            LastRenderingMask = source.renderingLayerMask;
        }

        public bool GeometryStillMatches() =>
            Source.gameObject.activeInHierarchy &&
            Source.sprite == InitialSprite &&
            Source.size == InitialSize &&
            Source.drawMode == SpriteDrawMode.Tiled &&
            Source.tileMode == SpriteTileMode.Continuous &&
            (!UsesVertexColor || (Source.color.Equals(LastColor) && Source.sharedMaterial == InitialMaterial)) &&
            Source.maskInteraction == SpriteMaskInteraction.None &&
            !Source.flipX &&
            !Source.flipY;
    }
}
