using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class F003PantryDoubleSwingPrefabGenerator
{
    private const string PrefabPath = "Assets/Prefabs/Furniture/Models/Prefabs/Door/Pantry/F003.prefab";
    private const string MeshAssetPath = "Assets/Prefabs/Furniture/Models/Prefabs/Door/Pantry/F003_Meshes.asset";
    private const string MaterialFolder = "Assets/Prefabs/Furniture/Models/Materials/Door/Pantry";
    private const string CatalogPath = "Assets/Resources/OpeningTypeCatalog.asset";
    private const string Code = "F003";
    private const float DefaultBottomOffset = 0f;

    // Pass-through doors are drawn see-through so users can tell the character can walk through.
    // F001 gets away with 0.6 because its wood tone contrasts with the floor; near-white panels need a lower alpha.
    private const float PassThroughAlpha = 0.35f;

    private static readonly Vector3 AuthoredSize = new Vector3(12f, 23f, 0.8f);
    private static readonly Vector3 MinSize = new Vector3(8f, 20f, 0.5f);
    private static readonly Vector3 MaxSize = new Vector3(18f, 24f, 1.2f);

    [MenuItem("LH/Generate/F003 Pantry Double Swing Prefab")]
    public static void Generate()
    {
        EnsureDirectory(Path.GetDirectoryName(PrefabPath));
        EnsureDirectory(Path.GetDirectoryName(MeshAssetPath));
        EnsureDirectory(MaterialFolder);

        AssetDatabase.DeleteAsset(MeshAssetPath);

        Material frameMaterial = EnsureMaterial("F003_WhiteFrame", new Color(0.93f, 0.93f, 0.91f, PassThroughAlpha), 0f, 0.40f);
        Material leafMaterial = EnsureMaterial("F003_MatteWhiteLeaf", new Color(0.95f, 0.95f, 0.94f, PassThroughAlpha), 0f, 0.25f);
        Material astragalMaterial = EnsureMaterial("F003_LightGreyAstragal", new Color(0.72f, 0.73f, 0.72f, PassThroughAlpha), 0f, 0.35f);
        Material hingeMaterial = EnsureMaterial("F003_SatinMetalHinge", new Color(0.68f, 0.69f, 0.66f, PassThroughAlpha), 0.6f, 0.50f);

        GameObject root = new GameObject(Code);
        root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        root.transform.localScale = Vector3.one;

        ParametricOpeningModel parametric = root.AddComponent<ParametricOpeningModel>();
        SerializedObject serialized = new SerializedObject(parametric);
        serialized.FindProperty("authoredSize").vector3Value = AuthoredSize;
        serialized.FindProperty("preferAuthoredSizeWhenCatalogReferenceIsDefault").boolValue = true;
        serialized.FindProperty("profileKey").stringValue = ParametricOpeningModel.PantryDoubleSwingProfile;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        List<Mesh> meshes = new List<Mesh>();
        AddDoor(root.transform, frameMaterial, leafMaterial, astragalMaterial, hingeMaterial, meshes);

        SaveMeshes(meshes);
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);

        UpdateOpeningCatalog();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"Generated {Code} pantry double swing door prefab: {PrefabPath}");
    }

    private static void AddDoor(
        Transform root,
        Material frameMaterial,
        Material leafMaterial,
        Material astragalMaterial,
        Material hingeMaterial,
        List<Mesh> meshes)
    {
        const float frame = PantryDoubleSwingGeometry.Frame;

        float width = AuthoredSize.x;
        float height = AuthoredSize.y;
        float depth = AuthoredSize.z;
        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;
        float innerWidth = PantryDoubleSwingGeometry.InnerWidth(width);
        float leafHeight = PantryDoubleSwingGeometry.ResolveLeafHeight(height);
        float leafY = PantryDoubleSwingGeometry.LeafCenterY(height);
        float leafZ = PantryDoubleSwingGeometry.LeafCenterZ(depth);
        float frontZ = -depth * 0.5f;
        float astragalZ = leafZ + PantryDoubleSwingGeometry.LeafDepth * 0.5f + PantryDoubleSwingGeometry.AstragalDepth * 0.5f;
        float hingeX = innerWidth * 0.5f - PantryDoubleSwingGeometry.EdgeGap * 0.5f;
        float hingeUpperY = PantryDoubleSwingGeometry.LeafTopY(height) - PantryDoubleSwingGeometry.HingeInset;
        float hingeLowerY = PantryDoubleSwingGeometry.LeafBottomY(height) + PantryDoubleSwingGeometry.HingeInset;
        float hingeZ = frontZ + PantryDoubleSwingGeometry.LeafFrontInset - PantryDoubleSwingGeometry.HingeSize.z * 0.5f + PantryDoubleSwingGeometry.HingeFrontOffset;
        Vector3 leafSize = new Vector3(PantryDoubleSwingGeometry.ResolveLeafWidth(width), leafHeight, PantryDoubleSwingGeometry.LeafDepth);

        AddCube(root, "Fixed_PantryFrame_Left", new Vector3(frame, height, depth), new Vector3(-halfWidth + frame * 0.5f, 0f, 0f), frameMaterial, meshes);
        AddCube(root, "Fixed_PantryFrame_Right", new Vector3(frame, height, depth), new Vector3(halfWidth - frame * 0.5f, 0f, 0f), frameMaterial, meshes);
        AddCube(root, "Stretch_PantryFrame_Top", new Vector3(width, frame, depth), new Vector3(0f, halfHeight - frame * 0.5f, 0f), frameMaterial, meshes);

        AddCube(root, "Stretch_PantryLeaf_Left", leafSize, new Vector3(PantryDoubleSwingGeometry.LeafCenterX(width, -1), leafY, leafZ), leafMaterial, meshes);
        AddCube(root, "Stretch_PantryLeaf_Right", leafSize, new Vector3(PantryDoubleSwingGeometry.LeafCenterX(width, 1), leafY, leafZ), leafMaterial, meshes);
        AddCube(
            root,
            "Stretch_PantryAstragal",
            new Vector3(PantryDoubleSwingGeometry.AstragalWidth, leafHeight, PantryDoubleSwingGeometry.AstragalDepth),
            new Vector3(0f, leafY, astragalZ),
            astragalMaterial,
            meshes);

        AddCube(root, "Fixed_PantryHinge_LeftUpper", PantryDoubleSwingGeometry.HingeSize, new Vector3(-hingeX, hingeUpperY, hingeZ), hingeMaterial, meshes);
        AddCube(root, "Fixed_PantryHinge_LeftLower", PantryDoubleSwingGeometry.HingeSize, new Vector3(-hingeX, hingeLowerY, hingeZ), hingeMaterial, meshes);
        AddCube(root, "Fixed_PantryHinge_RightUpper", PantryDoubleSwingGeometry.HingeSize, new Vector3(hingeX, hingeUpperY, hingeZ), hingeMaterial, meshes);
        AddCube(root, "Fixed_PantryHinge_RightLower", PantryDoubleSwingGeometry.HingeSize, new Vector3(hingeX, hingeLowerY, hingeZ), hingeMaterial, meshes);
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
        item.FindPropertyRelative("displayName").stringValue = "팬트리 양개문";
        item.FindPropertyRelative("modelPrefab").objectReferenceValue = prefab;
        item.FindPropertyRelative("modelLocalPosition").vector3Value = Vector3.zero;
        item.FindPropertyRelative("modelLocalEulerAngles").vector3Value = Vector3.zero;
        item.FindPropertyRelative("modelScaleMultiplier").vector3Value = Vector3.one;
        item.FindPropertyRelative("referenceSize").vector3Value = AuthoredSize;
        item.FindPropertyRelative("fitDepth").boolValue = false;
        item.FindPropertyRelative("fitHeight").boolValue = false;
        item.FindPropertyRelative("fitWidth").boolValue = false;
        item.FindPropertyRelative("useParametricModel").boolValue = true;
        item.FindPropertyRelative("parametricProfileKey").stringValue = ParametricOpeningModel.PantryDoubleSwingProfile;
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
