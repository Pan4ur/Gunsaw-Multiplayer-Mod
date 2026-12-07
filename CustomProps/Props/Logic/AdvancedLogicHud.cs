using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

internal sealed class AdvancedLogicHud
{
    private const int MaxElements = 32;
    private const int MaxIds = 128;
    private readonly HashSet<int> hostIds = new();
    private readonly Dictionary<int, Element> elements = new();
    private readonly Dictionary<int, Dictionary<AdvancedLogicPlayerRef, Element>> personal = new();
    private readonly Dictionary<ushort, PeerView> peers = new();
    private readonly List<ushort> departed = new();
    private readonly List<AdvancedLogicPlayerRef> departedOwners = new();
    private readonly PeerView local = new(0);
    private readonly SortedDictionary<int, AdvancedHudPacket> visible = new();
    private readonly Dictionary<int, uint> received = new();
    private readonly Dictionary<string, Texture2D?> images = new(StringComparer.Ordinal);
    private RectTransform? canvas;
    private readonly Dictionary<int, HudView> views = new();
    private bool viewsDirty = true;
    private bool inputRequested;
    private BodyScript? capturedBody;
    private Vector2Int displaySize;

    private sealed class HudView
    {
        internal readonly RectTransform Rect;
        internal AdvancedHudPacket Packet;
        internal Button? Button;
        internal TMPro.TMP_Text? Text;
        internal Image? Fill;
        internal Image? Progress;
        internal RawImage? Image;
        internal AspectRatioFitter? Fit;

        internal HudView(RectTransform rect, AdvancedHudPacket packet) => (Rect, Packet) = (rect, packet);
    }
    private uint revision;
    private uint clickSequence;
    private (int Epoch, int Session)? clientView;
    private bool requested;
    private float syncAt;
    private float clickAt;
    private int scene;
    private int epoch;

    private BodyScript? CaptureBody =>
        inputRequested && LogicTickService.IsLoadedMapEpoch(epoch, scene)
        && PlayerScript.player?.bodyScript is { isAlive: true } body && body != null
        && body.gameObject.scene.handle == scene ? body : null;

    internal bool CapturesInput => CaptureBody != null;

    private sealed class PeerView
    {
        internal readonly int Session;
        internal readonly Dictionary<int, uint> Sent = new();

        internal PeerView(int session) => Session = session;
    }

    private sealed class Element
    {
        internal readonly AdvancedHudAudience Audience;
        internal readonly AdvancedLogicValue Recipient;
        internal readonly AdvancedLogicHudStyle Style;
        internal readonly string Text;
        internal readonly float Progress;
        internal bool Visible = true;
        internal uint Revision;

        internal Element(AdvancedHudAudience audience, AdvancedLogicValue recipient, AdvancedLogicHudStyle style, string text, float progress)
        {
            Audience = audience;
            Recipient = recipient;
            Style = style;
            Text = text;
            Progress = progress;
        }

        internal bool CanShow(AdvancedLogicUnityWorld world, AdvancedLogicPlayerRef player) => Visible && Audience switch
        {
            AdvancedHudAudience.All => true,
            AdvancedHudAudience.Player => Recipient.Player is AdvancedLogicPlayerRef target && target.Equals(player),
            _ => world.IsHudTeam(player, Recipient.String)
        };
    }

    internal void Apply(AdvancedLogicUnityWorld world, AdvancedLogicNode node, AdvancedLogicValue recipient, AdvancedLogicValue value)
    {
        var id = node.HudId;
        elements.TryGetValue(id, out var shared);
        personal.TryGetValue(id, out var variants);
        var inputCapture = node.Operation is "OPEN UI" or "CLOSE UI";
        if (inputCapture || node.Operation is "CREATE" or "UPDATE")
        {
            var owner = node.HudAudience == AdvancedHudAudience.Player ? recipient.Player : null;
            if (node.HudAudience == AdvancedHudAudience.Player && (!owner.HasValue || !world.IsValid(recipient)))
                throw new InvalidOperationException("HUD requires a current player reference.");
            if (node.HudAudience == AdvancedHudAudience.Team && string.IsNullOrWhiteSpace(recipient.String))
                throw new InvalidOperationException("HUD requires a team name.");
            if (shared != null && (shared.Style.Kind == AdvancedHudKind.InputCapture) != inputCapture
                || variants != null && variants.Values.Any(element => (element.Style.Kind == AdvancedHudKind.InputCapture) != inputCapture))
                throw new InvalidOperationException("Use a separate HUD Element ID for Open UI and Close UI.");
            var existing = shared;
            AdvancedLogicPlayerRef? previousOwner = null;
            if (variants != null && owner is AdvancedLogicPlayerRef target && variants.TryGetValue(target, out var current))
            {
                existing = current;
                previousOwner = target;
            }
            if (inputCapture)
            {
                if (owner.HasValue ? shared != null : variants is { Count: > 0 })
                    throw new InvalidOperationException("Use the same HUD audience for Open UI and Close UI.");
                if (existing != null && (existing.Audience != node.HudAudience || node.HudAudience == AdvancedHudAudience.Team
                    && !string.Equals(existing.Recipient.String, recipient.String, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Use the same HUD audience for Open UI and Close UI.");
                if (node.Operation == "CLOSE UI")
                {
                    if (owner is AdvancedLogicPlayerRef playerToClose)
                    {
                        variants?.Remove(playerToClose);
                        if (variants is { Count: 0 }) personal.Remove(id);
                    }
                    else elements.Remove(id);
                    return;
                }
                if (existing != null)
                {
                    SetVisibility(existing, true);
                    return;
                }
            }
            if (node.Operation is "CREATE" or "OPEN UI")
            {
                if (existing != null || !owner.HasValue && variants is { Count: > 0 })
                    throw new InvalidOperationException("The HUD element already exists for this audience.");
                if (elements.Count + personal.Values.Sum(entries => entries.Count) >= MaxElements
                    || !hostIds.Contains(id) && hostIds.Count >= MaxIds)
                    throw new InvalidOperationException("HUD element limit reached.");
            }
            else if (existing == null)
            {
                if (variants is { Count: 1 })
                {
                    var variant = variants.First();
                    existing = variant.Value;
                    previousOwner = variant.Key;
                }
                else throw new InvalidOperationException("The HUD element does not exist for this audience.");
            }
            var style = inputCapture ? AdvancedLogicHudStyle.InputCapture : node.HudStyle;
            var text = style.Kind is AdvancedHudKind.ProgressBar or AdvancedHudKind.Panel or AdvancedHudKind.InputCapture ? "" : value.String;
            var progress = style.Kind == AdvancedHudKind.ProgressBar ? value.Number : 0;
            if (text.Length > AdvancedHudPacket.MaxTextLength || !(progress >= 0 && progress <= 1))
                throw new InvalidOperationException("HUD requires text up to 256 characters and progress from 0 to 1.");
            if (style.Kind == AdvancedHudKind.Image && !ValidImageId(text))
                throw new InvalidOperationException("Use a Unity resource ID for the HUD image.");
            if (existing != null && existing.Audience == node.HudAudience && existing.Recipient.Equals(recipient)
                && existing.Style.Equals(style) && existing.Text == text && existing.Progress == (float)progress) return;
            var next = new Element(node.HudAudience, recipient, style, text, (float)progress)
            {
                Visible = existing?.Visible ?? true,
                Revision = ++revision
            };
            if (previousOwner is AdvancedLogicPlayerRef previous) variants!.Remove(previous);
            if (owner is AdvancedLogicPlayerRef player)
            {
                if (shared != null) elements.Remove(id);
                if (variants == null) personal.Add(id, variants = new());
                variants[player] = next;
            }
            else elements[id] = next;
            if (variants is { Count: 0 }) personal.Remove(id);
        }
        else if (shared == null && variants is not { Count: > 0 })
            throw new InvalidOperationException("The HUD element does not exist.");
        else if (node.Operation == "DESTROY")
        {
            elements.Remove(id);
            personal.Remove(id);
        }
        else
        {
            var show = node.Operation == "SHOW";
            var changed = false;
            if (shared != null) changed = SetVisibility(shared, show);
            if (variants != null)
                foreach (var variant in variants.Values) changed |= SetVisibility(variant, show);
            if (!changed) return;
        }
        hostIds.Add(id);
    }

    private bool SetVisibility(Element element, bool visible)
    {
        if (element.Visible == visible) return false;
        element.Visible = visible;
        element.Revision = ++revision;
        return true;
    }

    private static bool ValidImageId(string path) => path.Length is > 0 and <= 128 && !path.Contains("..") &&
        path.All(ch => char.IsLetterOrDigit(ch) || ch is '/' or ' ' or '_' or '-' or '.');

    internal void Update(AdvancedLogicRuntime runtime)
    {
        scene = SceneManager.GetActiveScene().handle;
        epoch = MultiplayerSession.CurrentSceneEpoch;
        if (!LogicTickService.IsLoadedMapEpoch(epoch, scene)) return;
        var session = MultiplayerSession.LocalSessionSequence;
        var now = Time.unscaledTime;
        if (!LogicTickService.CanSimulate)
        {
            if (clientView != (epoch, session))
            {
                clientView = (epoch, session);
                visible.Clear();
                inputRequested = false;
                viewsDirty = true;
                received.Clear();
                images.Clear();
                requested = false;
                syncAt = 0;
            }
            if (!requested && now >= syncAt)
            {
                requested = MultiplayerSession.Send(new AdvancedHudPacket(epoch, session), MultiplayerSession.HostPeerId);
                syncAt = now + 1;
            }
            for (var index = 0; index < MaxIds && MultiplayerSession.TryTakeAdvancedHud(out _, out var packet); index++)
                if (!packet.IsRequest && packet.Epoch == epoch && packet.Session == session) Receive(packet);
            return;
        }

        for (var index = 0; index < 32 && MultiplayerSession.TryTakeAdvancedHud(out var peer, out var request); index++)
            if (request.IsRequest && request.Epoch == epoch && MultiplayerSession.CanReceivePeerState(peer, request.Session)
                && (!peers.TryGetValue(peer, out var existing) || existing.Session != request.Session))
                peers[peer] = new PeerView(request.Session);
        if (now < syncAt || runtime.GameWorld is not AdvancedLogicUnityWorld world) return;
        syncAt = now + 0.1f;
        foreach (var variants in personal.Values)
        {
            foreach (var owner in variants.Keys)
                if (!world.IsValidPlayer(owner)) departedOwners.Add(owner);
            foreach (var owner in departedOwners) variants.Remove(owner);
            departedOwners.Clear();
        }
        if (!HeadlessLobbyService.IsHeadlessMode
            && world.CapturePlayer(MultiplayerSession.LocalPeerId).Player is AdvancedLogicPlayerRef localPlayer)
            Synchronize(world, localPlayer, local, true);
        foreach (var peer in peers)
        {
            var target = world.CapturePlayer(peer.Key).Player;
            if (!target.HasValue || peer.Value.Session != target.Value.Session) departed.Add(peer.Key);
            else Synchronize(world, target.Value, peer.Value, false);
        }
        foreach (var peer in departed) peers.Remove(peer);
        departed.Clear();
    }

    private void Synchronize(AdvancedLogicUnityWorld world, AdvancedLogicPlayerRef target, PeerView view, bool isLocal)
    {
        foreach (var id in hostIds)
        {
            var element = FindElement(id, target);
            var displays = element != null && element.CanShow(world, target);
            var previouslySent = view.Sent.TryGetValue(id, out var seen);
            if (displays ? previouslySent && seen == element!.Revision : !previouslySent) continue;
            var packet = displays
                ? new AdvancedHudPacket(epoch, target.Session, id, ++revision, element!.Text, element.Progress, element.Style)
                : new AdvancedHudPacket(epoch, target.Session, id, ++revision);
            if (isLocal) Receive(packet);
            else if (!MultiplayerSession.Send(packet, target.Peer, targetSession: target.Session)) continue;
            if (displays) view.Sent[id] = element!.Revision;
            else view.Sent.Remove(id);
        }
    }

    private void Receive(AdvancedHudPacket packet)
    {
        var id = packet.Element;
        if (received.TryGetValue(id, out var current) ? current >= packet.Revision : received.Count >= MaxIds) return;
        received[id] = packet.Revision;
        viewsDirty = true;
        if (!packet.IsVisible) visible.Remove(id);
        else visible[id] = packet;
        inputRequested = visible.Values.Any(item => item.Style.Kind == AdvancedHudKind.InputCapture);
    }

    private Element? FindElement(int id, AdvancedLogicPlayerRef player) =>
        personal.TryGetValue(id, out var variants) && variants.TryGetValue(player, out var element) ? element
            : elements.TryGetValue(id, out element) ? element : null;

    internal bool CanClick(AdvancedLogicUnityWorld world, AdvancedLogicValue target, int id) =>
        target.Player is AdvancedLogicPlayerRef player && FindElement(id, player) is Element element
        && element.Style.Kind == AdvancedHudKind.Button && element.Style.Color.a > 0 && element.CanShow(world, player);

    internal void UpdateView(AdvancedLogicRuntime runtime, Transform owner)
    {
        var body = CaptureBody;
        if (body != capturedBody && body != null) AdvancedLogicOwnerModifiers.StopInput(body);
        capturedBody = body;
        var hasVisuals = visible.Values.Any(item => item.Style.Kind != AdvancedHudKind.InputCapture);
        var show = hasVisuals && !HeadlessLobbyService.IsHeadlessMode && LogicTickService.IsLoadedMapEpoch(epoch, scene);
        if (canvas != null) canvas.gameObject.SetActive(show);
        if (viewsDirty)
        {
            foreach (var id in views.Keys.Where(id => !visible.TryGetValue(id, out var item) || item.Style.Kind != views[id].Packet.Style.Kind).ToArray())
            {
                views[id].Rect.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(views[id].Rect.gameObject);
                views.Remove(id);
            }
            if (show) canvas ??= OverlayUi.Canvas(owner, "Map HUD", 110, true);
            foreach (var item in show ? visible.Values : Enumerable.Empty<AdvancedHudPacket>())
            {
                if (item.Style.Kind == AdvancedHudKind.InputCapture) continue;
                if (!views.TryGetValue(item.Element, out var view)) views.Add(item.Element, view = CreateView(runtime, canvas!, item));
                else if (item.Revision != view.Packet.Revision) ApplyView(view, item);
                view.Rect.SetAsLastSibling();
            }
        }
        if (!show)
        {
            if (!hasVisuals) viewsDirty = false;
            return;
        }
        var size = new Vector2Int(Screen.width, Screen.height);
        var layout = viewsDirty || displaySize != size;
        viewsDirty = false;
        displaySize = size;
        var interactive = (body != null || GameManager.main != null && GameManager.main.paused)
            && !MultiplayerHud.IsTyping && !MultiplayerLobbyUi.IsOpenInGame && !ArsenalMenu.IsOpen && !PaperNoteMenu.BlocksInput
            && !TeamSystem.BlocksPlayerInput && !GraffitiSystem.IsPickerOpen
            && PlayerScript.player?.bodyScript is { isAlive: true };
        foreach (var view in views.Values)
        {
            if (layout)
            {
                var scale = size.y / 1080f;
                var rect = GetRect(view.Packet.Style, scale);
                OverlayUi.Place(view.Rect, rect.x, rect.y, rect.width, rect.height);
                if (view.Text != null)
                {
                    var fontSize = Mathf.Max(8, Mathf.RoundToInt(view.Packet.Style.FontSize * scale));
                    view.Text.fontSizeMax = fontSize;
                    view.Text.fontSize = fontSize;
                }
            }
            if (view.Button != null)
            {
                var enabled = interactive && view.Packet.Style.Color.a > 0;
                if (enabled) OverlayUi.EnsureInput(owner);
                view.Button.interactable = enabled;
                view.Button.targetGraphic.raycastTarget = enabled;
            }
        }
    }

    private HudView CreateView(AdvancedLogicRuntime runtime, RectTransform parent, AdvancedHudPacket item)
    {
        var style = item.Style;
        var rect = OverlayUi.Rect(parent, $"HUD {item.Element}");
        var view = new HudView(rect, item);
        switch (style.Kind)
        {
            case AdvancedHudKind.Text:
                view.Text = OverlayUi.Text(rect, item.Text!, style.FontSize);
                break;
            case AdvancedHudKind.Image:
                view.Image = OverlayUi.Rect(rect, "Image").gameObject.AddComponent<RawImage>();
                view.Image.raycastTarget = false;
                view.Fit = view.Image.gameObject.AddComponent<AspectRatioFitter>();
                view.Fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                break;
            case AdvancedHudKind.ProgressBar:
                view.Fill = OverlayUi.Fill(rect, style.Color);
                var fill = OverlayUi.Rect(rect, "Progress");
                OverlayUi.Stretch(fill);
                view.Progress = OverlayUi.Fill(fill, style.Color);
                break;
            case AdvancedHudKind.Panel:
                view.Fill = OverlayUi.Fill(rect, style.Color);
                break;
            case AdvancedHudKind.Button:
                view.Button = OverlayUi.Button(rect, item.Text!, () => Click(runtime, item.Element), style.FontSize);
                view.Text = view.Button.GetComponentInChildren<TMPro.TMP_Text>();
                break;
        }
        rect.gameObject.AddComponent<RectMask2D>();
        if (view.Text != null)
        {
            OverlayUi.UseGameFont(view.Text);
            view.Text.richText = true;
            view.Text.enableAutoSizing = true;
            view.Text.fontSizeMin = 8;
            view.Text.overflowMode = TMPro.TextOverflowModes.Truncate;
        }
        ApplyView(view, item);
        return view;
    }

    private void ApplyView(HudView view, AdvancedHudPacket item)
    {
        view.Packet = item;
        Color color = item.Style.Color;
        if (view.Text != null)
        {
            view.Text.color = color;
            view.Text.text = item.Text;
        }
        if (view.Button != null) view.Button.image.color = color * new Color(0.25f, 0.26f, 0.30f, 0.96f);
        if (view.Image != null)
        {
            var texture = ReadImage(item.Text!);
            view.Image.enabled = texture != null;
            view.Image.texture = texture;
            view.Image.color = color;
            if (texture != null) view.Fit!.aspectRatio = (float)texture.width / texture.height;
        }
        if (view.Progress != null)
        {
            view.Progress.color = color;
            view.Progress.rectTransform.anchorMax = new Vector2(item.Progress, 1);
            color.a *= 0.24f;
        }
        if (view.Fill != null) view.Fill.color = color;
    }

    private Texture2D? ReadImage(string image)
    {
        if (!ValidImageId(image)) return null;
        if (images.TryGetValue(image, out var texture)) return texture;
        if (images.Count >= MaxIds) images.Clear();
        texture = Resources.Load<Texture2D>(image);
        images.Add(image, texture);
        return texture;
    }

    private static Rect GetRect(AdvancedLogicHudStyle style, float scale)
    {
        var width = style.Size.x * scale;
        var height = style.Size.y * scale;
        var anchor = (int)style.Anchor;
        return new Rect((Screen.width - width) * (anchor % 3) * 0.5f + style.Position.x * scale,
            (Screen.height - height) * (anchor / 3) * 0.5f + style.Position.y * scale, width, height);
    }

    private void Click(AdvancedLogicRuntime runtime, int id)
    {
        var now = Time.unscaledTime;
        if (now < clickAt) return;
        clickAt = now + 0.1f;
        if (LogicTickService.CanSimulate && runtime.GameWorld is AdvancedLogicUnityWorld world)
        {
            var player = world.CapturePlayer(MultiplayerSession.LocalPeerId);
            if (CanClick(world, player, id)) runtime.QueueHudClick(id, player);
        }
        else
        {
            var packet = new AdvancedInputPacket(epoch, MultiplayerSession.LocalSessionSequence, id, ++clickSequence,
                AdvancedInputMode.HudClick, 1);
            MultiplayerSession.Send(packet, MultiplayerSession.HostPeerId);
        }
    }
}
