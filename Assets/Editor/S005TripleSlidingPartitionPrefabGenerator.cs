using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class S005TripleSlidingPartitionPrefabGenerator
{
    private const string PrefabPath = "Assets/Prefabs/Furniture/Models/Prefabs/Door/TripleSliding/S005.prefab";
    private const string MeshAssetPath = "Assets/Prefabs/Furniture/Models/Prefabs/Door/TripleSliding/S005_Meshes.asset";
    private const string MaterialFolder = "Assets/Prefabs/Furniture/Models/Materials/Door/TripleSliding";
    private const string CatalogPath = "Assets/Resources/OpeningTypeCatalog.asset";
    private const string Code = "S005";
    private const float DefaultBottomOffset = 0f;

    // Pass-through doors are drawn see-through so users can tell the character can walk through (same as F003).
    private const float PassThroughAlpha = 0.35f;
    private const float GlassAlpha = 0.2f;

    private static readonly Vector3 AuthoredSize = new Vector3(18f, 21f, 1f);
    private static readonly Vector3 MinSize = new Vector3(12f, 18f, 0.5f);
    private static readonly Vector3 MaxSize = new Vector3(24f, 24f, 1.5f);

    [MenuItem("LH/Generate/S005 Triple Sliding Partition Prefab")]
    public static void Generate()
    {
        EnsureDirectory(Path.GetDirectoryName(PrefabPath));
        EnsureDirectory(Path.GetDirectoryName(MeshAssetPath));
        EnsureDirectory(MaterialFolder);

        AssetDatabase.DeleteAsset(MeshAssetPath);

        Material frameMaterial = EnsureMaterial("S005_WhiteAluminumFrame", new Color(0.93f, 0.93f, 0.92f, PassThroughAlpha), 0.1f, 0.45f);
        Material glassMaterial = EnsureMaterial("S005_FrostedGlass", new Color(0.86f, 0.88f, 0.88f, GlassAlpha), 0f, 0.75f);
        Material trackMaterial = EnsureMaterial("S005_GreyMetalTrack", new Color(0.62f, 0.63f, 0.62f, PassThroughAlpha), 0.6f, 0.5f);

        GameObject root = new GameObject(Code);
        root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        root.transform.localScale = Vector3.one;

        ParametricOpeningModel parametric = root.AddComponent<ParametricOpeningModel>();
        SerializedObject serialized = new SerializedObject(parametric);
        serialized.FindProperty("authoredSize").vector3Value = AuthoredSize;
        serialized.FindProperty("preferAuthoredSizeWhenCatalogReferenceIsDefault").boolValue = true;
        serialized.FindProperty("profileKey").stringValue = ParametricOpeningModel.TripleSlidingPartitionProfile;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        List<Mesh> meshes = new List<Mesh>();
        AddFrame(root.transform, frameMaterial, trackMaterial, meshes);
        int barCount = TripleSlidingPartitionGeometry.ResolveBarCount(AuthoredSize.y);
        for (int panel = 0; panel < TripleSlidingPartitionGeometry.PanelCount; panel++)
        {
            AddPanel(root.transform, panel, barCount, frameMaterial, glassMaterial, meshes);
        }

        SaveMeshes(meshes);
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);

        UpdateOpeningCatalog();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"Generated {Code} triple sliding partition prefab: {PrefabPath}");
    }

    private static void AddFrame(Transform root, Material frameMaterial, Material trackMaterial, List<Mesh> meshes)
    {
        const float frame = TripleSlidingPartitionGeometry.Frame;
        const float trackHeight = TripleSlidingPartitionGeometry.TrackHeight;

        float width = AuthoredSize.x;
        float height = AuthoredSize.y;
        float depth = AuthoredSize.z;
        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;

        AddCube(root, "Fixed_TripleFrame_Left", new Vector3(frame, height, depth), new Vector3(-halfWidth + frame * 0.5f, 0f, 0f), frameMaterial, meshes);
        AddCube(root, "Fixed_TripleFrame_Right", new Vector3(frame, height, depth), new Vector3(halfWidth - frame * 0.5f, 0f, 0f), frameMaterial, meshes);
        AddCube(root, "Stretch_TripleFrame_Top", new Vector3(width, frame, depth), new Vector3(0f, halfHeight - frame * 0.5f, 0f), frameMaterial, meshes);
        AddCube(
            root,
            "Stretch_TripleTrack_Bottom",
            new Vector3(TripleSlidingPartitionGeometry.InnerWidth(width), trackHeight, depth),
            new Vector3(0f, -halfHeight + trackHeight * 0.5f, 0f),
            trackMaterial,
            meshes);
    }

    private static void AddPanel(Transform root, int panel, int barCount, Material frameMaterial, Material glassMaterial, List<Mesh> meshes)
    {
        const float stile = TripleSlidingPartitionGeometry.Stile;
        const float railTop = TripleSlidingPartitionGeometry.RailTop;
        const float railBottom = TripleSlidingPartitionGeometry.RailBottom;

        float width = AuthoredSize.x;
        float height = AuthoredSize.y;
        float depth = AuthoredSize.z;
        float panelWidth = TripleSlidingPartitionGeometry.ResolvePanelWidth(width);
        float panelDepth = TripleSlidingPartitionGeometry.PanelDepth(depth);
        float panelX = TripleSlidingPartitionGeometry.PanelCenterX(width, panel);
        float panelZ = TripleSlidingPartitionGeometry.PanelCenterZ(depth, panel);
        float panelBottom = TripleSlidingPartitionGeometry.PanelBottomY(height);
        float panelTop = TripleSlidingPartitionGeometry.PanelTopY(height);
        float panelHeight = panelTop - panelBottom;
        float panelY = (panelTop + panelBottom) * 0.5f;
        float glassWidth = panelWidth - stile * 2f;
        float glassHeight = TripleSlidingPartitionGeometry.GlassHeight(height);
        float glassY = (TripleSlidingPartitionGeometry.GlassTopY(height) + TripleSlidingPartitionGeometry.GlassBottomY(height)) * 0.5f;
        float glassDepth = Mathf.Min(TripleSlidingPartitionGeometry.GlassDepth, panelDepth);
        Vector3 stileSize = new Vector3(stile, panelHeight, panelDepth);

        AddCube(root, TripleSlidingPartitionGeometry.PartName(false, panel, "StileLeft"), stileSize, new Vector3(panelX - panelWidth * 0.5f + stile * 0.5f, panelY, panelZ), frameMaterial, meshes);
        AddCube(root, TripleSlidingPartitionGeometry.PartName(false, panel, "StileRight"), stileSize, new Vector3(panelX + panelWidth * 0.5f - stile * 0.5f, panelY, panelZ), frameMaterial, meshes);
        AddCube(root, TripleSlidingPartitionGeometry.PartName(true, panel, "RailTop"), new Vector3(glassWidth, railTop, panelDepth), new Vector3(panelX, panelTop - railTop * 0.5f, panelZ), frameMaterial, meshes);
        AddCube(root, TripleSlidingPartitionGeometry.PartName(true, panel, "RailBottom"), new Vector3(glassWidth, railBottom, panelDepth), new Vector3(panelX, panelBottom + railBottom * 0.5f, panelZ), frameMaterial, meshes);
        AddCube(root, TripleSlidingPartitionGeometry.PartName(true, panel, "Glass"), new Vector3(glassWidth, glassHeight, glassDepth), new Vector3(panelX, glassY, panelZ), glassMaterial, meshes);

        // Bars for the tallest allowed door are authored up front; the runtime layout only toggles them.
        Vector3 barSize = new Vector3(glassWidth, TripleSlidingPartitionGeometry.BarHeight, panelDepth * TripleSlidingPartitionGeometry.BarDepthRatio);
        for (int i = 0; i < TripleSlidingPartitionGeometry.MaxBarCount; i++)
        {
            float barY = TripleSlidingPartitionGeometry.BarY(height, Mathf.Min(i, Mathf.Max(0, barCount - 1)), Mathf.Max(1, barCount));
            GameObject bar = AddCube(root, TripleSlidingPartitionGeometry.BarName(panel, i), barSize, new Vector3(panelX, barY, panelZ), frameMaterial, meshes);
            bar.SetActive(i < barCount);
        }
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
        // A solid shadow would make the see-through door read as a closed wall.
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = true;
        return gameObject;
    }

    private static Mesh CreateBoxMesh(string name, Vector3 size)
    {
        Vector3 half = size * 0.5f;
        Vector3[] vertices =
        {
            new Vector3(-half.x, -half.y, -half.z), new Vector3(half.x, -half.y, -half.z), new Vector3(half.x, half.y, -half.z), new Vector3(-half.x, half.y, -half.z),
            new Vector3(-half.x, -half.y, half.z), new Vector3(half.x, -half.y, half.z), new Vector3(half.x, half.y, half.z), new Vector3(-half.x, half.y, half.z),
        };

        int[] triangles =
        {
            0, 2, 1, 0, 3, 2,
            4, 5, 6, 4, 6, 7,
            0, 1, 5, 0, 5, 4,
            2, 3, 7, 2, 7, 6,
            1, 2, 6, 1, 6, 5,
            3, 0, 4, 3, 4, 7,
        };

        Mesh mesh = new Mesh { name = name };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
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
        // Plain alpha blending: premultiplied mode keeps specular opaque, which makes white panels read as solid.
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        material.SetOverrideTag("RenderType", "Transparent");
        SetFloat(material, "_Surface", 1f);
        SetFloat(material, "_Blend", 0f);
        SetFloat(material, "_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        SetFloat(material, "_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        SetFloat(material, "_ZWrite", 0f);
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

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

        item.FindPropertyRelative("openingType").enumValueIndex = (int)WallOpeningPlacementManager.OpeningPlacementType.Door;
        item.FindPropertyRelative("typeKey").stringValue = Code;
        item.FindPropertyRelative("displayName").stringValue = "3연동 슬라이딩 중문";
        item.FindPropertyRelative("modelPrefab").objectReferenceValue = prefab;
        item.FindPropertyRelative("modelLocalPosition").vector3Value = Vector3.zero;
        item.FindPropertyRelative("modelLocalEulerAngles").vector3Value = Vector3.zero;
        item.FindPropertyRelative("modelScaleMultiplier").vector3Value = Vector3.one;
        item.FindPropertyRelative("referenceSize").vector3Value = AuthoredSize;
        item.FindPropertyRelative("fitDepth").boolValue = false;
        item.FindPropertyRelative("fitHeight").boolValue = false;
        item.FindPropertyRelative("fitWidth").boolValue = false;
        item.FindPropertyRelative("useParametricModel").boolValue = true;
        item.FindPropertyRelative("parametricProfileKey").stringValue = ParametricOpeningModel.TripleSlidingPartitionProfile;
        item.FindPropertyRelative("authoredSize").vector3Value = AuthoredSize;
        item.FindPropertyRelative("usesBlenderLocalAxes").boolValue = false;
        item.FindPropertyRelative("minSize").vector3Value = MinSize;
        item.FindPropertyRelative("maxSize").vector3Value = MaxSize;
        item.FindPropertyRelative("modelLayoutKind").enumValueIndex = (int)OpeningModelLayoutKind.DoorLike;
        item.FindPropertyRelative("collisionPolicy").enumValueIndex = (int)OpeningCollisionPolicy.PassThrough;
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
