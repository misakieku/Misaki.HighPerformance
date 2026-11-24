using System.Runtime.CompilerServices;

namespace Misaki.HighPerformance.Mathematics.Geometry;

/// <summary>
/// Represents a ray in 3D space defined by an origin point and a direction vector.
/// </summary>
public struct Ray : IEquatable<Ray>
{
    public float3 Origin
    {
        get; set;
    }

    public float3 Direction
    {
        get; set;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Ray(float3 origin, float3 direction)
    {
        Origin = origin;
        Direction = direction;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly float3 GetPoint(float distance)
    {
        return Origin + Direction * distance;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool Intersects(in Plane plane)
    {
        return Intersects(in plane, out _);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool Intersects(in Plane plane, out float distance)
    {
        var denom = math.dot(plane.normalAndDistance.xyz, Direction);
        if (math.abs(denom) < 1e-6f)
        {
            distance = 0.0f;
            return false;
        }

        var t = -math.dot(plane.normalAndDistance, new float4(Origin, 1.0f)) / denom;
        if (t < 0.0f)
        {
            distance = 0.0f;
            return false;
        }

        distance = t;
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool Intersects(in SphereBounds sphere)
    {
        return Intersects(in sphere, out _);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool Intersects(in SphereBounds sphere, out float distance)
    {
        var a = math.lengthsq(Direction);
        if (a <= 0.0f)
        {
            distance = 0.0f;
            return false;
        }

        var m = Origin - sphere.Center;
        var b = math.dot(m, Direction);
        var c = math.lengthsq(m) - sphere.Radius * sphere.Radius;

        if (c <= 0.0f)
        {
            distance = 0.0f;
            return true;
        }

        if (b > 0.0f)
        {
            distance = 0.0f;
            return false;
        }

        var discriminant = b * b - a * c;
        if (discriminant < 0.0f)
        {
            distance = 0.0f;
            return false;
        }

        var t = (-b - math.sqrt(discriminant)) / a;
        distance = t < 0.0f ? 0.0f : t;
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool Intersects(in AABB aabb)
    {
        return Intersects(in aabb, out _);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool Intersects(in AABB aabb, out float distance)
    {
        var tMin = 0.0f;
        var tMax = float.MaxValue;

        if (!IntersectSlab(Origin.x, Direction.x, aabb.Min.x, aabb.Max.x, ref tMin, ref tMax) ||
            !IntersectSlab(Origin.y, Direction.y, aabb.Min.y, aabb.Max.y, ref tMin, ref tMax) ||
            !IntersectSlab(Origin.z, Direction.z, aabb.Min.z, aabb.Max.z, ref tMin, ref tMax))
        {
            distance = 0.0f;
            return false;
        }

        distance = tMin;
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool Intersects(in OBB obb)
    {
        return Intersects(in obb, out _);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool Intersects(in OBB obb, out float distance)
    {
        var invRot = math.conjugate(obb.Rotation);
        var localRay = new Ray(math.mul(invRot, Origin - obb.Center), math.mul(invRot, Direction));
        var localBox = new AABB(-obb.Extents, obb.Extents);
        return localRay.Intersects(in localBox, out distance);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IntersectSlab(float origin, float dir, float min, float max, ref float tMin, ref float tMax)
    {
        if (math.abs(dir) < 1e-8f)
        {
            return origin >= min && origin <= max;
        }

        var invDir = 1.0f / dir;
        var t1 = (min - origin) * invDir;
        var t2 = (max - origin) * invDir;
        if (t1 > t2)
        {
            (t1, t2) = (t2, t1);
        }

        tMin = math.max(tMin, t1);
        tMax = math.min(tMax, t2);
        return tMin <= tMax;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool Equals(Ray other)
    {
        return Origin.Equals(other.Origin) && Direction.Equals(other.Direction);
    }

    public override readonly bool Equals(object? obj)
    {
        return obj is Ray other && Equals(other);
    }

    public override readonly int GetHashCode()
    {
        return HashCode.Combine(Origin, Direction);
    }

    public static bool operator ==(Ray left, Ray right) => left.Equals(right);
    public static bool operator !=(Ray left, Ray right) => !left.Equals(right);
}
