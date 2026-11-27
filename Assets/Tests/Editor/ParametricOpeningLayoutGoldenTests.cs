using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using static TestReflection;

// Pins door/window model resizing for every parametric catalog type: the part transforms after a fixed sequence
// of target sizes are compared byte for byte with a committed golden file per type.
public class ParametricOpeningLayoutGoldenTests
{
    private const string FixtureFolder = "Tests/Editor/Fixtures/Golden";
    private const string CatalogResourcePath = "OpeningTypeCatalog";
    private const float MinimumModelBoundsSize = 0.0001f;

    private GameObject instance;

    [TearDown]
    public void TearDown()
    {
        if (instance != null)
        {
            UnityEngine.Object.DestroyImmediate(instance);
            instance = null;
        }
    }

    public static IEnumerable CatalogCases()
    {
        UnityEngine.Object catalog = LoadCatalog();
        if (catalog == null)
        {
            yield return new TestCaseData(-1, "missing-catalog").SetName("ResizeSequence_MatchesGolden(missing-catalog)");
            yield break;
        }

        IList items = GetItems(catalog);
        var usedKeys = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < items.Count; i++)
        {
            object item = items[i];
            if (!GetProperty<bool>(item, "UseParametricModel") || GetProperty<GameObject>(item, "ModelPrefab") == null)
            {
                continue;
            }

            string key = GetProperty<string>(item, "TypeKey");
            if (string.IsNullOrWhiteSpace(key))
            {
                key = GetProperty<GameObject>(item, "ModelPrefab").name;
            }

            key = SanitizeFileName(key);
            string uniqueKey = key;
            for (int suffix = 2; !usedKeys.Add(uniqueKey); suffix++)
            {
                uniqueKey = key + "-" + suffix.ToString(CultureInfo.InvariantCulture);
            }

            yield return new TestCaseData(i, uniqueKey).SetName($"ResizeSequence_MatchesGolden({uniqueKey})");
        }
    }

    [TestCaseSource(nameof(CatalogCases))]
    public void ResizeSequence_MatchesGolden(int itemIndex, string fileKey)
    {
        UnityEngine.Object catalog = LoadCatalog();
        Assert.That(catalog, Is.Not.Null, $"Resources/{CatalogResourcePath} was not found.");
        Assert.That(itemIndex, Is.GreaterThanOrEqualTo(0));

        object item = GetItems(catalog)[itemIndex];
        GameObject prefab = GetProperty<GameObject>(item, "ModelPrefab");
        bool usesBlenderLocalAxes = GetProperty<bool>(item, "UsesBlenderLocalAxes");
        string profileKey = GetProperty<string>(item, "ParametricProfileKey");
        Vector3 authoredSize = GetProperty<Vector3>(item, "AuthoredSize");
        Vector3 catalogReferenceSize = GetProperty<Vector3>(item, "ReferenceSize");

        // Same choice as WallOpening: the authored size wins when it is valid.
        Vector3 reference = IsValidReferenceSize(authoredSize) ? authoredSize : catalogReferenceSize;

        Type modelType = GetAssemblyType("ParametricOpeningModel");
        MethodInfo apply = modelType.GetMethod(
            "ApplyOpeningSize",
            BindingFlags.Public | BindingFlags.Instance,
            null,
            new[] { typeof(Vector3), typeof(Vector3), typeof(bool), typeof(string) },
            null);
        Assert.That(apply, Is.Not.Null, "ParametricOpeningModel.ApplyOpeningSize was not found.");

        instance = UnityEngine.Object.Instantiate(prefab);
        Component model = instance.GetComponentInChildren(modelType, true);
        if (model == null)
        {
            model = instance.AddComponent(modelType);
        }

        Vector3[] targets =
        {
            reference,
            Vector3.Scale(reference, new Vector3(1.5f, 1f, 1f)),
            Vector3.Scale(reference, new Vector3(1f, 1.4f, 1.4f)),
            Vector3.Scale(reference, new Vector3(0.8f, 0.8f, 1f)),
            reference,
        };

        var builder = new StringBuilder();
        for (int step = 0; step < targets.Length; step++)
        {
            apply.Invoke(model, new object[] { targets[step], reference, usesBlenderLocalAxes, profileKey });
            AppendStep(builder, step, targets[step], instance.transform);
        }

        AssertMatchesGolden($"parametric-{fileKey}.txt", builder.ToString());
    }

    private static void AppendStep(StringBuilder builder, int step, Vector3 target, Transform root)
    {
        builder.Append("step ").Append(step.ToString(CultureInfo.InvariantCulture))
            .Append(" target=").Append(FormatVector(target)).Append('\n');

        Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < transforms.Length; i++)
        {
            Transform t = transforms[i];
            if (t == root)
            {
                continue;
            }

            Quaternion q = t.localRotation;
            builder.Append(step.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(GetRelativePath(t, root)).Append('|')
                .Append(t.gameObject.activeSelf ? "True" : "False").Append('|')
                .Append(FormatVector(t.localPosition)).Append('|')
                .Append(FormatFloat(q.x)).Append(',').Append(FormatFloat(q.y)).Append(',')
                .Append(FormatFloat(q.z)).Append(',').Append(FormatFloat(q.w)).Append('|')
                .Append(FormatVector(t.localScale)).Append('\n');
        }
    }

    private static string GetRelativePath(Transform t, Transform root)
    {
        string path = t.name;
        for (Transform parent = t.parent; parent != null && parent != root; parent = parent.parent)
        {
            path = parent.name + "/" + path;
        }

        return path;
    }

    private static string FormatVector(Vector3 v)
    {
        return FormatFloat(v.x) + "," + FormatFloat(v.y) + "," + FormatFloat(v.z);
    }

    private static string FormatFloat(float value)
    {
        if (Math.Abs(value) < 5e-7f)
        {
            value = 0f;
        }

        return value.ToString("F6", CultureInfo.InvariantCulture);
    }

    private static bool IsValidReferenceSize(Vector3 value)
    {
        return value.x > MinimumModelBoundsSize &&
               value.y > MinimumModelBoundsSize &&
               value.z > MinimumModelBoundsSize;
    }

    private static UnityEngine.Object LoadCatalog()
    {
        return Resources.Load(CatalogResourcePath, GetAssemblyType("OpeningTypeCatalog"));
    }

    private static IList GetItems(UnityEngine.Object catalog)
    {
        // Items is IReadOnlyList<T>, which does not implement IList; the backing List<T> does.
        object items = GetProperty<object>(catalog, "Items");
        Assert.That(items, Is.InstanceOf<IList>());
        return (IList)items;
    }

    private static string SanitizeFileName(string key)
    {
        var builder = new StringBuilder(key.Length);
        foreach (char c in key.Trim())
        {
            builder.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.' ? c : '_');
        }

        return builder.ToString();
    }

    private static T GetProperty<T>(object target, string propertyName)
    {
        PropertyInfo property = target.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
        Assert.That(property, Is.Not.Null, $"Property '{propertyName}' was not found on {target.GetType().Name}.");
        return (T)property.GetValue(target);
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
}
