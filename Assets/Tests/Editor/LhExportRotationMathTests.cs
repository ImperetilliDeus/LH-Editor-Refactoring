using System;
using NUnit.Framework;
using UnityEngine;

// The managed rotation maths stands in for Unity's native Quaternion code outside the engine. These cases
// measure how far the two drift apart; the export only needs agreement to well below what the viewer shows.
public class LhExportRotationMathTests
{
    private const float AngleTolerance = 1e-3f;
    private const float VectorTolerance = 1e-5f;

    private static readonly ILhExportRotationMath Managed = LhExportRotationMath.Instance;

    [Test]
    public void FromToRotation_MatchesUnityForWallDirections()
    {
        var random = new System.Random(61);
        for (int i = 0; i < 2000; i++)
        {
            float angle = (float)(random.NextDouble() * Math.PI * 2.0);
            Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            AssertSameRotation(Quaternion.FromToRotation(Vector3.right, direction), Managed.FromToRotation(Vector3.right, direction), $"direction {direction}");
        }

        foreach (Vector3 direction in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
        {
            AssertSameRotation(Quaternion.FromToRotation(Vector3.right, direction), Managed.FromToRotation(Vector3.right, direction), $"direction {direction}");
        }
    }

    [Test]
    public void FromToRotation_MatchesUnityForArbitraryDirections()
    {
        var random = new System.Random(62);
        for (int i = 0; i < 2000; i++)
        {
            Vector3 from = RandomDirection(random);
            Vector3 to = RandomDirection(random);
            Quaternion expected = Quaternion.FromToRotation(from, to);
            LhExportRotation actual = Managed.FromToRotation(from, to);
            AssertVectorsClose(expected * from, Rotate(actual, from), $"from {from} to {to}");
        }
    }

    [Test]
    public void EulerAngles_MatchUnityAwayFromGimbalLock()
    {
        var random = new System.Random(63);
        int compared = 0;
        while (compared < 2000)
        {
            Quaternion rotation = RandomRotation(random);
            if (Mathf.Abs(2f * (rotation.w * rotation.x - rotation.y * rotation.z)) > 0.99f)
            {
                continue;
            }

            compared++;
            Vector3 expected = rotation.eulerAngles;
            Vector3 actual = Managed.EulerAngles(UnityExportRotationMathForTests.ToExport(rotation));
            AssertAnglesClose(expected, actual, $"rotation {rotation}");
        }
    }

    [Test]
    public void EulerAngles_MatchUnityForYawOnlyRotations()
    {
        for (int degrees = -720; degrees <= 720; degrees += 15)
        {
            Quaternion rotation = Quaternion.Euler(0f, degrees, 0f);
            AssertAnglesClose(rotation.eulerAngles, Managed.EulerAngles(UnityExportRotationMathForTests.ToExport(rotation)), $"yaw {degrees}");
        }
    }

    [Test]
    public void InverseRotateAndInverseMultiply_MatchUnity()
    {
        var random = new System.Random(64);
        for (int i = 0; i < 2000; i++)
        {
            Quaternion root = RandomRotation(random);
            Quaternion target = RandomRotation(random);
            Vector3 vector = RandomDirection(random) * (float)(random.NextDouble() * 50.0);

            AssertVectorsClose(Quaternion.Inverse(root) * vector, Managed.InverseRotate(UnityExportRotationMathForTests.ToExport(root), vector), "inverse rotate");
            Quaternion expected = Quaternion.Inverse(root) * target;
            LhExportRotation actual = Managed.InverseMultiply(UnityExportRotationMathForTests.ToExport(root), UnityExportRotationMathForTests.ToExport(target));
            AssertSameRotation(expected, actual, "inverse multiply");
        }
    }

    [Test]
    public void LookRotation_MatchesUnityForFlatDirections()
    {
        var random = new System.Random(64);
        for (int i = 0; i < 2000; i++)
        {
            float angle = (float)(random.NextDouble() * Math.PI * 2.0);
            Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 3f;
            AssertSameRotation(Quaternion.LookRotation(direction, Vector3.up), LhExportRotationMath.LookRotation(direction), $"direction {direction}");
        }

        foreach (Vector3 direction in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
        {
            AssertSameRotation(Quaternion.LookRotation(direction, Vector3.up), LhExportRotationMath.LookRotation(direction), $"direction {direction}");
        }
    }

    [Test]
    public void Euler_MatchesUnity()
    {
        var random = new System.Random(65);
        for (int i = 0; i < 2000; i++)
        {
            Vector3 degrees = new Vector3((float)random.NextDouble() * 360f, (float)random.NextDouble() * 360f, (float)random.NextDouble() * 360f);
            AssertSameRotation(Quaternion.Euler(degrees), LhExportRotationMath.Euler(degrees), $"degrees {degrees}");
        }
    }

    private static void AssertSameRotation(Quaternion expected, LhExportRotation actual, string label)
    {
        float sign = expected.x * actual.x + expected.y * actual.y + expected.z * actual.z + expected.w * actual.w < 0f ? -1f : 1f;
        Assert.That(actual.x * sign, Is.EqualTo(expected.x).Within(VectorTolerance), label + " x");
        Assert.That(actual.y * sign, Is.EqualTo(expected.y).Within(VectorTolerance), label + " y");
        Assert.That(actual.z * sign, Is.EqualTo(expected.z).Within(VectorTolerance), label + " z");
        Assert.That(actual.w * sign, Is.EqualTo(expected.w).Within(VectorTolerance), label + " w");
    }

    private static void AssertVectorsClose(Vector3 expected, Vector3 actual, string label)
    {
        float scale = Mathf.Max(1f, expected.magnitude);
        Assert.That((expected - actual).magnitude, Is.LessThanOrEqualTo(VectorTolerance * scale), $"{label}: expected {expected:F7}, actual {actual:F7}");
    }

    private static void AssertAnglesClose(Vector3 expected, Vector3 actual, string label)
    {
        Assert.That(Mathf.Abs(Mathf.DeltaAngle(expected.x, actual.x)), Is.LessThanOrEqualTo(AngleTolerance), $"{label}: x {expected.x} vs {actual.x}");
        Assert.That(Mathf.Abs(Mathf.DeltaAngle(expected.y, actual.y)), Is.LessThanOrEqualTo(AngleTolerance), $"{label}: y {expected.y} vs {actual.y}");
        Assert.That(Mathf.Abs(Mathf.DeltaAngle(expected.z, actual.z)), Is.LessThanOrEqualTo(AngleTolerance), $"{label}: z {expected.z} vs {actual.z}");
    }

    private static Vector3 Rotate(LhExportRotation rotation, Vector3 vector)
    {
        return UnityExportRotationMathForTests.ToUnity(rotation) * vector;
    }

    private static Vector3 RandomDirection(System.Random random)
    {
        while (true)
        {
            var vector = new Vector3((float)(random.NextDouble() * 2.0 - 1.0), (float)(random.NextDouble() * 2.0 - 1.0), (float)(random.NextDouble() * 2.0 - 1.0));
            if (vector.sqrMagnitude > 0.01f && vector.sqrMagnitude <= 1f)
            {
                return vector.normalized;
            }
        }
    }

    private static Quaternion RandomRotation(System.Random random)
    {
        return Quaternion.AngleAxis((float)(random.NextDouble() * 360.0), RandomDirection(random));
    }

    // UnityExportRotationMath lives in Assembly-CSharp, which this test assembly cannot reference.
    private static class UnityExportRotationMathForTests
    {
        public static LhExportRotation ToExport(Quaternion rotation)
        {
            return new LhExportRotation(rotation.x, rotation.y, rotation.z, rotation.w);
        }

        public static Quaternion ToUnity(LhExportRotation rotation)
        {
            return new Quaternion(rotation.x, rotation.y, rotation.z, rotation.w);
        }
    }
}
