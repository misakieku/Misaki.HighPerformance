using System.Runtime.CompilerServices;

namespace Misaki.HighPerformance.Mathematics;

/// <summary>
/// Represents a unit or blended dual quaternion for rigid transforms and artifact-free skeletal skinning.
/// </summary>
public struct DualQuaternion : IEquatable<DualQuaternion>
{
    public quaternion Real
    {
        get; set;
    }

    public quaternion Dual
    {
        get; set;
    }

    public static readonly DualQuaternion Identity = new DualQuaternion(quaternion.identity, new quaternion(0.0f, 0.0f, 0.0f, 0.0f));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public DualQuaternion(quaternion real, quaternion dual)
    {
        Real = real;
        Dual = dual;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DualQuaternion Create(quaternion rotation, float3 translation)
    {
        var pureTrans = new quaternion(translation.x, translation.y, translation.z, 0.0f);
        var dual = new quaternion(0.5f * math.mul(pureTrans, rotation).value);
        return new DualQuaternion(rotation, dual);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DualQuaternion Create(in RigidTransform transform)
    {
        return Create(transform.Rotation, transform.Translation);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly float3 GetTranslation()
    {
        var t = 2.0f * math.mul(Dual, math.conjugate(Real)).value;
        return t.xyz;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly RigidTransform ToRigidTransform()
    {
        return new RigidTransform(Real, GetTranslation());
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly DualQuaternion Normalize()
    {
        var invLen = math.rsqrt(math.lengthsq(Real.value));
        var r = Real.value * invLen;
        var d = Dual.value * invLen;

        // Remove any residual component along Real so Real . Dual == 0
        d -= r * math.dot(r, d);
        return new DualQuaternion(new quaternion(r), new quaternion(d));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly float3 TransformPoint(float3 point)
    {
        return GetTranslation() + math.mul(Real, point);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly float3 TransformDirection(float3 direction)
    {
        return math.mul(Real, direction);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DualQuaternion Blend(in DualQuaternion a, in DualQuaternion b, float t)
    {
        var sign = math.dot(a.Real.value, b.Real.value) < 0.0f ? -1.0f : 1.0f;
        var real = math.lerp(a.Real.value, b.Real.value * sign, t);
        var dual = math.lerp(a.Dual.value, b.Dual.value * sign, t);
        return new DualQuaternion(new quaternion(real), new quaternion(dual)).Normalize();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool Equals(DualQuaternion other)
    {
        return Real.Equals(other.Real) && Dual.Equals(other.Dual);
    }

    public override readonly bool Equals(object? obj)
    {
        return obj is DualQuaternion other && Equals(other);
    }

    public override readonly int GetHashCode()
    {
        return HashCode.Combine(Real, Dual);
    }

    public static bool operator ==(DualQuaternion left, DualQuaternion right) => left.Equals(right);
    public static bool operator !=(DualQuaternion left, DualQuaternion right) => !left.Equals(right);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DualQuaternion operator *(DualQuaternion a, DualQuaternion b) => math.mul(in a, in b);
}

#pragma warning disable CS8981
public static partial class math
#pragma warning restore CS8981
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DualQuaternion mul(in DualQuaternion a, in DualQuaternion b)
    {
        var real = mul(a.Real, b.Real);
        var dual = new quaternion(mul(a.Real, b.Dual).value + mul(a.Dual, b.Real).value);
        return new DualQuaternion(real, dual);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DualQuaternion normalize(in DualQuaternion dq)
    {
        return dq.Normalize();
    }
}
