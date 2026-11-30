using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Pins the room editing rules shared by the editor's room tools and the web version: preparing a drawn outline,
// closing and extending a draft, picking, moving, relabelling and the Shift wall-face snap. The same file also runs
// in core/LH.Core.Tests.
public class RoomEditRulesTests
{
    private const float Tolerance = 1e-4f;
    private const float MinimumEdge = 0.1f;

    private static List<Vector3> Square(float x, float z, float size)
    {
        return new List<Vector3>
        {
            new Vector3(x, 0f, z),
            new Vector3(x + size, 0f, z),
            new Vector3(x + size, 0f, z + size),
            new Vector3(x, 0f, z + size),
        };
    }

    [Test]
    public void TryPreparePolygon_CleansUpAValidOutline()
    {
        var drawn = Square(0f, 0f, 10f);
        drawn.Insert(1, new Vector3(5f, 0f, 0f));

        bool ok = RoomEditRules.TryPreparePolygon(drawn, MinimumEdge, null, out List<Vector3> sanitized, out int equivalent);

        Assert.That(ok, Is.True);
        Assert.That(sanitized, Has.Count.EqualTo(4), "the point on a straight edge is dropped");
        Assert.That(equivalent, Is.EqualTo(-1));
    }

    [Test]
    public void TryPreparePolygon_RefusesSelfCrossingAndTinyOutlines()
    {
        var bowTie = new List<Vector3> { Vector3.zero, new Vector3(10f, 0f, 10f), new Vector3(10f, 0f, 0f), new Vector3(0f, 0f, 10f) };
        var tiny = Square(0f, 0f, 0.05f);

        Assert.That(RoomEditRules.TryPreparePolygon(bowTie, MinimumEdge, null, out _, out _), Is.False);
        Assert.That(RoomEditRules.TryPreparePolygon(tiny, MinimumEdge, null, out _, out _), Is.False);
    }

    [Test]
    public void TryPreparePolygon_FindsAnExistingRoomWithTheSameOutline()
    {
        var existing = new List<IReadOnlyList<Vector3>> { Square(20f, 0f, 5f), Square(0f, 0f, 10f) };
        var shifted = Square(0f, 0f, 10f);
        shifted.Add(shifted[0]);
        shifted.RemoveAt(0);

        RoomEditRules.TryPreparePolygon(shifted, MinimumEdge, existing, out _, out int equivalent);

        Assert.That(equivalent, Is.EqualTo(1));
    }

    [Test]
    public void Draft_ClosesNearTheFirstPointAndSkipsTooShortEdges()
    {
        var draft = new List<Vector3> { Vector3.zero, new Vector3(10f, 0f, 0f), new Vector3(10f, 0f, 10f) };

        Assert.That(RoomEditRules.ShouldClosePolygon(draft, new Vector3(0.1f, 0f, 0.1f), 0.2f), Is.True);
        Assert.That(RoomEditRules.ShouldClosePolygon(draft, new Vector3(0.3f, 0f, 0f), 0.2f), Is.False);
        Assert.That(RoomEditRules.ShouldClosePolygon(draft.GetRange(0, 2), Vector3.zero, 0.2f), Is.False, "needs three points");
        Assert.That(RoomEditRules.CanAppendVertex(draft, new Vector3(10.05f, 0f, 10f), MinimumEdge), Is.False);
        Assert.That(RoomEditRules.CanAppendVertex(draft, new Vector3(5f, 0f, 10f), MinimumEdge), Is.True);
        Assert.That(RoomEditRules.CanAppendVertex(new List<Vector3>(), Vector3.zero, MinimumEdge), Is.True);
    }

    [Test]
    public void PickRoom_TakesTheSmallestRoomHoldingThePoint()
    {
        var rooms = new List<IReadOnlyList<Vector3>> { Square(0f, 0f, 20f), Square(2f, 2f, 5f), Square(30f, 0f, 5f) };

        Assert.That(RoomEditRules.PickRoom(new Vector3(3f, 0f, 3f), rooms), Is.EqualTo(1));
        Assert.That(RoomEditRules.PickRoom(new Vector3(15f, 0f, 15f), rooms), Is.EqualTo(0));
        Assert.That(RoomEditRules.PickRoom(new Vector3(-5f, 0f, 0f), rooms), Is.EqualTo(-1));
    }

    [Test]
    public void Translate_MovesEveryCornerByTheFlatDragOffset()
    {
        List<Vector3> moved = RoomEditRules.Translate(Square(0f, 0f, 10f), new Vector3(1f, 0f, 1f), new Vector3(4f, 5f, -1f));

        Assert.That(moved[0].x, Is.EqualTo(3f).Within(Tolerance));
        Assert.That(moved[0].y, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(moved[0].z, Is.EqualTo(-2f).Within(Tolerance));
        Assert.That(moved[2].x, Is.EqualTo(13f).Within(Tolerance));
    }

    [Test]
    public void TryMoveVertex_RefusesAnOutlineThatCrossesItself()
    {
        List<Vector3> square = Square(0f, 0f, 10f);

        Assert.That(RoomEditRules.TryMoveVertex(square, 2, new Vector3(12f, 0f, 14f), MinimumEdge, out List<Vector3> moved), Is.True);
        Assert.That(moved[2].x, Is.EqualTo(12f).Within(Tolerance));
        Assert.That(RoomEditRules.TryMoveVertex(square, 1, new Vector3(-5f, 0f, 5f), MinimumEdge, out List<Vector3> crossed), Is.False);
        Assert.That(crossed, Is.Null);
        Assert.That(square[2].x, Is.EqualTo(10f), "the source outline is left alone");
    }

    [Test]
    public void CodeAfterTypeChange_WritesTheTypeCodeOrKeepsTheCurrentOne()
    {
        Assert.That(RoomEditRules.CodeAfterTypeChange("17", true, 3), Is.EqualTo("3"));
        Assert.That(RoomEditRules.CodeAfterTypeChange("17", false, 0), Is.EqualTo("17"));
    }

    [Test]
    public void ResolveMetadata_KeepsNullCodesAndFallsBackToDefaultTextures()
    {
        var current = new RoomMetadata { Name = "a", TypeKey = "t", RoomCode = "5", NativeCode = "n", FloorTextureCode = "F009", CeilingTextureCode = "C009" };

        RoomMetadata kept = RoomEditRules.ResolveMetadata(current, "b", null, null, null, null, null, "F001", "C001");
        RoomMetadata cleared = RoomEditRules.ResolveMetadata(current, "b", "t", "6", "m", " ", "", "F001", "C001");

        Assert.That(kept.Name, Is.EqualTo("b"));
        Assert.That(kept.TypeKey, Is.Empty, "a missing type becomes empty");
        Assert.That(kept.RoomCode, Is.EqualTo("5"));
        Assert.That(kept.NativeCode, Is.EqualTo("n"));
        Assert.That(kept.FloorTextureCode, Is.EqualTo("F009"));
        Assert.That(cleared.RoomCode, Is.EqualTo("6"));
        Assert.That(cleared.FloorTextureCode, Is.EqualTo("F001"));
        Assert.That(cleared.CeilingTextureCode, Is.EqualTo("C001"));
    }

    [Test]
    public void WallFaceSnap_LandsOnTheClosestFaceOfAThickWall()
    {
        var center = new WallSnapSegment { start = Vector3.zero, end = new Vector3(10f, 0f, 0f) };
        var faces = new List<WallSnapSegment>();
        RoomEditRules.AddWallFaceSegments(center, 0.75f, new Vector3(0f, 0f, -1f), faces);

        bool snapped = RoomEditRules.TryClosestWallFacePoint(new Vector3(4f, 0f, 3f), faces, 10f, out Vector3 point);

        Assert.That(faces, Has.Count.EqualTo(2));
        Assert.That(snapped, Is.True);
        Assert.That(point.x, Is.EqualTo(4f).Within(Tolerance));
        Assert.That(point.z, Is.EqualTo(0.75f).Within(Tolerance));
        Assert.That(RoomEditRules.TryClosestWallFacePoint(new Vector3(4f, 0f, 300f), faces, 10f, out _), Is.True, "the editor's distance limit never applies");
    }
}
