using NUnit.Framework;
using UnityEngine;

public class SegmentXZTests
{
    private const float Tolerance = 0.0001f;

    [Test]
    public void DistancePointToSegmentSqr_IgnoresHeightAndClampsToEndpoints()
    {
        Vector3 start = new Vector3(0f, 0f, 0f);
        Vector3 end = new Vector3(4f, 0f, 0f);

        Assert.That(SegmentXZ.DistancePointToSegmentSqr(new Vector3(2f, 9f, 3f), start, end), Is.EqualTo(9f).Within(Tolerance));
        Assert.That(SegmentXZ.DistancePointToSegmentSqr(new Vector3(-3f, 0f, 4f), start, end), Is.EqualTo(25f).Within(Tolerance));
        Assert.That(SegmentXZ.DistancePointToSegmentSqr(new Vector3(7f, 0f, 0f), start, end), Is.EqualTo(9f).Within(Tolerance));
    }

    [Test]
    public void DistancePointToSegmentSqr_TreatsZeroLengthSegmentAsPoint()
    {
        Vector3 point = new Vector3(1f, 0f, 1f);

        Assert.That(SegmentXZ.DistancePointToSegmentSqr(new Vector3(4f, 5f, 5f), point, point), Is.EqualTo(25f).Within(Tolerance));
    }

    [Test]
    public void ClosestPoint_ProjectsInsideTheSegmentAndKeepsThePointHeight()
    {
        Vector3 closest = SegmentXZ.ClosestPoint(new Vector3(2f, 7f, 3f), new Vector3(0f, 1f, 0f), new Vector3(4f, 1f, 0f));

        Assert.That(closest.x, Is.EqualTo(2f).Within(Tolerance));
        Assert.That(closest.y, Is.EqualTo(7f).Within(Tolerance));
        Assert.That(closest.z, Is.EqualTo(0f).Within(Tolerance));
    }

    [Test]
    public void ClosestPoint_ClampsToTheNearerEnd()
    {
        Vector3 start = new Vector3(0f, 0f, 0f);
        Vector3 end = new Vector3(0f, 0f, 4f);

        Assert.That(SegmentXZ.ClosestPoint(new Vector3(1f, 0f, -3f), start, end), Is.EqualTo(start));
        Assert.That(SegmentXZ.ClosestPoint(new Vector3(-1f, 0f, 9f), start, end), Is.EqualTo(end));
    }

    [Test]
    public void ClosestPoint_TreatsZeroLengthSegmentAsItsStart()
    {
        Vector3 point = new Vector3(1f, 0f, 1f);

        Vector3 closest = SegmentXZ.ClosestPoint(new Vector3(5f, 2f, 5f), point, point);

        Assert.That(closest, Is.EqualTo(new Vector3(1f, 2f, 1f)));
    }

    [Test]
    public void TryProjectInteriorPoint_ProjectsOntoSegmentAndKeepsStartHeight()
    {
        bool ok = SegmentXZ.TryProjectInteriorPoint(
            new Vector3(0f, 1f, 0f),
            new Vector3(4f, 1f, 0f),
            new Vector3(1.5f, 7f, 2f),
            0.5f,
            out Vector3 projected);

        Assert.That(ok, Is.True);
        Assert.That(projected.x, Is.EqualTo(1.5f).Within(Tolerance));
        Assert.That(projected.y, Is.EqualTo(1f).Within(Tolerance));
        Assert.That(projected.z, Is.EqualTo(0f).Within(Tolerance));
    }

    [Test]
    public void TryProjectInteriorPoint_FailsNearEndsAndOnShortSegments()
    {
        Vector3 start = Vector3.zero;
        Vector3 end = new Vector3(4f, 0f, 0f);

        Assert.That(SegmentXZ.TryProjectInteriorPoint(start, end, new Vector3(0.5f, 0f, 0f), 0.5f, out _), Is.False);
        Assert.That(SegmentXZ.TryProjectInteriorPoint(start, end, new Vector3(3.6f, 0f, 0f), 0.5f, out _), Is.False);
        Assert.That(SegmentXZ.TryProjectInteriorPoint(start, new Vector3(1f, 0f, 0f), new Vector3(0.5f, 0f, 0f), 0.5f, out _), Is.False);
    }

    [Test]
    public void TryPushFromAnchorToMinimumLength_LeavesFarPointsAlone()
    {
        Vector3 desired = new Vector3(3f, 2f, 0f);

        bool pushed = SegmentXZ.TryPushFromAnchorToMinimumLength(desired, Vector3.zero, Vector3.left, 1f, out Vector3 result);

        Assert.That(pushed, Is.False);
        Assert.That(result, Is.EqualTo(desired));
    }

    [Test]
    public void TryPushFromAnchorToMinimumLength_PushesAlongDesiredDirection()
    {
        bool pushed = SegmentXZ.TryPushFromAnchorToMinimumLength(
            new Vector3(0f, 2f, 0.3f),
            Vector3.zero,
            Vector3.left,
            1f,
            out Vector3 result);

        Assert.That(pushed, Is.True);
        Assert.That(result.x, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(result.y, Is.EqualTo(2f).Within(Tolerance));
        Assert.That(result.z, Is.EqualTo(1f).Within(Tolerance));
    }

    [Test]
    public void TryPushFromAnchorToMinimumLength_UsesFallbackThenPositiveX()
    {
        Vector3 anchor = new Vector3(1f, 0f, 1f);

        SegmentXZ.TryPushFromAnchorToMinimumLength(anchor, anchor, new Vector3(0f, 5f, -2f), 2f, out Vector3 withFallback);
        SegmentXZ.TryPushFromAnchorToMinimumLength(anchor, anchor, Vector3.zero, 2f, out Vector3 withoutFallback);

        Assert.That(withFallback.x, Is.EqualTo(1f).Within(Tolerance));
        Assert.That(withFallback.z, Is.EqualTo(-1f).Within(Tolerance));
        Assert.That(withoutFallback.x, Is.EqualTo(3f).Within(Tolerance));
        Assert.That(withoutFallback.z, Is.EqualTo(1f).Within(Tolerance));
    }
}
