using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using LH.Export;
using LH.Schema;
using NUnit.Framework;
using UnityEngine;

// The viewer export's room baseboards, built from data as the web version does. The same file also runs in
// core/LH.Core.Tests. synthetic-current forces the first room's baseboards on with its shared wall excluded and
// forces the second room's off.
public class BaseboardExportTests
{
    private const float LegacyFloorY = 0.01f;
    private const float ExtendedFloorY = 0.1f;
    private const float Tolerance = 0.0001f;

    [Test]
    public void Legacy_GivesForcedOnRoomABaseboardAndForcedOffRoomNone()
    {
        LhLegacySceneDto scene = LhSceneExportAssembler.BuildLegacy(BuildSnapshot(LoadState("synthetic-current")), LhExportRotationMath.Instance);

        LhSurfaceDto living = scene.roomData[0].baseboard;
        Assert.That(living.meshType, Is.EqualTo(1));
        Assert.That(living.mesh.vertices, Is.Not.Empty);
        Assert.That(living.mesh.normals.Count, Is.EqualTo(living.mesh.vertices.Count));
        Assert.That(living.mesh.uvs.Count, Is.EqualTo(living.mesh.vertices.Count));
        Assert.That(living.mesh.triangles.Count % 3, Is.EqualTo(0));
        AssertEmpty(scene.roomData[1].baseboard);
        Assert.That(LhSceneExportValidator.ValidateLegacy(scene).Errors, Is.Empty);
    }

    [Test]
    public void Baseboards_StandOnTheFloorEachFormatExports()
    {
        LhSceneExportSnapshot snapshot = BuildSnapshot(LoadState("synthetic-current"));
        LhLegacySceneDto legacy = LhSceneExportAssembler.BuildLegacy(snapshot, LhExportRotationMath.Instance);
        LhSceneDto extended = LhSceneExportAssembler.Build(snapshot, LhExportRotationMath.Instance);
        float height = LoadCatalog().baseboardDefaults.height;

        AssertWorldHeights(legacy.roomData[0].position, legacy.roomData[0].baseboard, LegacyFloorY, LegacyFloorY + height);
        AssertWorldHeights(extended.roomData[0].position, extended.roomData[0].baseboard, ExtendedFloorY, ExtendedFloorY + height);
    }

    [Test]
    public void ExcludedWall_LeavesOutItsBoard()
    {
        LhWorkStateDto state = LoadState("synthetic-current");
        int withExclusion = BuildLegacyRoomVertexCount(state, 0);

        state.rooms[0].baseboardExcludedWallIds.Clear();
        int withoutExclusion = BuildLegacyRoomVertexCount(state, 0);

        Assert.That(withoutExclusion, Is.GreaterThan(withExclusion));
    }

    [Test]
    public void SnapshotWithoutBaseboardRules_ExportsEveryRoomEmptyAndValid()
    {
        LhSceneExportSnapshot snapshot = BuildSnapshot(LoadState("synthetic-current"));
        snapshot.Baseboard = null;

        LhLegacySceneDto scene = LhSceneExportAssembler.BuildLegacy(snapshot, LhExportRotationMath.Instance);

        for (int i = 0; i < scene.roomData.Count; i++)
        {
            AssertEmpty(scene.roomData[i].baseboard);
            AssertEmpty(scene.roomData[i].threshold);
        }

        Assert.That(LhSceneExportValidator.ValidateLegacy(scene).Errors, Is.Empty);
    }

    [Test]
    public void Entrance_GetsAThresholdStoneOnTheFloorAndOtherRoomsNone()
    {
        LhLegacySceneDto legacy = LhSceneExportAssembler.BuildLegacy(BuildSnapshot(LoadState("real-0805")), LhExportRotationMath.Instance);
        float stoneHeight = LoadCatalog().baseboardDefaults.thresholdHeight;

        int entrances = 0;
        for (int i = 0; i < legacy.roomData.Count; i++)
        {
            LhLegacyRoomDto room = legacy.roomData[i];
            // The entrance storage (현관창고) also counts as an entrance but opens onto no room, so it gets none.
            // Bathrooms carry their door sills in the same mesh.
            if (room.name == "현관")
            {
                entrances++;
                Assert.That(room.threshold.meshType, Is.EqualTo(1), room.name);
                AssertWorldHeights(room.position, room.threshold, LegacyFloorY, LegacyFloorY + stoneHeight);
            }
            else if (!room.name.Contains("욕실"))
            {
                AssertEmpty(room.threshold);
            }
        }

        Assert.That(entrances, Is.GreaterThan(0), "the plan has an entrance");
        Assert.That(LhSceneExportValidator.ValidateLegacy(legacy).Errors, Is.Empty);
    }

    [Test]
    public void Bathrooms_GetDoorSillsOnTheFloorAndOtherRoomsNone()
    {
        LhSceneExportSnapshot snapshot = BuildSnapshot(LoadState("real-0805"));
        snapshot.Baseboard.ThresholdHeight = 0f;
        LhLegacySceneDto legacy = LhSceneExportAssembler.BuildLegacy(snapshot, LhExportRotationMath.Instance);
        float sillHeight = LoadCatalog().baseboardDefaults.doorSillHeight;

        int bathrooms = 0;
        for (int i = 0; i < legacy.roomData.Count; i++)
        {
            LhLegacyRoomDto room = legacy.roomData[i];
            if (room.name.Contains("욕실"))
            {
                bathrooms++;
                Assert.That(room.threshold.meshType, Is.EqualTo(1), room.name);
                AssertWorldHeights(room.position, room.threshold, LegacyFloorY, LegacyFloorY + sillHeight);
            }
            else
            {
                AssertEmpty(room.threshold);
            }
        }

        Assert.That(bathrooms, Is.EqualTo(2), "the plan has two bathrooms");
        Assert.That(LhSceneExportValidator.ValidateLegacy(legacy).Errors, Is.Empty);
    }

    [Test]
    public void WorkStateSavedBeforeBaseboards_ExportsWithoutBaseboardErrors()
    {
        LhLegacySceneDto scene = LhSceneExportAssembler.BuildLegacy(BuildSnapshot(LoadState("real-0805")), LhExportRotationMath.Instance);

        List<string> errors = LhSceneExportValidator.ValidateLegacy(scene).Errors;

        Assert.That(errors.FindAll(error => error.Contains("baseboard")), Is.Empty);
    }

    [Test]
    public void Validator_WarnsOnlyWhenTheViewerWouldMoveAWallEndMoreThanFiveMillimeters()
    {
        Assert.That(SnapWarnings(gap: 0f), Is.Empty, "Joined ends do not move.");
        Assert.That(SnapWarnings(gap: 0.08f), Is.Empty, "Each end moves half the gap: 4 mm.");
        Assert.That(SnapWarnings(gap: 0.12f).Count, Is.EqualTo(2), "Each end moves 6 mm.");
    }

    [Test]
    public void StraightenedRealPlan_HasNoWallTheViewerMoves()
    {
        LhWorkStateDto state = LoadState("real-0805");
        LhLegacySceneDto before = LhSceneExportAssembler.BuildLegacy(BuildSnapshot(state), LhExportRotationMath.Instance);
        Assume.That(ViewerMoveWarnings(before), Is.Not.Empty, "the plan has walls the viewer moves");

        LhWallStraightenResult result = LhWorkStateWallStraightener.Straighten(state);
        LhLegacySceneDto after = LhSceneExportAssembler.BuildLegacy(BuildSnapshot(state), LhExportRotationMath.Instance);

        Assert.That(result.Success, Is.True, result.Message);
        Assert.That(ViewerMoveWarnings(after), Is.Empty);
    }

    private static List<string> ViewerMoveWarnings(LhLegacySceneDto scene)
    {
        return LhSceneExportValidator.ValidateLegacy(scene).Warnings.FindAll(warning => warning.Contains("viewer moves"));
    }

    [Test]
    public void Validator_DoesNotWarnAboutATJointNearASplitPoint()
    {
        // A straight wall split at x = 4 and a cross wall standing on it 37.5 mm before the split point: the viewer
        // leaves an end on another wall's body alone, so nothing moves.
        var scene = new LhLegacySceneDto
        {
            wallData = new List<LhLegacyWallDto>
            {
                Wall("WallA", 1, new Vector3(2f, 1.5f, 0f), 0f, 4f),
                Wall("WallC", 2, new Vector3(6f, 1.5f, 0f), 0f, 4f),
                Wall("WallB", 3, new Vector3(3.625f, 1.5f, 1.5f), -90f, 3f),
            },
            roomData = new List<LhLegacyRoomDto>(),
        };

        List<string> warnings = LhSceneExportValidator.ValidateLegacy(scene).Warnings.FindAll(warning => warning.Contains("viewer moves"));

        Assert.That(warnings, Is.Empty);
    }

    [Test]
    public void Validator_TreatsAnEndJustInsideAnotherWallsFreeEndAsACorner()
    {
        // WallB stands 12 mm inside WallA's end with nothing carrying WallA on: the viewer joins them as a corner,
        // moving each end 6 mm.
        var scene = new LhLegacySceneDto
        {
            wallData = new List<LhLegacyWallDto>
            {
                Wall("WallA", 1, new Vector3(2f, 1.5f, 0f), 0f, 4f),
                Wall("WallB", 2, new Vector3(3.88f, 1.5f, 1.5f), -90f, 3f),
            },
            roomData = new List<LhLegacyRoomDto>(),
        };

        Assert.That(ViewerMoveWarnings(scene).Count, Is.EqualTo(2));
    }

    // Two 1.5-thick walls meeting at a corner, the second pulled the given distance along +X off the first's end.
    // The viewer joins ends up to 55% of 1.5 apart, so both gaps are joined.
    private static List<string> SnapWarnings(float gap)
    {
        var scene = new LhLegacySceneDto
        {
            wallData = new List<LhLegacyWallDto>
            {
                Wall("WallA", 1, new Vector3(2f, 1.5f, 0f), 0f, 4f),
                Wall("WallB", 2, new Vector3(4f + gap, 1.5f, 1.5f), -90f, 3f),
            },
            roomData = new List<LhLegacyRoomDto>(),
        };

        return LhSceneExportValidator.ValidateLegacy(scene).Warnings.FindAll(warning => warning.Contains("viewer moves"));
    }

    private static LhLegacyWallDto Wall(string name, int id, Vector3 center, float yaw, float length)
    {
        return new LhLegacyWallDto
        {
            name = name,
            id = id,
            position = LhVector3Dto.FromVector3(center),
            angle = LhVector3Dto.FromVector3(new Vector3(0f, yaw, 0f)),
            scale = LhVector3Dto.FromVector3(new Vector3(length, 3f, 1.5f)),
            texture = string.Empty,
            segments = new List<LhWallSegmentDto> { new LhWallSegmentDto { scale = LhVector3Dto.FromVector3(Vector3.one) } },
        };
    }

    private static int BuildLegacyRoomVertexCount(LhWorkStateDto state, int roomIndex)
    {
        LhLegacySceneDto scene = LhSceneExportAssembler.BuildLegacy(BuildSnapshot(state), LhExportRotationMath.Instance);
        return scene.roomData[roomIndex].baseboard.mesh.vertices.Count;
    }

    private static void AssertEmpty(LhSurfaceDto baseboard)
    {
        Assert.That(baseboard.meshType, Is.EqualTo(0));
        Assert.That(baseboard.mesh.vertices, Is.Empty);
        Assert.That(baseboard.mesh.triangles, Is.Empty);
    }

    private static void AssertWorldHeights(LhVector3Dto roomPosition, LhSurfaceDto baseboard, float bottom, float top)
    {
        float minY = float.MaxValue;
        float maxY = float.MinValue;
        for (int i = 0; i < baseboard.mesh.vertices.Count; i++)
        {
            float y = roomPosition.y + baseboard.position.y + baseboard.mesh.vertices[i].y;
            minY = Mathf.Min(minY, y);
            maxY = Mathf.Max(maxY, y);
        }

        Assert.That(minY, Is.EqualTo(bottom).Within(Tolerance));
        Assert.That(maxY, Is.EqualTo(top).Within(Tolerance));
    }

    private static LhSceneExportSnapshot BuildSnapshot(LhWorkStateDto state)
    {
        LhWorkStateExportResult result = LhWorkStateExportSnapshotBuilder.Build(state, LoadCatalog(), false);
        Assert.That(result.Ok, Is.True, result.Error);
        return result.Snapshot;
    }

    private static LhWorkStateDto LoadState(string fixtureName)
    {
        return LhWorkStateJson.FromJson(File.ReadAllText(Path.Combine(RepositoryRoot(), "Assets", "Tests", "Editor", "Fixtures", "Golden", fixtureName + ".lhscene")));
    }

    private static LhWebCatalogData LoadCatalog()
    {
        return LhJson.FromJson<LhWebCatalogData>(File.ReadAllText(Path.Combine(RepositoryRoot(), "web", "data", "lh-catalog.json")));
    }

    private static string RepositoryRoot([CallerFilePath] string sourcePath = "")
    {
        return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourcePath), "..", "..", ".."));
    }
}
