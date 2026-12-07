using UnityEngine;
using UnityEngine.Experimental.Rendering.Universal;

internal sealed class AdvancedLogicInteraction : StationRuntime
{
    private static readonly Color32 buttonOrange = new(255, 153, 57, 255);
    private static Sprite? orangeScreen;
    private static Sprite? neutralScreen;
    private static Sprite? editorSprite;

    private AdvancedLogicNode? node;
    private AdvancedLogicRuntime? runtime;
    private AudioClip? pressSound;
    private SpriteRenderer? buttonDisplay;
    private Sprite? buttonScreen;
    private Light2D? buttonLight;
    private Color defaultDisplayColor;
    private Color buttonColor;
    private Color? cooldownColor;
    private bool buttonCoolingDown;
    private RectTransform? prompt;
    private float promptWidth;

    protected override bool EpochScoped => true;
    protected override bool PermanentCooldown => node?.InteractionCooldown == -1;
    protected override float PromptHeight => 0.85f;
    protected override float RadiusSquared => node!.InteractionRadius * node.InteractionRadius;

    internal static Sprite EditorSprite
    {
        get
        {
            if (editorSprite != null) return editorSprite;
            var prefab = Resources.Load<GameObject>("Building/Button");
            var frame = prefab != null ? prefab.GetComponent<SpriteRenderer>()?.sprite : null;
            var screen = prefab != null ? prefab.transform.Find("Screen")?.GetComponent<SpriteRenderer>()?.sprite : null;
            if (frame == null || screen == null)
                return editorSprite = LogicPropIcon.Get("advanced-interaction");

            var texture = ReadSprite(frame, "Interaction button");
            var screenSprite = GetScreen(screen, orange: true);
            var screenPixels = screenSprite.texture.GetPixels32();
            var framePivot = frame.pivot - frame.textureRectOffset;
            var offset = framePivot - screenSprite.pivot;
            var x = Mathf.RoundToInt(offset.x);
            var y = Mathf.RoundToInt(offset.y);
            var width = screenSprite.texture.width;
            for (var row = 0; row < screenSprite.texture.height; row++)
            {
                for (var column = 0; column < width; column++)
                {
                    var pixel = screenPixels[row * width + column];
                    if (pixel.a != 0) texture.SetPixel(x + column, y + row, pixel);
                }
            }
            texture.Apply(false, true);
            return editorSprite = CreateSprite(texture, framePivot, frame.pixelsPerUnit);
        }
    }

    internal void Configure(AdvancedLogicData data)
    {
        try
        {
            node = new AdvancedLogicNode(gameObject.name, AdvancedLogicKind.Interaction, data);
            if (LogicTickService.CanSimulate)
            {
                runtime = LogicTickService.Advanced;
                runtime.Register(node);
            }
            Configure(false, node.InteractionCooldown);
            if (!HeadlessLobbyService.IsHeadlessMode)
            {
                var prefab = Resources.Load<GameObject>("Building/Button");
                pressSound = prefab != null ? prefab.GetComponent<ButtonScript>()?.activateSound : null;
                if (pressSound == null) pressSound = Resources.Load<AudioClip>("Sounds/buttonClick");
                if (data.interactionVisible) CreateButtonVisual(prefab, data);
            }
        }
        catch (InvalidOperationException error)
        {
            enabled = false;
            if (LogicTickService.CanSimulate)
                LogicTickService.Advanced.ReportConfiguration(gameObject.name, error.Message, nameof(AdvancedLogicKind.Interaction));
        }
    }

    private void CreateButtonVisual(GameObject? prefab, AdvancedLogicData data)
    {
        buttonColor = ColorUtility.TryParseHtmlString(data.interactionColor?.Trim() ?? "", out var parsed) ? parsed : (Color)buttonOrange;
        if (ColorUtility.TryParseHtmlString(data.interactionCooldownColor?.Trim() ?? "", out var cooling))
            cooldownColor = cooling;
        var frame = prefab != null ? prefab.GetComponent<SpriteRenderer>() : null;
        var screen = prefab != null ? prefab.transform.Find("Screen")?.GetComponent<SpriteRenderer>() : null;
        if (frame == null || screen == null || screen.sprite == null)
        {
            CustomPropVisual.AddSprite(gameObject, LogicPropIcon.Get("advanced-interaction"));
            buttonDisplay = GetComponent<SpriteRenderer>();
        }
        else
        {
            var renderer = gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = frame.sprite;
            renderer.sharedMaterial = frame.sharedMaterial;
            renderer.sortingLayerID = frame.sortingLayerID;
            renderer.sortingOrder = frame.sortingOrder;

            buttonDisplay = Instantiate(screen, transform, false);
            buttonDisplay.name = screen.name;
            buttonDisplay.sortingOrder = renderer.sortingOrder + 1;
            buttonScreen = screen.sprite;
            buttonLight = buttonDisplay.GetComponent<Light2D>();
        }
        defaultDisplayColor = buttonDisplay.color;
        SetButtonColor(buttonDisplay, buttonColor);
    }

    private void SetButtonColor(SpriteRenderer display, Color color)
    {
        var orange = color == (Color)buttonOrange;
        if (buttonScreen != null) display.sprite = GetScreen(buttonScreen, orange);
        display.color = orange ? defaultDisplayColor : color;
        if (buttonLight != null) buttonLight.color = color;
    }

    private static Sprite GetScreen(Sprite source, bool orange)
    {
        ref var cached = ref (orange ? ref orangeScreen : ref neutralScreen);
        if (cached != null) return cached;
        var texture = ReadSprite(source, "Interaction button screen");
        var pixels = texture.GetPixels32();
        for (var index = 0; index < pixels.Length; index++)
        {
            var pixel = pixels[index];
            pixels[index] = orange
                ? new Color32(pixel.g, (byte)(pixel.g * buttonOrange.g / 255), (byte)(pixel.g * buttonOrange.b / 255), pixel.a)
                : new Color32(pixel.g, pixel.g, pixel.g, pixel.a);
        }
        texture.SetPixels32(pixels);
        texture.Apply(false);
        return cached = CreateSprite(texture, source.pivot - source.textureRectOffset, source.pixelsPerUnit);
    }

    private static Texture2D ReadSprite(Sprite source, string name)
    {
        var rect = source.textureRect;
        var width = Mathf.RoundToInt(rect.width);
        var height = Mathf.RoundToInt(rect.height);
        var pixelRect = new Rect(0, 0, width, height);
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = name,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        var previous = RenderTexture.active;
        var buffer = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
        try
        {
            Graphics.Blit(source.texture, buffer,
                new Vector2(rect.width / source.texture.width, rect.height / source.texture.height),
                new Vector2(rect.x / source.texture.width, rect.y / source.texture.height));
            RenderTexture.active = buffer;
            texture.ReadPixels(pixelRect, 0, 0, false);
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(buffer);
        }

        return texture;
    }

    private static Sprite CreateSprite(Texture2D texture, Vector2 pivot, float pixelsPerUnit) =>
        Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
            new Vector2(pivot.x / texture.width, pivot.y / texture.height), pixelsPerUnit);

    protected override bool CanOffer(BodyScript body, ushort peerId) =>
        node is { InteractionEnabled: true } && body.gameObject.scene.handle == gameObject.scene.handle
        && (string.IsNullOrEmpty(node.InteractionTeam) || (TeamSystem.Enabled
            ? TeamSystem.MatchesSpawnTeam(peerId, node.InteractionTeam!)
            : string.Equals(body.team?.Trim(), node.InteractionTeam, StringComparison.Ordinal)));

    protected override Vector2 PositionOf(BodyScript body, ushort peerId) =>
        runtime?.GameWorld is AdvancedLogicUnityWorld world
            ? AdvancedLogicUnityWorld.Position(world.CapturePlayer(peerId, body), body)
            : base.PositionOf(body, peerId);

    protected override bool TryAuthorize(BodyScript body, ushort peerId)
    {
        if (runtime?.GameWorld is not AdvancedLogicUnityWorld world || node == null) return false;
        var player = world.CapturePlayer(peerId, body);
        return player.Player.HasValue && world.IsValid(player)
            && runtime.TryInteract(node, player, new AdvancedLogicValue((Vector2)transform.position));
    }

    protected override void OnUsed(BodyScript? body, bool local)
    {
        if (pressSound != null && Camera.main != null && ResourceManager.main != null)
            Sound.Play(pressSound, transform.position, twoDimensional: local, pitchShift: false);
    }

    protected override void LateUpdate()
    {
        base.LateUpdate();
        if (buttonDisplay != null && cooldownColor is { } cooling && buttonCoolingDown != IsCoolingDown)
        {
            buttonCoolingDown = IsCoolingDown;
            SetButtonColor(buttonDisplay, buttonCoolingDown ? cooling : buttonColor);
        }
        var camera = Camera.main;
        var point = HasUsePrompt && camera != null ? camera.WorldToScreenPoint(PromptPosition) : Vector3.zero;
        if (node == null || point.z <= 0 || HeadlessLobbyService.IsHeadlessMode)
        {
            if (prompt != null && prompt.gameObject.activeSelf) prompt.gameObject.SetActive(false);
            return;
        }
        if (prompt == null)
        {
            var canvas = OverlayUi.Canvas(transform, "Interaction HUD", 120);
            prompt = OverlayUi.Rect(canvas, "Prompt");
            OverlayUi.Fill(prompt, new Color(0.08f, 0.08f, 0.10f, 0.86f));
            var label = OverlayUi.Rect(prompt, "Label");
            OverlayUi.Stretch(label);
            var text = OverlayUi.Text(label, node.InteractionPrompt, 15);
            OverlayUi.UseGameFont(text);
            text.overflowMode = TMPro.TextOverflowModes.Ellipsis;
            text.enableWordWrapping = false;
            promptWidth = text.GetPreferredValues(node.InteractionPrompt).x + 24;
        }
        prompt.gameObject.SetActive(true);
        var width = Mathf.Min(Screen.width, promptWidth);
        const float height = 25f;
        const float gap = 6f;
        var top = point.y;
        if (UseIcon is { } icon)
        {
            var bounds = icon.bounds;
            top = camera!.WorldToScreenPoint(bounds.center + Vector3.up * bounds.extents.y).y;
        }
        var x = Mathf.Clamp(point.x - width / 2f, 0, Screen.width - width);
        OverlayUi.Place(prompt, x, Screen.height - top - gap - height, width, height);
    }

    protected override void OnDestroy()
    {
        if (node != null) runtime?.Unregister(node);
        base.OnDestroy();
    }

    private void OnDisable()
    {
        if (prompt != null) prompt.gameObject.SetActive(false);
    }
}
