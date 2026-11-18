using NUnit.Framework;

public class LinearSpanTests
{
    private const float Tolerance = 0.0001f;

    [Test]
    public void Covers_IncludesEdgesWidenedByMargin()
    {
        // Span [1, 3] around center 2.
        Assert.That(LinearSpan.Covers(1f, 2f, 2f, 0f), Is.True);
        Assert.That(LinearSpan.Covers(3f, 2f, 2f, 0f), Is.True);
        Assert.That(LinearSpan.Covers(0.95f, 2f, 2f, 0f), Is.False);
        Assert.That(LinearSpan.Covers(0.95f, 2f, 2f, 0.1f), Is.True);
        Assert.That(LinearSpan.Covers(3.2f, 2f, 2f, 0.1f), Is.False);
    }

    [Test]
    public void PushOutside_MovesToNearerWidenedEdge()
    {
        Assert.That(LinearSpan.PushOutside(1.5f, 2f, 2f, 0.25f), Is.EqualTo(0.75f).Within(Tolerance));
        Assert.That(LinearSpan.PushOutside(2.5f, 2f, 2f, 0.25f), Is.EqualTo(3.25f).Within(Tolerance));
        Assert.That(LinearSpan.PushOutside(2f, 2f, 2f, 0.25f), Is.EqualTo(3.25f).Within(Tolerance));
    }

    [Test]
    public void PushOutside_LeavesUncoveredDistanceUnchanged()
    {
        Assert.That(LinearSpan.PushOutside(0.5f, 2f, 2f, 0.25f), Is.EqualTo(0.5f));
        Assert.That(LinearSpan.PushOutside(3.5f, 2f, 2f, 0.25f), Is.EqualTo(3.5f));
    }

    [Test]
    public void IsInterior_ExcludesMarginsAtBothEnds()
    {
        Assert.That(LinearSpan.IsInterior(2f, 4f, 0.5f), Is.True);
        Assert.That(LinearSpan.IsInterior(0.5f, 4f, 0.5f), Is.False);
        Assert.That(LinearSpan.IsInterior(3.5f, 4f, 0.5f), Is.False);
    }

    [Test]
    public void ResolveCenterAfterSpanChange_FollowsTheMovedEnd()
    {
        // Wall grows from 10 to 12; the opening sits at 4.
        Assert.That(LinearSpan.ResolveCenterAfterSpanChange(4f, 10f, 12f, false, false, false), Is.EqualTo(4f));
        Assert.That(LinearSpan.ResolveCenterAfterSpanChange(4f, 10f, 12f, true, false, false), Is.EqualTo(6f).Within(Tolerance));
        Assert.That(LinearSpan.ResolveCenterAfterSpanChange(4f, 10f, 12f, false, true, false), Is.EqualTo(4f));
        Assert.That(LinearSpan.ResolveCenterAfterSpanChange(4f, 10f, 12f, true, true, false), Is.EqualTo(4.8f).Within(Tolerance));
        Assert.That(LinearSpan.ResolveCenterAfterSpanChange(4f, 10f, 12f, true, true, true), Is.EqualTo(4f));
    }

    [Test]
    public void ResolveCenterAfterSpanChange_CentersWhenOldLengthIsDegenerate()
    {
        Assert.That(LinearSpan.ResolveCenterAfterSpanChange(0f, 0f, 6f, true, true, false), Is.EqualTo(3f).Within(Tolerance));
    }
}
