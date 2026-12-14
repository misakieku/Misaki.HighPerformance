using BenchmarkDotNet.Running;
using Misaki.HighPerformance.Mathematics;
using Misaki.HighPerformance.Test.Benchmark;

BenchmarkRunner.Run<JobBecnh>();
//var bench = new JobBecnh();
//bench.Setup();

//for (var i = 0; i < 100_000_000; i++)
//{
//    bench.JobSchduler();
//}

//bench.Cleanup();
