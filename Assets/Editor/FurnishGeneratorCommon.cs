#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Shared building blocks for the Editor-only furnish prefab generators.
// Units follow the furnish convention: 1 Unity unit = 100 mm.
public static class FurnishGeneratorCommon
{
    public const string CatalogPath = "Assets/Prefabs/Furniture/FurnitureCatalog.asset";
    public static readonly Color ThumbnailBackground = new Color(0.82f, 0.80f, 0.74f, 1f);

    private const int ThumbnailSize = 256;

    public static void EnsureAssetFolder(string folder)
    {
        folder = folder?.Replace('\\', '/');
        if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder))
        {
            return;
        }

        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureAssetFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }

    public static Material EnsureLitMaterial(string folder, string name, Color color, float metallic, float smoothness)
    {
        string path = $"{folder}/{name}.mat";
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
        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", color);
        }

        if (material.HasProperty("_Color"))
        {
            material.SetColor("_Color", color);
        }

        SetFloat(material, "_Metallic", metallic);
        SetFloat(material, "_Smoothness", smoothness);
        SetFloat(material, "_Glossiness", smoothness);
        SetFloat(material, "_Surface", 0f);
        material.SetOverrideTag("RenderType", "Opaque");
        material.renderQueue = -1;
        EditorUtility.SetDirty(material);
        return material;
    }

    public static Transform CreateGroup(Transform parent, string name)
    {
        GameObject group = new GameObject(name);
        group.transform.SetParent(parent, false);
        return group.transform;
    }

    public static void AddBoxCollider(GameObject root, Vector3 min, Vector3 max)
    {
        BoxCollider collider = root.AddComponent<BoxCollider>();
        collider.isTrigger = false;
        collider.center = (min + max) * 0.5f;
        collider.size = max - min;
    }

    public static Bounds MeasureLocalBounds(GameObject root)
    {
        bool hasBounds = false;
        Bounds bounds = new Bounds(Vector3.zero, Vector3.zero);
        foreach (MeshFilter meshFilter in root.GetComponentsInChildren<MeshFilter>())
        {
            Mesh mesh = meshFilter.sharedMesh;
            if (mesh == null)
            {
                continue;
            }

            Bounds meshBounds = mesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3(
                    (i & 1) == 0 ? meshBounds.min.x : meshBounds.max.x,
                    (i & 2) == 0 ? meshBounds.min.y : meshBounds.max.y,
                    (i & 4) == 0 ? meshBounds.min.z : meshBounds.max.z);
                Vector3 point = root.transform.InverseTransformPoint(meshFilter.transform.TransformPoint(corner));
                if (!hasBounds)
                {
                    bounds = new Bounds(point, Vector3.zero);
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(point);
                }
            }
        }

        return bounds;
    }

    // expectedMinY is non-zero only for wall-mounted models whose geometry starts above the floor.
    public static void WarnIfBoundsDiffer(string code, Bounds measured, Vector3 expectedSize, float expectedMinY = 0f)
    {
        if ((measured.size - expectedSize).sqrMagnitude > 0.0001f
            || Mathf.Abs(measured.min.y - expectedMinY) > 0.001f
            || new Vector2(measured.center.x, measured.center.z).sqrMagnitude > 0.0001f)
        {
            Debug.LogWarning($"{code} renderer bounds {measured} differ from the authored footprint {expectedSize}.");
        }
    }

    // viewDirection points from the model toward the camera.
    public static Texture2D CreateThumbnail(GameObject prefab, string code, string thumbnailPath, Vector3 viewDirection, System.Func<byte[]> createFallbackPng)
    {
        byte[] png = RenderPreviewPng(prefab, code, viewDirection);
        if (png == null)
        {
            Debug.LogWarning($"{code} preview render failed; writing a flat fallback thumbnail.");
            png = createFallbackPng();
        }

        File.WriteAllBytes(thumbnailPath, png);
        AssetDatabase.ImportAsset(thumbnailPath, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = AssetImporter.GetAtPath(thumbnailPath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.sRGBTexture = true;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(thumbnailPath);
    }

    public static void FillRect(Texture2D texture, int x, int y, int width, int height, Color color)
    {
        for (int yy = y; yy < y + height; yy++)
        {
            for (int xx = x; xx < x + width; xx++)
            {
                if (xx >= 0 && xx < texture.width && yy >= 0 && yy < texture.height)
                {
                    texture.SetPixel(xx, yy, color);
                }
            }
        }
    }

    // placementOffset is written only when given, so offsets tuned in the catalog survive regeneration otherwise.
    public static void UpsertCatalogItem(string code, GameObject prefab, Texture2D thumbnail, Vector3 boundsSize, Vector3? placementOffset = null)
    {
        FurnitureCatalog catalog = AssetDatabase.LoadAssetAtPath<FurnitureCatalog>(CatalogPath);
        if (catalog == null)
        {
            Debug.LogWarning($"Furniture catalog not found: {CatalogPath}");
            return;
        }

        SerializedObject serializedCatalog = new SerializedObject(catalog);
        SerializedProperty itemsProperty = serializedCatalog.FindProperty("items");
        int index = FindCatalogItemIndex(itemsProperty, code);
        bool isNew = index < 0;
        if (isNew)
        {
            index = FindSortedInsertIndex(itemsProperty, code);
            itemsProperty.InsertArrayElementAtIndex(index);
        }

        SerializedProperty itemProperty = itemsProperty.GetArrayElementAtIndex(index);
        if (isNew)
        {
            // InsertArrayElementAtIndex copies a neighbour, so every field is set explicitly.
            itemProperty.FindPropertyRelative("code").stringValue = code;
            itemProperty.FindPropertyRelative("exportCode").stringValue = code;
            itemProperty.FindPropertyRelative("nativeCode").stringValue = string.Empty;
            itemProperty.FindPropertyRelative("displayName").stringValue = code;
            itemProperty.FindPropertyRelative("placementOffset").vector3Value = Vector3.zero;
            itemProperty.FindPropertyRelative("defaultEulerAngles").vector3Value = Vector3.zero;
            itemProperty.FindPropertyRelative("defects").arraySize = 0;
        }

        itemProperty.FindPropertyRelative("prefab").objectReferenceValue = prefab;
        itemProperty.FindPropertyRelative("thumbnail").objectReferenceValue = thumbnail;
        itemProperty.FindPropertyRelative("boundsSize").vector3Value = boundsSize;
        if (placementOffset.HasValue)
        {
            itemProperty.FindPropertyRelative("placementOffset").vector3Value = placementOffset.Value;
        }

        itemProperty.FindPropertyRelative("scaleMultiplier").floatValue = 1f;

        serializedCatalog.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(catalog);
    }

    private static byte[] RenderPreviewPng(GameObject prefab, string code, Vector3 viewDirection)
    {
        PreviewRenderUtility preview = new PreviewRenderUtility();
        try
        {
            GameObject instance = preview.InstantiatePrefabInScene(prefab);
            Bounds bounds = MeasureLocalBounds(instance);
            bounds.center = instance.transform.TransformPoint(bounds.center);

            Vector3 direction = viewDirection.normalized;
            float fieldOfView = 30f;
            float radius = bounds.extents.magnitude;
            float distance = radius / Mathf.Sin(fieldOfView * 0.5f * Mathf.Deg2Rad);

            preview.cameraFieldOfView = fieldOfView;
            Camera camera = preview.camera;
            camera.fieldOfView = fieldOfView;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = ThumbnailBackground;
            camera.transform.position = bounds.center + direction * distance;
            camera.transform.rotation = Quaternion.LookRotation(-direction, Vector3.up);
            camera.nearClipPlane = Mathf.Max(0.1f, distance - radius * 2f);
            camera.farClipPlane = distance + radius * 2f;

            preview.ambientColor = new Color(0.5f, 0.5f, 0.5f, 1f);
            preview.lights[0].intensity = 1.1f;
            preview.lights[0].transform.rotation = Quaternion.Euler(50f, -40f, 0f);
            preview.lights[1].intensity = 0.5f;
            preview.lights[1].transform.rotation = Quaternion.Euler(20f, 140f, 0f);

            preview.BeginStaticPreview(new Rect(0f, 0f, ThumbnailSize, ThumbnailSize));
            preview.Render(true, false);
            Texture2D texture = preview.EndStaticPreview();
            if (texture == null)
            {
                return null;
            }

            byte[] png = texture.EncodeToPNG();
            Object.DestroyImmediate(texture);
            return png;
        }
        catch (System.Exception exception)
        {
            Debug.LogWarning($"{code} preview render threw: {exception.Message}");
            return null;
        }
        finally
        {
            preview.Cleanup();
        }
    }

    private static int FindCatalogItemIndex(SerializedProperty itemsProperty, string code)
    {
        for (int i = 0; i < itemsProperty.arraySize; i++)
        {
            if (code == itemsProperty.GetArrayElementAtIndex(i).FindPropertyRelative("code").stringValue)
            {
                return i;
            }
        }

        return -1;
    }

    private static int FindSortedInsertIndex(SerializedProperty itemsProperty, string code)
    {
        for (int i = 0; i < itemsProperty.arraySize; i++)
        {
            string itemCode = itemsProperty.GetArrayElementAtIndex(i).FindPropertyRelative("code").stringValue;
            if (string.CompareOrdinal(itemCode, code) > 0)
            {
                return i;
            }
        }

        return itemsProperty.arraySize;
    }

    private static void SetFloat(Material material, string propertyName, float value)
    {
        if (material.HasProperty(propertyName))
        {
            material.SetFloat(propertyName, value);
        }
    }
}

// Maps run-relative coordinates to prefab-local space. "along" runs parallel to the wall,
// "outward" is measured from the door face plane toward the room (positive = into the room).
public readonly struct FurnishRunFrame
{
    private readonly bool alongX;
    private readonly float facePlane;
    private readonly float outwardSign;

    public FurnishRunFrame(bool alongX, float facePlane, float outwardSign)
    {
        this.alongX = alongX;
        this.facePlane = facePlane;
        this.outwardSign = outwardSign;
    }

    public Vector3 Point(float along, float y, float outward)
    {
        float depth = facePlane + outward * outwardSign;
        return alongX ? new Vector3(along, y, depth) : new Vector3(depth, y, along);
    }
}

public sealed class FurnishCabinetStyle
{
    public FurnishCabinetStyle(Material door, Material handle)
    {
        Door = door;
        Handle = handle;
    }

    public Material Door { get; }
    public Material Handle { get; }
    public float PanelThickness { get; set; } = 0.18f;
    public float DoorGap { get; set; } = 0.03f;
    public float HandleLength { get; set; } = 1.4f;
    public float HandleHeight { get; set; } = 0.1f;
    public float HandleProjection { get; set; } = 0.12f;
}

public static class FurnishCabinetParts
{
    public static void AddDoors(
        FurnishPartBuilder builder,
        Transform parent,
        string namePrefix,
        FurnishRunFrame frame,
        FurnishCabinetStyle style,
        float alongStart,
        float alongEnd,
        int count,
        float bottom,
        float top,
        float? handleY)
    {
        float halfGap = style.DoorGap * 0.5f;
        float width = (alongEnd - alongStart) / count;
        for (int i = 0; i < count; i++)
        {
            float start = alongStart + width * i;
            float end = start + width;
            string suffix = (i + 1).ToString("00");
            builder.AddSpan(parent, $"{namePrefix}_{suffix}", frame.Point(start + halfGap, bottom + halfGap, -style.PanelThickness), frame.Point(end - halfGap, top - halfGap, 0f), style.Door, true);
            if (handleY.HasValue)
            {
                AddHandle(builder, parent, $"{namePrefix}_Handle_{suffix}", frame, style, (start + end) * 0.5f, handleY.Value);
            }
        }
    }

    public static void AddDrawers(
        FurnishPartBuilder builder,
        Transform parent,
        string namePrefix,
        FurnishRunFrame frame,
        FurnishCabinetStyle style,
        float alongStart,
        float alongEnd,
        int count,
        float bottom,
        float top)
    {
        float halfGap = style.DoorGap * 0.5f;
        float height = (top - bottom) / count;
        float center = (alongStart + alongEnd) * 0.5f;
        for (int i = 0; i < count; i++)
        {
            float drawerBottom = bottom + height * i;
            float drawerTop = drawerBottom + height;
            string suffix = (i + 1).ToString("00");
            builder.AddSpan(parent, $"{namePrefix}_{suffix}", frame.Point(alongStart + halfGap, drawerBottom + halfGap, -style.PanelThickness), frame.Point(alongEnd - halfGap, drawerTop - halfGap, 0f), style.Door, true);
            AddHandle(builder, parent, $"{namePrefix}_Handle_{suffix}", frame, style, center, drawerTop - 0.45f);
        }
    }

    private static void AddHandle(FurnishPartBuilder builder, Transform parent, string name, FurnishRunFrame frame, FurnishCabinetStyle style, float alongCenter, float y)
    {
        float halfLength = style.HandleLength * 0.5f;
        float halfHeight = style.HandleHeight * 0.5f;
        builder.AddSpan(parent, name, frame.Point(alongCenter - halfLength, y - halfHeight, 0f), frame.Point(alongCenter + halfLength, y + halfHeight, style.HandleProjection), style.Handle, true);
    }
}

public sealed class FurnishPartBuilder
{
    private readonly string code;
    private readonly FurnishMeshStore meshStore;

    public FurnishPartBuilder(string code, FurnishMeshStore meshStore)
    {
        this.code = code;
        this.meshStore = meshStore;
    }

    public void AddSpan(Transform parent, string name, Vector3 cornerA, Vector3 cornerB, Material material, bool castShadows)
    {
        Vector3 min = Vector3.Min(cornerA, cornerB);
        Vector3 max = Vector3.Max(cornerA, cornerB);
        Vector3 size = max - min;
        if (size.x <= 0.0001f || size.y <= 0.0001f || size.z <= 0.0001f)
        {
            Debug.LogWarning($"{code} part '{name}' has a degenerate size {size}; skipped.");
            return;
        }

        AddRenderer(parent, name, (min + max) * 0.5f, meshStore.GetBox(size), material, castShadows);
    }

    public void AddCylinder(Transform parent, string name, float radius, float height, Vector3 center, Material material, bool castShadows)
    {
        AddRenderer(parent, name, center, meshStore.GetCylinder(radius, height, 32), material, castShadows);
    }

    private static void AddRenderer(Transform parent, string name, Vector3 localPosition, Mesh mesh, Material material, bool castShadows)
    {
        GameObject part = new GameObject(name);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localRotation = Quaternion.identity;
        part.transform.localScale = Vector3.one;

        MeshFilter meshFilter = part.AddComponent<MeshFilter>();
        meshFilter.sharedMesh = mesh;

        MeshRenderer renderer = part.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = castShadows
            ? UnityEngine.Rendering.ShadowCastingMode.On
            : UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = true;
    }
}

// Reuses mesh sub-assets by name so regeneration keeps the asset GUID and local fileIDs stable.
public sealed class FurnishMeshStore
{
    private readonly string code;
    private readonly Dictionary<string, Mesh> existing = new Dictionary<string, Mesh>();
    private readonly Dictionary<string, Mesh> used = new Dictionary<string, Mesh>();

    public FurnishMeshStore(string code, string assetPath)
    {
        this.code = code;
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(assetPath))
        {
            if (asset is Mesh mesh && !existing.ContainsKey(mesh.name))
            {
                existing.Add(mesh.name, mesh);
            }
        }
    }

    public Mesh GetBox(Vector3 size)
    {
        string name = $"{code}_Box_{ToKey(size.x)}x{ToKey(size.y)}x{ToKey(size.z)}";
        if (TryAcquire(name, out Mesh mesh))
        {
            FillBoxMesh(mesh, size);
        }

        return mesh;
    }

    public Mesh GetCylinder(float radius, float height, int segments)
    {
        string name = $"{code}_Cylinder_{ToKey(radius)}r{ToKey(height)}h{segments}s";
        if (TryAcquire(name, out Mesh mesh))
        {
            FillCylinderMesh(mesh, radius, height, segments);
        }

        return mesh;
    }

    public void Save(string assetPath)
    {
        bool assetExists = AssetDatabase.LoadMainAssetAtPath(assetPath) != null;
        foreach (Mesh mesh in used.Values)
        {
            if (AssetDatabase.Contains(mesh))
            {
                EditorUtility.SetDirty(mesh);
                continue;
            }

            if (!assetExists)
            {
                AssetDatabase.CreateAsset(mesh, assetPath);
                assetExists = true;
            }
            else
            {
                AssetDatabase.AddObjectToAsset(mesh, assetPath);
            }
        }

        foreach (KeyValuePair<string, Mesh> pair in existing)
        {
            if (used.ContainsKey(pair.Key) || AssetDatabase.IsMainAsset(pair.Value))
            {
                continue;
            }

            AssetDatabase.RemoveObjectFromAsset(pair.Value);
            Object.DestroyImmediate(pair.Value, true);
        }
    }

    // Returns true when the caller must (re)build the mesh contents.
    private bool TryAcquire(string name, out Mesh mesh)
    {
        if (used.TryGetValue(name, out mesh))
        {
            return false;
        }

        if (existing.TryGetValue(name, out mesh))
        {
            mesh.Clear();
        }
        else
        {
            mesh = new Mesh { name = name };
        }

        used.Add(name, mesh);
        return true;
    }

    private static string ToKey(float value)
    {
        return Mathf.RoundToInt(value * 1000f).ToString();
    }

    private static void FillBoxMesh(Mesh mesh, Vector3 size)
    {
        Vector3 half = size * 0.5f;
        Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        List<Vector3> vertices = new List<Vector3>(24);
        List<Vector3> vertexNormals = new List<Vector3>(24);
        List<Vector2> uvs = new List<Vector2>(24);
        List<int> triangles = new List<int>(36);

        foreach (Vector3 normal in normals)
        {
            Vector3 up = Mathf.Abs(normal.y) > 0.5f ? Vector3.forward : Vector3.up;
            Vector3 right = Vector3.Cross(up, -normal);
            Vector3 center = Vector3.Scale(normal, half);
            Vector3 rightExtent = Vector3.Scale(right, half);
            Vector3 upExtent = Vector3.Scale(up, half);
            int start = vertices.Count;

            // Clockwise as seen from outside: bottom-left, top-left, top-right, bottom-right.
            vertices.Add(center - rightExtent - upExtent);
            vertices.Add(center - rightExtent + upExtent);
            vertices.Add(center + rightExtent + upExtent);
            vertices.Add(center + rightExtent - upExtent);
            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(0f, 1f));
            uvs.Add(new Vector2(1f, 1f));
            uvs.Add(new Vector2(1f, 0f));
            for (int i = 0; i < 4; i++)
            {
                vertexNormals.Add(normal);
            }

            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 3);
        }

        mesh.SetVertices(vertices);
        mesh.SetNormals(vertexNormals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
    }

    private static void FillCylinderMesh(Mesh mesh, float radius, float height, int segments)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        float halfHeight = height * 0.5f;

        // Side: own ring of vertices with radial normals so the caps stay hard-edged.
        for (int i = 0; i <= segments; i++)
        {
            float t = (float)i / segments;
            float angle = Mathf.PI * 2f * t;
            Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            vertices.Add(radial * radius + Vector3.down * halfHeight);
            vertices.Add(radial * radius + Vector3.up * halfHeight);
            normals.Add(radial);
            normals.Add(radial);
            uvs.Add(new Vector2(t, 0f));
            uvs.Add(new Vector2(t, 1f));
        }

        for (int i = 0; i < segments; i++)
        {
            int bottom = i * 2;
            int top = bottom + 1;
            int nextBottom = bottom + 2;
            int nextTop = bottom + 3;
            triangles.Add(bottom);
            triangles.Add(top);
            triangles.Add(nextTop);
            triangles.Add(bottom);
            triangles.Add(nextTop);
            triangles.Add(nextBottom);
        }

        AddCylinderCap(vertices, normals, uvs, triangles, radius, halfHeight, segments, true);
        AddCylinderCap(vertices, normals, uvs, triangles, radius, -halfHeight, segments, false);

        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
    }

    private static void AddCylinderCap(List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<int> triangles, float radius, float y, int segments, bool facesUp)
    {
        Vector3 normal = facesUp ? Vector3.up : Vector3.down;
        int center = vertices.Count;
        vertices.Add(new Vector3(0f, y, 0f));
        normals.Add(normal);
        uvs.Add(new Vector2(0.5f, 0.5f));

        for (int i = 0; i < segments; i++)
        {
            float angle = Mathf.PI * 2f * i / segments;
            float x = Mathf.Cos(angle);
            float z = Mathf.Sin(angle);
            vertices.Add(new Vector3(x * radius, y, z * radius));
            normals.Add(normal);
            uvs.Add(new Vector2(x * 0.5f + 0.5f, z * 0.5f + 0.5f));
        }

        for (int i = 0; i < segments; i++)
        {
            int current = center + 1 + i;
            int next = center + 1 + (i + 1) % segments;
            triangles.Add(center);
            triangles.Add(facesUp ? next : current);
            triangles.Add(facesUp ? current : next);
        }
    }
}
#endif
