using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using static TestReflection;
using Object = UnityEngine.Object;

public class PantryDoubleSwingLayoutTests
{
    private const string PrefabPath = "Assets/Prefabs/Furniture/Models/Prefabs/Door/Pantry/F003.prefab";
    private const float Frame = 0.35f;
    private const float EdgeGap = 0.03f;
    private const float CenterGap = 0.03f;
    private const float TopGap = 0.03f;
    private const float BottomGap = 0.1f;
    private const float LeafFrontInset = 0.05f;
    private const float HingeInset = 2f;
    private const float Tolerance = 0.001f;

    private static readonly Vector3 AuthoredSize = new Vector3(12f, 23f, 0.8f);

    private GameObject instance;

    [TearDown]
    public void TearDown()
    {
        if (instance != null)
        {
            Object.DestroyImmediate(instance);
        }
    }

    [TestCase(8f)]
    [TestCase(12f)]
    [TestCase(18f)]
    public void Resize_LeavesAreEqualAndFillTheOpeningWithFixedGaps(float width)
    {
        Apply(new Vector3(width, 23f, 0.8f));

        Bounds frameLeft = GetBounds("Fixed_PantryFrame_Left");
        Bounds leafLeft = GetBounds("Stretch_PantryLeaf_Left");
        Bounds leafRight = GetBounds("Stretch_PantryLeaf_Right");
        Bounds frameRight = GetBounds("Fixed_PantryFrame_Right");

        Assert.That(leafLeft.size.x, Is.EqualTo(leafRight.size.x).Within(Tolerance));
        Assert.That(frameLeft.min.x, Is.EqualTo(-width * 0.5f).Within(Tolerance));
        Assert.That(frameLeft.size.x, Is.EqualTo(Frame).Within(Tolerance));
        Assert.That(leafLeft.min.x - frameLeft.max.x, Is.EqualTo(EdgeGap).Within(Tolerance));
        Assert.That(leafRight.min.x - leafLeft.max.x, Is.EqualTo(CenterGap).Within(Tolerance));
        Assert.That(frameRight.min.x - leafRight.max.x, Is.EqualTo(EdgeGap).Within(Tolerance));
        Assert.That(frameRight.size.x, Is.EqualTo(Frame).Within(Tolerance));
        Assert.That(frameRight.max.x, Is.EqualTo(width * 0.5f).Within(Tolerance));
    }

    [Test]
    public void Resize_EachLeafTakesHalfOfTheAddedWidth()
    {
        Apply(new Vector3(8f, 23f, 0.8f));
        float narrow = GetBounds("Stretch_PantryLeaf_Left").size.x;

        Apply(new Vector3(18f, 23f, 0.8f));
        float wide = GetBounds("Stretch_PantryLeaf_Left").size.x;

        Assert.That(wide - narrow, Is.EqualTo(5f).Within(Tolerance));
        Assert.That(GetBounds("Fixed_PantryFrame_Left").size.x, Is.EqualTo(Frame).Within(Tolerance));
    }

    [TestCase(20f)]
    [TestCase(23f)]
    [TestCase(24f)]
    public void Resize_LeavesFollowHeightAndHingesStayNearLeafEnds(float height)
    {
        Apply(new Vector3(12f, height, 0.8f));

        float halfHeight = height * 0.5f;
        float leafBottom = -halfHeight + BottomGap;
        float leafTop = halfHeight - Frame - TopGap;
        foreach (string leaf in new[] { "Stretch_PantryLeaf_Left", "Stretch_PantryLeaf_Right", "Stretch_PantryAstragal" })
        {
            Bounds bounds = GetBounds(leaf);
            Assert.That(bounds.min.y, Is.EqualTo(leafBottom).Within(Tolerance), leaf);
            Assert.That(bounds.max.y, Is.EqualTo(leafTop).Within(Tolerance), leaf);
        }

        Assert.That(GetBounds("Stretch_PantryFrame_Top").max.y, Is.EqualTo(halfHeight).Within(Tolerance));
        Assert.That(FindChild("Fixed_PantryHinge_LeftUpper").localPosition.y, Is.EqualTo(leafTop - HingeInset).Within(Tolerance));
        Assert.That(FindChild("Fixed_PantryHinge_RightLower").localPosition.y, Is.EqualTo(leafBottom + HingeInset).Within(Tolerance));
    }

    [TestCase(0.5f)]
    [TestCase(0.8f)]
    [TestCase(1.2f)]
    public void Resize_LeafFrontSitsBehindFrameFrontAndAstragalStaysInside(float depth)
    {
        Apply(new Vector3(12f, 23f, depth));

        Bounds frame = GetBounds("Fixed_PantryFrame_Left");
        Bounds leaf = GetBounds("Stretch_PantryLeaf_Left");
        Bounds astragal = GetBounds("Stretch_PantryAstragal");

        Assert.That(frame.min.z, Is.EqualTo(-depth * 0.5f).Within(Tolerance));
        Assert.That(frame.max.z, Is.EqualTo(depth * 0.5f).Within(Tolerance));
        Assert.That(leaf.min.z - frame.min.z, Is.EqualTo(LeafFrontInset).Within(Tolerance));
        Assert.That(astragal.min.z, Is.EqualTo(leaf.max.z).Within(Tolerance));
        Assert.That(astragal.max.z, Is.LessThanOrEqualTo(depth * 0.5f + Tolerance));
    }

    [Test]
    public void Prefab_AllPartsAreSeeThroughLikeOtherPassThroughDoors()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Assert.That(prefab, Is.Not.Null, $"F003 prefab not found at {PrefabPath}.");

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
            Assert.That(prefab, Is.Not.Null, $"F003 prefab not found at {PrefabPath}. Run LH/Generate/F003 Pantry Double Swing Prefab first.");
            instance = Object.Instantiate(prefab);
        }

        Type modelType = GetAssemblyType("ParametricOpeningModel");
        Component model = instance.GetComponent(modelType);
        Assert.That(model, Is.Not.Null);

        string profileKey = (string)modelType.GetField("PantryDoubleSwingProfile", BindingFlags.Public | BindingFlags.Static).GetValue(null);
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

    // Bounds in the door root space; parts are axis-aligned boxes.
    private Bounds GetBounds(string name)
    {
        Transform part = FindChild(name);
        Vector3 size = Vector3.Scale(part.GetComponent<MeshFilter>().sharedMesh.bounds.size, part.localScale);
        return new Bounds(part.localPosition, size);
    }
}
