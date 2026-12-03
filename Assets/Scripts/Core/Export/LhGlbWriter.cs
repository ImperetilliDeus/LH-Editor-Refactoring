using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

// A model to write as glTF binary (GLB), in Unity's left-handed space: one node per mesh, every mesh already placed
// in the model's own space (the prefab root's).
public sealed class LhGlbModel
{
    public readonly List<LhGlbMesh> Meshes = new List<LhGlbMesh>();
    public readonly List<LhGlbMaterial> Materials = new List<LhGlbMaterial>();
    // PNG bytes, referred to by LhGlbMaterial.Image.
    public readonly List<byte[]> Images = new List<byte[]>();
}

public sealed class LhGlbMesh
{
    public string Name = string.Empty;
    public readonly List<Vector3> Positions = new List<Vector3>();
    public readonly List<Vector3> Normals = new List<Vector3>();
    // Unity texture coordinates (origin bottom left); empty when the mesh has none.
    public readonly List<Vector2> Uvs = new List<Vector2>();
    public readonly List<LhGlbSubmesh> Submeshes = new List<LhGlbSubmesh>();
}

public sealed class LhGlbSubmesh
{
    // Unity triangles: three vertex indices each, clockwise seen from the front.
    public int[] Triangles = Array.Empty<int>();
    public int Material;
}

public sealed class LhGlbMaterial
{
    public string Name = string.Empty;
    // Linear RGBA.
    public float R = 1f;
    public float G = 1f;
    public float B = 1f;
    public float A = 1f;
    // Index into LhGlbModel.Images, or -1.
    public int Image = -1;
    // Unity's texture tiling and offset of the base map.
    public Vector2 TextureScale = new Vector2(1f, 1f);
    public Vector2 TextureOffset = Vector2.zero;
    public float Metallic;
    public float Smoothness = 0.5f;
    public bool Transparent;
    public bool DoubleSided;
}

// Writes LhGlbModel as GLB 2.0. Unity is left-handed with texture rows from the bottom, glTF right-handed with rows
// from the top, so Z is negated (positions and normals), triangles turn the other way round and the texture's V runs
// the other way (the tiling goes into KHR_texture_transform with the offset adjusted to match).
public static class LhGlbWriter
{
    private const uint Magic = 0x46546C67;
    private const uint JsonChunk = 0x4E4F534A;
    private const uint BinChunk = 0x004E4942;
    private const int ArrayBuffer = 34962;
    private const int ElementArrayBuffer = 34963;
    private const int FloatComponent = 5126;
    private const int UnsignedIntComponent = 5125;

    public static byte[] Write(LhGlbModel model)
    {
        var binary = new MemoryStream();
        var json = new StringBuilder();
        var views = new List<string>();
        var accessors = new List<string>();
        var meshes = new List<string>();
        var nodes = new List<string>();

        foreach (LhGlbMesh mesh in model.Meshes)
        {
            if (mesh == null || mesh.Positions.Count == 0 || mesh.Submeshes.Count == 0)
            {
                continue;
            }

            int count = mesh.Positions.Count;
            var positions = new float[count * 3];
            Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            for (int i = 0; i < count; i++)
            {
                Vector3 p = mesh.Positions[i];
                var flipped = new Vector3(p.x, p.y, -p.z);
                positions[i * 3] = flipped.x;
                positions[i * 3 + 1] = flipped.y;
                positions[i * 3 + 2] = flipped.z;
                min = Vector3.Min(min, flipped);
                max = Vector3.Max(max, flipped);
            }

            string attributes = $"\"POSITION\":{AddAccessor(binary, views, accessors, positions, count, "VEC3", min, max)}";
            if (mesh.Normals.Count == count)
            {
                var normals = new float[count * 3];
                for (int i = 0; i < count; i++)
                {
                    normals[i * 3] = mesh.Normals[i].x;
                    normals[i * 3 + 1] = mesh.Normals[i].y;
                    normals[i * 3 + 2] = -mesh.Normals[i].z;
                }

                attributes += $",\"NORMAL\":{AddAccessor(binary, views, accessors, normals, count, "VEC3", null, null)}";
            }

            if (mesh.Uvs.Count == count)
            {
                var uvs = new float[count * 2];
                for (int i = 0; i < count; i++)
                {
                    uvs[i * 2] = mesh.Uvs[i].x;
                    uvs[i * 2 + 1] = 1f - mesh.Uvs[i].y;
                }

                attributes += $",\"TEXCOORD_0\":{AddAccessor(binary, views, accessors, uvs, count, "VEC2", null, null)}";
            }

            var primitives = new List<string>();
            foreach (LhGlbSubmesh submesh in mesh.Submeshes)
            {
                if (submesh?.Triangles == null || submesh.Triangles.Length < 3)
                {
                    continue;
                }

                var indices = new uint[submesh.Triangles.Length / 3 * 3];
                for (int t = 0; t + 2 < submesh.Triangles.Length; t += 3)
                {
                    indices[t] = (uint)submesh.Triangles[t];
                    indices[t + 1] = (uint)submesh.Triangles[t + 2];
                    indices[t + 2] = (uint)submesh.Triangles[t + 1];
                }

                int indexAccessor = AddIndexAccessor(binary, views, accessors, indices);
                string material = submesh.Material >= 0 && submesh.Material < model.Materials.Count ? $",\"material\":{submesh.Material}" : string.Empty;
                primitives.Add($"{{\"attributes\":{{{attributes}}},\"indices\":{indexAccessor}{material}}}");
            }

            if (primitives.Count == 0)
            {
                continue;
            }

            nodes.Add($"{{\"name\":{Quote(mesh.Name)},\"mesh\":{meshes.Count}}}");
            meshes.Add($"{{\"name\":{Quote(mesh.Name)},\"primitives\":[{string.Join(",", primitives)}]}}");
        }

        var images = new List<string>();
        foreach (byte[] image in model.Images)
        {
            int view = AddView(binary, views, image ?? Array.Empty<byte>(), -1);
            images.Add($"{{\"bufferView\":{view},\"mimeType\":\"image/png\"}}");
        }

        var materials = new List<string>();
        var textures = new List<string>();
        bool usesTransform = false;
        foreach (LhGlbMaterial material in model.Materials)
        {
            var pbr = new StringBuilder();
            pbr.Append($"\"baseColorFactor\":[{F(material.R)},{F(material.G)},{F(material.B)},{F(material.A)}]");
            if (material.Image >= 0 && material.Image < images.Count)
            {
                string transform = string.Empty;
                if (material.TextureScale != new Vector2(1f, 1f) || material.TextureOffset != Vector2.zero)
                {
                    usesTransform = true;
                    float offsetV = 1f - material.TextureScale.y - material.TextureOffset.y;
                    transform = $",\"extensions\":{{\"KHR_texture_transform\":{{\"offset\":[{F(material.TextureOffset.x)},{F(offsetV)}],\"scale\":[{F(material.TextureScale.x)},{F(material.TextureScale.y)}]}}}}";
                }

                pbr.Append($",\"baseColorTexture\":{{\"index\":{textures.Count}{transform}}}");
                textures.Add($"{{\"sampler\":0,\"source\":{material.Image}}}");
            }

            pbr.Append($",\"metallicFactor\":{F(Mathf.Clamp01(material.Metallic))},\"roughnessFactor\":{F(Mathf.Clamp01(1f - material.Smoothness))}");
            string alpha = material.Transparent ? ",\"alphaMode\":\"BLEND\"" : string.Empty;
            string sided = material.DoubleSided ? ",\"doubleSided\":true" : string.Empty;
            materials.Add($"{{\"name\":{Quote(material.Name)},\"pbrMetallicRoughness\":{{{pbr}}}{alpha}{sided}}}");
        }

        var nodeIndices = new List<string>();
        for (int i = 0; i < nodes.Count; i++)
        {
            nodeIndices.Add(i.ToString(CultureInfo.InvariantCulture));
        }

        json.Append("{\"asset\":{\"version\":\"2.0\",\"generator\":\"LH Editor LhGlbWriter\"}");
        if (usesTransform)
        {
            json.Append(",\"extensionsUsed\":[\"KHR_texture_transform\"]");
        }

        json.Append($",\"scene\":0,\"scenes\":[{{\"nodes\":[{string.Join(",", nodeIndices)}]}}]");
        json.Append($",\"nodes\":[{string.Join(",", nodes)}]");
        json.Append($",\"meshes\":[{string.Join(",", meshes)}]");
        if (materials.Count > 0)
        {
            json.Append($",\"materials\":[{string.Join(",", materials)}]");
        }

        if (textures.Count > 0)
        {
            json.Append($",\"textures\":[{string.Join(",", textures)}],\"samplers\":[{{\"wrapS\":10497,\"wrapT\":10497}}]");
        }

        if (images.Count > 0)
        {
            json.Append($",\"images\":[{string.Join(",", images)}]");
        }

        json.Append($",\"accessors\":[{string.Join(",", accessors)}]");
        json.Append($",\"bufferViews\":[{string.Join(",", views)}]");
        json.Append($",\"buffers\":[{{\"byteLength\":{binary.Length}}}]}}");
        return Pack(Encoding.UTF8.GetBytes(json.ToString()), binary.ToArray());
    }

    private static byte[] Pack(byte[] json, byte[] binary)
    {
        int jsonLength = Align(json.Length);
        int binaryLength = Align(binary.Length);
        int total = 12 + 8 + jsonLength + 8 + binaryLength;
        var output = new MemoryStream(total);
        var writer = new BinaryWriter(output);
        writer.Write(Magic);
        writer.Write(2u);
        writer.Write((uint)total);
        writer.Write((uint)jsonLength);
        writer.Write(JsonChunk);
        writer.Write(json);
        for (int i = json.Length; i < jsonLength; i++)
        {
            writer.Write((byte)0x20);
        }

        writer.Write((uint)binaryLength);
        writer.Write(BinChunk);
        writer.Write(binary);
        for (int i = binary.Length; i < binaryLength; i++)
        {
            writer.Write((byte)0);
        }

        writer.Flush();
        return output.ToArray();
    }

    private static int AddAccessor(MemoryStream binary, List<string> views, List<string> accessors, float[] values, int count, string type, Vector3? min, Vector3? max)
    {
        var bytes = new byte[values.Length * 4];
        Buffer.BlockCopy(values, 0, bytes, 0, bytes.Length);
        int view = AddView(binary, views, bytes, ArrayBuffer);
        string bounds = min.HasValue && max.HasValue
            ? $",\"min\":[{F(min.Value.x)},{F(min.Value.y)},{F(min.Value.z)}],\"max\":[{F(max.Value.x)},{F(max.Value.y)},{F(max.Value.z)}]"
            : string.Empty;
        accessors.Add($"{{\"bufferView\":{view},\"componentType\":{FloatComponent},\"count\":{count},\"type\":\"{type}\"{bounds}}}");
        return accessors.Count - 1;
    }

    private static int AddIndexAccessor(MemoryStream binary, List<string> views, List<string> accessors, uint[] indices)
    {
        var bytes = new byte[indices.Length * 4];
        Buffer.BlockCopy(indices, 0, bytes, 0, bytes.Length);
        int view = AddView(binary, views, bytes, ElementArrayBuffer);
        accessors.Add($"{{\"bufferView\":{view},\"componentType\":{UnsignedIntComponent},\"count\":{indices.Length},\"type\":\"SCALAR\"}}");
        return accessors.Count - 1;
    }

    // Appends the bytes on a 4-byte boundary, as accessors need.
    private static int AddView(MemoryStream binary, List<string> views, byte[] bytes, int target)
    {
        while (binary.Length % 4 != 0)
        {
            binary.WriteByte(0);
        }

        long offset = binary.Length;
        binary.Write(bytes, 0, bytes.Length);
        string targetText = target > 0 ? $",\"target\":{target}" : string.Empty;
        views.Add($"{{\"buffer\":0,\"byteOffset\":{offset},\"byteLength\":{bytes.Length}{targetText}}}");
        return views.Count - 1;
    }

    private static int Align(int length)
    {
        return (length + 3) & ~3;
    }

    private static string F(float value)
    {
        // Negative zero (from negating Z) is written as 0.
        return float.IsNaN(value) || float.IsInfinity(value) || value == 0f ? "0" : value.ToString("R", CultureInfo.InvariantCulture);
    }

    private static string Quote(string text)
    {
        var builder = new StringBuilder("\"");
        foreach (char c in text ?? string.Empty)
        {
            if (c == '"' || c == '\\')
            {
                builder.Append('\\').Append(c);
            }
            else if (c < 0x20)
            {
                builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
            }
            else
            {
                builder.Append(c);
            }
        }

        return builder.Append('"').ToString();
    }
}
