using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class S004ElevationSplitWindowPrefabGenerator
{
    private const string PrefabPath = "Assets/Prefabs/Furniture/Models/Prefabs/Window/ElevationSplit/S004.prefab";
    private const string MeshAssetPath = "Assets/Prefabs/Furniture/Models/Prefabs/Window/ElevationSplit/S004_Meshes.asset";
    private const string MaterialFolder = "Assets/Prefabs/Furniture/Models/Materials/Window/ElevationSplit";
    private const string CatalogPath = "Assets/Resources/OpeningTypeCatalog.asset";
    private const string Code = "S004";

    // Authored three columns wide so every part exists; new openings start from ReferenceSize instead.
    private static readonly Vector3 AuthoredSize = new Vector3(30f, 23f, 1f);
    private static readonly Vector3 ReferenceSize = new Vector3(12f, 21f, 1f);
    private const float DefaultBottomOffset = 0.5f;
    private static readonly Vector3 MinSize = new Vector3(12f, 18f, 0.5f);
    private static readonly Vector3 MaxSize = new Vector3(40f, 24f, 1.5f);

    [MenuItem("LH/Generate/S004 Elevation Split Window Prefab")]
    public static void Generate()
    {
        EnsureDirectory(Path.GetDirectoryName(PrefabPath));
        EnsureDirectory(Path.GetDirectoryName(MeshAssetPath));
        EnsureDirectory(MaterialFolder);

        AssetDatabase.DeleteAsset(MeshAssetPath);

        // Same warm off-white and smoothness as the S003 frame (WhiteWindow_Frame): a neutral white frame
        // picks up the sky's blue ambient light in the viewer and reads as a tinted, glossy frame.
        Material frameMaterial = EnsureMaterial("S004_WhiteFrame", new Color(0.88f, 0.86f, 0.78f, 1f), false, 0f, 0.38f);
        Material glassMaterial = EnsureMaterial("S004_ClearGlass", new Color(0.72f, 0.86f, 0.95f, 0.28f), true, 0f, 0.85f);

        GameObject root = new GameObject(Code);
        root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        root.transform.localScale = Vector3.one;

        ParametricOpeningModel parametric = root.AddComponent<ParametricOpeningModel>();
        SerializedObject serialized = new SerializedObject(parametric);
        serialized.FindProperty("authoredSize").vector3Value = AuthoredSize;
        serialized.FindProperty("preferAuthoredSizeWhenCatalogReferenceIsDefault").boolValue = true;
        serialized.FindProperty("profileKey").stringValue = ParametricOpeningModel.ElevationSplitWindowProfile;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        List<Mesh> meshes = new List<Mesh>();
        AddWindow(root.transform, frameMaterial, glassMaterial, meshes);

        SaveMeshes(meshes);
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);

        UpdateOpeningCatalog();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"Generated {Code} elevation split window prefab: {PrefabPath}");
    }

    // The authored size is three columns wide, so every part the runtime layout may enable is authored here.
    private static void AddWindow(Transform root, Material frameMaterial, Material glassMaterial, List<Mesh> meshes)
    {
        const float frame = ElevationSplitWindowGeometry.Frame;
        const float transom = ElevationSplitWindowGeometry.Transom;
        const float glassDepth = ElevationSplitWindowGeometry.GlassDepth;

        float width = AuthoredSize.x;
        float height = AuthoredSize.y;
        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;
        float frameDepth = ElevationSplitWindowGeometry.ResolveFrameDepth(AuthoredSize.z);
        float innerWidth = width - frame * 2f;
        float innerHeight = height - frame * 2f;
        float transomY = ElevationSplitWindowGeometry.TransomCenterY(height);
        float lowerBottom = -halfHeight + frame;
        float lowerTop = transomY - transom * 0.5f;
        float upperBottom = transomY + transom * 0.5f;
        float upperTop = halfHeight - frame;
        int columnCount = ElevationSplitWindowGeometry.ResolveColumns(width, out float[] paneCenterX, out float[] paneWidth, out float[] mullionCenterX);

        AddCube(root, "Fixed_ElevFrame_Left", new Vector3(frame, height, frameDepth), new Vector3(-halfWidth + frame * 0.5f, 0f, 0f), frameMaterial, meshes, true);
        AddCube(root, "Fixed_ElevFrame_Right", new Vector3(frame, height, frameDepth), new Vector3(halfWidth - frame * 0.5f, 0f, 0f), frameMaterial, meshes, true);
        AddCube(root, "Stretch_ElevFrame_Top", new Vector3(width, frame, frameDepth), new Vector3(0f, halfHeight - frame * 0.5f, 0f), frameMaterial, meshes, true);
        AddCube(root, "Stretch_ElevFrame_Bottom", new Vector3(width, frame, frameDepth), new Vector3(0f, -halfHeight + frame * 0.5f, 0f), frameMaterial, meshes, true);
        AddCube(root, "Stretch_ElevTransom", new Vector3(innerWidth, transom, frameDepth), new Vector3(0f, transomY, 0f), frameMaterial, meshes, true);

        for (int i = 0; i < columnCount - 1; i++)
        {
            AddCube(
                root,
                ElevationSplitWindowGeometry.PartName(ElevationSplitWindowGeometry.MullionPrefix, i),
                new Vector3(ElevationSplitWindowGeometry.Mullion, innerHeight, frameDepth),
                new Vector3(mullionCenterX[i], 0f, 0f),
                frameMaterial,
                meshes,
                true);
        }

        for (int i = 0; i < columnCount; i++)
        {
            AddCube(
                root,
                ElevationSplitWindowGeometry.PartName(ElevationSplitWindowGeometry.UpperGlassPrefix, i),
                new Vector3(paneWidth[i], upperTop - upperBottom, glassDepth),
                new Vector3(paneCenterX[i], (upperBottom + upperTop) * 0.5f, 0f),
                glassMaterial,
                meshes,
                false);
            AddCube(
                root,
                ElevationSplitWindowGeometry.PartName(ElevationSplitWindowGeometry.LowerGlassPrefix, i),
                new Vector3(paneWidth[i], lowerTop - lowerBottom, glassDepth),
                new Vector3(paneCenterX[i], (lowerBottom + lowerTop) * 0.5f, 0f),
                glassMaterial,
                meshes,
                false);
        }
    }

    private static GameObject AddCube(Transform parent, string name, Vector3 size, Vector3 localPosition, Material material, List<Mesh> meshes, bool castShadows)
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
        renderer.shadowCastingMode = castShadows
            ? UnityEngine.Rendering.ShadowCastingMode.On
            : UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = castShadows;
        return gameObject;
    }

    // Each face gets its own four vertices so the box shades flat. Eight shared corners would average
    // the normals across faces and make thin frame bars look rounded under the viewer's lighting.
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

    private static Material EnsureMaterial(string name, Color color, bool transparent, float metallic, float smoothness)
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

        if (transparent)
        {
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            SetFloat(material, "_Surface", 1f);
            SetFloat(material, "_Blend", 0f);
            SetFloat(material, "_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            SetFloat(material, "_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            SetFloat(material, "_ZWrite", 0f);
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        else
        {
            material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Opaque");
            SetFloat(material, "_Surface", 0f);
            SetFloat(material, "_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            SetFloat(material, "_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
            SetFloat(material, "_ZWrite", 1f);
            material.renderQueue = -1;
        }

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

        item.FindPropertyRelative("openingType").enumValueIndex = (int)WallOpeningPlacementManager.OpeningPlacementType.Window;
        item.FindPropertyRelative("typeKey").stringValue = Code;
        item.FindPropertyRelative("displayName").stringValue = "입면분할창";
        item.FindPropertyRelative("modelPrefab").objectReferenceValue = prefab;
        item.FindPropertyRelative("modelLocalPosition").vector3Value = Vector3.zero;
        item.FindPropertyRelative("modelLocalEulerAngles").vector3Value = Vector3.zero;
        item.FindPropertyRelative("modelScaleMultiplier").vector3Value = Vector3.one;
        item.FindPropertyRelative("referenceSize").vector3Value = ReferenceSize;
        item.FindPropertyRelative("fitDepth").boolValue = false;
        item.FindPropertyRelative("fitHeight").boolValue = false;
        item.FindPropertyRelative("fitWidth").boolValue = false;
        item.FindPropertyRelative("useParametricModel").boolValue = true;
        item.FindPropertyRelative("parametricProfileKey").stringValue = ParametricOpeningModel.ElevationSplitWindowProfile;
        item.FindPropertyRelative("authoredSize").vector3Value = AuthoredSize;
        item.FindPropertyRelative("usesBlenderLocalAxes").boolValue = false;
        item.FindPropertyRelative("minSize").vector3Value = MinSize;
        item.FindPropertyRelative("maxSize").vector3Value = MaxSize;
        item.FindPropertyRelative("modelLayoutKind").enumValueIndex = (int)OpeningModelLayoutKind.WindowLike;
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
