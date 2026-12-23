using BenchmarkDotNet.Attributes;
using Misaki.HighPerformance.Jobs;
using System.Collections.Concurrent;

namespace Misaki.HighPerformance.Test.Benchmark;

[MemoryDiagnoser]
public class JobBecnh
{
    private struct TestJob : IJobParallelFor
    {
        public int[] a;
        public int[] b;
        public int[] c;

        public void Execute(int loopIndex, ref readonly JobExecutionContext ctx)
        {
            c[loopIndex] = a[loopIndex] + b[loopIndex];
        }
    }

    private const int SIZE = 102400;
    private const int BATCH_SIZE = 256;

    private JobScheduler _scheduler = null!;

    private int[] _a = null!;
    private int[] _b = null!;
    private int[] _c = null!;
    private Task[] _tasks = null!;

    [GlobalSetup]
    public void Setup()
    {
        _scheduler = new JobScheduler(new JobSchedulerDesc { DependencyChainCapacity = 64, ThreadCount = Environment.ProcessorCount });

        _a = new int[SIZE];
        _b = new int[SIZE];
        _c = new int[SIZE];
        _tasks = new Task[SIZE / BATCH_SIZE];

        for (var i = 0; i < SIZE; i++)
        {
            _a[i] = i;
            _b[i] = i;
        }
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _scheduler.Dispose();
    }

    [Benchmark]
    public void JobSchduler()
    {
        var job = new TestJob
        {
            a = _a,
            b = _b,
            c = _c
        };

        var handle = _scheduler.ScheduleParallelFor(ref job, SIZE, BATCH_SIZE);
        _scheduler.Wait(handle);
    }

    // [Benchmark]
    // public void ParallelFor()
    // {
    //     Parallel.ForEach(Partitioner.Create(0, SIZE, BATCH_SIZE), range =>
    //     {
    //         for (var i = range.Item1; i < range.Item2; i++)
    //         {
    //             _c[i] = _a[i] + _b[i];
    //         }
    //     });
    // }
    // 
    // [Benchmark]
    // public void TaskRun()
    // {
    //     for (var i = 0; i < _tasks.Length; i++)
    //     {
    //         var start = i * BATCH_SIZE;
    //         var end = Math.Min(start + BATCH_SIZE, SIZE);
    //         _tasks[i] = Task.Run(() =>
    //         {
    //             for (var j = start; j < end; j++)
    //             {
    //                 _c[j] = _a[j] + _b[j];
    //             }
    //         });
    //     }
    // 
    //     Task.WaitAll(_tasks);
    // }
}
