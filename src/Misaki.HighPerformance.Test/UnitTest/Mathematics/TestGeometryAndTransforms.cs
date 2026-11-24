using Misaki.HighPerformance.Mathematics;
using Misaki.HighPerformance.Mathematics.Geometry;

namespace Misaki.HighPerformance.Test.UnitTest.Mathematics;

[TestClass]
public class TestGeometryAndTransforms
{
    [TestMethod]
    public void TestRayIntersections()
    {
        var ray = new Ray(new float3(0f, 0f, -5f), new float3(0f, 0f, 1f));

        var plane = new Plane(new float3(0f, 0f, -1f), 2f);
        Assert.IsTrue(ray.Intersects(in plane, out var planeDist));
        Assert.AreEqual(7f, planeDist, 1e-5f);

        var sphere = new SphereBounds(new float3(0f, 0f, 0f), 1.5f);
        Assert.IsTrue(ray.Intersects(in sphere, out var sphereDist));
        Assert.AreEqual(3.5f, sphereDist, 1e-5f);

        var aabb = new AABB(new float3(-1f, -1f, -1f), new float3(1f, 1f, 1f));
        Assert.IsTrue(ray.Intersects(in aabb, out var aabbDist));
        Assert.AreEqual(4f, aabbDist, 1e-5f);

        var obb = new OBB(quaternion.RotateY(math.radians(45f)), float3.zero, new float3(1f, 1f, 1f));
        Assert.IsTrue(ray.Intersects(in obb, out var obbDist));
        Assert.AreEqual(5f - math.SQRT2, obbDist, 1e-4f);

        var missRay = new Ray(new float3(5f, 0f, -5f), new float3(0f, 0f, 1f));
        Assert.IsFalse(missRay.Intersects(in sphere, out _));
        Assert.IsFalse(missRay.Intersects(in aabb, out _));
        Assert.IsFalse(missRay.Intersects(in obb, out _));
    }

    [TestMethod]
    public void TestFrustumCulling()
    {
        // Symmetric orthographic-like clip box mapped to [-1..1] x [-1..1] x [0..1]
        var vp = float4x4.identity;
        var frustum = Frustum.CreateFromViewProjection(in vp, zeroToOneDepth: true);

        Assert.IsTrue(frustum.Contains(new float3(0f, 0f, 0.5f)));
        Assert.IsFalse(frustum.Contains(new float3(1.5f, 0f, 0.5f)));
        Assert.IsFalse(frustum.Contains(new float3(0f, 0f, -0.5f)));

        var insideBox = new AABB(new float3(-0.5f, -0.5f, 0.2f), new float3(0.5f, 0.5f, 0.8f));
        var outsideBox = new AABB(new float3(2f, 2f, 0.2f), new float3(3f, 3f, 0.8f));
        Assert.IsTrue(frustum.Intersects(in insideBox));
        Assert.IsFalse(frustum.Intersects(in outsideBox));

        var touchingSphere = new SphereBounds(new float3(1.2f, 0f, 0.5f), 0.3f);
        var farSphere = new SphereBounds(new float3(2.0f, 0f, 0.5f), 0.3f);
        Assert.IsTrue(frustum.Intersects(in touchingSphere));
        Assert.IsFalse(frustum.Intersects(in farSphere));
    }

    [TestMethod]
    public void TestRigidTransformAndDualQuaternion()
    {
        var rot = quaternion.RotateY(math.PI * 0.5f);
        var trans = new float3(3f, -2f, 5f);
        var rt = new RigidTransform(rot, trans);

        var point = new float3(1f, 0f, 0f);
        var expected = math.mul(rt.ToMatrix(), new float4(point, 1f)).xyz;
        var actual = rt.TransformPoint(point);

        Assert.AreEqual(expected.x, actual.x, 1e-5f);
        Assert.AreEqual(expected.y, actual.y, 1e-5f);
        Assert.AreEqual(expected.z, actual.z, 1e-5f);

        var roundTrip = rt.Inverse().TransformPoint(actual);
        Assert.AreEqual(point.x, roundTrip.x, 1e-5f);
        Assert.AreEqual(point.y, roundTrip.y, 1e-5f);
        Assert.AreEqual(point.z, roundTrip.z, 1e-5f);

        var dq = DualQuaternion.Create(in rt);
        var dqPoint = dq.TransformPoint(point);
        Assert.AreEqual(expected.x, dqPoint.x, 1e-5f);
        Assert.AreEqual(expected.y, dqPoint.y, 1e-5f);
        Assert.AreEqual(expected.z, dqPoint.z, 1e-5f);

        var dqRt = dq.ToRigidTransform();
        Assert.AreEqual(trans.x, dqRt.Translation.x, 1e-5f);
        Assert.AreEqual(trans.y, dqRt.Translation.y, 1e-5f);
        Assert.AreEqual(trans.z, dqRt.Translation.z, 1e-5f);

        var dq2 = DualQuaternion.Create(new quaternion(-rot.value), trans);
        var blended = DualQuaternion.Blend(in dq, in dq2, 0.5f);
        var blendedPoint = blended.TransformPoint(point);
        Assert.AreEqual(expected.x, blendedPoint.x, 1e-4f);
        Assert.AreEqual(expected.y, blendedPoint.y, 1e-4f);
        Assert.AreEqual(expected.z, blendedPoint.z, 1e-4f);
    }

    [TestMethod]
    public void TestMorton2DAnd3D()
    {
        var pairs = new (uint x, uint y)[]
        {
            (0u, 0u),
            (1u, 0u),
            (0u, 1u),
            (13u, 27u),
            (65535u, 65535u),
        };

        foreach (var (x, y) in pairs)
        {
            var code = math.morton2D(x, y);
            var decoded = math.unmorton2D(code);
            Assert.AreEqual(x, decoded.x);
            Assert.AreEqual(y, decoded.y);
        }

        Assert.AreEqual(0b00u, math.morton2D(0u, 0u));
        Assert.AreEqual(0b01u, math.morton2D(1u, 0u));
        Assert.AreEqual(0b10u, math.morton2D(0u, 1u));
        Assert.AreEqual(0b11u, math.morton2D(1u, 1u));

        var triples = new (uint x, uint y, uint z)[]
        {
            (0u, 0u, 0u),
            (1u, 2u, 3u),
            (123u, 456u, 789u),
            (1023u, 1023u, 1023u),
        };

        foreach (var (x, y, z) in triples)
        {
            var code = math.morton3D(x, y, z);
            var decoded = math.unmorton3D(code);
            Assert.AreEqual(x, decoded.x);
            Assert.AreEqual(y, decoded.y);
            Assert.AreEqual(z, decoded.z);
        }
    }
}
