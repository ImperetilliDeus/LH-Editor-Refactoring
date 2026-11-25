using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using static TestReflection;
using Object = UnityEngine.Object;

public class ApartmentVentWindowSplitLayoutTests
{
    private const string PrefabPath = "Assets/Prefabs/Furniture/Models/Prefabs/Window/Air/A004.prefab";
    private const string UpperBladePrefix = "Stretch_SplitUpperBlade_";
    private const string LowerBladePrefix = "Stretch_SplitLowerBlade_";
    private const float Pitch = 0.7f;
    private const float Frame = 0.45f;
    private const float MidRail = 0.45f;
    private const float Tolerance = 0.001f;

    private static readonly Vector3 AuthoredSize = new Vector3(9f, 16f, 0.35f);

    private GameObject instance;

    [TearDown]
    public void TearDown()
    {
        if (instance != null)
        {
            Object.DestroyImmediate(instance);
        }
    }

    [TestCase(12f, 7)]
    [TestCase(16f, 10)]
    [TestCase(24f, 16)]
    public void Resize_KeepsBladePitchAndAddsBladesWithHeight(float height, int expectedBladesPerSection)
    {
        Apply(new Vector3(9f, height, 0.35f));

        foreach (string prefix in new[] { UpperBladePrefix, LowerBladePrefix })
        {
            List<Transform> blades = GetActiveBlades(prefix);
            Assert.That(blades.Count, Is.EqualTo(expectedBladesPerSection), $"{prefix} count at height {height}");
            for (int i = 1; i < blades.Count; i++)
            {
                float gap = blades[i].localPosition.y - blades[i - 1].localPosition.y;
                Assert.That(gap, Is.EqualTo(Pitch).Within(Tolerance), $"{prefix} gap {i} at height {height}");
            }
        }
    }

    [Test]
    public void Resize_ShrinkingHeightDeactivatesExtraBlades()
    {
        Apply(new Vector3(9f, 24f, 0.35f));
        Apply(new Vector3(9f, 12f, 0.35f));

        Assert.That(GetActiveBlades(UpperBladePrefix).Count, Is.EqualTo(7));
        Assert.That(GetActiveBlades(LowerBladePrefix).Count, Is.EqualTo(7));
    }

    [TestCase(12f)]
    [TestCase(16f)]
    [TestCase(24f)]
    public void Resize_KeepsBladesInsideTheirSection(float height)
    {
        Apply(new Vector3(9f, height, 0.35f));

        float sectionOuter = height * 0.5f - Frame;
        float sectionInner = MidRail * 0.5f;
        foreach (Transform blade in GetActiveBlades(UpperBladePrefix))
        {
            Bounds bounds = GetLocalBounds(blade);
            Assert.That(bounds.min.y, Is.GreaterThanOrEqualTo(sectionInner - Tolerance), blade.name);
            Assert.That(bounds.max.y, Is.LessThanOrEqualTo(sectionOuter + Tolerance), blade.name);
        }

        foreach (Transform blade in GetActiveBlades(LowerBladePrefix))
        {
            Bounds bounds = GetLocalBounds(blade);
            Assert.That(bounds.max.y, Is.LessThanOrEqualTo(-sectionInner + Tolerance), blade.name);
            Assert.That(bounds.min.y, Is.GreaterThanOrEqualTo(-sectionOuter - Tolerance), blade.name);
        }
    }

    [Test]
    public void Resize_StretchesBladeLengthWithWidth()
    {
        Apply(new Vector3(8f, 16f, 0.35f));
        float narrow = GetBladeLength(GetActiveBlades(UpperBladePrefix)[0]);

        Apply(new Vector3(14f, 16f, 0.35f));
        float wide = GetBladeLength(GetActiveBlades(UpperBladePrefix)[0]);

        Assert.That(wide - narrow, Is.EqualTo(6f).Within(Tolerance));
        foreach (Transform blade in GetActiveBlades(LowerBladePrefix))
        {
            Assert.That(GetBladeLength(blade), Is.EqualTo(wide).Within(Tolerance), blade.name);
        }
    }

    private void Apply(Vector3 targetSize)
    {
        if (instance == null)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.That(prefab, Is.Not.Null, $"A004 prefab not found at {PrefabPath}. Run LH/Generate/A004 Apartment Vent Window Split Prefab first.");
            instance = Object.Instantiate(prefab);
        }

        Type modelType = GetAssemblyType("ParametricOpeningModel");
        Component model = instance.GetComponent(modelType);
        Assert.That(model, Is.Not.Null);

        string profileKey = (string)modelType.GetField("ApartmentVentWindowSplitProfile", BindingFlags.Public | BindingFlags.Static).GetValue(null);
        MethodInfo apply = modelType.GetMethod(
            "ApplyOpeningSize",
            new[] { typeof(Vector3), typeof(Vector3), typeof(bool), typeof(string) });
        Assert.That(apply, Is.Not.Null);
        apply.Invoke(model, new object[] { targetSize, AuthoredSize, false, profileKey });
    }

    private List<Transform> GetActiveBlades(string prefix)
    {
        List<Transform> blades = new List<Transform>();
        foreach (Transform child in instance.transform)
        {
            if (child.gameObject.activeSelf && child.name.StartsWith(prefix, StringComparison.Ordinal))
            {
                blades.Add(child);
            }
        }

        blades.Sort((left, right) => left.localPosition.y.CompareTo(right.localPosition.y));
        return blades;
    }

    private static float GetBladeLength(Transform blade)
    {
        Mesh mesh = blade.GetComponent<MeshFilter>().sharedMesh;
        return mesh.bounds.size.x * blade.localScale.x;
    }

    // Bounds in the window root space, including the blade tilt.
    private static Bounds GetLocalBounds(Transform blade)
    {
        Bounds meshBounds = blade.GetComponent<MeshFilter>().sharedMesh.bounds;
        Bounds result = new Bounds(blade.localPosition, Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = new Vector3(
                (i & 1) == 0 ? meshBounds.min.x : meshBounds.max.x,
                (i & 2) == 0 ? meshBounds.min.y : meshBounds.max.y,
                (i & 4) == 0 ? meshBounds.min.z : meshBounds.max.z);
            Vector3 scaled = Vector3.Scale(corner, blade.localScale);
            result.Encapsulate(blade.localPosition + blade.localRotation * scaled);
        }

        return result;
    }
}
