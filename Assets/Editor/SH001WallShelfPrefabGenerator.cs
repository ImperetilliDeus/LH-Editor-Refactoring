#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

// Two-tier wall shelf on twin slotted aluminium rails with cantilever brackets, against the +Z wall
// and facing -Z. The root stays at the floor centre like every furnish model; the geometry starts at
// the rail bottom, so the catalog placementOffset.y carries that height to keep placement off the floor.
// Heights target a 155 cm adult (eye level about 145 cm): the lower board top sits 25 cm below eye level
// so its surface is visible, and the upper board stays within reach. 1 unit = 100 mm.
public static class SH001WallShelfPrefabGenerator
{
    private const string Code = "SH001";
    private const string PrefabPath = "Assets/Prefabs/Furniture/Models/Prefabs/Furnish/Balcony/SH001.prefab";
    private const string MeshAssetPath = "Assets/Prefabs/Furniture/Models/Prefabs/Furnish/Balcony/SH001_Meshes.asset";
    private const string ThumbnailPath = "Assets/Prefabs/Furniture/FurnitureCatalog_Thumbnails/SH001.png";
    private const string MaterialFolder = "Assets/Prefabs/Furniture/Models/Materials/Furnish/SH001";

    private const float ShelfWidth = 9f;
    private const float BoardDepth = 3f;
    private const float BoardThickness = 0.25f;
    private const float LowerBoardTop = 12f;
    private const float UpperBoardTop = 16f;

    private const float RailWidth = 0.28f;
    private const float RailProjection = 0.12f;
    private const float RailInsetFromEnd = 1.9f;
    private const float RailBottom = 10.8f;
    private const float SlotWidth = 0.08f;
    private const float SlotDepth = 0.005f;

    private const float BracketWidth = 0.12f;
    private const float BracketArmHeight = 0.2f;
    private const float BracketArmLength = 2.2f;
    private const float BracketTabHeight = 0.8f;
    private const float BracketTabDepth = 0.05f;

    private const float TotalDepth = RailProjection + BoardDepth;
    private const float BackWallZ = TotalDepth * 0.5f;
    private const float FrontZ = -TotalDepth * 0.5f;
    private const float RailFrontZ = BackWallZ - RailProjection;
    private const float RailCenterX = ShelfWidth * 0.5f - RailInsetFromEnd;
    private const float LowerBoardBottom = LowerBoardTop - BoardThickness;
    private const float UpperBoardBottom = UpperBoardTop - BoardThickness;

    private static readonly Vector3 ExpectedBoundsSize = new Vector3(ShelfWidth, UpperBoardTop - RailBottom, TotalDepth);
    private static readonly Vector3 PlacementOffset = new Vector3(0f, RailBottom, 0f);
    private static readonly Vector3 ThumbnailViewDirection = new Vector3(0.6f, 0.55f, -1.4f);

    private sealed class Materials
    {
        public Material Board;
        public Material Aluminium;
        public Material Slot;
    }

    [MenuItem("LH/Generate/SH001 Wall Shelf Prefab")]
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
            FurnishGeneratorCommon.AddBoxCollider(root, new Vector3(-ShelfWidth * 0.5f, RailBottom, FrontZ), new Vector3(ShelfWidth * 0.5f, UpperBoardTop, BackWallZ));

            Transform visuals = FurnishGeneratorCommon.CreateGroup(root.transform, "Visuals");
            FurnishPartBuilder builder = new FurnishPartBuilder(Code, meshStore);
            AddRails(builder, FurnishGeneratorCommon.CreateGroup(visuals, "Rails"), materials);
            AddTier(builder, FurnishGeneratorCommon.CreateGroup(visuals, "Tier_Lower"), materials, LowerBoardBottom);
            AddTier(builder, FurnishGeneratorCommon.CreateGroup(visuals, "Tier_Upper"), materials, UpperBoardBottom);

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

        FurnishGeneratorCommon.WarnIfBoundsDiffer(Code, measuredBounds, ExpectedBoundsSize, RailBottom);
        Texture2D thumbnail = FurnishGeneratorCommon.CreateThumbnail(prefab, Code, ThumbnailPath, ThumbnailViewDirection, CreateFallbackThumbnailPng);
        FurnishGeneratorCommon.UpsertCatalogItem(Code, prefab, thumbnail, measuredBounds.size, PlacementOffset);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"Generated {Code} wall shelf prefab: {PrefabPath} (bounds {measuredBounds.size}, placementOffset {PlacementOffset})");
    }

    private static Materials CreateMaterials()
    {
        return new Materials
        {
            Board = FurnishGeneratorCommon.EnsureLitMaterial(MaterialFolder, "SH001_WhiteOak_Board", new Color(0.89f, 0.87f, 0.82f, 1f), 0f, 0.35f),
            Aluminium = FurnishGeneratorCommon.EnsureLitMaterial(MaterialFolder, "SH001_Aluminium_Rail", new Color(0.78f, 0.79f, 0.80f, 1f), 0.7f, 0.55f),
            Slot = FurnishGeneratorCommon.EnsureLitMaterial(MaterialFolder, "SH001_Rail_Slot", new Color(0.30f, 0.30f, 0.31f, 1f), 0.3f, 0.3f),
        };
    }

    private static void AddRails(FurnishPartBuilder builder, Transform parent, Materials materials)
    {
        float halfRail = RailWidth * 0.5f;
        float halfSlot = SlotWidth * 0.5f;
        float[] centers = { -RailCenterX, RailCenterX };
        for (int i = 0; i < centers.Length; i++)
        {
            float x = centers[i];
            string suffix = (i + 1).ToString("00");
            builder.AddSpan(parent, $"Repeat_Rail_{suffix}", new Vector3(x - halfRail, RailBottom, RailFrontZ), new Vector3(x + halfRail, UpperBoardBottom, BackWallZ), materials.Aluminium, true);
            builder.AddSpan(parent, $"Repeat_RailSlot_{suffix}", new Vector3(x - halfSlot, RailBottom + 0.1f, RailFrontZ - SlotDepth), new Vector3(x + halfSlot, UpperBoardBottom - 0.1f, RailFrontZ), materials.Slot, false);
        }
    }

    private static void AddTier(FurnishPartBuilder builder, Transform parent, Materials materials, float boardBottom)
    {
        builder.AddSpan(parent, "Fixed_Board", new Vector3(-ShelfWidth * 0.5f, boardBottom, FrontZ), new Vector3(ShelfWidth * 0.5f, boardBottom + BoardThickness, RailFrontZ), materials.Board, true);

        float halfBracket = BracketWidth * 0.5f;
        float[] centers = { -RailCenterX, RailCenterX };
        for (int i = 0; i < centers.Length; i++)
        {
            float x = centers[i];
            string suffix = (i + 1).ToString("00");

            // The tab hooks into the rail slot; the arm cantilevers under the board toward the room.
            builder.AddSpan(parent, $"Repeat_BracketTab_{suffix}", new Vector3(x - halfBracket, boardBottom - BracketTabHeight, RailFrontZ - BracketTabDepth), new Vector3(x + halfBracket, boardBottom, RailFrontZ), materials.Aluminium, true);
            builder.AddSpan(parent, $"Repeat_BracketArm_{suffix}", new Vector3(x - halfBracket, boardBottom - BracketArmHeight, RailFrontZ - BracketArmLength), new Vector3(x + halfBracket, boardBottom, RailFrontZ - BracketTabDepth), materials.Aluminium, true);
        }
    }

    private static byte[] CreateFallbackThumbnailPng()
    {
        Texture2D texture = new Texture2D(128, 128, TextureFormat.RGBA32, false) { name = Code };
        Color board = new Color(0.89f, 0.87f, 0.82f, 1f);
        Color edge = new Color(0.55f, 0.53f, 0.50f, 1f);
        Color rail = new Color(0.78f, 0.79f, 0.80f, 1f);

        FurnishGeneratorCommon.FillRect(texture, 0, 0, 128, 128, FurnishGeneratorCommon.ThumbnailBackground);
        FurnishGeneratorCommon.FillRect(texture, 36, 20, 6, 82, rail);
        FurnishGeneratorCommon.FillRect(texture, 86, 20, 6, 82, rail);
        FurnishGeneratorCommon.FillRect(texture, 12, 96, 104, 10, edge);
        FurnishGeneratorCommon.FillRect(texture, 12, 98, 104, 6, board);
        FurnishGeneratorCommon.FillRect(texture, 12, 40, 104, 10, edge);
        FurnishGeneratorCommon.FillRect(texture, 12, 42, 104, 6, board);
        texture.Apply();

        byte[] png = texture.EncodeToPNG();
        Object.DestroyImmediate(texture);
        return png;
    }
}
#endif
