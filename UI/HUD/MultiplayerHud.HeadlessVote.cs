using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed partial class MultiplayerHud
{
    private static readonly Color32 VoteAccent = new(245, 142, 48, 255);
    private HeadlessVoteStatus headlessVote;
    private int headlessVoteSession;
    private bool headlessVoteSubmitted;
    private double headlessVoteEndsAt;
    private RectTransform? headlessVoteCanvas;
    private MultiplayerLobbyUi.CyclingLabel voteProposal = null!;
    private TMP_Text voteCounts = null!;
    private RectTransform voteTimeBar = null!;
    private Button voteYes = null!, voteNo = null!;
    private int displayedVoteRevision;

    internal void ReceiveHeadlessVote(HeadlessVoteStatus status)
    {
        var session = MultiplayerSession.LocalSessionSequence;
        var sameSession = headlessVoteSession == session;
        if (sameSession && status.Revision <= headlessVote.Revision) return;

        var endsAt = Time.realtimeSinceStartupAsDouble + status.Milliseconds / 1000d;
        if (!sameSession || status.Id != headlessVote.Id)
        {
            headlessVoteSubmitted = false;
            displayedVoteRevision = 0;
        }
        else
            endsAt = Math.Min(endsAt, headlessVoteEndsAt);
        headlessVoteSession = session;
        headlessVoteEndsAt = endsAt;
        headlessVote = status;
    }

    internal static bool IsHeadlessVoteKeyReserved(KeyCode key) => (key is KeyCode.F5 or KeyCode.F6) &&
        Instance != null && Instance.HeadlessVoteVisible;

    internal static bool CapturesHeadlessVoteClick => Instance != null && Instance.CanCastHeadlessVote &&
        Instance.headlessVoteCanvas != null && Instance.headlessVoteCanvas.gameObject.activeSelf &&
        (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)Instance.voteYes.transform, Input.mousePosition) ||
         RectTransformUtility.RectangleContainsScreenPoint((RectTransform)Instance.voteNo.transform, Input.mousePosition));

    private bool HeadlessVoteVisible => headlessVote.Milliseconds > 0 &&
        headlessVoteSession == MultiplayerSession.LocalSessionSequence && MultiplayerSession.IsConnected &&
        Time.realtimeSinceStartupAsDouble < headlessVoteEndsAt;

    private bool CanCastHeadlessVote => HeadlessVoteVisible && !headlessVoteSubmitted;

    private void CastHeadlessVote(bool yes)
    {
        if (CanCastHeadlessVote && HeadlessLobbyService.Instance?.TrySendVote(headlessVote.Id, yes) == true)
            headlessVoteSubmitted = true;
    }

    private void UpdateHeadlessVoteUi()
    {
        var show = HeadlessVoteVisible;
        if (headlessVoteCanvas == null)
        {
            if (!show) return;
            CreateHeadlessVoteUi();
        }
        if (headlessVoteCanvas!.gameObject.activeSelf != show)
            headlessVoteCanvas.gameObject.SetActive(show);
        if (!show) return;

        OverlayUi.EnsureInput(transform);
        voteYes.interactable = voteNo.interactable = !headlessVoteSubmitted;
        if (displayedVoteRevision != headlessVote.Revision)
        {
            displayedVoteRevision = headlessVote.Revision;
            voteProposal.SetValue(headlessVote.Proposal, HeadlessVote.DurationSeconds - 4f);
            voteCounts.text = $"{headlessVote.Yes}/{headlessVote.Needed} YES  {headlessVote.No} NO";
        }
        var remaining = (float)(headlessVoteEndsAt - Time.realtimeSinceStartupAsDouble);
        voteTimeBar.anchorMax = new Vector2(Mathf.Clamp01(remaining / HeadlessVote.DurationSeconds), 1);
    }

    private void CreateHeadlessVoteUi()
    {
        headlessVoteCanvas = OverlayUi.Canvas(transform, "Headless vote", 450, true);
        var scaler = headlessVoteCanvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var panel = OverlayUi.Rect(headlessVoteCanvas, "Vote panel");
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(1, 0.5f);
        panel.anchoredPosition = new Vector2(-24, 0);
        panel.sizeDelta = new Vector2(368, 158);
        OverlayUi.Fill(panel, new Color32(24, 27, 33, 248));

        var proposal = VoteLabel(panel, "Proposal", 16, 10, 336, 46, 20, TextAlignmentOptions.Left);
        nativeUi.ApplyChatFont(proposal);
        proposal.fontStyle = FontStyles.Bold;
        proposal.enableWordWrapping = false;
        voteProposal = proposal.gameObject.AddComponent<MultiplayerLobbyUi.CyclingLabel>();
        voteCounts = VoteLabel(panel, "Counts", 16, 58, 336, 24, 15, TextAlignmentOptions.Left);

        voteYes = VoteButton(panel, "YES (F5)", 16, true);
        voteNo = VoteButton(panel, "NO (F6)", 188, false);

        var track = OverlayUi.Rect(panel, "Timer track");
        OverlayUi.Place(track, 16, 142, 336, 4);
        OverlayUi.Fill(track, new Color32(65, 69, 78, 255));
        voteTimeBar = OverlayUi.Rect(track, "Time remaining");
        OverlayUi.Stretch(voteTimeBar);
        OverlayUi.Fill(voteTimeBar, VoteAccent);
    }

    private static TMP_Text VoteLabel(RectTransform panel, string name, float x, float y, float width, float height,
        float size, TextAlignmentOptions alignment)
    {
        var rect = OverlayUi.Rect(panel, name);
        OverlayUi.Place(rect, x, y, width, height);
        var label = OverlayUi.Text(rect, "", size, alignment);
        OverlayUi.UseGameFont(label);
        return label;
    }

    private Button VoteButton(RectTransform panel, string label, float x, bool yes)
    {
        var rect = OverlayUi.Rect(panel, label);
        OverlayUi.Place(rect, x, 90, 164, 40);
        var button = OverlayUi.Button(rect, label, () => CastHeadlessVote(yes), 17);
        button.targetGraphic.color = VoteAccent;
        var text = button.GetComponentInChildren<TMP_Text>();
        OverlayUi.UseGameFont(text);
        text.fontStyle = FontStyles.Bold;
        var dark = new Color32(24, 27, 33, 255);
        if (yes) text.color = dark;
        else
        {
            var interior = OverlayUi.Rect(rect, "Interior");
            interior.SetAsFirstSibling();
            OverlayUi.Stretch(interior);
            interior.offsetMin = new Vector2(2, 2);
            interior.offsetMax = new Vector2(-2, -2);
            OverlayUi.Fill(interior, dark);
        }
        return button;
    }
}