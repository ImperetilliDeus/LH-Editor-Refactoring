using System.IO;
using System.Runtime.CompilerServices;
using LH.Export;
using LH.Schema;
using NUnit.Framework;

// The viewer export's room wall finishes, built from data as the web version does. The same file also runs in
// core/LH.Core.Tests.
public class WallFinishExportTests
{
    [Test]
    public void BathroomsAndUtilityRooms_GetTheirFinishAndOtherRoomsNone()
    {
        LhSceneExportSnapshot snapshot = BuildSnapshot("real-0805");
        LhLegacySceneDto legacy = LhSceneExportAssembler.BuildLegacy(snapshot, LhExportRotationMath.Instance);
        LhSceneDto extended = LhSceneExportAssembler.Build(snapshot, LhExportRotationMath.Instance);

        int finished = 0;
        for (int i = 0; i < legacy.roomData.Count; i++)
        {
            LhLegacyRoomDto room = legacy.roomData[i];
            string expected = room.name.Contains("욕실") ? "W007" : room.name.Contains("발코니") ? "W003" : string.Empty;
            if (expected.Length == 0)
            {
                Assert.That(room.wallFinish.meshType, Is.EqualTo(0), room.name);
                Assert.That(room.wallFinish.mesh.vertices, Is.Empty, room.name);
                continue;
            }

            finished++;
            Assert.That(room.wallFinish.meshType, Is.EqualTo(1), room.name);
            Assert.That(room.wallFinish.texture, Is.EqualTo(expected), room.name);
            Assert.That(room.wallFinish.mesh.vertices, Is.Not.Empty, room.name);
            Assert.That(room.wallFinish.mesh.uvs.Count, Is.EqualTo(room.wallFinish.mesh.vertices.Count), room.name);
            Assert.That(extended.roomData[i].wallFinish.texture, Is.EqualTo(expected), room.name);
        }

        Assert.That(finished, Is.EqualTo(4), "two bathrooms and two balconies");
        Assert.That(LhSceneExportValidator.ValidateLegacy(legacy).Errors, Is.Empty);
    }

    [Test]
    public void SnapshotWithoutBaseboardRules_ExportsNoFinish()
    {
        LhSceneExportSnapshot snapshot = BuildSnapshot("real-0805");
        snapshot.Baseboard = null;

        LhLegacySceneDto legacy = LhSceneExportAssembler.BuildLegacy(snapshot, LhExportRotationMath.Instance);

        for (int i = 0; i < legacy.roomData.Count; i++)
        {
            Assert.That(legacy.roomData[i].wallFinish.meshType, Is.EqualTo(0));
        }
    }

    private static LhSceneExportSnapshot BuildSnapshot(string fixtureName)
    {
        string root = RepositoryRoot();
        LhWorkStateDto state = LhWorkStateJson.FromJson(File.ReadAllText(Path.Combine(root, "Assets", "Tests", "Editor", "Fixtures", "Golden", fixtureName + ".lhscene")));
        LhWebCatalogData catalog = LhJson.FromJson<LhWebCatalogData>(File.ReadAllText(Path.Combine(root, "web", "data", "lh-catalog.json")));
        LhWorkStateExportResult result = LhWorkStateExportSnapshotBuilder.Build(state, catalog, false);
        Assert.That(result.Ok, Is.True, result.Error);
        return result.Snapshot;
    }

    private static string RepositoryRoot([CallerFilePath] string sourcePath = "")
    {
        return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourcePath), "..", "..", ".."));
    }
}
