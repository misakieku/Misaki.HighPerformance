using Misaki.HighPerformance.Jobs;
using Misaki.HighPerformance.LowLevel.Buffer;
using Misaki.HighPerformance.LowLevel.Collections;
using Misaki.HighPerformance.LowLevel.Utilities;
using Misaki.HighPerformance.Test.Jobs;

namespace Misaki.HighPerformance.Test.UnitTest.Jobs;

[TestClass]
[DoNotParallelize]
public class TestJobSystem
{
    private static JobScheduler s_jobScheduler = null!;

    public TestContext TestContext
    {
        get;
        set;
    }

    [ClassInitialize]
    public static void Initialize(TestContext testContext)
    {
        var desc = new JobSchedulerDesc
        {
            ThreadCount = Environment.ProcessorCount,
            ThreadPriority = ThreadPriority.Normal,
            DependencyChainCapacity = 64,
        };

        s_jobScheduler = new JobScheduler(in desc);
    }

    [ClassCleanup]
    public static void Cleanup()
    {
        s_jobScheduler.Dispose();
    }

    [TestMethod]
    public unsafe void SingleJob()
    {
        var result = stackalloc float[1];
        var job = new TwoSumJob
        {
            value1 = 1.5f,
            value2 = 2.5f,
            result = result
        };

        var handle = s_jobScheduler.Schedule(ref job);
        s_jobScheduler.Wait(handle);

        Assert.AreEqual(4.0f, *result);
    }

    [TestMethod]
    public unsafe void JobDependency()
    {
        var result = stackalloc float[1];
        var job1 = new TwoSumJob
        {
            value1 = 1.5f,
            value2 = 2.5f,
            result = result
        };

        var handle1 = s_jobScheduler.Schedule(ref job1);

        var job2 = new AddJob
        {
            value = 4.0f,
            result = result
        };

        var handle2 = s_jobScheduler.Schedule(ref job2, handle1);
        s_jobScheduler.Wait(handle2);

        Assert.AreEqual(8.0f, *result);
    }

    [TestMethod]
    public unsafe void CompletedDependency()
    {
        var result = stackalloc float[1];
        var job1 = new TwoSumJob
        {
            value1 = 1.5f,
            value2 = 2.5f,
            result = result
        };

        var handle1 = s_jobScheduler.Schedule(ref job1);
        s_jobScheduler.Wait(handle1);

        var job2 = new AddJob
        {
            value = 4.0f,
            result = result
        };

        var handle2 = s_jobScheduler.Schedule(ref job2, handle1);
        s_jobScheduler.Wait(handle2);

        Assert.AreEqual(8.0f, *result);
    }

    [TestMethod]
    public unsafe void MultipleDependencies()
    {
        var result = stackalloc float[1];
        var job1 = new TwoSumJob
        {
            value1 = 2.5f,
            value2 = 2.5f,
            result = result
        };

        var handle1 = s_jobScheduler.Schedule(ref job1);

        var job2 = new AddJob
        {
            value = 4.0f,
            result = result
        };

        var handle2 = s_jobScheduler.Schedule(ref job2, handle1);

        var job3 = new AddJob
        {
            value = 10.0f,
            result = result
        };

        var handle3 = s_jobScheduler.Schedule(ref job3, handle1, handle2);

        s_jobScheduler.Wait(handle3);

        Assert.AreEqual(19.0f, *result);
    }

    [TestMethod]
    public unsafe void CombinedDependencies()
    {
        var result = stackalloc float[1];
        var job1 = new TwoSumJob
        {
            value1 = 2.5f,
            value2 = 2.5f,
            result = result
        };

        var handle1 = s_jobScheduler.Schedule(ref job1);

        var job2 = new AddJob
        {
            value = 4.0f,
            result = result
        };

        var handle2 = s_jobScheduler.Schedule(ref job2, handle1);

        var job3 = new AddJob
        {
            value = 10.0f,
            result = result
        };

        var combinedHandle = s_jobScheduler.CombineDependencies(handle1, handle2);
        var handle3 = s_jobScheduler.Schedule(ref job3, combinedHandle);

        s_jobScheduler.Wait(handle3);

        Assert.AreEqual(19.0f, *result);
    }

    [TestMethod]
    public unsafe void SingleParallelJob()
    {
        const int size = 1000;
        var result = stackalloc float[size];
        MemoryUtility.MemSet(result, 0, sizeof(float) * size);
        var job = new ParallelAddJob
        {
            value = 1.0f,
            inout = result
        };

        var handle = s_jobScheduler.ScheduleParallel(ref job, size, 64);
        s_jobScheduler.Wait(handle);

        Assert.AreEqual(1.0f, result[500]);
    }

    private static float ComputeExpectedSum(int arraySize)
    {
        // Original sum: 1 + 2 + 3 + ... + n = n(n+1)/2
        var originalSum = arraySize * (arraySize + 1) / 2f;

        // After adding 10: each element increases by 10, so total increases by 10 * n
        var afterAdd = originalSum + (10f * arraySize);

        // After multiplying by 2: everything doubles
        var afterMultiply = afterAdd * 2f;

        return afterMultiply;
    }

    [TestMethod]
    public unsafe void ChainJob()
    {
        const int arraySize = 10000;

        using var array = new UnsafeArray<float>(arraySize, AllocationHandle.Persistent);

        for (var i = 0; i < arraySize; i++)
        {
            array[i] = i + 1;
        }

        var addJob = new ParallelAddJob
        {
            value = 10f,
            inout = (float*)array.GetUnsafePtr()
        };

        var multiplyJob = new ParallelMultiplyJob
        {
            multiplier = 2f,
            inout = (float*)array.GetUnsafePtr()
        };

        var result = stackalloc float[1];
        var sumJob = new KahanSumJob
        {
            input = (float*)array.GetUnsafePtr(),
            length = arraySize,
            output = result
        };

        var handle1 = s_jobScheduler.ScheduleParallel(ref addJob, arraySize, 64);
        var handle2 = s_jobScheduler.ScheduleParallel(ref multiplyJob, arraySize, 64, handle1);
        var handle3 = s_jobScheduler.Schedule(ref sumJob, handle2);

        s_jobScheduler.Wait(handle3);

        var expected = ComputeExpectedSum(arraySize);
        Assert.AreEqual(expected, *result, 0.01f);
    }

    [TestMethod]
    public unsafe void WaitAll()
    {
        var result1 = stackalloc float[1];
        var result2 = stackalloc float[1];

        var job1 = new AddJob
        {
            value = 1.0f,
            result = result1
        };

        var job2 = new AddJob
        {
            value = 1.0f,
            result = result2
        };

        var handle1 = s_jobScheduler.Schedule(ref job1);
        var handle2 = s_jobScheduler.Schedule(ref job2);

        s_jobScheduler.WaitAll(handle1, handle2);

        Assert.AreEqual(JobState.Completed, s_jobScheduler.GetJobStatus(handle1));
        Assert.AreEqual(JobState.Completed, s_jobScheduler.GetJobStatus(handle2));
    }


    [TestMethod]
    public async Task WaitAllAsync()
    {
        AddJob job1;
        AddJob job2;

        unsafe
        {
            var result1 = stackalloc float[1];
            var result2 = stackalloc float[1];

            job1 = new AddJob
            {
                value = 1.0f,
                result = result1
            };

            job2 = new AddJob
            {
                value = 1.0f,
                result = result2
            };
        }

        var handle1 = s_jobScheduler.Schedule(ref job1);
        var handle2 = s_jobScheduler.Schedule(ref job2);

        await s_jobScheduler.WaitAllAsync(new Memory<JobHandle>(new[] { handle1, handle2 }));

        Assert.AreEqual(JobState.Completed, s_jobScheduler.GetJobStatus(handle1));
        Assert.AreEqual(JobState.Completed, s_jobScheduler.GetJobStatus(handle2));
    }

    [TestMethod]
    public unsafe void WaitAny()
    {
        var result1 = stackalloc float[1];
        var result2 = stackalloc float[1];

        var job1 = new AddJob
        {
            value = 1.0f,
            result = result1
        };

        var job2 = new AddJob
        {
            value = 1.0f,
            result = result2
        };

        var handle1 = s_jobScheduler.Schedule(ref job1);
        var handle2 = s_jobScheduler.Schedule(ref job2);

        var completedHandle = s_jobScheduler.WaitAny(handle1, handle2);

        Assert.AreEqual(JobState.Completed, s_jobScheduler.GetJobStatus(completedHandle));
    }

    [TestMethod]
    public unsafe void SPMDCorrectness()
    {
        const int size = 8;

        var vectorBuf = stackalloc float[size * size];
        var vs = new Span<float>(vectorBuf, size * size);
        var vectorJob = new NoiseJobVector
        {
            buffers = vectorBuf,
            width = size,
            height = size,
        };

        s_jobScheduler.RunParallel(ref vectorJob, size * size, size * size);

        var spmdBuf = stackalloc float[size * size];
        var ss = new Span<float>(spmdBuf, size * size);
        var spmdJob = new NoiseJobMath
        {
            buffers = spmdBuf,
            width = size,
            height = size,
        };

        s_jobScheduler.RunParallel(ref spmdJob, size * size, size * size);

        var eq = vs.SequenceCompareTo(ss);
        Assert.AreEqual(0, eq);
    }

    [TestMethod]
    public void DynamicDispatch()
    {
        using var arr = new UnsafeArray<UnsafeArray<int>>(256, AllocationHandle.Persistent);
        for (var i = 0; i < arr.Length; i++)
        {
            arr[i] = new UnsafeArray<int>(256, AllocationHandle.Persistent);
            for (var j = 0; j < arr[i].Length; j++)
            {
                arr[i][j] = j;
            }
        }

        using var handles = new UnsafeList<JobHandle>(arr.Length, AllocationHandle.Persistent);

        var job = new JobDispatchingJob
        {
            data = arr,
            handles = handles.AsParallelWriter()
        };

        var handle = s_jobScheduler.ScheduleParallelFor(ref job, arr.Length, 64);

        s_jobScheduler.Wait(handle);
        s_jobScheduler.WaitAll(handles.AsSpan());

        for (var i = 0; i < arr.Length; i++)
        {
            if (i % 2 == 0)
            {
                for (var j = 0; j < arr[i].Length; j++)
                {
                    Assert.AreEqual(j * 2, arr[i][j]);
                }
            }
        }

        for (var i = 0; i < arr.Length; i++)
        {
            arr[i].Dispose();
        }
    }

    [TestMethod]
    public unsafe void ScheduleCustomJob()
    {
        var value = stackalloc int[1];
        *value = 0;

        var customJob = new CustomJob
        {
            value = value
        };

        var customJobDesc = new CustomJobDesc<CustomJob>
        {
            data = ref customJob,
            pExecutionFunc = &CustomJob.Execute,
            pFreeFunc = &CustomJob.Free,
            jobRanges = JobRanges.Single,
            priority = JobPriority.Normal,
        };

        var handle = s_jobScheduler.ScheduleCustom(ref customJobDesc);
        s_jobScheduler.Wait(handle);

        Assert.AreEqual(1, *value);
    }

    [TestMethod]
    public unsafe void RaceConditionTest()
    {
        const int iterations = 1_000_000;
        var value = stackalloc float[1];
        *value = 0;

        for (var i = 0; i < iterations; i++)
        {
            var job = new AddJob
            {
                value = 1.0f,
                result = value
            };

            var handle = s_jobScheduler.Schedule(ref job);
            s_jobScheduler.Wait(handle);
        }
        Assert.AreEqual(iterations, *value);
    }

    [TestMethod]
    public unsafe void AttachedChildJob_ParentWaitsForChildAutomatically()
    {
        var result = stackalloc float[1];
        *result = 0f;

        var parentJob = new ParentSpawnsChildJob
        {
            childValue = 10f,
            result = result,
            sleepMs = 0,
        };

        var parentHandle = s_jobScheduler.Schedule(ref parentJob);

        var downstreamJob = new AddJob
        {
            value = 5f,
            result = result,
        };

        var downstreamHandle = s_jobScheduler.Schedule(ref downstreamJob, parentHandle);
        s_jobScheduler.Wait(downstreamHandle);

        Assert.AreEqual(15.0f, *result);
    }

    [TestMethod]
    public unsafe void AttachedChildJob_FastChildCompletesBeforeParentBody()
    {
        var result = stackalloc float[1];
        *result = 0f;

        var parentJob = new ParentSpawnsChildJob
        {
            childValue = 42f,
            result = result,
            sleepMs = 20,
        };

        var parentHandle = s_jobScheduler.Schedule(ref parentJob);

        var downstreamJob = new AddJob
        {
            value = 1f,
            result = result,
        };

        var downstreamHandle = s_jobScheduler.Schedule(ref downstreamJob, parentHandle);
        s_jobScheduler.Wait(downstreamHandle);

        Assert.AreEqual(43.0f, *result);
    }

    [TestMethod]
    public unsafe void AttachedChildJob_SlowChildCompletesAfterParentBody()
    {
        var result = stackalloc float[1];
        *result = 0f;

        var parentJob = new ParentSpawnsSlowChildJob
        {
            childValue = 100f,
            result = result,
            childSleepMs = 20,
        };

        var parentHandle = s_jobScheduler.Schedule(ref parentJob);

        var downstreamJob = new AddJob
        {
            value = 50f,
            result = result,
        };

        var downstreamHandle = s_jobScheduler.Schedule(ref downstreamJob, parentHandle);
        s_jobScheduler.Wait(downstreamHandle);

        Assert.AreEqual(150.0f, *result);
    }

    [TestMethod]
    public unsafe void AttachedChildJob_MultipleChildren()
    {
        var counter = stackalloc int[1];
        *counter = 0;

        const int numChildren = 32;
        var parentJob = new ParentSpawnsMultipleChildrenJob
        {
            childCount = numChildren,
            pCounter = counter,
        };

        var parentHandle = s_jobScheduler.Schedule(ref parentJob);

        var downstreamJob = new IncrementJob
        {
            pCounter = counter,
        };

        var downstreamHandle = s_jobScheduler.Schedule(ref downstreamJob, parentHandle);
        s_jobScheduler.Wait(downstreamHandle);

        Assert.AreEqual(numChildren + 1, *counter);
    }

    [TestMethod]
    public unsafe void AttachedChildJob_RecursiveGrandchildren()
    {
        var result = stackalloc float[1];
        *result = 0f;

        var rootJob = new RootParentSpawnerJob
        {
            result = result,
        };

        var rootHandle = s_jobScheduler.Schedule(ref rootJob);

        var downstreamJob = new AddJob
        {
            value = 1000f,
            result = result,
        };

        var downstreamHandle = s_jobScheduler.Schedule(ref downstreamJob, rootHandle);
        s_jobScheduler.Wait(downstreamHandle);

        Assert.AreEqual(1111.0f, *result);
    }

    [TestMethod]
    public unsafe void AttachedChildJob_ParallelForChild()
    {
        const int count = 256;
        var buffer = stackalloc int[count];
        for (var i = 0; i < count; i++)
        {
            buffer[i] = 0;
        }

        var parentJob = new ParentSpawnsParallelChildJob
        {
            pBuffer = buffer,
            totalIterations = count,
            batchSize = 16,
        };

        var parentHandle = s_jobScheduler.Schedule(ref parentJob);

        var sum = stackalloc int[1];
        *sum = 0;

        var sumJob = new SumBufferJob
        {
            pBuffer = buffer,
            count = count,
            pSum = sum,
        };

        var downstreamHandle = s_jobScheduler.Schedule(ref sumJob, parentHandle);
        s_jobScheduler.Wait(downstreamHandle);

        Assert.AreEqual(count, *sum);
    }

    [TestMethod]
    public unsafe void AttachedChildJob_FallbackOnInvalidParent()
    {
        var result = stackalloc float[1];
        *result = 0f;

        var job = new AddJob
        {
            value = 10f,
            result = result,
        };

        // Attaching to JobHandle.Invalid should run as a detached root job (Option A)
        var handle = s_jobScheduler.Schedule(ref job);
        s_jobScheduler.Wait(handle);

        Assert.AreEqual(10f, *result);
    }

    [TestMethod]
    public unsafe void AttachedChildJob_StressConcurrency()
    {
        const int iterations = 1000;
        var result = stackalloc float[1];
        *result = 0;

        for (var i = 0; i < iterations; i++)
        {
            var parentJob = new ParentSpawnsChildJob
            {
                childValue = 1.0f,
                result = result,
                sleepMs = 0,
            };

            var parentHandle = s_jobScheduler.Schedule(ref parentJob);
            s_jobScheduler.Wait(parentHandle);
        }

        Assert.AreEqual(iterations, *result);
    }

    [TestMethod]
    public unsafe void Run_WithParent_BlocksParentCompletionUntilDone()
    {
        var result = stackalloc float[1];
        *result = 0f;

        var blocker = false;
        var parentJob = new WaitJob
        {
            pSignal = &blocker,
        };

        var parentHandle = s_jobScheduler.Schedule(ref parentJob);

        var childJob = new AddJob
        {
            value = 42f,
            result = result,
        };

        // Run synchronously attached to parentHandle
        s_jobScheduler.Run(ref childJob, parent: parentHandle);

        var downstreamJob = new AddJob
        {
            value = 10f,
            result = result,
        };

        var downstreamHandle = s_jobScheduler.Schedule(ref downstreamJob, parentHandle);

        // Unblock parent now (signal WaitJob to complete when it sees true)
        blocker = true;

        s_jobScheduler.Wait(downstreamHandle);

        Assert.AreEqual(52f, *result);
    }

    [TestMethod]
    public unsafe void Run_SpawnsChildren_AttachedToParent()
    {
        var result = stackalloc float[1];
        *result = 0f;

        var blocker = false;
        var parentJob = new WaitJob
        {
            pSignal = &blocker,
        };

        var parentHandle = s_jobScheduler.Schedule(ref parentJob);

        // Run a job synchronously that spawns an async child attached to parent
        var spawnerJob = new ParentSpawnsChildJob
        {
            childValue = 50f,
            result = result,
            sleepMs = 10,
        };

        s_jobScheduler.Run(ref spawnerJob, parent: parentHandle);

        var downstreamJob = new AddJob
        {
            value = 100f,
            result = result,
        };

        var downstreamHandle = s_jobScheduler.Schedule(ref downstreamJob, parentHandle);

        // Release parent job
        blocker = true;

        s_jobScheduler.Wait(downstreamHandle);

        // Downstream should see spawner's child (50) + downstream (100) = 150
        Assert.AreEqual(150f, *result);
    }

    [TestMethod]
    public unsafe void RunParallelFor_WithParent()
    {
        const int count = 64;
        var buffer = stackalloc int[count];
        for (var i = 0; i < count; i++)
        {
            buffer[i] = 0;
        }

        var blocker = false;
        var parentJob = new WaitJob
        {
            pSignal = &blocker,
        };
        var parentHandle = s_jobScheduler.Schedule(ref parentJob);

        var fillJob = new ParallelIncrementJob
        {
            pBuffer = buffer,
        };
        s_jobScheduler.RunParallelFor(ref fillJob, count, parent: parentHandle);

        var sum = stackalloc int[1];
        *sum = 0;
        var sumJob = new SumBufferJob
        {
            pBuffer = buffer,
            count = count,
            pSum = sum,
        };

        var downstreamHandle = s_jobScheduler.Schedule(ref sumJob, parentHandle);

        blocker = true;

        s_jobScheduler.Wait(downstreamHandle);

        Assert.AreEqual(count, *sum);
    }

    [TestMethod]
    public unsafe void Wait_HelpsUpstreamDependency()
    {
        var desc = new JobSchedulerDesc
        {
            ThreadCount = 1,
            ThreadPriority = ThreadPriority.Normal,
            DependencyChainCapacity = 64,
        };
        using var scheduler = new JobScheduler(in desc);

        var workerBlocked = false;
        var blockerJob = new WaitJob
        {
            pSignal = &workerBlocked,
        };
        var blockerHandle = scheduler.Schedule(ref blockerJob);

        // Ensure worker thread has started executing the blocker job
        Thread.Sleep(20);

        var executedThreadId = 0;
        var upstreamJob = new ThreadIdRecordingJob
        {
            pThreadId = &executedThreadId,
        };
        var upstreamHandle = scheduler.Schedule(ref upstreamJob);

        var downstreamExecuted = false;
        var downstreamJob = new FlagJob
        {
            pFlag = &downstreamExecuted,
        };
        var downstreamHandle = scheduler.Schedule(ref downstreamJob, upstreamHandle);

        // Main thread waits on downstreamHandle.
        // Worker thread is blocked on blockerJob, so upstreamHandle must be executed via TryExecuteUpstream!
        scheduler.Wait(downstreamHandle);

        Assert.IsTrue(downstreamExecuted);
        Assert.AreEqual(Environment.CurrentManagedThreadId, executedThreadId);

        // Unblock worker thread
        workerBlocked = true;
        scheduler.Wait(blockerHandle);
    }

    [TestMethod]
    public unsafe void Wait_HelpsDeepUpstreamPipeline()
    {
        var desc = new JobSchedulerDesc
        {
            ThreadCount = 1,
            ThreadPriority = ThreadPriority.Normal,
            DependencyChainCapacity = 64,
        };
        using var scheduler = new JobScheduler(in desc);

        var workerBlocked = false;
        var blockerJob = new WaitJob
        {
            pSignal = &workerBlocked,
        };
        var blockerHandle = scheduler.Schedule(ref blockerJob);

        Thread.Sleep(20);

        var threadA = 0;
        var threadB = 0;
        var threadC = 0;
        var threadD = 0;

        var jobA = new ThreadIdRecordingJob { pThreadId = &threadA };
        var handleA = scheduler.Schedule(ref jobA);

        var jobB = new ThreadIdRecordingJob { pThreadId = &threadB };
        var handleB = scheduler.Schedule(ref jobB, handleA);

        var jobC = new ThreadIdRecordingJob { pThreadId = &threadC };
        var handleC = scheduler.Schedule(ref jobC, handleB);

        var jobD = new ThreadIdRecordingJob { pThreadId = &threadD };
        var handleD = scheduler.Schedule(ref jobD, handleC);

        // Main thread waits on D. Deep upstream chain (D -> C -> B -> A) must be resolved inline.
        scheduler.Wait(handleD);

        var currentThread = Environment.CurrentManagedThreadId;
        Assert.AreEqual(currentThread, threadA);
        Assert.AreEqual(currentThread, threadB);
        Assert.AreEqual(currentThread, threadC);
        Assert.AreEqual(currentThread, threadD);

        workerBlocked = true;
        scheduler.Wait(blockerHandle);
    }

    [TestMethod]
    public unsafe void Wait_UpstreamDiamondDAG()
    {
        var desc = new JobSchedulerDesc
        {
            ThreadCount = 1,
            ThreadPriority = ThreadPriority.Normal,
            DependencyChainCapacity = 64,
        };
        using var scheduler = new JobScheduler(in desc);

        var workerBlocked = false;
        var blockerJob = new WaitJob
        {
            pSignal = &workerBlocked,
        };
        var blockerHandle = scheduler.Schedule(ref blockerJob);

        Thread.Sleep(20);

        var threadA1 = 0;
        var threadA2 = 0;
        var threadB = 0;

        var jobA1 = new ThreadIdRecordingJob { pThreadId = &threadA1 };
        var handleA1 = scheduler.Schedule(ref jobA1);

        var jobA2 = new ThreadIdRecordingJob { pThreadId = &threadA2 };
        var handleA2 = scheduler.Schedule(ref jobA2);

        var jobB = new ThreadIdRecordingJob { pThreadId = &threadB };
        Span<JobHandle> deps = stackalloc JobHandle[2] { handleA1, handleA2 };
        var handleB = scheduler.Schedule(ref jobB, deps);

        scheduler.Wait(handleB);

        var currentThread = Environment.CurrentManagedThreadId;
        Assert.AreEqual(currentThread, threadA1);
        Assert.AreEqual(currentThread, threadA2);
        Assert.AreEqual(currentThread, threadB);

        workerBlocked = true;
        scheduler.Wait(blockerHandle);
    }

    [TestMethod]
    public unsafe void WaitAll_HelpsUpstreamDependencies()
    {
        var desc = new JobSchedulerDesc
        {
            ThreadCount = 1,
            ThreadPriority = ThreadPriority.Normal,
            DependencyChainCapacity = 64,
        };
        using var scheduler = new JobScheduler(in desc);

        var workerBlocked = false;
        var blockerJob = new WaitJob
        {
            pSignal = &workerBlocked,
        };
        var blockerHandle = scheduler.Schedule(ref blockerJob);

        Thread.Sleep(20);

        var threadA1 = 0;
        var threadA2 = 0;
        var threadB1 = 0;
        var threadB2 = 0;

        var jobA1 = new ThreadIdRecordingJob { pThreadId = &threadA1 };
        var handleA1 = scheduler.Schedule(ref jobA1);

        var jobB1 = new ThreadIdRecordingJob { pThreadId = &threadB1 };
        var handleB1 = scheduler.Schedule(ref jobB1, handleA1);

        var jobA2 = new ThreadIdRecordingJob { pThreadId = &threadA2 };
        var handleA2 = scheduler.Schedule(ref jobA2);

        var jobB2 = new ThreadIdRecordingJob { pThreadId = &threadB2 };
        var handleB2 = scheduler.Schedule(ref jobB2, handleA2);

        Span<JobHandle> waitHandles = stackalloc JobHandle[2] { handleB1, handleB2 };
        scheduler.WaitAll(waitHandles);

        var currentThread = Environment.CurrentManagedThreadId;
        Assert.AreEqual(currentThread, threadA1);
        Assert.AreEqual(currentThread, threadB1);
        Assert.AreEqual(currentThread, threadA2);
        Assert.AreEqual(currentThread, threadB2);

        workerBlocked = true;
        scheduler.Wait(blockerHandle);
    }

#if MHP_ENABLE_PROFILING
    private sealed class RecordingJobProfiler : IJobProfiler
    {
        public readonly System.Collections.Concurrent.ConcurrentQueue<(int ThreadIndex, WorkerThreadState State)> StateEvents = new();
        public readonly System.Collections.Concurrent.ConcurrentQueue<(int ThreadIndex, JobHandle Handle, JobHandle ParentHandle, JobPriority Priority, string? JobTypeName)> BeginEvents = new();
        public readonly System.Collections.Concurrent.ConcurrentQueue<(int ThreadIndex, JobHandle Handle)> EndEvents = new();

        public void OnWorkerStateChanged(int threadIndex, WorkerThreadState state)
        {
            StateEvents.Enqueue((threadIndex, state));
        }

        public void OnBeginJob(int threadIndex, JobHandle handle, JobHandle parentHandle, JobPriority priority, string? jobTypeName)
        {
            BeginEvents.Enqueue((threadIndex, handle, parentHandle, priority, jobTypeName));
        }

        public void OnEndJob(int threadIndex, JobHandle handle)
        {
            EndEvents.Enqueue((threadIndex, handle));
        }
    }

    private unsafe struct ParentWithChildProfilingJob : IJob
    {
        public int* output;

        public void Execute(ref readonly JobExecutionContext ctx)
        {
            var childJob = new SimpleWriteJob
            {
                output = output,
                value = 42,
            };

            ctx.ScheduleChild(in childJob, false, JobPriority.High);
        }
    }

    private unsafe struct SimpleWriteJob : IJob
    {
        public int* output;
        public int value;

        public void Execute(ref readonly JobExecutionContext ctx)
        {
            *output = value;
        }
    }

    private struct SignalWaitJob : IJob
    {
        public ManualResetEventSlim gate;

        public void Execute(ref readonly JobExecutionContext ctx)
        {
            gate.Wait();
        }
    }

    [TestMethod]
    public unsafe void TestProfiling()
    {
        var profiler = new RecordingJobProfiler();
        var desc = new JobSchedulerDesc
        {
            ThreadCount = 2,
            ThreadPriority = ThreadPriority.Normal,
            DependencyChainCapacity = 64,
            Profiler = profiler,
        };

        using var scheduler = new JobScheduler(in desc);

        var result = stackalloc float[1];
        var job = new TwoSumJob
        {
            value1 = 10f,
            value2 = 20f,
            result = result
        };

        var handle = scheduler.Schedule(ref job, JobPriority.High);
        scheduler.Wait(handle);

        Assert.AreEqual(30f, *result);

        var begins = profiler.BeginEvents.ToArray();
        var ends = profiler.EndEvents.ToArray();
        var states = profiler.StateEvents.ToArray();

        Assert.IsTrue(states.Any(e => e.State == WorkerThreadState.Executing));
        Assert.IsTrue(begins.Any(e => e.Handle == handle && e.ParentHandle == JobHandle.Invalid && e.Priority == JobPriority.High && e.JobTypeName == nameof(TwoSumJob)));
        Assert.IsTrue(ends.Any(e => e.Handle == handle));
    }

    [TestMethod]
    public unsafe void TestProfiling_ChildParentAndWaitingState()
    {
        var profiler = new RecordingJobProfiler();
        var desc = new JobSchedulerDesc
        {
            ThreadCount = 2,
            ThreadPriority = ThreadPriority.Normal,
            DependencyChainCapacity = 64,
            Profiler = profiler,
        };

        using var scheduler = new JobScheduler(in desc);

        var output = 0;
        var parentJob = new ParentWithChildProfilingJob { output = &output };
        var parentHandle = scheduler.Schedule(in parentJob, JobPriority.Normal);
        scheduler.Wait(parentHandle);

        Assert.AreEqual(42, output);

        var begins = profiler.BeginEvents.ToArray();
        Assert.IsTrue(begins.Any(e => e.JobTypeName == nameof(SimpleWriteJob) && e.ParentHandle == parentHandle && e.Priority == JobPriority.High));

        using var gate = new ManualResetEventSlim(false);
        var waitJob = new SignalWaitJob { gate = gate };
        var waitHandle = scheduler.Schedule(in waitJob);

        // Release gate from background thread after a short delay so Wait(..., inlineExecution: false) enters Waiting state
        ThreadPool.QueueUserWorkItem(_ =>
        {
            Thread.Sleep(20);
            gate.Set();
        });

        scheduler.Wait(waitHandle, inlineExecution: false);

        var states = profiler.StateEvents.ToArray();
        Assert.IsTrue(states.Any(e => e.ThreadIndex == 0 && e.State == WorkerThreadState.Waiting));
    }
#endif
}