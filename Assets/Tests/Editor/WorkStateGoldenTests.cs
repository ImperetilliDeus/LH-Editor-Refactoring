using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using LH.Export;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using static TestReflection;

// Loads each .lhscene fixture into a fresh scene and pins the re-saved work state and both export formats
// byte for byte. These outputs are the contract the core extraction must keep, so a mismatch means a
// behaviour change. To accept an intended change, delete the expected file, rerun, and review the Git diff.
public class WorkStateGoldenTests
{
    private const string FixtureFolder = "Tests/Editor/Fixtures/Golden";
    private const string FurnitureCatalogPath = "Assets/Prefabs/Furniture/FurnitureCatalog.asset";
    private const string ResavedSuffix = ".resaved.lhscene";
    private const string LegacyExportSuffix = ".export-legacy.json";
    private const string ExtendedExportSuffix = ".export-extended.json";

    private static readonly string[] FixtureNames = { "real-0805", "synthetic-current" };

    private readonly List<GameObject> createdObjects = new List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        DestroyCreatedObjects();
    }

    [TestCaseSource(nameof(FixtureNames))]
    public void ResavedWorkState_MatchesGolden(string fixtureName)
    {
        AssertMatchesGolden(fixtureName + ResavedSuffix, Run(fixtureName).Resaved);
    }

    [TestCaseSource(nameof(FixtureNames))]
    public void LegacyExport_MatchesGolden(string fixtureName)
    {
        AssertMatchesGolden(fixtureName + LegacyExportSuffix, Run(fixtureName).LegacyExport);
    }

    [TestCaseSource(nameof(FixtureNames))]
    public void ExtendedExport_MatchesGolden(string fixtureName)
    {
        AssertMatchesGolden(fixtureName + ExtendedExportSuffix, Run(fixtureName).ExtendedExport);
    }

    // The web build has no Unity Quaternion and exports with the managed rotation maths. Its output must have
    // exactly the same structure and text, with numbers within float noise of the desktop's.
    [TestCaseSource(nameof(FixtureNames))]
    public void ManagedRotationExports_StayWithinFloatNoiseOfGolden(string fixtureName)
    {
        GoldenOutputs outputs = Run(fixtureName);
        AssertCloseToGolden(fixtureName + LegacyExportSuffix, outputs.ManagedLegacyExport);
        AssertCloseToGolden(fixtureName + ExtendedExportSuffix, outputs.ManagedExtendedExport);
    }

    // Ids generated during load would make the golden files flaky; this keeps that visible.
    [TestCaseSource(nameof(FixtureNames))]
    public void Outputs_AreTheSameOnEveryLoad(string fixtureName)
    {
        GoldenOutputs first = Run(fixtureName);
        GoldenOutputs second = Run(fixtureName);

        Assert.That(second.Resaved, Is.EqualTo(first.Resaved), "re-saved work state");
        Assert.That(second.LegacyExport, Is.EqualTo(first.LegacyExport), "legacy export");
        Assert.That(second.ExtendedExport, Is.EqualTo(first.ExtendedExport), "extended export");
    }

    private GoldenOutputs Run(string fixtureName)
    {
        string input = File.ReadAllText(GetFixturePath(fixtureName + ".lhscene"));
        Type jsonType = GetAssemblyType("LhWorkStateJson");
        object state = jsonType.GetMethod("FromJson", BindingFlags.Public | BindingFlags.Static)
            .Invoke(null, new object[] { input });
        Assert.That(state, Is.Not.Null, $"{fixtureName}: fixture did not parse.");

        // Rooms and helpers the loader creates at the scene root must not leak into the next load.
        var rootsBeforeLoad = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
        Transform wallRoot = CreateObject("Walls").transform;
        Transform furnitureRoot = CreateObject("FurnitureRoot").transform;
        Component roomManager = CreateObject("RoomManager").AddComponent(GetAssemblyType("RoomManager"));
        UnityEngine.Object furnitureCatalog = AssetDatabase.LoadAssetAtPath(FurnitureCatalogPath, GetAssemblyType("FurnitureCatalog"));
        Assert.That(furnitureCatalog, Is.Not.Null, $"Furniture catalog not found at {FurnitureCatalogPath}.");

        Component openingManager = CreateOpeningPlacementManager(wallRoot, roomManager);

        try
        {
            object result = Load(state, wallRoot, roomManager, furnitureRoot, furnitureCatalog, CreateLoadServices(openingManager));
            Assert.That(GetProperty<bool>(result, "Success"), Is.True, $"{fixtureName}: load failed: {GetProperty<string>(result, "Message")}");

            // In the editor the rooms restored after the walls raise RoomsChanged, and the next Update resolves
            // each opening's facing against them before anything can be exported.
            InvokePrivate(openingManager, "MarkFacingDirty");
            InvokePrivate(openingManager, "RefreshFacingIfDirty");

            string resaved = BuildResavedJson(wallRoot, roomManager, furnitureRoot, jsonType);
            string legacyExport = BuildExportJson(wallRoot, roomManager, "LegacyExact");
            string extendedExport = BuildExportJson(wallRoot, roomManager, "Extended");
            LhSceneExportSnapshot snapshot = (LhSceneExportSnapshot)GetAssemblyType("LH.Export.LhSceneExporter")
                .GetMethod("CreateExportSnapshot", BindingFlags.Public | BindingFlags.Static)
                .Invoke(null, new object[] { wallRoot, roomManager, Vector3.zero });
            return new GoldenOutputs(
                resaved,
                legacyExport,
                extendedExport,
                LhJson.ToJson(LhSceneExportAssembler.BuildLegacy(snapshot, LhExportRotationMath.Instance), true),
                LhJson.ToJson(LhSceneExportAssembler.Build(snapshot, LhExportRotationMath.Instance), true));
        }
        finally
        {
            DestroyCreatedObjects();
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (!rootsBeforeLoad.Contains(root))
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }
    }

    // Without this manager the loader leaves opening walls unsplit and every opening unflipped, which is not
    // what the editor exports. Only the data-related part of its Awake is reproduced; UI binding is skipped.
    private Component CreateOpeningPlacementManager(Transform wallRoot, Component roomManager)
    {
        Component manager = CreateObject("WallOpeningPlacementManager").AddComponent(GetAssemblyType("WallOpeningPlacementManager"));
        SetPrivateField(manager, "wallRoot", wallRoot);
        SetPrivateField(manager, "roomManager", roomManager);
        InvokePrivate(manager, "CreateDeactivatedWallsHolder");
        InvokePrivate(manager, "EnsureCachedResources");
        return manager;
    }

    private static object CreateLoadServices(Component openingManager)
    {
        ConstructorInfo constructor = GetAssemblyType("LhWorkStateLoadServices").GetConstructor(new[]
        {
            GetAssemblyType("HandleManager"),
            GetAssemblyType("WallSelectionManager"),
            GetAssemblyType("WallLengthDisplay"),
            GetAssemblyType("WallOpeningPlacementManager"),
            GetAssemblyType("FurniturePlacementManager"),
            GetAssemblyType("DrawManager"),
            GetAssemblyType("DrawingOverlayManager"),
        });
        Assert.That(constructor, Is.Not.Null);
        return constructor.Invoke(new object[] { null, null, null, openingManager, null, null, null });
    }

    private static object Load(object state, Transform wallRoot, Component roomManager, Transform furnitureRoot, UnityEngine.Object furnitureCatalog, object services)
    {
        MethodInfo load = GetAssemblyType("LhWorkStateLoader").GetMethod(
            "Load",
            BindingFlags.Public | BindingFlags.Static,
            null,
            new[]
            {
                GetAssemblyType("LhWorkStateDto"),
                typeof(Transform),
                GetAssemblyType("RoomManager"),
                typeof(Transform),
                GetAssemblyType("FurnitureCatalog"),
                GetAssemblyType("LhWorkStateLoadServices"),
            },
            null);
        Assert.That(load, Is.Not.Null);
        return load.Invoke(null, new[] { state, wallRoot, roomManager, furnitureRoot, (object)furnitureCatalog, services });
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(field, Is.Not.Null, $"Field '{fieldName}' was not found on {target.GetType().Name}.");
        field.SetValue(target, value);
    }

    private static void InvokePrivate(object target, string methodName)
    {
        MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
        Assert.That(method, Is.Not.Null, $"Method '{methodName}' was not found on {target.GetType().Name}.");
        method.Invoke(target, null);
    }

    private static string BuildResavedJson(Transform wallRoot, Component roomManager, Transform furnitureRoot, Type jsonType)
    {
        object resaved = GetAssemblyType("LhWorkStateBuilder").GetMethod("Build", BindingFlags.Public | BindingFlags.Static)
            .Invoke(null, new object[] { wallRoot, roomManager, furnitureRoot });
        return (string)jsonType.GetMethod("ToJson", BindingFlags.Public | BindingFlags.Static)
            .Invoke(null, new[] { resaved, true });
    }

    private static string BuildExportJson(Transform wallRoot, Component roomManager, string exportModeName)
    {
        Type modeType = GetAssemblyType("LH.Export.LhSceneExportBuilder+ExportMode");
        var warnings = new List<string>();
        var errors = new List<string>();
        object[] arguments =
        {
            wallRoot,
            roomManager,
            Vector3.zero,
            Enum.Parse(modeType, exportModeName),
            true,
            warnings,
            errors,
            null,
        };

        bool built = (bool)GetAssemblyType("LH.Export.LhSceneExporter")
            .GetMethod("TryBuildExportJson", BindingFlags.Public | BindingFlags.Static)
            .Invoke(null, arguments);
        Assert.That(built, Is.True, $"{exportModeName} export failed:\n{string.Join("\n", errors)}");
        return (string)arguments[7];
    }

    private static void AssertMatchesGolden(string fileName, string actual)
    {
        string normalizedActual = Normalize(actual);
        string expectedPath = GetFixturePath(fileName);
        if (!File.Exists(expectedPath))
        {
            File.WriteAllText(expectedPath, normalizedActual + "\n");
            Assert.Fail($"Created golden file {fileName}. Review it, then commit it with a .meta file.");
        }

        string expected = Normalize(File.ReadAllText(expectedPath));
        if (string.Equals(expected, normalizedActual, StringComparison.Ordinal))
        {
            return;
        }

        string actualPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "GoldenActual", fileName));
        Directory.CreateDirectory(Path.GetDirectoryName(actualPath));
        File.WriteAllText(actualPath, normalizedActual + "\n");
        Assert.Fail($"{fileName} differs from the golden output.\n{DescribeFirstDifference(expected, normalizedActual)}\nActual output: {actualPath}");
    }

    private static readonly Regex NumberPattern = new Regex(@"-?\d+(\.\d+)?(e-?\d+)?|NaN|-?Infinity", RegexOptions.CultureInvariant);

    // Same text once numbers are masked, and every number within 1e-3 (relative above 1), with angles allowed to
    // wrap at 360 degrees.
    private static void AssertCloseToGolden(string fileName, string actual)
    {
        string expected = Normalize(File.ReadAllText(GetFixturePath(fileName)));
        string normalizedActual = Normalize(actual);
        Assert.That(NumberPattern.Replace(normalizedActual, "#"), Is.EqualTo(NumberPattern.Replace(expected, "#")), $"{fileName}: structure or text differs");

        MatchCollection expectedNumbers = NumberPattern.Matches(expected);
        MatchCollection actualNumbers = NumberPattern.Matches(normalizedActual);
        double largestDifference = 0;
        for (int i = 0; i < expectedNumbers.Count; i++)
        {
            double e = double.Parse(expectedNumbers[i].Value, CultureInfo.InvariantCulture);
            double a = double.Parse(actualNumbers[i].Value, CultureInfo.InvariantCulture);
            double difference = Math.Abs(e - a);
            if (Math.Abs(difference - 360.0) < difference)
            {
                difference = Math.Abs(difference - 360.0);
            }

            difference /= Math.Max(1.0, Math.Abs(e));
            largestDifference = Math.Max(largestDifference, difference);
            Assert.That(difference, Is.LessThanOrEqualTo(1e-3), $"{fileName}: number {i} expected {expectedNumbers[i].Value}, actual {actualNumbers[i].Value}");
        }

        TestContext.WriteLine($"{fileName}: {expectedNumbers.Count} numbers, largest relative difference {largestDifference:E2}");
    }

    private static string DescribeFirstDifference(string expected, string actual)
    {
        string[] expectedLines = expected.Split('\n');
        string[] actualLines = actual.Split('\n');
        int lineCount = Math.Max(expectedLines.Length, actualLines.Length);
        for (int i = 0; i < lineCount; i++)
        {
            string expectedLine = i < expectedLines.Length ? expectedLines[i] : "<end of file>";
            string actualLine = i < actualLines.Length ? actualLines[i] : "<end of file>";
            if (!string.Equals(expectedLine, actualLine, StringComparison.Ordinal))
            {
                string previous = i > 0 && i - 1 < expectedLines.Length ? expectedLines[i - 1] : string.Empty;
                return $"First difference at line {i + 1} (after \"{previous.Trim()}\"):\n  expected: {expectedLine.Trim()}\n  actual:   {actualLine.Trim()}";
            }
        }

        return "No line differs; only the ending does.";
    }

    private static string Normalize(string text)
    {
        return (text ?? string.Empty).Replace("\r\n", "\n").TrimEnd();
    }

    private static string GetFixturePath(string fileName)
    {
        return Path.Combine(Application.dataPath, FixtureFolder, fileName);
    }

    private static T GetProperty<T>(object target, string propertyName)
    {
        PropertyInfo property = target.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
        Assert.That(property, Is.Not.Null, $"Property '{propertyName}' was not found on {target.GetType().Name}.");
        return (T)property.GetValue(target);
    }

    private GameObject CreateObject(string name)
    {
        var gameObject = new GameObject(name);
        createdObjects.Add(gameObject);
        return gameObject;
    }

    private void DestroyCreatedObjects()
    {
        for (int i = createdObjects.Count - 1; i >= 0; i--)
        {
            if (createdObjects[i] != null)
            {
                UnityEngine.Object.DestroyImmediate(createdObjects[i]);
            }
        }

        createdObjects.Clear();
    }

    private readonly struct GoldenOutputs
    {
        public GoldenOutputs(string resaved, string legacyExport, string extendedExport, string managedLegacyExport, string managedExtendedExport)
        {
            Resaved = resaved;
            LegacyExport = legacyExport;
            ExtendedExport = extendedExport;
            ManagedLegacyExport = managedLegacyExport;
            ManagedExtendedExport = managedExtendedExport;
        }

        public string Resaved { get; }

        public string LegacyExport { get; }

        public string ExtendedExport { get; }

        public string ManagedLegacyExport { get; }

        public string ManagedExtendedExport { get; }
    }
}
