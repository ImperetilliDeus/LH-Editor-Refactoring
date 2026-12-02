using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using LH.Web.Plan;
using NUnit.Framework;

// The web export of the golden work states must match the editor's golden exports: the same JSON tree, with
// numbers within float noise (the managed rotation maths and float order change the last digits).
public class SceneExporterTests
{
    [TestCase("real-0805", "legacy")]
    [TestCase("real-0805", "extended")]
    [TestCase("synthetic-current", "legacy")]
    [TestCase("synthetic-current", "extended")]
    public void Export_WithoutSceneDefaults_MatchesTheGoldenExport(string fixture, string mode)
    {
        // The goldens were made in edit-mode tests, where the room manager has no texture defaults.
        SceneExportResult result = SceneExporter.Export(ReadFixture(fixture + ".lhscene"), mode, useSceneDefaults: false);

        Assert.That(result.Ok, Is.True, result.Error + string.Join("\n", result.Errors));
        using JsonDocument expected = JsonDocument.Parse(ReadFixture($"{fixture}.export-{mode}.json"));
        using JsonDocument actual = JsonDocument.Parse(result.Json);
        AssertSameTree(expected.RootElement, actual.RootElement, "$");
    }

    [Test]
    public void Export_WithSceneDefaults_FillsEmptyTexturesLikeTheEditorApp()
    {
        SceneExportResult result = SceneExporter.Export(ReadFixture("real-0805.lhscene"), "legacy");

        Assert.That(result.Ok, Is.True, result.Error);
        Assert.That(result.Json, Does.Contain(SceneExporter.Catalog.defaultFloorTextureCode));

        // Baseboards have no texture code, so only the wall, floor and ceiling textures the defaults fill are checked.
        using JsonDocument document = JsonDocument.Parse(result.Json);
        foreach (JsonElement wall in document.RootElement.GetProperty("wallData").EnumerateArray())
        {
            Assert.That(wall.GetProperty("texture").GetString(), Is.Not.Empty, "wallData texture");
        }

        foreach (JsonElement room in document.RootElement.GetProperty("roomData").EnumerateArray())
        {
            Assert.That(room.GetProperty("floor").GetProperty("texture").GetString(), Is.Not.Empty, "floor texture");
            Assert.That(room.GetProperty("ceil").GetProperty("texture").GetString(), Is.Not.Empty, "ceil texture");
        }
    }

    [Test]
    public void Export_ReportsUnreadableFilesAndUnknownModes()
    {
        Assert.That(SceneExporter.Export("{ not json", "legacy").Ok, Is.False);
        Assert.That(SceneExporter.Export(ReadFixture("synthetic-current.lhscene"), "other").Ok, Is.False);
    }

    [Test]
    public void EmbeddedCatalog_HoldsTheEditorCatalogs()
    {
        Assert.That(SceneExporter.Catalog.openingTypes, Is.Not.Empty);
        Assert.That(SceneExporter.Catalog.furniture, Is.Not.Empty);
        Assert.That(SceneExporter.Catalog.roomTypes, Is.Not.Empty);
    }

    private static void AssertSameTree(JsonElement expected, JsonElement actual, string path)
    {
        Assert.That(actual.ValueKind, Is.EqualTo(expected.ValueKind), path);
        switch (expected.ValueKind)
        {
            case JsonValueKind.Object:
                var expectedNames = new System.Collections.Generic.List<string>();
                var actualNames = new System.Collections.Generic.List<string>();
                foreach (JsonProperty property in expected.EnumerateObject())
                {
                    expectedNames.Add(property.Name);
                }

                foreach (JsonProperty property in actual.EnumerateObject())
                {
                    actualNames.Add(property.Name);
                }

                Assert.That(actualNames, Is.EqualTo(expectedNames), path);
                foreach (JsonProperty property in expected.EnumerateObject())
                {
                    AssertSameTree(property.Value, actual.GetProperty(property.Name), path + "." + property.Name);
                }

                break;
            case JsonValueKind.Array:
                Assert.That(actual.GetArrayLength(), Is.EqualTo(expected.GetArrayLength()), path);
                for (int i = 0; i < expected.GetArrayLength(); i++)
                {
                    AssertSameTree(expected[i], actual[i], $"{path}[{i}]");
                }

                break;
            case JsonValueKind.Number:
                double e = expected.GetDouble();
                double a = actual.GetDouble();
                double difference = Math.Abs(e - a);
                if (Math.Abs(difference - 360.0) < difference)
                {
                    difference = Math.Abs(difference - 360.0);
                }

                Assert.That(difference / Math.Max(1.0, Math.Abs(e)), Is.LessThanOrEqualTo(1e-3), $"{path}: expected {e}, actual {a}");
                break;
            default:
                Assert.That(actual.ToString(), Is.EqualTo(expected.ToString()), path);
                break;
        }
    }

    private static string ReadFixture(string fileName, [CallerFilePath] string sourcePath = "")
    {
        string root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourcePath)!, "..", ".."));
        return File.ReadAllText(Path.Combine(root, "Assets", "Tests", "Editor", "Fixtures", "Golden", fileName));
    }
}
