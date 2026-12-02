using Misaki.HighPerformance.LowLevel.Utilities;

namespace Misaki.HighPerformance.LowLevel.Buffer;

public unsafe struct HeapAllocator : IMemoryAllocator<HeapAllocator, HeapAllocator.CreationOptions>
{
    public struct CreationOptions
    {
        // No specific options for heap allocator
    }

    public readonly bool IsPersistentMemoryAllocator => true;

    public static HeapAllocator Create(in CreationOptions opts)
    {
        return new HeapAllocator();
    }

    public readonly void* Allocate(nuint size, nuint alignment, AllocationOption option = AllocationOption.None)
    {
        var ptr = MemoryUtility.AlignedAlloc(size, alignment);
        if (ptr == null)
        {
            return null;
        }

        if (option.HasOption(AllocationOption.Clear))
        {
            MemoryUtility.MemClear(ptr, size);
        }

        return ptr;
    }

    public readonly void* Reallocate(void* ptr, nuint oldSize, nuint newSize, nuint alignment, AllocationOption allocationOption = AllocationOption.None)
    {
        var newPtr = MemoryUtility.AlignedRealloc(ptr, newSize, alignment);
        if (newPtr == null)
        {
            return null;
        }

        if (allocationOption.HasOption(AllocationOption.Clear) && newSize > oldSize)
        {
            var offset = (byte*)newPtr + oldSize;
            var clearSize = newSize - oldSize;
            MemoryUtility.MemClear(offset, clearSize);
        }

        return newPtr;
    }

    public readonly void Free(void* ptr)
    {
        MemoryUtility.AlignedFree(ptr);
    }

    public readonly void Dispose()
    {
    }
}
