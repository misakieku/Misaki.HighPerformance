#if MHP_ENABLE_STACKTRACE
using System.Diagnostics;
#endif
using System.Text;

namespace Misaki.HighPerformance.LowLevel.Buffer;

/// <summary>
/// Represents the allocation difference between two <see cref="MemorySnapshot"/> instances.
/// </summary>
public readonly struct MemorySnapshotDiff
{
    public AllocationInfo[] AddedAllocations
    {
        get;
    }

    public AllocationInfo[] FreedAllocations
    {
        get;
    }

    public long NetBytesDelta
    {
        get;
    }

    public bool HasLeaks => AddedAllocations.Length > 0;

    internal MemorySnapshotDiff(AllocationInfo[] addedAllocations, AllocationInfo[] freedAllocations, long netBytesDelta)
    {
        AddedAllocations = addedAllocations;
        FreedAllocations = freedAllocations;
        NetBytesDelta = netBytesDelta;
    }

    public string FormatReport()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"MemorySnapshotDiff: +{AddedAllocations.Length} allocations, -{FreedAllocations.Length} freed, net {NetBytesDelta:+#;-#;0} bytes");

#if MHP_ENABLE_SAFETY_CHECKS
        foreach (var info in AddedAllocations)
        {
            sb.AppendLine($"  [Added] Address=0x{info.Address:X}, Size={info.Size} bytes, ThreadIndex={info.ThreadLocalIndex}");
#if MHP_ENABLE_STACKTRACE
            if (info.StackTrace != null)
            {
                for (var i = 0; i < info.StackTrace.FrameCount; i++)
                {
                    var frame = info.StackTrace.GetFrame(i);
                    if (frame != null)
                    {
                        var methodInfo = DiagnosticMethodInfo.Create(frame);
                        sb.AppendLine($"    at {methodInfo?.DeclaringTypeName}.{methodInfo} in {frame.GetFileName()}: line {frame.GetFileLineNumber()}");
                    }
                }
            }
#endif
        }
#endif

        return sb.ToString();
    }
}

public readonly struct MemorySnapshot
{
#if MHP_ENABLE_SAFETY_CHECKS
    private readonly AllocationInfo[] _allocations;
#endif
#if MHP_ENABLE_PROFILING
    private readonly nuint _totalAllocatedMemory;
#endif

    public ReadOnlySpan<AllocationInfo> Allocations =>
#if MHP_ENABLE_SAFETY_CHECKS
        _allocations;
#else
        ReadOnlySpan<AllocationInfo>.Empty;
#endif

    public nuint TotalAllocatedMemory =>
#if MHP_ENABLE_PROFILING
        _totalAllocatedMemory;
#else
        0;
#endif

    public MemorySnapshot()
    {
#if MHP_ENABLE_SAFETY_CHECKS
        _allocations = AllocationManager.s_allocations.ToArray();
#endif
#if MHP_ENABLE_PROFILING
        _totalAllocatedMemory = AllocationManager.TotalAllocatedMemory;
#endif
    }

    /// <summary>
    /// Computes the allocations added and freed between <paramref name="before"/> and <paramref name="after"/>.
    /// </summary>
    public static MemorySnapshotDiff Diff(in MemorySnapshot before, in MemorySnapshot after)
    {
#if MHP_ENABLE_SAFETY_CHECKS
        var beforeAllocations = before._allocations ?? Array.Empty<AllocationInfo>();
        var afterAllocations = after._allocations ?? Array.Empty<AllocationInfo>();

        var beforeCounts = new Dictionary<(IntPtr Address, nuint Size, int ThreadIndex), int>(beforeAllocations.Length);
        for (var i = 0; i < beforeAllocations.Length; i++)
        {
            ref readonly var info = ref beforeAllocations[i];
            var key = (info.Address, info.Size, info.ThreadLocalIndex);
            beforeCounts[key] = beforeCounts.TryGetValue(key, out var count) ? count + 1 : 1;
        }

        var added = new List<AllocationInfo>();
        for (var i = 0; i < afterAllocations.Length; i++)
        {
            ref readonly var info = ref afterAllocations[i];
            var key = (info.Address, info.Size, info.ThreadLocalIndex);
            if (beforeCounts.TryGetValue(key, out var count) && count > 0)
            {
                if (count == 1)
                {
                    beforeCounts.Remove(key);
                }
                else
                {
                    beforeCounts[key] = count - 1;
                }
            }
            else
            {
                added.Add(info);
            }
        }

        var freed = new List<AllocationInfo>();
        if (beforeCounts.Count > 0)
        {
            for (var i = 0; i < beforeAllocations.Length; i++)
            {
                ref readonly var info = ref beforeAllocations[i];
                var key = (info.Address, info.Size, info.ThreadLocalIndex);
                if (beforeCounts.TryGetValue(key, out var remaining) && remaining > 0)
                {
                    freed.Add(info);
                    if (remaining == 1)
                    {
                        beforeCounts.Remove(key);
                    }
                    else
                    {
                        beforeCounts[key] = remaining - 1;
                    }
                }
            }
        }

#if MHP_ENABLE_PROFILING
        var netDelta = unchecked((long)after._totalAllocatedMemory - (long)before._totalAllocatedMemory);
#else
        var netDelta = 0L;
#endif
        return new MemorySnapshotDiff(added.ToArray(), freed.ToArray(), netDelta);

#elif MHP_ENABLE_PROFILING
        var netDelta = unchecked((long)after._totalAllocatedMemory - (long)before._totalAllocatedMemory);
        return new MemorySnapshotDiff(Array.Empty<AllocationInfo>(), Array.Empty<AllocationInfo>(), netDelta);
#else
        return new MemorySnapshotDiff(Array.Empty<AllocationInfo>(), Array.Empty<AllocationInfo>(), 0);
#endif
    }
}
