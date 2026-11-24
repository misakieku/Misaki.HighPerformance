namespace Misaki.HighPerformance.Jobs;

/// <summary>
/// Defines callbacks for observing worker thread state transitions and job execution spans when MHP_ENABLE_PROFILING is defined.
/// </summary>
public interface IJobProfiler
{
    /// <summary>
    /// Invoked when a thread transitions between <see cref="WorkerThreadState"/> values.
    /// </summary>
    /// <param name="threadIndex">The 0-based index of the thread (0 for external helper thread, 1..N for workers).</param>
    /// <param name="state">The new state entered by the thread.</param>
    void OnWorkerStateChanged(int threadIndex, WorkerThreadState state);

    /// <summary>
    /// Invoked immediately before a thread begins executing a job slice.
    /// </summary>
    /// <param name="threadIndex">The 0-based index of the executing thread.</param>
    /// <param name="handle">The handle of the executing job.</param>
    /// <param name="parentHandle">The parent job handle if this is an attached child job, otherwise <see cref="JobHandle.Invalid"/>.</param>
    /// <param name="priority">The priority tier of the job.</param>
    /// <param name="jobTypeName">The cached type name of the job.</param>
    void OnBeginJob(int threadIndex, JobHandle handle, JobHandle parentHandle, JobPriority priority, string? jobTypeName);

    /// <summary>
    /// Invoked immediately after a thread finishes executing a job slice.
    /// </summary>
    /// <param name="threadIndex">The 0-based index of the executing thread.</param>
    /// <param name="handle">The handle of the executed job.</param>
    void OnEndJob(int threadIndex, JobHandle handle);
}
