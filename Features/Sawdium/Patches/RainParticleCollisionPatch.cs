using BepInEx.Logging;
using DigitalRuby.RainMaker;
using HarmonyLib;
using Unity.Collections;
using UnityEngine;

namespace GunsawMultiplayer.Sawdium;

[HarmonyPatch(typeof(RainScript2D))]
internal static class RainParticleCollisionPatch
{
    private static NativeArray<ParticleSystem.Particle> particles;

    public static bool Install(ManualLogSource logger)
    {
        try
        {
            SawdiumHarmony.Instance.PatchAll(typeof(RainParticleCollisionPatch));
            logger.LogInfo("[Rain particles] rain and mist use a shared native buffer; particle counts and collision rules retained.");
            return true;
        }
        catch (Exception exception)
        {
            logger.LogWarning($"[Rain particles] unavailable; game implementation retained: {exception}");
            Uninstall();
            return false;
        }
    }

    public static void Uninstall()
    {
        try
        {
            SawdiumHarmony.Unpatch(typeof(RainParticleCollisionPatch));
        }
        finally
        {
            if (particles.IsCreated)
                particles.Dispose();
        }
    }

    [HarmonyPatch("CheckForCollisionsRainParticles")]
    [HarmonyPrefix]
    private static bool CheckCollisionsPrefix(RainScript2D __instance)
    {
        ParticleSystem rain = __instance.RainFallParticleSystem;
        if (IsFrozen(rain))
            return false;
        bool checkCollisions = (int)__instance.CollisionMask != 0;
        bool emitExplosions = __instance.RainExplosionParticleSystem != null;
        if (!checkCollisions && !emitExplosions)
            return false;

        int capacity = __instance.particles.Length;
        EnsureCapacity(capacity);
        int count = rain.GetParticles(particles, capacity);
        if (count == 0)
            return false;

        Vector3 origin = rain.transform.position;
        float deltaTime = Time.deltaTime;
        bool changed = false;
        if (checkCollisions)
        {
            for (int index = 0; index < count; index++)
            {
                ParticleSystem.Particle particle = particles[index];
                Vector3 velocity = particle.velocity;
                float speed = velocity.magnitude;
                Vector3 direction = speed > 0.00001f ? velocity / speed : Vector3.zero;
                RaycastHit2D hit = Physics2D.Raycast(
                    particle.position + origin, direction, speed * deltaTime);
                Collider2D collider = hit.collider;
                if (collider == null || ((1 << collider.gameObject.layer) & (int)__instance.CollisionMask) == 0)
                    continue;

                float lifetime = __instance.CollisionLifeTimeRain == 0f
                    ? 0f
                    : Mathf.Min(particle.remainingLifetime, UnityEngine.Random.Range(
                        __instance.CollisionLifeTimeRain * 0.5f, __instance.CollisionLifeTimeRain * 2f));
                if (lifetime != particle.remainingLifetime)
                {
                    particle.remainingLifetime = lifetime;
                    particles[index] = particle;
                    changed = true;
                }
                changed |= count == capacity;
            }
        }

        if (emitExplosions)
        {
            for (int index = 0; index < count; index++)
            {
                ParticleSystem.Particle particle = particles[index];
                if (particle.remainingLifetime < 0.24f)
                {
                    Vector3 position = particle.position + origin;
                    __instance.EmitExplosion(ref position);
                }
            }
        }

        if (changed)
            rain.SetParticles(particles, count);
        return false;
    }

    [HarmonyPatch("CheckForCollisionsMistParticles")]
    [HarmonyPrefix]
    private static bool CheckMistPrefix(RainScript2D __instance)
    {
        ParticleSystem? mist = __instance.RainMistParticleSystem;
        int mask = __instance.CollisionMask;
        if (mist == null || mask == 0 || IsFrozen(mist) || mist.particleCount == 0)
            return false;
        int capacity = __instance.particles.Length;
        if (capacity == 0)
            return false;
        EnsureCapacity(capacity);
        int count = mist.GetParticles(particles, capacity);
        Vector3 origin = mist.transform.position;
        float deltaTime = Time.deltaTime;
        bool changed = false;
        for (int index = 0; index < count; index++)
        {
            ParticleSystem.Particle particle = particles[index];
            Vector3 velocity = particle.velocity;
            if (Physics2D.Raycast(particle.position + origin, velocity.normalized, velocity.magnitude * deltaTime, mask).collider == null)
                continue;
            particle.velocity *= __instance.RainMistCollisionMultiplier;
            particles[index] = particle;
            changed = true;
        }
        if (changed)
            mist.SetParticles(particles, count);
        return false;
    }

    private static void EnsureCapacity(int capacity)
    {
        if (particles.IsCreated && particles.Length >= capacity)
            return;
        if (particles.IsCreated)
            particles.Dispose();
        particles = new NativeArray<ParticleSystem.Particle>(
            capacity, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
    }

    private static bool IsFrozen(ParticleSystem? system) =>
        system != null && GameManager.main != null && GameManager.main.paused &&
        Time.timeScale < 0.0001f && !system.main.useUnscaledTime;
}
