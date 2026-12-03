using System;
using System.Collections.Generic;
using UnityEngine;

// Turns a furniture, door or window prefab into the GLB the web 3D view shows (LhGlbWriter), with each mesh's
// material base colour and base map (URP Lit, or the legacy _Color and _MainTex). Skinned meshes, lights and the
// like are left out.
// - Plain models (Export): every enabled mesh renderer under an active object, placed in the prefab root's space.
//   For doors and windows, children named "Pivot" count as unturned, as WallOpening.NormalizePrefabPivotRotations
//   leaves them.
// - Parametric door and window models (ExportParts): one node per part (a root child named Fixed_* or Stretch_*)
//   holding the part's meshes and its children's in the part's own space, switched-off parts included, so the page
//   can pose each part as ParametricOpeningSolver says; meshes outside parts sit in the root's space.
public static class LhWebModelExporter
{
    // Longest side of the textures packed into a model.
    public const int TextureSize = 512;

    private static readonly Color FallbackColor = new Color(0.8f, 0.8f, 0.8f, 1f);

    private sealed class Node
    {
        public string Name;
        public Transform Space;
        public bool ResetPivots;
        public readonly List<(MeshRenderer Renderer, Mesh Mesh)> Renderers = new List<(MeshRenderer, Mesh)>();
    }

    public static bool HasMeshes(GameObject prefab)
    {
        return prefab != null && Collect(prefab.transform, prefab.transform, false).Count > 0;
    }

    public static bool IsPartName(string name)
    {
        return !string.IsNullOrEmpty(name) && (name.StartsWith("Fixed_", StringComparison.Ordinal) || name.StartsWith("Stretch_", StringComparison.Ordinal));
    }

    public static byte[] Export(GameObject prefab, Func<Texture2D, int, byte[]> encodeTexture, bool resetPivots = false)
    {
        var node = new Node { Name = prefab.name, Space = prefab.transform, ResetPivots = resetPivots };
        node.Renderers.AddRange(Collect(prefab.transform, prefab.transform, false));
        return Write(new List<Node> { node }, prefab.transform, encodeTexture);
    }

    public static byte[] ExportParts(GameObject prefab, Func<Texture2D, int, byte[]> encodeTexture)
    {
        Transform root = prefab.transform;
        var nodes = new List<Node>();
        var rest = new Node { Name = prefab.name, Space = root, ResetPivots = true };
        foreach (Transform child in root)
        {
            if (IsPartName(child.name))
            {
                var part = new Node { Name = child.name, Space = child, ResetPivots = true };
                part.Renderers.AddRange(Collect(child, child, true));
                nodes.Add(part);
            }
            else
            {
                rest.Renderers.AddRange(Collect(child, root, false));
            }
        }

        if (rest.Renderers.Count > 0)
        {
            nodes.Add(rest);
        }

        return Write(nodes, root, encodeTexture);
    }

    // The base map of a material as the 3D view and models use it, with its property name; null without one.
    public static Texture2D BaseMap(Material material, out string property)
    {
        property = material == null ? null : material.HasProperty("_BaseMap") ? "_BaseMap" : material.HasProperty("_MainTex") ? "_MainTex" : null;
        return property != null ? material.GetTexture(property) as Texture2D : null;
    }

    private static byte[] Write(List<Node> nodes, Transform root, Func<Texture2D, int, byte[]> encodeTexture)
    {
        var model = new LhGlbModel();
        var materials = new Dictionary<Material, int>();
        var images = new Dictionary<Texture2D, int>();
        int fallbackMaterial = -1;
        foreach (Node node in nodes)
        {
            var glbMesh = new LhGlbMesh { Name = node.Name };
            foreach ((MeshRenderer renderer, Mesh mesh) in node.Renderers)
            {
                Matrix4x4 toSpace = SpaceFrom(renderer.transform, node.Space, node.ResetPivots);
                Matrix4x4 normalToSpace = toSpace.inverse.transpose;
                bool mirrored = toSpace.determinant < 0f;
                int offset = glbMesh.Positions.Count;
                Vector3[] vertices = mesh.vertices;
                Vector3[] normals = mesh.normals;
                Vector2[] uvs = mesh.uv;
                for (int i = 0; i < vertices.Length; i++)
                {
                    glbMesh.Positions.Add(toSpace.MultiplyPoint3x4(vertices[i]));
                    glbMesh.Normals.Add(normals.Length == vertices.Length ? normalToSpace.MultiplyVector(normals[i]).normalized : Vector3.up);
                    glbMesh.Uvs.Add(uvs.Length == vertices.Length ? uvs[i] : Vector2.zero);
                }

                Material[] shared = renderer.sharedMaterials;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    int[] triangles = mesh.GetTriangles(sub);
                    for (int t = 0; t + 2 < triangles.Length; t += 3)
                    {
                        if (mirrored)
                        {
                            (triangles[t + 1], triangles[t + 2]) = (triangles[t + 2], triangles[t + 1]);
                        }

                        triangles[t] += offset;
                        triangles[t + 1] += offset;
                        triangles[t + 2] += offset;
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
            }

            if (glbMesh.Submeshes.Count > 0)
            {
                model.Meshes.Add(glbMesh);
            }
        }

        return LhGlbWriter.Write(model);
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

    // Mesh renderers under start (itself included). With includeInactive (inside a part) every renderer counts,
    // as the part's visibility is posed by the page; otherwise only enabled ones under switched-on objects.
    private static List<(MeshRenderer Renderer, Mesh Mesh)> Collect(Transform start, Transform root, bool includeInactive)
    {
        var found = new List<(MeshRenderer, Mesh)>();
        foreach (MeshRenderer renderer in start.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (renderer == null || (!includeInactive && (!renderer.enabled || !IsActive(renderer.transform, root))))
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

    // The renderer's space in the given ancestor's, from the local transforms in between, with "Pivot" objects
    // unturned when resetPivots.
    private static Matrix4x4 SpaceFrom(Transform transform, Transform space, bool resetPivots)
    {
        Matrix4x4 matrix = Matrix4x4.identity;
        for (Transform current = transform; current != null && current != space; current = current.parent)
        {
            Quaternion rotation = resetPivots && current.name == "Pivot" ? Quaternion.identity : current.localRotation;
            matrix = Matrix4x4.TRS(current.localPosition, rotation, current.localScale) * matrix;
        }

        return matrix;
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
