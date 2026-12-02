#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

// L-shaped five-tier pantry system shelf: SH002 mirrored left to right. Parts are authored in SH002's
// handedness and every part position is mirrored across X at the end; all parts are centred boxes, so
// this gives an exact mirror image without negative scale. After mirroring the back run runs along X
// against the +Z wall (boards face -Z) and the side run runs along Z against the +X wall (boards face -X),
// starting in front of the back run's boards. Root origin is the floor centre of the L footprint.
// 1 unit = 100 mm.
public static class SH003LShapedSystemShelfPrefabGenerator
{
    private const string Code = "SH003";
    private const string PrefabPath = "Assets/Prefabs/Furniture/Models/Prefabs/Furnish/Pantry/SH003.prefab";
    private const string MeshAssetPath = "Assets/Prefabs/Furniture/Models/Prefabs/Furnish/Pantry/SH003_Meshes.asset";
    private const string ThumbnailPath = "Assets/Prefabs/Furniture/FurnitureCatalog_Thumbnails/SH003.png";
    private const string MaterialFolder = "Assets/Prefabs/Furniture/Models/Materials/Furnish/SH003";

    private const float BackRunLength = 7f;
    private const float SideRunLength = 9.5f;
    private const float BoardDepth = 3f;
    private const float BoardThickness = 0.25f;
    private const float FirstBoardTop = 3.5f;
    private const float BoardSpacing = 4f;
    private const int TierCount = 5;
    private const float PostTop = 20f;

    private const float PostWidth = 0.28f;
    private const float PostProjection = 0.12f;
    private const float SlotWidth = 0.08f;
    private const float SlotDepth = 0.005f;

    private const float BracketWidth = 0.12f;
    private const float BracketArmHeight = 0.2f;
    private const float BracketArmLength = 2.2f;
    private const float BracketTabHeight = 0.8f;
    private const float BracketTabDepth = 0.05f;

    private const float LeftWallX = -BackRunLength * 0.5f;
    private const float RightEndX = BackRunLength * 0.5f;
    private const float BackWallZ = SideRunLength * 0.5f;
    private const float FreeEndZ = -SideRunLength * 0.5f;

    private const float BackPostFrontZ = BackWallZ - PostProjection;
    private const float SidePostFrontX = LeftWallX + PostProjection;
    private const float BackBoardFrontZ = BackPostFrontZ - BoardDepth;
    private const float SideBoardFrontX = SidePostFrontX + BoardDepth;

    // Post positions measured from the corner along each wall.
    private static readonly float[] BackPostOffsets = { 3.7f, 6.2f };
    private static readonly float[] SidePostOffsets = { 3.9f, 8.7f };

    private static readonly Vector3 ExpectedBoundsSize = new Vector3(BackRunLength, PostTop, SideRunLength);
    private static readonly Vector3 ThumbnailViewDirection = new Vector3(-1f, 0.9f, -1.3f);

    private sealed class Materials
    {
        public Material Board;
        public Material Aluminium;
        public Material Slot;
    }

    [MenuItem("LH/Generate/SH003 L-Shaped System Shelf Prefab")]
    public static void Generate()
    {
        FurnishGeneratorCommon.EnsureAssetFolder(Path.GetDirectoryName(PrefabPath));
        FurnishGeneratorCommon.EnsureAssetFolder(Path.GetDirectoryName(ThumbnailPath));
        FurnishGeneratorCommon.EnsureAssetFolder(MaterialFolder);

        Materials materials = CreateMaterials();
        FurnishMeshStore meshStore = new FurnishMeshStore(Code, MeshAssetPath);
        GameObject root = new GameObject(Code);
        GameObject prefab;
        Bounds measuredBounds;
        try
        {
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;

            // One box per run so the open corner in front of the L stays free.
            FurnishGeneratorCommon.AddBoxCollider(root, new Vector3(LeftWallX, 0f, BackBoardFrontZ), new Vector3(RightEndX, PostTop, BackWallZ));
            FurnishGeneratorCommon.AddBoxCollider(root, new Vector3(LeftWallX, 0f, FreeEndZ), new Vector3(SideBoardFrontX, PostTop, BackBoardFrontZ));

            Transform visuals = FurnishGeneratorCommon.CreateGroup(root.transform, "Visuals");
            FurnishPartBuilder builder = new FurnishPartBuilder(Code, meshStore);
            AddBackRun(builder, FurnishGeneratorCommon.CreateGroup(visuals, "Run_Back"), materials);
            AddSideRun(builder, FurnishGeneratorCommon.CreateGroup(visuals, "Run_Side"), materials);
            MirrorAcrossX(root);

            measuredBounds = FurnishGeneratorCommon.MeasureLocalBounds(root);
            meshStore.Save(MeshAssetPath);

            prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
            if (!saved || prefab == null)
            {
                Debug.LogError($"Failed to save {Code} prefab: {PrefabPath}");
                return;
            }
        }
        finally
        {
            Object.DestroyImmediate(root);
        }

        FurnishGeneratorCommon.WarnIfBoundsDiffer(Code, measuredBounds, ExpectedBoundsSize);
        Texture2D thumbnail = FurnishGeneratorCommon.CreateThumbnail(prefab, Code, ThumbnailPath, ThumbnailViewDirection, CreateFallbackThumbnailPng);
        FurnishGeneratorCommon.UpsertCatalogItem(Code, prefab, thumbnail, measuredBounds.size);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"Generated {Code} L-shaped system shelf prefab: {PrefabPath} (bounds {measuredBounds.size})");
    }

    private static void MirrorAcrossX(GameObject root)
    {
        foreach (MeshFilter part in root.GetComponentsInChildren<MeshFilter>())
        {
            Vector3 position = part.transform.localPosition;
            position.x = -position.x;
            part.transform.localPosition = position;
        }

        foreach (BoxCollider collider in root.GetComponents<BoxCollider>())
        {
            Vector3 center = collider.center;
            center.x = -center.x;
            collider.center = center;
        }
    }

    private static Materials CreateMaterials()
    {
        return new Materials
        {
            Board = FurnishGeneratorCommon.EnsureLitMaterial(MaterialFolder, "SH003_LightOak_Board", new Color(0.86f, 0.80f, 0.69f, 1f), 0f, 0.35f),
            Aluminium = FurnishGeneratorCommon.EnsureLitMaterial(MaterialFolder, "SH003_Aluminium_Post", new Color(0.78f, 0.79f, 0.80f, 1f), 0.7f, 0.55f),
            Slot = FurnishGeneratorCommon.EnsureLitMaterial(MaterialFolder, "SH003_Post_Slot", new Color(0.30f, 0.30f, 0.31f, 1f), 0.3f, 0.3f),
        };
    }

    private static float BoardBottom(int tier)
    {
        return FirstBoardTop + BoardSpacing * tier - BoardThickness;
    }

    private static void AddBackRun(FurnishPartBuilder builder, Transform parent, Materials materials)
    {
        // Back boards cover the corner; the side boards start in front of them.
        for (int tier = 0; tier < TierCount; tier++)
        {
            float bottom = BoardBottom(tier);
            builder.AddSpan(parent, $"Repeat_Board_{tier + 1:00}", new Vector3(SidePostFrontX, bottom, BackBoardFrontZ), new Vector3(RightEndX, bottom + BoardThickness, BackPostFrontZ), materials.Board, true);
        }

        float halfPost = PostWidth * 0.5f;
        float halfSlot = SlotWidth * 0.5f;
        float halfBracket = BracketWidth * 0.5f;
        for (int i = 0; i < BackPostOffsets.Length; i++)
        {
            float x = LeftWallX + BackPostOffsets[i];
            string post = (i + 1).ToString("00");
            builder.AddSpan(parent, $"Repeat_Post_{post}", new Vector3(x - halfPost, 0f, BackPostFrontZ), new Vector3(x + halfPost, PostTop, BackWallZ), materials.Aluminium, true);
            builder.AddSpan(parent, $"Repeat_PostSlot_{post}", new Vector3(x - halfSlot, 0.1f, BackPostFrontZ - SlotDepth), new Vector3(x + halfSlot, PostTop - 0.1f, BackPostFrontZ), materials.Slot, false);

            for (int tier = 0; tier < TierCount; tier++)
            {
                float bottom = BoardBottom(tier);
                string suffix = $"{post}_{tier + 1:00}";
                builder.AddSpan(parent, $"Repeat_BracketTab_{suffix}", new Vector3(x - halfBracket, bottom - BracketTabHeight, BackPostFrontZ - BracketTabDepth), new Vector3(x + halfBracket, bottom, BackPostFrontZ), materials.Aluminium, true);
                builder.AddSpan(parent, $"Repeat_BracketArm_{suffix}", new Vector3(x - halfBracket, bottom - BracketArmHeight, BackPostFrontZ - BracketArmLength), new Vector3(x + halfBracket, bottom, BackPostFrontZ - BracketTabDepth), materials.Aluminium, true);
            }
        }
    }

    private static void AddSideRun(FurnishPartBuilder builder, Transform parent, Materials materials)
    {
        for (int tier = 0; tier < TierCount; tier++)
        {
            float bottom = BoardBottom(tier);
            builder.AddSpan(parent, $"Repeat_Board_{tier + 1:00}", new Vector3(SidePostFrontX, bottom, FreeEndZ), new Vector3(SideBoardFrontX, bottom + BoardThickness, BackBoardFrontZ), materials.Board, true);
        }

        float halfPost = PostWidth * 0.5f;
        float halfSlot = SlotWidth * 0.5f;
        float halfBracket = BracketWidth * 0.5f;
        for (int i = 0; i < SidePostOffsets.Length; i++)
        {
            float z = BackWallZ - SidePostOffsets[i];
            string post = (i + 1).ToString("00");
            builder.AddSpan(parent, $"Repeat_Post_{post}", new Vector3(LeftWallX, 0f, z - halfPost), new Vector3(SidePostFrontX, PostTop, z + halfPost), materials.Aluminium, true);
            builder.AddSpan(parent, $"Repeat_PostSlot_{post}", new Vector3(SidePostFrontX, 0.1f, z - halfSlot), new Vector3(SidePostFrontX + SlotDepth, PostTop - 0.1f, z + halfSlot), materials.Slot, false);

            for (int tier = 0; tier < TierCount; tier++)
            {
                float bottom = BoardBottom(tier);
                string suffix = $"{post}_{tier + 1:00}";
                builder.AddSpan(parent, $"Repeat_BracketTab_{suffix}", new Vector3(SidePostFrontX, bottom - BracketTabHeight, z - halfBracket), new Vector3(SidePostFrontX + BracketTabDepth, bottom, z + halfBracket), materials.Aluminium, true);
                builder.AddSpan(parent, $"Repeat_BracketArm_{suffix}", new Vector3(SidePostFrontX + BracketTabDepth, bottom - BracketArmHeight, z - halfBracket), new Vector3(SidePostFrontX + BracketArmLength, bottom, z + halfBracket), materials.Aluminium, true);
            }
        }
    }

    private static byte[] CreateFallbackThumbnailPng()
    {
        Texture2D texture = new Texture2D(128, 128, TextureFormat.RGBA32, false) { name = Code };
        Color board = new Color(0.86f, 0.80f, 0.69f, 1f);
        Color edge = new Color(0.55f, 0.50f, 0.43f, 1f);
        Color post = new Color(0.78f, 0.79f, 0.80f, 1f);

        FurnishGeneratorCommon.FillRect(texture, 0, 0, 128, 128, FurnishGeneratorCommon.ThumbnailBackground);
        FurnishGeneratorCommon.FillRect(texture, 30, 10, 5, 108, post);
        FurnishGeneratorCommon.FillRect(texture, 92, 10, 5, 108, post);
        for (int tier = 0; tier < TierCount; tier++)
        {
            int y = 16 + tier * 22;
            FurnishGeneratorCommon.FillRect(texture, 12, y, 104, 6, edge);
            FurnishGeneratorCommon.FillRect(texture, 12, y + 1, 104, 4, board);
        }

        texture.Apply();
        byte[] png = texture.EncodeToPNG();
        Object.DestroyImmediate(texture);
        return png;
    }
}
#endif
