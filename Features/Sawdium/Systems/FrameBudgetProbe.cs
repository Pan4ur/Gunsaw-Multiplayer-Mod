using BepInEx.Logging;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.Rendering;

namespace GunsawMultiplayer.Sawdium;

internal sealed partial class FrameBudgetProbe : IDisposable
{
    private const int SampleCount = 1024;
    private static readonly string[] Stages =
    {
        "FixedUpdate", "Physics2DFixedUpdate", "Physics2DLateUpdate",
        "ScriptRunBehaviourUpdate", "ScriptRunBehaviourLateUpdate", "PlayerUpdateCanvases",
        "UpdateAllRenderers", "UpdateAllSkinnedMeshes", "UpdateAudio",
        "FinishFrameRendering", "PresentAfterDraw", "WaitForLastPresentationAndUpdateTime",
        "Physics2DUpdate", "SRP events", "Empty bracket",
        "SRP camera", "SRP cull", "SRP renderer setup", "SRP renderer execute",
        "SRP submit", "2D lighting record", "URP postprocess record", "URP final blit record", "URP volumes",
        "camera before Cull", "camera rendering data", "camera setup/execute gap", "camera after Execute", "camera epilogue",
        "camera pre-Cull command buffer", "camera end command buffer"
    };
    private const int Srp = 13;
    private const int Empty = 14;
    private readonly ManualLogSource log;
    private readonly string scene;
    private readonly long[] starts = new long[Stages.Length];
    private readonly long[] elapsed = new long[Stages.Length];
    private readonly int[] depths = new int[Stages.Length];
    private readonly int[] calls = new int[Stages.Length];
    private readonly long[] totalCalls = new long[Stages.Length];
    private readonly bool[] found = new bool[Stages.Length];
    private readonly double[][] samples = new double[Stages.Length + 3][];
    private readonly FrameTiming[] timing = new FrameTiming[1];
    private readonly bool[] collections = new bool[SampleCount];
    private bool active, attached, pending, open, valid, focused, paused;
    private bool gpuEnabled = true;
    private int count, warmup = 64, dropped, focusedFrames, pausedFrames, gpuCount, emptyGpuQueries;
    private float readySince = -1, startedAt, frameTimeScale, minTimeScale = float.PositiveInfinity, maxTimeScale;
    private long begin, body;
    private int collectionAtBegin;
    private bool frameCollection;
    private ulong lastPresent, lastComplete;
    private double gpuTotal, timingApiTicks;
    public bool Completed { get; private set; }
    public bool NegligiblePresentationWait
    {
        get
        {
            if (count != SampleCount || focusedFrames != count || pausedFrames != 0 || totalCalls[11] != count)
                return false;
            var waits = samples[11];
            var intervals = samples[Stages.Length];
            double fraction = waits.Sum() / intervals.Sum();
            if (fraction < 0.01) return true;
            if (fraction >= 0.05) return false;
            int shortWaits = 0;
            for (int i = 0; i < count; ++i)
                if (waits[i] < intervals[i] * 0.01) shortWaits++;
            return shortWaits >= count * 3 / 4;
        }
    }

    public FrameBudgetProbe(ManualLogSource log, string scene)
    {
        this.log = log;
        this.scene = scene;
        for (int index = 0; index < samples.Length; index++)
            samples[index] = new double[SampleCount];
    }

    public void Tick(bool ready)
    {
        if (Completed)
            return;
        if (active)
        {
            if (count == SampleCount || Time.realtimeSinceStartup - startedAt >= 10f)
                Finish();
            return;
        }
        if (!ready)
        {
            readySince = -1;
            return;
        }
        if (readySince < 0)
            readySince = Time.realtimeSinceStartup;
        if (Time.realtimeSinceStartup - readySince < 2f)
            return;
        try
        {
            PlayerLoopSystem loop = Instrument(PlayerLoop.GetCurrentPlayerLoop());
            if (loop.subSystemList == null || !found[3] || !found[9])
                throw new InvalidOperationException("Required script/render PlayerLoop stages not found.");
            var systems = new List<PlayerLoopSystem>(loop.subSystemList.Length + 4)
            {
                Marker(BeginFrame)
            };
            systems.AddRange(loop.subSystemList);
            systems.Add(Marker(() => Enter(Empty)));
            systems.Add(Marker(() => Leave(Empty)));
            systems.Add(Marker(EndFrame));
            loop.subSystemList = systems.ToArray();
            InstallRenderHooks();
            RenderPipelineManager.beginFrameRendering += BeginSrp;
            RenderPipelineManager.endFrameRendering += EndSrp;
            attached = true;
            active = true;
            startedAt = Time.realtimeSinceStartup;
            PlayerLoop.SetPlayerLoop(loop);
            log.LogInfo($"[Frame budget] scene='{scene}'; observing {SampleCount} frames after warmup; settings unchanged. Do not benchmark FPS until complete.");
        }
        catch (Exception exception)
        {
            Dispose();
            Completed = true;
            log.LogWarning($"[Frame budget] unavailable; original loop retained: {exception}");
        }
    }

    private PlayerLoopSystem Instrument(PlayerLoopSystem system)
    {
        if (system.subSystemList == null)
            return system;
        var children = new List<PlayerLoopSystem>();
        foreach (PlayerLoopSystem child in system.subSystemList)
        {
            int index = child.type?.FullName?.StartsWith("UnityEngine.PlayerLoop.", StringComparison.Ordinal) == true
                ? Array.IndexOf(Stages, child.type.Name)
                : -1;
            if (index >= 0 && index < Srp)
            {
                found[index] = true;
                children.Add(Marker(() => Enter(index)));
            }
            children.Add(Instrument(child));
            if (index >= 0 && index < Srp)
                children.Add(Marker(() => Leave(index)));
        }
        system.subSystemList = children.ToArray();
        return system;
    }

    private static PlayerLoopSystem Marker(PlayerLoopSystem.UpdateFunction callback) => new()
    {
        type = typeof(FrameBudgetMarker),
        updateDelegate = callback
    };

    private void BeginFrame()
    {
        if (!active || count == SampleCount)
            return;
        long now = Stopwatch.GetTimestamp();
        if (pending && valid)
        {
            if (warmup > 0)
                warmup--;
            else
            {
                for (int index = 0; index < Stages.Length; index++)
                {
                    samples[index][count] = Milliseconds(elapsed[index]);
                    totalCalls[index] += calls[index];
                }
                samples[Stages.Length][count] = Milliseconds(now - begin);
                samples[Stages.Length + 1][count] = Milliseconds(body);
                samples[Stages.Length + 2][count] = Milliseconds(Math.Max(0, now - begin - body));
                focusedFrames += focused ? 1 : 0;
                pausedFrames += paused ? 1 : 0;
                minTimeScale = Math.Min(minTimeScale, frameTimeScale);
                maxTimeScale = Math.Max(maxTimeScale, frameTimeScale);
                collections[count] = frameCollection;
                count++;
            }
        }
        else if (open)
            dropped++;
        Array.Clear(elapsed, 0, elapsed.Length);
        Array.Clear(depths, 0, depths.Length);
        Array.Clear(calls, 0, calls.Length);
        pending = false;
        open = count < SampleCount;
        begin = now;
        collectionAtBegin = GC.CollectionCount(0);
    }

    private void EndFrame()
    {
        if (!active || !open || count == SampleCount)
            return;
        focused = Application.isFocused;
        paused = GameManager.main != null && GameManager.main.paused;
        frameTimeScale = Time.timeScale;
        ReadGpuTiming();
        frameCollection = GC.CollectionCount(0) != collectionAtBegin;
        valid = true;
        for (int index = 0; index < depths.Length; index++)
            valid &= depths[index] == 0;
        body = Stopwatch.GetTimestamp() - begin;
        pending = true;
    }

    private void Enter(int index)
    {
        if (active && open && depths[index]++ == 0)
            starts[index] = Stopwatch.GetTimestamp();
    }

    private void Leave(int index)
    {
        if (!active || !open || depths[index] == 0 || --depths[index] != 0)
            return;
        elapsed[index] += Stopwatch.GetTimestamp() - starts[index];
        calls[index]++;
    }

    private void BeginSrp(ScriptableRenderContext context, Camera[] cameras) => Enter(Srp);
    private void EndSrp(ScriptableRenderContext context, Camera[] cameras) => Leave(Srp);

    private void ReadGpuTiming()
    {
        if (!gpuEnabled)
            return;
        long before = Stopwatch.GetTimestamp();
        try
        {
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timing) > 0 &&
                (timing[0].cpuTimeFrameComplete > lastComplete || timing[0].cpuTimePresentCalled > lastPresent) &&
                timing[0].gpuFrameTime > 0 && !double.IsInfinity(timing[0].gpuFrameTime))
            {
                lastComplete = timing[0].cpuTimeFrameComplete;
                lastPresent = timing[0].cpuTimePresentCalled;
                emptyGpuQueries = 0;
                if (warmup == 0)
                {
                    gpuTotal += timing[0].gpuFrameTime;
                    gpuCount++;
                }
            }
            else if (++emptyGpuQueries >= 30)
                gpuEnabled = false;
        }
        catch (Exception exception)
        {
            gpuEnabled = false;
            log.LogWarning($"[Frame budget] native frame timing unavailable: {exception.Message}");
        }
        finally
        {
            if (warmup == 0)
                timingApiTicks += Stopwatch.GetTimestamp() - before;
        }
    }

    private static double Milliseconds(double ticks) => ticks * 1000.0 / Stopwatch.Frequency;

    private void Finish()
    {
        Dispose();
        Completed = true;
        if (count == 0)
        {
            log.LogWarning($"[Frame budget] no complete samples; scene='{scene}'; incomplete frames={dropped}. Markers removed.");
            return;
        }
        log.LogInfo($"[Frame budget] scene='{scene}'; frames={count}; interval {Summary(Stages.Length)}; loop body {Summary(Stages.Length + 1)}; outside loop {Summary(Stages.Length + 2)}; focused={focusedFrames}/{count}; paused={pausedFrames}/{count}; timeScale={minTimeScale:F3}..{maxTimeScale:F3}; incomplete={dropped}.");
        for (int index = 0; index < Stages.Length; index++)
            if (found[index] || totalCalls[index] > 0 || index == Empty)
                log.LogInfo($"[Frame budget] {Stages[index]}: {Summary(index)}; calls/frame={(double)totalCalls[index] / count:F3}.");
        if (totalCalls[15] == 0 || totalCalls[16] == 0 || totalCalls[19] == 0)
            log.LogWarning("[Frame budget] camera/cull/submit timing coverage incomplete; do not treat absent rows as zero render cost.");
        ReportSlowFrames();
        log.LogInfo(gpuCount > 0
            ? $"[Frame budget] native GPU mean={gpuTotal / gpuCount:F4} ms; fresh timings={gpuCount}. Values may lag CPU samples."
            : "[Frame budget] native GPU time unavailable; no GPU-bound conclusion from this capture.");
        log.LogInfo($"[Frame budget] complete; render hooks removed; markers removed from next PlayerLoop; native timing API overhead={Milliseconds(timingApiTicks) / count:F4} ms/frame. Rows overlap; do not add them. Submit includes deferred command execution and possible waits. FPS after this message is the benchmark.");
    }

    private void ReportSlowFrames()
    {
        double[] intervals = new double[count];
        Array.Copy(samples[Stages.Length], intervals, count);
        Array.Sort(intervals);
        double threshold = intervals[count / 2] * 2;
        int[] indices = { 16, 17, 18, 19, 24, 25, 26, 27, 28, 29, 30 };
        var sums = new double[indices.Length];
        int slow = 0, collected = 0, slowCollected = 0;
        for (int index = 0; index < count; index++)
        {
            collected += collections[index] ? 1 : 0;
            if (samples[Stages.Length][index] <= threshold)
                continue;
            slow++;
            slowCollected += collections[index] ? 1 : 0;
            for (int stage = 0; stage < sums.Length; stage++)
                sums[stage] += samples[indices[stage]][index];
        }
        log.LogInfo($"[Frame budget] slow frames >{threshold:F4} ms: {slow}/{count}; frames with a GC completion={collected}; slow frames with a GC completion={slowCollected}. Incremental GC slices can occur without completing a collection.");
        if (slow > 0)
        {
            log.LogInfo($"[Frame budget] mean within the same slow frames: cull={sums[0] / slow:F4} ms; setup={sums[1] / slow:F4} ms; execute/record={sums[2] / slow:F4} ms; submit={sums[3] / slow:F4} ms.");
            log.LogInfo($"[Frame budget] same slow frames camera gaps: before Cull={sums[4] / slow:F4} ms; rendering data={sums[5] / slow:F4} ms; setup/execute gap={sums[6] / slow:F4} ms; after Execute={sums[7] / slow:F4} ms; epilogue={sums[8] / slow:F4} ms. Nested command buffers pre/end={sums[9] / slow:F4}/{sums[10] / slow:F4} ms.");
        }
    }

    private string Summary(int index)
    {
        double[] values = new double[count];
        Array.Copy(samples[index], values, count);
        double sum = 0;
        foreach (double value in values)
            sum += value;
        Array.Sort(values);
        return $"mean={sum / count:F4} ms, p95={values[(int)Math.Ceiling(count * 0.95) - 1]:F4} ms";
    }

    public void Dispose()
    {
        active = false;
        open = false;
        Completed = true;
        try
        {
            UninstallRenderHooks();
        }
        finally
        {
            RemoveLoopMarkers();
        }
    }

    private void RemoveLoopMarkers()
    {
        if (!attached)
            return;
        RenderPipelineManager.beginFrameRendering -= BeginSrp;
        RenderPipelineManager.endFrameRendering -= EndSrp;
        attached = false;
        int removed = 0;
        PlayerLoopSystem loop = RemoveMarkers(PlayerLoop.GetCurrentPlayerLoop(), ref removed);
        if (removed > 0)
            PlayerLoop.SetPlayerLoop(loop);
    }

    private static PlayerLoopSystem RemoveMarkers(PlayerLoopSystem system, ref int removed)
    {
        if (system.subSystemList == null)
            return system;
        int before = removed;
        var children = new List<PlayerLoopSystem>();
        foreach (PlayerLoopSystem child in system.subSystemList)
        {
            if (child.type == typeof(FrameBudgetMarker))
                removed++;
            else
                children.Add(RemoveMarkers(child, ref removed));
        }
        if (removed != before)
            system.subSystemList = children.ToArray();
        return system;
    }

    private sealed class FrameBudgetMarker { }
}
