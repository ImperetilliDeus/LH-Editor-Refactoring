using System;
using System.Text;
using NUnit.Framework;
using UnityEngine;

// The GLB the web catalog's furniture models are written as: a valid binary container, Unity's left-handed space
// turned right-handed (Z negated, triangles reversed, texture rows flipped) and the base map tiling kept. The same
// file also runs in core/LH.Core.Tests.
public class LhGlbWriterTests
{
    private const float Tolerance = 1e-6f;

    [Test]
    public void Write_GivesAGlbContainerWithAlignedJsonAndBinaryChunks()
    {
        byte[] glb = LhGlbWriter.Write(Triangle());

        Assert.That(BitConverter.ToUInt32(glb, 0), Is.EqualTo(0x46546C67u), "glTF magic");
        Assert.That(BitConverter.ToUInt32(glb, 4), Is.EqualTo(2u));
        Assert.That(BitConverter.ToUInt32(glb, 8), Is.EqualTo((uint)glb.Length));
        int jsonLength = (int)BitConverter.ToUInt32(glb, 12);
        Assert.That(jsonLength % 4, Is.EqualTo(0));
        Assert.That(BitConverter.ToUInt32(glb, 16), Is.EqualTo(0x4E4F534Au), "JSON chunk");
        Assert.That(BitConverter.ToUInt32(glb, 20 + jsonLength + 4), Is.EqualTo(0x004E4942u), "BIN chunk");
        Assert.That(Json(glb), Does.StartWith("{\"asset\":{\"version\":\"2.0\""));
    }

    [Test]
    public void Write_TurnsUnitySpaceRightHanded()
    {
        byte[] glb = LhGlbWriter.Write(Triangle());
        string json = Json(glb);
        byte[] binary = Binary(glb);

        // Positions come first: the third, (0, 1, 1), becomes (0, 1, -1).
        Assert.That(BitConverter.ToSingle(binary, 2 * 12 + 8), Is.EqualTo(-1f).Within(Tolerance));
        Assert.That(json, Does.Contain("\"min\":[0,0,-1],\"max\":[1,1,0]"));
        // Normals follow: (0, 0, -1) becomes (0, 0, 1).
        Assert.That(BitConverter.ToSingle(binary, 36 + 8), Is.EqualTo(1f).Within(Tolerance));
        // Texture coordinates: v 0.25 becomes 0.75.
        Assert.That(BitConverter.ToSingle(binary, 72 + 4), Is.EqualTo(0.75f).Within(Tolerance));
        // Indices: 0 1 2 becomes 0 2 1.
        Assert.That(BitConverter.ToUInt32(binary, 96 + 4), Is.EqualTo(2u));
        Assert.That(BitConverter.ToUInt32(binary, 96 + 8), Is.EqualTo(1u));
    }

    [Test]
    public void Write_KeepsTheBaseMapTilingAndEmbedsTheImage()
    {
        LhGlbModel model = Triangle();
        model.Images.Add(new byte[] { 0x89, 0x50, 0x4E, 0x47, 1 });
        model.Materials[0].Image = 0;
        model.Materials[0].TextureScale = new Vector2(2f, 4f);
        model.Materials[0].TextureOffset = new Vector2(0.5f, 0.25f);
        model.Materials[0].Transparent = true;

        string json = Json(LhGlbWriter.Write(model));

        Assert.That(json, Does.Contain("\"extensionsUsed\":[\"KHR_texture_transform\"]"));
        Assert.That(json, Does.Contain("\"KHR_texture_transform\":{\"offset\":[0.5,-3.25],\"scale\":[2,4]}"), "V offset 1 - 4 - 0.25");
        Assert.That(json, Does.Contain("\"images\":[{\"bufferView\":"));
        Assert.That(json, Does.Contain("\"mimeType\":\"image/png\""));
        Assert.That(json, Does.Contain("\"alphaMode\":\"BLEND\""));
    }

    [Test]
    public void Write_LeavesOutMeshesWithoutTriangles()
    {
        LhGlbModel model = Triangle();
        model.Meshes.Add(new LhGlbMesh { Name = "empty" });

        string json = Json(LhGlbWriter.Write(model));

        Assert.That(json, Does.Contain("\"nodes\":[{\"name\":\"tri\",\"mesh\":0}]"));
    }

    private static LhGlbModel Triangle()
    {
        var model = new LhGlbModel();
        var mesh = new LhGlbMesh { Name = "tri" };
        mesh.Positions.Add(new Vector3(0f, 0f, 0f));
        mesh.Positions.Add(new Vector3(1f, 0f, 0f));
        mesh.Positions.Add(new Vector3(0f, 1f, 1f));
        for (int i = 0; i < 3; i++)
        {
            mesh.Normals.Add(new Vector3(0f, 0f, -1f));
        }

        mesh.Uvs.Add(new Vector2(0f, 0.25f));
        mesh.Uvs.Add(new Vector2(1f, 0f));
        mesh.Uvs.Add(new Vector2(0f, 1f));
        mesh.Submeshes.Add(new LhGlbSubmesh { Triangles = new[] { 0, 1, 2 }, Material = 0 });
        model.Meshes.Add(mesh);
        model.Materials.Add(new LhGlbMaterial { Name = "white" });
        return model;
    }

    private static string Json(byte[] glb)
    {
        int length = (int)BitConverter.ToUInt32(glb, 12);
        return Encoding.UTF8.GetString(glb, 20, length).TrimEnd(' ');
    }

    private static byte[] Binary(byte[] glb)
    {
        int jsonLength = (int)BitConverter.ToUInt32(glb, 12);
        int start = 20 + jsonLength;
        int length = (int)BitConverter.ToUInt32(glb, start);
        var binary = new byte[length];
        Array.Copy(glb, start + 8, binary, 0, length);
        return binary;
    }
}
