using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using static TestReflection;
using Object = UnityEngine.Object;

public class TripleSlidingPartitionLayoutTests
{
    private const string PrefabPath = "Assets/Prefabs/Furniture/Models/Prefabs/Door/TripleSliding/S005.prefab";
    private const int PanelCount = 3;
    private const int MaxBarCount = 8;
    private const float Frame = 0.4f;
    private const float Overlap = 0.5f;
    private const float Tolerance = 0.001f;

    private static readonly Vector3 AuthoredSize = new Vector3(18f, 21f, 1f);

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
    [TestCase(18f)]
    [TestCase(24f)]
    public void Resize_ThreeEqualPanelsCoverTheOpeningWithFixedOverlap(float width)
    {
        Apply(new Vector3(width, 21f, 1f));

        Bounds[] panels = new Bounds[PanelCount];
        for (int panel = 0; panel < PanelCount; panel++)
        {
            panels[panel] = GetPanelBounds(panel);
        }

        float innerHalf = width * 0.5f - Frame;
        Assert.That(panels[0].min.x, Is.EqualTo(-innerHalf).Within(Tolerance));
        Assert.That(panels[PanelCount - 1].max.x, Is.EqualTo(innerHalf).Within(Tolerance));
        for (int panel = 1; panel < PanelCount; panel++)
        {
            Assert.That(panels[panel].size.x, Is.EqualTo(panels[0].size.x).Within(Tolerance));
            Assert.That(panels[panel - 1].max.x - panels[panel].min.x, Is.EqualTo(Overlap).Within(Tolerance));
        }
    }

    [TestCase(0.5f)]
    [TestCase(1f)]
    [TestCase(1.5f)]
    public void Resize_EachPanelRunsOnItsOwnTrackInsideTheFrame(float depth)
    {
        Apply(new Vector3(18f, 21f, depth));

        Bounds previous = default;
        for (int panel = 0; panel < PanelCount; panel++)
        {
            Bounds stile = GetBounds(PartName(false, panel, "StileLeft"));
            Assert.That(stile.min.z, Is.GreaterThanOrEqualTo(-depth * 0.5f - Tolerance), $"panel {panel}");
            Assert.That(stile.max.z, Is.LessThanOrEqualTo(depth * 0.5f + Tolerance), $"panel {panel}");
            if (panel > 0)
            {
                Assert.That(stile.min.z, Is.GreaterThan(previous.max.z), $"panel {panel} overlaps panel {panel - 1} in depth");
            }

            previous = stile;
        }
    }

    [Test]
    public void Resize_TallerDoorGetsMoreBarsAtEvenSpacing()
    {
        int[] counts = new int[3];
        float[] heights = { 18f, 21f, 24f };
        for (int h = 0; h < heights.Length; h++)
        {
            Apply(new Vector3(18f, heights[h], 1f));
            for (int panel = 0; panel < PanelCount; panel++)
            {
                List<float> barYs = GetActiveBarYs(panel);
                Bounds glass = GetBounds(PartName(true, panel, "Glass"));
                if (panel == 0)
                {
                    counts[h] = barYs.Count;
                }

                Assert.That(barYs.Count, Is.EqualTo(counts[h]), $"panel {panel} at height {heights[h]}");
                Assert.That(barYs.Count, Is.GreaterThan(0));
                float pitch = glass.size.y / (barYs.Count + 1);
                for (int i = 0; i < barYs.Count; i++)
                {
                    Assert.That(barYs[i], Is.EqualTo(glass.min.y + pitch * (i + 1)).Within(Tolerance), $"bar {i} at height {heights[h]}");
                }
            }
        }

        Assert.That(counts[0], Is.LessThan(counts[2]));
        Assert.That(counts[0], Is.LessThanOrEqualTo(counts[1]));
        Assert.That(counts[1], Is.LessThanOrEqualTo(counts[2]));
    }

    [Test]
    public void Prefab_AllPartsAreSeeThroughLikeOtherPassThroughDoors()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Assert.That(prefab, Is.Not.Null, $"S005 prefab not found at {PrefabPath}.");

        MeshRenderer[] renderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
        Assert.That(renderers.Length, Is.GreaterThan(0));
        foreach (MeshRenderer renderer in renderers)
        {
            Material material = renderer.sharedMaterial;
            Assert.That(material, Is.Not.Null, renderer.name);
            Assert.That(material.renderQueue, Is.GreaterThanOrEqualTo((int)UnityEngine.Rendering.RenderQueue.Transparent), renderer.name);
            Assert.That(material.GetColor("_BaseColor").a, Is.LessThanOrEqualTo(0.5f), renderer.name);
            Assert.That(material.GetFloat("_Blend"), Is.EqualTo(0f), $"{renderer.name} should use plain alpha blending");
            Assert.That(renderer.shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.Off), renderer.name);
        }
    }

    private void Apply(Vector3 targetSize)
    {
        if (instance == null)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.That(prefab, Is.Not.Null, $"S005 prefab not found at {PrefabPath}. Run LH/Generate/S005 Triple Sliding Partition Prefab first.");
            instance = Object.Instantiate(prefab);
        }

        Type modelType = GetAssemblyType("ParametricOpeningModel");
        Component model = instance.GetComponent(modelType);
        Assert.That(model, Is.Not.Null);

        string profileKey = (string)modelType.GetField("TripleSlidingPartitionProfile", BindingFlags.Public | BindingFlags.Static).GetValue(null);
        MethodInfo apply = modelType.GetMethod(
            "ApplyOpeningSize",
            new[] { typeof(Vector3), typeof(Vector3), typeof(bool), typeof(string) });
        Assert.That(apply, Is.Not.Null);
        apply.Invoke(model, new object[] { targetSize, AuthoredSize, false, profileKey });
    }

    private static string PartName(bool stretch, int panel, string suffix)
    {
        return $"{(stretch ? "Stretch_" : "Fixed_")}TriplePanel{panel + 1}_{suffix}";
    }

    private Bounds GetPanelBounds(int panel)
    {
        Bounds bounds = GetBounds(PartName(false, panel, "StileLeft"));
        bounds.Encapsulate(GetBounds(PartName(false, panel, "StileRight")));
        return bounds;
    }

    private List<float> GetActiveBarYs(int panel)
    {
        List<float> ys = new List<float>();
        for (int i = 0; i < MaxBarCount; i++)
        {
            Transform bar = FindChild(PartName(true, panel, $"Bar_{i + 1:00}"));
            if (bar.gameObject.activeSelf)
            {
                ys.Add(bar.localPosition.y);
            }
        }

        return ys;
    }

    private Transform FindChild(string name)
    {
        Transform child = instance.transform.Find(name);
        Assert.That(child, Is.Not.Null, $"Missing part {name}");
        return child;
    }

    // Bounds in the door root space; parts are axis-aligned boxes.
    private Bounds GetBounds(string name)
    {
        Transform part = FindChild(name);
        Vector3 size = Vector3.Scale(part.GetComponent<MeshFilter>().sharedMesh.bounds.size, part.localScale);
        return new Bounds(part.localPosition, size);
    }
}
