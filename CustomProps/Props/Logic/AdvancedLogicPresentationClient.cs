using UnityEngine;

internal sealed partial class AdvancedLogicPresentation
{
    private readonly Dictionary<(AdvancedPresentationKind Kind, int Id), uint> clientVersions = new();
    private readonly Dictionary<(AdvancedPresentationKind Kind, int Id), uint> clientGenerations = new();
    private readonly Dictionary<(AdvancedPresentationKind Kind, int Id), ClientItem> clientItems = new();
    private readonly List<(AdvancedPresentationKind Kind, int Id)> finishedItems = new();
    private readonly Dictionary<byte, AudioClip?> audioClips = new();
    private readonly Dictionary<byte, GameObject?> effectPrefabs = new();
    private AdvancedPresentationPacket cameraState;
    private uint cameraRevision;
    private uint shakeRevision;
    private uint messageRevision;
    private AdvancedPresentationPacket messageState;
    private float messageDeadline;
    private ScreenMessageOverlay? messageOverlay;
    private float shakeStart;
    private float shakeEnd;
    private float shakeStrength;
    private Vector2 trackedPosition;
    private Camera? renderedCamera;
    private Vector3 normalPosition;
    private Vector3 projectedPosition;
    private float normalZoom;
    private float projectedZoom;
    private bool restorePosition;
    private bool restoreZoom;

    private sealed class ClientItem
    {
        internal readonly GameObject Object;
        internal readonly AudioSource? Audio;
        internal readonly float Expiration;

        internal ClientItem(GameObject gameObject, float expiration, AudioSource? audio = null)
        {
            Object = gameObject;
            Expiration = expiration;
            Audio = audio;
        }
    }

    private void Receive(AdvancedPresentationPacket packet)
    {
        if (HeadlessLobbyService.IsHeadlessMode) return;
        if (packet.Kind == AdvancedPresentationKind.Message)
        {
            if (packet.Revision <= messageRevision) return;
            messageRevision = packet.Revision;
            messageState = packet;
            messageDeadline = Time.unscaledTime + packet.A;
            return;
        }
        if (packet.Kind == AdvancedPresentationKind.Camera)
        {
            if (packet.Revision <= cameraRevision) return;
            cameraRevision = packet.Revision;
            if (!cameraState.IsActive || (packet.Flags & AdvancedPresentationPacket.Follow) == 0)
                trackedPosition = packet.Position;
            if (cameraState.Generation != packet.Generation && packet.Generation != 0)
            {
                if (shakeRevision <= packet.Generation)
                {
                    shakeRevision = packet.Generation;
                    shakeEnd = 0;
                }
                RestoreCamera();
            }
            cameraState = packet;
            return;
        }
        if (packet.Kind == AdvancedPresentationKind.Shake)
        {
            if (packet.Revision <= shakeRevision) return;
            shakeRevision = packet.Revision;
            shakeStart = Time.unscaledTime;
            shakeEnd = shakeStart + packet.B;
            shakeStrength = packet.A;
            return;
        }
        var key = (packet.Kind, packet.Id);
        if (clientVersions.TryGetValue(key, out var seen) ? packet.Revision <= seen : clientVersions.Count >= MaxIds) return;
        clientVersions[key] = packet.Revision;
        if (packet.Kind == AdvancedPresentationKind.PlayerModel)
        {
            SetClientPlayerModel((ushort)packet.Id, packet.IsActive ? packet.Text : null);
            return;
        }
        if (!packet.IsActive)
        {
            RemoveClientItem(key);
            return;
        }
        if (!clientGenerations.TryGetValue(key, out var previous) || previous != packet.Generation)
        {
            RemoveClientItem(key);
            clientGenerations[key] = packet.Generation;
            var item = packet.Kind == AdvancedPresentationKind.Sound ? StartAudio(packet) : StartEffect(packet);
            if (item != null) clientItems.Add(key, item);
        }
        else if (clientItems.TryGetValue(key, out var item) && item.Audio != null)
        {
            item.Audio.volume = packet.A;
            item.Audio.pitch = packet.B;
        }
    }

    private ClientItem? StartAudio(AdvancedPresentationPacket packet)
    {
        if (!audioClips.TryGetValue(packet.Asset, out var clip))
        {
            clip = Resources.Load<AudioClip>("Sounds/" + AdvancedPresentationPacket.SoundNames[packet.Asset - 1]);
            audioClips.Add(packet.Asset, clip);
        }
        if (clip == null) return null;
        var gameObject = new GameObject("Advanced Logic Sound", typeof(AudioSource));
        gameObject.transform.SetParent(root, false);
        gameObject.transform.position = new Vector3(packet.Position.x, packet.Position.y, Camera.main?.transform.position.z ?? 0);
        var source = gameObject.GetComponent<AudioSource>();
        source.clip = clip;
        source.playOnAwake = false;
        source.loop = (packet.Flags & AdvancedPresentationPacket.Loop) != 0;
        source.spatialBlend = (packet.Flags & AdvancedPresentationPacket.Spatial) != 0 ? 1 : 0;
        source.volume = packet.A;
        source.pitch = packet.B;
        source.dopplerLevel = 0;
        if (ResourceManager.main != null) source.outputAudioMixerGroup = ResourceManager.main.mixer;
        source.Play();
        return new ClientItem(gameObject, source.loop ? float.PositiveInfinity : Time.unscaledTime + 30, source);
    }

    private ClientItem? StartEffect(AdvancedPresentationPacket packet)
    {
        if (!effectPrefabs.TryGetValue(packet.Asset, out var prefab))
        {
            prefab = Resources.Load<GameObject>("Spawnables/" + AdvancedPresentationPacket.EffectNames[packet.Asset - 1]);
            if (prefab != null && prefab.GetComponentsInChildren<Component>(true)
                .Any(component => component is not (Transform or ParticleSystem or ParticleSystemRenderer)))
                prefab = null;
            effectPrefabs.Add(packet.Asset, prefab);
        }
        if (prefab == null) return null;
        var effect = UnityEngine.Object.Instantiate(prefab, packet.Position, Quaternion.identity, root);
        effect.name = "Advanced Logic Effect " + prefab.name;
        foreach (var particles in effect.GetComponentsInChildren<ParticleSystem>(true))
        {
            var collision = particles.collision;
            collision.enabled = false;
            var trigger = particles.trigger;
            trigger.enabled = false;
            var subEmitters = particles.subEmitters;
            subEmitters.enabled = false;
            particles.Play(false);
        }
        return new ClientItem(effect, Time.unscaledTime + packet.A);
    }

    private void PruneClient(float now)
    {
        if (messageDeadline > 0 && now >= messageDeadline)
        {
            messageOverlay?.Hide();
            messageState = default;
            messageDeadline = 0;
        }
        else if (messageState.Text != null && PlayerScript.player?.ammoText != null)
        {
            var rgba = messageState.Generation;
            (messageOverlay ??= new ScreenMessageOverlay()).Show(messageState.Text, 0.3f,
                color: new Color32((byte)rgba, (byte)(rgba >> 8), (byte)(rgba >> 16), (byte)(rgba >> 24)), richText: false);
            messageState = default;
        }
        foreach (var entry in clientItems)
            if (entry.Value.Object == null || now >= entry.Value.Expiration
                || entry.Value.Audio != null && !entry.Value.Audio.loop && !entry.Value.Audio.isPlaying && !AudioListener.pause)
                finishedItems.Add(entry.Key);
        foreach (var key in finishedItems) RemoveClientItem(key);
        finishedItems.Clear();
    }

    private void RemoveClientItem((AdvancedPresentationKind Kind, int Id) key)
    {
        if (!clientItems.TryGetValue(key, out var item)) return;
        clientItems.Remove(key);
        if (item.Object == null) return;
        item.Object.SetActive(false);
        UnityEngine.Object.Destroy(item.Object);
    }

    internal void RenderCamera(CameraFollow follow)
    {
        if (HeadlessLobbyService.IsHeadlessMode || cameraState.Flags == 0 && Time.unscaledTime >= shakeEnd
            || !LogicTickService.IsLoadedMapEpoch(epoch, scene) || follow != CameraFollow.cam) return;
        var camera = Camera.main;
        if (camera == null || !camera.orthographic || camera.gameObject.scene.handle != scene) return;
        RestoreCamera();
        renderedCamera = camera;
        normalPosition = camera.transform.position;
        normalZoom = camera.orthographicSize;
        var now = Time.unscaledTime;
        var shake = now < shakeEnd;
        restorePosition = cameraState.IsActive || shake;
        restoreZoom = (cameraState.Flags & AdvancedPresentationPacket.Zoom) != 0;
        if (restorePosition)
        {
            var position = normalPosition;
            if (cameraState.IsActive)
            {
                if ((cameraState.Flags & AdvancedPresentationPacket.Follow) != 0)
                    trackedPosition = Vector2.Lerp(trackedPosition, cameraState.Position, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 14));
                position.x = trackedPosition.x;
                position.y = trackedPosition.y;
            }
            if (shake)
            {
                var elapsed = now - shakeStart;
                var strength = shakeStrength * (shakeEnd - now) / (shakeEnd - shakeStart);
                position.x += Mathf.Sin(elapsed * 97) * strength;
                position.y += Mathf.Sin(elapsed * 131) * strength;
            }
            projectedPosition = position;
            camera.transform.position = projectedPosition;
        }
        if (restoreZoom)
        {
            projectedZoom = cameraState.A;
            camera.orthographicSize = projectedZoom;
        }
    }

    internal void RestoreCamera()
    {
        if (renderedCamera != null)
        {
            if (restorePosition && renderedCamera.transform.position == projectedPosition)
                renderedCamera.transform.position = normalPosition;
            if (restoreZoom && renderedCamera.orthographicSize == projectedZoom)
                renderedCamera.orthographicSize = normalZoom;
        }
        renderedCamera = null;
        restorePosition = restoreZoom = false;
    }

    internal void Dispose()
    {
        RestoreCamera();
        cameraState = default;
        cameraRevision = shakeRevision = 0;
        messageRevision = 0;
        messageState = default;
        messageDeadline = 0;
        messageOverlay?.Hide();
        shakeEnd = 0;
        foreach (var item in clientItems.Values)
            if (item.Object != null)
            {
                item.Object.SetActive(false);
                UnityEngine.Object.Destroy(item.Object);
            }
        clientItems.Clear();
        clientGenerations.Clear();
        clientVersions.Clear();
        audioClips.Clear();
        effectPrefabs.Clear();
        ClearPlayerModels();
    }
}
