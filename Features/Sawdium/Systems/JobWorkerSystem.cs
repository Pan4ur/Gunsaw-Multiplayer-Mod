using Unity.Jobs.LowLevel.Unsafe;

namespace GunsawMultiplayer.Sawdium;

internal sealed class JobWorkerSystem : IDisposable
{
    private readonly int originalWorkers = JobsUtility.JobWorkerCount;
    private bool disposed;
    private int selected;
    public bool Parallel => selected != 0;

    public bool CanTrial => originalWorkers >= 4 && selected == 0 && JobsUtility.JobWorkerCount == 0;

    public bool Select(int workers)
    {
        if (disposed || JobsUtility.JobWorkerCount != selected || workers > originalWorkers)
            return false;
        JobsUtility.JobWorkerCount = workers;
        selected = workers;
        return true;
    }

    internal static bool Stable(float before, float after) =>
        Math.Max(before, after) <= Math.Min(before, after) * 1.05f;

    internal static bool Faster(float before, float trial, float after, float before95, float trial95, float after95) =>
        Stable(before, after) &&
        trial < Math.Min(before, after) * .95f && trial95 <= Math.Min(before95, after95);

    public JobWorkerSystem() => JobsUtility.JobWorkerCount = 0;

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        if (JobsUtility.JobWorkerCount == selected)
            JobsUtility.JobWorkerCount = originalWorkers;
    }
}
