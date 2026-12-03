using UnityEngine;

internal sealed partial class AdvancedLogicPresentation
{
    private readonly Dictionary<string, GameObject?> playerModelPrefabs = new(StringComparer.Ordinal);
    private readonly Dictionary<ushort, ClientPlayerModel> clientPlayerModels = new();

    private GameObject? FindPlayerModel(string name)
    {
        if (!playerModelPrefabs.TryGetValue(name, out var prefab))
            playerModelPrefabs[name] = prefab = WorldReplication.FindRuntimeCratePrefab(name);
        return prefab;
    }

    private void SetClientPlayerModel(ushort peer, string? name)
    {
        if (clientPlayerModels.TryGetValue(peer, out var previous))
        {
            previous.Dispose();
            clientPlayerModels.Remove(peer);
        }
        if (name == null || !WorldCratePrefabIds.IsVanilla(name)) return;
        var prefab = FindPlayerModel(name);
        if (prefab == null) return;
        var visual = new GameObject("Advanced Logic Player Model");
        visual.transform.SetParent(root, false);
        visual.SetActive(false);
        foreach (var renderer in prefab.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (renderer.sprite == null || !renderer.enabled) continue;
            var piece = new GameObject(renderer.name);
            piece.transform.SetParent(visual.transform, false);
            piece.transform.localPosition = prefab.transform.InverseTransformPoint(renderer.transform.position);
            piece.transform.localRotation = Quaternion.Inverse(prefab.transform.rotation) * renderer.transform.rotation;
            piece.transform.localScale = renderer.transform.lossyScale;
            var sprite = piece.AddComponent<SpriteRenderer>();
            sprite.sprite = renderer.sprite;
            sprite.color = renderer.color;
            sprite.flipX = renderer.flipX;
            sprite.flipY = renderer.flipY;
            sprite.sortingLayerID = renderer.sortingLayerID;
            sprite.sortingOrder = renderer.sortingOrder;
            sprite.sharedMaterial = renderer.sharedMaterial;
        }
        if (visual.transform.childCount == 0)
        {
            UnityEngine.Object.Destroy(visual);
            return;
        }
        if (MultiplayerSession.BlackoutEnabled) BlackoutRule.ApplyToObject(visual);
        clientPlayerModels.Add(peer, new ClientPlayerModel(visual));
    }

    private void UpdatePlayerModels(float now)
    {
        foreach (var player in clientPlayerModels)
        {
            var body = player.Key == MultiplayerSession.LocalPeerId ? PlayerScript.player?.bodyScript
                : NetworkAvatarManager.RemoteBodyForPeer(player.Key);
            player.Value.Update(body, now);
        }
    }

    private void ClearPlayerModels()
    {
        foreach (var model in clientPlayerModels.Values) model.Dispose();
        clientPlayerModels.Clear();
        playerModelPrefabs.Clear();
    }

    private sealed class ClientPlayerModel(GameObject visual)
    {
        private readonly Dictionary<Renderer, bool> hidden = new();
        private BodyScript? body;
        private float refreshAt;

        internal void Update(BodyScript? current, float now)
        {
            if (body != current)
            {
                RestoreRenderers();
                body = current;
                refreshAt = 0;
            }
            var visible = body != null && body.isAlive && body.gameObject.activeInHierarchy;
            if (visual.activeSelf != visible) visual.SetActive(visible);
            if (!visible || body == null) return;
            if (now >= refreshAt)
            {
                refreshAt = now + 0.5f;
                Hide(body.transform);
                if (body.tails != null)
                    foreach (var tail in body.tails)
                        if (tail != null) Hide(tail);
            }
            foreach (var renderer in hidden.Keys)
                if (renderer != null) renderer.forceRenderingOff = true;
            visual.transform.position = body.transform.position + Vector3.up * (PropHuntDisguise.FeetOffset(body) + 0.45f);
        }

        private void Hide(Transform target)
        {
            foreach (var renderer in target.GetComponentsInChildren<Renderer>(true))
                if (!hidden.ContainsKey(renderer)) hidden.Add(renderer, renderer.forceRenderingOff);
        }

        private void RestoreRenderers()
        {
            foreach (var entry in hidden)
                if (entry.Key != null) entry.Key.forceRenderingOff = entry.Value;
            hidden.Clear();
        }

        internal void Dispose()
        {
            RestoreRenderers();
            if (visual == null) return;
            visual.SetActive(false);
            UnityEngine.Object.Destroy(visual);
        }
    }
}
