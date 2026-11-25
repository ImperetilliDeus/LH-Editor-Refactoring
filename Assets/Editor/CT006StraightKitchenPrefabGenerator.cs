#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

// Straight (single-run) kitchen along X, against the +Z wall, facing -Z. Seen from the front, the
// cooktop and range hood sit at the left (-X) end, drawers in the middle and the sink toward the
// right end. Root origin is the floor centre of the footprint. 1 unit = 100 mm.
public static class CT006StraightKitchenPrefabGenerator
{
    private const string Code = "CT006";
    private const string PrefabPath = "Assets/Prefabs/Furniture/Models/Prefabs/Furnish/Kitchen/CT006.prefab";
    private const string MeshAssetPath = "Assets/Prefabs/Furniture/Models/Prefabs/Furnish/Kitchen/CT006_Meshes.asset";
    private const string ThumbnailPath = "Assets/Prefabs/Furniture/FurnitureCatalog_Thumbnails/CT006.png";
    private const string MaterialFolder = "Assets/Prefabs/Furniture/Models/Materials/Furnish/CT006";

    private const float RunLength = 23.5f;
    private const float CounterDepth = 6.5f;
    private const float CounterHeight = 8.5f;
    private const float CountertopThickness = 0.3f;
    private const float CounterOverhang = 0.2f;
    private const float ToeKickHeight = 1f;
    private const float ToeKickSetback = 0.6f;
    private const float PanelThickness = 0.18f;
    private const float BackerThickness = 0.02f;

    private const float UpperBottom = 14.5f;
    private const float UpperTop = 22f;
    private const float UpperDepth = 3.2f;
    private const float HoodCabinetBottom = 17.5f;
    private const float HoodWidth = 6f;

    private const float CooktopCenterFromLeftEnd = 4.5f;
    private const float CooktopWidth = 3f;
    private const float CooktopDepth = 5.2f;
    private const float CooktopThickness = 0.06f;
    private const float CooktopDoorZoneEndFromLeftEnd = 6.5f;
    private const float DrawerZoneLength = 4f;

    private const float SinkCenterFromLeftEnd = 16.2f;
    private const float SinkBowlLength = 6f;
    private const float SinkBowlWidth = 3.8f;
    private const float SinkBowlHeight = 2f;
    private const float SinkRimWidth = 0.25f;
    private const float SinkSheetThickness = 0.04f;

    private static readonly Vector3 ExpectedBoundsSize = new Vector3(RunLength, UpperTop, CounterDepth);
    private static readonly Vector3 ThumbnailViewDirection = new Vector3(0.9f, 1f, -1.6f);

    private const float LeftEndX = -RunLength * 0.5f;
    private const float RightEndX = RunLength * 0.5f;
    private const float LeftGableInnerX = LeftEndX + PanelThickness;
    private const float RightGableInnerX = RightEndX - PanelThickness;
    private const float BackWallZ = CounterDepth * 0.5f;
    private const float CounterFrontZ = -CounterDepth * 0.5f;
    private const float DoorFaceZ = CounterFrontZ + CounterOverhang;
    private const float UpperFaceZ = BackWallZ - UpperDepth;
    private const float CarcassTopY = CounterHeight - CountertopThickness;

    private const float CooktopCenterX = LeftEndX + CooktopCenterFromLeftEnd;
    private const float CooktopCenterZ = 0f;
    private const float CooktopDoorZoneEndX = LeftEndX + CooktopDoorZoneEndFromLeftEnd;
    private const float DrawerZoneEndX = CooktopDoorZoneEndX + DrawerZoneLength;
    private const float HoodZoneStartX = LeftGableInnerX;
    private const float HoodZoneEndX = HoodZoneStartX + HoodWidth;

    private const float SinkCenterX = LeftEndX + SinkCenterFromLeftEnd;
    private const float SinkCenterZ = 0f;
    private const float SinkHoleMinX = SinkCenterX - SinkBowlLength * 0.5f;
    private const float SinkHoleMaxX = SinkCenterX + SinkBowlLength * 0.5f;
    private const float SinkHoleMinZ = SinkCenterZ - SinkBowlWidth * 0.5f;
    private const float SinkHoleMaxZ = SinkCenterZ + SinkBowlWidth * 0.5f;

    private sealed class Materials
    {
        public Material Carcass;
        public Material Door;
        public Material Countertop;
        public Material Shadow;
        public Material Steel;
        public Material Glass;
        public Material Marking;
        public FurnishCabinetStyle Fronts;
    }

    [MenuItem("LH/Generate/CT006 Straight Kitchen Prefab")]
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
            FurnishGeneratorCommon.AddBoxCollider(root, new Vector3(LeftEndX, 0f, CounterFrontZ), new Vector3(RightEndX, UpperTop, BackWallZ));

            Transform visuals = FurnishGeneratorCommon.CreateGroup(root.transform, "Visuals");
            FurnishPartBuilder builder = new FurnishPartBuilder(Code, meshStore);
            AddBaseRun(builder, FurnishGeneratorCommon.CreateGroup(visuals, "BaseRun"), materials);
            AddUpperRun(builder, FurnishGeneratorCommon.CreateGroup(visuals, "UpperRun"), materials);
            AddSink(builder, FurnishGeneratorCommon.CreateGroup(visuals, "Sink"), materials);
            AddCooktop(builder, FurnishGeneratorCommon.CreateGroup(visuals, "Cooktop"), materials);
            AddRangeHood(builder, FurnishGeneratorCommon.CreateGroup(visuals, "RangeHood"), materials);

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
        Debug.Log($"Generated {Code} straight kitchen prefab: {PrefabPath} (bounds {measuredBounds.size})");
    }

    private static Materials CreateMaterials()
    {
        Materials materials = new Materials
        {
            Carcass = FurnishGeneratorCommon.EnsureLitMaterial(MaterialFolder, "CT006_WarmWhite_Carcass", new Color(0.90f, 0.89f, 0.86f, 1f), 0f, 0.45f),
            Door = FurnishGeneratorCommon.EnsureLitMaterial(MaterialFolder, "CT006_GlossWhite_Door", new Color(0.96f, 0.96f, 0.94f, 1f), 0f, 0.7f),
            Countertop = FurnishGeneratorCommon.EnsureLitMaterial(MaterialFolder, "CT006_LightStone_Countertop", new Color(0.86f, 0.86f, 0.84f, 1f), 0f, 0.55f),
            Shadow = FurnishGeneratorCommon.EnsureLitMaterial(MaterialFolder, "CT006_RecessShadow", new Color(0.33f, 0.33f, 0.32f, 1f), 0f, 0.2f),
            Steel = FurnishGeneratorCommon.EnsureLitMaterial(MaterialFolder, "CT006_StainlessSteel", new Color(0.74f, 0.75f, 0.76f, 1f), 0.8f, 0.6f),
            Glass = FurnishGeneratorCommon.EnsureLitMaterial(MaterialFolder, "CT006_BlackGlass_Cooktop", new Color(0.04f, 0.04f, 0.045f, 1f), 0f, 0.9f),
            Marking = FurnishGeneratorCommon.EnsureLitMaterial(MaterialFolder, "CT006_Cooktop_Marking", new Color(0.36f, 0.36f, 0.38f, 1f), 0f, 0.5f),
        };
        materials.Fronts = new FurnishCabinetStyle(materials.Door, materials.Steel) { PanelThickness = PanelThickness };
        return materials;
    }

    private static void AddBaseRun(FurnishPartBuilder builder, Transform parent, Materials materials)
    {
        FurnishRunFrame frame = new FurnishRunFrame(true, DoorFaceZ, -1f);
        float doorInnerZ = DoorFaceZ + PanelThickness;
        float backerInnerZ = doorInnerZ + BackerThickness;
        float handleY = CarcassTopY - 0.6f;

        builder.AddSpan(parent, "Fixed_Plinth", new Vector3(LeftGableInnerX, 0f, doorInnerZ + ToeKickSetback), new Vector3(RightGableInnerX, ToeKickHeight, BackWallZ), materials.Shadow, false);
        builder.AddSpan(parent, "Fixed_Carcass_Bottom", new Vector3(LeftGableInnerX, ToeKickHeight, backerInnerZ), new Vector3(RightGableInnerX, ToeKickHeight + PanelThickness, BackWallZ), materials.Carcass, true);
        builder.AddSpan(parent, "Fixed_Carcass_BackPanel", new Vector3(LeftGableInnerX, ToeKickHeight, BackWallZ - PanelThickness), new Vector3(RightGableInnerX, CarcassTopY, BackWallZ), materials.Carcass, true);
        builder.AddSpan(parent, "Fixed_Carcass_LeftGable", new Vector3(LeftEndX, 0f, DoorFaceZ), new Vector3(LeftGableInnerX, CarcassTopY, BackWallZ), materials.Carcass, true);
        builder.AddSpan(parent, "Fixed_Carcass_RightGable", new Vector3(RightGableInnerX, 0f, DoorFaceZ), new Vector3(RightEndX, CarcassTopY, BackWallZ), materials.Carcass, true);
        builder.AddSpan(parent, "Stretch_FrontBacker", frame.Point(LeftGableInnerX, ToeKickHeight, -PanelThickness - BackerThickness), frame.Point(RightGableInnerX, CarcassTopY, -PanelThickness), materials.Shadow, false);

        FurnishCabinetParts.AddDoors(builder, parent, "Repeat_BaseDoor_UnderCooktop", frame, materials.Fronts, LeftGableInnerX, CooktopDoorZoneEndX, 2, ToeKickHeight, CarcassTopY, handleY);
        FurnishCabinetParts.AddDrawers(builder, parent, "Repeat_Drawer_Middle", frame, materials.Fronts, CooktopDoorZoneEndX, DrawerZoneEndX, 3, ToeKickHeight, CarcassTopY);
        FurnishCabinetParts.AddDoors(builder, parent, "Repeat_BaseDoor_Sink", frame, materials.Fronts, DrawerZoneEndX, RightGableInnerX, 3, ToeKickHeight, CarcassTopY, handleY);

        // Countertop around the sink cut-out.
        builder.AddSpan(parent, "Fixed_Countertop_Left", new Vector3(LeftEndX, CarcassTopY, CounterFrontZ), new Vector3(SinkHoleMinX, CounterHeight, BackWallZ), materials.Countertop, true);
        builder.AddSpan(parent, "Fixed_Countertop_Right", new Vector3(SinkHoleMaxX, CarcassTopY, CounterFrontZ), new Vector3(RightEndX, CounterHeight, BackWallZ), materials.Countertop, true);
        builder.AddSpan(parent, "Fixed_Countertop_SinkFront", new Vector3(SinkHoleMinX, CarcassTopY, CounterFrontZ), new Vector3(SinkHoleMaxX, CounterHeight, SinkHoleMinZ), materials.Countertop, true);
        builder.AddSpan(parent, "Fixed_Countertop_SinkWall", new Vector3(SinkHoleMinX, CarcassTopY, SinkHoleMaxZ), new Vector3(SinkHoleMaxX, CounterHeight, BackWallZ), materials.Countertop, true);
    }

    private static void AddUpperRun(FurnishPartBuilder builder, Transform parent, Materials materials)
    {
        FurnishRunFrame frame = new FurnishRunFrame(true, UpperFaceZ, -1f);
        float doorInnerZ = UpperFaceZ + PanelThickness;
        float backerInnerZ = doorInnerZ + BackerThickness;
        float hoodSideX = HoodZoneEndX + PanelThickness;

        builder.AddSpan(parent, "Fixed_Carcass_Top", new Vector3(LeftGableInnerX, UpperTop - PanelThickness, backerInnerZ), new Vector3(RightGableInnerX, UpperTop, BackWallZ), materials.Carcass, true);
        builder.AddSpan(parent, "Fixed_Carcass_BackPanel", new Vector3(LeftGableInnerX, UpperBottom, BackWallZ - PanelThickness), new Vector3(RightGableInnerX, UpperTop, BackWallZ), materials.Carcass, true);
        builder.AddSpan(parent, "Fixed_Carcass_LeftGable", new Vector3(LeftEndX, UpperBottom, UpperFaceZ), new Vector3(LeftGableInnerX, UpperTop, BackWallZ), materials.Carcass, true);
        builder.AddSpan(parent, "Fixed_Carcass_RightGable", new Vector3(RightGableInnerX, UpperBottom, UpperFaceZ), new Vector3(RightEndX, UpperTop, BackWallZ), materials.Carcass, true);
        builder.AddSpan(parent, "Fixed_Carcass_Bottom_AboveHood", new Vector3(HoodZoneStartX, HoodCabinetBottom, backerInnerZ), new Vector3(HoodZoneEndX, HoodCabinetBottom + PanelThickness, BackWallZ), materials.Carcass, true);
        builder.AddSpan(parent, "Fixed_Carcass_Bottom_Main", new Vector3(HoodZoneEndX, UpperBottom, backerInnerZ), new Vector3(RightGableInnerX, UpperBottom + PanelThickness, BackWallZ), materials.Carcass, true);
        builder.AddSpan(parent, "Fixed_Carcass_HoodSide", new Vector3(HoodZoneEndX, UpperBottom, UpperFaceZ), new Vector3(hoodSideX, HoodCabinetBottom, BackWallZ), materials.Carcass, true);

        builder.AddSpan(parent, "Stretch_FrontBacker_AboveHood", frame.Point(LeftGableInnerX, HoodCabinetBottom, -PanelThickness - BackerThickness), frame.Point(hoodSideX, UpperTop, -PanelThickness), materials.Shadow, false);
        builder.AddSpan(parent, "Stretch_FrontBacker_Main", frame.Point(hoodSideX, UpperBottom, -PanelThickness - BackerThickness), frame.Point(RightGableInnerX, UpperTop, -PanelThickness), materials.Shadow, false);

        FurnishCabinetParts.AddDoors(builder, parent, "Repeat_UpperDoor_AboveHood", frame, materials.Fronts, LeftGableInnerX, hoodSideX, 1, HoodCabinetBottom, UpperTop, null);
        FurnishCabinetParts.AddDoors(builder, parent, "Repeat_UpperDoor_Main", frame, materials.Fronts, hoodSideX, RightGableInnerX, 5, UpperBottom, UpperTop, null);
    }

    private static void AddSink(FurnishPartBuilder builder, Transform parent, Materials materials)
    {
        float bowlBottom = CounterHeight - SinkBowlHeight;
        float rimTop = CounterHeight + SinkSheetThickness;
        float t = SinkSheetThickness;

        builder.AddSpan(parent, "Fixed_Rim_Front", new Vector3(SinkHoleMinX - SinkRimWidth, CounterHeight, SinkHoleMinZ - SinkRimWidth), new Vector3(SinkHoleMaxX + SinkRimWidth, rimTop, SinkHoleMinZ), materials.Steel, false);
        builder.AddSpan(parent, "Fixed_Rim_Wall", new Vector3(SinkHoleMinX - SinkRimWidth, CounterHeight, SinkHoleMaxZ), new Vector3(SinkHoleMaxX + SinkRimWidth, rimTop, SinkHoleMaxZ + SinkRimWidth), materials.Steel, false);
        builder.AddSpan(parent, "Fixed_Rim_Left", new Vector3(SinkHoleMinX - SinkRimWidth, CounterHeight, SinkHoleMinZ), new Vector3(SinkHoleMinX, rimTop, SinkHoleMaxZ), materials.Steel, false);
        builder.AddSpan(parent, "Fixed_Rim_Right", new Vector3(SinkHoleMaxX, CounterHeight, SinkHoleMinZ), new Vector3(SinkHoleMaxX + SinkRimWidth, rimTop, SinkHoleMaxZ), materials.Steel, false);

        builder.AddSpan(parent, "Fixed_Bowl_Bottom", new Vector3(SinkHoleMinX, bowlBottom, SinkHoleMinZ), new Vector3(SinkHoleMaxX, bowlBottom + t, SinkHoleMaxZ), materials.Steel, false);
        builder.AddSpan(parent, "Fixed_Bowl_Front", new Vector3(SinkHoleMinX, bowlBottom, SinkHoleMinZ), new Vector3(SinkHoleMaxX, CounterHeight, SinkHoleMinZ + t), materials.Steel, false);
        builder.AddSpan(parent, "Fixed_Bowl_Wall", new Vector3(SinkHoleMinX, bowlBottom, SinkHoleMaxZ - t), new Vector3(SinkHoleMaxX, CounterHeight, SinkHoleMaxZ), materials.Steel, false);
        builder.AddSpan(parent, "Fixed_Bowl_Left", new Vector3(SinkHoleMinX, bowlBottom, SinkHoleMinZ + t), new Vector3(SinkHoleMinX + t, CounterHeight, SinkHoleMaxZ - t), materials.Steel, false);
        builder.AddSpan(parent, "Fixed_Bowl_Right", new Vector3(SinkHoleMaxX - t, bowlBottom, SinkHoleMinZ + t), new Vector3(SinkHoleMaxX, CounterHeight, SinkHoleMaxZ - t), materials.Steel, false);
        builder.AddCylinder(parent, "Fixed_Bowl_Drain", 0.35f, 0.01f, new Vector3(SinkCenterX, bowlBottom + t + 0.005f, SinkCenterZ), materials.Shadow, false);

        // Faucet stands between the bowl and the wall and reaches toward the room (-Z).
        float faucetZ = SinkHoleMaxZ + SinkRimWidth + 0.45f;
        float columnHeight = 2.6f;
        float spoutLength = 1.9f;
        builder.AddCylinder(parent, "Fixed_Faucet_Base", 0.28f, 0.3f, new Vector3(SinkCenterX, CounterHeight + 0.15f, faucetZ), materials.Steel, true);
        builder.AddCylinder(parent, "Fixed_Faucet_Column", 0.13f, columnHeight, new Vector3(SinkCenterX, CounterHeight + columnHeight * 0.5f, faucetZ), materials.Steel, true);
        builder.AddSpan(parent, "Fixed_Faucet_Spout", new Vector3(SinkCenterX - 0.1f, CounterHeight + columnHeight - 0.2f, faucetZ - spoutLength), new Vector3(SinkCenterX + 0.1f, CounterHeight + columnHeight, faucetZ), materials.Steel, true);
        builder.AddSpan(parent, "Fixed_Faucet_Lever", new Vector3(SinkCenterX + 0.13f, CounterHeight + columnHeight - 0.6f, faucetZ - 0.06f), new Vector3(SinkCenterX + 0.8f, CounterHeight + columnHeight - 0.48f, faucetZ + 0.06f), materials.Steel, true);
    }

    private static void AddCooktop(FurnishPartBuilder builder, Transform parent, Materials materials)
    {
        float top = CounterHeight + CooktopThickness;
        float minX = CooktopCenterX - CooktopWidth * 0.5f;
        float maxX = CooktopCenterX + CooktopWidth * 0.5f;
        float frontZ = CooktopCenterZ - CooktopDepth * 0.5f;

        builder.AddSpan(parent, "Fixed_GlassTop", new Vector3(minX, CounterHeight, frontZ), new Vector3(maxX, top, CooktopCenterZ + CooktopDepth * 0.5f), materials.Glass, true);
        builder.AddCylinder(parent, "Fixed_Zone_Rear", 1f, 0.01f, new Vector3(CooktopCenterX, top + 0.005f, CooktopCenterZ + 1.25f), materials.Marking, false);
        builder.AddCylinder(parent, "Fixed_Zone_Front", 0.85f, 0.01f, new Vector3(CooktopCenterX, top + 0.005f, CooktopCenterZ - 0.75f), materials.Marking, false);
        builder.AddSpan(parent, "Fixed_ControlStrip", new Vector3(minX + 0.3f, top, frontZ + 0.35f), new Vector3(maxX - 0.3f, top + 0.01f, frontZ + 0.75f), materials.Marking, false);
    }

    private static void AddRangeHood(FurnishPartBuilder builder, Transform parent, Materials materials)
    {
        float canopyFrontZ = BackWallZ - 5f;
        float canopyBottom = 15.6f;
        float canopyTop = 16f;
        float xMin = HoodZoneStartX + 0.1f;
        float xMax = HoodZoneEndX - 0.1f;

        builder.AddSpan(parent, "Fixed_Canopy", new Vector3(xMin, canopyBottom, canopyFrontZ), new Vector3(xMax, canopyTop, BackWallZ), materials.Steel, true);
        builder.AddSpan(parent, "Fixed_Filter", new Vector3(xMin + 0.2f, canopyBottom - 0.02f, canopyFrontZ + 0.2f), new Vector3(xMax - 0.2f, canopyBottom, BackWallZ - 0.2f), materials.Shadow, false);
        builder.AddSpan(parent, "Fixed_Body", new Vector3(xMin + 0.2f, canopyTop, UpperFaceZ + 0.3f), new Vector3(xMax - 0.2f, HoodCabinetBottom, BackWallZ), materials.Steel, true);
    }

    private static byte[] CreateFallbackThumbnailPng()
    {
        Texture2D texture = new Texture2D(128, 128, TextureFormat.RGBA32, false) { name = Code };
        Color counter = new Color(0.96f, 0.96f, 0.94f, 1f);
        Color line = new Color(0.45f, 0.45f, 0.44f, 1f);
        Color steel = new Color(0.74f, 0.75f, 0.76f, 1f);
        Color glass = new Color(0.08f, 0.08f, 0.09f, 1f);

        FurnishGeneratorCommon.FillRect(texture, 0, 0, 128, 128, FurnishGeneratorCommon.ThumbnailBackground);
        FurnishGeneratorCommon.FillRect(texture, 6, 50, 116, 32, line);
        FurnishGeneratorCommon.FillRect(texture, 8, 52, 112, 28, counter);
        FurnishGeneratorCommon.FillRect(texture, 24, 56, 16, 20, glass);
        FurnishGeneratorCommon.FillRect(texture, 72, 58, 28, 16, steel);
        texture.Apply();

        byte[] png = texture.EncodeToPNG();
        Object.DestroyImmediate(texture);
        return png;
    }
}
#endif
