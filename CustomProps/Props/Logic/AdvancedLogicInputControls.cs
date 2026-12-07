using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed class AdvancedLogicInputControls
{
    private const float HeldInterval = 0.2f;
    private readonly Dictionary<AdvancedLogicNode, Binding> bindings = new();
    private readonly Dictionary<ushort, Sender> senders = new();
    private readonly List<ushort> expiredSenders = new();
    private uint sequence;
    private float pruneAt;

    private sealed class Binding
    {
        internal readonly AdvancedLogicNode Node;
        internal readonly AdvancedInputMode Mode;
        internal bool Down;
        internal int AxisValue;
        internal float NextHeld;

        internal Binding(AdvancedLogicNode node)
        {
            Node = node;
            Mode = (AdvancedInputMode)Enum.Parse(typeof(AdvancedInputMode), node.Operation, true);
        }
    }

    private sealed class Sender
    {
        internal readonly int Session;
        internal readonly Dictionary<(string Event, int Id), uint> Sequences = new();
        internal Sender(int session) => Session = session;
    }

    internal void Update(AdvancedLogicRuntime runtime, AdvancedLogicHud? hud)
    {
        var epoch = MultiplayerSession.CurrentSceneEpoch;
        var scene = SceneManager.GetActiveScene().handle;
        if (!LogicTickService.IsLoadedMapEpoch(epoch, scene)) return;
        var inputs = runtime.CustomInputs;
        var now = Time.unscaledTime;
        if (LogicTickService.CanSimulate && runtime.GameWorld is AdvancedLogicUnityWorld world)
        {
            for (var i = 0; i < 128 && MultiplayerSession.TryTakeAdvancedInput(out var sender, out var packet); i++)
                Receive(runtime, world, hud, sender, packet, epoch);
            if (now >= pruneAt)
            {
                pruneAt = now + 5;
                foreach (var sender in senders)
                    if (!MultiplayerSession.CanReceivePeerState(sender.Key, sender.Value.Session))
                        expiredSenders.Add(sender.Key);
                foreach (var peer in expiredSenders) senders.Remove(peer);
                expiredSenders.Clear();
            }
        }
        if (HeadlessLobbyService.IsHeadlessMode) return;

        var body = PlayerScript.player?.bodyScript;
        var playing = body != null && body.isAlive && body.gameObject.scene.handle == scene;
        var paused = GameManager.main != null && GameManager.main.paused;
        var allowed = playing && !paused && Application.isFocused && !MultiplayerHud.IsTyping && !Controls.IsTextInputSelected
            && AdvancedLogicOwnerModifiers.InputAllowed && !LogicTickService.HudCapturesInput;
        foreach (var node in inputs.Values)
        {
            var binding = GetBinding(node);
            var positive = allowed && !GameUses(node.InputKey) && Input.GetKey(node.InputKey);
            var negative = allowed && binding.Mode == AdvancedInputMode.Axis && !GameUses(node.NegativeInputKey) && Input.GetKey(node.NegativeInputKey);
            if (binding.Mode == AdvancedInputMode.Axis)
            {
                var axis = (positive ? 1 : 0) - (negative ? 1 : 0);
                if (axis != binding.AxisValue && playing && Publish(runtime, binding, epoch, axis))
                    binding.AxisValue = axis;
                continue;
            }

            var pressed = positive && Input.GetKeyDown(node.InputKey);
            if (binding.Mode == AdvancedInputMode.Pressed && pressed)
                Publish(runtime, binding, epoch, 1);
            if (binding.Mode == AdvancedInputMode.Released && binding.Down && !positive && allowed)
                Publish(runtime, binding, epoch, 0);
            if (binding.Mode == AdvancedInputMode.Held && (binding.Down || pressed) && positive && now >= binding.NextHeld)
            {
                binding.NextHeld = now + HeldInterval;
                Publish(runtime, binding, epoch, 1);
            }
            binding.Down = positive && (binding.Down || pressed);
        }
    }

    private bool Publish(AdvancedLogicRuntime runtime, Binding binding, int epoch, int value)
    {
        if (LogicTickService.CanSimulate && runtime.GameWorld is AdvancedLogicUnityWorld world)
        {
            runtime.QueueCustomInput(binding.Node.Operation, binding.Node.ActionId, value,
                world.CapturePlayer(MultiplayerSession.LocalPeerId));
            return true;
        }
        var packet = new AdvancedInputPacket(epoch, MultiplayerSession.LocalSessionSequence, binding.Node.ActionId,
            ++sequence, binding.Mode, value);
        return MultiplayerSession.Send(packet, MultiplayerSession.HostPeerId);
    }

    private void Receive(AdvancedLogicRuntime runtime, AdvancedLogicUnityWorld world, AdvancedLogicHud? hud, ushort peer,
        AdvancedInputPacket packet, int epoch)
    {
        var key = (packet.Event, packet.Action);
        if (packet.Epoch != epoch || (packet.Mode == AdvancedInputMode.HudClick
                ? hud == null : !runtime.CustomInputs.ContainsKey(key))
            || !MultiplayerSession.CanReceivePeerState(peer, packet.Session)) return;
        if (!senders.TryGetValue(peer, out var sender) || sender.Session != packet.Session)
            senders[peer] = sender = new Sender(packet.Session);
        if (sender.Sequences.TryGetValue(key, out var previous) && packet.Sequence <= previous) return;
        var player = world.CaptureInputPlayer(peer);
        if (!player.Player.HasValue || packet.Mode == AdvancedInputMode.HudClick && !hud!.CanClick(world, player, packet.Action)) return;
        sender.Sequences[key] = packet.Sequence;
        if (packet.Mode == AdvancedInputMode.HudClick) runtime.QueueHudClick(packet.Action, player);
        else runtime.QueueCustomInput(key.Event, key.Action, packet.Value, player);
    }

    private Binding GetBinding(AdvancedLogicNode node)
    {
        if (bindings.TryGetValue(node, out var binding)) return binding;
        binding = new Binding(node);
        bindings.Add(node, binding);
        return binding;
    }

    private static bool GameUses(KeyCode key) => MultiplayerHud.IsHeadlessVoteKeyReserved(key) || Array.IndexOf(Controls.keys, key) >= 0
        || PlayerScript.player != null && PlayerScript.player.keys != null && PlayerScript.player.keys.ContainsValue(key);
}
