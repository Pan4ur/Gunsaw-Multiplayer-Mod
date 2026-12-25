using BepInEx.Logging;
using System.Collections;
using System.Diagnostics;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GunsawMultiplayer.Sawdium;

internal sealed class DynamicAtlasSystem : IDisposable
{
    private const int DefaultAtlasSize = 2048;
    private const int MinimumPadding = 2;
    private const float RemapInterval = 0.5f;
    private const float RescanInterval = 30f;
    private const int DynamicDetectionPasses = 4;
    private readonly ManualLogSource log;
    private readonly bool secondaryOnly;

    private readonly Dictionary<Sprite, ReplacementInfo> replacements = new Dictionary<Sprite, ReplacementInfo>();
    private readonly Dictionary<Sprite, Sprite> originals = new Dictionary<Sprite, Sprite>();
    private readonly List<Texture2D> atlases = new List<Texture2D>();
    private CachedPage[]? cachedPages;
    private readonly Dictionary<MaterialKey, Material> secondaryMaterials = new Dictionary<MaterialKey, Material>();
    private readonly Dictionary<Material, Material> originalMaterials = new Dictionary<Material, Material>();
    private readonly Dictionary<Material, MaterialCopies> copiesBySource = new();
    private readonly HashSet<int> dynamicRendererIds = new HashSet<int>();
    private readonly HashSet<int> dynamicImageIds = new HashSet<int>();
    private readonly HashSet<int> dynamicMaskIds = new HashSet<int>();
    private readonly HashSet<int> excludedWaterRendererIds = new HashSet<int>();
    private readonly List<SpriteRenderer> waterRenderers = new();
    private Scene scene;
    private SpriteRenderer[] renderers = Array.Empty<SpriteRenderer>();
    private Image[] images = Array.Empty<Image>();
    private SpriteMask[] masks = Array.Empty<SpriteMask>();
    private float nextRemap;
    private float nextRescan;
    private int dynamicDetectionPassesLeft;
    private IEnumerator<int>? maintenance;
    private bool isBuilding;
    private static DynamicAtlasSystem? active;
    private readonly Dictionary<int, SpriteRenderer> rendererIds = new();
    private readonly Dictionary<int, Image> imageIds = new();

    public int BuildProgress { get; private set; }

    public DynamicAtlasSystem(ManualLogSource log) : this(log, false) { }

    public DynamicAtlasSystem(ManualLogSource log, bool secondaryOnly)
    {
        this.log = log;
        this.secondaryOnly = secondaryOnly;
    }

    public IEnumerator Rebuild(Scene targetScene)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        ResetScene();
        scene = targetScene;
        isBuilding = true;
        Stopwatch frameWork = Stopwatch.StartNew();
        Rescan();
        BuildProgress = 5;
        yield return null;
        frameWork.Restart();

        Sprite[] sceneSprites = renderers
            .Where(renderer => renderer != null && renderer.sprite != null &&
                               !excludedWaterRendererIds.Contains(renderer.GetInstanceID()))
            .Select(renderer => renderer.sprite)
            .Concat(images.Where(image => image != null && image.sprite != null).Select(image => image.sprite))
            .Concat(masks.Where(mask => mask != null && mask.sprite != null).Select(mask => mask.sprite))
            .Distinct()
            .ToArray();
        List<TextureSet> eligibleTextureSets = new();
        foreach (Sprite sprite in sceneSprites)
        {
            if (frameWork.Elapsed.TotalMilliseconds >= 3)
            {
                yield return null;
                frameWork.Restart();
            }
            if (!IsEligibleSprite(sprite))
                continue;
            TextureSet textureSet = CreateTextureSet(sprite);
            if (!secondaryOnly || textureSet.Secondary != null)
                eligibleTextureSets.Add(textureSet);
        }
        TextureSet[] textureSets = eligibleTextureSets
            .Where(set => set.Primary != null)
            .Distinct(TextureSetComparer.Instance)
            .OrderByDescending(textureSet => textureSet.Primary.height)
            .ThenByDescending(textureSet => textureSet.Primary.width)
            .ToArray();

        if (textureSets.Length < 2)
        {
            ReleaseAtlases();
            log.LogInfo($"[Sprite atlas] scene='{targetScene.name}': only {textureSets.Length} eligible texture set(s), skipped.");
            isBuilding = false;
            BuildProgress = 100;
            yield break;
        }

        BuildProgress = 10;
        yield return null;
        var requested = new HashSet<TextureSetKey>(textureSets.Select(set => set.Key));
        CachedPage[] reusedPages = cachedPages?.Where(page => page.Matches(requested)).ToArray() ?? Array.Empty<CachedPage>();
        cachedPages = reusedPages.Length == 0 ? null : reusedPages;
        ReleaseAtlases(keepCache: true);
        int firstNewAtlas = atlases.Count;
        var retained = new HashSet<TextureSetKey>(reusedPages.SelectMany(page => page.Plan.Placements).Select(item => item.Source.Key));
        List<PagePlan> pages = reusedPages.Select(page => page.Plan).Concat(textureSets
            .Where(textureSet => textureSet.Primary != null)
            .Where(textureSet => !retained.Contains(textureSet.Key))
            .GroupBy(TextureCompatibilityKey.Create)
            .SelectMany(group => Pack(group, group.Key)))
            .ToList();
        CachedPage[] nextCache = reusedPages.Concat(pages.Skip(reusedPages.Length).Select(page => new CachedPage(page))).ToArray();
        Dictionary<TextureSetKey, Placement> placements = new Dictionary<TextureSetKey, Placement>();
        int builtPages = 0;
        foreach (PagePlan page in pages)
        {
            if (builtPages >= reusedPages.Length)
                yield return BuildAtlases(page, atlases.Count, true);
            foreach (Placement placement in page.Placements.Where(item => item.Copied && requested.Contains(item.Source.Key)))
            {
                placements[placement.Source.Key] = placement;
            }
            BuildProgress = 10 + ++builtPages * 65 / pages.Count;
        }

        Sprite[] loadedSprites = Resources.FindObjectsOfTypeAll<Sprite>();
        BuildProgress = 75;
        yield return null;
        frameWork.Restart();
        for (int i = 0; i < loadedSprites.Length; i++)
        {
            if (frameWork.Elapsed.TotalMilliseconds >= 3)
            {
                BuildProgress = 75 + i * 15 / loadedSprites.Length;
                yield return null;
                frameWork.Restart();
            }
            Sprite original = loadedSprites[i];
            if (original == null || !IsEligibleSprite(original))
                continue;
            TextureSet textureSet = CreateTextureSet(original);
            if (!placements.TryGetValue(textureSet.Key, out Placement placement))
                continue;

            try
            {
                Sprite replacement = CreateReplacement(original, placement);
                replacements[original] = new ReplacementInfo(replacement, placement.SecondaryAtlas);
                originals[replacement] = original;
            }
            catch (Exception exception)
            {
                log.LogWarning($"[Sprite atlas] could not clone sprite '{original.name}': {exception.Message}");
            }
        }

        var primaryAtlases = new HashSet<Texture2D>(placements.Values.Select(item => item.PrimaryAtlas!));
        for (int i = firstNewAtlas; i < atlases.Count; i++)
        {
            Texture2D atlas = atlases[i];
            if (atlas != null)
                FinalizeAtlas(atlas, primaryAtlases.Contains(atlas));
            BuildProgress = 90 + (i + 1) * 5 / atlases.Count;
            yield return null;
        }
        cachedPages = nextCache;

        BuildProgress = 95;
        active = this;
        int remapped = 0;
        frameWork.Restart();
        foreach (int count in RemapObjects(trackDynamicObjects: false))
        {
            remapped += count;
            if (frameWork.Elapsed.TotalMilliseconds >= 3)
            {
                yield return null;
                frameWork.Restart();
            }
        }
        isBuilding = false;
        BuildProgress = 100;
        BeginDynamicDetection();
        nextRemap = Time.unscaledTime + RemapInterval;
        nextRescan = Time.unscaledTime + RescanInterval;
        stopwatch.Stop();
        log.LogInfo(
            $"[Sprite atlas] scene='{targetScene.name}': texture sets={placements.Count}/{textureSets.Length}, pages={pages.Count}, GPU textures={atlases.Count}, " +
            $"base-level RGBA32 storage={atlases.Sum(atlas => (long)atlas.width * atlas.height * 4) / 1048576.0:F2} MiB, " +
            $"sprites={replacements.Count}, render targets remapped={remapped}, secondary atlases={pages.Count(page => page.Key.HasSecondary)}, " +
            $"water renderers excluded={excludedWaterRendererIds.Count}, " +
            $"mipmapped atlases={pages.Count(page => page.Key.MaxMipCount > 1)}, " +
            $"cached pages={reusedPages.Length}/{pages.Count}, filters=[Point:{textureSets.Count(set => set.Primary != null && set.Primary.filterMode == FilterMode.Point)}, " +
            $"Bilinear:{textureSets.Count(set => set.Primary != null && set.Primary.filterMode == FilterMode.Bilinear)}, " +
            $"Trilinear:{textureSets.Count(set => set.Primary != null && set.Primary.filterMode == FilterMode.Trilinear)}], build={stopwatch.Elapsed.TotalMilliseconds:F1} ms.");
    }

    public void Tick(Scene activeScene)
    {
        if (isBuilding || replacements.Count == 0 || activeScene != scene)
            return;
        if (maintenance == null)
        {
            float now = Time.unscaledTime;
            if (now < nextRemap) return;
            nextRemap = now + RemapInterval;
            bool rescan = now >= nextRescan;
            if (rescan) nextRescan = now + RescanInterval;
            maintenance = Maintain(rescan).GetEnumerator();
        }
        long deadline = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 5000;
        do
        {
            if (!maintenance.MoveNext())
            {
                maintenance.Dispose();
                maintenance = null;
                return;
            }
        } while (Stopwatch.GetTimestamp() < deadline);
    }

    private IEnumerable<int> Maintain(bool rescan)
    {
        if (rescan)
        {
            foreach (int step in ScanScene()) yield return step;
            BeginDynamicDetection();
        }
        int count = 0;
        foreach (int step in RemapObjects(dynamicDetectionPassesLeft > 0))
            if (++count % 32 == 0) yield return step;
        if (dynamicDetectionPassesLeft > 0 && --dynamicDetectionPassesLeft == 0)
            RetainOnlyDynamicObjects();
    }

    public void Dispose() => RestoreAndRelease();

    public void ResetScene() => RestoreAndRelease(keepAtlases: true);

    public void SyncMaterials()
    {
        foreach (var pair in copiesBySource)
        {
            Material original = pair.Key;
            if (original == null)
                continue;
            MaterialCopies copies = pair.Value;
            int crc = original.ComputeCRC();
            if (!copies.NeedsRefresh && crc == copies.SourceCrc)
                continue;
            foreach (Material clone in copies.Materials)
            {
                if (clone == null)
                    continue;
                Texture normal = clone.GetTexture("_NormalMap");
                if (clone.shader != original.shader)
                    clone.shader = original.shader;
                clone.CopyPropertiesFromMaterial(original);
                clone.SetTexture("_NormalMap", normal);
            }
            copies.SourceCrc = crc;
            copies.NeedsRefresh = false;
        }
    }

    private void Rescan()
    {
        foreach (int step in ScanScene()) { }
    }

    private IEnumerable<int> ScanScene()
    {
        var waters = Resources.FindObjectsOfTypeAll<WaterScript>();
        yield return 0;
        foreach (WaterScript water in waters)
        {
            if (water == null || water.gameObject.scene != scene)
                continue;
            water.GetComponentsInChildren(true, waterRenderers);
            foreach (SpriteRenderer renderer in waterRenderers)
                excludedWaterRendererIds.Add(renderer.GetInstanceID());
            yield return 0;
        }
        waterRenderers.Clear();
        foreach (int step in CollectSceneObjects<SpriteRenderer>(items => renderers = items, rendererIds)) yield return step;
        foreach (int step in CollectSceneObjects<Image>(items => images = items, imageIds)) yield return step;
        foreach (int step in CollectSceneObjects<SpriteMask>(items => masks = items, null)) yield return step;
    }

    private IEnumerable<int> CollectSceneObjects<T>(Action<T[]> publish, Dictionary<int, T>? index) where T : Component
    {
        var loaded = Resources.FindObjectsOfTypeAll<T>();
        yield return 0;
        var result = new List<T>(loaded.Length);
        for (int i = 0; i < loaded.Length; i++)
        {
            T item = loaded[i];
            if (item != null && item.gameObject.scene == scene)
            {
                result.Add(item);
                if (index != null) index[item.GetInstanceID()] = item;
            }
            if ((i & 31) == 31) yield return 0;
        }
        publish(result.ToArray());
    }

    internal static Sprite? GetOriginalSprite(Sprite? sprite) =>
        sprite != null && active != null && active.originals.TryGetValue(sprite, out var original) ? original : sprite;

    internal static Sprite? MapSprite(SpriteRenderer renderer, Sprite? sprite)
    {
        DynamicAtlasSystem? atlas = active;
        if (atlas == null)
            return sprite;
        int id = renderer.GetInstanceID();
        if (!atlas.rendererIds.ContainsKey(id))
        {
            if (renderer.gameObject.scene != atlas.scene)
                return sprite;
            atlas.rendererIds.Add(id, renderer);
            if (HasWaterOwner(renderer.transform))
                atlas.excludedWaterRendererIds.Add(id);
        }
        return atlas.ResolveSprite(renderer, sprite, id);
    }

    internal static Sprite? MapSprite(Image image, Sprite? sprite)
    {
        DynamicAtlasSystem? atlas = active;
        if (atlas == null || sprite == null)
            return sprite;
        int id = image.GetInstanceID();
        if (!atlas.imageIds.ContainsKey(id))
        {
            if (image.gameObject.scene != atlas.scene)
                return sprite;
            atlas.imageIds.Add(id, image);
        }
        if (atlas.originals.TryGetValue(sprite, out var original))
            sprite = original;
        return atlas.replacements.TryGetValue(sprite, out var replacement) && replacement.SecondaryAtlas == null
            ? replacement.Sprite
            : sprite;
    }

    private Sprite? ResolveSprite(SpriteRenderer renderer, Sprite? sprite, int id)
    {
        Material? currentMaterial = renderer.sharedMaterial;
        Material? material = GetBaseMaterial(currentMaterial);
        if (sprite != null && originals.TryGetValue(sprite, out var original))
            sprite = original;
        if (!excludedWaterRendererIds.Contains(id) && sprite != null &&
            material?.shader?.name is not (LiveRenderingSystem.StockCloud or LiveRenderingSystem.OptimizedCloud or "Shader Graphs/IceShader") &&
            replacements.TryGetValue(sprite, out var replacement))
        {
            if (replacement.SecondaryAtlas != null)
            {
                material = LimbBatchPatch.AtlasSource(renderer, material);
                Material? secondary = GetSecondaryMaterial(material, replacement.SecondaryAtlas);
                if (secondary == null)
                {
                    if (currentMaterial != material)
                        renderer.sharedMaterial = material;
                    return sprite;
                }
                material = secondary;
            }
            if (currentMaterial != material)
                renderer.sharedMaterial = material;
            return replacement.Sprite;
        }
        if (currentMaterial != material)
            renderer.sharedMaterial = material;
        return sprite;
    }

    private IEnumerable<int> RemapObjects(bool trackDynamicObjects)
    {
        foreach (SpriteRenderer renderer in renderers)
        {
            yield return 0;
            if (renderer == null)
                continue;

            Sprite? before = renderer.sprite;
            Sprite? mapped = ResolveSprite(renderer, before, renderer.GetInstanceID());
            if (before != mapped)
            {
                renderer.sprite = mapped;
                if (trackDynamicObjects)
                    dynamicRendererIds.Add(renderer.GetInstanceID());
                yield return 1;
            }
        }

        foreach (Image image in images)
        {
            yield return 0;
            if (image != null && image.sprite != null &&
                replacements.TryGetValue(image.sprite, out var replacement) &&
                replacement.SecondaryAtlas == null)
            {
                image.sprite = replacement.Sprite;
                if (trackDynamicObjects)
                    dynamicImageIds.Add(image.GetInstanceID());
                yield return 1;
            }
        }

        foreach (SpriteMask mask in masks)
        {
            yield return 0;
            if (mask != null && mask.sprite != null &&
                replacements.TryGetValue(mask.sprite, out var replacement))
            {
                mask.sprite = replacement.Sprite;
                if (trackDynamicObjects)
                    dynamicMaskIds.Add(mask.GetInstanceID());
                yield return 1;
            }
        }
    }

    private void RestoreAndRelease(bool keepAtlases = false)
    {
        maintenance?.Dispose();
        maintenance = null;
        if (ReferenceEquals(active, this))
            active = null;
        isBuilding = false;
        BuildProgress = 0;
        if (replacements.Count > 0 && scene.IsValid() && scene.isLoaded)
            Rescan();
        foreach (SpriteRenderer renderer in rendererIds.Values)
        {
            if (renderer == null)
                continue;
            if (renderer.sprite != null && originals.TryGetValue(renderer.sprite, out var original))
                renderer.sprite = original;
            Material? baseMaterial = GetBaseMaterial(renderer.sharedMaterial);
            if (baseMaterial != renderer.sharedMaterial)
                renderer.sharedMaterial = baseMaterial;
        }

        foreach (Image image in imageIds.Values)
            if (image != null && image.sprite != null && originals.TryGetValue(image.sprite, out var original))
                image.sprite = original;
        foreach (SpriteMask mask in masks)
            if (mask != null && mask.sprite != null && originals.TryGetValue(mask.sprite, out var original))
                mask.sprite = original;

        foreach (Sprite replacement in originals.Keys)
            if (replacement != null)
                UnityEngine.Object.Destroy(replacement);
        ReleaseAtlases(keepCache: keepAtlases);
        foreach (Material material in secondaryMaterials.Values)
            if (material != null)
                UnityEngine.Object.Destroy(material);

        replacements.Clear();
        originals.Clear();
        secondaryMaterials.Clear();
        originalMaterials.Clear();
        copiesBySource.Clear();
        renderers = Array.Empty<SpriteRenderer>();
        images = Array.Empty<Image>();
        masks = Array.Empty<SpriteMask>();
        dynamicRendererIds.Clear();
        dynamicImageIds.Clear();
        dynamicMaskIds.Clear();
        excludedWaterRendererIds.Clear();
        rendererIds.Clear();
        imageIds.Clear();
        dynamicDetectionPassesLeft = 0;
    }

    private void ReleaseAtlases(bool keepCache = false)
    {
        if (!keepCache) cachedPages = null;
        var retained = new HashSet<Texture2D>(cachedPages?.SelectMany(page => page.Plan.Placements)
            .SelectMany(item => new[] { item.PrimaryAtlas, item.SecondaryAtlas }).Where(texture => texture != null).Cast<Texture2D>()
            ?? Enumerable.Empty<Texture2D>());
        for (int i = atlases.Count - 1; i >= 0; i--)
        {
            if (retained.Contains(atlases[i])) continue;
            if (atlases[i] != null) UnityEngine.Object.Destroy(atlases[i]);
            atlases.RemoveAt(i);
        }
    }

    private void BeginDynamicDetection()
    {
        dynamicRendererIds.Clear();
        dynamicImageIds.Clear();
        dynamicMaskIds.Clear();
        dynamicDetectionPassesLeft = DynamicDetectionPasses;
    }

    private void RetainOnlyDynamicObjects()
    {
        renderers = renderers
            .Where(renderer => renderer != null && dynamicRendererIds.Contains(renderer.GetInstanceID()))
            .ToArray();
        images = images
            .Where(image => image != null && dynamicImageIds.Contains(image.GetInstanceID()))
            .ToArray();
        masks = masks
            .Where(mask => mask != null && dynamicMaskIds.Contains(mask.GetInstanceID()))
            .ToArray();
    }

    private static bool IsEligibleSprite(Sprite sprite) =>
        sprite != null &&
        sprite.texture != null &&
        !sprite.packed &&
        sprite.associatedAlphaSplitTexture == null &&
        IsEligibleTextureSet(CreateTextureSet(sprite));

    private static bool HasWaterOwner(Transform transform)
    {
        Transform? current = transform;
        while (current != null)
        {
            if (current.GetComponent<WaterScript>() != null)
                return true;
            current = current.parent;
        }

        return false;
    }

    private static bool IsEligibleTextureSet(TextureSet textureSet)
    {
        int padding = GetPadding(Math.Max(
            textureSet.Primary.mipmapCount,
            textureSet.Secondary != null ? textureSet.Secondary.mipmapCount : 1));
        int required = Math.Max(textureSet.Primary.width, textureSet.Primary.height) + padding * 2;
        if (required > SystemInfo.maxTextureSize)
            return false;
        return textureSet.Secondary == null ||
               (textureSet.Secondary.width == textureSet.Primary.width &&
                textureSet.Secondary.height == textureSet.Primary.height);
    }

    private static TextureSet CreateTextureSet(Sprite sprite) =>
        new TextureSet(sprite.texture, GetSecondaryTexture(sprite));

    internal static Texture2D? GetSecondaryTexture(Sprite sprite)
    {
        try
        {
            return sprite.GetSecondaryTexture(0);
        }
        catch
        {
            return null;
        }
    }

    private static int GetPadding(int mipCount) =>
        Math.Max(MinimumPadding, 1 << Math.Min(Math.Max(0, mipCount - 1), 6));

    private static List<PagePlan> Pack(IEnumerable<TextureSet> textureSets, TextureCompatibilityKey key)
    {
        List<PagePlan> pages = new List<PagePlan>();
        foreach (TextureSet textureSet in textureSets)
        {
            PagePlan? page = pages.FirstOrDefault(candidate => candidate.TryPlace(textureSet));
            if (page != null)
                continue;

            int padding = GetPadding(key.MaxMipCount);
            int requiredSize = Math.Max(textureSet.Primary.width, textureSet.Primary.height) + padding * 2;
            int atlasSize = Math.Max(DefaultAtlasSize, Mathf.NextPowerOfTwo(requiredSize));
            if (atlasSize > SystemInfo.maxTextureSize)
                throw new InvalidOperationException($"Texture '{textureSet.Primary.name}' does not fit a supported atlas.");

            page = new PagePlan(key, atlasSize, padding);
            if (!page.TryPlace(textureSet))
                throw new InvalidOperationException($"Texture '{textureSet.Primary.name}' does not fit the atlas.");
            
            pages.Add(page);
        }

        return pages;
    }

    private IEnumerator BuildAtlases(PagePlan page, int pageIndex, bool allowBatchReadback)
    {
        Texture2D primaryAtlas = CreateAtlasTexture(
            page,
            page.Key.FilterMode,
            page.Key.MipCount,
            page.Key.PrimaryLinear,
            page.Key.AnisoLevel,
            $"Sawdium Atlas {pageIndex}");
        atlases.Add(primaryAtlas);
        yield return null;
        Texture2D? secondaryAtlas = page.Key.HasSecondary
            ? CreateAtlasTexture(
                page,
                page.Key.SecondaryFilterMode,
                page.Key.SecondaryMipCount,
                page.Key.SecondaryLinear,
                page.Key.SecondaryAnisoLevel,
                $"Sawdium Normal Atlas {pageIndex}")
            : null;
        if (secondaryAtlas != null)
        {
            atlases.Add(secondaryAtlas);
            yield return null;
        }

        List<Placement> pending = page.Placements.Where(placement =>
            placement.Source.Primary != null && (!page.Key.HasSecondary || placement.Source.Secondary != null)).ToList();
        HashSet<Placement> primaryReadback = new();
        HashSet<Placement> secondaryReadback = new();
        if (allowBatchReadback && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 &&
            (SystemInfo.copyTextureSupport & CopyTextureSupport.Basic) != 0)
        {
            yield return ReadAtlasBatches(primaryAtlas, pending, false, primaryReadback);
            if (secondaryAtlas != null)
                yield return ReadAtlasBatches(secondaryAtlas, pending, true, secondaryReadback);
        }

        Stopwatch frameWork = Stopwatch.StartNew();
        foreach (Placement placement in pending)
        {
            if (frameWork.Elapsed.TotalMilliseconds >= 3)
            {
                yield return null;
                frameWork.Restart();
            }
            if (placement.Source.Primary == null || (page.Key.HasSecondary && placement.Source.Secondary == null))
                continue;
            try
            {
                if (!primaryReadback.Contains(placement))
                    CopyPixels(placement.Source.Primary, primaryAtlas, placement.Rect.x, placement.Rect.y);
                if (secondaryAtlas != null && placement.Source.Secondary != null && !secondaryReadback.Contains(placement))
                    CopyPixels(placement.Source.Secondary, secondaryAtlas, placement.Rect.x, placement.Rect.y);
                placement.PrimaryAtlas = primaryAtlas;
                placement.SecondaryAtlas = secondaryAtlas;
                placement.Copied = true;
            }
            catch (Exception exception)
            {
                log.LogWarning($"[Sprite atlas] texture '{placement.Source.Primary.name}' copy failed: {exception.Message}");
            }
        }

        IReadOnlyList<Placement> copied = page.Placements.Where(placement => placement.Copied).ToArray();
        yield return FinishAtlasPixels(primaryAtlas, copied, page.Padding, page.Key.MipCount > 1);
        if (secondaryAtlas != null)
        {
            yield return FinishAtlasPixels(secondaryAtlas, copied, page.Padding, page.Key.SecondaryMipCount > 1);
        }
    }

    private IEnumerator ReadAtlasBatches(Texture2D atlas, List<Placement> placements, bool secondary, HashSet<Placement> completed)
    {
        const int maxBatchSize = 16;
        const int maxStagingPixels = 1024 * 1024;
        var batch = new List<Placement>(maxBatchSize);
        RectInt bounds = default;
        foreach (Placement placement in placements)
        {
            Texture2D? source = secondary ? placement.Source.Secondary : placement.Source.Primary;
            RectInt rect = placement.Rect;
            if (source == null || source.isReadable || rect.width * rect.height > maxStagingPixels)
                continue;

            var combined = batch.Count == 0 ? rect : new RectInt(
                Math.Min(bounds.xMin, rect.xMin), Math.Min(bounds.yMin, rect.yMin), 0, 0)
            {
                xMax = Math.Max(bounds.xMax, rect.xMax),
                yMax = Math.Max(bounds.yMax, rect.yMax)
            };
            if (batch.Count == maxBatchSize || combined.width * combined.height > maxStagingPixels)
            {
                if (batch.Count > 1)
                {
                    ReadAtlasBatch(atlas, batch, bounds, secondary, completed);
                    yield return null;
                }
                batch.Clear();
                combined = rect;
            }
            batch.Add(placement);
            bounds = combined;
        }
        if (batch.Count > 1)
        {
            ReadAtlasBatch(atlas, batch, bounds, secondary, completed);
            yield return null;
        }
    }

    private void ReadAtlasBatch(Texture2D atlas, List<Placement> batch, RectInt bounds, bool secondary, HashSet<Placement> completed)
    {
        RenderTexture? scratch = null;
        Texture2D? pixels = null;
        RenderTexture previous = RenderTexture.active;
        try
        {
            scratch = GetReadbackTarget(bounds.width, bounds.height);
            foreach (Placement placement in batch)
            {
                Texture2D? source = secondary ? placement.Source.Secondary : placement.Source.Primary;
                if (source == null)
                    return;
                var rect = placement.Rect;
                var tile = GetReadbackTarget(rect.width, rect.height);
                try
                {
                    Graphics.Blit(source, tile);
                    Graphics.CopyTexture(tile, 0, 0, 0, 0, rect.width, rect.height,
                        scratch, 0, 0, rect.x - bounds.x, rect.y - bounds.y);
                }
                finally
                {
                    RenderTexture.active = previous;
                    RenderTexture.ReleaseTemporary(tile);
                }
            }
            pixels = new Texture2D(bounds.width, bounds.height, TextureFormat.RGBA32, false, IsLinear(atlas));
            RenderTexture.active = scratch;
            pixels.ReadPixels(new Rect(0, 0, bounds.width, bounds.height), 0, 0, false);
            var destination = atlas.GetPixelData<Color32>(0);
            var data = pixels.GetPixelData<Color32>(0);
            foreach (Placement placement in batch)
            {
                var rect = placement.Rect;
                for (int row = 0; row < rect.height; row++)
                    NativeArray<Color32>.Copy(data, (rect.y - bounds.y + row) * bounds.width + rect.x - bounds.x,
                        destination, (rect.y + row) * atlas.width + rect.x, rect.width);
                completed.Add(placement);
            }
        }
        catch (Exception exception)
        {
            log.LogWarning($"[Sprite atlas] batched readback failed: {exception.Message}");
        }
        finally
        {
            RenderTexture.active = previous;
            if (scratch != null)
                RenderTexture.ReleaseTemporary(scratch);
            if (pixels != null)
                UnityEngine.Object.Destroy(pixels);
        }
    }

    private static unsafe Texture2D CreateAtlasTexture(
        PagePlan page,
        FilterMode filterMode,
        int mipCount,
        bool linear,
        int anisoLevel,
        string name)
    {
        Texture2D atlas = new Texture2D(page.TextureWidth, page.TextureHeight, TextureFormat.RGBA32, mipCount, linear)
        {
            name = name,
            filterMode = filterMode,
            wrapMode = TextureWrapMode.Clamp,
            anisoLevel = anisoLevel
        };
        var pixels = atlas.GetPixelData<Color32>(0);
        UnsafeUtility.MemClear(pixels.GetUnsafePtr(), (long)pixels.Length * sizeof(Color32));
        return atlas;
    }

    private static IEnumerator FinishAtlasPixels(
        Texture2D atlas,
        IReadOnlyList<Placement> placements,
        int padding,
        bool updateMipmaps)
    {
        yield return ExtrudeBorders(atlas, placements, padding);
        yield return null;
        atlas.Apply(updateMipmaps, false);
    }

    private static void FinalizeAtlas(Texture2D atlas, bool keepReadable)
    {
        if (!keepReadable) atlas.Apply(false, true);
        atlas.hideFlags = HideFlags.HideAndDontSave;
    }

    private static void CopyPixels(Texture2D source, Texture2D atlas, int x, int y)
    {
        if (source.isReadable)
        {
            atlas.SetPixels32(x, y, source.width, source.height, source.GetPixels32());
            return;
        }

        RenderTexture temporary = GetReadbackTarget(source.width, source.height);
        RenderTexture previous = RenderTexture.active;
        try
        {
            Graphics.Blit(source, temporary);
            RenderTexture.active = temporary;
            atlas.ReadPixels(new Rect(0, 0, source.width, source.height), x, y, false);
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(temporary);
        }
    }

    private static RenderTexture GetReadbackTarget(int width, int height)
    {
        var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
        target.filterMode = FilterMode.Point;
        return target;
    }

    private static IEnumerator ExtrudeBorders(Texture2D atlas, IEnumerable<Placement> placements, int padding)
    {
        int atlasSize = atlas.width;
        Stopwatch frameWork = Stopwatch.StartNew();
        foreach (Placement placement in placements)
        {
            if (frameWork.Elapsed.TotalMilliseconds >= 3)
            {
                yield return null;
                frameWork.Restart();
            }
            var pixels = atlas.GetPixelData<Color32>(0);
            RectInt rect = placement.Rect;
            for (int offset = 1; offset <= padding; offset++)
            {
                for (int x = rect.x; x < rect.xMax; x++)
                {
                    pixels[(rect.y - offset) * atlasSize + x] = pixels[rect.y * atlasSize + x];
                    pixels[(rect.yMax - 1 + offset) * atlasSize + x] = pixels[(rect.yMax - 1) * atlasSize + x];
                }

                for (int y = rect.y; y < rect.yMax; y++)
                {
                    pixels[y * atlasSize + rect.x - offset] = pixels[y * atlasSize + rect.x];
                    pixels[y * atlasSize + rect.xMax - 1 + offset] = pixels[y * atlasSize + rect.xMax - 1];
                }

                for (int xOffset = 1; xOffset <= padding; xOffset++)
                {
                    pixels[(rect.y - offset) * atlasSize + rect.x - xOffset] = pixels[rect.y * atlasSize + rect.x];
                    pixels[(rect.y - offset) * atlasSize + rect.xMax - 1 + xOffset] =
                        pixels[rect.y * atlasSize + rect.xMax - 1];
                    pixels[(rect.yMax - 1 + offset) * atlasSize + rect.x - xOffset] =
                        pixels[(rect.yMax - 1) * atlasSize + rect.x];
                    pixels[(rect.yMax - 1 + offset) * atlasSize + rect.xMax - 1 + xOffset] =
                        pixels[(rect.yMax - 1) * atlasSize + rect.xMax - 1];
                }
            }
        }

    }

    private static Sprite CreateReplacement(Sprite original, Placement placement)
    {
        Rect originalRect = original.rect;
        Rect atlasRect = new Rect(
            placement.Rect.x + originalRect.x,
            placement.Rect.y + originalRect.y,
            originalRect.width,
            originalRect.height);
        Vector2 pivot = new Vector2(
            original.pivot.x / originalRect.width,
            original.pivot.y / originalRect.height);
        Sprite replacement = Sprite.Create(
            placement.PrimaryAtlas!,
            atlasRect,
            pivot,
            original.pixelsPerUnit,
            0,
            SpriteMeshType.Tight,
            original.border,
            false);
        replacement.name = original.name;
        
        if (!GeometryMatches(original, replacement))
        {
            Vector2[] vertices = original.vertices;
            float pixelsPerUnit = original.pixelsPerUnit;
            Vector2 originalPivot = original.pivot;
            for (int index = 0; index < vertices.Length; index++)
                vertices[index] = vertices[index] * pixelsPerUnit + originalPivot;
            replacement.OverrideGeometry(vertices, original.triangles);

            if (!GeometryMatches(original, replacement))
            {
                UnityEngine.Object.Destroy(replacement);
                throw new InvalidOperationException("Unity rejected the exact sprite geometry clone.");
            }
        }

        int shapeCount = original.GetPhysicsShapeCount();
        if (shapeCount > 0)
        {
            List<Vector2[]> shapes = new List<Vector2[]>(shapeCount);
            for (int index = 0; index < shapeCount; index++)
            {
                List<Vector2> points = new List<Vector2>();
                original.GetPhysicsShape(index, points);
                if (points.Count >= 3)
                {
                    float pixelsPerUnit = original.pixelsPerUnit;
                    Vector2 originalPivot = original.pivot;
                    for (int pointIndex = 0; pointIndex < points.Count; pointIndex++)
                        points[pointIndex] = points[pointIndex] * pixelsPerUnit + originalPivot;
                    shapes.Add(points.ToArray());
                }
            }

            if (shapes.Count > 0)
                replacement.OverridePhysicsShape(shapes);
        }
        
        replacement.hideFlags = HideFlags.HideAndDontSave;
        return replacement;
    }

    private static bool GeometryMatches(Sprite first, Sprite second)
    {
        ushort[] firstTriangles = first.triangles;
        ushort[] secondTriangles = second.triangles;
        if (firstTriangles.Length != secondTriangles.Length)
            return false;
        for (int index = 0; index < firstTriangles.Length; index++)
            if (firstTriangles[index] != secondTriangles[index])
                return false;

        Vector2[] firstVertices = first.vertices;
        Vector2[] secondVertices = second.vertices;
        if (firstVertices.Length != secondVertices.Length)
            return false;
        const float toleranceSquared = 0.00000001f;
        for (int index = 0; index < firstVertices.Length; index++)
            if ((firstVertices[index] - secondVertices[index]).sqrMagnitude > toleranceSquared)
                return false;
        return true;
    }

    private Material? GetBaseMaterial(Material? material) =>
        material != null && originalMaterials.TryGetValue(material, out var original)
            ? original
            : material;

    private Material? GetSecondaryMaterial(Material? original, Texture2D secondaryAtlas)
    {
        if (original == null || !original.HasProperty("_NormalMap"))
            return null;

        MaterialKey key = new MaterialKey(original, secondaryAtlas);
        if (secondaryMaterials.TryGetValue(key, out var material))
            return material;

        material = new Material(original)
        {
            name = $"{original.name} (Sawdium normal atlas)",
            hideFlags = HideFlags.HideAndDontSave
        };
        material.SetTexture("_NormalMap", secondaryAtlas);
        secondaryMaterials[key] = material;
        originalMaterials[material] = original;
        if (!copiesBySource.TryGetValue(original, out var copies))
        {
            copies = new MaterialCopies { SourceCrc = original.ComputeCRC() };
            copiesBySource.Add(original, copies);
        }
        else if (copies.SourceCrc != original.ComputeCRC())
            copies.NeedsRefresh = true;
        copies.Materials.Add(material);
        return material;
    }

    private sealed class MaterialCopies
    {
        public int SourceCrc;
        public bool NeedsRefresh;
        public readonly List<Material> Materials = new();
    }

    private sealed class CachedPage
    {
        public readonly PagePlan Plan;
        private readonly uint[] primaryVersions;
        private readonly uint[] secondaryVersions;

        public CachedPage(PagePlan plan)
        {
            Plan = plan;
            primaryVersions = plan.Placements.Select(item => item.Source.Primary.updateCount).ToArray();
            secondaryVersions = plan.Placements.Select(item => item.Source.Secondary != null ? item.Source.Secondary.updateCount : 0).ToArray();
        }

        public bool Matches(HashSet<TextureSetKey> requested)
        {
            bool needed = false;
            for (int i = 0; i < Plan.Placements.Count; i++)
            {
                Placement item = Plan.Placements[i];
                if (!item.Copied || item.PrimaryAtlas == null || item.Source.Primary == null ||
                    (Plan.Key.HasSecondary && (item.SecondaryAtlas == null || item.Source.Secondary == null)) ||
                    item.Source.Primary.width != item.Rect.width || item.Source.Primary.height != item.Rect.height ||
                    !TextureCompatibilityKey.Create(item.Source).Equals(Plan.Key) ||
                    item.Source.Primary.updateCount != primaryVersions[i] ||
                    (Plan.Key.HasSecondary && item.Source.Secondary!.updateCount != secondaryVersions[i]))
                    return false;
                needed |= requested.Contains(item.Source.Key);
            }
            return needed;
        }
    }

    private sealed class PagePlan
    {
        public readonly List<Placement> Placements = new List<Placement>();
        public readonly TextureCompatibilityKey Key;
        private readonly int AtlasSize;
        public int TextureWidth { get; private set; }
        public int TextureHeight { get; private set; }
        public readonly int Padding;
        private readonly int alignment;
        private int x;
        private int y;
        private int rowHeight;

        public PagePlan(TextureCompatibilityKey key, int atlasSize, int padding)
        {
            Key = key;
            AtlasSize = atlasSize;
            Padding = padding;
            alignment = 1 << Math.Min(Math.Max(0, key.MaxMipCount - 1), 6);
            x = AlignUp(padding, alignment);
            y = AlignUp(padding, alignment);
        }

        public bool TryPlace(TextureSet textureSet)
        {
            int width = textureSet.Primary.width;
            int height = textureSet.Primary.height;
            int proposedX = AlignUp(x, alignment);
            int proposedY = y;
            int proposedRowHeight = rowHeight;
            if (proposedX + width + Padding > AtlasSize)
            {
                proposedX = AlignUp(Padding, alignment);
                proposedY = AlignUp(proposedY + proposedRowHeight + Padding * 2, alignment);
                proposedRowHeight = 0;
            }

            if (proposedY + height + Padding > AtlasSize)
                return false;

            Placements.Add(new Placement(textureSet, new RectInt(proposedX, proposedY, width, height)));
            int mipFootprint = 1 << (Key.MaxMipCount - 1);
            TextureWidth = Math.Max(TextureWidth, Math.Min(AtlasSize, Mathf.NextPowerOfTwo(proposedX + width + Padding + mipFootprint)));
            TextureHeight = Math.Max(TextureHeight, Math.Min(AtlasSize, Mathf.NextPowerOfTwo(proposedY + height + Padding + mipFootprint)));
            x = AlignUp(proposedX + width + Padding * 2, alignment);
            y = proposedY;
            rowHeight = Math.Max(proposedRowHeight, height);
            return true;
        }

        private static int AlignUp(int value, int alignment) =>
            (value + alignment - 1) / alignment * alignment;
    }

    private sealed class Placement
    {
        public readonly TextureSet Source;
        public readonly RectInt Rect;
        public Texture2D? PrimaryAtlas;
        public Texture2D? SecondaryAtlas;
        public bool Copied;

        public Placement(TextureSet source, RectInt rect)
        {
            Source = source;
            Rect = rect;
        }
    }

    private sealed class ReplacementInfo
    {
        public readonly Sprite Sprite;
        public readonly Texture2D? SecondaryAtlas;

        public ReplacementInfo(Sprite sprite, Texture2D? secondaryAtlas)
        {
            Sprite = sprite;
            SecondaryAtlas = secondaryAtlas;
        }
    }

    private sealed class TextureSet
    {
        public readonly Texture2D Primary;
        public readonly Texture2D? Secondary;
        public TextureSetKey Key => new TextureSetKey(Primary, Secondary);

        public TextureSet(Texture2D primary, Texture2D? secondary)
        {
            Primary = primary;
            Secondary = secondary;
        }
    }

    private readonly struct TextureSetKey : IEquatable<TextureSetKey>
    {
        private readonly int primaryId;
        private readonly int secondaryId;

        public TextureSetKey(Texture2D primary, Texture2D? secondary)
        {
            primaryId = primary.GetInstanceID();
            secondaryId = secondary != null ? secondary.GetInstanceID() : 0;
        }

        public bool Equals(TextureSetKey other) =>
            primaryId == other.primaryId && secondaryId == other.secondaryId;

        public override bool Equals(object? obj) => obj is TextureSetKey other && Equals(other);
        public override int GetHashCode() => unchecked(primaryId * 397 ^ secondaryId);
    }

    private sealed class TextureSetComparer : IEqualityComparer<TextureSet>
    {
        public static readonly TextureSetComparer Instance = new();

        public bool Equals(TextureSet? first, TextureSet? second) =>
            ReferenceEquals(first, second) ||
            (first != null && second != null && first.Key.Equals(second.Key));

        public int GetHashCode(TextureSet textureSet) => textureSet.Key.GetHashCode();
    }

    private readonly struct TextureCompatibilityKey : IEquatable<TextureCompatibilityKey>
    {
        public readonly FilterMode FilterMode;
        public readonly int MipCount;
        public readonly bool PrimaryLinear;
        public readonly int AnisoLevel;
        public readonly bool HasSecondary;
        public readonly FilterMode SecondaryFilterMode;
        public readonly int SecondaryMipCount;
        public readonly bool SecondaryLinear;
        public readonly int SecondaryAnisoLevel;
        public int MaxMipCount => Math.Max(MipCount, SecondaryMipCount);

        private TextureCompatibilityKey(Texture2D primary, Texture2D? secondary)
        {
            FilterMode = primary.filterMode;
            MipCount = primary.mipmapCount;
            PrimaryLinear = IsLinear(primary);
            AnisoLevel = primary.anisoLevel;
            HasSecondary = secondary != null;
            SecondaryFilterMode = secondary != null ? secondary.filterMode : FilterMode.Point;
            SecondaryMipCount = secondary != null ? secondary.mipmapCount : 1;
            SecondaryLinear = secondary != null && IsLinear(secondary);
            SecondaryAnisoLevel = secondary != null ? secondary.anisoLevel : 0;
        }

        public static TextureCompatibilityKey Create(TextureSet textureSet) => new(textureSet.Primary, textureSet.Secondary);

        public bool Equals(TextureCompatibilityKey other) =>
            FilterMode == other.FilterMode &&
            MipCount == other.MipCount &&
            PrimaryLinear == other.PrimaryLinear &&
            AnisoLevel == other.AnisoLevel &&
            HasSecondary == other.HasSecondary &&
            SecondaryFilterMode == other.SecondaryFilterMode &&
            SecondaryMipCount == other.SecondaryMipCount &&
            SecondaryLinear == other.SecondaryLinear &&
            SecondaryAnisoLevel == other.SecondaryAnisoLevel;

        public override bool Equals(object? obj) =>
            obj is TextureCompatibilityKey other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (int)FilterMode;
                hash = hash * 397 ^ MipCount;
                hash = hash * 397 ^ (PrimaryLinear ? 1 : 0);
                hash = hash * 397 ^ AnisoLevel;
                hash = hash * 397 ^ (HasSecondary ? 1 : 0);
                hash = hash * 397 ^ (int)SecondaryFilterMode;
                hash = hash * 397 ^ SecondaryMipCount;
                hash = hash * 397 ^ (SecondaryLinear ? 1 : 0);
                hash = hash * 397 ^ SecondaryAnisoLevel;
                return hash;
            }
        }
    }

    private readonly struct MaterialKey : IEquatable<MaterialKey>
    {
        private readonly int materialId;
        private readonly int textureId;

        public MaterialKey(Material material, Texture2D texture)
        {
            materialId = material.GetInstanceID();
            textureId = texture.GetInstanceID();
        }

        public bool Equals(MaterialKey other) =>
            materialId == other.materialId && textureId == other.textureId;

        public override bool Equals(object? obj) => obj is MaterialKey other && Equals(other);
        
        public override int GetHashCode() => unchecked(materialId * 397 ^ textureId);
    }

    private static bool IsLinear(Texture texture) => texture.activeTextureColorSpace == ColorSpace.Linear;
}
