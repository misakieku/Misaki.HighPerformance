using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Misaki.HighPerformance.Mathematics.Geometry;

/// <summary>
/// Represents a 6-plane viewing frustum whose normals point inward (positive signed distance is inside).
/// </summary>
public struct Frustum
{
    public Plane Left
    {
        get; set;
    }

    public Plane Right
    {
        get; set;
    }

    public Plane Bottom
    {
        get; set;
    }

    public Plane Top
    {
        get; set;
    }

    public Plane Near
    {
        get; set;
    }

    public Plane Far
    {
        get; set;
    }

    [UnscopedRef]
    public ref Plane this[int index]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            return ref Unsafe.Add(ref Unsafe.As<Frustum, Plane>(ref this), index);
        }
    }

    /// <summary>
    /// Extracts the 6 normalized frustum planes from a column-major view-projection matrix (<c>clip = M * v</c>).
    /// </summary>
    /// <param name="viewProjection">The combined view-projection matrix.</param>
    /// <param name="zeroToOneDepth">True for DirectX/Vulkan [0, 1] depth; false for OpenGL [-1, 1] depth.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Frustum CreateFromViewProjection(in float4x4 viewProjection, bool zeroToOneDepth = true)
    {
        var r0 = new float4(viewProjection.c0.x, viewProjection.c1.x, viewProjection.c2.x, viewProjection.c3.x);
        var r1 = new float4(viewProjection.c0.y, viewProjection.c1.y, viewProjection.c2.y, viewProjection.c3.y);
        var r2 = new float4(viewProjection.c0.z, viewProjection.c1.z, viewProjection.c2.z, viewProjection.c3.z);
        var r3 = new float4(viewProjection.c0.w, viewProjection.c1.w, viewProjection.c2.w, viewProjection.c3.w);

        return new Frustum
        {
            Left = new Plane { normalAndDistance = Plane.Normalize(r3 + r0) },
            Right = new Plane { normalAndDistance = Plane.Normalize(r3 - r0) },
            Bottom = new Plane { normalAndDistance = Plane.Normalize(r3 + r1) },
            Top = new Plane { normalAndDistance = Plane.Normalize(r3 - r1) },
            Near = new Plane { normalAndDistance = Plane.Normalize(zeroToOneDepth ? r2 : r3 + r2) },
            Far = new Plane { normalAndDistance = Plane.Normalize(r3 - r2) },
        };
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool Contains(float3 point)
    {
        var p4 = new float4(point, 1.0f);
        return math.dot(Left.normalAndDistance, p4) >= 0.0f &&
               math.dot(Right.normalAndDistance, p4) >= 0.0f &&
               math.dot(Bottom.normalAndDistance, p4) >= 0.0f &&
               math.dot(Top.normalAndDistance, p4) >= 0.0f &&
               math.dot(Near.normalAndDistance, p4) >= 0.0f &&
               math.dot(Far.normalAndDistance, p4) >= 0.0f;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool Intersects(in SphereBounds sphere)
    {
        var c4 = new float4(sphere.Center, 1.0f);
        var negRadius = -sphere.Radius;

        return math.dot(Left.normalAndDistance, c4) >= negRadius &&
               math.dot(Right.normalAndDistance, c4) >= negRadius &&
               math.dot(Bottom.normalAndDistance, c4) >= negRadius &&
               math.dot(Top.normalAndDistance, c4) >= negRadius &&
               math.dot(Near.normalAndDistance, c4) >= negRadius &&
               math.dot(Far.normalAndDistance, c4) >= negRadius;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool Intersects(in AABB aabb)
    {
        var center = aabb.Center;
        var extents = aabb.HalfExtents;

        return PlaneIntersectsAABB(Left, center, extents) &&
               PlaneIntersectsAABB(Right, center, extents) &&
               PlaneIntersectsAABB(Bottom, center, extents) &&
               PlaneIntersectsAABB(Top, center, extents) &&
               PlaneIntersectsAABB(Near, center, extents) &&
               PlaneIntersectsAABB(Far, center, extents);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool Intersects(in OBB obb)
    {
        var rot = new float3x3(obb.Rotation);
        return PlaneIntersectsOBB(Left, obb.Center, obb.Extents, in rot) &&
               PlaneIntersectsOBB(Right, obb.Center, obb.Extents, in rot) &&
               PlaneIntersectsOBB(Bottom, obb.Center, obb.Extents, in rot) &&
               PlaneIntersectsOBB(Top, obb.Center, obb.Extents, in rot) &&
               PlaneIntersectsOBB(Near, obb.Center, obb.Extents, in rot) &&
               PlaneIntersectsOBB(Far, obb.Center, obb.Extents, in rot);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool PlaneIntersectsAABB(Plane plane, float3 center, float3 extents)
    {
        var n = plane.normalAndDistance.xyz;
        var dist = math.dot(n, center) + plane.normalAndDistance.w;
        var radius = math.dot(math.abs(n), extents);
        return dist + radius >= 0.0f;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool PlaneIntersectsOBB(Plane plane, float3 center, float3 extents, in float3x3 rot)
    {
        var n = plane.normalAndDistance.xyz;
        var dist = math.dot(n, center) + plane.normalAndDistance.w;
        var radius = math.abs(math.dot(n, rot.c0)) * extents.x +
                     math.abs(math.dot(n, rot.c1)) * extents.y +
                     math.abs(math.dot(n, rot.c2)) * extents.z;
        return dist + radius >= 0.0f;
    }
}
