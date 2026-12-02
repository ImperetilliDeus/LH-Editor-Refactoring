#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

// U-shaped (Korean "ㄷ") kitchen open toward -X: the CT009 layout mirrored left to right, with a dark
// grey countertop. Parts are authored in CT009's handedness (side run against the -X wall) and every part
// position is mirrored across X at the end; boxes and cylinders are symmetric about their centre, so this
// gives an exact mirror image without negative scale. After mirroring: the back run (along X, against the
// +Z wall, facing -Z) carries a wide cooktop under a range hood that ends at its free end; the long side
// run (along Z, against the +X wall, facing -X) carries a drawer stack next to the corner and the sink; the
// front arm (along X at the -Z end, base cabinets only) faces the room (-Z) and closes the U.
// Root origin is the floor centre of the footprint. 1 unit = 100 mm.
public static class CT010UShapedKitchenPrefabGenerator
{
    private const string Code = "CT010";
    private const string PrefabPath = "Assets/Prefabs/Furniture/Models/Prefabs/Furnish/Kitchen/CT010.prefab";
    private const string MeshAssetPath = "Assets/Prefabs/Furniture/Models/Prefabs/Furnish/Kitchen/CT010_Meshes.asset";
    private const string ThumbnailPath = "Assets/Prefabs/Furniture/FurnitureCatalog_Thumbnails/CT010.png";
    private const string MaterialFolder = "Assets/Prefabs/Furniture/Models/Materials/Furnish/CT010";

    private const float BackRunLength = 14f;
    private const float SideRunLength = 30.5f;
    private const float FrontArmLength = 11f;
    private const float BackCounterDepth = 6f;
    private const float SideCounterDepth = 6.5f;
    private const float FrontArmDepth = 6f;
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

    private const float CooktopWidth = 5.8f;
    private const float CooktopDepth = 5.2f;
    private const float CooktopThickness = 0.06f;

    private const float SideDrawerStackLength = 4f;
    private const float SinkCenterFromBackWall = 16.4f;
    private const float SinkBowlLength = 6f;
    private const float SinkBowlWidth = 3.8f;
    private const float SinkBowlHeight = 2f;
    private const float SinkRimWidth = 0.25f;
    private const float SinkSheetThickness = 0.04f;

    private static readonly Vector3 ExpectedBoundsSize = new Vector3(BackRunLength, UpperTop, SideRunLength);
    private static readonly Vector3 ThumbnailViewDirection = new Vector3(-1f, 1.15f, -1.3f);

    private const float LeftWallX = -BackRunLength * 0.5f;
    private const float RightEndX = BackRunLength * 0.5f;
    private const float BackWallZ = SideRunLength * 0.5f;
    private const float FreeEndZ = -SideRunLength * 0.5f;
    private const float CarcassTopY = CounterHeight - CountertopThickness;
    private const float RightGableInnerX = RightEndX - PanelThickness;

    private const float BackCounterFrontZ = BackWallZ - BackCounterDepth;
    private const float BackDoorFaceZ = BackCounterFrontZ + CounterOverhang;
    private const float SideCounterFrontX = LeftWallX + SideCounterDepth;
    private const float SideDoorFaceX = SideCounterFrontX - CounterOverhang;

    private const float ArmEndX = LeftWallX + FrontArmLength;
    private const float ArmGableInnerX = ArmEndX - PanelThickness;
    private const float ArmInnerZ = FreeEndZ + FrontArmDepth;
    private const float ArmDoorFaceZ = FreeEndZ + CounterOverhang;

    private const float BackUpperFaceZ = BackWallZ - UpperDepth;
    private const float SideUpperFaceX = LeftWallX + UpperDepth;

    // The hood runs up to the free-end gable and the cooktop is centred under it.
    private const float HoodZoneEndX = RightGableInnerX;
    private const float HoodZoneStartX = HoodZoneEndX - HoodWidth;
    private const float CooktopCenterX = (HoodZoneStartX + HoodZoneEndX) * 0.5f;
    private const float CooktopCenterZ = BackWallZ - BackCounterDepth * 0.5f;
    private const float CooktopMinX = CooktopCenterX - CooktopWidth * 0.5f;
    private const float CooktopMaxX = CooktopCenterX + CooktopWidth * 0.5f;

    private const float SinkCenterX = LeftWallX + SideCounterDepth * 0.5f;
    private const float SinkCenterZ = BackWallZ - SinkCenterFromBackWall;
    private const float SinkHoleMinX = SinkCenterX - SinkBowlWidth * 0.5f;
    private const float SinkHoleMaxX = SinkCenterX + SinkBowlWidth * 0.5f;
    private const float SinkHoleMinZ = SinkCenterZ - SinkBowlLength * 0.5f;
    private const float SinkHoleMaxZ = SinkCenterZ + SinkBowlLength * 0.5f;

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

    [MenuItem("LH/Generate/CT010 U-Shaped Kitchen Prefab")]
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
            AddColliders(root);

            Transform visuals = FurnishGeneratorCommon.CreateGroup(root.transform, "Visuals");
            FurnishPartBuilder builder = new FurnishPartBuilder(Code, meshStore);
            AddBaseBackRun(builder, FurnishGeneratorCommon.CreateGroup(visuals, "BaseRun_Back"), materials);
            AddBaseSideRun(builder, FurnishGeneratorCommon.CreateGroup(visuals, "BaseRun_Side"), materials);
            AddBaseFrontArm(builder, FurnishGeneratorCommon.CreateGroup(visuals, "BaseRun_FrontArm"), materials);
            AddUpperBackRun(builder, FurnishGeneratorCommon.CreateGroup(visuals, "UpperRun_Back"), materials);
            AddUpperSideRun(builder, FurnishGeneratorCommon.CreateGroup(visuals, "UpperRun_Side"), materials);
            AddSink(builder, FurnishGeneratorCommon.CreateGroup(visuals, "Sink"), materials);
            AddCooktop(builder, FurnishGeneratorCommon.CreateGroup(visuals, "Cooktop"), materials);
            AddRangeHood(builder, FurnishGeneratorCommon.CreateGroup(visuals, "RangeHood"), materials);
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
        Debug.Log($"Generated {Code} U-shaped kitchen prefab: {PrefabPath} (bounds {measuredBounds.size})");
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
        Materials materials = new Materials
        {
            Carcass = FurnishGeneratorCommon.EnsureLitMaterial(MaterialFolder, "CT010_WarmWhite_Carcass", new Color(0.90f, 0.89f, 0.86f, 1f), 0f, 0.45f),
            Door = FurnishGeneratorCommon.EnsureLitMaterial(MaterialFolder, "CT010_GlossWhite_Door", new Color(0.96f, 0.96f, 0.94f, 1f), 0f, 0.7f),
            Countertop = FurnishGeneratorCommon.EnsureLitMaterial(MaterialFolder, "CT010_DarkGrey_Countertop", new Color(0.36f, 0.38f, 0.41f, 1f), 0f, 0.55f),
            Shadow = FurnishGeneratorCommon.EnsureLitMaterial(MaterialFolder, "CT010_RecessShadow", new Color(0.33f, 0.33f, 0.32f, 1f), 0f, 0.2f),
            Steel = FurnishGeneratorCommon.EnsureLitMaterial(MaterialFolder, "CT010_StainlessSteel", new Color(0.74f, 0.75f, 0.76f, 1f), 0.8f, 0.6f),
            Glass = FurnishGeneratorCommon.EnsureLitMaterial(MaterialFolder, "CT010_BlackGlass_Cooktop", new Color(0.04f, 0.04f, 0.045f, 1f), 0f, 0.9f),
            Marking = FurnishGeneratorCommon.EnsureLitMaterial(MaterialFolder, "CT010_Cooktop_Marking", new Color(0.36f, 0.36f, 0.38f, 1f), 0f, 0.5f),
        };
        materials.Fronts = new FurnishCabinetStyle(materials.Door, materials.Steel) { PanelThickness = PanelThickness };
        return materials;
    }

    private static void AddColliders(GameObject root)
    {
        // One box per arm so the open middle of the U does not block other furniture. The side box runs to
        // the front end because the side uppers continue above the front arm.
        FurnishGeneratorCommon.AddBoxCollider(root, new Vector3(LeftWallX, 0f, BackCounterFrontZ), new Vector3(RightEndX, UpperTop, BackWallZ));
        FurnishGeneratorCommon.AddBoxCollider(root, new Vector3(LeftWallX, 0f, FreeEndZ), new Vector3(SideCounterFrontX, UpperTop, BackCounterFrontZ));
        FurnishGeneratorCommon.AddBoxCollider(root, new Vector3(SideCounterFrontX, 0f, FreeEndZ), new Vector3(ArmEndX, CounterHeight, ArmInnerZ));
    }

    private static void AddBaseBackRun(FurnishPartBuilder builder, Transform parent, Materials materials)
    {
        FurnishRunFrame frame = new FurnishRunFrame(true, BackDoorFaceZ, -1f);
        float doorInnerZ = BackDoorFaceZ + PanelThickness;
        float backerInnerZ = doorInnerZ + BackerThickness;
        float sideDoorInnerX = SideDoorFaceX - PanelThickness;
        float handleY = CarcassTopY - 0.6f;

        builder.AddSpan(parent, "Fixed_Plinth", new Vector3(LeftWallX, 0f, doorInnerZ + ToeKickSetback), new Vector3(RightGableInnerX, ToeKickHeight, BackWallZ), materials.Shadow, false);
        builder.AddSpan(parent, "Fixed_Carcass_Bottom", new Vector3(LeftWallX, ToeKickHeight, backerInnerZ), new Vector3(RightGableInnerX, ToeKickHeight + PanelThickness, BackWallZ), materials.Carcass, true);
        builder.AddSpan(parent, "Fixed_Carcass_BackPanel", new Vector3(LeftWallX, ToeKickHeight, BackWallZ - PanelThickness), new Vector3(RightGableInnerX, CarcassTopY, BackWallZ), materials.Carcass, true);
        builder.AddSpan(parent, "Fixed_Carcass_RightGable", new Vector3(RightGableInnerX, 0f, BackDoorFaceZ), new Vector3(RightEndX, CarcassTopY, BackWallZ), materials.Carcass, true);
        builder.AddSpan(parent, "Stretch_FrontBacker", frame.Point(sideDoorInnerX - BackerThickness, ToeKickHeight, -PanelThickness - BackerThickness), frame.Point(RightGableInnerX, CarcassTopY, -PanelThickness), materials.Shadow, false);

        FurnishCabinetParts.AddDoors(builder, parent, "Repeat_BaseDoor_UnderCooktop", frame, materials.Fronts, sideDoorInnerX, RightGableInnerX, 2, ToeKickHeight, CarcassTopY, handleY);

        builder.AddSpan(parent, "Fixed_Countertop", new Vector3(LeftWallX, CarcassTopY, BackCounterFrontZ), new Vector3(RightEndX, CounterHeight, BackWallZ), materials.Countertop, true);
    }

    private static void AddBaseSideRun(FurnishPartBuilder builder, Transform parent, Materials materials)
    {
        FurnishRunFrame frame = new FurnishRunFrame(false, SideDoorFaceX, 1f);
        float doorInnerX = SideDoorFaceX - PanelThickness;
        float backerInnerX = doorInnerX - BackerThickness;
        float backDoorInnerZ = BackDoorFaceZ + PanelThickness;

        // The side run starts at the back panel of the front arm, so it needs no end gable of its own.
        builder.AddSpan(parent, "Fixed_Plinth", new Vector3(LeftWallX, 0f, ArmInnerZ), new Vector3(doorInnerX - ToeKickSetback, ToeKickHeight, backDoorInnerZ + ToeKickSetback), materials.Shadow, false);
        builder.AddSpan(parent, "Fixed_Carcass_Bottom", new Vector3(LeftWallX, ToeKickHeight, ArmInnerZ), new Vector3(backerInnerX, ToeKickHeight + PanelThickness, backDoorInnerZ + BackerThickness), materials.Carcass, true);
        builder.AddSpan(parent, "Fixed_Carcass_BackPanel", new Vector3(LeftWallX, ToeKickHeight, ArmInnerZ), new Vector3(LeftWallX + PanelThickness, CarcassTopY, backDoorInnerZ + BackerThickness), materials.Carcass, true);
        builder.AddSpan(parent, "Stretch_FrontBacker", frame.Point(ArmInnerZ, ToeKickHeight, -PanelThickness - BackerThickness), frame.Point(backDoorInnerZ, CarcassTopY, -PanelThickness), materials.Shadow, false);

        float drawerStackStartZ = BackDoorFaceZ - SideDrawerStackLength;
        FurnishCabinetParts.AddDoors(builder, parent, "Repeat_BaseDoor_Side", frame, materials.Fronts, ArmInnerZ, drawerStackStartZ, 4, ToeKickHeight, CarcassTopY, CarcassTopY - 0.6f);
        FurnishCabinetParts.AddDrawers(builder, parent, "Repeat_Drawer_SideCorner", frame, materials.Fronts, drawerStackStartZ, BackDoorFaceZ, 3, ToeKickHeight, CarcassTopY);

        // Countertop around the sink cut-out.
        builder.AddSpan(parent, "Fixed_Countertop_ArmSide", new Vector3(LeftWallX, CarcassTopY, ArmInnerZ), new Vector3(SideCounterFrontX, CounterHeight, SinkHoleMinZ), materials.Countertop, true);
        builder.AddSpan(parent, "Fixed_Countertop_CornerSide", new Vector3(LeftWallX, CarcassTopY, SinkHoleMaxZ), new Vector3(SideCounterFrontX, CounterHeight, BackCounterFrontZ), materials.Countertop, true);
        builder.AddSpan(parent, "Fixed_Countertop_SinkWall", new Vector3(LeftWallX, CarcassTopY, SinkHoleMinZ), new Vector3(SinkHoleMinX, CounterHeight, SinkHoleMaxZ), materials.Countertop, true);
        builder.AddSpan(parent, "Fixed_Countertop_SinkFront", new Vector3(SinkHoleMaxX, CarcassTopY, SinkHoleMinZ), new Vector3(SideCounterFrontX, CounterHeight, SinkHoleMaxZ), materials.Countertop, true);
    }

    private static void AddBaseFrontArm(FurnishPartBuilder builder, Transform parent, Materials materials)
    {
        // Doors face the room (-Z); the side toward the inside of the U is a closed back panel.
        FurnishRunFrame frame = new FurnishRunFrame(true, ArmDoorFaceZ, -1f);
        float doorInnerZ = ArmDoorFaceZ + PanelThickness;
        float backerInnerZ = doorInnerZ + BackerThickness;

        builder.AddSpan(parent, "Fixed_Plinth", new Vector3(LeftWallX, 0f, doorInnerZ + ToeKickSetback), new Vector3(ArmGableInnerX, ToeKickHeight, ArmInnerZ), materials.Shadow, false);
        builder.AddSpan(parent, "Fixed_Carcass_Bottom", new Vector3(LeftWallX, ToeKickHeight, backerInnerZ), new Vector3(ArmGableInnerX, ToeKickHeight + PanelThickness, ArmInnerZ), materials.Carcass, true);
        builder.AddSpan(parent, "Fixed_Carcass_BackPanel", new Vector3(LeftWallX, 0f, ArmInnerZ - PanelThickness), new Vector3(ArmGableInnerX, CarcassTopY, ArmInnerZ), materials.Carcass, true);
        builder.AddSpan(parent, "Fixed_Carcass_EndGable", new Vector3(ArmGableInnerX, 0f, ArmDoorFaceZ), new Vector3(ArmEndX, CarcassTopY, ArmInnerZ), materials.Carcass, true);
        builder.AddSpan(parent, "Stretch_FrontBacker", frame.Point(LeftWallX, ToeKickHeight, -PanelThickness - BackerThickness), frame.Point(ArmGableInnerX, CarcassTopY, -PanelThickness), materials.Shadow, false);

        FurnishCabinetParts.AddDoors(builder, parent, "Repeat_BaseDoor_FrontArm", frame, materials.Fronts, LeftWallX, ArmGableInnerX, 3, ToeKickHeight, CarcassTopY, CarcassTopY - 0.6f);

        builder.AddSpan(parent, "Fixed_Countertop", new Vector3(LeftWallX, CarcassTopY, FreeEndZ), new Vector3(ArmEndX, CounterHeight, ArmInnerZ), materials.Countertop, true);
    }

    private static void AddUpperBackRun(FurnishPartBuilder builder, Transform parent, Materials materials)
    {
        FurnishRunFrame frame = new FurnishRunFrame(true, BackUpperFaceZ, -1f);
        float doorInnerZ = BackUpperFaceZ + PanelThickness;
        float backerInnerZ = doorInnerZ + BackerThickness;
        float sideDoorInnerX = SideUpperFaceX - PanelThickness;
        float hoodSideLeftX = HoodZoneStartX - PanelThickness;

        builder.AddSpan(parent, "Fixed_Carcass_Top", new Vector3(LeftWallX, UpperTop - PanelThickness, backerInnerZ), new Vector3(RightGableInnerX, UpperTop, BackWallZ), materials.Carcass, true);
        builder.AddSpan(parent, "Fixed_Carcass_BackPanel", new Vector3(LeftWallX, UpperBottom, BackWallZ - PanelThickness), new Vector3(RightGableInnerX, UpperTop, BackWallZ), materials.Carcass, true);
        builder.AddSpan(parent, "Fixed_Carcass_RightGable", new Vector3(RightGableInnerX, UpperBottom, BackUpperFaceZ), new Vector3(RightEndX, UpperTop, BackWallZ), materials.Carcass, true);
        builder.AddSpan(parent, "Fixed_Carcass_Bottom_Corner", new Vector3(LeftWallX, UpperBottom, backerInnerZ), new Vector3(HoodZoneStartX, UpperBottom + PanelThickness, BackWallZ), materials.Carcass, true);
        builder.AddSpan(parent, "Fixed_Carcass_Bottom_AboveHood", new Vector3(HoodZoneStartX, HoodCabinetBottom, backerInnerZ), new Vector3(HoodZoneEndX, HoodCabinetBottom + PanelThickness, BackWallZ), materials.Carcass, true);
        builder.AddSpan(parent, "Fixed_Carcass_HoodSide", new Vector3(hoodSideLeftX, UpperBottom, BackUpperFaceZ), new Vector3(HoodZoneStartX, HoodCabinetBottom, BackWallZ), materials.Carcass, true);

        builder.AddSpan(parent, "Stretch_FrontBacker_Corner", frame.Point(sideDoorInnerX - BackerThickness, UpperBottom, -PanelThickness - BackerThickness), frame.Point(hoodSideLeftX, UpperTop, -PanelThickness), materials.Shadow, false);
        builder.AddSpan(parent, "Stretch_FrontBacker_AboveHood", frame.Point(hoodSideLeftX, HoodCabinetBottom, -PanelThickness - BackerThickness), frame.Point(RightGableInnerX, UpperTop, -PanelThickness), materials.Shadow, false);

        FurnishCabinetParts.AddDoors(builder, parent, "Repeat_UpperDoor_BackCorner", frame, materials.Fronts, sideDoorInnerX, hoodSideLeftX, 1, UpperBottom, UpperTop, null);
        FurnishCabinetParts.AddDoors(builder, parent, "Repeat_UpperDoor_AboveHood", frame, materials.Fronts, hoodSideLeftX, RightGableInnerX, 1, HoodCabinetBottom, UpperTop, null);
    }

    private static void AddUpperSideRun(FurnishPartBuilder builder, Transform parent, Materials materials)
    {
        FurnishRunFrame frame = new FurnishRunFrame(false, SideUpperFaceX, 1f);
        float doorInnerX = SideUpperFaceX - PanelThickness;
        float backerInnerX = doorInnerX - BackerThickness;
        float gableInnerZ = FreeEndZ + PanelThickness;
        float backDoorInnerZ = BackUpperFaceZ + PanelThickness;
        float runEndZ = backDoorInnerZ + BackerThickness;

        builder.AddSpan(parent, "Fixed_Carcass_EndGable", new Vector3(LeftWallX, UpperBottom, FreeEndZ), new Vector3(SideUpperFaceX, UpperTop, gableInnerZ), materials.Carcass, true);
        builder.AddSpan(parent, "Fixed_Carcass_BackPanel", new Vector3(LeftWallX, UpperBottom, gableInnerZ), new Vector3(LeftWallX + PanelThickness, UpperTop, runEndZ), materials.Carcass, true);
        builder.AddSpan(parent, "Fixed_Carcass_Top", new Vector3(LeftWallX, UpperTop - PanelThickness, gableInnerZ), new Vector3(backerInnerX, UpperTop, runEndZ), materials.Carcass, true);
        builder.AddSpan(parent, "Fixed_Carcass_Bottom", new Vector3(LeftWallX, UpperBottom, gableInnerZ), new Vector3(backerInnerX, UpperBottom + PanelThickness, runEndZ), materials.Carcass, true);
        builder.AddSpan(parent, "Stretch_FrontBacker", frame.Point(gableInnerZ, UpperBottom, -PanelThickness - BackerThickness), frame.Point(backDoorInnerZ, UpperTop, -PanelThickness), materials.Shadow, false);

        FurnishCabinetParts.AddDoors(builder, parent, "Repeat_UpperDoor_Side", frame, materials.Fronts, gableInnerZ, BackUpperFaceZ, 8, UpperBottom, UpperTop, null);
    }

    private static void AddSink(FurnishPartBuilder builder, Transform parent, Materials materials)
    {
        float bowlBottom = CounterHeight - SinkBowlHeight;
        float rimTop = CounterHeight + SinkSheetThickness;
        float t = SinkSheetThickness;

        builder.AddSpan(parent, "Fixed_Rim_Wall", new Vector3(SinkHoleMinX - SinkRimWidth, CounterHeight, SinkHoleMinZ - SinkRimWidth), new Vector3(SinkHoleMinX, rimTop, SinkHoleMaxZ + SinkRimWidth), materials.Steel, false);
        builder.AddSpan(parent, "Fixed_Rim_Front", new Vector3(SinkHoleMaxX, CounterHeight, SinkHoleMinZ - SinkRimWidth), new Vector3(SinkHoleMaxX + SinkRimWidth, rimTop, SinkHoleMaxZ + SinkRimWidth), materials.Steel, false);
        builder.AddSpan(parent, "Fixed_Rim_End", new Vector3(SinkHoleMinX, CounterHeight, SinkHoleMinZ - SinkRimWidth), new Vector3(SinkHoleMaxX, rimTop, SinkHoleMinZ), materials.Steel, false);
        builder.AddSpan(parent, "Fixed_Rim_Corner", new Vector3(SinkHoleMinX, CounterHeight, SinkHoleMaxZ), new Vector3(SinkHoleMaxX, rimTop, SinkHoleMaxZ + SinkRimWidth), materials.Steel, false);

        builder.AddSpan(parent, "Fixed_Bowl_Bottom", new Vector3(SinkHoleMinX, bowlBottom, SinkHoleMinZ), new Vector3(SinkHoleMaxX, bowlBottom + t, SinkHoleMaxZ), materials.Steel, false);
        builder.AddSpan(parent, "Fixed_Bowl_Wall", new Vector3(SinkHoleMinX, bowlBottom, SinkHoleMinZ), new Vector3(SinkHoleMinX + t, CounterHeight, SinkHoleMaxZ), materials.Steel, false);
        builder.AddSpan(parent, "Fixed_Bowl_Front", new Vector3(SinkHoleMaxX - t, bowlBottom, SinkHoleMinZ), new Vector3(SinkHoleMaxX, CounterHeight, SinkHoleMaxZ), materials.Steel, false);
        builder.AddSpan(parent, "Fixed_Bowl_End", new Vector3(SinkHoleMinX + t, bowlBottom, SinkHoleMinZ), new Vector3(SinkHoleMaxX - t, CounterHeight, SinkHoleMinZ + t), materials.Steel, false);
        builder.AddSpan(parent, "Fixed_Bowl_Corner", new Vector3(SinkHoleMinX + t, bowlBottom, SinkHoleMaxZ - t), new Vector3(SinkHoleMaxX - t, CounterHeight, SinkHoleMaxZ), materials.Steel, false);
        builder.AddCylinder(parent, "Fixed_Bowl_Drain", 0.35f, 0.01f, new Vector3(SinkCenterX, bowlBottom + t + 0.005f, SinkCenterZ), materials.Shadow, false);

        // Faucet stands between the bowl and the wall and reaches toward the room (+X).
        float faucetX = SinkHoleMinX - SinkRimWidth - 0.45f;
        float columnHeight = 2.6f;
        float spoutLength = 1.9f;
        builder.AddCylinder(parent, "Fixed_Faucet_Base", 0.28f, 0.3f, new Vector3(faucetX, CounterHeight + 0.15f, SinkCenterZ), materials.Steel, true);
        builder.AddCylinder(parent, "Fixed_Faucet_Column", 0.13f, columnHeight, new Vector3(faucetX, CounterHeight + columnHeight * 0.5f, SinkCenterZ), materials.Steel, true);
        builder.AddSpan(parent, "Fixed_Faucet_Spout", new Vector3(faucetX, CounterHeight + columnHeight - 0.2f, SinkCenterZ - 0.1f), new Vector3(faucetX + spoutLength, CounterHeight + columnHeight, SinkCenterZ + 0.1f), materials.Steel, true);
        builder.AddSpan(parent, "Fixed_Faucet_Lever", new Vector3(faucetX - 0.06f, CounterHeight + columnHeight - 0.6f, SinkCenterZ + 0.13f), new Vector3(faucetX + 0.06f, CounterHeight + columnHeight - 0.48f, SinkCenterZ + 0.8f), materials.Steel, true);
    }

    private static void AddCooktop(FurnishPartBuilder builder, Transform parent, Materials materials)
    {
        float top = CounterHeight + CooktopThickness;
        float frontZ = CooktopCenterZ - CooktopDepth * 0.5f;
        float zoneY = top + 0.005f;

        // Three-zone cooktop: two large rear zones and a smaller front-centre zone.
        builder.AddSpan(parent, "Fixed_GlassTop", new Vector3(CooktopMinX, CounterHeight, frontZ), new Vector3(CooktopMaxX, top, CooktopCenterZ + CooktopDepth * 0.5f), materials.Glass, true);
        builder.AddCylinder(parent, "Fixed_Zone_RearLeft", 1f, 0.01f, new Vector3(CooktopCenterX - 1.5f, zoneY, CooktopCenterZ + 0.9f), materials.Marking, false);
        builder.AddCylinder(parent, "Fixed_Zone_RearRight", 1f, 0.01f, new Vector3(CooktopCenterX + 1.5f, zoneY, CooktopCenterZ + 0.9f), materials.Marking, false);
        builder.AddCylinder(parent, "Fixed_Zone_Front", 0.7f, 0.01f, new Vector3(CooktopCenterX, zoneY, CooktopCenterZ - 1f), materials.Marking, false);
        builder.AddSpan(parent, "Fixed_ControlStrip", new Vector3(CooktopMinX + 0.6f, top, frontZ + 0.3f), new Vector3(CooktopMaxX - 0.6f, top + 0.01f, frontZ + 0.6f), materials.Marking, false);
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
        builder.AddSpan(parent, "Fixed_Body", new Vector3(xMin + 0.2f, canopyTop, BackUpperFaceZ + 0.3f), new Vector3(xMax - 0.2f, HoodCabinetBottom, BackWallZ), materials.Steel, true);
    }

    private static byte[] CreateFallbackThumbnailPng()
    {
        Texture2D texture = new Texture2D(128, 128, TextureFormat.RGBA32, false) { name = Code };
        Color counter = new Color(0.96f, 0.96f, 0.94f, 1f);
        Color line = new Color(0.45f, 0.45f, 0.44f, 1f);
        Color steel = new Color(0.74f, 0.75f, 0.76f, 1f);
        Color glass = new Color(0.08f, 0.08f, 0.09f, 1f);

        FurnishGeneratorCommon.FillRect(texture, 0, 0, 128, 128, FurnishGeneratorCommon.ThumbnailBackground);
        FurnishGeneratorCommon.FillRect(texture, 16, 84, 96, 30, line);
        FurnishGeneratorCommon.FillRect(texture, 80, 14, 32, 100, line);
        FurnishGeneratorCommon.FillRect(texture, 36, 14, 76, 30, line);
        FurnishGeneratorCommon.FillRect(texture, 18, 86, 92, 26, counter);
        FurnishGeneratorCommon.FillRect(texture, 82, 16, 28, 96, counter);
        FurnishGeneratorCommon.FillRect(texture, 38, 16, 72, 26, counter);
        FurnishGeneratorCommon.FillRect(texture, 30, 90, 26, 18, glass);
        FurnishGeneratorCommon.FillRect(texture, 88, 54, 18, 26, steel);
        texture.Apply();

        byte[] png = texture.EncodeToPNG();
        Object.DestroyImmediate(texture);
        return png;
    }
}
#endif
