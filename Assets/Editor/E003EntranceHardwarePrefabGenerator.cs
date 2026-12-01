using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Adds box hardware to the E003 entrance door prefab: an upright exterior handle under the keypad that replaces the
// FBX lever and hub (authored turned, so the layout hides them) and an inner lock body with an upright handle as on
// E004. The parts sit beside the FBX parts, in the Blender-axes frame (x width, y depth with +Y exterior, z height),
// at the places EntranceDoorOpeningLayout gives them for the authored size, and each mesh has the size
// EntranceDoorOpeningPartSizes reports for the part so resizing scales it correctly. Running it again replaces them.
public static class E003EntranceHardwarePrefabGenerator
{
    private const string PrefabPath = "Assets/Prefabs/Furniture/Models/Prefabs/Door/Entrance/E003.prefab";
    private const string MeshAssetPath = "Assets/Prefabs/Furniture/Models/Prefabs/Door/Entrance/E003_Meshes.asset";
    private const string MetalMaterialPath = "Assets/Prefabs/Furniture/Models/Materials/Door/Entrance/E004_SatinMetal.mat";
    private const string BlackMaterialPath = "Assets/Prefabs/Furniture/Models/Materials/Door/Entrance/E004_BlackLock.mat";
    private const string AnchorPartName = "Fixed_Lock_BackPlate";
    private const float MinimumPartSize = 0.0001f;

    // Catalog authored size (x width, y height, z depth) in the layout's Blender-axes order.
    private static readonly Vector3 AuthoredLayoutSize = new Vector3(9.5f, 1f, 21f);

    private static readonly string[] PartNames =
    {
        "Fixed_ExteriorHandle_Bar",
        "Fixed_InnerLock_Body",
        "Fixed_InnerLock_Handle",
    };

    // Added by an earlier version of this generator; removed when it runs again.
    private static readonly string[] RetiredPartNames =
    {
        "Fixed_ExteriorHandle_RoundHub",
        "Fixed_ExteriorHandle_Lever",
    };

    [MenuItem("LH/Generate/E003 Entrance Door Hardware")]
    public static void Generate()
    {
        Material metal = AssetDatabase.LoadAssetAtPath<Material>(MetalMaterialPath);
        Material black = AssetDatabase.LoadAssetAtPath<Material>(BlackMaterialPath);
        if (metal == null || black == null)
        {
            Debug.LogError($"E003 hardware skipped: run the E004 generator first so {MetalMaterialPath} and {BlackMaterialPath} exist.");
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            Transform anchor = FindDescendant(root.transform, AnchorPartName);
            if (anchor == null || anchor.parent == null)
            {
                Debug.LogError($"E003 hardware skipped: {AnchorPartName} was not found in {PrefabPath}.");
                return;
            }

            Transform parent = anchor.parent;
            RemoveExistingParts(parent);
            AssetDatabase.DeleteAsset(MeshAssetPath);

            var placements = new List<ParametricPartPlacement>();
            EntranceDoorOpeningLayout.BuildSingleEntranceDoor(AuthoredLayoutSize, MinimumPartSize, placements);

            var meshes = new List<Mesh>();
            for (int i = 0; i < PartNames.Length; i++)
            {
                if (!TryFindPlacement(placements, PartNames[i], out ParametricPartPlacement placement))
                {
                    Debug.LogError($"E003 hardware skipped: the layout has no placement for {PartNames[i]}.");
                    return;
                }

                Vector3 authoredSize = EntranceDoorOpeningPartSizes.ResolveSingleEntranceDoor(placement.name, AuthoredLayoutSize, MinimumPartSize);
                Mesh mesh = CreateBoxMesh(placement.name, authoredSize);
                meshes.Add(mesh);
                Material material = placement.name.Contains("InnerLock_Body") ? black : metal;
                AddPart(parent, placement, mesh, material);
            }

            AssetDatabase.CreateAsset(meshes[0], MeshAssetPath);
            for (int i = 1; i < meshes.Count; i++)
            {
                AssetDatabase.AddObjectToAsset(meshes[i], MeshAssetPath);
            }

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"Added E003 entrance door hardware to {PrefabPath}");
    }

    private static void RemoveExistingParts(Transform parent)
    {
        RemoveParts(parent, PartNames);
        RemoveParts(parent, RetiredPartNames);
    }

    private static void RemoveParts(Transform parent, string[] names)
    {
        for (int i = 0; i < names.Length; i++)
        {
            Transform existing = parent.Find(names[i]);
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }
        }
    }

    private static bool TryFindPlacement(List<ParametricPartPlacement> placements, string name, out ParametricPartPlacement found)
    {
        for (int i = 0; i < placements.Count; i++)
        {
            if (placements[i].name == name)
            {
                found = placements[i];
                return true;
            }
        }

        found = default;
        return false;
    }

    private static Transform FindDescendant(Transform root, string name)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == name)
            {
                return child;
            }
        }

        return null;
    }

    private static void AddPart(Transform parent, ParametricPartPlacement placement, Mesh mesh, Material material)
    {
        GameObject gameObject = new GameObject(placement.name);
        gameObject.layer = parent.gameObject.layer;
        gameObject.transform.SetParent(parent, false);
        gameObject.transform.localPosition = placement.position;
        gameObject.transform.localRotation = Quaternion.identity;
        gameObject.transform.localScale = Vector3.one;
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
    }

    // Each face gets its own four vertices so the box shades flat (as in E004IvoryEntrancePrefabGenerator).
    private static Mesh CreateBoxMesh(string name, Vector3 size)
    {
        Vector3 half = size * 0.5f;
        Vector3[,] faces =
        {
            { Vector3.right, Vector3.forward, Vector3.up },
            { Vector3.left, Vector3.up, Vector3.forward },
            { Vector3.up, Vector3.right, Vector3.forward },
            { Vector3.down, Vector3.forward, Vector3.right },
            { Vector3.forward, Vector3.up, Vector3.right },
            { Vector3.back, Vector3.right, Vector3.up },
        };

        var vertices = new Vector3[24];
        var normals = new Vector3[24];
        var triangles = new int[36];
        for (int face = 0; face < 6; face++)
        {
            Vector3 n = faces[face, 0];
            Vector3 u = faces[face, 1];
            Vector3 v = faces[face, 2];
            int first = face * 4;
            vertices[first] = Vector3.Scale(n - u - v, half);
            vertices[first + 1] = Vector3.Scale(n - u + v, half);
            vertices[first + 2] = Vector3.Scale(n + u + v, half);
            vertices[first + 3] = Vector3.Scale(n + u - v, half);
            for (int i = 0; i < 4; i++)
            {
                normals[first + i] = n;
            }

            int t = face * 6;
            triangles[t] = first;
            triangles[t + 1] = first + 1;
            triangles[t + 2] = first + 2;
            triangles[t + 3] = first;
            triangles[t + 4] = first + 2;
            triangles[t + 5] = first + 3;
        }

        return BuildMesh(name, vertices, normals, triangles);
    }

    private static Mesh BuildMesh(string name, Vector3[] vertices, Vector3[] normals, int[] triangles)
    {
        var mesh = new Mesh { name = name };
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }
}
