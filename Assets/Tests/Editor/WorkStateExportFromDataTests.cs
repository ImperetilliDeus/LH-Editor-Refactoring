using System;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using LH.Export;
using NUnit.Framework;

// Exports and re-saves the golden work states without a scene, from the work state and web/data/lh-catalog.json
// alone, as the web version does, and compares with what the editor made. The same file also runs in
// core/LH.Core.Tests.
public class WorkStateExportFromDataTests
{
    private static readonly string[] FixtureNames = { "real-0805", "synthetic-current" };
    private static readonly Regex NumberPattern = new Regex(@"-?\d+(\.\d+)?(e-?\d+)?|NaN|-?Infinity", RegexOptions.CultureInvariant);

    [TestCaseSource(nameof(FixtureNames))]
    public void LegacyExport_FromData_StaysWithinFloatNoiseOfGolden(string fixtureName)
    {
        LhSceneExportSnapshot snapshot = BuildSnapshot(fixtureName);

        string actual = LhJson.ToJson(LhSceneExportAssembler.BuildLegacy(snapshot, LhExportRotationMath.Instance), true);

        AssertCloseToGolden(fixtureName + ".export-legacy.json", actual);
    }

    [TestCaseSource(nameof(FixtureNames))]
    public void ExtendedExport_FromData_StaysWithinFloatNoiseOfGolden(string fixtureName)
    {
        LhSceneExportSnapshot snapshot = BuildSnapshot(fixtureName);

        string actual = LhJson.ToJson(LhSceneExportAssembler.Build(snapshot, LhExportRotationMath.Instance), true);

        AssertCloseToGolden(fixtureName + ".export-extended.json", actual);
    }

    [TestCaseSource(nameof(FixtureNames))]
    public void ResavedWorkState_FromData_StaysWithinFloatNoiseOfGolden(string fixtureName)
    {
        LhWorkStateDto state = LhWorkStateJson.FromJson(File.ReadAllText(FixturePath(fixtureName + ".lhscene")));

        string actual = LhWorkStateSaveSnapshotBuilder.Save(state, LoadCatalog(), false, out string error);

        Assert.That(actual, Is.Not.Null, error);
        AssertCloseToGolden(fixtureName + ".resaved.lhscene", actual);
    }

    [Test]
    public void Save_LeavesTheCallersWorkStateUnchangedAndReportsAnUnloadableOne()
    {
        LhWorkStateDto state = LhWorkStateJson.FromJson(File.ReadAllText(FixturePath("real-0805.lhscene")));
        string before = LhWorkStateJson.ToJson(state, false);
        LhWorkStateDto broken = LhWorkStateDto.CreateEmpty();
        broken.walls.Add(new LhWorkWallDto());

        LhWorkStateSaveSnapshotBuilder.Save(state, LoadCatalog(), false, out _);
        string brokenText = LhWorkStateSaveSnapshotBuilder.Save(broken, LoadCatalog(), false, out string error);

        Assert.That(LhWorkStateJson.ToJson(state, false), Is.EqualTo(before));
        Assert.That(brokenText, Is.Null);
        Assert.That(error, Does.Contain("Wall #0"));
    }

    [Test]
    public void Build_LeavesTheCallersWorkStateUnchanged()
    {
        string text = File.ReadAllText(FixturePath("real-0805.lhscene"));
        LhWorkStateDto state = LhWorkStateJson.FromJson(text);
        string before = LhWorkStateJson.ToJson(state, false);

        LhWorkStateExportSnapshotBuilder.Build(state, LoadCatalog(), false);

        Assert.That(LhWorkStateJson.ToJson(state, false), Is.EqualTo(before));
    }

    [Test]
    public void Build_WithSceneDefaults_UsesTheEditorsTextureDefaults()
    {
        LhWebCatalogData catalog = LoadCatalog();
        LhWorkStateDto state = LhWorkStateJson.FromJson(File.ReadAllText(FixturePath("real-0805.lhscene")));

        LhWorkStateExportResult result = LhWorkStateExportSnapshotBuilder.Build(state, catalog, true);

        Assert.That(result.Ok, Is.True, result.Error);
        Assert.That(result.Snapshot.TextureDefaults, Is.Not.Null);
        Assert.That(result.Snapshot.TextureDefaults.Floor, Is.EqualTo(catalog.defaultFloorTextureCode));
        Assert.That(result.Snapshot.DefaultWallTopY, Is.EqualTo(catalog.defaultWallTopY));
    }

    [Test]
    public void Build_ReportsAWorkStateTheEditorWouldNotLoad()
    {
        LhWorkStateDto state = LhWorkStateDto.CreateEmpty();
        state.walls.Add(new LhWorkWallDto());

        LhWorkStateExportResult result = LhWorkStateExportSnapshotBuilder.Build(state, LoadCatalog(), false);

        Assert.That(result.Ok, Is.False);
        Assert.That(result.Error, Does.Contain("Wall #0"));
    }

    private static LhSceneExportSnapshot BuildSnapshot(string fixtureName)
    {
        LhWorkStateDto state = LhWorkStateJson.FromJson(File.ReadAllText(FixturePath(fixtureName + ".lhscene")));
        LhWorkStateExportResult result = LhWorkStateExportSnapshotBuilder.Build(state, LoadCatalog(), false);
        Assert.That(result.Ok, Is.True, result.Error);
        return result.Snapshot;
    }

    private static LhWebCatalogData LoadCatalog()
    {
        string path = Path.Combine(RepositoryRoot(), "web", "data", "lh-catalog.json");
        Assert.That(File.Exists(path), Is.True, $"{path} is missing: run LH/Web/Export Catalog Data in the editor.");
        return LhJson.FromJson<LhWebCatalogData>(File.ReadAllText(path));
    }

    // Same text once numbers are masked, and every number within 1e-3 (relative above 1), with angles allowed to
    // wrap at 360 degrees; the managed rotation maths and float order make the last digits differ from Unity's.
    private static void AssertCloseToGolden(string fileName, string actual)
    {
        string expected = Normalize(File.ReadAllText(FixturePath(fileName)));
        string normalizedActual = Normalize(actual);
        Assert.That(NumberPattern.Replace(normalizedActual, "#"), Is.EqualTo(NumberPattern.Replace(expected, "#")), $"{fileName}: structure or text differs");

        MatchCollection expectedNumbers = NumberPattern.Matches(expected);
        MatchCollection actualNumbers = NumberPattern.Matches(normalizedActual);
        for (int i = 0; i < expectedNumbers.Count; i++)
        {
            // Identical text needs no parsing; ids can hold digit runs such as "1e400" that overflow a double.
            if (string.Equals(expectedNumbers[i].Value, actualNumbers[i].Value, StringComparison.Ordinal))
            {
                continue;
            }

            double e =double.Parse(expectedNumbers[i].Value, CultureInfo.InvariantCulture);
            double a = double.Parse(actualNumbers[i].Value, CultureInfo.InvariantCulture);
            double difference = Math.Abs(e - a);
            if (Math.Abs(difference - 360.0) < difference)
            {
                difference = Math.Abs(difference - 360.0);
            }

            difference /= Math.Max(1.0, Math.Abs(e));
            Assert.That(difference, Is.LessThanOrEqualTo(1e-3), $"{fileName}: number {i} expected {expectedNumbers[i].Value}, actual {actualNumbers[i].Value}");
        }
    }

    private static string Normalize(string text)
    {
        return (text ?? string.Empty).Replace("\r\n", "\n").TrimEnd();
    }

    private static string FixturePath(string fileName)
    {
        return Path.Combine(RepositoryRoot(), "Assets", "Tests", "Editor", "Fixtures", "Golden", fileName);
    }

    private static string RepositoryRoot([CallerFilePath] string sourcePath = "")
    {
        return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourcePath), "..", "..", ".."));
    }
}
