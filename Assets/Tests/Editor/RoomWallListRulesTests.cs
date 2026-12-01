using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// The room wall list rules the editor's wall authoring panel and the web editing session share.
public class RoomWallListRulesTests
{
    private static readonly List<string> ContainerRow = new List<string> { "container", "segment-a", "segment-b" };

    [Test]
    public void IsMember_AnyIdOfTheRowCounts()
    {
        Assert.That(RoomWallListRules.IsMember(new HashSet<string> { "segment-b" }, ContainerRow), Is.True);
        Assert.That(RoomWallListRules.IsMember(new List<string> { "other" }, ContainerRow), Is.False);
        Assert.That(RoomWallListRules.IsMember(new List<string>(), ContainerRow), Is.False);
        Assert.That(RoomWallListRules.IsMember(null, ContainerRow), Is.False);
    }

    [Test]
    public void ToggleMember_AddsAndRemovesEveryIdOfTheRowOnce()
    {
        var ids = new List<string> { "other", "segment-a" };

        RoomWallListRules.ToggleMember(ids, ContainerRow, true);
        Assert.That(ids, Is.EqualTo(new[] { "other", "segment-a", "container", "segment-b" }));

        RoomWallListRules.ToggleMember(ids, ContainerRow, false);
        Assert.That(ids, Is.EqualTo(new[] { "other" }));

        RoomWallListRules.ToggleMember(ids, new List<string> { " ", "w" }, true);
        Assert.That(ids, Is.EqualTo(new[] { "other", "w" }), "blank ids are skipped");
    }

    [Test]
    public void ToggledExclusions_OffStoresTheRowsFirstIdAndOnClearsEveryId()
    {
        List<string> off = RoomWallListRules.ToggledExclusions(new List<string> { "other", "segment-a" }, ContainerRow, false);
        List<string> on = RoomWallListRules.ToggledExclusions(off, ContainerRow, true);

        Assert.That(off, Is.EqualTo(new[] { "other", "container" }));
        Assert.That(RoomWallListRules.HasBaseboard(off, ContainerRow), Is.False);
        Assert.That(on, Is.EqualTo(new[] { "other" }));
        Assert.That(RoomWallListRules.HasBaseboard(on, ContainerRow), Is.True);
        Assert.That(RoomWallListRules.HasBaseboard(new List<string>(), ContainerRow), Is.True);
    }

    [Test]
    public void CountRoomsHolding_CountsEachRoomOnce()
    {
        var rooms = new List<IReadOnlyList<string>>
        {
            new List<string> { "container", "segment-a" },
            new List<string> { "other" },
            new List<string>(),
            null,
            new List<string> { "segment-b" },
        };

        Assert.That(RoomWallListRules.CountRoomsHolding(rooms, ContainerRow), Is.EqualTo(2));
        Assert.That(RoomWallListRules.CountRoomsHolding(rooms, new List<string>()), Is.EqualTo(0));
    }

    [Test]
    public void BaseboardRules_RoomEligibilityFollowsModeThenTypeKeywords()
    {
        var keywords = new List<string> { "욕실", " 현관 " };

        Assert.That(BaseboardRules.IsRoomEligible(BaseboardMode.Auto, "거실", keywords), Is.True);
        Assert.That(BaseboardRules.IsRoomEligible(BaseboardMode.Auto, "욕실1", keywords), Is.False);
        Assert.That(BaseboardRules.IsRoomEligible(BaseboardMode.Auto, "", keywords), Is.False, "an untyped room stays bare");
        Assert.That(BaseboardRules.IsRoomEligible(BaseboardMode.ForceOn, "욕실1", keywords), Is.True);
        Assert.That(BaseboardRules.IsRoomEligible(BaseboardMode.ForceOff, "거실", keywords), Is.False);
        Assert.That(BaseboardRules.FindExcludingKeyword("현관", keywords), Is.EqualTo("현관"));
    }

    [Test]
    public void BaseboardRules_DoorsAndLowWindowsCutTheBaseboard()
    {
        Assert.That(BaseboardRules.ShouldCutOpening(true, 1f, 0f, 0.08f), Is.True);
        Assert.That(BaseboardRules.ShouldCutOpening(false, 0.05f, 0f, 0.08f), Is.True);
        Assert.That(BaseboardRules.ShouldCutOpening(false, 0.9f, 0f, 0.08f), Is.False);

        Vector2 span = BaseboardRules.CutSpan(2f, 1f, 0.1f);
        Assert.That(span.x, Is.EqualTo(1.4f).Within(1e-5f));
        Assert.That(span.y, Is.EqualTo(2.6f).Within(1e-5f));
        Assert.That(BaseboardRules.CutSpan(2f, 1f, -1f).x, Is.EqualTo(1.5f).Within(1e-5f), "a negative margin counts as none");
    }

    [Test]
    public void CollectCandidateWallIds_ListsWallsAlongTheRoomOnce()
    {
        var room = new List<Vector3>
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(4f, 0f, 0f),
            new Vector3(4f, 0f, 3f),
            new Vector3(0f, 0f, 3f),
        };
        var walls = new List<BaseboardWallInput>
        {
            new BaseboardWallInput("bottom", new Vector3(0f, 0f, 0f), new Vector3(4f, 0f, 0f), 0.2f, 0f, null),
            new BaseboardWallInput("right", new Vector3(4f, 0f, 0f), new Vector3(4f, 0f, 3f), 0.2f, 0f, null),
            new BaseboardWallInput("far", new Vector3(10f, 0f, 0f), new Vector3(10f, 0f, 3f), 0.2f, 0f, null),
            new BaseboardWallInput(
                "door",
                new Vector3(0f, 0f, 3f),
                new Vector3(4f, 0f, 3f),
                0.2f,
                0f,
                new List<Vector2> { new Vector2(-1f, 5f) }),
        };
        var results = new List<string> { "stale" };

        BaseboardLayoutXZ.CollectCandidateWallIds(room, walls, 0.012f, results);

        Assert.That(results, Is.EquivalentTo(new[] { "bottom", "right" }), "far away and fully cut walls are no candidates");
    }
}
