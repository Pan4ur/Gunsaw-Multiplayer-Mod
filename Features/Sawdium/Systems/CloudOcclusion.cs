using System.Collections;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Sprites;

namespace GunsawMultiplayer.Sawdium;

internal sealed class CloudOcclusion
{
    public const string DefaultLitSprite = "Universal Render Pipeline/2D/Sprite-Lit-Default";
    private static readonly int CloudTint = Shader.PropertyToID("_Color");

    private sealed class Wall
    {
        public readonly MeshRenderer Target;
        public readonly SpriteRenderer Source;
        public readonly MeshFilter Filter;
        public readonly Mesh Mesh;
        public Mesh? CompactMesh;

        public Wall(MeshRenderer target, SpriteRenderer source)
        {
            Target = target;
            Source = source;
            Filter = target.GetComponent<MeshFilter>();
            Mesh = Filter.sharedMesh;
        }
    }

    private readonly List<Wall> walls = new();
    public MeshRenderer Target => walls[0].Target;
    public Mesh? CompactMesh { set => walls[0].CompactMesh = value; }
    public readonly int TileLayer;
    public int Left, Right;
    public readonly Material Material;
    public readonly Sprite Sprite;
    public readonly Texture2D Texture;
    public readonly Dictionary<Material, Color> Tints;
    public readonly List<Material> TileMaterials = new(1);
    public readonly FieldInfo Binding;
    public readonly PropertyInfo CopyEnabled, CopyBound, LightScale;
    public bool FullSizeNormals;
    public readonly int CloudLayer;
    public bool Enabled;
    private int Cutoff;

    private CloudOcclusion(MeshRenderer target, SpriteRenderer source, Texture2D texture, IEnumerable<Material> cloudMaterials,
        Type rendererType, int cloudLayer)
    {
        walls.Add(new Wall(target, source));
        TileLayer = SortingLayer.GetLayerValueFromID(target.sortingLayerID);
        Material = target.sharedMaterial;
        Sprite = source.sprite;
        Texture = texture;
        Tints = cloudMaterials.ToDictionary(material => material, material => material.GetColor(CloudTint));
        Binding = AccessTools.Field(rendererType, "m_Renderer2DData");
        CopyEnabled = AccessTools.Property(Binding.FieldType, "useCameraSortingLayerTexture");
        CopyBound = AccessTools.Property(Binding.FieldType, "cameraSortingLayerTextureBound");
        LightScale = AccessTools.Property(Binding.FieldType, "lightRenderTextureScale");
        CloudLayer = cloudLayer;
    }

    public void IncludeTiles(List<MovingTileMesh> tiles)
    {
        foreach (var tile in tiles)
        {
            var target = tile.Target;
            if (!target || target.sharedMaterial != Material || target.sortingLayerID != Target.sortingLayerID) continue;
            if (target == Target)
            {
                CompactMesh = tile.Partial;
                continue;
            }
            var source = target.transform.parent.GetComponent<SpriteRenderer>();
            if (source && source.sprite == Sprite && source.color.a == 1f && tile.Filter.sharedMesh == tile.Full)
                walls.Add(new Wall(target, source) { CompactMesh = tile.Partial });
        }
    }

    public void ApplyCutoff(int cutoff)
    {
        if (Cutoff == cutoff) return;
        foreach (var pair in Tints)
        {
            if (!pair.Key) continue;
            var color = pair.Value;
            color.a = cutoff == 0 ? color.a : cutoff;
            pair.Key.SetColor(CloudTint, color);
        }
        Cutoff = cutoff;
    }

    public static IEnumerator Find(Renderer cloud, IEnumerable<Material> cloudMaterials, Type rendererType, ManualLogSource log, Action<CloudOcclusion> accept)
    {
        var target = Resources.FindObjectsOfTypeAll<MeshRenderer>()
            .Where(renderer => renderer.name.StartsWith("WhiteTileBackground", StringComparison.Ordinal) &&
                renderer.name.EndsWith(" [Sawdium Tiled Cache]", StringComparison.Ordinal) &&
                renderer.gameObject.scene == cloud.gameObject.scene && renderer.enabled && renderer.gameObject.activeInHierarchy)
            .OrderByDescending(renderer => renderer.bounds.size.x)
            .FirstOrDefault();
        var source = target ? target.transform.parent.GetComponent<SpriteRenderer>() : null;
        if (source == null || !source.sprite || !target!.sharedMaterial || target.sharedMaterial.shader.name != DefaultLitSprite ||
            !(target.sharedMaterial.GetTexture("_MainTex") is Texture2D texture) || texture != source.sprite.texture)
        {
            log.LogInfo("[Cloud occlusion] No matching opaque tile renderer.");
            yield break;
        }

        var uv = DataUtility.GetOuterUV(source.sprite);
        log.LogInfo($"[Cloud occlusion] texture={texture.name}; format={texture.format}; mip levels={texture.mipmapCount}; UV={uv}; bounds={target.bounds}");
        if (texture.anisoLevel > 1 || texture.wrapMode != TextureWrapMode.Clamp || target.HasPropertyBlock() ||
            target.sharedMaterial.GetTextureScale("_MainTex") != Vector2.one || target.sharedMaterial.GetTextureOffset("_MainTex") != Vector2.zero)
            yield break;

        for (int mip = 0; mip < texture.mipmapCount; mip++)
        {
            var request = AsyncGPUReadback.Request(texture, mip, TextureFormat.RGBA32);
            while (!request.done) yield return null;
            if (request.hasError)
            {
                log.LogInfo($"[Cloud occlusion] Alpha readback failed at mip {mip}.");
                yield break;
            }
            int width = Math.Max(1, texture.width >> mip), height = Math.Max(1, texture.height >> mip);
            int minX = Math.Max(0, Mathf.FloorToInt(uv.x * width) - 1);
            int minY = Math.Max(0, Mathf.FloorToInt(uv.y * height) - 1);
            int maxX = Math.Min(width, Mathf.CeilToInt(uv.z * width) + 1);
            int maxY = Math.Min(height, Mathf.CeilToInt(uv.w * height) + 1);
            var pixels = request.GetData<Color32>();
            for (int y = minY; y < maxY; y++)
                for (int x = minX; x < maxX; x++)
                    if (pixels[y * width + x].a != byte.MaxValue)
                    {
                        log.LogInfo($"[Cloud occlusion] Tile and its sampling border have non-opaque texels at mip {mip}.");
                        yield break;
                    }
        }

        int layer = SortingLayer.GetLayerValueFromID(cloud.sortingLayerID);
        accept(new CloudOcclusion(target, source, texture, cloudMaterials, rendererType, layer));
        log.LogInfo("[Cloud occlusion] Tile texels and sampling border are opaque at all mip levels.");
    }

    public void Apply(object renderer, ref RenderingData renderingData)
    {
        var camera = renderingData.cameraData;
        Left = 0;
        Right = camera.cameraTargetDescriptor.width;
        if (Enabled && camera.camera == Camera.main && camera.camera.orthographic && camera.isDefaultViewport &&
            !camera.camera.stereoEnabled && camera.cameraTargetDescriptor.msaaSamples == 1 && TileLayer > CloudLayer)
        {
            var data = Binding.GetValue(renderer);
            int copyLayer = (int)CopyBound.GetValue(data);
            bool copy = (bool)CopyEnabled.GetValue(data);
            if (!copy || TileLayer <= SortingLayer.GetLayerValueFromID(copyLayer))
            {
                var projection = camera.GetProjectionMatrix() * camera.GetViewMatrix();
                FullSizeNormals = (float)LightScale.GetValue(data) == 1f;
                foreach (var wall in walls)
                {
                    Clip(wall, camera, projection);
                    if (Left >= Right) break;
                }
            }
        }
        ApplyCutoff(Right < camera.cameraTargetDescriptor.width ? Math.Max(2, Right) : 0);
    }

    private void Clip(Wall wall, CameraData camera, Matrix4x4 projection)
    {
        var target = wall.Target;
        var source = wall.Source;
        if (!target || !source || !target.enabled || !target.gameObject.activeInHierarchy || target.forceRenderingOff || target.HasPropertyBlock() ||
            (camera.camera.cullingMask & (1 << target.gameObject.layer)) == 0 || !wall.Filter || !wall.Mesh)
            return;
        var transform = projection * target.localToWorldMatrix;
        if (Mathf.Abs(transform.m01) > 0.000001f || Mathf.Abs(transform.m10) > 0.000001f ||
            Mathf.Abs(transform.m30) > 0.000001f || Mathf.Abs(transform.m31) > 0.000001f || transform.m33 != 1f)
            return;

        var bounds = wall.Mesh.bounds;
        var lower = transform.MultiplyPoint3x4(bounds.min);
        var upper = transform.MultiplyPoint3x4(bounds.max);
        if (transform.m20 != 0f || transform.m21 != 0f || Mathf.Abs(lower.z) >= 1f || Mathf.Abs(upper.z) >= 1f)
            return;
        int width = camera.cameraTargetDescriptor.width, height = camera.cameraTargetDescriptor.height;
        float minX = (1 + Mathf.Min(lower.x, upper.x)) * (width * .5f);
        float maxX = (1 + Mathf.Max(lower.x, upper.x)) * (width * .5f);
        float minY = (1 + Mathf.Min(lower.y, upper.y)) * (height * .5f);
        float maxY = (1 + Mathf.Max(lower.y, upper.y)) * (height * .5f);
        if (!(minY < -4 && maxY > height + 4 && minX < width - 4 && maxX > 4 && (minX < -4 || maxX > width + 4))) return;
        var mesh = wall.Filter.sharedMesh;
        if (!mesh || (mesh != wall.Mesh && mesh != wall.CompactMesh) || mesh.bounds != bounds ||
            SortingLayer.GetLayerValueFromID(target.sortingLayerID) != TileLayer) return;
        target.GetSharedMaterials(TileMaterials);
        if (source.color.a != 1f || !Sprite || source.sprite != Sprite || Sprite.texture != Texture ||
            !Material || target.sharedMaterial != Material || Material.shader.name != DefaultLitSprite ||
            Material.GetTexture("_MainTex") != Texture || Material.GetColor("_RendererColor").a != 1f ||
            (Material.HasProperty(CloudTint) && Material.GetColor(CloudTint).a != 1f) ||
            !Texture || Texture.anisoLevel > 1 || Texture.wrapMode != TextureWrapMode.Clamp ||
            Material.GetTextureScale("_MainTex") != Vector2.one || Material.GetTextureOffset("_MainTex") != Vector2.zero ||
            source.drawMode != SpriteDrawMode.Tiled || source.tileMode != SpriteTileMode.Continuous || source.flipX || source.flipY ||
            source.maskInteraction != SpriteMaskInteraction.None || TileMaterials.Count != 1) return;
        if (minX < -4) Left = Math.Max(Left, Math.Min(width, Mathf.FloorToInt(maxX - 4)));
        if (maxX > width + 4) Right = Math.Min(Right, Math.Max(0, Mathf.CeilToInt(minX + 4)));
    }
}
