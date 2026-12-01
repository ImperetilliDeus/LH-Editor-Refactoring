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
    public void BuildRuns_SkipsEdgesWithoutWallsAndRunsNeighboursToWhereTheyAreDrawn()
    {
        List<BaseboardWallInput> walls = BoxWalls();
        walls.RemoveAt(3);

        List<BaseboardRun> runs = Build(CenterlineRoom, walls);

        // With no wall to join, the bottom wall is drawn half its thickness past its end, and so is its board.
        Assert.That(runs.Count, Is.EqualTo(3));
        AssertPoint(Find(runs, "bottom").Start, -0.1f, 0.1f);
    }

    [Test]
    public void BuildRuns_CoversTheEndCapWhereAWallMeetsAnotherAtTheRoomsEdge()
    {
        // The room's top edge runs past the end of its wall, where a wall going away from the room starts.
        // The editor draws the top wall on to that wall's far face, and the board follows it.
        List<BaseboardWallInput> walls = new List<BaseboardWallInput>
        {
            Wall("bottom", 0f, 0f, 6f, 0f),
            Wall("right", 6f, 0f, 6f, 4f),
            Wall("top", 3f, 4f, 0f, 4f),
            Wall("left", 0f, 4f, 0f, 0f),
            Wall("away", 3f, 4f, 3f, 7f),
        };
        IReadOnlyList<Vector3> room = new List<Vector3>
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(6f, 0f, 0f),
            new Vector3(6f, 0f, 4f),
            new Vector3(0f, 0f, 4f),
        };

        List<BaseboardRun> runs = Build(room, walls);

        AssertBoardsNeitherOverlapNorEnterWalls(runs, walls);
        AssertSpanX(FindFace(runs, "top", 3.9f), 0.1f, 3.1f);
        Assert.That(runs.Exists(run => "away" == run.WallId), Is.False);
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
    public void BuildRuns_WrapsAShortWallStandingInsideTheRoom()
    {
        // The room folds around a short wall that continues an outline wall into the room, with its far end free.
        IReadOnlyList<Vector3> room = new List<Vector3>
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(6f, 0f, 0f),
            new Vector3(6f, 0f, 3f),
            new Vector3(4f, 0f, 3f),
            new Vector3(4f, 0f, 5f),
            new Vector3(0f, 0f, 5f),
        };
        List<BaseboardWallInput> walls = new List<BaseboardWallInput>
        {
            Wall("bottom", 0f, 0f, 6f, 0f),
            Wall("right", 6f, 0f, 6f, 3f),
            Wall("east", 6f, 3f, 4f, 3f),
            Wall("north", 4f, 3f, 4f, 5f),
            Wall("top", 4f, 5f, 0f, 5f),
            Wall("left", 0f, 5f, 0f, 0f),
            Wall("stub", 4f, 3f, 2.5f, 3f),
        };

        List<BaseboardRun> runs = Build(room, walls);

        AssertBoardsNeitherOverlapNorEnterWalls(runs, walls);
        AssertSpanX(FindFace(runs, "stub", 3.1f), 2.4f - BoardThickness, 3.9f - BoardThickness);
        AssertSpanX(FindFace(runs, "stub", 2.9f), 2.4f - BoardThickness, 3.9f - BoardThickness);
        AssertEndCap(runs, "stub", 2.4f);
        Assert.That(MinZ(runs.FindAll(run => "north" == run.WallId)), Is.EqualTo(3.1f).Within(Tolerance));
    }

    [Test]
    public void BuildRuns_WrapsAShortWallStandingInsideTheMirroredRoom()
    {
        // The same room mirrored, so the outline reaches the short wall's joint from the other direction.
        IReadOnlyList<Vector3> room = new List<Vector3>
        {
            new Vector3(6f, 0f, 5f),
            new Vector3(2f, 0f, 5f),
            new Vector3(2f, 0f, 3f),
            new Vector3(0f, 0f, 3f),
            new Vector3(0f, 0f, 0f),
            new Vector3(6f, 0f, 0f),
        };
        List<BaseboardWallInput> walls = new List<BaseboardWallInput>
        {
            Wall("top", 6f, 5f, 2f, 5f),
            Wall("north", 2f, 5f, 2f, 3f),
            Wall("west", 2f, 3f, 0f, 3f),
            Wall("left", 0f, 3f, 0f, 0f),
            Wall("bottom", 0f, 0f, 6f, 0f),
            Wall("right", 6f, 0f, 6f, 5f),
            Wall("stub", 2f, 3f, 3.5f, 3f),
        };

        List<BaseboardRun> runs = Build(room, walls);

        AssertBoardsNeitherOverlapNorEnterWalls(runs, walls);
        AssertSpanX(FindFace(runs, "stub", 3.1f), 2.1f + BoardThickness, 3.6f + BoardThickness);
        AssertSpanX(FindFace(runs, "stub", 2.9f), 2.1f, 3.6f + BoardThickness);
        AssertEndCap(runs, "stub", 3.6f);
        Assert.That(MinZ(runs.FindAll(run => "north" == run.WallId)), Is.EqualTo(3.1f).Within(Tolerance));
    }

    [Test]
    public void CollectCandidateWallIds_IncludesWallsStandingInsideTheRoom()
    {
        IReadOnlyList<Vector3> room = new List<Vector3>
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(6f, 0f, 0f),
            new Vector3(6f, 0f, 5f),
            new Vector3(0f, 0f, 5f),
        };
        List<BaseboardWallInput> walls = new List<BaseboardWallInput>
        {
            Wall("bottom", 0f, 0f, 6f, 0f),
            Wall("right", 6f, 0f, 6f, 5f),
            Wall("top", 6f, 5f, 0f, 5f),
            Wall("left", 0f, 5f, 0f, 0f),
            Wall("stub", 6f, 2.5f, 4f, 2.5f),
            Wall("outside", 8f, 0f, 8f, 5f),
        };
        List<string> candidates = new List<string>();

        BaseboardLayoutXZ.CollectCandidateWallIds(room, walls, BoardThickness, candidates);

        Assert.That(candidates, Has.Member("stub"));
        Assert.That(candidates, Has.No.Member("outside"));
        List<BaseboardRun> runs = Build(room, walls);
        AssertBoardsNeitherOverlapNorEnterWalls(runs, walls);
        Assert.That(runs.FindAll(run => "right" == run.WallId).Count, Is.EqualTo(2), "The stub splits the right wall's board.");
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

    // The run on the given wall whose board lies along the face line z = faceZ.
    private static BaseboardRun FindFace(List<BaseboardRun> runs, string wallId, float faceZ)
    {
        int index = runs.FindIndex(run => wallId == run.WallId
            && WallSide.None != run.Side
            && Mathf.Abs(run.Start.z - faceZ) < Tolerance
            && Mathf.Abs(run.End.z - faceZ) < Tolerance);
        Assert.That(index, Is.GreaterThanOrEqualTo(0), $"No run for wall {wallId} on z = {faceZ}");
        return runs[index];
    }

    private static void AssertSpanX(BaseboardRun run, float minX, float maxX)
    {
        Assert.That(Mathf.Min(run.Start.x, run.End.x), Is.EqualTo(minX).Within(Tolerance));
        Assert.That(Mathf.Max(run.Start.x, run.End.x), Is.EqualTo(maxX).Within(Tolerance));
    }

    private static void AssertEndCap(List<BaseboardRun> runs, string wallId, float faceX)
    {
        List<BaseboardRun> caps = runs.FindAll(run => wallId == run.WallId && WallSide.None == run.Side);
        Assert.That(caps.Count, Is.EqualTo(1), $"Expected one end cap on {wallId}");
        Assert.That(caps[0].Start.x, Is.EqualTo(faceX).Within(Tolerance));
        Assert.That(caps[0].End.x, Is.EqualTo(faceX).Within(Tolerance));
        Assert.That(Mathf.Abs(caps[0].End.z - caps[0].Start.z), Is.EqualTo(WallThickness).Within(Tolerance));
    }

    private static float MinZ(List<BaseboardRun> runs)
    {
        Assert.That(runs, Is.Not.Empty);
        float minZ = float.MaxValue;
        for (int i = 0; i < runs.Count; i++)
        {
            minZ = Mathf.Min(minZ, Mathf.Min(runs[i].Start.z, runs[i].End.z));
        }

        return minZ;
    }

    // Every board and wall in these tests is axis-aligned, so overlap is an overlap of XZ boxes.
    private static void AssertBoardsNeitherOverlapNorEnterWalls(List<BaseboardRun> runs, List<BaseboardWallInput> walls)
    {
        List<Bounds> boards = new List<Bounds>();
        for (int i = 0; i < runs.Count; i++)
        {
            BaseboardRun run = runs[i];
            Vector3 front = run.InwardNormal * BoardThickness;
            boards.Add(BoxOf(run.Start, run.End, run.Start + front, run.End + front));
        }

        for (int i = 0; i < boards.Count; i++)
        {
            for (int j = i + 1; j < boards.Count; j++)
            {
                Assert.That(OverlapArea(boards[i], boards[j]), Is.LessThan(0.000001f), $"Boards {i} and {j} overlap.");
            }

            for (int j = 0; j < walls.Count; j++)
            {
                Vector3 direction = (walls[j].End - walls[j].Start).normalized;
                Vector3 across = new Vector3(direction.z, 0f, -direction.x) * (WallThickness * 0.5f);
                Vector3 start = walls[j].Start - direction * (WallThickness * 0.5f);
                Vector3 end = walls[j].End + direction * (WallThickness * 0.5f);
                Bounds wall = BoxOf(start + across, start - across, end + across, end - across);
                Assert.That(OverlapArea(boards[i], wall), Is.LessThan(0.000001f), $"Board {i} ({runs[i].WallId}) enters wall {walls[j].WallId}.");
            }
        }
    }

    // An XZ box; the shared core shim has no Rect, so Bounds carries it with no height.
    private static Bounds BoxOf(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        float minX = Mathf.Min(Mathf.Min(a.x, b.x), Mathf.Min(c.x, d.x));
        float maxX = Mathf.Max(Mathf.Max(a.x, b.x), Mathf.Max(c.x, d.x));
        float minZ = Mathf.Min(Mathf.Min(a.z, b.z), Mathf.Min(c.z, d.z));
        float maxZ = Mathf.Max(Mathf.Max(a.z, b.z), Mathf.Max(c.z, d.z));
        return new Bounds(
            new Vector3((minX + maxX) * 0.5f, 0f, (minZ + maxZ) * 0.5f),
            new Vector3(maxX - minX, 0f, maxZ - minZ));
    }

    private static float OverlapArea(Bounds a, Bounds b)
    {
        float width = Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x);
        float depth = Mathf.Min(a.max.z, b.max.z) - Mathf.Max(a.min.z, b.min.z);
        return width > 0f && depth > 0f ? width * depth : 0f;
    }

    private static void AssertPoint(Vector3 actual, float x, float z)
    {
        Assert.That(actual.x, Is.EqualTo(x).Within(Tolerance));
        Assert.That(actual.z, Is.EqualTo(z).Within(Tolerance));
    }
}
