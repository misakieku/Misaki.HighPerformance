using System.Runtime.CompilerServices;

namespace Misaki.HighPerformance.Mathematics;

/// <summary>
/// Represents a rigid transformation consisting of a rotation and a translation without scaling.
/// </summary>
public struct RigidTransform : IEquatable<RigidTransform>
{
    public quaternion Rotation
    {
        get; set;
    }

    public float3 Translation
    {
        get; set;
    }

    public static readonly RigidTransform Identity = new RigidTransform(quaternion.identity, float3.zero);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public RigidTransform(quaternion rotation, float3 translation)
    {
        Rotation = rotation;
        Translation = translation;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public RigidTransform(float3x3 rotation, float3 translation)
    {
        Rotation = new quaternion(rotation);
        Translation = translation;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly RigidTransform Inverse()
    {
        var invRot = math.conjugate(Rotation);
        var invPos = math.mul(invRot, -Translation);
        return new RigidTransform(invRot, invPos);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly float3 TransformPoint(float3 point)
    {
        return Translation + math.mul(Rotation, point);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly float3 TransformDirection(float3 direction)
    {
        return math.mul(Rotation, direction);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly float4x4 ToMatrix()
    {
        var rotMatrix = new float3x3(Rotation);
        return new float4x4(
            new float4(rotMatrix.c0, 0.0f),
            new float4(rotMatrix.c1, 0.0f),
            new float4(rotMatrix.c2, 0.0f),
            new float4(Translation, 1.0f));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool Equals(RigidTransform other)
    {
        return Rotation.Equals(other.Rotation) && Translation.Equals(other.Translation);
    }

    public override readonly bool Equals(object? obj)
    {
        return obj is RigidTransform other && Equals(other);
    }

    public override readonly int GetHashCode()
    {
        return HashCode.Combine(Rotation, Translation);
    }

    public static bool operator ==(RigidTransform left, RigidTransform right) => left.Equals(right);
    public static bool operator !=(RigidTransform left, RigidTransform right) => !left.Equals(right);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static RigidTransform operator *(RigidTransform a, RigidTransform b) => math.mul(in a, in b);
}

#pragma warning disable CS8981
public static partial class math
#pragma warning restore CS8981
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static RigidTransform mul(in RigidTransform a, in RigidTransform b)
    {
        return new RigidTransform(mul(a.Rotation, b.Rotation), a.Translation + mul(a.Rotation, b.Translation));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float3 transform(in RigidTransform t, float3 point)
    {
        return t.TransformPoint(point);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float3 rotate(in RigidTransform t, float3 direction)
    {
        return t.TransformDirection(direction);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static RigidTransform inverse(in RigidTransform t)
    {
        return t.Inverse();
    }
}
