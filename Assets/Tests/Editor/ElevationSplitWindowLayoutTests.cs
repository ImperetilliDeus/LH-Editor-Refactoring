using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using static TestReflection;
using Object = UnityEngine.Object;

public class ElevationSplitWindowLayoutTests
{
    private const string PrefabPath = "Assets/Prefabs/Furniture/Models/Prefabs/Window/ElevationSplit/S004.prefab";
    private const string UpperGlassPrefix = "Stretch_ElevGlass_Upper_";
    private const string LowerGlassPrefix = "Stretch_ElevGlass_Lower_";
    private const string MullionPrefix = "Fixed_ElevMullion_";
    private const float Frame = 0.6f;
    private const float Mullion = 0.5f;
    private const float Transom = 0.5f;
    private const float SidePaneWidth = 6.5f;
    private const float TransomHeightFromBottom = 11f;
    private const float Tolerance = 0.001f;

    private static readonly Vector3 AuthoredSize = new Vector3(30f, 23f, 1f);

    private GameObject instance;

    [TearDown]
    public void TearDown()
    {
        if (instance != null)
        {
            Object.DestroyImmediate(instance);
        }
    }

    [TestCase(12f)]
    [TestCase(20f)]
    [TestCase(23.9f)]
    public void Resize_BelowThreshold_UsesTwoEqualColumns(float width)
    {
        Apply(new Vector3(width, 23f, 1f));

        foreach (string prefix in new[] { UpperGlassPrefix, LowerGlassPrefix })
        {
            List<Transform> panes = GetActive(prefix);
            Assert.That(panes.Count, Is.EqualTo(2), $"{prefix} count at width {width}");
            float expected = (width - Frame * 2f - Mullion) * 0.5f;
            Assert.That(GetSize(panes[0]).x, Is.EqualTo(expected).Within(Tolerance));
            Assert.That(GetSize(panes[1]).x, Is.EqualTo(expected).Within(Tolerance));
        }

        Assert.That(GetActive(MullionPrefix).Count, Is.EqualTo(1));
    }

    [TestCase(24f)]
    [TestCase(30f)]
    [TestCase(40f)]
    public void Resize_AtOrAboveThreshold_KeepsSidePanesAndStretchesCenter(float width)
    {
        Apply(new Vector3(width, 23f, 1f));

        foreach (string prefix in new[] { UpperGlassPrefix, LowerGlassPrefix })
        {
            List<Transform> panes = GetActive(prefix);
            Assert.That(panes.Count, Is.EqualTo(3), $"{prefix} count at width {width}");
            Assert.That(GetSize(panes[0]).x, Is.EqualTo(SidePaneWidth).Within(Tolerance));
            Assert.That(GetSize(panes[2]).x, Is.EqualTo(SidePaneWidth).Within(Tolerance));
            float expectedCenter = width - Frame * 2f - Mullion * 2f - SidePaneWidth * 2f;
            Assert.That(GetSize(panes[1]).x, Is.EqualTo(expectedCenter).Within(Tolerance));
        }

        Assert.That(GetActive(MullionPrefix).Count, Is.EqualTo(2));
    }

    [Test]
    public void Resize_SwitchingBackToTwoColumnsDeactivatesThirdColumn()
    {
        Apply(new Vector3(30f, 23f, 1f));
        Apply(new Vector3(20f, 23f, 1f));

        Assert.That(GetActive(UpperGlassPrefix).Count, Is.EqualTo(2));
        Assert.That(GetActive(LowerGlassPrefix).Count, Is.EqualTo(2));
        Assert.That(GetActive(MullionPrefix).Count, Is.EqualTo(1));
    }

    [TestCase(18f)]
    [TestCase(23f)]
    [TestCase(24f)]
    public void Resize_KeepsTransomAtFixedHeightAboveBottom(float height)
    {
        Apply(new Vector3(30f, height, 1f));

        float halfHeight = height * 0.5f;
        float transomY = FindChild("Stretch_ElevTransom").localPosition.y;
        Assert.That(transomY, Is.EqualTo(-halfHeight + TransomHeightFromBottom).Within(Tolerance));

        float expectedLower = TransomHeightFromBottom - Transom * 0.5f - Frame;
        float expectedUpper = halfHeight - Frame - (transomY + Transom * 0.5f);
        foreach (Transform pane in GetActive(LowerGlassPrefix))
        {
            Assert.That(GetSize(pane).y, Is.EqualTo(expectedLower).Within(Tolerance), pane.name);
        }

        foreach (Transform pane in GetActive(UpperGlassPrefix))
        {
            Assert.That(GetSize(pane).y, Is.EqualTo(expectedUpper).Within(Tolerance), pane.name);
        }
    }

    [TestCase(12f)]
    [TestCase(23.9f)]
    [TestCase(24f)]
    [TestCase(40f)]
    public void Resize_FramesMullionsAndPanesAbutWithoutOverlap(float width)
    {
        Apply(new Vector3(width, 23f, 1f));

        List<Transform> row = new List<Transform>
        {
            FindChild("Fixed_ElevFrame_Left"),
            FindChild("Fixed_ElevFrame_Right"),
        };
        row.AddRange(GetActive(MullionPrefix));
        row.AddRange(GetActive(UpperGlassPrefix));
        row.Sort((left, right) => left.localPosition.x.CompareTo(right.localPosition.x));

        Assert.That(row[0].localPosition.x - GetSize(row[0]).x * 0.5f, Is.EqualTo(-width * 0.5f).Within(Tolerance));
        for (int i = 1; i < row.Count; i++)
        {
            float previousRight = row[i - 1].localPosition.x + GetSize(row[i - 1]).x * 0.5f;
            float currentLeft = row[i].localPosition.x - GetSize(row[i]).x * 0.5f;
            Assert.That(currentLeft, Is.EqualTo(previousRight).Within(Tolerance), $"{row[i - 1].name} -> {row[i].name}");
        }

        Transform last = row[row.Count - 1];
        Assert.That(last.localPosition.x + GetSize(last).x * 0.5f, Is.EqualTo(width * 0.5f).Within(Tolerance));
    }

    // Shared corner vertices smooth the normals and make thin frame bars look rounded in the viewer.
    [Test]
    public void Prefab_BoxMeshesShadeFlatWithOutwardNormals()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Assert.That(prefab, Is.Not.Null, $"S004 prefab not found at {PrefabPath}.");

        foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh mesh = filter.sharedMesh;
            Assert.That(mesh, Is.Not.Null, filter.name);
            Assert.That(mesh.vertexCount, Is.EqualTo(24), filter.name);

            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            int[] triangles = mesh.triangles;
            for (int t = 0; t < triangles.Length; t += 3)
            {
                Vector3 a = vertices[triangles[t]];
                Vector3 normal = normals[triangles[t]];
                Vector3 faceNormal = Vector3.Cross(vertices[triangles[t + 1]] - a, vertices[triangles[t + 2]] - a).normalized;
                Assert.That(Vector3.Dot(faceNormal, normal), Is.EqualTo(1f).Within(Tolerance), $"{filter.name} triangle {t / 3} winding");
                Assert.That(Vector3.Dot(normal, a - mesh.bounds.center), Is.GreaterThan(0f), $"{filter.name} triangle {t / 3} faces inward");
                Assert.That(Mathf.Abs(normal.x) + Mathf.Abs(normal.y) + Mathf.Abs(normal.z), Is.EqualTo(1f).Within(Tolerance), $"{filter.name} normal is not axis-aligned");
            }
        }
    }

    private void Apply(Vector3 targetSize)
    {
        if (instance == null)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.That(prefab, Is.Not.Null, $"S004 prefab not found at {PrefabPath}. Run LH/Generate/S004 Elevation Split Window Prefab first.");
            instance = Object.Instantiate(prefab);
        }

        Type modelType = GetAssemblyType("ParametricOpeningModel");
        Component model = instance.GetComponent(modelType);
        Assert.That(model, Is.Not.Null);

        string profileKey = (string)modelType.GetField("ElevationSplitWindowProfile", BindingFlags.Public | BindingFlags.Static).GetValue(null);
        MethodInfo apply = modelType.GetMethod(
            "ApplyOpeningSize",
            new[] { typeof(Vector3), typeof(Vector3), typeof(bool), typeof(string) });
        Assert.That(apply, Is.Not.Null);
        apply.Invoke(model, new object[] { targetSize, AuthoredSize, false, profileKey });
    }

    private Transform FindChild(string name)
    {
        Transform child = instance.transform.Find(name);
        Assert.That(child, Is.Not.Null, $"Missing part {name}");
        return child;
    }

    private List<Transform> GetActive(string prefix)
    {
        List<Transform> parts = new List<Transform>();
        foreach (Transform child in instance.transform)
        {
            if (child.gameObject.activeSelf && child.name.StartsWith(prefix, StringComparison.Ordinal))
            {
                parts.Add(child);
            }
        }

        parts.Sort((left, right) => left.localPosition.x.CompareTo(right.localPosition.x));
        return parts;
    }

    private static Vector3 GetSize(Transform part)
    {
        return Vector3.Scale(part.GetComponent<MeshFilter>().sharedMesh.bounds.size, part.localScale);
    }
}
