using System.Collections.Generic;
using LH.Export;
using LH.Schema;
using NUnit.Framework;
using UnityEngine;

// Pins how a scene snapshot becomes the mobile-viewer export (extended and legacy); the same file also runs in
// core/LH.Core.Tests.
public class LhSceneExportAssemblerTests
{
    private const float Tolerance = 1e-4f;

    private static ILhExportRotationMath Rotations => LhExportRotationMath.Instance;

    // ---- helpers ----

    private static WallData Wall(string id, float length, string texture = null, float centerY = 1.2f, float height = 2.4f)
    {
        var wall = new WallData(new Vector3(0f, 0f, 0f), new Vector3(length, 0f, 0f), 0.2f, height, centerY);
        wall.id = id;
        if (texture != null)
        {
            wall.TextureCode = texture;
        }

        return wall;
    }

    private static LhExportWallSource Standalone(WallData wall, string name = "Wall")
    {
        var source = new LhExportWallSource { Name = name, RootWall = wall };
        source.HierarchyWalls.Add(wall);
        return source;
    }

    // A wall line from (1,0,1) along +X with thickness 0.2, height 2.4 and centre height 1.2.
    private static LhExportWallSource Container(float length, string name = "Line", params OpeningData[] openings)
    {
        var container = new OpeningContainerData();
        container.Initialize(new Vector3(1f, 0f, 1f), new Vector3(1f + length, 0f, 1f), 0.2f, 2.4f, 1.2f, 1, 2, false, false, false, false);
        var source = new LhExportWallSource { Name = name, IsContainer = true, Container = container };
        foreach (OpeningData data in openings)
        {
            source.Openings.Add(new LhExportOpeningSource { Data = data });
        }

        return source;
    }

    private static OpeningData Door(float centerDistance, float width, string key = "", float depth = 0.2f)
    {
        return new OpeningData
        {
            type = OpeningPlacementType.Door,
            doorTypeKey = key,
            windowTypeKey = string.Empty,
            centerDistance = centerDistance,
            width = width,
            height = 2.1f,
            depth = depth,
            bottomY = 0f,
        };
    }

    private static OpeningData Window(float centerDistance, float width, string key = "")
    {
        return new OpeningData
        {
            type = OpeningPlacementType.Window,
            doorTypeKey = string.Empty,
            windowTypeKey = key,
            centerDistance = centerDistance,
            width = width,
            height = 1.2f,
            depth = 0.2f,
            bottomY = 0.9f,
        };
    }

    private static LhSceneExportSnapshot Snapshot(IEnumerable<LhExportWallSource> walls, params LhExportRoomSource[] rooms)
    {
        var snapshot = new LhSceneExportSnapshot();
        if (walls != null)
        {
            snapshot.Walls.AddRange(walls);
        }

        snapshot.Rooms.AddRange(rooms);
        return snapshot;
    }

    private static List<Vector3> Square(float min, float max)
    {
        return new List<Vector3>
        {
            new Vector3(min, 0f, min),
            new Vector3(max, 0f, min),
            new Vector3(max, 0f, max),
            new Vector3(min, 0f, max),
        };
    }

    private static LhExportRoomSource Room(string objectName, string code, float min, float max)
    {
        var data = new RoomData();
        data.SetBoundaryVertices(Square(min, max));
        float middle = (min + max) * 0.5f;
        data.Geometry = new RoomGeometry { Center = new Vector3(middle, 0f, middle) };
        return new LhExportRoomSource { Data = data, ObjectName = objectName, RoomCode = code };
    }

    private static LhExportRoomSource RoomWithWallIds(params string[] wallIds)
    {
        LhExportRoomSource room = Room("Room", "R01", 0f, 4f);
        room.Data.SetWallIds(wallIds);
        return room;
    }

    private static void AssertVector(LhVector3Dto actual, float x, float y, float z, float tolerance = Tolerance)
    {
        Assert.That(actual.x, Is.EqualTo(x).Within(tolerance), "x");
        Assert.That(actual.y, Is.EqualTo(y).Within(tolerance), "y");
        Assert.That(actual.z, Is.EqualTo(z).Within(tolerance), "z");
    }

    private static LhExportOpeningSource OpeningSource(OpeningData data)
    {
        return new LhExportOpeningSource { Data = data };
    }

    private static Vector3 ToVector3(LhVector3Dto dto)
    {
        return new Vector3(dto.x, dto.y, dto.z);
    }

    private static float FirstTriangleNormalY(LhMeshDto mesh)
    {
        Vector3 a = ToVector3(mesh.vertices[mesh.triangles[0]]);
        Vector3 b = ToVector3(mesh.vertices[mesh.triangles[1]]);
        Vector3 c = ToVector3(mesh.vertices[mesh.triangles[2]]);
        return Vector3.Cross(b - a, c - a).y;
    }

    // ---- 1. wall ids ----

    [Test]
    public void Build_Extended_WallIdsAreSequentialFromOne()
    {
        var walls = new[]
        {
            Standalone(Wall("a", 2f), "wall07"),
            Standalone(Wall("b", 2f), "other"),
            Standalone(Wall("c", 2f), "wall03"),
        };

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(walls), Rotations);

        Assert.AreEqual(1, scene.version);
        Assert.AreEqual(3, scene.wallData.Count);
        Assert.AreEqual(1, scene.wallData[0].id);
        Assert.AreEqual(2, scene.wallData[1].id);
        Assert.AreEqual(3, scene.wallData[2].id);
        Assert.AreEqual("wall07", scene.wallData[0].name);
    }

    [Test]
    public void BuildLegacy_WallIdsComeFromNameDigitsElseSequentialCounter()
    {
        var walls = new[]
        {
            Standalone(Wall("a", 2f), "wall07"),
            Standalone(Wall("b", 2f), "other"),
            Standalone(Wall("c", 2f), "wall03"),
        };

        LhLegacySceneDto scene = LhSceneExportAssembler.BuildLegacy(Snapshot(walls), Rotations);

        Assert.AreEqual(7, scene.wallData[0].id);
        Assert.AreEqual(1, scene.wallData[1].id);
        Assert.AreEqual(3, scene.wallData[2].id);
    }

    [Test]
    public void BuildLegacy_FallbackIdSkipsIdsTakenByNames()
    {
        var walls = new[]
        {
            Standalone(Wall("a", 2f), "other"),
            Standalone(Wall("b", 2f), "wall01"),
            Standalone(Wall("c", 2f), "plain"),
        };

        LhLegacySceneDto scene = LhSceneExportAssembler.BuildLegacy(Snapshot(walls), Rotations);

        Assert.AreEqual(2, scene.wallData[0].id);
        Assert.AreEqual(1, scene.wallData[1].id);
        Assert.AreEqual(3, scene.wallData[2].id);
    }

    [Test]
    public void BuildLegacy_RepeatedNameNumberGetsTheNextFreeId()
    {
        var walls = new[]
        {
            Standalone(Wall("a", 2f), "wall07"),
            Standalone(Wall("b", 2f), "wall07"),
            Standalone(Wall("c", 2f), "wall01"),
        };

        LhLegacySceneDto scene = LhSceneExportAssembler.BuildLegacy(Snapshot(walls), Rotations);

        Assert.AreEqual(7, scene.wallData[0].id);
        Assert.AreEqual(2, scene.wallData[1].id);
        Assert.AreEqual(1, scene.wallData[2].id);
    }

    [Test]
    public void BuildLegacy_RoomWallReferencesFollowTheReassignedIds()
    {
        WallData first = Wall("first", 4f);
        WallData second = Wall("second", 4f);
        var walls = new[] { Standalone(first, "wall07"), Standalone(second, "wall07") };
        LhLegacySceneDto scene = LhSceneExportAssembler.BuildLegacy(Snapshot(walls, RoomWithWallIds("first", "second")), Rotations);

        CollectionAssert.AreEqual(new[] { 7, 1 }, scene.roomData[0].walls);
    }

    [Test]
    public void ValidateLegacy_RejectsRepeatedWallIds()
    {
        var walls = new[] { Standalone(Wall("first", 4f), "wall01"), Standalone(Wall("second", 4f), "wall02") };
        LhLegacySceneDto scene = LhSceneExportAssembler.BuildLegacy(Snapshot(walls, RoomWithWallIds("first", "second")), Rotations);
        Assert.IsTrue(LhSceneExportValidator.ValidateLegacy(scene).IsValid, string.Join(", ", LhSceneExportValidator.ValidateLegacy(scene).Errors));

        LhLegacyWallDto repeated = scene.wallData[1];
        repeated.id = 1;
        scene.wallData[1] = repeated;

        LhSceneExportValidationResult result = LhSceneExportValidator.ValidateLegacy(scene);
        Assert.IsFalse(result.IsValid);
        Assert.That(result.Errors, Has.Some.Contains("repeats wall id 1"));
    }

    [Test]
    public void BuildLegacy_NameWithTrailingLettersUsesItsLastDigits()
    {
        var walls = new[] { Standalone(Wall("a", 2f), "a12b") };

        LhLegacySceneDto scene = LhSceneExportAssembler.BuildLegacy(Snapshot(walls), Rotations);

        Assert.AreEqual(12, scene.wallData[0].id);
    }

    [Test]
    public void TryParseWallNameId_ReadsTheLastRunOfDigits()
    {
        Assert.IsTrue(LhSceneExportAssembler.TryParseWallNameId("wall07", out int id));
        Assert.AreEqual(7, id);
        Assert.IsTrue(LhSceneExportAssembler.TryParseWallNameId("12", out id));
        Assert.AreEqual(12, id);
        Assert.IsTrue(LhSceneExportAssembler.TryParseWallNameId("Wall (3)", out id));
        Assert.AreEqual(3, id);
        Assert.IsTrue(LhSceneExportAssembler.TryParseWallNameId("a12b", out id));
        Assert.AreEqual(12, id);
        Assert.IsTrue(LhSceneExportAssembler.TryParseWallNameId("wall2_part5", out id));
        Assert.AreEqual(5, id);
    }

    [Test]
    public void TryParseWallNameId_RejectsBlankZeroAndNonNumericTails()
    {
        Assert.IsFalse(LhSceneExportAssembler.TryParseWallNameId(null, out int id));
        Assert.AreEqual(0, id);
        Assert.IsFalse(LhSceneExportAssembler.TryParseWallNameId(string.Empty, out _));
        Assert.IsFalse(LhSceneExportAssembler.TryParseWallNameId("   ", out _));
        Assert.IsFalse(LhSceneExportAssembler.TryParseWallNameId("0", out _));
        Assert.IsFalse(LhSceneExportAssembler.TryParseWallNameId("wall0", out _));
        Assert.IsFalse(LhSceneExportAssembler.TryParseWallNameId("wall", out _));
        Assert.IsFalse(LhSceneExportAssembler.TryParseWallNameId("wall99999999999", out _), "beyond int");
    }

    [Test]
    public void CollectLegacyWarnings_ReportsARepeatedNameNumberWithItsNewId()
    {
        var walls = new[]
        {
            Standalone(Wall("a", 2f), "wall07"),
            Standalone(Wall("b", 2f), "Wall (7)"),
        };

        List<string> warnings = LhSceneExportAssembler.CollectLegacyWarnings(Snapshot(walls));

        Assert.AreEqual(1, warnings.Count);
        StringAssert.Contains("'Wall (7)' repeats wall id 7", warnings[0]);
        StringAssert.Contains("exported as wall id 1", warnings[0]);
    }

    [Test]
    public void CollectLegacyWarnings_WarnsForEachNameWithoutAParsableNumber()
    {
        var walls = new[]
        {
            Standalone(Wall("a", 2f), "wall01"),
            Standalone(Wall("b", 2f), "plain"),
            Standalone(Wall("c", 2f), string.Empty),
        };

        List<string> warnings = LhSceneExportAssembler.CollectLegacyWarnings(Snapshot(walls));

        Assert.AreEqual(2, warnings.Count);
        StringAssert.Contains("'plain'", warnings[0]);
        StringAssert.Contains("numeric suffix", warnings[0]);
        StringAssert.Contains("''", warnings[1]);
    }

    [Test]
    public void CollectLegacyWarnings_NoWallsNoWarnings()
    {
        Assert.AreEqual(0, LhSceneExportAssembler.CollectLegacyWarnings(Snapshot(null)).Count);
    }

    [Test]
    public void Build_StartPointIsCopied()
    {
        LhSceneExportSnapshot snapshot = Snapshot(null);
        snapshot.StartPoint = new Vector3(1f, 2f, 3f);

        LhSceneDto scene = LhSceneExportAssembler.Build(snapshot, Rotations);
        LhLegacySceneDto legacy = LhSceneExportAssembler.BuildLegacy(snapshot, Rotations);

        AssertVector(scene.startPoint, 1f, 2f, 3f);
        AssertVector(legacy.startPoint, 1f, 2f, 3f);
    }

    // ---- 2. wall transform ----

    [Test]
    public void Build_StandaloneWallAlongPlusX_IsCentredAndScaledToLengthHeightThickness()
    {
        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(new[] { Standalone(Wall("a", 4f)) }), Rotations);

        LhWallDto wall = scene.wallData[0];
        AssertVector(wall.position, 2f, 1.2f, 0f);
        AssertVector(wall.angle, 0f, 0f, 0f);
        AssertVector(wall.scale, 4f, 2.4f, 0.2f);
        Assert.AreEqual(1, wall.segments.Count);
        Assert.IsFalse(wall.segments[0].hasInterior);
        Assert.IsNull(wall.segments[0].door);
        Assert.IsNull(wall.segments[0].window);
        AssertVector(wall.segments[0].position, 0f, 0f, 0f);
        AssertVector(wall.segments[0].angle, 0f, 0f, 0f);
        AssertVector(wall.segments[0].scale, 1f, 1f, 1f);
    }

    [Test]
    public void Build_StandaloneWallAlongMinusX_TurnsHalfAroundYaw()
    {
        var wall = new WallData(new Vector3(4f, 0f, 0f), new Vector3(0f, 0f, 0f), 0.2f, 2.4f, 1.2f);
        wall.id = "a";

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(new[] { Standalone(wall) }), Rotations);

        AssertVector(scene.wallData[0].position, 2f, 1.2f, 0f);
        AssertVector(scene.wallData[0].angle, 0f, 180f, 0f);
        AssertVector(scene.wallData[0].scale, 4f, 2.4f, 0.2f);
    }

    [Test]
    public void Build_ZeroLengthStandaloneWall_KeepsIdentityRotationAndZeroLengthScale()
    {
        var wall = new WallData(new Vector3(1f, 0f, 1f), new Vector3(1f, 0f, 1f), 0.2f, 2.4f, 1.2f);
        wall.id = "a";

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(new[] { Standalone(wall) }), Rotations);

        AssertVector(scene.wallData[0].position, 1f, 1.2f, 1f);
        AssertVector(scene.wallData[0].angle, 0f, 0f, 0f);
        AssertVector(scene.wallData[0].scale, 0f, 2.4f, 0.2f);
    }

    [Test]
    public void Build_WallWithoutRootWallOrContainer_HasIdentityTransformAndNoSegments()
    {
        var source = new LhExportWallSource { Name = "Empty" };

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(new[] { source }), Rotations);

        AssertVector(scene.wallData[0].position, 0f, 0f, 0f);
        AssertVector(scene.wallData[0].angle, 0f, 0f, 0f);
        AssertVector(scene.wallData[0].scale, 1f, 1f, 1f);
        Assert.AreEqual(0, scene.wallData[0].segments.Count);
    }

    [Test]
    public void Build_ContainerRoot_UsesContainerDataAndTurnsOntoTheWallDirection()
    {
        var container = new OpeningContainerData();
        container.Initialize(new Vector3(1f, 0f, 1f), new Vector3(1f, 0f, 5f), 0.3f, 2.5f, 1.25f, 1, 2, false, false, false, false);
        var source = new LhExportWallSource { Name = "Line", IsContainer = true, Container = container };

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(new[] { source }), Rotations);

        AssertVector(scene.wallData[0].position, 1f, 1.25f, 3f);
        AssertVector(scene.wallData[0].angle, 0f, 270f, 0f);
        AssertVector(scene.wallData[0].scale, 4f, 2.5f, 0.3f);
    }

    // ---- 3. texture ----

    [Test]
    public void Build_WallTexture_RootWallWinsOverHierarchy()
    {
        WallData root = Wall("a", 2f, "root-tex");
        LhExportWallSource source = Standalone(root);
        source.HierarchyWalls.Add(Wall("b", 2f, "child-tex"));

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(new[] { source }), Rotations);

        Assert.AreEqual("root-tex", scene.wallData[0].texture);
    }

    [Test]
    public void Build_WallTexture_FallsBackToFirstHierarchyWallWithTexture()
    {
        LhExportWallSource source = Container(4f);
        source.HierarchyWalls.Add(Wall("s1", 1f));
        source.HierarchyWalls.Add(null);
        source.HierarchyWalls.Add(Wall("s2", 1f, "second"));
        source.HierarchyWalls.Add(Wall("s3", 1f, "third"));

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(new[] { source }), Rotations);

        Assert.AreEqual("second", scene.wallData[0].texture);
    }

    [Test]
    public void Build_WallTexture_WithoutDefaultsIsExportedRawAndEmptyWhenMissing()
    {
        var walls = new[]
        {
            Standalone(Wall("a", 2f, "  padded  ")),
            Standalone(Wall("b", 2f)),
        };

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(walls), Rotations);

        Assert.AreEqual("  padded  ", scene.wallData[0].texture);
        Assert.AreEqual(string.Empty, scene.wallData[1].texture);
    }

    [Test]
    public void Build_WallTexture_WithDefaultsIsTrimmedAndDefaultsFillBlanks()
    {
        var walls = new[]
        {
            Standalone(Wall("a", 2f, "  padded  ")),
            Standalone(Wall("b", 2f)),
        };
        LhSceneExportSnapshot snapshot = Snapshot(walls);
        snapshot.TextureDefaults = new LhExportTextureDefaults { Wall = "  wall-default " };

        LhSceneDto scene = LhSceneExportAssembler.Build(snapshot, Rotations);

        Assert.AreEqual("padded", scene.wallData[0].texture);
        Assert.AreEqual("wall-default", scene.wallData[1].texture);
    }

    [Test]
    public void RoomTextureCodes_Effective_PrefersSelectedThenDefaultThenEmpty()
    {
        Assert.AreEqual("a", RoomTextureCodes.Effective(" a ", "b"));
        Assert.AreEqual("b", RoomTextureCodes.Effective("  ", " b "));
        Assert.AreEqual("b", RoomTextureCodes.Effective(null, "b"));
        Assert.AreEqual(string.Empty, RoomTextureCodes.Effective(null, null));
        Assert.AreEqual(string.Empty, RoomTextureCodes.Effective(" ", " "));
    }

    // ---- 4. container segmentation ----

    [Test]
    public void Build_ContainerWithoutOpenings_IsOneSolidSegmentSpanningTheWall()
    {
        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(new[] { Container(4f) }), Rotations);

        LhWallDto wall = scene.wallData[0];
        AssertVector(wall.position, 3f, 1.2f, 1f);
        AssertVector(wall.angle, 0f, 0f, 0f);
        Assert.AreEqual(1, wall.segments.Count);
        LhWallSegmentDto segment = wall.segments[0];
        Assert.IsFalse(segment.hasInterior);
        Assert.IsNull(segment.door);
        Assert.IsNull(segment.window);
        AssertVector(segment.position, 0f, 0f, 0f);
        AssertVector(segment.angle, 0f, 0f, 0f);
        AssertVector(segment.scale, 1f, 1f, 1f);
    }

    [Test]
    public void Build_DoorAtWallStart_HasNoLeadingSolidSegment()
    {
        LhExportWallSource source = Container(4f, "Line", Door(0.5f, 1f));

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(new[] { source }), Rotations);

        List<LhWallSegmentDto> segments = scene.wallData[0].segments;
        Assert.AreEqual(2, segments.Count);
        Assert.IsTrue(segments[0].hasInterior);
        Assert.IsNotNull(segments[0].door);
        Assert.IsFalse(segments[1].hasInterior);
        AssertVector(segments[0].position, -0.375f, 0f, 0f);
        AssertVector(segments[0].scale, 0.25f, 1f, 1f);
        AssertVector(segments[1].position, 0.125f, 0f, 0f);
        AssertVector(segments[1].scale, 0.75f, 1f, 1f);
        AssertVector(segments[0].angle, 0f, 0f, 0f);
    }

    [Test]
    public void Build_TwoOpenings_AreSortedByCenterDistanceAndSplitTheWallIntoFiveSegments()
    {
        // Added out of order on purpose.
        LhExportWallSource source = Container(4f, "Line", Window(3f, 1f), Door(1f, 1f));

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(new[] { source }), Rotations);

        List<LhWallSegmentDto> segments = scene.wallData[0].segments;
        Assert.AreEqual(5, segments.Count);
        bool[] expectedInterior = { false, true, false, true, false };
        for (int i = 0; i < segments.Count; i++)
        {
            Assert.AreEqual(expectedInterior[i], segments[i].hasInterior, "segment " + i);
        }

        Assert.IsNotNull(segments[1].door);
        Assert.IsNull(segments[1].window);
        Assert.IsNull(segments[3].door);
        Assert.IsNotNull(segments[3].window);
        AssertVector(segments[0].scale, 0.125f, 1f, 1f);
        AssertVector(segments[2].scale, 0.25f, 1f, 1f);
        AssertVector(segments[4].scale, 0.125f, 1f, 1f);
    }

    [Test]
    public void Build_OverlappingOpenings_KeepEachStretchAndSkipTheGapBetween()
    {
        // Door spans 0.5..1.5 and window 0.7..1.7: the stretch between them would be negative, so it is dropped.
        LhExportWallSource source = Container(4f, "Line", Door(1f, 1f), Window(1.2f, 1f));

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(new[] { source }), Rotations);

        List<LhWallSegmentDto> segments = scene.wallData[0].segments;
        Assert.AreEqual(4, segments.Count);
        Assert.IsFalse(segments[0].hasInterior);
        Assert.IsNotNull(segments[1].door);
        Assert.IsNotNull(segments[2].window);
        Assert.IsFalse(segments[3].hasInterior);
        AssertVector(segments[1].scale, 0.25f, 1f, 1f);
        AssertVector(segments[2].scale, 0.25f, 1f, 1f);
        AssertVector(segments[3].scale, 2.3f / 4f, 1f, 1f);
    }

    [Test]
    public void Build_OpeningPastTheWallEnd_IsClampedToTheWallLength()
    {
        LhExportWallSource source = Container(4f, "Line", Door(3.8f, 1f));

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(new[] { source }), Rotations);

        List<LhWallSegmentDto> segments = scene.wallData[0].segments;
        Assert.AreEqual(2, segments.Count);
        Assert.IsFalse(segments[0].hasInterior);
        Assert.IsTrue(segments[1].hasInterior);
        AssertVector(segments[1].scale, 0.7f / 4f, 1f, 1f);
        AssertVector(segments[0].scale, 3.3f / 4f, 1f, 1f);
    }

    [Test]
    public void Build_ContainerWithOnlyNullOpenings_IsOneSolidSegment()
    {
        LhExportWallSource source = Container(4f);
        source.Openings.Add(null);

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(new[] { source }), Rotations);

        Assert.AreEqual(1, scene.wallData[0].segments.Count);
        Assert.IsFalse(scene.wallData[0].segments[0].hasInterior);
    }

    [Test]
    public void BuildLegacy_Segments_AreFractionsOfTheWallLengthWithDepthRatio()
    {
        // Wall length 4, thickness 0.2. The door is 1 wide with depth 0.1.
        LhExportWallSource source = Container(4f, "Line", Door(1f, 1f, string.Empty, 0.1f));

        LhLegacySceneDto scene = LhSceneExportAssembler.BuildLegacy(Snapshot(new[] { source }), Rotations);

        Assert.AreEqual(4f, scene.wallData[0].scale.x, 0.0001f);
        List<LhWallSegmentDto> segments = scene.wallData[0].segments;
        Assert.AreEqual(3, segments.Count);
        AssertVector(segments[0].position, -1.75f / 4f, 0f, 0f);
        AssertVector(segments[0].scale, 0.5f / 4f, 1f, 1f);
        AssertVector(segments[1].position, -1f / 4f, 0f, 0f);
        AssertVector(segments[1].scale, 1f / 4f, 1f, 0.5f);
        AssertVector(segments[2].position, 0.75f / 4f, 0f, 0f);
        AssertVector(segments[2].scale, 2.5f / 4f, 1f, 1f);
        AssertVector(segments[1].angle, 0f, 0f, 0f);
        Assert.IsTrue(segments[1].hasInterior);
        Assert.IsNotNull(segments[1].door);
    }

    [Test]
    public void BuildLegacy_Segments_TileTheWallFromEndToEnd()
    {
        // The viewer multiplies segment x by the wall's scale.x, so the segments must cover exactly -0.5..0.5:
        // anything wider draws the door hole wider than the editor and solid wall past the wall ends.
        LhExportWallSource source = Container(10f, "Line", Door(3f, 2f, string.Empty, 0.1f));

        LhLegacySceneDto scene = LhSceneExportAssembler.BuildLegacy(Snapshot(new[] { source }), Rotations);

        List<LhWallSegmentDto> segments = scene.wallData[0].segments;
        float expectedStart = -0.5f;
        for (int i = 0; i < segments.Count; i++)
        {
            float halfWidth = segments[i].scale.x * 0.5f;
            Assert.AreEqual(expectedStart, segments[i].position.x - halfWidth, 0.0001f, "segment " + i + " start");
            expectedStart = segments[i].position.x + halfWidth;
        }

        Assert.AreEqual(0.5f, expectedStart, 0.0001f);
        Assert.AreEqual(2f, segments[1].scale.x * scene.wallData[0].scale.x, 0.0001f);
    }

    // ---- 5. door and window DTOs ----

    [Test]
    public void BuildDoor_CodeDefaultsToDoorExtendedAndPassLegacyAndKeepsAnExplicitKey()
    {
        LhExportOpeningSource blank = OpeningSource(Door(1f, 1f));
        LhExportOpeningSource keyed = OpeningSource(Door(1f, 1f, "D123"));

        Assert.AreEqual("Door", LhSceneExportAssembler.BuildDoor(blank, Vector3.zero, LhExportRotation.Identity, Vector3.one, false, Rotations).code);
        Assert.AreEqual("Pass", LhSceneExportAssembler.BuildDoor(blank, Vector3.zero, LhExportRotation.Identity, Vector3.one, true, Rotations).code);
        Assert.AreEqual("D123", LhSceneExportAssembler.BuildDoor(keyed, Vector3.zero, LhExportRotation.Identity, Vector3.one, false, Rotations).code);
        Assert.AreEqual("D123", LhSceneExportAssembler.BuildDoor(keyed, Vector3.zero, LhExportRotation.Identity, Vector3.one, true, Rotations).code);
    }

    [Test]
    public void WindowExportCode_MapsBlankWindowAndKoreanNameToW001()
    {
        string korean = new string(new[] { (char)0xCC3D, (char)0xBB38 });

        Assert.AreEqual("W001", LhSceneExportAssembler.WindowExportCode(null));
        Assert.AreEqual("W001", LhSceneExportAssembler.WindowExportCode(string.Empty));
        Assert.AreEqual("W001", LhSceneExportAssembler.WindowExportCode("  "));
        Assert.AreEqual("W001", LhSceneExportAssembler.WindowExportCode("Window"));
        Assert.AreEqual("W001", LhSceneExportAssembler.WindowExportCode(korean));
        Assert.AreEqual("W005", LhSceneExportAssembler.WindowExportCode("W005"));
        Assert.AreEqual("window", LhSceneExportAssembler.WindowExportCode("window"));
    }

    [Test]
    public void BuildWindow_CopiesSizeFieldsAndUsesTheExportCode()
    {
        LhExportOpeningSource opening = OpeningSource(Window(1f, 1.5f, "Window"));

        LhWindowDto dto = LhSceneExportAssembler.BuildWindow(opening, Vector3.zero, LhExportRotation.Identity, Vector3.one, false, Rotations);

        Assert.IsTrue(dto.isExist);
        Assert.AreEqual("W001", dto.code);
        Assert.AreEqual(1.5f, dto.width);
        Assert.AreEqual(1.2f, dto.height);
        Assert.AreEqual(0.2f, dto.depth);
        Assert.AreEqual(0.9f, dto.bottomY);
    }

    [Test]
    public void BuildDoor_CatalogNotFound_UsesNeutralDefaults()
    {
        LhExportOpeningSource opening = OpeningSource(Door(1f, 1f));
        opening.Catalog.UseParametricModel = true;
        opening.Catalog.ParametricProfileKey = "ignored";
        opening.Catalog.AuthoredSize = new Vector3(1f, 2f, 3f);
        opening.Catalog.Selectable = false;

        LhDoorDto dto = LhSceneExportAssembler.BuildDoor(opening, Vector3.zero, LhExportRotation.Identity, Vector3.one, false, Rotations);

        Assert.IsTrue(dto.isExist);
        Assert.AreEqual(string.Empty, dto.parametricProfileKey);
        AssertVector(dto.authoredSize, 0f, 0f, 0f);
        Assert.AreEqual("Auto", dto.modelLayoutKind);
        Assert.AreEqual("Auto", dto.collisionPolicy);
        Assert.IsTrue(dto.selectable);
    }

    [Test]
    public void BuildDoor_CatalogFoundParametric_CopiesProfileSizeAndPolicies()
    {
        LhExportOpeningSource opening = OpeningSource(Door(1f, 1f));
        opening.Catalog.Found = true;
        opening.Catalog.UseParametricModel = true;
        opening.Catalog.ParametricProfileKey = "profile-a";
        opening.Catalog.AuthoredSize = new Vector3(0.9f, 2.1f, 0.2f);
        opening.Catalog.ModelLayoutKind = "Swing";
        opening.Catalog.CollisionPolicy = "Solid";
        opening.Catalog.Selectable = false;

        LhDoorDto dto = LhSceneExportAssembler.BuildDoor(opening, Vector3.zero, LhExportRotation.Identity, Vector3.one, false, Rotations);

        Assert.AreEqual("profile-a", dto.parametricProfileKey);
        AssertVector(dto.authoredSize, 0.9f, 2.1f, 0.2f);
        Assert.AreEqual("Swing", dto.modelLayoutKind);
        Assert.AreEqual("Solid", dto.collisionPolicy);
        Assert.IsFalse(dto.selectable);
    }

    [Test]
    public void BuildDoor_AuthoredSizeIsZeroUnlessParametricAndEveryAxisPositive()
    {
        LhExportOpeningSource notParametric = OpeningSource(Door(1f, 1f));
        notParametric.Catalog.Found = true;
        notParametric.Catalog.ParametricProfileKey = "profile-a";
        notParametric.Catalog.AuthoredSize = new Vector3(1f, 1f, 1f);
        notParametric.Catalog.ModelLayoutKind = "Slide";

        LhExportOpeningSource flatSize = OpeningSource(Door(1f, 1f));
        flatSize.Catalog.Found = true;
        flatSize.Catalog.UseParametricModel = true;
        flatSize.Catalog.ParametricProfileKey = "profile-a";
        flatSize.Catalog.AuthoredSize = new Vector3(1f, 0f, 1f);

        LhDoorDto first = LhSceneExportAssembler.BuildDoor(notParametric, Vector3.zero, LhExportRotation.Identity, Vector3.one, false, Rotations);
        LhDoorDto second = LhSceneExportAssembler.BuildDoor(flatSize, Vector3.zero, LhExportRotation.Identity, Vector3.one, false, Rotations);

        Assert.AreEqual(string.Empty, first.parametricProfileKey);
        AssertVector(first.authoredSize, 0f, 0f, 0f);
        Assert.AreEqual("Slide", first.modelLayoutKind);
        Assert.AreEqual("profile-a", second.parametricProfileKey);
        AssertVector(second.authoredSize, 0f, 0f, 0f);
    }

    [Test]
    public void BuildDoor_CatalogFoundWithNullProfileKey_ExportsEmptyKey()
    {
        LhExportOpeningSource opening = OpeningSource(Door(1f, 1f));
        opening.Catalog.Found = true;
        opening.Catalog.UseParametricModel = true;
        opening.Catalog.ParametricProfileKey = null;

        LhDoorDto dto = LhSceneExportAssembler.BuildDoor(opening, Vector3.zero, LhExportRotation.Identity, Vector3.one, false, Rotations);

        Assert.AreEqual(string.Empty, dto.parametricProfileKey);
    }

    [Test]
    public void BuildDoor_Legacy_IsIdentityUnderTheSegmentAndHalfTurnedWhenFlipped()
    {
        LhExportOpeningSource plain = OpeningSource(Door(1f, 1f));
        LhExportOpeningSource flipped = OpeningSource(Door(1f, 1f));
        flipped.IsFacingFlipped = true;
        flipped.Position = new Vector3(9f, 9f, 9f);

        LhDoorDto plainDto = LhSceneExportAssembler.BuildDoor(plain, Vector3.zero, LhExportRotation.Identity, Vector3.one, true, Rotations);
        LhDoorDto flippedDto = LhSceneExportAssembler.BuildDoor(flipped, Vector3.zero, LhExportRotation.Identity, Vector3.one, true, Rotations);

        AssertVector(plainDto.angle, 0f, 0f, 0f);
        AssertVector(flippedDto.angle, 0f, 180f, 0f);
        AssertVector(flippedDto.position, 0f, 0f, 0f);
        AssertVector(flippedDto.scale, 1f, 1f, 1f);
    }

    [Test]
    public void BuildDoor_Extended_PlacesTheModelRelativeToTheWallRoot()
    {
        LhExportOpeningSource opening = OpeningSource(Door(1f, 0.9f));
        opening.Position = new Vector3(3.5f, 1.2f, 1f);
        opening.LossyScale = new Vector3(0.9f, 2.1f, 0.2f);
        opening.IsFacingFlipped = true;

        LhDoorDto dto = LhSceneExportAssembler.BuildDoor(
            opening,
            new Vector3(3f, 1.2f, 1f),
            LhExportRotation.Identity,
            new Vector3(4f, 2.4f, 0.2f),
            false,
            Rotations);

        AssertVector(dto.position, 0.125f, 0f, 0f);
        AssertVector(dto.angle, 0f, 0f, 0f);
        AssertVector(dto.scale, 0.225f, 2.1f / 2.4f, 1f);
    }

    // ---- 6. rooms ----

    [Test]
    public void Build_RoomId_UsesCodeThenSanitizedObjectNameThenPlainRoom()
    {
        LhExportRoomSource withCode = Room("Room (1)", "A01", 0f, 4f);
        LhExportRoomSource withName = Room("Room (1)", string.Empty, 0f, 4f);
        LhExportRoomSource symbolsOnly = Room("!!!", string.Empty, 0f, 4f);
        LhExportRoomSource nothing = Room(string.Empty, string.Empty, 0f, 4f);
        LhExportRoomSource blankName = Room("   ", " ", 0f, 4f);

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(null, withCode, withName, symbolsOnly, nothing, blankName), Rotations);

        Assert.AreEqual("room_A01", scene.roomData[0].id);
        Assert.AreEqual("room_room_1", scene.roomData[1].id);
        Assert.AreEqual("room_item", scene.roomData[2].id);
        Assert.AreEqual("room", scene.roomData[3].id);
        Assert.AreEqual("room", scene.roomData[4].id);
    }

    [Test]
    public void Build_RoomNameFallsBackToObjectNameAndFieldsAreCopied()
    {
        LhExportRoomSource unnamed = Room("Room (1)", "A01", 0f, 4f);
        unnamed.Data.RoomTypeKey = "bedroom";
        unnamed.Data.RoomNativeCode = "N-7";
        LhExportRoomSource named = Room("Room (2)", "A02", 0f, 4f);
        named.Data.RoomName = "Master";

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(null, unnamed, named), Rotations);
        LhLegacySceneDto legacy = LhSceneExportAssembler.BuildLegacy(Snapshot(null, unnamed, named), Rotations);

        Assert.AreEqual("Room (1)", scene.roomData[0].name);
        Assert.AreEqual("A01", scene.roomData[0].code);
        Assert.AreEqual("bedroom", scene.roomData[0].roomTypeKey);
        Assert.AreEqual("N-7", scene.roomData[0].nativeCode);
        Assert.AreEqual("Master", scene.roomData[1].name);
        Assert.AreEqual("Room (1)", legacy.roomData[0].name);
        Assert.AreEqual("Master", legacy.roomData[1].name);
        AssertVector(scene.roomData[0].position, 2f, 0f, 2f);
        AssertVector(scene.roomData[0].scale, 1f, 1f, 1f);
    }

    [Test]
    public void Build_RoomPosition_AddsPlacementOffsetToTheGeometryCentre()
    {
        LhExportRoomSource room = Room("Room", "R01", 0f, 4f);
        room.Data.PlacementOffset = new Vector3(0f, 0.5f, 1f);

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(null, room), Rotations);

        AssertVector(scene.roomData[0].position, 2f, 0.5f, 3f);
    }

    [Test]
    public void Build_RoomWalls_UseExportIdsSkipShortWallsAndDuplicates()
    {
        var walls = new[]
        {
            Standalone(Wall("a", 2f)),
            Standalone(Wall("b", 0.01f)),
            Standalone(Wall("c", 2f)),
        };
        LhExportRoomSource room = RoomWithWallIds("a", "b", "c", "a", "unknown", " ");

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(walls, room), Rotations);

        CollectionAssert.AreEqual(new[] { 1, 3 }, scene.roomData[0].walls);
    }

    [Test]
    public void Build_RoomWalls_SeveralWallsOfOneContainerCollapseToOneId()
    {
        LhExportWallSource container = Container(4f);
        container.HierarchyWalls.Add(Wall("s1", 2f));
        container.HierarchyWalls.Add(Wall("s2", 2f));
        LhExportRoomSource room = RoomWithWallIds("s1", "s2");

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(new[] { Standalone(Wall("x", 2f)), container }, room), Rotations);

        CollectionAssert.AreEqual(new[] { 2 }, scene.roomData[0].walls);
    }

    [Test]
    public void Build_RoomWalls_PersistentContainerIdResolvesToTheContainersFirstLongWall()
    {
        LhExportWallSource container = Container(4f);
        var data = container.Container;
        data.SetPersistentWallId("line-1");
        container.Container = data;
        container.HierarchyWalls.Add(Wall("s1", 0.01f));
        container.HierarchyWalls.Add(Wall("s2", 2f));
        LhExportRoomSource room = RoomWithWallIds("line-1");

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(new[] { container }, room), Rotations);

        CollectionAssert.AreEqual(new[] { 1 }, scene.roomData[0].walls);
    }

    [Test]
    public void Build_RoomWalls_FallBackToTheWallSetWhenNoReferenceResolves()
    {
        WallData a = Wall("a", 2f);
        WallData b = Wall("b", 0.01f);
        WallData c = Wall("c", 2f);
        var walls = new[] { Standalone(a), Standalone(b), Standalone(c) };
        LhExportRoomSource room = RoomWithWallIds("zzz");
        room.WallSet = new List<LhExportRoomWall>
        {
            new LhExportRoomWall { Data = a, RootIndex = 0 },
            null,
            new LhExportRoomWall { Data = b, RootIndex = 1 },
            new LhExportRoomWall { Data = c, RootIndex = -1 },
            new LhExportRoomWall { Data = null, RootIndex = 2 },
            new LhExportRoomWall { Data = a, RootIndex = 0 },
        };

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(walls, room), Rotations);

        CollectionAssert.AreEqual(new[] { 1 }, scene.roomData[0].walls);
    }

    [Test]
    public void Build_RoomWalls_EmptyWithoutReferencesOrWallSet()
    {
        LhExportRoomSource room = RoomWithWallIds();

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(new[] { Standalone(Wall("a", 2f)) }, room), Rotations);

        Assert.AreEqual(0, scene.roomData[0].walls.Count);
    }

    [Test]
    public void Build_RoomWalls_ManualSelectionReplacesTheAutomaticIds()
    {
        var walls = new[] { Standalone(Wall("a", 2f)), Standalone(Wall("b", 2f)) };
        LhExportRoomSource room = RoomWithWallIds("a");
        room.Data.SetManualWallIds(new[] { "b" });

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(walls, room), Rotations);

        CollectionAssert.AreEqual(new[] { 2 }, scene.roomData[0].walls);
    }

    [Test]
    public void Build_Ceiling_UsesTheTallestReferencedWall()
    {
        var walls = new[]
        {
            Standalone(Wall("a", 2f)),
            Standalone(Wall("b", 2f, null, 1.5f, 3f)),
        };
        LhExportRoomSource room = RoomWithWallIds("a", "b");

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(walls, room), Rotations);

        AssertVector(scene.roomData[0].floor.position, 0f, 0.1f, 0f);
        AssertVector(scene.roomData[0].ceil.position, 0f, 3f, 0f);
    }

    [Test]
    public void Build_Ceiling_ReferencedShortWallStillCountsForTheHeight()
    {
        // References skip short walls, but the ceiling height does not.
        var walls = new[]
        {
            Standalone(Wall("a", 2f)),
            Standalone(Wall("b", 0.01f, null, 1.5f, 3f)),
        };
        LhExportRoomSource room = RoomWithWallIds("a", "b");

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(walls, room), Rotations);

        CollectionAssert.AreEqual(new[] { 1 }, scene.roomData[0].walls);
        AssertVector(scene.roomData[0].ceil.position, 0f, 3f, 0f);
    }

    [Test]
    public void Build_Ceiling_WithoutReferencedWallsUsesTheWallSetIncludingUnexportedWalls()
    {
        WallData a = Wall("a", 2f);
        WallData tall = Wall("t", 2f, null, 1.5f, 3f);
        LhExportRoomSource room = RoomWithWallIds();
        room.WallSet = new List<LhExportRoomWall>
        {
            new LhExportRoomWall { Data = a, RootIndex = 0 },
            new LhExportRoomWall { Data = tall, RootIndex = -1 },
            null,
        };

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(new[] { Standalone(a) }, room), Rotations);

        AssertVector(scene.roomData[0].ceil.position, 0f, 3f, 0f);
    }

    [Test]
    public void Build_Ceiling_WithoutAnyWallsSitsAtADefaultWallTopAboveTheFloor()
    {
        LhExportRoomSource room = Room("Room", "R01", 0f, 4f);
        room.Data.Geometry = new RoomGeometry { Center = new Vector3(2f, 0.5f, 2f) };

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(null, room), Rotations);

        AssertVector(scene.roomData[0].position, 2f, 0.5f, 2f);
        AssertVector(scene.roomData[0].ceil.position, 0f, RoomCeiling.DefaultWallTopY, 0f);
        AssertVector(scene.roomData[0].floor.position, 0f, 0.1f - 0.5f, 0f);
    }

    [Test]
    public void Build_Ceiling_WithoutAnyWallsUsesTheSnapshotDefaultWallTop()
    {
        LhExportRoomSource room = Room("Room", "R01", 0f, 4f);
        LhSceneExportSnapshot snapshot = Snapshot(null, room);
        snapshot.DefaultWallTopY = 30.01f;

        LhSceneDto scene = LhSceneExportAssembler.Build(snapshot, Rotations);

        AssertVector(scene.roomData[0].ceil.position, 0f, 30.01f, 0f);
    }

    [Test]
    public void Build_Ceiling_UsesTheRoomWallIdsWhenNoManualSelectionIsActive()
    {
        WallData tall = new WallData(new Vector3(0f, 0f, 0f), new Vector3(4f, 0f, 0f), 0.2f, 30f, 15f) { id = "tall" };
        LhExportRoomSource room = RoomWithWallIds("tall");

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(new[] { Standalone(tall, "wall01") }, room), Rotations);

        AssertVector(scene.roomData[0].ceil.position, 0f, 30f, 0f);
    }

    [Test]
    public void BuildLegacy_FloorSitsAtLegacyHeight()
    {
        LhExportRoomSource room = Room("Room", "R01", 0f, 4f);

        LhLegacySceneDto scene = LhSceneExportAssembler.BuildLegacy(Snapshot(null, room), Rotations);

        AssertVector(scene.roomData[0].floor.position, 0f, 0.01f, 0f);
    }

    [Test]
    public void Build_SurfaceTextures_WithoutDefaultsAreRawWithDefaultsTrimmedAndFilled()
    {
        LhExportRoomSource room = Room("Room", "R01", 0f, 4f);
        room.Data.FloorTextureCode = "  floor-a ";
        room.Data.CeilingTextureCode = string.Empty;

        LhSceneDto raw = LhSceneExportAssembler.Build(Snapshot(null, room), Rotations);

        LhSceneExportSnapshot withDefaults = Snapshot(null, room);
        withDefaults.TextureDefaults = new LhExportTextureDefaults { Floor = "f-def", Ceiling = " c-def " };
        LhSceneDto filled = LhSceneExportAssembler.Build(withDefaults, Rotations);

        Assert.AreEqual("  floor-a ", raw.roomData[0].floor.texture);
        Assert.AreEqual(string.Empty, raw.roomData[0].ceil.texture);
        Assert.AreEqual("floor-a", filled.roomData[0].floor.texture);
        Assert.AreEqual("c-def", filled.roomData[0].ceil.texture);
    }

    [Test]
    public void Build_Furniture_CopiesFieldsAndDefectCodeIsTheRoomCodeWhenSet()
    {
        LhExportRoomSource room = Room("Room", "R01", 0f, 4f);
        var sofa = new LhExportFurnitureSource
        {
            Name = "Sofa",
            ExportCode = "S1",
            NativeCode = "N1",
            Position = new Vector3(1f, 0f, 2f),
            EulerAngles = new Vector3(0f, 90f, 0f),
            LocalScale = new Vector3(1f, 1.5f, 1f),
        };
        sofa.Defects.Add(new FurnitureDefectCatalogEntry { mntnCd = "M1", locCd = "L1", mtrlCd = "T1" });
        sofa.Defects.Add(null);
        sofa.Defects.Add(new FurnitureDefectCatalogEntry { mntnCd = "M2", locCd = null, mtrlCd = null });
        room.Furniture.Add(sofa);
        room.Furniture.Add(new LhExportFurnitureSource { ExportCode = null, NativeCode = null });

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(null, room), Rotations);

        List<LhFurnitureDto> furnish = scene.roomData[0].furnish;
        Assert.AreEqual(2, furnish.Count);
        Assert.AreEqual("Sofa", furnish[0].name);
        Assert.AreEqual("S1", furnish[0].code);
        Assert.AreEqual("N1", furnish[0].nativeCode);
        AssertVector(furnish[0].position, 1f, 0f, 2f);
        AssertVector(furnish[0].angle, 0f, 90f, 0f);
        AssertVector(furnish[0].scale, 1f, 1.5f, 1f);
        Assert.AreEqual(2, furnish[0].defects.Count);
        Assert.AreEqual("R01", furnish[0].defects[0].mntnCd);
        Assert.AreEqual("L1", furnish[0].defects[0].locCd);
        Assert.AreEqual("T1", furnish[0].defects[0].mtrlCd);
        Assert.AreEqual("R01", furnish[0].defects[1].mntnCd);
        Assert.AreEqual(string.Empty, furnish[0].defects[1].locCd);
        Assert.AreEqual(string.Empty, furnish[0].defects[1].mtrlCd);
        Assert.AreEqual(string.Empty, furnish[1].code);
        Assert.AreEqual(string.Empty, furnish[1].nativeCode);
        Assert.AreEqual(0, furnish[1].defects.Count);
    }

    [Test]
    public void Build_Furniture_DefectCodeIsTheStoredOneWhenTheRoomHasNoCode()
    {
        LhExportRoomSource room = Room("Room", string.Empty, 0f, 4f);
        var chair = new LhExportFurnitureSource { Name = "Chair", ExportCode = "C1" };
        chair.Defects.Add(new FurnitureDefectCatalogEntry { mntnCd = "M9", locCd = "L", mtrlCd = "T" });
        room.Furniture.Add(chair);

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(null, room), Rotations);

        Assert.AreEqual("M9", scene.roomData[0].furnish[0].defects[0].mntnCd);
    }

    [Test]
    public void BuildLegacy_Furniture_CopiesFieldsWithoutAName()
    {
        LhExportRoomSource room = Room("Room", "R01", 0f, 4f);
        var table = new LhExportFurnitureSource
        {
            Name = "Table",
            ExportCode = "T1",
            Position = new Vector3(1f, 0f, 1f),
            EulerAngles = new Vector3(0f, 45f, 0f),
            LocalScale = Vector3.one,
        };
        table.Defects.Add(new FurnitureDefectCatalogEntry { mntnCd = "M1", locCd = "L", mtrlCd = "T" });
        room.Furniture.Add(table);

        LhLegacySceneDto scene = LhSceneExportAssembler.BuildLegacy(Snapshot(null, room), Rotations);

        LhLegacyFurnitureDto dto = scene.roomData[0].furnish[0];
        Assert.AreEqual("T1", dto.code);
        AssertVector(dto.position, 1f, 0f, 1f);
        AssertVector(dto.angle, 0f, 45f, 0f);
        Assert.AreEqual("R01", dto.defects[0].mntnCd);
    }

    // ---- 7. surfaces ----

    [Test]
    public void Build_Surface_WithAnOutline_IsACustomMeshRelativeToTheRoomPosition()
    {
        LhExportRoomSource room = Room("Room", "R01", 0f, 4f);

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(null, room), Rotations);

        foreach (LhSurfaceDto surface in new[] { scene.roomData[0].floor, scene.roomData[0].ceil })
        {
            Assert.AreEqual(1, surface.meshType);
            AssertVector(surface.scale, 1f, 1f, 1f);
            Assert.AreEqual(4, surface.mesh.vertices.Count);
            Assert.AreEqual(4, surface.mesh.normals.Count);
            Assert.AreEqual(4, surface.mesh.uvs.Count);
            Assert.AreEqual(6, surface.mesh.triangles.Count);
            AssertVector(surface.mesh.vertices[0], -2f, 0f, -2f);
            AssertVector(surface.mesh.vertices[2], 2f, 0f, 2f);
            AssertVector(surface.mesh.normals[0], 0f, 1f, 0f);
            Assert.That(FirstTriangleNormalY(surface.mesh), Is.GreaterThan(0f));
        }
    }

    [Test]
    public void Build_Surface_ExtendedUvsAreRelativeWorldXz()
    {
        LhExportRoomSource room = Room("Room", "R01", 0f, 4f);

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(null, room), Rotations);

        LhMeshDto mesh = scene.roomData[0].floor.mesh;
        Assert.That(mesh.uvs[0].x, Is.EqualTo(-2f).Within(Tolerance));
        Assert.That(mesh.uvs[0].y, Is.EqualTo(-2f).Within(Tolerance));
        Assert.That(mesh.uvs[2].x, Is.EqualTo(2f).Within(Tolerance));
        Assert.That(mesh.uvs[2].y, Is.EqualTo(2f).Within(Tolerance));
    }

    [Test]
    public void BuildLegacy_Surface_UvsAreNormalizedAndCeilingNormalsPointDown()
    {
        LhExportRoomSource room = Room("Room", "R01", 0f, 4f);

        LhLegacySceneDto scene = LhSceneExportAssembler.BuildLegacy(Snapshot(null, room), Rotations);

        LhMeshDto floor = scene.roomData[0].floor.mesh;
        LhMeshDto ceil = scene.roomData[0].ceil.mesh;
        Assert.That(floor.uvs[0].x, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(floor.uvs[0].y, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(floor.uvs[2].x, Is.EqualTo(1f).Within(Tolerance));
        Assert.That(floor.uvs[2].y, Is.EqualTo(1f).Within(Tolerance));
        AssertVector(floor.normals[0], 0f, 1f, 0f);
        AssertVector(ceil.normals[0], 0f, -1f, 0f);
        Assert.That(FirstTriangleNormalY(floor), Is.GreaterThan(0f));
        Assert.That(FirstTriangleNormalY(ceil), Is.LessThan(0f));
    }

    [Test]
    public void Build_Surface_WithoutOutlineOrWallSet_IsAnEmptyUnitQuad()
    {
        var room = new LhExportRoomSource { Data = new RoomData(), ObjectName = "Bare", RoomCode = "R01" };

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(null, room), Rotations);

        LhSurfaceDto floor = scene.roomData[0].floor;
        Assert.AreEqual(0, floor.meshType);
        AssertVector(floor.scale, 1f, 1f, 1f);
        Assert.AreEqual(0, floor.mesh.vertices.Count);
        Assert.AreEqual(0, floor.mesh.triangles.Count);
        Assert.AreEqual(0, floor.mesh.normals.Count);
        Assert.AreEqual(0, floor.mesh.uvs.Count);
    }

    [Test]
    public void Build_Surface_RebuildsTheOutlineFromAClosedWallSet()
    {
        LhExportRoomSource room = Room("Room", "R01", 0f, 4f);
        room.Data.SetBoundaryVertices(new List<Vector3>());
        room.WallSet = new List<LhExportRoomWall>();
        var walls = new List<LhExportWallSource>();
        foreach (WallData wall in SquareWalls())
        {
            room.WallSet.Add(new LhExportRoomWall { Data = wall, RootIndex = walls.Count });
            walls.Add(Standalone(wall));
        }

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(walls, room), Rotations);

        LhSurfaceDto floor = scene.roomData[0].floor;
        Assert.AreEqual(1, floor.meshType);
        Assert.AreEqual(4, floor.mesh.vertices.Count);
        AssertVector(floor.scale, 1f, 1f, 1f);
        float maxX = float.MinValue;
        float minX = float.MaxValue;
        foreach (LhVector3Dto vertex in floor.mesh.vertices)
        {
            maxX = Mathf.Max(maxX, vertex.x);
            minX = Mathf.Min(minX, vertex.x);
        }

        Assert.That(minX, Is.EqualTo(-2f).Within(Tolerance));
        Assert.That(maxX, Is.EqualTo(2f).Within(Tolerance));
    }

    [Test]
    public void Build_Surface_OpenWallSetFallsBackToTheEmptyOutline()
    {
        LhExportRoomSource room = new LhExportRoomSource { Data = new RoomData(), ObjectName = "Open", RoomCode = "R01" };
        room.WallSet = new List<LhExportRoomWall>();
        List<WallData> square = SquareWalls();
        for (int i = 0; i < 3; i++)
        {
            room.WallSet.Add(new LhExportRoomWall { Data = square[i], RootIndex = i });
        }

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(null, room), Rotations);

        Assert.AreEqual(0, scene.roomData[0].floor.meshType);
        Assert.AreEqual(0, scene.roomData[0].floor.mesh.vertices.Count);
    }

    [Test]
    public void PolygonFromWalls_ClosedLoopReturnsTheCornersAndOpenChainReturnsNull()
    {
        List<WallData> square = SquareWalls();

        List<Vector3> loop = LhSurfaceMesh.PolygonFromWalls(square);
        List<Vector3> chain = LhSurfaceMesh.PolygonFromWalls(square.GetRange(0, 3));

        Assert.IsNotNull(loop);
        Assert.AreEqual(4, loop.Count);
        foreach (Vector3 corner in Square(0f, 4f))
        {
            Assert.IsTrue(loop.Contains(corner), "missing corner " + corner);
        }

        Assert.IsNull(chain);
    }

    [Test]
    public void PolygonFromWalls_NullEmptyAndDegenerateInputsReturnNull()
    {
        var degenerate = new WallData(new Vector3(1f, 0f, 1f), new Vector3(1f, 0f, 1f), 0.2f, 2.4f, 1.2f);

        Assert.IsNull(LhSurfaceMesh.PolygonFromWalls(null));
        Assert.IsNull(LhSurfaceMesh.PolygonFromWalls(new List<WallData>()));
        Assert.IsNull(LhSurfaceMesh.PolygonFromWalls(new List<WallData> { null, degenerate }));
    }

    // ---- 8. overlap ----

    [Test]
    public void Build_NestedRooms_TheLargerOneLosesTheOverlapAndTheSmallerKeepsItsOutline()
    {
        LhExportRoomSource large = Room("Large", "L01", 0f, 6f);
        LhExportRoomSource small = Room("Small", "S01", 1f, 3f);

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(null, large, small), Rotations);

        LhSurfaceDto largeFloor = scene.roomData[0].floor;
        LhSurfaceDto smallFloor = scene.roomData[1].floor;
        Assert.AreEqual(1, largeFloor.meshType);
        Assert.AreEqual(16, largeFloor.mesh.vertices.Count);
        Assert.AreEqual(16, scene.roomData[0].ceil.mesh.vertices.Count);
        Assert.AreEqual(4, smallFloor.mesh.vertices.Count);
        Assert.AreEqual(4, scene.roomData[1].ceil.mesh.vertices.Count);
        // The large room's pieces are relative to its own centre (3, 0, 3).
        AssertVector(smallFloor.mesh.vertices[0], -1f, 0f, -1f);
    }

    [Test]
    public void Build_SeparateRooms_EachKeepsItsWholeOutline()
    {
        LhExportRoomSource first = Room("First", "A01", 0f, 2f);
        LhExportRoomSource second = Room("Second", "A02", 5f, 7f);

        LhSceneDto scene = LhSceneExportAssembler.Build(Snapshot(null, first, second), Rotations);

        Assert.AreEqual(4, scene.roomData[0].floor.mesh.vertices.Count);
        Assert.AreEqual(4, scene.roomData[1].floor.mesh.vertices.Count);
    }

    private static List<WallData> SquareWalls()
    {
        var corners = Square(0f, 4f);
        var walls = new List<WallData>();
        for (int i = 0; i < corners.Count; i++)
        {
            var wall = new WallData(corners[i], corners[(i + 1) % corners.Count], 0.2f, 2.4f, 1.2f);
            wall.id = "sq" + i;
            walls.Add(wall);
        }

        return walls;
    }
}
