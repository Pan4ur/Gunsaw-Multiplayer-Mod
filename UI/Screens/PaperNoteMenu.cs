using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class PaperNoteMenu : MonoBehaviour, IPointerClickHandler
{
    private static PaperNoteMenu? current;
    private static int closedFrame = -1;
    private TMP_Text text = null!;
    private TMP_Text hint = null!;
    private RectTransform viewport = null!;
    private Texture2D? portrait, shadow;
    private CursorLockMode cursorLock;
    private bool cursorVisible;
    private readonly List<int> stops = [];
    private int nextStop;
    private double typed;

    internal static bool BlocksInput => current != null || Time.frameCount == closedFrame;

    internal static void Open(PaperNoteData data, Transform owner)
    {
        var font = PlayerScript.player?.ammoText?.font ?? TMP_Settings.defaultFontAsset;
        if (font == null) return;

        var root = new GameObject("Paper note", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(owner, false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 510;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        if (EventSystem.current == null)
        {
            var eventSystem = new GameObject("Note Event System", typeof(EventSystem), typeof(StandaloneInputModule));
            eventSystem.transform.SetParent(root.transform, false);
        }
        var panel = Element<Image>(root.transform, "Note panel", new Vector2(1120, 830), Vector2.zero);
        panel.color = new Color32(181, 187, 199, 255);
        current = panel.gameObject.AddComponent<PaperNoteMenu>();
        current.cursorVisible = Cursor.visible;
        current.cursorLock = Cursor.lockState;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        current.Build(panel.rectTransform, data, font);
    }

    private void Build(RectTransform panel, PaperNoteData data, TMP_FontAsset font)
    {
        var background = Element<Image>(panel, "Background", new Vector2(1116, 826), Vector2.zero);
        background.color = new Color32(11, 12, 16, 255);

        const float width = 1040;
        var view = Element<Image>(panel, "Text viewport", new Vector2(width, 698), new Vector2(0, 26));
        view.color = Color.clear;
        viewport = view.rectTransform;
        view.gameObject.AddComponent<RectMask2D>();
        var scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;

        text = Element<TextMeshProUGUI>(viewport, "Note text", new Vector2(width, 0), Vector2.zero);
        text.font = font;
        text.fontSize = 25.5f;
        text.alignment = TextAlignmentOptions.TopLeft;
        text.raycastTarget = false;
        text.overflowMode = TextOverflowModes.Overflow;
        text.enableWordWrapping = true;
        var content = text.rectTransform;
        content.anchorMin = content.anchorMax = content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        scroll.content = content;

        var chunks = (data.text ?? "").Replace("\\n", "\n").Split(new[] { "[stop]" }, StringSplitOptions.None);
        var source = new StringBuilder();
        var offsets = new List<int>();
        for (var i = 0; i < chunks.Length; i++)
        {
            source.Append(chunks[i]);
            if (i < chunks.Length - 1) offsets.Add(source.Length);
        }
        text.text = source.ToString();
        text.ForceMeshUpdate();
        var count = text.textInfo.characterCount;
        var character = 0;
        foreach (var offset in offsets)
        {
            while (character < count && text.textInfo.characterInfo[character].index < offset) character++;
            stops.Add(character);
        }
        stops.Add(count);
        text.maxVisibleCharacters = 0;

        hint = Element<TextMeshProUGUI>(panel, "Reading controls", new Vector2(1040, 50), new Vector2(0, -374));
        hint.font = font;
        hint.fontSize = 19.5f;
        hint.alignment = TextAlignmentOptions.Center;
        hint.color = new Color32(168, 173, 188, 255);
        hint.raycastTarget = false;
        var pixels = PaperNoteThumbnail.Decode(data.thumbnail);
        if (pixels != null) AddThumbnail(panel, pixels);
        Reveal(0);
    }

    private void AddThumbnail(RectTransform panel, byte[] pixels)
    {
        const int width = PaperNoteThumbnail.Width;
        const int height = PaperNoteThumbnail.Height;
        var colors = new Color32[pixels.Length];
        for (var i = 0; i < pixels.Length; i++)
        {
            var index = (height - 1 - i / width) * width + i % width;
            var gray = (byte)(pixels[i] * 17);
            colors[index] = new Color32(gray, gray, gray, (byte)(gray == 0 ? 0 : 255));
        }
        var size = new Vector2(width, height) * 4;
        var position = new Vector2(panel.rect.xMax + 36 + size.x * 0.5f, -48);
        shadow = CreateShadow();
        portrait = PixelTexture(width, height, colors);
        var shadowImage = Element<RawImage>(panel, "Pixel shadow", new Vector2(shadow.width, shadow.height) * 8, position);
        shadowImage.texture = shadow;
        shadowImage.raycastTarget = false;
        var portraitImage = Element<RawImage>(panel, "Thumbnail", size, position);
        portraitImage.texture = portrait;
        portraitImage.raycastTarget = false;
    }

    private static Texture2D CreateShadow()
    {
        const int width = 33;
        const int height = 65;
        var pixels = new Color32[width * height];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var point = new Vector2(2f * x / (width - 1) - 1f, 2f * y / (height - 1) - 1f);
            var horizontal = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.43f, 1f, Mathf.Abs(point.x)));
            var vertical = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.68f, 1f, Mathf.Abs(point.y)));
            pixels[y * width + x] = new Color32(0, 0, 0, (byte)(horizontal * vertical * 255));
        }
        return PixelTexture(width, height, pixels);
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape) || PlayerScript.player == null ||
            PlayerScript.player.bodyScript == null || !PlayerScript.player.bodyScript.isAlive)
        {
            Close();
            return;
        }

        if (typed >= stops[nextStop]) return;
        typed = Math.Min(stops[nextStop], typed + Time.unscaledDeltaTime * 63);
        var visible = (int)typed;
        if (text.maxVisibleCharacters != visible) Reveal(visible);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        if (typed < stops[nextStop])
        {
            typed = stops[nextStop];
            Reveal((int)typed);
            return;
        }
        if (nextStop == stops.Count - 1) return;
        nextStop++;
        Reveal((int)typed);
    }

    private void Reveal(int visible)
    {
        var content = text.rectTransform;
        var previousHeight = content.rect.height;
        var viewportHeight = viewport.rect.height;
        var bottom = Mathf.Max(0, previousHeight - viewportHeight);
        var follow = content.anchoredPosition.y >= bottom - 2;
        text.maxVisibleCharacters = visible;
        var height = viewportHeight;
       
        if (visible > 0)
        {
            var line = text.textInfo.characterInfo[visible - 1].lineNumber;
            height = Mathf.Max(height, text.textInfo.lineInfo[0].ascender - text.textInfo.lineInfo[line].descender + 12f);
        }
        
        if (height != previousHeight)
        {
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            if (follow) content.anchoredPosition = new Vector2(0, height - viewportHeight);
        }

        hint.text = visible < stops[nextStop] ? "Click to skip  |  Esc to close" :
            nextStop < stops.Count - 1 ? "Click to continue  |  Esc to close" : "Esc to close";
    }

    private void Close()
    {
        var root = transform.parent.gameObject;
        root.SetActive(false);
        Destroy(root);
    }

    private void OnDisable()
    {
        if (current != this) return;
        current = null;
        closedFrame = Time.frameCount;
        Cursor.lockState = cursorLock;
        Cursor.visible = cursorVisible;
    }

    private void OnDestroy()
    {
        portrait.Let(Destroy);
        shadow.Let(Destroy);
    }

    private static T Element<T>(Transform parent, string name, Vector2 size, Vector2 position) where T : Graphic
    {
        var element = new GameObject(name, typeof(RectTransform), typeof(T)).GetComponent<T>();
        var rect = element.rectTransform;
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return element;
    }

    private static Texture2D PixelTexture(int width, int height, Color32[] colors)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels32(colors);
        texture.Apply(false, true);
        return texture;
    }
}