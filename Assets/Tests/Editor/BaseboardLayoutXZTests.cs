using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class BaseboardLayoutXZTests
{
    private const float WallThickness = 0.2f;
    private const float BoardThickness = 0.012f;
    private const float Tolerance = 0.0001f;

    // Room spanning x 0..4, z 0..3 drawn on the wall centerlines (counter-clockwise).
    private static readonly IReadOnlyList<Vector3> CenterlineRoom = new List<Vector3>
    {
        new Vector3(0f, 0f, 0f),
        new Vector3(4f, 0f, 0f),
        new Vector3(4f, 0f, 3f),
        new Vector3(0f, 0f, 3f),
    };

    [Test]
    public void BuildRuns_ClosedRoomGetsOneRunPerWallMeetingAtInsideCorners()
    {
        List<BaseboardRun> runs = Build(CenterlineRoom, BoxWalls());

        Assert.That(runs.Count, Is.EqualTo(4));
        BaseboardRun bottom = Find(runs, "bottom");
        AssertPoint(bottom.Start, 0.1f + BoardThickness, 0.1f);
        AssertPoint(bottom.End, 3.9f, 0.1f);
        Assert.That(bottom.Side, Is.EqualTo(WallSide.Left));
        AssertPoint(bottom.InwardNormal, 0f, 1f);

        BaseboardRun right = Find(runs, "right");
        AssertPoint(right.Start, 3.9f, 0.1f + BoardThickness);
        AssertPoint(right.End, 3.9f, 2.9f);
    }

    [Test]
    public void BuildRuns_RoomDrawnOnWallFacesMatchesRoomDrawnOnCenterlines()
    {
        IReadOnlyList<Vector3> faceRoom = new List<Vector3>
        {
            new Vector3(0.1f, 0f, 0.1f),
            new Vector3(3.9f, 0f, 0.1f),
            new Vector3(3.9f, 0f, 2.9f),
            new Vector3(0.1f, 0f, 2.9f),
        };

        List<BaseboardRun> fromCenterline = Build(CenterlineRoom, BoxWalls());
        List<BaseboardRun> fromFaces = Build(faceRoom, BoxWalls());

        Assert.That(fromFaces.Count, Is.EqualTo(fromCenterline.Count));
        for (int i = 0; i < fromFaces.Count; i++)
        {
            Assert.That(fromFaces[i].WallId, Is.EqualTo(fromCenterline[i].WallId));
            AssertPoint(fromFaces[i].Start, fromCenterline[i].Start.x, fromCenterline[i].Start.z);
            AssertPoint(fromFaces[i].End, fromCenterline[i].End.x, fromCenterline[i].End.z);
        }
    }

    [Test]
    public void BuildRuns_SharedWallUsesTheFaceTowardEachRoom()
    {
        List<BaseboardWallInput> walls = new List<BaseboardWallInput> { Wall("shared", 0f, 0f, 4f, 0f) };
        IReadOnlyList<Vector3> roomBelow = new List<Vector3>
        {
            new Vector3(0f, 0f, -3f),
            new Vector3(4f, 0f, -3f),
            new Vector3(4f, 0f, 0f),
            new Vector3(0f, 0f, 0f),
        };

        List<BaseboardRun> above = Build(CenterlineRoom, walls);
        List<BaseboardRun> below = Build(roomBelow, walls);

        Assert.That(above.Count, Is.EqualTo(1));
        Assert.That(above[0].Side, Is.EqualTo(WallSide.Left));
        Assert.That(above[0].Start.z, Is.EqualTo(0.1f).Within(Tolerance));
        Assert.That(below.Count, Is.EqualTo(1));
        Assert.That(below[0].Side, Is.EqualTo(WallSide.Right));
        Assert.That(below[0].Start.z, Is.EqualTo(-0.1f).Within(Tolerance));
        AssertPoint(below[0].InwardNormal, 0f, -1f);
    }

    [Test]
    public void BuildRuns_CutSpansSplitTheRun()
    {
        List<BaseboardWallInput> walls = BoxWalls();
        walls[0] = Wall("bottom", 0f, 0f, 4f, 0f, new Vector2(1f, 2f));

        List<BaseboardRun> runs = Build(CenterlineRoom, walls);

        List<BaseboardRun> bottom = runs.FindAll(run => "bottom" == run.WallId);
        Assert.That(bottom.Count, Is.EqualTo(2));
        AssertPoint(bottom[0].Start, 0.1f + BoardThickness, 0.1f);
        AssertPoint(bottom[0].End, 1f, 0.1f);
        AssertPoint(bottom[1].Start, 2f, 0.1f);
        AssertPoint(bottom[1].End, 3.9f, 0.1f);
    }

    [Test]
    public void BuildRuns_SkipsEdgesWithoutWallsAndLeavesNeighbourEndsAlone()
    {
        List<BaseboardWallInput> walls = BoxWalls();
        walls.RemoveAt(3);

        List<BaseboardRun> runs = Build(CenterlineRoom, walls);

        Assert.That(runs.Count, Is.EqualTo(3));
        AssertPoint(Find(runs, "bottom").Start, 0f, 0.1f);
    }

    [Test]
    public void BuildRuns_ExcludedWallsGetNoRun()
    {
        List<BaseboardRun> runs = Build(CenterlineRoom, BoxWalls(), new HashSet<string> { "bottom" });

        Assert.That(runs.Count, Is.EqualTo(3));
        Assert.That(runs.Exists(run => "bottom" == run.WallId), Is.False);
    }

    [Test]
    public void BuildRuns_RunsFollowTheRoomEvenWhenTheWallIsDrawnBackwards()
    {
        List<BaseboardWallInput> walls = BoxWalls();
        walls[0] = Wall("bottom", 4f, 0f, 0f, 0f);

        BaseboardRun bottom = Find(Build(CenterlineRoom, walls), "bottom");

        Assert.That(bottom.Side, Is.EqualTo(WallSide.Right));
        AssertPoint(bottom.Start, 0.1f + BoardThickness, 0.1f);
        AssertPoint(bottom.End, 3.9f, 0.1f);
    }

    [Test]
    public void BuildRuns_OutsideCornerWrapsByBoardThickness()
    {
        IReadOnlyList<Vector3> lShape = new List<Vector3>
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(4f, 0f, 0f),
            new Vector3(4f, 0f, 2f),
            new Vector3(2f, 0f, 2f),
            new Vector3(2f, 0f, 4f),
            new Vector3(0f, 0f, 4f),
        };
        List<BaseboardWallInput> walls = new List<BaseboardWallInput>
        {
            Wall("a", 0f, 0f, 4f, 0f),
            Wall("b", 4f, 0f, 4f, 2f),
            Wall("c", 4f, 2f, 2f, 2f),
            Wall("d", 2f, 2f, 2f, 4f),
            Wall("e", 2f, 4f, 0f, 4f),
            Wall("f", 0f, 4f, 0f, 0f),
        };

        List<BaseboardRun> runs = Build(lShape, walls);

        Assert.That(runs.Count, Is.EqualTo(6));
        AssertPoint(Find(runs, "c").End, 1.9f - BoardThickness, 1.9f);
        AssertPoint(Find(runs, "d").Start, 1.9f, 1.9f);
    }

    [Test]
    public void BuildRuns_MatchesSkewedHandDrawnEdgeOnBothSidesOfASharedWall()
    {
        // Wall24 and the two rooms around it from a real work state: the bedroom's west edge is skewed by about 1.1°.
        List<BaseboardWallInput> walls = new List<BaseboardWallInput>
        {
            new BaseboardWallInput(
                "wall24",
                new Vector3(4.271985f, 0f, -2.466985f),
                new Vector3(4.271973f, 0f, -34.115585f),
                1.5f,
                0f,
                null),
        };
        IReadOnlyList<Vector3> bedroom = new List<Vector3>
        {
            new Vector3(3.670288f, 0f, -34.115585f),
            new Vector3(31.829149f, 0f, -34.115585f),
            new Vector3(31.829149f, 0f, -2.587319f),
            new Vector3(4.271985f, 0f, -2.587319f),
        };
        IReadOnlyList<Vector3> livingRoom = new List<Vector3>
        {
            new Vector3(-30.505390f, 0f, -34.115593f),
            new Vector3(4.993973f, 0f, -34.115585f),
            new Vector3(4.993973f, 0f, -2.466985f),
            new Vector3(-30.746101f, 0f, -2.466985f),
        };

        List<BaseboardRun> bedroomRuns = Build(bedroom, walls);
        List<BaseboardRun> livingRuns = Build(livingRoom, walls);

        Assert.That(bedroomRuns.Count, Is.EqualTo(1));
        Assert.That(bedroomRuns[0].Side, Is.EqualTo(WallSide.Left));
        Assert.That(bedroomRuns[0].Start.x, Is.EqualTo(5.022f).Within(0.001f));
        Assert.That(livingRuns.Count, Is.EqualTo(1));
        Assert.That(livingRuns[0].Side, Is.EqualTo(WallSide.Right));
        Assert.That(livingRuns[0].Start.x, Is.EqualTo(3.522f).Within(0.001f));
    }

    [Test]
    public void BuildRuns_IgnoresEdgeThatOnlyCrossesTheWallBand()
    {
        // The edge leaves the wall at a steep enough slant that only one end stays within the band.
        List<BaseboardWallInput> walls = new List<BaseboardWallInput> { Wall("bottom", 0f, 0f, 4f, 0f) };
        IReadOnlyList<Vector3> slanted = new List<Vector3>
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(4f, 0f, 0.6f),
            new Vector3(4f, 0f, 3f),
            new Vector3(0f, 0f, 3f),
        };

        Assert.That(Build(slanted, walls), Is.Empty);
    }

    [Test]
    public void SubtractSpans_HandlesUnorderedOverlappingAndOutOfRangeCuts()
    {
        List<Vector2> pieces = new List<Vector2>();

        BaseboardLayoutXZ.SubtractSpans(
            0f,
            10f,
            new List<Vector2> { new Vector2(6f, 5f), new Vector2(1f, 2f), new Vector2(1.5f, 3f), new Vector2(12f, 13f) },
            pieces);

        Assert.That(pieces.Count, Is.EqualTo(3));
        Assert.That(pieces[0], Is.EqualTo(new Vector2(0f, 1f)));
        Assert.That(pieces[1], Is.EqualTo(new Vector2(3f, 5f)));
        Assert.That(pieces[2], Is.EqualTo(new Vector2(6f, 10f)));
    }

    private static List<BaseboardWallInput> BoxWalls()
    {
        return new List<BaseboardWallInput>
        {
            Wall("bottom", 0f, 0f, 4f, 0f),
            Wall("right", 4f, 0f, 4f, 3f),
            Wall("top", 4f, 3f, 0f, 3f),
            Wall("left", 0f, 3f, 0f, 0f),
        };
    }

    private static BaseboardWallInput Wall(string id, float x0, float z0, float x1, float z1, params Vector2[] cuts)
    {
        return new BaseboardWallInput(
            id,
            new Vector3(x0, 0f, z0),
            new Vector3(x1, 0f, z1),
            WallThickness,
            0f,
            cuts);
    }

    private static List<BaseboardRun> Build(
        IReadOnlyList<Vector3> polygon,
        IReadOnlyList<BaseboardWallInput> walls,
        ICollection<string> excluded = null)
    {
        List<BaseboardRun> runs = new List<BaseboardRun>();
        BaseboardLayoutXZ.BuildRuns(polygon, walls, excluded, BoardThickness, runs);
        return runs;
    }

    private static BaseboardRun Find(List<BaseboardRun> runs, string wallId)
    {
        int index = runs.FindIndex(run => wallId == run.WallId);
        Assert.That(index, Is.GreaterThanOrEqualTo(0), $"No run for wall {wallId}");
        return runs[index];
    }

    private static void AssertPoint(Vector3 actual, float x, float z)
    {
        Assert.That(actual.x, Is.EqualTo(x).Within(Tolerance));
        Assert.That(actual.z, Is.EqualTo(z).Within(Tolerance));
    }
}
