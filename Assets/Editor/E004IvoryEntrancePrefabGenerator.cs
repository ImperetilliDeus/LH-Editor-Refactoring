using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class E004IvoryEntrancePrefabGenerator
{
    private const string PrefabPath = "Assets/Prefabs/Furniture/Models/Prefabs/Door/Entrance/E004.prefab";
    private const string MeshAssetPath = "Assets/Prefabs/Furniture/Models/Prefabs/Door/Entrance/E004_Meshes.asset";
    private const string MaterialFolder = "Assets/Prefabs/Furniture/Models/Materials/Door/Entrance";
    private const string CatalogPath = "Assets/Resources/OpeningTypeCatalog.asset";
    private const string Code = "E004";
    private const float DefaultBottomOffset = 0f;
    private const float MinimumPartSize = 0.0001f;

    private static readonly Vector3 AuthoredSize = new Vector3(9.5f, 21f, 1f);
    private static readonly Vector3 MinSize = new Vector3(8f, 20f, 0.5f);
    private static readonly Vector3 MaxSize = new Vector3(11f, 22f, 1.5f);

    [MenuItem("LH/Generate/E004 Ivory Entrance Door Prefab")]
    public static void Generate()
    {
        EnsureDirectory(Path.GetDirectoryName(PrefabPath));
        EnsureDirectory(Path.GetDirectoryName(MeshAssetPath));
        EnsureDirectory(MaterialFolder);

        AssetDatabase.DeleteAsset(MeshAssetPath);

        Material leafMaterial = EnsureMaterial("E004_IvoryLeaf", new Color(0.93f, 0.91f, 0.85f, 1f), 0f, 0.25f);
        Material frameMaterial = EnsureMaterial("E004_IvoryFrame", new Color(0.90f, 0.88f, 0.82f, 1f), 0f, 0.3f);
        Material lockMaterial = EnsureMaterial("E004_BlackLock", new Color(0.06f, 0.06f, 0.07f, 1f), 0f, 0.5f);
        Material screenMaterial = EnsureMaterial("E004_KeypadScreen", new Color(0.15f, 0.16f, 0.18f, 1f), 0f, 0.7f);
        Material metalMaterial = EnsureMaterial("E004_SatinMetal", new Color(0.70f, 0.71f, 0.70f, 1f), 0.5f, 0.45f);
        Material thresholdMaterial = EnsureMaterial("E004_StainlessThreshold", new Color(0.75f, 0.76f, 0.76f, 1f), 0.6f, 0.5f);

        GameObject root = new GameObject(Code);
        root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        root.transform.localScale = Vector3.one;

        ParametricOpeningModel parametric = root.AddComponent<ParametricOpeningModel>();
        SerializedObject serialized = new SerializedObject(parametric);
        serialized.FindProperty("authoredSize").vector3Value = AuthoredSize;
        serialized.FindProperty("preferAuthoredSizeWhenCatalogReferenceIsDefault").boolValue = true;
        serialized.FindProperty("profileKey").stringValue = ParametricOpeningModel.IvoryEntranceKeypadProfile;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        // The authored parts come straight from the runtime layout, so a resize back to the authored size is a no-op.
        List<ParametricPartPlacement> placements = new List<ParametricPartPlacement>();
        IvoryEntranceOpeningLayout.Build(AuthoredSize, MinimumPartSize, placements);

        List<Mesh> meshes = new List<Mesh>();
        foreach (ParametricPartPlacement placement in placements)
        {
            Material material = ResolveMaterial(placement.name, leafMaterial, frameMaterial, lockMaterial, screenMaterial, metalMaterial, thresholdMaterial);
            AddCube(root.transform, placement.name, placement.size, placement.position, material, meshes);
        }

        SaveMeshes(meshes);
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);

        UpdateOpeningCatalog();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"Generated {Code} ivory entrance door prefab: {PrefabPath}");
    }

    private static Material ResolveMaterial(
        string partName,
        Material leafMaterial,
        Material frameMaterial,
        Material lockMaterial,
        Material screenMaterial,
        Material metalMaterial,
        Material thresholdMaterial)
    {
        if (partName.Contains("Keypad_Screen"))
        {
            return screenMaterial;
        }

        if (partName.Contains("Keypad_Body") || partName.Contains("InnerLock_Body"))
        {
            return lockMaterial;
        }

        if (partName.Contains("Handle") || partName.Contains("Hinge") || partName.Contains("Closer_Arm"))
        {
            return metalMaterial;
        }

        if (partName.Contains("Threshold"))
        {
            return thresholdMaterial;
        }

        if (partName.Contains("Leaf"))
        {
            return leafMaterial;
        }

        // Frame and closer body share the slightly deeper ivory.
        return frameMaterial;
    }

    private static GameObject AddCube(Transform parent, string name, Vector3 size, Vector3 localPosition, Material material, List<Mesh> meshes)
    {
        GameObject gameObject = new GameObject(name);
        gameObject.transform.SetParent(parent, false);
        gameObject.transform.localPosition = localPosition;
        gameObject.transform.localRotation = Quaternion.identity;
        gameObject.transform.localScale = Vector3.one;

        Mesh mesh = CreateBoxMesh(name, size);
        meshes.Add(mesh);

        MeshFilter meshFilter = gameObject.AddComponent<MeshFilter>();
        meshFilter.sharedMesh = mesh;

        MeshRenderer renderer = gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        return gameObject;
    }

    // Each face gets its own four vertices so the box shades flat. Eight shared corners would average
    // the normals across faces and make thin parts look rounded under the viewer's lighting.
    private static Mesh CreateBoxMesh(string name, Vector3 size)
    {
        Vector3 half = size * 0.5f;

        // Per face: outward normal n and in-plane axes u, v with u x v = -n, so (0, 1, 2) / (0, 2, 3) wind clockwise from outside.
        Vector3[,] faces =
        {
            { Vector3.right, Vector3.forward, Vector3.up },
            { Vector3.left, Vector3.up, Vector3.forward },
            { Vector3.up, Vector3.right, Vector3.forward },
            { Vector3.down, Vector3.forward, Vector3.right },
            { Vector3.forward, Vector3.up, Vector3.right },
            { Vector3.back, Vector3.right, Vector3.up },
        };

        Vector3[] vertices = new Vector3[24];
        Vector3[] normals = new Vector3[24];
        int[] triangles = new int[36];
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

        Mesh mesh = new Mesh { name = name };
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void SaveMeshes(List<Mesh> meshes)
    {
        if (meshes.Count == 0)
        {
            return;
        }

        AssetDatabase.CreateAsset(meshes[0], MeshAssetPath);
        for (int i = 1; i < meshes.Count; i++)
        {
            AssetDatabase.AddObjectToAsset(meshes[i], MeshAssetPath);
        }
    }

    private static Material EnsureMaterial(string name, Color color, float metallic, float smoothness)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        if (material == null)
        {
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }

        material.shader = shader;
        SetColor(material, color);
        SetFloat(material, "_Metallic", metallic);
        SetFloat(material, "_Smoothness", smoothness);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void UpdateOpeningCatalog()
    {
        OpeningTypeCatalog catalog = AssetDatabase.LoadAssetAtPath<OpeningTypeCatalog>(CatalogPath);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (catalog == null || prefab == null)
        {
            Debug.LogWarning($"Skipped {Code} catalog update. Catalog or prefab is missing.");
            return;
        }

        SerializedObject serializedCatalog = new SerializedObject(catalog);
        SerializedProperty items = serializedCatalog.FindProperty("items");
        SerializedProperty item = FindCatalogItem(items, Code);
        if (item == null)
        {
            int index = items.arraySize;
            items.InsertArrayElementAtIndex(index);
            item = items.GetArrayElementAtIndex(index);
        }

        item.FindPropertyRelative("openingType").enumValueIndex = (int)OpeningPlacementType.Door;
        item.FindPropertyRelative("typeKey").stringValue = Code;
        item.FindPropertyRelative("displayName").stringValue = "현관문(아이보리)";
        item.FindPropertyRelative("modelPrefab").objectReferenceValue = prefab;
        item.FindPropertyRelative("modelLocalPosition").vector3Value = Vector3.zero;
        item.FindPropertyRelative("modelLocalEulerAngles").vector3Value = Vector3.zero;
        item.FindPropertyRelative("modelScaleMultiplier").vector3Value = Vector3.one;
        item.FindPropertyRelative("referenceSize").vector3Value = AuthoredSize;
        item.FindPropertyRelative("fitDepth").boolValue = false;
        item.FindPropertyRelative("fitHeight").boolValue = false;
        item.FindPropertyRelative("fitWidth").boolValue = false;
        item.FindPropertyRelative("useParametricModel").boolValue = true;
        item.FindPropertyRelative("parametricProfileKey").stringValue = ParametricOpeningModel.IvoryEntranceKeypadProfile;
        item.FindPropertyRelative("authoredSize").vector3Value = AuthoredSize;
        item.FindPropertyRelative("usesBlenderLocalAxes").boolValue = false;
        item.FindPropertyRelative("minSize").vector3Value = MinSize;
        item.FindPropertyRelative("maxSize").vector3Value = MaxSize;
        item.FindPropertyRelative("modelLayoutKind").enumValueIndex = (int)OpeningModelLayoutKind.DoorLike;
        item.FindPropertyRelative("collisionPolicy").enumValueIndex = (int)OpeningCollisionPolicy.BlockCharacter;
        item.FindPropertyRelative("selectable").boolValue = true;
        item.FindPropertyRelative("useDefaultBottomOffset").boolValue = true;
        item.FindPropertyRelative("defaultBottomOffset").floatValue = DefaultBottomOffset;

        serializedCatalog.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(catalog);
    }

    private static SerializedProperty FindCatalogItem(SerializedProperty items, string typeKey)
    {
        for (int i = 0; i < items.arraySize; i++)
        {
            SerializedProperty item = items.GetArrayElementAtIndex(i);
            if (item.FindPropertyRelative("typeKey").stringValue == typeKey)
            {
                return item;
            }
        }

        return null;
    }

    private static void SetColor(Material material, Color color)
    {
        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", color);
        }

        if (material.HasProperty("_Color"))
        {
            material.SetColor("_Color", color);
        }
    }

    private static void SetFloat(Material material, string propertyName, float value)
    {
        if (material.HasProperty(propertyName))
        {
            material.SetFloat(propertyName, value);
        }
    }

    private static void EnsureDirectory(string path)
    {
        if (string.IsNullOrEmpty(path) || Directory.Exists(path))
        {
            return;
        }

        Directory.CreateDirectory(path);
    }
}
