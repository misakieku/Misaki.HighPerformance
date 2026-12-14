using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Misaki.HighPerformance.Jobs;

/// <summary>
/// The state of a job in its lifecycle.
/// </summary>
public enum JobState
{
    /// <summary>
    /// The job is in an invalid state, indicating an error or uninitialized state.
    /// </summary>
    Invalid = -1,
    /// <summary>
    /// The job has been created but not yet scheduled for execution.
    /// </summary>
    Created = 0,
    /// <summary>
    /// The job is scheduled and waiting to be executed.
    /// </summary>
    Scheduled = 1,
    /// <summary>
    /// The job is currently being executed.
    /// </summary>
    Running = 2,
    /// <summary>
    /// The job has completed execution.
    /// </summary>
    Completed = 3
}

/// <summary>
/// The priority level of a job.
/// </summary>
public enum JobPriority
{
    /// <summary>
    /// High priority. Which will have 50.0% chance to be picked when there are multiple jobs ready to run. This is useful for jobs that are on the critical path of the execution and we want to prioritize their completion.
    /// </summary>
    High = 0,
    /// <summary>
    /// Normal priority. Which will have 37.5% chance to be picked when there are multiple jobs ready to run.
    /// </summary>
    Normal = 1,
    /// <summary>
    /// Low priority. Which will have 12.5% chance to be picked when there are multiple jobs ready to run.
    /// </summary>
    Low = 2
}

public struct JobRanges
{
    public int batchSize;
    public int totalIteration;
    public int currentIndex;

    public static JobRanges Single => new JobRanges()
    {
        batchSize = 1,
        totalIteration = 1,
        currentIndex = 0,
    };

    public readonly int TotalBatches
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            var b = batchSize;
            return b <= 0 ? 0 : (totalIteration + b - 1) / b;
        }
    }
}

public unsafe ref struct CustomJobDesc<T>
{
    public required ref T data;
    public required delegate*<ref T, ref JobRanges, ref readonly JobExecutionContext, void> pExecutionFunc;
    public required delegate*<ref T, void> pFreeFunc;
    public JobRanges jobRanges;
    public JobPriority priority;
    public JobHandle parentJob;
}

[StructLayout(LayoutKind.Sequential, Pack = 8)]
internal unsafe struct JobInfo
{
    public ref struct DependentIterator
    {
        private readonly ReadOnlySpan<JobEdge> _edgePool;
        private int _currentEdgeIndex;
        private int _nextEdgeIndex;

        public DependentIterator(int firstDependentEdgeIndex, ReadOnlySpan<JobEdge> edgePool)
        {
            _edgePool = edgePool;
            _nextEdgeIndex = firstDependentEdgeIndex;
            _currentEdgeIndex = -1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool MoveNext()
        {
            if (_nextEdgeIndex == -1)
            {
                return false;
            }

            _currentEdgeIndex = _nextEdgeIndex;
            _nextEdgeIndex = _edgePool[_currentEdgeIndex].nextEdgeIndex;
            return true;
        }

        public readonly JobHandle Current
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _edgePool[_currentEdgeIndex].dependentJob;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Reset(ref JobInfo jobInfo)
        {
            _nextEdgeIndex = jobInfo.firstDependentEdgeIndex;
            _currentEdgeIndex = -1;
        }
    }

    public delegate*<int, int, ref JobRanges, ref readonly JobExecutionContext, void> pExecutionFunc;
    public delegate*<ref readonly JobInfo, void> pFreeFunc;

    public void* pCustomExecutionFunc;
    public void* pCustomFreeFunc;

#if MHP_ENABLE_PROFILING
    public string? jobTypeName;
#endif

    public int dataID;
    public int dataGeneration;

    public JobRanges jobRanges;
    public JobPriority priority;

    public int firstDependentEdgeIndex; // Index of the first dependent edge in the global edge list, -1 if no dependents
    public int firstUpstreamEdgeIndex; // Index of the first upstream dependency edge in the global edge list, -1 if no dependencies
    public long state; // [63..32: generation | 31..16: RC | 15..0: JobState]

    public int dependencyCount; // Numbers of jobs that this job depends on, when it reaches 0, the job can be executed
    public JobHandle parentJob; // Handle of parent job if this is an attached child job
    public int activeParallelSlotPlusOne; // 1-based slot index in JobScheduler._activeParallelJobs, 0 if unregistered

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly DependentIterator GetDependentIterator(ReadOnlySpan<JobEdge> edgePool)
    {
        return new DependentIterator(firstDependentEdgeIndex, edgePool);
    }
}

internal struct JobEdge
{
    public JobHandle dependentJob;
    public int nextEdgeIndex;
}

internal static class JobUtility
{
    // Lock-Free constants: State mask (bits 0..15), RC (bits 16..31), Generation (bits 32..63)
    public const long STATE_MASK = 0xFFFFL;
    public const long RC_ONE = 0x10000L;
    public const long RC_MASK = 0xFFFF_0000L;
    public const int RC_SHIFT = 16;
    public const int GEN_SHIFT = 32;

    public const long JOBSTATE_INVALID = (int)JobState.Invalid & STATE_MASK;
    public const long JOBSTATE_CREATED = (int)JobState.Created & STATE_MASK;
    public const long JOBSTATE_SCHEDULED = (int)JobState.Scheduled & STATE_MASK;
    public const long JOBSTATE_RUNNING = (int)JobState.Running & STATE_MASK;
    public const long JOBSTATE_COMPLETED = (int)JobState.Completed & STATE_MASK;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static JobState ReadState(ref JobInfo jobInfo)
    {
        var stateVal = Volatile.Read(ref jobInfo.state);
        return (JobState)(stateVal & STATE_MASK);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int ReadStateValue(ref JobInfo jobInfo)
    {
        var stateVal = Volatile.Read(ref jobInfo.state);
        return (int)(stateVal & STATE_MASK);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int GetStateValue(JobState state)
    {
        return (int)state & (int)STATE_MASK;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static JobState GetState(long value)
    {
        return (JobState)(value & STATE_MASK);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int GetGeneration(long stateValue)
    {
        return (int)(stateValue >> GEN_SHIFT);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int ReadRefCount(ref JobInfo jobInfo)
    {
        var stateVal = Volatile.Read(ref jobInfo.state);
        return (int)((stateVal & RC_MASK) >> RC_SHIFT);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int GetRefCount(long stateValue)
    {
        return (int)((stateValue & RC_MASK) >> RC_SHIFT);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int ReleaseRC(ref long jobState)
    {
        return (int)((Interlocked.Add(ref jobState, -RC_ONE) & RC_MASK) >> RC_SHIFT);
    }

    public static unsafe bool TryExecuteJob(JobScheduler jobScheduler, JobHandle handle, int callerThreadIndex)
    {
        ref var jobInfo = ref jobScheduler.GetJobInfoReference(handle, out var exist);
        if (!exist)
        {
            return false;
        }

        var rcSpin = new SpinWait();
        var rcAcquired = false;
        int rc;

        while (true)
        {
            jobScheduler.GetJobInfoReference(handle, out var currentExist);
            if (!currentExist)
            {
                return false;
            }

            var stateVal = Volatile.Read(ref jobInfo.state);
            if (GetGeneration(stateVal) != handle.Generation)
            {
                return false;
            }

            var state = GetState(stateVal);

            // We can't execute it if it's not ready or already done
            if (state == JobState.Created || state == JobState.Completed || state == JobState.Invalid)
            {
                return false;
            }

            // If it's single job and already running, we can't help it unless we restructure it.
            // But if it's a Parallel job, multiple threads CAN safely join the `Running` state if there are remaining batches.
            if (state == JobState.Running)
            {
                // If RC is 0, the body execution has already completed and the job is being torn down.
                if (GetRefCount(stateVal) == 0)
                {
                    return false;
                }

                var ranges = jobInfo.jobRanges;
                if (ranges.TotalBatches <= 1 || Volatile.Read(ref jobInfo.jobRanges.currentIndex) >= ranges.totalIteration)
                {
                    return false;
                }
            }

            var newState = stateVal + RC_ONE;
            if (state == JobState.Scheduled)
            {
                newState = (newState & ~STATE_MASK) | JOBSTATE_RUNNING;
            }

            if (Interlocked.CompareExchange(ref jobInfo.state, newState, stateVal) == stateVal)
            {
                jobScheduler.GetJobInfoReference(handle, out currentExist);
                if (!currentExist)
                {
                    if (ReleaseRC(ref jobInfo.state) == 0)
                    {
                        jobScheduler.MarkJobComplete(handle);
                    }
                    return false;
                }

                rcAcquired = true;
                break;
            }

            rcSpin.SpinOnce(-1);
        }

        if (!rcAcquired)
        {
            return false;
        }

        // Execute the work inline
        if (jobInfo.pExecutionFunc != null)
        {
#if MHP_ENABLE_PROFILING
            jobScheduler.BroadcastStateChange(callerThreadIndex, WorkerThreadState.Executing);
            jobScheduler.BroadcastBeginJob(callerThreadIndex, handle, jobInfo.parentJob, jobInfo.priority, jobInfo.jobTypeName);
#endif

            var ctx = new JobExecutionContext
            {
                ThreadIndex = callerThreadIndex,
                JobScheduler = jobScheduler,
                State = jobScheduler.State,
                SelfHandle = handle,
            };

            jobInfo.pExecutionFunc(jobInfo.dataID, jobInfo.dataGeneration, ref jobInfo.jobRanges, in ctx);

#if MHP_ENABLE_PROFILING
            jobScheduler.BroadcastEndJob(callerThreadIndex, handle);
            jobScheduler.BroadcastStateChange(callerThreadIndex, WorkerThread.IsWorkerThread ? WorkerThreadState.Spinning : WorkerThreadState.Idle);
#endif
        }

        rc = ReleaseRC(ref jobInfo.state);
        if (rc == 0)
        {
            jobScheduler.MarkJobComplete(handle);
        }

        return true;
    }
}

#if MHP_ENABLE_PROFILING
internal static class JobTypeMetadata<T>
{
    public static readonly string Name = typeof(T).Name;
}
#endif
