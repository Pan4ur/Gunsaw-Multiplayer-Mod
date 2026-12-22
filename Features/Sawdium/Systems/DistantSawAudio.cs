using UnityEngine;

namespace GunsawMultiplayer.Sawdium;

internal sealed class DistantSawAudio : IDisposable
{
    private readonly List<Loop> loops = new();
    private readonly AudioListener listener;
    private int auditBucket;

    private sealed class Loop
    {
        public readonly AudioSource Source;
        public readonly AudioClip Clip;
        public readonly Transform Transform;
        public readonly int Frequency, Samples;
        public float WakeDistanceSquared;
        public int Cursor;
        public double PausedAt;
        public bool Suspended;

        public Loop(AudioSource source)
        {
            Source = source;
            Clip = source.clip;
            Transform = source.transform;
            Frequency = Clip.frequency;
            Samples = Clip.samples;
        }

        public void Resume()
        {
            if (!Suspended) return;
            Suspended = false;
            if (!Source || Source.enabled) return;
            bool autoplay = Source.playOnAwake;
            Source.playOnAwake = false;
            Source.enabled = true;
            Source.playOnAwake = autoplay;
            if (!Source.isActiveAndEnabled || Source.clip != Clip) return;
            double elapsed = Math.Max(0, AudioSettings.dspTime - PausedAt);
            Source.timeSamples = (int)((Cursor + (long)(elapsed * Frequency)) % Samples);
            Source.Play();
        }
    }

    private DistantSawAudio(AudioListener listener) => this.listener = listener;

    public static DistantSawAudio? Create()
    {
        var listeners = UnityEngine.Object.FindObjectsOfType<AudioListener>().Where(l => l.enabled).ToArray();
        if (listeners.Length != 1 || UnityEngine.Object.FindObjectsOfType<AudioReverbZone>().Length != 0) return null;
        var system = new DistantSawAudio(listeners[0]);
        foreach (var saw in UnityEngine.Object.FindObjectsOfType<SawScript>())
        {
            var s = saw.s1;
            if (!saw.doSawSound || !s || !s.isPlaying || !s.clip || s.clip != saw.idleSound ||
                s.clip.loadType != AudioClipLoadType.DecompressOnLoad || s.clip.loadState != AudioDataLoadState.Loaded ||
                s.clip.samples <= 0 || s.clip.frequency <= 0 || !Eligible(s)) continue;
            system.loops.Add(new Loop(s));
        }
        return system.loops.Count == 0 ? null : system;
    }

    private static bool Eligible(AudioSource s) => s.loop && s.pitch == 1 && s.dopplerLevel == 0 &&
        s.spatialBlend == 1 && s.rolloffMode == AudioRolloffMode.Linear && !s.spatialize && !s.ignoreListenerPause;

    public void Tick()
    {
        if (loops.Count == 0) return;
        if (!listener || !listener.isActiveAndEnabled)
        {
            Dispose();
            return;
        }
        var position = listener.transform.position;
        auditBucket = (auditBucket + 1) & 15;
        for (int i = loops.Count - 1; i >= 0; i--)
        {
            var loop = loops[i];
            if (!loop.Transform)
            {
                loops.RemoveAt(i);
                continue;
            }
            float distanceSquared = (loop.Transform.position - position).sqrMagnitude;
            if (loop.Suspended && (i & 15) != auditBucket && distanceSquared > loop.WakeDistanceSquared) continue;
            var source = loop.Source;
            if (!source || source.clip != loop.Clip || source.enabled == loop.Suspended || !loop.Transform.gameObject.activeInHierarchy)
            {
                loop.Resume();
                loops.RemoveAt(i);
                continue;
            }
            float maxDistance = source.maxDistance;
            float wakeDistance = maxDistance + 3f;
            loop.WakeDistanceSquared = wakeDistance * wakeDistance;
            float range = loop.Suspended ? wakeDistance : maxDistance + 6f;
            if (distanceSquared <= range * range || !Eligible(source))
            {
                loop.Resume();
                continue;
            }
            if (loop.Suspended || AudioListener.pause || !source.isPlaying) continue;
            loop.Cursor = source.timeSamples;
            loop.PausedAt = AudioSettings.dspTime;
            source.enabled = false;
            loop.Suspended = true;
        }
    }

    public void Dispose()
    {
        foreach (var loop in loops) loop.Resume();
        loops.Clear();
    }
}
