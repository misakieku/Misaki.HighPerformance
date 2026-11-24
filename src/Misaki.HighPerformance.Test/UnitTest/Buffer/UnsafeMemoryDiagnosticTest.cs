#if MHP_ENABLE_SAFETY_CHECKS
using Misaki.HighPerformance.LowLevel;
using Misaki.HighPerformance.LowLevel.Buffer;

namespace Misaki.HighPerformance.Test.UnitTest.Buffer;

[TestClass]
public class MemoryDiagnosticTest
{
    [TestMethod]
    public unsafe void NoLeak_DoesNotThrow()
    {

        using (var diagnostic = new MemoryDiagnostic())
        {
            var memory = new MemoryBlock(1024, 16, AllocationHandle.Persistent);
            memory.Dispose();
        }
        // Should not throw
    }

    [TestMethod]
    public unsafe void MemoryLeak_ThrowsException()
    {
        MemoryBlock memory = default;
        Assert.ThrowsExactly<MemoryLeakException>(() =>
        {
            using (var diagnostic = new MemoryDiagnostic())
            {
                memory = new MemoryBlock(1024, 16, AllocationHandle.Persistent);
                // Intentionally not freeing to cause leak
            }
        });

        memory.Dispose(); // Call this so we won't get error about leaked memory during global cleanup.
    }

    [TestMethod]
    public unsafe void MemorySnapshotDiff_TracksAddedAndFreed()
    {
        var persistent = new MemoryBlock(256, 16, AllocationHandle.Persistent);
        var before = new MemorySnapshot();

        var temp = new MemoryBlock(512, 16, AllocationHandle.Persistent);
        var during = new MemorySnapshot();

        var diffDuring = MemorySnapshot.Diff(in before, in during);
        Assert.IsTrue(diffDuring.HasLeaks);
        Assert.AreEqual(1, diffDuring.AddedAllocations.Length);
        Assert.AreEqual(0, diffDuring.FreedAllocations.Length);
        Assert.AreEqual(512L, diffDuring.NetBytesDelta);
        Assert.Contains("+1 allocations", diffDuring.FormatReport());

        temp.Dispose();
        var after = new MemorySnapshot();

        var diffEnd = MemorySnapshot.Diff(in before, in after);
        Assert.IsFalse(diffEnd.HasLeaks);
        Assert.AreEqual(0, diffEnd.AddedAllocations.Length);
        Assert.AreEqual(0, diffEnd.FreedAllocations.Length);
        Assert.AreEqual(0L, diffEnd.NetBytesDelta);

        var diffFreed = MemorySnapshot.Diff(in during, in after);
        Assert.IsFalse(diffFreed.HasLeaks);
        Assert.AreEqual(1, diffFreed.FreedAllocations.Length);
        Assert.AreEqual(-512L, diffFreed.NetBytesDelta);

        persistent.Dispose();
    }

    [TestMethod]
    public unsafe void OutOfOrderFrees_DoesNotThrow()
    {
        using (var diagnostic = new MemoryDiagnostic())
        {
            var memory1 = new MemoryBlock(1024, 16, AllocationHandle.Persistent);
            var memory2 = new MemoryBlock(1024, 16, AllocationHandle.Persistent);
            var memory3 = new MemoryBlock(1024, 16, AllocationHandle.Persistent);

            // Free inner, then next, then last
            memory2.Dispose();
            memory3.Dispose();
            memory1.Dispose();
        }
        // Should not throw
    }
}
#endif