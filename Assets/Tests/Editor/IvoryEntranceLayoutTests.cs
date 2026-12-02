using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using static TestReflection;
using Object = UnityEngine.Object;

public class IvoryEntranceLayoutTests
{
    private const string PrefabPath = "Assets/Prefabs/Furniture/Models/Prefabs/Door/Entrance/E004.prefab";
    private const float Frame = 0.5f;
    private const float Gap = 0.03f;
    private const float LockHeightFromFloor = 11f;
    private const float Tolerance = 0.001f;

    private static readonly Vector3 AuthoredSize = new Vector3(9.5f, 21f, 1f);
    private static readonly string[] InteriorParts =
    {
        "Fixed_IvoryInnerLock_Body",
        "Fixed_IvoryInnerLock_Handle",
        "Fixed_IvoryHinge_01",
        "Fixed_IvoryHinge_02",
        "Fixed_IvoryHinge_03",
        "Fixed_IvoryCloser_Body",
    };

    private GameObject instance;

    [TearDown]
    public void TearDown()
    {
        if (instance != null)
        {
            Object.DestroyImmediate(instance);
        }
    }

    // -Z is the exterior face: auto facing turns it away from the room.
    [TestCase(0.5f)]
    [TestCase(1f)]
    [TestCase(1.5f)]
    public void Resize_KeypadIsOutsideAndHandleLockHingesCloserAreInside(float depth)
    {
        Apply(new Vector3(9.5f, 21f, depth));

        Bounds leaf = GetBounds("Stretch_IvoryLeaf");
        Assert.That(GetBounds("Fixed_IvoryKeypad_Body").max.z, Is.LessThanOrEqualTo(leaf.min.z + Tolerance));
        Assert.That(GetBounds("Fixed_IvoryKeypad_Screen").max.z, Is.LessThanOrEqualTo(GetBounds("Fixed_IvoryKeypad_Body").min.z + Tolerance));
        foreach (string part in InteriorParts)
        {
            Assert.That(GetBounds(part).min.z, Is.GreaterThanOrEqualTo(leaf.max.z - Tolerance), part);
        }
    }

    [TestCase(20f)]
    [TestCase(21f)]
    [TestCase(22f)]
    public void Resize_LocksStayAtHandHeightAboveTheFloor(float height)
    {
        Apply(new Vector3(9.5f, height, 1f));

        float floorY = -height * 0.5f;
        Assert.That(FindChild("Fixed_IvoryKeypad_Body").localPosition.y - floorY, Is.EqualTo(LockHeightFromFloor).Within(Tolerance));
        Assert.That(FindChild("Fixed_IvoryInnerLock_Body").localPosition.y - floorY, Is.EqualTo(LockHeightFromFloor).Within(Tolerance));
        Assert.That(GetBounds("Stretch_IvoryFrame_Top").max.y, Is.EqualTo(height * 0.5f).Within(Tolerance));
        Assert.That(GetBounds("Stretch_IvoryThreshold").min.y, Is.EqualTo(floorY).Within(Tolerance));
    }

    [TestCase(8f)]
    [TestCase(9.5f)]
    [TestCase(11f)]
    public void Resize_LeafFillsTheFrameWithFixedGapsAndLockFollowsTheLatchEdge(float width)
    {
        Apply(new Vector3(width, 21f, 1f));

        Bounds frameLeft = GetBounds("Fixed_IvoryFrame_Left");
        Bounds frameRight = GetBounds("Fixed_IvoryFrame_Right");
        Bounds leaf = GetBounds("Stretch_IvoryLeaf");
        Assert.That(frameLeft.min.x, Is.EqualTo(-width * 0.5f).Within(Tolerance));
        Assert.That(frameLeft.size.x, Is.EqualTo(Frame).Within(Tolerance));
        Assert.That(leaf.min.x - frameLeft.max.x, Is.EqualTo(Gap).Within(Tolerance));
        Assert.That(frameRight.min.x - leaf.max.x, Is.EqualTo(Gap).Within(Tolerance));
        Assert.That(frameRight.max.x, Is.EqualTo(width * 0.5f).Within(Tolerance));

        Assert.That(leaf.max.x - FindChild("Fixed_IvoryKeypad_Body").localPosition.x, Is.EqualTo(0.9f).Within(Tolerance));
        Assert.That(FindChild("Fixed_IvoryHinge_01").localPosition.x, Is.LessThan(0f));
    }

    // Shared corner vertices smooth the normals and make thin parts look rounded in the viewer.
    [Test]
    public void Prefab_BoxMeshesShadeFlatWithOutwardNormals()
    {
        GameObject prefab = LoadPrefab();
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
            }
        }
    }

    [Test]
    public void Prefab_LeafAndFrameAreOpaqueIvory()
    {
        GameObject prefab = LoadPrefab();
        foreach (string part in new[] { "Stretch_IvoryLeaf", "Fixed_IvoryFrame_Left" })
        {
            Material material = prefab.transform.Find(part).GetComponent<MeshRenderer>().sharedMaterial;
            Color color = material.GetColor("_BaseColor");
            Assert.That(material.renderQueue, Is.LessThan((int)UnityEngine.Rendering.RenderQueue.Transparent), part);
            Assert.That(color.a, Is.EqualTo(1f), part);
            Assert.That(color.r, Is.GreaterThan(color.b), $"{part} should be warm ivory, not neutral white");
        }
    }

    private static GameObject LoadPrefab()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Assert.That(prefab, Is.Not.Null, $"E004 prefab not found at {PrefabPath}. Run LH/Generate/E004 Ivory Entrance Door Prefab first.");
        return prefab;
    }

    private void Apply(Vector3 targetSize)
    {
        if (instance == null)
        {
            instance = Object.Instantiate(LoadPrefab());
        }

        Type modelType = GetAssemblyType("ParametricOpeningModel");
        Component model = instance.GetComponent(modelType);
        Assert.That(model, Is.Not.Null);

        string profileKey = (string)modelType.GetField("IvoryEntranceKeypadProfile", BindingFlags.Public | BindingFlags.Static).GetValue(null);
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
