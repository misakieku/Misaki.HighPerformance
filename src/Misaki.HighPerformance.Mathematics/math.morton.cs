using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics.X86;

namespace Misaki.HighPerformance.Mathematics;

#pragma warning disable CS8981
public static partial class math
#pragma warning restore CS8981
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint Part1By1(uint x)
    {
        x &= 0x0000FFFFu;
        x = (x ^ (x << 8)) & 0x00FF00FFu;
        x = (x ^ (x << 4)) & 0x0F0F0F0Fu;
        x = (x ^ (x << 2)) & 0x33333333u;
        x = (x ^ (x << 1)) & 0x55555555u;
        return x;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint Compact1By1(uint x)
    {
        x &= 0x55555555u;
        x = (x ^ (x >> 1)) & 0x33333333u;
        x = (x ^ (x >> 2)) & 0x0F0F0F0Fu;
        x = (x ^ (x >> 4)) & 0x00FF00FFu;
        x = (x ^ (x >> 8)) & 0x0000FFFFu;
        return x;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint Part1By2(uint x)
    {
        x &= 0x000003FFu;
        x = (x ^ (x << 16)) & 0xFF0000FFu;
        x = (x ^ (x << 8)) & 0x0300F00Fu;
        x = (x ^ (x << 4)) & 0x030C30C3u;
        x = (x ^ (x << 2)) & 0x09249249u;
        return x;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint Compact1By2(uint x)
    {
        x &= 0x09249249u;
        x = (x ^ (x >> 2)) & 0x030C30C3u;
        x = (x ^ (x >> 4)) & 0x0300F00Fu;
        x = (x ^ (x >> 8)) & 0xFF0000FFu;
        x = (x ^ (x >> 16)) & 0x000003FFu;
        return x;
    }

    /// <summary>
    /// Interleaves the lower 16 bits of <paramref name="x"/> and <paramref name="y"/> into a 32-bit 2D Morton (Z-order) code.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint morton2D(uint x, uint y)
    {
        if (Bmi2.IsSupported)
        {
            return Bmi2.ParallelBitDeposit(x, 0x55555555u) | Bmi2.ParallelBitDeposit(y, 0xAAAAAAAAu);
        }

        return Part1By1(x) | (Part1By1(y) << 1);
    }

    /// <summary>
    /// Decodes a 32-bit 2D Morton (Z-order) code back into 16-bit (x, y) coordinates.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint2 unmorton2D(uint code)
    {
        if (Bmi2.IsSupported)
        {
            return new uint2(Bmi2.ParallelBitExtract(code, 0x55555555u), Bmi2.ParallelBitExtract(code, 0xAAAAAAAAu));
        }

        return new uint2(Compact1By1(code), Compact1By1(code >> 1));
    }

    /// <summary>
    /// Interleaves the lower 10 bits of <paramref name="x"/>, <paramref name="y"/>, and <paramref name="z"/> into a 30-bit 3D Morton (Z-order) code.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint morton3D(uint x, uint y, uint z)
    {
        if (Bmi2.IsSupported)
        {
            return Bmi2.ParallelBitDeposit(x, 0x09249249u) | Bmi2.ParallelBitDeposit(y, 0x12492492u) | Bmi2.ParallelBitDeposit(z, 0x24924924u);
        }

        return Part1By2(x) | (Part1By2(y) << 1) | (Part1By2(z) << 2);
    }

    /// <summary>
    /// Decodes a 30-bit 3D Morton (Z-order) code back into 10-bit (x, y, z) coordinates.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint3 unmorton3D(uint code)
    {
        if (Bmi2.IsSupported)
        {
            return new uint3(Bmi2.ParallelBitExtract(code, 0x09249249u), Bmi2.ParallelBitExtract(code, 0x12492492u), Bmi2.ParallelBitExtract(code, 0x24924924u));
        }

        return new uint3(Compact1By2(code), Compact1By2(code >> 1), Compact1By2(code >> 2));
    }
}
