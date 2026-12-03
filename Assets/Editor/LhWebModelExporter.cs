using System;
using System.Collections.Generic;
using UnityEngine;

// Turns a furniture prefab into the GLB the web 3D view shows (LhGlbWriter): every enabled mesh renderer under an
// active object, placed in the prefab root's space, with its material's base colour and base map (URP Lit, or the
// legacy _Color and _MainTex). Skinned meshes, lights and the like are left out.
public static class LhWebModelExporter
{
    // Longest side of the textures packed into a model.
    public const int TextureSize = 512;

    private static readonly Color FallbackColor = new Color(0.8f, 0.8f, 0.8f, 1f);

    public static bool HasMeshes(GameObject prefab)
    {
        return prefab != null && Collect(prefab).Count > 0;
    }

    public static byte[] Export(GameObject prefab, Func<Texture2D, int, byte[]> encodeTexture)
    {
        var model = new LhGlbModel();
        var materials = new Dictionary<Material, int>();
        var images = new Dictionary<Texture2D, int>();
        int fallbackMaterial = -1;
        Matrix4x4 rootFromWorld = prefab.transform.worldToLocalMatrix;
        foreach ((MeshRenderer renderer, Mesh mesh) in Collect(prefab))
        {
            Matrix4x4 toRoot = rootFromWorld * renderer.transform.localToWorldMatrix;
            Matrix4x4 normalToRoot = toRoot.inverse.transpose;
            bool mirrored = toRoot.determinant < 0f;
            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            Vector2[] uvs = mesh.uv;
            var glbMesh = new LhGlbMesh { Name = renderer.name };
            foreach (Vector3 vertex in vertices)
            {
                glbMesh.Positions.Add(toRoot.MultiplyPoint3x4(vertex));
            }

            if (normals.Length == vertices.Length)
            {
                foreach (Vector3 normal in normals)
                {
                    glbMesh.Normals.Add(normalToRoot.MultiplyVector(normal).normalized);
                }
            }

            if (uvs.Length == vertices.Length)
            {
                glbMesh.Uvs.AddRange(uvs);
            }

            Material[] shared = renderer.sharedMaterials;
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                int[] triangles = mesh.GetTriangles(sub);
                if (mirrored)
                {
                    for (int t = 0; t + 2 < triangles.Length; t += 3)
                    {
                        (triangles[t + 1], triangles[t + 2]) = (triangles[t + 2], triangles[t + 1]);
                    }
                }

                Material material = shared.Length == 0 ? null : shared[Mathf.Min(sub, shared.Length - 1)];
                int index;
                if (material == null)
                {
                    if (fallbackMaterial < 0)
                    {
                        model.Materials.Add(new LhGlbMaterial { Name = "fallback", R = FallbackColor.r, G = FallbackColor.g, B = FallbackColor.b });
                        fallbackMaterial = model.Materials.Count - 1;
                    }

                    index = fallbackMaterial;
                }
                else if (!materials.TryGetValue(material, out index))
                {
                    model.Materials.Add(ToGlbMaterial(material, model, images, encodeTexture));
                    index = model.Materials.Count - 1;
                    materials[material] = index;
                }

                glbMesh.Submeshes.Add(new LhGlbSubmesh { Triangles = triangles, Material = index });
            }

            model.Meshes.Add(glbMesh);
        }

        return LhGlbWriter.Write(model);
    }

    // The base map of a material as the 3D view and models use it, with its property name; null without one.
    public static Texture2D BaseMap(Material material, out string property)
    {
        property = material == null ? null : material.HasProperty("_BaseMap") ? "_BaseMap" : material.HasProperty("_MainTex") ? "_MainTex" : null;
        return property != null ? material.GetTexture(property) as Texture2D : null;
    }

    private static LhGlbMaterial ToGlbMaterial(Material material, LhGlbModel model, Dictionary<Texture2D, int> images, Func<Texture2D, int, byte[]> encodeTexture)
    {
        Color color = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.HasProperty("_Color") ? material.color : Color.white;
        Color linear = color.linear;
        var result = new LhGlbMaterial
        {
            Name = material.name,
            R = linear.r,
            G = linear.g,
            B = linear.b,
            A = color.a,
            Metallic = material.HasProperty("_Metallic") ? material.GetFloat("_Metallic") : 0f,
            Smoothness = material.HasProperty("_Smoothness") ? material.GetFloat("_Smoothness") : material.HasProperty("_Glossiness") ? material.GetFloat("_Glossiness") : 0.5f,
            Transparent = (material.HasProperty("_Surface") && material.GetFloat("_Surface") > 0.5f) || material.renderQueue >= 3000,
            DoubleSided = material.HasProperty("_Cull") && material.GetFloat("_Cull") < 0.5f,
        };

        Texture2D texture = BaseMap(material, out string property);
        if (texture != null)
        {
            if (!images.TryGetValue(texture, out int image))
            {
                model.Images.Add(encodeTexture(texture, TextureSize));
                image = model.Images.Count - 1;
                images[texture] = image;
            }

            result.Image = image;
            result.TextureScale = material.GetTextureScale(property);
            result.TextureOffset = material.GetTextureOffset(property);
        }

        return result;
    }

    private static List<(MeshRenderer Renderer, Mesh Mesh)> Collect(GameObject prefab)
    {
        var found = new List<(MeshRenderer, Mesh)>();
        foreach (MeshRenderer renderer in prefab.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (renderer == null || !renderer.enabled || !IsActive(renderer.transform, prefab.transform))
            {
                continue;
            }

            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != null && filter.sharedMesh.vertexCount > 0)
            {
                found.Add((renderer, filter.sharedMesh));
            }
        }

        return found;
    }

    // Whether the object and every parent up to the root are switched on (a prefab asset is never active in a
    // scene, so activeInHierarchy cannot tell).
    private static bool IsActive(Transform transform, Transform root)
    {
        for (Transform current = transform; current != null; current = current.parent)
        {
            if (!current.gameObject.activeSelf)
            {
                return false;
            }

            if (current == root)
            {
                break;
            }
        }

        return true;
    }
}
