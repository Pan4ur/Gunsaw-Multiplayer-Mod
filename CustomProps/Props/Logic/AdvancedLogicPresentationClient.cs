using UnityEngine;
using UnityEngine.Experimental.Rendering.Universal;

internal sealed partial class AdvancedLogicPresentation
{
    private readonly Dictionary<(AdvancedPresentationKind Kind, int Id), uint> clientVersions = new();
    private readonly Dictionary<(AdvancedPresentationKind Kind, int Id), uint> clientGenerations = new();
    private readonly Dictionary<(AdvancedPresentationKind Kind, int Id), ClientItem> clientItems = new();
    private readonly List<(AdvancedPresentationKind Kind, int Id)> finishedItems = new();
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
    private PixelPerfectCamera? suspendedPixelPerfectCamera;
    private Vector3 normalPosition;
    private Vector3 projectedPosition;
    private float normalZoom;
    private float projectedZoom;
    private bool restorePosition;
    private bool restoreZoom;

    private CameraBlend positionBlend;
    private CameraBlend zoomBlend;
    private Camera? sampledCamera;
    private Vector2 cameraPosition;
    private Vector2 positionStart;
    private float cameraZoom;
    private float zoomStart;
    private bool hasCameraPosition;
    private bool hasCameraZoom;

    private struct CameraBlend
    {
        private CameraTransition transition;
        private uint newestRevision;
        private float started;
        internal bool Capture;

        internal void Receive(CameraTransition update, float now)
        {
            if (update.Revision == transition.Revision) return;
            if (update.Revision > newestRevision)
            {
                transition = update;
                newestRevision = update.Revision;
                started = now;
                Capture = true;
            }
            else
            {
                transition = default;
                Capture = false;
            }
        }

        internal float Progress(float now) => transition.Revision == 0 ? 1f : transition.Progress(now - started);
    }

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
            var now = Time.unscaledTime;
            positionBlend.Receive(packet.IsActive || sampledCamera != null && hasCameraPosition ? packet.PositionTransition : default, now);
            zoomBlend.Receive((packet.Flags & AdvancedPresentationPacket.Zoom) != 0 || sampledCamera != null && hasCameraZoom
                ? packet.ZoomTransition : default, now);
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
        var clip = AdvancedLogicSoundResources.Find(packet.AssetId);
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
        var prefab = AdvancedLogicEffectResources.Find(packet.AssetId);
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
        if (HeadlessLobbyService.IsHeadlessMode || !LogicTickService.IsLoadedMapEpoch(epoch, scene) || follow != CameraFollow.cam) return;
        var now = Time.unscaledTime;
        var shake = now < shakeEnd;
        var positionProgress = positionBlend.Progress(now);
        var zoomProgress = zoomBlend.Progress(now);
        var positionOverride = cameraState.IsActive || positionProgress < 1f;
        var zoomOverride = (cameraState.Flags & AdvancedPresentationPacket.Zoom) != 0 || zoomProgress < 1f;
        if (!zoomOverride) RestorePixelPerfectCamera();
        if (!positionOverride && !zoomOverride && !shake)
        {
            sampledCamera = null;
            return;
        }

        var camera = Camera.main;
        if (suspendedPixelPerfectCamera != null
            && (camera == null || suspendedPixelPerfectCamera.gameObject != camera.gameObject)) RestorePixelPerfectCamera();
        if (camera == null || !camera.orthographic || camera.gameObject.scene.handle != scene) return;
        RestoreCamera();
        renderedCamera = camera;
        normalPosition = camera.transform.position;
        normalZoom = camera.orthographicSize;
        if (zoomOverride && suspendedPixelPerfectCamera == null
            && camera.TryGetComponent<PixelPerfectCamera>(out var pixelPerfect) && pixelPerfect.enabled)
        {
            suspendedPixelPerfectCamera = pixelPerfect;
            pixelPerfect.enabled = false;
        }

        if (positionBlend.Capture)
        {
            positionStart = sampledCamera == camera && hasCameraPosition ? cameraPosition : (Vector2)normalPosition;
            positionBlend.Capture = false;
        }
        if (zoomBlend.Capture)
        {
            zoomStart = sampledCamera == camera && hasCameraZoom ? cameraZoom : normalZoom;
            zoomBlend.Capture = false;
        }

        if ((cameraState.Flags & AdvancedPresentationPacket.Follow) != 0)
            trackedPosition = Vector2.Lerp(trackedPosition, cameraState.Position, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 14));
        var position = cameraState.IsActive ? trackedPosition : (Vector2)normalPosition;
        var zoom = (cameraState.Flags & AdvancedPresentationPacket.Zoom) != 0 ? cameraState.A : normalZoom;
        cameraPosition = positionProgress < 1f ? Vector2.Lerp(positionStart, position, positionProgress) : position;
        cameraZoom = zoomProgress < 1f ? Mathf.Lerp(zoomStart, zoom, zoomProgress) : zoom;
        sampledCamera = camera;
        hasCameraPosition = positionOverride;
        hasCameraZoom = zoomOverride;

        restorePosition = positionOverride || shake;
        restoreZoom = zoomOverride;
        if (restorePosition)
        {
            position = cameraPosition;
            if (shake)
            {
                var elapsed = now - shakeStart;
                var strength = shakeStrength * (shakeEnd - now) / (shakeEnd - shakeStart);
                position.x += Mathf.Sin(elapsed * 97) * strength;
                position.y += Mathf.Sin(elapsed * 131) * strength;
            }
            projectedPosition = new Vector3(position.x, position.y, normalPosition.z);
            camera.transform.position = projectedPosition;
        }
        if (restoreZoom)
        {
            projectedZoom = cameraZoom;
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

    private void RestorePixelPerfectCamera()
    {
        if (suspendedPixelPerfectCamera != null) suspendedPixelPerfectCamera.enabled = true;
        suspendedPixelPerfectCamera = null;
    }

    internal void Dispose()
    {
        RestoreCamera();
        RestorePixelPerfectCamera();
        cameraState = default;
        positionBlend = zoomBlend = default;
        sampledCamera = null;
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
    }
}
