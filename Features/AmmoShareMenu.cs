using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(-29999)]
internal sealed class AmmoShareMenu : MonoBehaviour
{
    private const float ShareRange = 2.4f;
    private static readonly int[,] amounts = { { 5, 10, 30, 60 }, { 5, 10, 30, 60 }, { 1, 5, 10, 15 }, { 1, 2, 3, 5 } };
    private static readonly Color accent = new Color32(242, 154, 100, 255);
    private static readonly Color normal = new Color(0.125f, 0.116f, 0.145f);
    private static readonly Color border = new Color(0.25f, 0.235f, 0.28f);
    private static AmmoShareMenu instance = null!;
    private readonly Dictionary<int, PendingShare> pending = new();
    private readonly Queue<(ushort Sender, PeerState Peer, AmmoSharePacket Packet)> incoming = new();
    private readonly Image[,] cards = new Image[4, 4];
    private readonly Outline[,] outlines = new Outline[4, 4];
    private readonly TMP_Text[,] labels = new TMP_Text[4, 4];
    private readonly TMP_Text[] reserves = new TMP_Text[4];
    private GameObject root = null!;
    private TMP_Text title = null!;
    private BodyScript donor = null!;
    private BodyScript targetBody = null!;
    private PeerState targetPeer = null!;
    private ushort targetId;
    private int epoch;
    private int session;
    private int nextId;
    private bool open;
    private int capturedFrame = -1;
    private Vector3 aimPosition;
    private CursorLockMode cursorLock;
    private bool cursorVisible;
    private BodyScript? highlightedBody;
    private int highlightedType;
    private float highlightUntil;

    private sealed class PendingShare(ushort target, PeerState peer, BodyScript donor, AmmoSharePacket packet)
    {
        internal readonly ushort Target = target;
        internal readonly PeerState Peer = peer;
        internal readonly BodyScript Donor = donor;
        internal readonly AmmoSharePacket Packet = packet;
    }

    internal static bool CapturesInput => instance && (instance.open || instance.capturedFrame == Time.frameCount);
    
    internal static bool HoldsAim(BodyScript body) => CapturesInput && instance.donor == body;
   
    internal static Vector3 AimMousePosition() => CapturesInput ? instance.aimPosition : PlayerEmotes.AimMousePosition();

    private void Awake() => instance = this;

    private static bool Available(BodyScript? body) => body != null && body.isAlive && !PropHuntSystem.IsProp(body);

    private static float DistanceSquared(BodyScript first, BodyScript second) =>
        ((Vector2)(first.transform.position - second.transform.position)).sqrMagnitude;

    private static bool InRange(BodyScript first, BodyScript second) => DistanceSquared(first, second) <= ShareRange * ShareRange;

    private static bool InputBlocked => !MultiplayerSession.IsInLobby || !Application.isFocused || Time.timeScale < 0.01f ||
        (GameManager.main && GameManager.main.paused) || MultiplayerLobbyUi.IsOpenInGame || MultiplayerHud.IsTyping ||
        (MultiplayerHud.Instance != null && MultiplayerHud.Instance.ChatOpen) || Controls.IsTextInputSelected ||
        PaperNoteMenu.BlocksInput || GraffitiSystem.IsPickerOpen || GraffitiSystem.IsPlacementPreview ||
        Input.GetKey(Controls.keys[Controls.GRAFFITI]) ||
        LocalPlayerReplication.IsSpectating || PropHuntSystem.BlocksInput || LogicTickService.HudCapturesInput ||
        TeamSystem.BlocksPlayerInput || ArsenalMenu.IsOpen || PlayerEmotes.CapturesMenuInput;

    private void Update()
    {
        var body = PlayerScript.player ? PlayerScript.player.bodyScript : null;
        if (session != MultiplayerSession.LocalSessionSequence || !MultiplayerSession.IsInLobby)
        {
            Close();
            pending.Clear();
            incoming.Clear();
            session = MultiplayerSession.LocalSessionSequence;
        }
        if (pending.Count > 0)
        {
            foreach (var item in pending.ToArray())
            {
                var transfer = item.Value;
                if (transfer.Packet.Epoch != MultiplayerSession.CurrentSceneEpoch || transfer.Donor != body || !Available(body) ||
                    !ReferenceEquals(MultiplayerSession.GetPeer(transfer.Target), transfer.Peer))
                    pending.Remove(item.Key);
            }
        }
        for (var remaining = incoming.Count; remaining > 0; remaining--)
        {
            var share = incoming.Dequeue();
            if (!ReferenceEquals(share.Peer, MultiplayerSession.GetPeer(share.Sender)) || share.Packet.Epoch != MultiplayerSession.CurrentSceneEpoch) 
                continue;
            
            if (!AcceptShare(share.Sender, share.Peer, share.Packet, body)) 
                incoming.Enqueue(share);
        }

        var key = Controls.keys[Controls.SHARE_AMMO];
        if (open && (InputBlocked || !Available(body) || body != donor || !TargetValid() || Input.GetKeyDown(KeyCode.Escape)))
          
            Close();
        if (!open && !InputBlocked && Available(body) && Input.GetKeyDown(key)) 
            Open(body);
        
        if (!open)
            return;

        capturedFrame = Time.frameCount;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        var choice = Refresh();
        
        if (!Input.GetKeyUp(key))
            return;
        
        if (choice.Amount > 0) 
            Transfer(choice.Column, choice.Amount);
        Close();
    }

    private bool TargetValid() => epoch == MultiplayerSession.CurrentSceneEpoch && Available(targetBody) &&
        ReferenceEquals(MultiplayerSession.GetPeer(targetId), targetPeer) &&
        NetworkAvatarManager.RemoteBodyForPeer(targetId) == targetBody;

    private void Open(BodyScript? body)
    {
        if (body == null) return;
        targetId = 0;
        var distance = ShareRange * ShareRange;
        foreach (var replica in NetworkAvatarManager.replicas.Values)
        {
            if (!replica || !Available(replica.remoteBody) || replica.remotePeer == null ||
                !ReferenceEquals(replica.remotePeer, MultiplayerSession.GetPeer(replica.remotePeerId))) continue;
            var candidate = DistanceSquared(replica.remoteBody, body);
            if (candidate > distance) continue;
            distance = candidate;
            targetId = replica.remotePeerId;
            targetBody = replica.remoteBody;
            targetPeer = replica.remotePeer;
        }
        if (targetId == 0) return;
        donor = body;
        epoch = MultiplayerSession.CurrentSceneEpoch;
        if (!root) Create();
        cursorLock = Cursor.lockState;
        cursorVisible = Cursor.visible;
        aimPosition = PlayerScript.player.crosshair ? PlayerScript.player.crosshair.position : Input.mousePosition;
        open = true;
        root.SetActive(true);
        Canvas.ForceUpdateCanvases();
    }

    private void Close()
    {
        if (!open) return;
        capturedFrame = Time.frameCount;
        open = false;
        root.SetActive(false);
        Cursor.lockState = cursorLock;
        Cursor.visible = cursorVisible;
    }

    private static int Reserve(BodyScript? body, int column)
    {
        var type = LobbyAmmoRules.GetAmmoType(column);
        return body != null && body.ammoAmount != null && type < body.ammoAmount.Count ? Mathf.Max(0, body.ammoAmount[type]) : 0;
    }

    private static void ChangeReserve(BodyScript body, int column, int difference)
    {
        if (difference == 0) return;
        var type = LobbyAmmoRules.GetAmmoType(column);
        body.ammoAmount ??= new List<int>();
        while (body.ammoAmount.Count <= type) body.ammoAmount.Add(0);
        body.ammoAmount[type] = Reserve(body, column) + difference;
        PlayerScript.player.BodyAmmoChanged();
        instance.highlightedBody = body;
        instance.highlightedType = type;
        instance.highlightUntil = Time.time + 3f;
    }

    private void Transfer(int column, int amount)
    {
        if (!TargetValid() || !InRange(donor, targetBody)) return;
        amount = Mathf.Min(amount, Reserve(donor, column));
        if (amount <= 0) return;
        var packet = new AmmoSharePacket(++nextId, epoch, (byte)column, amount, false);
        if (!Send(packet, targetId, targetPeer)) return;
        pending.Add(packet.Id, new PendingShare(targetId, targetPeer, donor, packet));
        ChangeReserve(donor, column, -amount);
    }

    private static bool Send(AmmoSharePacket packet, ushort peer, PeerState expected)
    {
        if (!MultiplayerSession.TryGetPeerSession(peer, out var connection, out var targetSession) || !ReferenceEquals(connection, expected)) return false;
        try { return MultiplayerSession.Send(packet, peer, true, targetSession); }
        catch (IOException) { return false; }
    }

    internal static void Receive(ushort sender, PeerState peer, AmmoSharePacket packet)
    {
        if (!instance || !MultiplayerSession.IsInLobby || packet.Epoch != MultiplayerSession.CurrentSceneEpoch) return;
        var body = PlayerScript.player ? PlayerScript.player.bodyScript : null;
        if (packet.Response)
        {
            if (!instance.pending.TryGetValue(packet.Id, out var transfer) || transfer.Target != sender ||
                !ReferenceEquals(transfer.Peer, peer) || transfer.Packet.Epoch != packet.Epoch ||
                transfer.Packet.Column != packet.Column || packet.Amount > transfer.Packet.Amount) return;
            instance.pending.Remove(packet.Id);
            if (body != null && body == transfer.Donor && Available(body) && packet.Amount < transfer.Packet.Amount)
                ChangeReserve(body, packet.Column, Mathf.Min(transfer.Packet.Amount - packet.Amount, int.MaxValue - Reserve(body, packet.Column)));
            return;
        }

        if (!AcceptShare(sender, peer, packet, body)) instance.incoming.Enqueue((sender, peer, packet));
    }

    private static bool AcceptShare(ushort sender, PeerState peer, AmmoSharePacket packet, BodyScript? body)
    {
        var remote = NetworkAvatarManager.RemoteBodyForPeer(sender);
        var accepted = body != null && Available(body) && Available(remote) && InRange(body, remote) && !LocalPlayerReplication.IsSpectating
            ? Mathf.Min(packet.Amount, int.MaxValue - Reserve(body, packet.Column)) : 0;
        if (!Send(new AmmoSharePacket(packet.Id, packet.Epoch, packet.Column, accepted, true), sender, peer)) return false;
        if (accepted > 0 && body != null) ChangeReserve(body, packet.Column, accepted);
        return true;
    }

    private (int Column, int Amount) Refresh()
    {
        title.text = "SHARE AMMO WITH " + targetPeer.Name + (InRange(donor, targetBody) ? "" : "? (OUT OF RANGE)");
        var choice = (Column: 0, Amount: 0);
        for (var column = 0; column < 4; column++)
        {
            var reserve = Reserve(donor, column);
            reserves[column].text = reserve.ToString();
            for (var row = 0; row < 4; row++)
            {
                var amount = amounts[column, row];
                var hovered = RectTransformUtility.RectangleContainsScreenPoint(cards[column, row].rectTransform, Input.mousePosition);
                labels[column, row].text = amount.ToString();
                labels[column, row].color = hovered ? accent : Color.white;
                cards[column, row].color = hovered ? new Color32(87, 48, 34, 255) : normal;
                outlines[column, row].effectColor = hovered ? accent : border;
                if (hovered) choice = (column, amount);
            }
        }
        return choice;
    }

    private void Create()
    {
        var canvas = OverlayUi.Canvas(transform, "Ammo share", short.MaxValue - 1);
        root = canvas.gameObject;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(900, 650);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        var panel = OverlayUi.Rect(canvas, "Ammo share panel");
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = Vector2.zero;
        panel.sizeDelta = new Vector2(520, 390);
        OverlayUi.Fill(panel, GraffitiSystem.PickerBackgroundColor);
        title = Label(panel, 12, 12, 496, 34, 20);
        title.overflowMode = TextOverflowModes.Ellipsis;
        var footer = Label(panel, 12, 348, 496, 28, 16);
        footer.text = "Hover over an amount and release to share";
        footer.color = new Color32(166, 175, 188, 255);
        for (var column = 0; column < 4; column++)
        {
            var x = 20 + column * 122;
            var iconRect = OverlayUi.Rect(panel, "Ammo icon");
            var iconOffset = column == 0 ? 0f : 2.8f;
            OverlayUi.Place(iconRect, x + 36 + iconOffset, 53, 44, 44);
            var icon = iconRect.gameObject.AddComponent<Image>();
            icon.raycastTarget = false;
            icon.preserveAspect = true;
            var type = LobbyAmmoRules.GetAmmoType(column);
            var sprites = PlayerScript.player.ammoImages;
            if (sprites != null && type < sprites.Length) icon.sprite = sprites[type];
            reserves[column] = Label(panel, x, 98, 116, 24, 16);
            reserves[column].color = new Color32(166, 175, 188, 255);
            for (var row = 0; row < 4; row++)
            {
                var rect = OverlayUi.Rect(panel, "Amount");
                OverlayUi.Place(rect, x, 132 + row * 53, 116, 46);
                cards[column, row] = OverlayUi.Fill(rect, normal);
                var outline = outlines[column, row] = rect.gameObject.AddComponent<Outline>();
                outline.effectDistance = new Vector2(1, -1);
                labels[column, row] = Label(rect, 0, 0, 116, 46, 22);
            }
        }
    }

    private static TMP_Text Label(Transform parent, float x, float y, float width, float height, float size)
    {
        var rect = OverlayUi.Rect(parent, "Label");
        OverlayUi.Place(rect, x, y, width, height);
        var text = OverlayUi.Text(rect, "", size);
        OverlayUi.UseGameFont(text);
        return text;
    }

    private void LateUpdate()
    {
        var player = PlayerScript.player;
        if (!MultiplayerSession.IsInLobby || !player || highlightedBody == null || player.bodyScript != highlightedBody ||
            !highlightedBody.isAlive || Time.time >= highlightUntil || player.ammoAmountImages == null)
        {
            highlightedBody = null;
            return;
        }
       
        var pulse = new Color(1f, 1f, 1f, Mathf.PingPong(Time.time * 2.35f, 1f));
        for (var index = 0; index < player.ammoAmountImages.Length; index++)
        {
            var image = player.ammoAmountImages[index];
            if (image != null)
                image.color = index == highlightedType ? pulse : Color.white;
        }
    }

    private void OnDisable() => Close();
}