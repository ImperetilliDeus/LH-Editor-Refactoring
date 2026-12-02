using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using static TestReflection;

public class BaseboardGenerationTests
{
    private static readonly string[] DefaultKeywords = { "욕실", "UBR", "발코니", "실외기실", "보일러실", "현관" };

    [TestCase("거실", "Auto", true)]
    [TestCase("침실3", "Auto", true)]
    [TestCase("주방", "Auto", true)]
    [TestCase("욕실2", "Auto", false)]
    [TestCase("부부욕실", "Auto", false)]
    [TestCase("욕실(UBR)", "Auto", false)]
    [TestCase("발코니1", "Auto", false)]
    [TestCase("실외기실", "Auto", false)]
    [TestCase("현관", "Auto", false)]
    [TestCase("공용현관", "Auto", false)]
    [TestCase("", "Auto", false)]
    [TestCase("발코니1", "ForceOn", true)]
    [TestCase("거실", "ForceOff", false)]
    public void IsRoomEligible_FollowsRoomTypeUnlessForced(string roomType, string mode, bool expected)
    {
        Type modeType = GetAssemblyType("BaseboardMode");
        MethodInfo method = GetAssemblyType("BaseboardSettings").GetMethod(
            "IsRoomEligible",
            new[] { modeType, typeof(string), typeof(IReadOnlyList<string>) });

        object eligible = method.Invoke(null, new[] { Enum.Parse(modeType, mode), roomType, (object)DefaultKeywords });

        Assert.That(eligible, Is.EqualTo(expected));
    }

    [TestCase("부부욕실", "욕실")]
    [TestCase("욕실(UBR)", "욕실")]
    [TestCase("현관창고", "현관")]
    [TestCase("거실", null)]
    [TestCase("", null)]
    public void FindExcludingKeyword_ReportsTheFirstMatchingKeyword(string roomType, string expected)
    {
        object keyword = GetAssemblyType("BaseboardSettings")
            .GetMethod("FindExcludingKeyword")
            .Invoke(null, new object[] { roomType, DefaultKeywords });

        Assert.That(keyword, Is.EqualTo(expected));
    }

    [Test]
    public void SettingsAsset_LoadsFromResourcesWithDefaults()
    {
        Type settingsType = GetAssemblyType("BaseboardSettings");

        UnityEngine.Object settings = Resources.Load("BaseboardSettings", settingsType);

        Assert.That(settings, Is.Not.Null);
        Assert.That((float)settingsType.GetProperty("Height").GetValue(settings), Is.EqualTo(0.8f).Within(0.0001f));
        Assert.That((float)settingsType.GetProperty("Thickness").GetValue(settings), Is.EqualTo(0.12f).Within(0.0001f));
        IEnumerable keywords = (IEnumerable)settingsType.GetProperty("ExcludedRoomTypeKeywords").GetValue(settings);
        Assert.That(keywords, Has.Member("욕실").And.Member("발코니").And.Member("실외기실").And.Member("현관"));
    }

    [Test]
    public void MeshBuilder_EmitsFrontTopAndEndFacesFacingOutwardAndSitsOnTheFloor()
    {
        // A run along +X on a wall face at z = 0.1, facing +Z into the room, with the wall bottom below the floor.
        BaseboardRun run = new BaseboardRun(
            "wall",
            WallSide.Left,
            new Vector3(0f, 0f, 0.1f),
            new Vector3(4f, 0f, 0.1f),
            Vector3.forward,
            0f);
        Mesh mesh = new Mesh();
        try
        {
            object built = InvokeBuild(new List<BaseboardRun> { run }, 0.8f, 0.12f, 0.1f, mesh);

            Assert.That(built, Is.True);
            Assert.That(mesh.vertexCount, Is.EqualTo(16));
            Assert.That(mesh.triangles.Length, Is.EqualTo(24));
            Assert.That(mesh.bounds.min.y, Is.EqualTo(0.1f).Within(0.0001f));
            Assert.That(mesh.bounds.max.y, Is.EqualTo(0.9f).Within(0.0001f));
            Assert.That(mesh.bounds.min.z, Is.EqualTo(0.1f).Within(0.0001f));
            Assert.That(mesh.bounds.max.z, Is.EqualTo(0.22f).Within(0.0001f));
            AssertTrianglesFaceTheirNormals(mesh);
            Assert.That(HasNormal(mesh, Vector3.forward) && HasNormal(mesh, Vector3.up), Is.True);
            Assert.That(HasNormal(mesh, Vector3.left) && HasNormal(mesh, Vector3.right), Is.True);
            Assert.That(HasNormal(mesh, Vector3.back), Is.False, "The face against the wall should be skipped.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(mesh);
        }
    }

    [Test]
    public void MeshBuilder_ClearsTheMeshWhenThereAreNoRuns()
    {
        Mesh mesh = new Mesh();
        try
        {
            mesh.vertices = new[] { Vector3.zero, Vector3.one, Vector3.right };

            object built = InvokeBuild(new List<BaseboardRun>(), 0.8f, 0.12f, 0.1f, mesh);

            Assert.That(built, Is.False);
            Assert.That(mesh.vertexCount, Is.EqualTo(0));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(mesh);
        }
    }

    private static object InvokeBuild(List<BaseboardRun> runs, float height, float thickness, float floorY, Mesh mesh)
    {
        return GetAssemblyType("BaseboardMeshBuilder")
            .GetMethod("Build")
            .Invoke(null, new object[] { runs, height, thickness, floorY, Vector3.zero, mesh, false });
    }

    private static void AssertTrianglesFaceTheirNormals(Mesh mesh)
    {
        Vector3[] vertices = mesh.vertices;
        Vector3[] normals = mesh.normals;
        int[] triangles = mesh.triangles;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 a = vertices[triangles[i]];
            Vector3 b = vertices[triangles[i + 1]];
            Vector3 c = vertices[triangles[i + 2]];
            Vector3 faceNormal = Vector3.Cross(b - a, c - a).normalized;
            Assert.That(Vector3.Dot(faceNormal, normals[triangles[i]]), Is.GreaterThan(0.99f), $"Triangle {i / 3} faces the wrong way.");
        }
    }

    private static bool HasNormal(Mesh mesh, Vector3 expected)
    {
        Vector3[] normals = mesh.normals;
        for (int i = 0; i < normals.Length; i++)
        {
            if (Vector3.Dot(normals[i], expected) > 0.99f)
            {
                return true;
            }
        }

        return false;
    }
}
