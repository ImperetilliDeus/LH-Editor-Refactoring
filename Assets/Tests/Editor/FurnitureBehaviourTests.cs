using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using static TestReflection;

// Characterization tests: they pin what the furniture feature does today, including quirks.
public class FurnitureBehaviourTests
{
    private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    private readonly List<UnityEngine.Object> created = new List<UnityEngine.Object>();

    private static Type ItemType => GetAssemblyType("FurnitureCatalogItem");
    private static Type DefectType => GetAssemblyType("FurnitureDefectCatalogEntry");
    private static Type InstanceType => GetAssemblyType("FurnitureInstance");
    private static Type RoomType => GetAssemblyType("Room");
    private static Type PlacementType => GetAssemblyType("FurniturePlacementManager");
    private static Type PanelType => GetAssemblyType("FurnitureDefectPanelController");
    private static Type ServiceType => GetAssemblyType("LhDefectCodeService");
    private static Type LoaderType => GetAssemblyType("LhWorkStateLoader");

    [TearDown]
    public void TearDown()
    {
        for (int i = created.Count - 1; i >= 0; i--)
        {
            if (created[i] != null)
            {
                UnityEngine.Object.DestroyImmediate(created[i]);
            }
        }

        created.Clear();
    }

    // FurnitureInstance

    [Test]
    public void Instance_Initialize_UsesCatalogCodeAsExportCodeWhenExportCodeIsBlank()
    {
        Component instance = NewInstance(NewItem("chair", string.Empty, "native"), Vector3.zero);
        Assert.That(GetProp<string>(instance, "CatalogCode"), Is.EqualTo("chair"));
        Assert.That(GetProp<string>(instance, "ExportCode"), Is.EqualTo("chair"));
        Assert.That(GetProp<string>(instance, "NativeCode"), Is.EqualTo("native"));

        Component whitespace = NewInstance(NewItem("sofa", "   ", null), Vector3.zero);
        Assert.That(GetProp<string>(whitespace, "ExportCode"), Is.EqualTo("sofa"));
        Assert.That(GetProp<string>(whitespace, "NativeCode"), Is.EqualTo(string.Empty));
    }

    [Test]
    public void Instance_Initialize_KeepsExplicitExportCodeAndNullCodesBecomeEmpty()
    {
        Component explicitCode = NewInstance(NewItem("chair", "CHAIR_EXPORT", "n"), Vector3.zero);
        Assert.That(GetProp<string>(explicitCode, "CatalogCode"), Is.EqualTo("chair"));
        Assert.That(GetProp<string>(explicitCode, "ExportCode"), Is.EqualTo("CHAIR_EXPORT"));

        Component nullCodes = NewInstance(NewItem(null, null, null), Vector3.zero);
        Assert.That(GetProp<string>(nullCodes, "CatalogCode"), Is.EqualTo(string.Empty));
        Assert.That(GetProp<string>(nullCodes, "ExportCode"), Is.EqualTo(string.Empty));
    }

    [Test]
    public void Instance_Initialize_TakesFirstNonBlankLocationCodeAndSkipsNullDefects()
    {
        object item = NewItem("chair", string.Empty, string.Empty);
        IList defects = GetField<IList>(item, "defects");
        defects.Add(null);
        defects.Add(NewDefect(null, string.Empty, null));
        defects.Add(NewDefect("900", "3", "080"));
        defects.Add(NewDefect("900", "1", "081"));

        Component instance = NewInstance(item, Vector3.zero);

        Assert.That(GetProp<string>(instance, "FurnishLocationCode"), Is.EqualTo("3"));
        Assert.That(
            Dump(GetProp<IEnumerable>(instance, "ExportDefects")),
            Is.EqualTo("//;900/3/080;900/1/081"));
    }

    [Test]
    public void Instance_Initialize_NullDefectListLeavesEmptyDefectsAndLocation()
    {
        object item = NewItem("chair", string.Empty, string.Empty);
        SetField(item, "defects", null);

        Component instance = NewInstance(item, Vector3.zero);

        Assert.That(GetProp<IEnumerable>(instance, "ExportDefects"), Is.Empty);
        Assert.That(GetProp<string>(instance, "FurnishLocationCode"), Is.EqualTo(string.Empty));
    }

    [Test]
    public void Instance_Initialize_ReplacesPreviousDefectsAndLocation()
    {
        Component instance = NewInstance(NewItem("a", string.Empty, string.Empty, NewDefect("900", "2", "080")), Vector3.zero);
        Assert.That(GetProp<string>(instance, "FurnishLocationCode"), Is.EqualTo("2"));
        Invoke(instance, "SetFurnishLocationCode", "1");

        Invoke(instance, "Initialize", NewItem("b", string.Empty, string.Empty));

        Assert.That(GetProp<IEnumerable>(instance, "ExportDefects"), Is.Empty);
        Assert.That(GetProp<string>(instance, "FurnishLocationCode"), Is.EqualTo(string.Empty));
    }

    [Test]
    public void Instance_Initialize_CopiesPlacementDataAndResolvesScaleMultiplier()
    {
        object item = NewItem("a", string.Empty, string.Empty);
        SetField(item, "placementOffset", new Vector3(1f, 2f, 3f));
        SetField(item, "defaultEulerAngles", new Vector3(0f, 90f, 0f));
        SetField(item, "boundsSize", new Vector3(2f, 3f, 4f));
        SetField(item, "scaleMultiplier", 0f);

        Component instance = NewInstance(item, Vector3.zero);

        Assert.That(GetProp<Vector3>(instance, "PlacementOffset"), Is.EqualTo(new Vector3(1f, 2f, 3f)));
        Assert.That(GetProp<Vector3>(instance, "DefaultEulerAngles"), Is.EqualTo(new Vector3(0f, 90f, 0f)));
        Assert.That(GetProp<Vector3>(instance, "BoundsSize"), Is.EqualTo(new Vector3(2f, 3f, 4f)));
        Assert.That(GetProp<float>(instance, "CatalogScaleMultiplier"), Is.EqualTo(0.1f).Within(1e-4f));

        SetField(item, "scaleMultiplier", 0.5f);
        Invoke(instance, "Initialize", item);
        Assert.That(GetProp<float>(instance, "CatalogScaleMultiplier"), Is.EqualTo(0.5f).Within(1e-4f));
    }

    [Test]
    public void Instance_Initialize_NullItemChangesNothing()
    {
        Component instance = NewInstance(NewItem("chair", string.Empty, string.Empty), Vector3.zero);

        Invoke(instance, "Initialize", new object[] { null });

        Assert.That(GetProp<string>(instance, "CatalogCode"), Is.EqualTo("chair"));
    }

    [Test]
    public void Instance_SetExportDefects_CopiesNormalisesAndSkipsNullEntries()
    {
        Component instance = NewInstance(NewItem("chair", string.Empty, string.Empty), Vector3.zero);
        object source = NewDefect("900", "2", "080");
        IList list = NewTypedList(DefectType);
        list.Add(null);
        list.Add(source);
        list.Add(NewDefect(null, null, null));

        Invoke(instance, "SetExportDefects", list);
        SetField(source, "mtrlCd", "CHANGED");

        Assert.That(Dump(GetProp<IEnumerable>(instance, "ExportDefects")), Is.EqualTo("900/2/080;//"));

        Invoke(instance, "SetExportDefects", new object[] { null });
        Assert.That(GetProp<IEnumerable>(instance, "ExportDefects"), Is.Empty);
    }

    [Test]
    public void Instance_SetFurnishLocationCode_NullBecomesEmpty()
    {
        Component instance = NewInstance(NewItem("chair", string.Empty, string.Empty), Vector3.zero);
        Invoke(instance, "SetFurnishLocationCode", "2");
        Invoke(instance, "SetFurnishLocationCode", new object[] { null });

        Assert.That(GetProp<string>(instance, "FurnishLocationCode"), Is.EqualTo(string.Empty));
    }

    [Test]
    public void Instance_CalculateWorldBounds_WithoutRenderersUsesBoundsSizeTimesScaleOrUnitFallback()
    {
        object item = NewItem("chair", string.Empty, string.Empty);
        SetField(item, "boundsSize", new Vector3(2f, 1f, 1f));
        Component instance = NewInstance(item, new Vector3(1f, 0f, 1f));
        instance.transform.localScale = new Vector3(2f, 2f, 2f);

        Bounds bounds = (Bounds)Invoke(instance, "CalculateWorldBounds");

        Assert.That(bounds.center.x, Is.EqualTo(1f).Within(1e-4f));
        Assert.That(bounds.size.x, Is.EqualTo(4f).Within(1e-4f));
        Assert.That(bounds.size.y, Is.EqualTo(2f).Within(1e-4f));
        Assert.That(bounds.size.z, Is.EqualTo(2f).Within(1e-4f));

        SetField(instance, "boundsSize", Vector3.zero);
        Bounds fallback = (Bounds)Invoke(instance, "CalculateWorldBounds");
        Assert.That(fallback.size.x, Is.EqualTo(1f).Within(1e-4f));
        Assert.That(fallback.size.y, Is.EqualTo(1f).Within(1e-4f));
        Assert.That(fallback.size.z, Is.EqualTo(1f).Within(1e-4f));
    }

    // FurniturePlacementManager static helpers

    [Test]
    public void Placement_ApplyRoomCodeToDefects_ReplacesMaintenanceCodeAndKeepsLocationAndMaterial()
    {
        Component instance = NewInstance(
            NewItem("chair", string.Empty, string.Empty, NewDefect("900", "2", "080"), NewDefect("901", "1", "081")),
            Vector3.zero);
        Component room = NewRoom("Room", "905", Vector3.zero, SquareAt(0f, 4f));

        InvokeStatic(PlacementType, "ApplyRoomCodeToDefects", instance, room);

        Assert.That(Dump(GetProp<IEnumerable>(instance, "ExportDefects")), Is.EqualTo("905/2/080;905/1/081"));
    }

    [Test]
    public void Placement_ApplyRoomCodeToDefects_BlankRoomCodeOrNullRoomLeavesDefectsUnchanged()
    {
        Component instance = NewInstance(
            NewItem("chair", string.Empty, string.Empty, NewDefect("900", "2", "080")),
            Vector3.zero);
        Component blankCodeRoom = NewRoom("Room", string.Empty, Vector3.zero, SquareAt(0f, 4f));

        InvokeStatic(PlacementType, "ApplyRoomCodeToDefects", instance, blankCodeRoom);
        InvokeStatic(PlacementType, "ApplyRoomCodeToDefects", instance, null);

        Assert.That(Dump(GetProp<IEnumerable>(instance, "ExportDefects")), Is.EqualTo("900/2/080"));
    }

    [Test]
    public void Placement_ResolveLocationCode_ReturnsFirstNonBlankLocationOrEmpty()
    {
        AssertResolveLocationCode(PlacementType);
    }

    [Test]
    public void Placement_CopyDefects_ClearsTargetSkipsNullsNormalisesAndCopies()
    {
        object source = NewDefect("900", "2", "080");
        IList sourceList = NewTypedList(DefectType);
        sourceList.Add(null);
        sourceList.Add(source);
        sourceList.Add(NewDefect(null, null, null));
        IList target = NewTypedList(DefectType);
        target.Add(NewDefect("old", "old", "old"));

        InvokeStatic(PlacementType, "CopyDefects", sourceList, target);
        SetField(source, "locCd", "CHANGED");

        Assert.That(Dump(target), Is.EqualTo("900/2/080;//"));
        Assert.That(target[0], Is.Not.SameAs(source));

        InvokeStatic(PlacementType, "CopyDefects", null, target);
        Assert.That(target, Is.Empty);
    }

    [Test]
    public void Placement_ApplyCatalogScale_MultipliesLocalScaleByResolvedMultiplier()
    {
        Transform transform = Track(new GameObject("Scaled")).transform;
        transform.localScale = new Vector3(2f, 2f, 2f);
        object item = NewItem("chair", string.Empty, string.Empty);

        InvokeStatic(PlacementType, "ApplyCatalogScale", transform, item);
        Assert.That(transform.localScale.x, Is.EqualTo(0.2f).Within(1e-4f));

        transform.localScale = Vector3.one;
        SetField(item, "scaleMultiplier", 0f);
        InvokeStatic(PlacementType, "ApplyCatalogScale", transform, item);
        Assert.That(transform.localScale.y, Is.EqualTo(0.1f).Within(1e-4f));

        transform.localScale = Vector3.one;
        SetField(item, "scaleMultiplier", -3f);
        InvokeStatic(PlacementType, "ApplyCatalogScale", transform, item);
        Assert.That(transform.localScale.z, Is.EqualTo(0.1f).Within(1e-4f));

        transform.localScale = Vector3.one;
        SetField(item, "scaleMultiplier", 2.5f);
        InvokeStatic(PlacementType, "ApplyCatalogScale", transform, item);
        Assert.That(transform.localScale.x, Is.EqualTo(2.5f).Within(1e-4f));
    }

    [Test]
    public void Placement_ApplyCatalogScale_MultiplierOfOneLeavesScaleUntouched()
    {
        Transform transform = Track(new GameObject("Scaled")).transform;
        transform.localScale = new Vector3(3f, 4f, 5f);
        object item = NewItem("chair", string.Empty, string.Empty);
        SetField(item, "scaleMultiplier", 1f);

        InvokeStatic(PlacementType, "ApplyCatalogScale", transform, item);

        Assert.That(transform.localScale.x, Is.EqualTo(3f).Within(1e-4f));
        Assert.That(transform.localScale.y, Is.EqualTo(4f).Within(1e-4f));
        Assert.That(transform.localScale.z, Is.EqualTo(5f).Within(1e-4f));
    }

    // FurniturePlacementManager instance helpers

    [Test]
    public void Placement_CreateFurnitureInstance_ParentsScalesAndInitialisesAsUnplacedPreview()
    {
        Component manager = NewPlacementManager();
        Transform root = Track(new GameObject("FurnitureRootForTest")).transform;
        SetField(manager, "furnitureRoot", root);
        GameObject prefab = Track(new GameObject("ChairPrefab"));
        prefab.transform.localScale = new Vector3(2f, 2f, 2f);
        object item = NewItem("chair", "CHAIR_EXPORT", "native", NewDefect("900", "2", "080"));
        SetField(item, "prefab", prefab);
        SetField(item, "scaleMultiplier", 0.5f);

        Component instance = (Component)Invoke(manager, "CreateFurnitureInstance", item, string.Empty, null);

        Assert.That(instance.transform.parent, Is.SameAs(root));
        Assert.That(instance.gameObject.name, Is.EqualTo("ChairPrefab"));
        Assert.That(instance.transform.localScale.x, Is.EqualTo(1f).Within(1e-4f));
        Assert.That(GetProp<string>(instance, "ExportCode"), Is.EqualTo("CHAIR_EXPORT"));
        Assert.That(GetProp<bool>(instance, "IsPlaced"), Is.False);
        Assert.That(IsNull(GetProp<object>(instance, "CurrentRoom")), Is.True);
        Assert.That(GetProp<string>(instance, "FurnishLocationCode"), Is.EqualTo("2"));
        Assert.That(Dump(GetProp<IEnumerable>(instance, "ExportDefects")), Is.EqualTo("900/2/080"));
    }

    [Test]
    public void Placement_CreateFurnitureInstance_ExplicitLocationAndDefectsOverrideCatalogValues()
    {
        Component manager = NewPlacementManager();
        SetField(manager, "furnitureRoot", Track(new GameObject("FurnitureRootForTest")).transform);
        object item = NewItem("chair", string.Empty, string.Empty, NewDefect("900", "2", "080"));
        SetField(item, "prefab", Track(new GameObject("ChairPrefab")));
        IList defects = NewTypedList(DefectType);
        defects.Add(NewDefect("905", "1", "090"));

        Component instance = (Component)Invoke(manager, "CreateFurnitureInstance", item, "3", defects);

        Assert.That(GetProp<string>(instance, "FurnishLocationCode"), Is.EqualTo("3"));
        Assert.That(Dump(GetProp<IEnumerable>(instance, "ExportDefects")), Is.EqualTo("905/1/090"));
    }

    [Test]
    public void Placement_CreateFurnitureInstance_BlankLocationKeepsCatalogLocationAndEmptyDefectListClearsDefects()
    {
        Component manager = NewPlacementManager();
        SetField(manager, "furnitureRoot", Track(new GameObject("FurnitureRootForTest")).transform);
        object item = NewItem("chair", string.Empty, string.Empty, NewDefect("900", "2", "080"));
        SetField(item, "prefab", Track(new GameObject("ChairPrefab")));

        Component instance = (Component)Invoke(manager, "CreateFurnitureInstance", item, "  ", NewTypedList(DefectType));

        Assert.That(GetProp<string>(instance, "FurnishLocationCode"), Is.EqualTo("2"));
        Assert.That(GetProp<IEnumerable>(instance, "ExportDefects"), Is.Empty);
    }

    [Test]
    public void Placement_ResolveRoomAtPosition_TestsPointAgainstRoomOutlineIgnoringFloorLift()
    {
        Component manager = NewPlacementManager();
        Component room = NewRoom("Room", "900", new Vector3(10f, 0f, 0f), SquareAt(0f, 4f));
        AttachRoomManager(manager, room);

        Assert.That(Invoke(manager, "ResolveRoomAtPosition", new Vector3(2f, 0f, 2f)), Is.SameAs(room));
        Assert.That(Invoke(manager, "ResolveRoomAtPosition", new Vector3(12f, 0f, 2f)), Is.Null);
    }

    [Test]
    public void Placement_ResolveRoomAtPosition_ReturnsFirstContainingRoomSkippingNullsAndNeedsRoomManager()
    {
        Component manager = NewPlacementManager();
        Assert.That(Invoke(manager, "ResolveRoomAtPosition", new Vector3(2f, 0f, 2f)), Is.Null);

        Component first = NewRoom("First", "900", Vector3.zero, SquareAt(0f, 4f));
        Component second = NewRoom("Second", "901", Vector3.zero, SquareAt(0f, 4f));
        Component roomManager = AttachRoomManager(manager, first, second);
        GetField<IList>(roomManager, "allRooms").Insert(0, null);

        Assert.That(Invoke(manager, "ResolveRoomAtPosition", new Vector3(2f, 0f, 2f)), Is.SameAs(first));
    }

    [Test]
    public void Placement_ResolveFurnitureRoom_AcceptsWholeFootprintOrPivotInsideTheOutline()
    {
        Component manager = NewPlacementManager();
        Component room = NewRoom("Room", "900", new Vector3(10f, 0f, 0f), SquareAt(0f, 4f));
        AttachRoomManager(manager, room);
        object item = NewItem("a", string.Empty, string.Empty);
        SetField(item, "boundsSize", Vector3.one);

        Assert.That(Invoke(manager, "ResolveFurnitureRoom", NewInstance(item, new Vector3(2f, 0f, 2f))), Is.SameAs(room));
        Assert.That(Invoke(manager, "ResolveFurnitureRoom", NewInstance(item, new Vector3(3.8f, 0f, 2f))), Is.SameAs(room), "pivot inside, footprint sticking out");
        Assert.That(Invoke(manager, "ResolveFurnitureRoom", NewInstance(item, new Vector3(12f, 0f, 2f))), Is.Null);
    }

    [Test]
    public void Placement_Commit_UsesTheSharedRuleAndFallsBackToThePreviewRoom()
    {
        Component manager = NewPlacementManager();
        Component room = NewRoom("Room", "900", Vector3.zero, SquareAt(0f, 4f));
        Component previewRoom = NewRoom("Preview", "901", Vector3.zero, SquareAt(20f, 24f));
        AttachRoomManager(manager, room, previewRoom);
        object item = NewItem("a", string.Empty, string.Empty);
        SetField(item, "boundsSize", Vector3.one);

        Component edge = NewInstance(item, new Vector3(3.8f, 0f, 2f));
        CommitPlacement(manager, edge, previewRoom);
        Assert.That(GetProp<object>(edge, "CurrentRoom"), Is.SameAs(room), "the pivot is inside Room, so the shared rule picks it");

        Component outside = NewInstance(item, new Vector3(9f, 0f, 9f));
        CommitPlacement(manager, outside, previewRoom);
        Assert.That(GetProp<object>(outside, "CurrentRoom"), Is.SameAs(previewRoom), "outside every room the preview's room is kept");
    }

    [Test]
    public void Placement_ResolvePlacementRoom_FallsBackToBoundsRoomWhenPointerRoomIsMissing()
    {
        Component manager = NewPlacementManager();
        Component room = NewRoom("Room", "900", Vector3.zero, SquareAt(0f, 4f));
        Bounds bounds = new Bounds(Vector3.zero, Vector3.one);

        Assert.That(Invoke(manager, "ResolvePlacementRoom", bounds, null, room), Is.SameAs(room));
        Assert.That(Invoke(manager, "ResolvePlacementRoom", bounds, null, null), Is.Null);
    }

    [Test]
    public void Placement_IsNonBlockingPlacementLabel_RoomTypeLabelNamesAreAlwaysNonBlocking()
    {
        Component manager = NewPlacementManager();

        Assert.That((bool)Invoke(manager, "IsNonBlockingPlacementLabel", Track(new GameObject("RoomTypeLabel"))), Is.True);
        Assert.That((bool)Invoke(manager, "IsNonBlockingPlacementLabel", Track(new GameObject("RoomTypeLabel(Clone)"))), Is.True);
    }

    [Test]
    public void Placement_IsNonBlockingPlacementLabel_RequiresTextGraphicAndLabelInName()
    {
        Component manager = NewPlacementManager();
        GameObject captionText = Track(new GameObject("Caption"));
        captionText.AddComponent<Text>();
        GameObject labelWithoutText = Track(new GameObject("Label"));
        GameObject labelText = Track(new GameObject("fooLABELbar"));
        labelText.AddComponent<Text>();

        Assert.That((bool)Invoke(manager, "IsNonBlockingPlacementLabel", captionText), Is.False);
        Assert.That((bool)Invoke(manager, "IsNonBlockingPlacementLabel", labelWithoutText), Is.False);
        Assert.That((bool)Invoke(manager, "IsNonBlockingPlacementLabel", labelText), Is.True);
    }

    // Room membership: placement, save, load and export share one rule on the room outline

    [Test]
    public void RoomMembership_PlacementAndResolverUseTheSameOutline()
    {
        Component manager = NewPlacementManager();
        Component room = NewRoom("Room", "900", new Vector3(10f, 0f, 0f), SquareAt(0f, 4f));
        AttachRoomManager(manager, room);
        IList rooms = NewTypedList(RoomType);
        rooms.Add(room);

        object item = NewItem("a", string.Empty, string.Empty);
        SetField(item, "boundsSize", Vector3.one * 0.5f);
        Component shifted = NewInstance(item, new Vector3(12f, 0f, 2f));
        Component inside = NewInstance(item, new Vector3(2f, 0f, 2f));

        Assert.That(Invoke(manager, "ResolveFurnitureRoom", inside), Is.SameAs(room));
        Assert.That(Invoke(manager, "ResolveFurnitureRoom", shifted), Is.Null);
        Assert.That(InvokeStatic(GetAssemblyType("FurnitureRoomResolver"), "Resolve", inside, rooms), Is.SameAs(room));
        Assert.That(InvokeStatic(GetAssemblyType("FurnitureRoomResolver"), "Resolve", shifted, rooms), Is.Null);
    }

    [Test]
    public void RoomMembership_PlacementAcceptsPivotInsideLikeTheResolver()
    {
        Component manager = NewPlacementManager();
        Component room = NewRoom("Room", "900", Vector3.zero, SquareAt(0f, 4f));
        AttachRoomManager(manager, room);
        IList rooms = NewTypedList(RoomType);
        rooms.Add(room);
        object item = NewItem("a", string.Empty, string.Empty);
        SetField(item, "boundsSize", Vector3.one * 2f);
        Component nearEdge = NewInstance(item, new Vector3(3.5f, 0f, 2f));

        Assert.That(Invoke(manager, "ResolveFurnitureRoom", nearEdge), Is.SameAs(room));
        Assert.That(InvokeStatic(GetAssemblyType("FurnitureRoomResolver"), "Resolve", nearEdge, rooms), Is.SameAs(room));
    }

    [Test]
    public void FurnitureRoomResolver_Resolve_ReturnsNullOutsideEveryRoomAndForMissingInputs()
    {
        Type resolver = GetAssemblyType("FurnitureRoomResolver");
        Component room = NewRoom("Room", "900", Vector3.zero, SquareAt(0f, 4f));
        IList rooms = NewTypedList(RoomType);
        rooms.Add(room);
        Component outside = NewInstance(NewItem("a", string.Empty, string.Empty), new Vector3(9f, 0f, 9f));

        Assert.That(InvokeStatic(resolver, "Resolve", outside, rooms), Is.Null);
        Assert.That(InvokeStatic(resolver, "Resolve", null, rooms), Is.Null);
        Assert.That(InvokeStatic(resolver, "Resolve", outside, null), Is.Null);
        Assert.That(InvokeStatic(resolver, "Resolve", outside, NewTypedList(RoomType)), Is.Null);
    }

    [Test]
    public void FurnitureRoomResolver_Resolve_KeepsCurrentRoomWhileInsideOtherwiseTakesFirstContainingRoom()
    {
        Type resolver = GetAssemblyType("FurnitureRoomResolver");
        Component first = NewRoom("First", "900", Vector3.zero, SquareAt(0f, 4f));
        Component second = NewRoom("Second", "901", Vector3.zero, SquareAt(0f, 4f));
        Component far = NewRoom("Far", "902", Vector3.zero, SquareAt(20f, 24f));
        IList rooms = NewTypedList(RoomType);
        rooms.Add(first);
        rooms.Add(second);
        rooms.Add(far);
        object item = NewItem("a", string.Empty, string.Empty);
        SetField(item, "boundsSize", Vector3.one * 0.5f);
        Component instance = NewInstance(item, new Vector3(2f, 0f, 2f));

        Invoke(instance, "SetCurrentRoom", second);
        Assert.That(InvokeStatic(resolver, "Resolve", instance, rooms), Is.SameAs(second));

        Invoke(instance, "SetCurrentRoom", far);
        Assert.That(InvokeStatic(resolver, "Resolve", instance, rooms), Is.SameAs(first));
    }

    [Test]
    public void FurnitureRoomResolver_IsFurnitureInsideRoom_FalseForNullRoomOrRoomWithoutPolygon()
    {
        Type resolver = GetAssemblyType("FurnitureRoomResolver");
        Component emptyRoom = Track(new GameObject("Empty")).AddComponent(RoomType);
        Bounds bounds = new Bounds(Vector3.zero, Vector3.one);

        Assert.That((bool)InvokeStatic(resolver, "IsFurnitureInsideRoom", null, bounds, Vector3.zero), Is.False);
        Assert.That((bool)InvokeStatic(resolver, "IsFurnitureInsideRoom", emptyRoom, bounds, Vector3.zero), Is.False);
    }

    [Test]
    public void RoomMembership_SavedRoomResolverIgnoresPlacementOffsetAndTestsPointOnly()
    {
        Type utility = GetAssemblyType("LhWorkStateRoomUtility");
        object room = NewRoomDto("Room", "900", SquareAt(0f, 4f));
        SetField(room, "placementOffset", ToDto(new Vector3(10f, 0f, 0f)));
        IList rooms = NewTypedList(GetAssemblyType("LhWorkRoomDto"));
        rooms.Add(room);

        Assert.That(InvokeStatic(utility, "ResolveFurnitureRoomDto", new Vector3(2f, 0f, 2f), string.Empty, rooms), Is.SameAs(room));
        Assert.That(InvokeStatic(utility, "ResolveFurnitureRoomDto", new Vector3(12f, 0f, 2f), string.Empty, rooms), Is.Null);
        Assert.That(InvokeStatic(utility, "ResolveFurnitureRoomDto", new Vector3(3.9f, 0f, 2f), null, rooms), Is.SameAs(room));
    }

    [Test]
    public void RoomMembership_SavedRoomResolverPrefersNamedRoomWhileItContainsPoint()
    {
        Type utility = GetAssemblyType("LhWorkStateRoomUtility");
        object first = NewRoomDto("First", "900", SquareAt(0f, 4f));
        object second = NewRoomDto("Second", "901", SquareAt(0f, 4f));
        object far = NewRoomDto("Far", "902", SquareAt(20f, 24f));
        IList rooms = NewTypedList(GetAssemblyType("LhWorkRoomDto"));
        rooms.Add(null);
        rooms.Add(first);
        rooms.Add(second);
        rooms.Add(far);
        Vector3 point = new Vector3(2f, 0f, 2f);

        Assert.That(InvokeStatic(utility, "ResolveFurnitureRoomDto", point, "Second", rooms), Is.SameAs(second));
        Assert.That(InvokeStatic(utility, "ResolveFurnitureRoomDto", point, "Far", rooms), Is.SameAs(first));
        Assert.That(InvokeStatic(utility, "ResolveFurnitureRoomDto", point, "Missing", rooms), Is.SameAs(first));
        Assert.That(InvokeStatic(utility, "ResolveFurnitureRoomDto", point, string.Empty, rooms), Is.SameAs(first));
    }

    // FurnitureDefectPanelController

    [Test]
    public void Panel_FixedLocationOptions_AreWallCeilingFloorInThatOrder()
    {
        FieldInfo field = PanelType.GetField("FixedLocationOptions", AnyStatic);
        Assert.That(field, Is.Not.Null);
        IList options = (IList)field.GetValue(null);

        Assert.That(options.Count, Is.EqualTo(3));
        Assert.That(GetField<string>(options[0], "code"), Is.EqualTo("2"));
        Assert.That(GetField<string>(options[1], "code"), Is.EqualTo("1"));
        Assert.That(GetField<string>(options[2], "code"), Is.EqualTo("3"));
    }

    [Test]
    public void Panel_SetDefect_SelectedRemovesEverySameLocationAndMaterialThenAppendsNormalisedCopy()
    {
        IList defects = NewTypedList(DefectType);
        defects.Add(NewDefect("900", "2", "080"));
        defects.Add(NewDefect("901", "1", "080"));
        defects.Add(null);
        defects.Add(NewDefect("902", "2", "080"));
        defects.Add(NewDefect("903", "2", "081"));
        object entry = NewDefect(null, "2", "080");

        InvokeStatic(PanelType, "SetDefect", defects, entry, true);

        Assert.That(Dump(defects), Is.EqualTo("901/1/080;<null>;903/2/081;/2/080"));
        Assert.That(defects[defects.Count - 1], Is.Not.SameAs(entry));
    }

    [Test]
    public void Panel_SetDefect_UnselectedOnlyRemovesAndNullArgumentsAreIgnored()
    {
        IList defects = NewTypedList(DefectType);
        defects.Add(NewDefect("900", "2", "080"));
        defects.Add(NewDefect("900", "2", "081"));

        InvokeStatic(PanelType, "SetDefect", defects, NewDefect("905", "2", "080"), false);
        Assert.That(Dump(defects), Is.EqualTo("900/2/081"));

        InvokeStatic(PanelType, "SetDefect", defects, null, true);
        InvokeStatic(PanelType, "SetDefect", null, NewDefect("905", "2", "080"), true);
        Assert.That(Dump(defects), Is.EqualTo("900/2/081"));
    }

    [Test]
    public void Panel_CloneDefects_SkipsNullsNormalisesAndCopies()
    {
        object source = NewDefect("900", "2", null);
        IList list = NewTypedList(DefectType);
        list.Add(null);
        list.Add(source);

        IList clone = (IList)InvokeStatic(PanelType, "CloneDefects", list);

        Assert.That(Dump(clone), Is.EqualTo("900/2/"));
        Assert.That(clone[0], Is.Not.SameAs(source));
        Assert.That(((IList)InvokeStatic(PanelType, "CloneDefects", new object[] { null })), Is.Empty);
    }

    [Test]
    public void Panel_MatchesDefect_ComparesLocationAndMaterialOnly()
    {
        object material = NewMaterial("905", "Bath", "2", "Wall", "080", "Tile");

        Assert.That((bool)InvokeStatic(PanelType, "MatchesDefect", NewDefect("999", "2", "080"), material), Is.True);
        Assert.That((bool)InvokeStatic(PanelType, "MatchesDefect", NewDefect("905", "1", "080"), material), Is.False);
        Assert.That((bool)InvokeStatic(PanelType, "MatchesDefect", NewDefect("905", "2", "081"), material), Is.False);
        Assert.That((bool)InvokeStatic(PanelType, "MatchesDefect", null, material), Is.False);
        Assert.That((bool)InvokeStatic(PanelType, "MatchesDefect", NewDefect("905", "2", "080"), null), Is.False);
    }

    [Test]
    public void Panel_ResolveLocationCode_ReturnsFirstNonBlankLocationOrEmpty()
    {
        AssertResolveLocationCode(PanelType);
    }

    [Test]
    public void Panel_GetItemKey_FallsBackFromCodeToExportToNativeToDisplayNameToPrefabName()
    {
        object item = NewItem("code", "export", "native");
        Assert.That(InvokeStatic(PanelType, "GetItemKey", item), Is.EqualTo("code"));

        SetField(item, "code", "  ");
        Assert.That(InvokeStatic(PanelType, "GetItemKey", item), Is.EqualTo("export"));

        SetField(item, "exportCode", null);
        Assert.That(InvokeStatic(PanelType, "GetItemKey", item), Is.EqualTo("native"));

        SetField(item, "nativeCode", string.Empty);
        SetField(item, "displayName", "Display");
        Assert.That(InvokeStatic(PanelType, "GetItemKey", item), Is.EqualTo("Display"));

        SetField(item, "prefab", Track(new GameObject("PrefabName")));
        Assert.That(InvokeStatic(PanelType, "GetItemKey", item), Is.EqualTo("Display"), "the display name comes before the prefab name");

        SetField(item, "displayName", "  ");
        Assert.That(InvokeStatic(PanelType, "GetItemKey", item), Is.EqualTo("PrefabName"));

        SetField(item, "prefab", null);
        SetField(item, "displayName", null);
        Assert.That(InvokeStatic(PanelType, "GetItemKey", item), Is.EqualTo(string.Empty));
        Assert.That(InvokeStatic(PanelType, "GetItemKey", new object[] { null }), Is.EqualTo(string.Empty));
    }

    [Test]
    public void Panel_FindLocationIndex_MapsCodesToFixedOptionOrder()
    {
        Component panel = NewPanel(out _);

        Assert.That(Invoke(panel, "FindLocationIndex", "2"), Is.EqualTo(0));
        Assert.That(Invoke(panel, "FindLocationIndex", "1"), Is.EqualTo(1));
        Assert.That(Invoke(panel, "FindLocationIndex", "3"), Is.EqualTo(2));
        Assert.That(Invoke(panel, "FindLocationIndex", "9"), Is.EqualTo(-1));
        Assert.That(Invoke(panel, "FindLocationIndex", "  "), Is.EqualTo(-1));
        Assert.That(Invoke(panel, "FindLocationIndex", new object[] { null }), Is.EqualTo(-1));
    }

    [Test]
    public void Panel_BuildDefectKey_PrefixesSelectedLocationCode()
    {
        Component withoutDropdown = Track(new GameObject("PanelWithoutDropdown")).AddComponent(PanelType);
        Assert.That(Invoke(withoutDropdown, "BuildDefectKey", "080"), Is.EqualTo("|080"));

        Component panel = NewPanel(out Dropdown dropdown);
        Assert.That(Invoke(panel, "BuildDefectKey", "080"), Is.EqualTo("2|080"));
        Assert.That(Invoke(panel, "BuildDefectKey", new object[] { null }), Is.EqualTo("2|"));

        dropdown.SetValueWithoutNotify(2);
        Assert.That(Invoke(panel, "BuildDefectKey", "080"), Is.EqualTo("3|080"));
    }

    [Test]
    public void Panel_RefreshDefectToggles_ListsOneToggleForEachMaterialAtSelectedLocationWithSelectionState()
    {
        Component panel = NewPanel(out _);
        object item = NewItem("chair", string.Empty, string.Empty, NewDefect("900", "2", "080"));
        SetField(panel, "selectedItem", item);
        Invoke(panel, "EnsureItemDefaults", item);

        GameObject container = Track(new GameObject("Container"));
        Toggle template = Track(new GameObject("Template")).AddComponent<Toggle>();
        SetField(panel, "defectToggleContainer", container.transform);
        SetField(panel, "defectToggleTemplate", template);

        object codes = NewMaterialList(
            NewMaterial("900", "Bath", "2", "Wall", "080", "Tile"),
            NewMaterial("900", "Bath", "2", "Wall", "090", "Paint"),
            NewMaterial("901", "Other", "2", "Wall", "080", "Tile again"),
            NewMaterial("900", "Bath", "1", "Ceiling", "100", "Ceiling item"),
            NewMaterial("900", "Bath", "2", "Wall", "  ", "Blank material"),
            null);
        Component service = Track(new GameObject("DefectService")).AddComponent(ServiceType);
        SetField(service, "loadedCodes", codes);
        SetField(panel, "defectCodeService", service);

        Invoke(panel, "RefreshDefectToggles");

        Assert.That(container.transform.childCount, Is.EqualTo(2));
        Toggle tile = container.transform.GetChild(0).GetComponent<Toggle>();
        Toggle paint = container.transform.GetChild(1).GetComponent<Toggle>();
        Assert.That(tile.gameObject.name, Is.EqualTo("DefectToggle_080"));
        Assert.That(paint.gameObject.name, Is.EqualTo("DefectToggle_090"));
        Assert.That(tile.isOn, Is.True);
        Assert.That(paint.isOn, Is.False);
        HashSet<string> keys = GetField<HashSet<string>>(panel, "visibleDefectKeys");
        Assert.That(keys, Is.EquivalentTo(new[] { "2|080", "2|090" }));
    }

    [Test]
    public void Panel_HandleDefectToggleChanged_SelectedItemUpdatesCachedDefectsAndLocation()
    {
        Component panel = NewPanel(out _);
        object item = NewItem("chair", string.Empty, string.Empty, NewDefect("900", "2", "080"));
        SetField(panel, "selectedItem", item);
        Invoke(panel, "EnsureItemDefaults", item);
        IDictionary cache = GetField<IDictionary>(panel, "selectedDefectsByItemKey");
        IDictionary locations = GetField<IDictionary>(panel, "selectedLocationByItemKey");

        Invoke(panel, "HandleDefectToggleChanged", NewMaterial("905", "Bath", "2", "Wall", "081", "Paint"), true);
        Assert.That(Dump((IEnumerable)cache["chair"]), Is.EqualTo("900/2/080;905/2/081"));
        Assert.That(locations["chair"], Is.EqualTo("2"));

        Invoke(panel, "HandleDefectToggleChanged", NewMaterial("905", "Bath", "2", "Wall", "080", "Tile"), false);
        Assert.That(Dump((IEnumerable)cache["chair"]), Is.EqualTo("905/2/081"));
    }

    [Test]
    public void Panel_HandleDefectToggleChanged_BlankMaterialLocationFallsBackToSelectedLocation()
    {
        Component panel = NewPanel(out _);
        object item = NewItem("chair", string.Empty, string.Empty, NewDefect("900", "2", "080"));
        SetField(panel, "selectedItem", item);
        Invoke(panel, "EnsureItemDefaults", item);

        Invoke(panel, "HandleDefectToggleChanged", NewMaterial("905", "Bath", string.Empty, string.Empty, "080", "Tile"), true);

        IDictionary cache = GetField<IDictionary>(panel, "selectedDefectsByItemKey");
        Assert.That(Dump((IEnumerable)cache["chair"]), Is.EqualTo("905/2/080"));
    }

    [Test]
    public void Panel_HandleDefectToggleChanged_SelectedFurnitureTakesRoomCodeAndSelectedLocation()
    {
        Component panel = NewPanel(out _);
        Component furniture = NewInstance(
            NewItem("chair", string.Empty, string.Empty, NewDefect("900", "1", "080")),
            Vector3.zero);
        Invoke(furniture, "SetCurrentRoom", NewRoom("Room", "905", Vector3.zero, SquareAt(0f, 4f)));
        SetField(panel, "selectedFurniture", furniture);

        Invoke(panel, "HandleDefectToggleChanged", NewMaterial("777", "Other", "2", "Wall", "081", "Paint"), true);

        Assert.That(Dump(GetProp<IEnumerable>(furniture, "ExportDefects")), Is.EqualTo("900/1/080;905/2/081"));
        Assert.That(GetProp<string>(furniture, "FurnishLocationCode"), Is.EqualTo("2"));
    }

    [Test]
    public void Panel_HandleDefectToggleChanged_WithoutLocationDropdownKeepsTheFurnitureLocation()
    {
        Component panel = NewPanel(out _);
        SetField(panel, "legacyLocationDropdown", null);
        Component furniture = NewInstance(
            NewItem("chair", string.Empty, string.Empty, NewDefect("900", "1", "080")),
            Vector3.zero);
        SetField(panel, "selectedFurniture", furniture);

        Invoke(panel, "HandleDefectToggleChanged", NewMaterial("777", "Other", string.Empty, string.Empty, "081", "Paint"), true);

        Assert.That(GetProp<string>(furniture, "FurnishLocationCode"), Is.EqualTo("1"));
        Assert.That(Dump(GetProp<IEnumerable>(furniture, "ExportDefects")), Is.EqualTo("900/1/080;777/1/081"));
    }

    [Test]
    public void Panel_HandleDefectToggleChanged_WithoutLocationDropdownKeepsTheCatalogItemLocation()
    {
        Component panel = NewPanel(out _);
        SetField(panel, "legacyLocationDropdown", null);
        object item = NewItem("chair", string.Empty, string.Empty);
        SetField(panel, "selectedItem", item);
        GetField<IDictionary>(panel, "selectedLocationByItemKey")["chair"] = "3";

        Invoke(panel, "HandleDefectToggleChanged", NewMaterial("777", "Other", string.Empty, string.Empty, "081", "Paint"), true);

        Assert.That(GetField<IDictionary>(panel, "selectedLocationByItemKey")["chair"], Is.EqualTo("3"));
        Assert.That(Dump((IEnumerable)GetField<IDictionary>(panel, "selectedDefectsByItemKey")["chair"]), Is.EqualTo("777/3/081"));
    }

    [Test]
    public void Panel_HandleDefectToggleChanged_SelectedFurnitureWithoutRoomKeepsMaterialMaintenanceCode()
    {
        Component panel = NewPanel(out _);
        Component furniture = NewInstance(NewItem("chair", string.Empty, string.Empty), Vector3.zero);
        SetField(panel, "selectedFurniture", furniture);

        Invoke(panel, "HandleDefectToggleChanged", NewMaterial("777", "Other", "2", "Wall", "081", "Paint"), true);

        Assert.That(Dump(GetProp<IEnumerable>(furniture, "ExportDefects")), Is.EqualTo("777/2/081"));
    }

    // LhDefectCodeService and models

    [Test]
    public void DefectCodeService_NormalizeDefectCodeJson_WrapsArrayInputAfterTrimming()
    {
        string result = (string)InvokeStatic(ServiceType, "NormalizeDefectCodeJson", "  [ {\"a\":1} ]  ");

        Assert.That(result, Is.EqualTo("{\"mtrlList\":[ {\"a\":1} ]}"));
    }

    [Test]
    public void DefectCodeService_NormalizeDefectCodeJson_ReturnsObjectWithMtrlListOrWithoutResultDataUnchanged()
    {
        Assert.That(
            InvokeStatic(ServiceType, "NormalizeDefectCodeJson", " {\"mtrlList\":[]} "),
            Is.EqualTo("{\"mtrlList\":[]}"));
        Assert.That(
            InvokeStatic(ServiceType, "NormalizeDefectCodeJson", "{\"foo\":1}"),
            Is.EqualTo("{\"foo\":1}"));
        Assert.That(
            InvokeStatic(ServiceType, "NormalizeDefectCodeJson", "{\"body\":{\"resultData\":\"  \"}}"),
            Is.EqualTo("{\"body\":{\"resultData\":\"  \"}}"));
    }

    [Test]
    public void DefectCodeService_NormalizeDefectCodeJson_UnwrapsEscapedResultDataString()
    {
        string plain = "{\"head\":{\"result_code\":\"0\"},\"body\":{\"resultData\":"
            + JsonString("[{\"mblSpceCd\":\"900\"}]") + "}}";
        string quoted = "{\"body\":{\"resultData\":"
            + JsonString(@"""[{\""mblSpceCd\"":\""900\""}]""") + "}}";

        Assert.That(
            InvokeStatic(ServiceType, "NormalizeDefectCodeJson", plain),
            Is.EqualTo("{\"mtrlList\":[{\"mblSpceCd\":\"900\"}]}"));
        Assert.That(
            InvokeStatic(ServiceType, "NormalizeDefectCodeJson", quoted),
            Is.EqualTo("{\"mtrlList\":[{\"mblSpceCd\":\"900\"}]}"));
    }

    [Test]
    public void DefectCodeService_TryParseDefectCodes_KeepsEscapedCharactersInNames()
    {
        // A name holding a quote, a backslash and an escaped Hangul syllable (U+D55C).
        string array = "[{\"mblSpceCd\":\"900\",\"mblMtrlCdNm\":\"A\\\"B\\\\C\\uD55C\"}]";
        string once = "{\"body\":{\"resultData\":" + JsonString(array) + "}}";
        string twice = "{\"body\":{\"resultData\":" + JsonString(JsonString(array)) + "}}";
        string expected = "A\"B\\C" + (char)0xD55C;

        foreach (string input in new[] { array, once, twice })
        {
            object[] args = { input, null, null };
            bool ok = (bool)ServiceType.GetMethod("TryParseDefectCodes", AnyStatic).Invoke(null, args);

            Assert.That(ok, Is.True, input);
            IList list = GetField<IList>(args[1], "mtrlList");
            Assert.That(list, Has.Count.EqualTo(1), input);
            Assert.That(GetField<string>(list[0], "mblMtrlCdNm"), Is.EqualTo(expected), input);
        }
    }

    [Test]
    public void DefectCodeService_TryParseDefectCodes_RejectsEmptyAndWhitespaceInput()
    {
        foreach (string input in new[] { null, string.Empty, "   \n" })
        {
            object[] args = { input, null, null };
            bool ok = (bool)ServiceType.GetMethod("TryParseDefectCodes", AnyStatic).Invoke(null, args);

            Assert.That(ok, Is.False);
            Assert.That(args[1], Is.Null);
            Assert.That(args[2], Is.EqualTo("Defect code response is empty."));
        }
    }

    [Test]
    public void DefectCodeService_TryParseDefectCodes_ParsesArrayAndWrappedResponses()
    {
        string array = "[{\"mblSpceCd\":\"900\",\"mblSpceCdNm\":\"Bath\",\"mblLocCd\":\"2\",\"mblLocCdNm\":\"Wall\",\"mblMtrlCd\":\"080\",\"mblMtrlCdNm\":\"Tile\"}]";
        string wrapped = "{\"body\":{\"resultData\":" + JsonString(array) + "}}";

        foreach (string input in new[] { array, wrapped })
        {
            object[] args = { input, null, null };
            bool ok = (bool)ServiceType.GetMethod("TryParseDefectCodes", AnyStatic).Invoke(null, args);

            Assert.That(ok, Is.True);
            Assert.That(args[2], Is.EqualTo(string.Empty));
            IList list = GetField<IList>(args[1], "mtrlList");
            Assert.That(list, Has.Count.EqualTo(1));
            Assert.That(GetField<string>(list[0], "mblSpceCd"), Is.EqualTo("900"));
            Assert.That(GetField<string>(list[0], "mblMtrlCdNm"), Is.EqualTo("Tile"));
        }
    }

    [Test]
    public void DefectCodeService_TryParseDefectCodes_ObjectWithoutListGivesEmptyListAndGarbageFails()
    {
        object[] objectArgs = { "{\"foo\":1}", null, null };
        Assert.That((bool)ServiceType.GetMethod("TryParseDefectCodes", AnyStatic).Invoke(null, objectArgs), Is.True);
        Assert.That(GetField<IList>(objectArgs[1], "mtrlList"), Is.Empty);

        object[] garbageArgs = { "not json", null, null };
        Assert.That((bool)ServiceType.GetMethod("TryParseDefectCodes", AnyStatic).Invoke(null, garbageArgs), Is.False);
        Assert.That(garbageArgs[1], Is.Null);
        Assert.That((string)garbageArgs[2], Is.Not.Empty);
    }

    [Test]
    public void DefectModels_GetRoomCodes_GroupsByCodeInFirstSeenOrderSkippingBlankAndNull()
    {
        object codes = NewMaterialList(
            NewMaterial("900", "Bath", "2", "Wall", "080", "Tile"),
            null,
            NewMaterial("901", null, "2", "Wall", "081", "Paint"),
            NewMaterial("900", "Bath renamed", "1", "Ceiling", "082", "Lamp"),
            NewMaterial("  ", "Blank", "2", "Wall", "083", "X"),
            NewMaterial(null, "Null", "2", "Wall", "084", "Y"));

        IList rooms = (IList)Invoke(codes, "GetRoomCodes");

        Assert.That(rooms, Has.Count.EqualTo(2));
        Assert.That(GetField<string>(rooms[0], "code"), Is.EqualTo("900"));
        Assert.That(GetField<string>(rooms[0], "displayName"), Is.EqualTo("Bath"));
        Assert.That(GetField<string>(rooms[1], "code"), Is.EqualTo("901"));
        Assert.That(GetField<string>(rooms[1], "displayName"), Is.EqualTo(string.Empty));
    }

    [Test]
    public void DefectModels_ToFurnitureDefectEntry_MapsSpaceLocationMaterialAndNullsBecomeEmpty()
    {
        object entry = Invoke(NewMaterial("905", "Bath", "2", "Wall", "080", "Tile"), "ToFurnitureDefectEntry");
        Assert.That(Dump(new[] { entry }), Is.EqualTo("905/2/080"));

        object nullEntry = Invoke(NewMaterial(null, null, null, null, null, null), "ToFurnitureDefectEntry");
        Assert.That(Dump(new[] { nullEntry }), Is.EqualTo("//"));
    }

    // LhWorkStateLoader

    [Test]
    public void Loader_ResolveFurnitureItem_FirstCatalogItemMatchingAnyCodeWinsOverFieldPriority()
    {
        object exportMatch = NewItem("a", "EXPORT", "na");
        object codeMatch = NewItem("CODE", "eb", "nb");
        object catalog = NewCatalog(exportMatch, codeMatch);
        object dto = NewFurnitureDto("CODE", "EXPORT", string.Empty);

        Assert.That(InvokeStatic(LoaderType, "ResolveFurnitureItem", catalog, dto), Is.SameAs(exportMatch));

        object reordered = NewCatalog(codeMatch, exportMatch);
        Assert.That(InvokeStatic(LoaderType, "ResolveFurnitureItem", reordered, dto), Is.SameAs(codeMatch));
    }

    [Test]
    public void Loader_ResolveFurnitureItem_MatchesEachCodeFieldAgainstItsOwnCounterpart()
    {
        object byCode = NewItem("C1", "e1", "n1");
        object byExport = NewItem("C2", "E2", "n2");
        object byNative = NewItem("C3", "e3", "N3");
        object catalog = NewCatalog(byCode, byExport, byNative);

        Assert.That(InvokeStatic(LoaderType, "ResolveFurnitureItem", catalog, NewFurnitureDto("C1", string.Empty, string.Empty)), Is.SameAs(byCode));
        Assert.That(InvokeStatic(LoaderType, "ResolveFurnitureItem", catalog, NewFurnitureDto(string.Empty, "E2", string.Empty)), Is.SameAs(byExport));
        Assert.That(InvokeStatic(LoaderType, "ResolveFurnitureItem", catalog, NewFurnitureDto(string.Empty, string.Empty, "N3")), Is.SameAs(byNative));
        Assert.That(InvokeStatic(LoaderType, "ResolveFurnitureItem", catalog, NewFurnitureDto("e1", string.Empty, string.Empty)), Is.Null);
        Assert.That(InvokeStatic(LoaderType, "ResolveFurnitureItem", catalog, NewFurnitureDto("c1", string.Empty, string.Empty)), Is.Null);
    }

    [Test]
    public void Loader_ResolveFurnitureItem_BlankCodesNeverMatchAndNullInputsReturnNull()
    {
        object blankItem = NewItem(string.Empty, "  ", null);
        object catalog = NewCatalog(null, blankItem);
        object blankDto = NewFurnitureDto(string.Empty, "  ", null);

        Assert.That(InvokeStatic(LoaderType, "ResolveFurnitureItem", catalog, blankDto), Is.Null);
        Assert.That(InvokeStatic(LoaderType, "ResolveFurnitureItem", null, blankDto), Is.Null);
        Assert.That(InvokeStatic(LoaderType, "ResolveFurnitureItem", catalog, null), Is.Null);
    }

    [Test]
    public void Loader_MatchesCode_RequiresBothNonBlankAndOrdinalEquality()
    {
        Assert.That((bool)InvokeStatic(LoaderType, "MatchesCode", "A", "A"), Is.True);
        Assert.That((bool)InvokeStatic(LoaderType, "MatchesCode", "A", "a"), Is.False);
        Assert.That((bool)InvokeStatic(LoaderType, "MatchesCode", " ", " "), Is.False);
        Assert.That((bool)InvokeStatic(LoaderType, "MatchesCode", "A", null), Is.False);
        Assert.That((bool)InvokeStatic(LoaderType, "MatchesCode", null, null), Is.False);
    }

    [Test]
    public void Loader_ApplyRoomCodeToDefects_MatchesPlacementManagerRule()
    {
        Component withCode = NewInstance(
            NewItem("chair", string.Empty, string.Empty, NewDefect("900", "2", "080"), NewDefect("901", "1", "081")),
            Vector3.zero);
        Component blankCode = NewInstance(
            NewItem("chair", string.Empty, string.Empty, NewDefect("900", "2", "080")),
            Vector3.zero);

        InvokeStatic(LoaderType, "ApplyRoomCodeToDefects", withCode, NewRoom("Coded", "905", Vector3.zero, SquareAt(0f, 4f)));
        InvokeStatic(LoaderType, "ApplyRoomCodeToDefects", blankCode, NewRoom("Blank", string.Empty, Vector3.zero, SquareAt(0f, 4f)));

        Assert.That(Dump(GetProp<IEnumerable>(withCode, "ExportDefects")), Is.EqualTo("905/2/080;905/1/081"));
        Assert.That(Dump(GetProp<IEnumerable>(blankCode, "ExportDefects")), Is.EqualTo("900/2/080"));
    }

    [Test]
    public void Loader_ToFurnitureDefects_SkipsNullsNormalisesAndReturnsEmptyForNull()
    {
        IList dtos = NewTypedList(GetAssemblyType("LhWorkFurnitureDefectDto"));
        dtos.Add(null);
        dtos.Add(NewDefectDto("900", "2", "080"));
        dtos.Add(NewDefectDto(null, null, null));

        IList result = (IList)InvokeStatic(LoaderType, "ToFurnitureDefects", dtos);

        Assert.That(Dump(result), Is.EqualTo("900/2/080;//"));
        Assert.That((IList)InvokeStatic(LoaderType, "ToFurnitureDefects", new object[] { null }), Is.Empty);
    }

    // Helpers

    private void AssertResolveLocationCode(Type owner)
    {
        IList defects = NewTypedList(DefectType);
        Assert.That(InvokeStatic(owner, "ResolveLocationCode", defects), Is.EqualTo(string.Empty));

        defects.Add(null);
        defects.Add(NewDefect("900", "  ", "080"));
        defects.Add(NewDefect("900", null, "081"));
        defects.Add(NewDefect("900", "3", "082"));
        defects.Add(NewDefect("900", "1", "083"));
        Assert.That(InvokeStatic(owner, "ResolveLocationCode", defects), Is.EqualTo("3"));
        Assert.That(InvokeStatic(owner, "ResolveLocationCode", new object[] { null }), Is.EqualTo(string.Empty));
    }

    private T Track<T>(T value) where T : UnityEngine.Object
    {
        created.Add(value);
        return value;
    }

    private static bool IsNull(object value)
    {
        return value == null || (value is UnityEngine.Object unityObject && unityObject == null);
    }

    private static object Invoke(object target, string name, params object[] args)
    {
        MethodInfo method = target.GetType().GetMethod(name, AnyInstance);
        Assert.That(method, Is.Not.Null, name);
        return method.Invoke(target, args);
    }

    private static object InvokeStatic(Type type, string name, params object[] args)
    {
        MethodInfo method = type.GetMethod(name, AnyStatic);
        Assert.That(method, Is.Not.Null, name);
        return method.Invoke(null, args);
    }

    private static void SetField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, AnyInstance);
        Assert.That(field, Is.Not.Null, name);
        field.SetValue(target, value);
    }

    private static T GetField<T>(object target, string name)
    {
        FieldInfo field = target.GetType().GetField(name, AnyInstance);
        Assert.That(field, Is.Not.Null, name);
        return (T)field.GetValue(target);
    }

    private static T GetProp<T>(object target, string name)
    {
        PropertyInfo property = target.GetType().GetProperty(name, AnyInstance);
        Assert.That(property, Is.Not.Null, name);
        return (T)property.GetValue(target);
    }

    private static IList NewTypedList(Type elementType)
    {
        return (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(elementType));
    }

    private static object NewDefect(string mntnCd, string locCd, string mtrlCd)
    {
        object defect = Activator.CreateInstance(DefectType);
        SetField(defect, "mntnCd", mntnCd);
        SetField(defect, "locCd", locCd);
        SetField(defect, "mtrlCd", mtrlCd);
        return defect;
    }

    private static object NewDefectDto(string mntnCd, string locCd, string mtrlCd)
    {
        object defect = Activator.CreateInstance(GetAssemblyType("LhWorkFurnitureDefectDto"));
        SetField(defect, "mntnCd", mntnCd);
        SetField(defect, "locCd", locCd);
        SetField(defect, "mtrlCd", mtrlCd);
        return defect;
    }

    private static object NewItem(string code, string exportCode, string nativeCode, params object[] defects)
    {
        object item = Activator.CreateInstance(ItemType);
        SetField(item, "code", code);
        SetField(item, "exportCode", exportCode);
        SetField(item, "nativeCode", nativeCode);
        IList list = GetField<IList>(item, "defects");
        for (int i = 0; i < defects.Length; i++)
        {
            list.Add(defects[i]);
        }

        return item;
    }

    private object NewCatalog(params object[] items)
    {
        UnityEngine.Object catalog = Track(ScriptableObject.CreateInstance(GetAssemblyType("FurnitureCatalog")));
        IList list = GetField<IList>(catalog, "items");
        for (int i = 0; i < items.Length; i++)
        {
            list.Add(items[i]);
        }

        return catalog;
    }

    private static object NewFurnitureDto(string catalogCode, string exportCode, string nativeCode)
    {
        object dto = Activator.CreateInstance(GetAssemblyType("LhWorkFurnitureDto"));
        SetField(dto, "catalogCode", catalogCode);
        SetField(dto, "exportCode", exportCode);
        SetField(dto, "nativeCode", nativeCode);
        return dto;
    }

    private static object NewMaterial(string spceCd, string spceNm, string locCd, string locNm, string mtrlCd, string mtrlNm)
    {
        object material = Activator.CreateInstance(GetAssemblyType("LhDefectMaterialCode"));
        SetField(material, "mblSpceCd", spceCd);
        SetField(material, "mblSpceCdNm", spceNm);
        SetField(material, "mblLocCd", locCd);
        SetField(material, "mblLocCdNm", locNm);
        SetField(material, "mblMtrlCd", mtrlCd);
        SetField(material, "mblMtrlCdNm", mtrlNm);
        return material;
    }

    private static object NewMaterialList(params object[] materials)
    {
        object list = Activator.CreateInstance(GetAssemblyType("LhDefectMaterialCodeList"));
        IList target = GetField<IList>(list, "mtrlList");
        for (int i = 0; i < materials.Length; i++)
        {
            target.Add(materials[i]);
        }

        return list;
    }

    private Component NewInstance(object item, Vector3 position)
    {
        GameObject go = Track(new GameObject("Furniture"));
        go.transform.position = position;
        Component instance = go.AddComponent(InstanceType);
        Invoke(instance, "Initialize", item);
        return instance;
    }

    private static void CommitPlacement(Component manager, Component instance, Component previewRoom)
    {
        SetField(manager, "activeInstance", instance);
        SetField(manager, "lastPlacementValidity", true);
        SetField(manager, "lastPlacementRoom", previewRoom);
        SetField(manager, "keepPlacingSameItem", false);
        Invoke(manager, "TryCommitPlacement");
    }

    private Component NewPlacementManager()
    {
        return Track(new GameObject("FurniturePlacementManager")).AddComponent(PlacementType);
    }

    private Component NewPanel(out Dropdown dropdown)
    {
        Component panel = Track(new GameObject("FurnitureDefectPanel")).AddComponent(PanelType);
        dropdown = Track(new GameObject("LocationDropdown")).AddComponent<Dropdown>();
        dropdown.AddOptions(new List<string> { "wall", "ceiling", "floor" });
        SetField(panel, "legacyLocationDropdown", dropdown);

        IList locationOptions = GetField<IList>(panel, "locationOptions");
        IEnumerable fixedOptions = (IEnumerable)PanelType.GetField("FixedLocationOptions", AnyStatic).GetValue(null);
        foreach (object option in fixedOptions)
        {
            locationOptions.Add(option);
        }

        return panel;
    }

    private Component AttachRoomManager(Component placementManager, params Component[] rooms)
    {
        Component roomManager = Track(new GameObject("RoomManager")).AddComponent(GetAssemblyType("RoomManager"));
        IList allRooms = GetField<IList>(roomManager, "allRooms");
        for (int i = 0; i < rooms.Length; i++)
        {
            allRooms.Add(rooms[i]);
        }

        SetField(placementManager, "roomManager", roomManager);
        return roomManager;
    }

    private Component NewRoom(string name, string roomCode, Vector3 placementOffset, List<Vector3> vertices)
    {
        Component room = Track(new GameObject(name)).AddComponent(RoomType);
        object wallSet = Activator.CreateInstance(typeof(HashSet<>).MakeGenericType(GetAssemblyType("Wall")));
        object geometry = GetAssemblyType("PolygonUtility")
            .GetMethod("CalculateGeometry", BindingFlags.Public | BindingFlags.Static)
            .Invoke(null, new object[] { vertices });
        RoomType.GetMethod(
                "Initialize",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                new[] { wallSet.GetType(), geometry.GetType(), typeof(IReadOnlyList<Vector3>), typeof(bool) },
                null)
            .Invoke(room, new object[] { wallSet, geometry, vertices, true });
        Invoke(room, "SetRoomCode", roomCode);
        Invoke(room, "SetPlacementOffset", placementOffset);
        return room;
    }

    private static object NewRoomDto(string name, string roomCode, List<Vector3> vertices)
    {
        object room = Activator.CreateInstance(GetAssemblyType("LhWorkRoomDto"));
        SetField(room, "name", name);
        SetField(room, "roomCode", roomCode);
        IList boundary = GetField<IList>(room, "boundaryVertices");
        for (int i = 0; i < vertices.Count; i++)
        {
            boundary.Add(ToDto(vertices[i]));
        }

        return room;
    }

    private static object ToDto(Vector3 value)
    {
        return GetAssemblyType("LhWorkVector3Dto")
            .GetMethod("FromVector3", BindingFlags.Public | BindingFlags.Static)
            .Invoke(null, new object[] { value });
    }

    private static List<Vector3> SquareAt(float min, float max)
    {
        return new List<Vector3>
        {
            new Vector3(min, 0f, min),
            new Vector3(max, 0f, min),
            new Vector3(max, 0f, max),
            new Vector3(min, 0f, max),
        };
    }

    // One "mntnCd/locCd/mtrlCd" per entry joined by ';'. A null entry prints as <null>; a null field prints as empty text.
    private static string Dump(IEnumerable entries)
    {
        List<string> parts = new List<string>();
        foreach (object entry in entries)
        {
            if (entry == null)
            {
                parts.Add("<null>");
                continue;
            }

            parts.Add($"{GetField<string>(entry, "mntnCd")}/{GetField<string>(entry, "locCd")}/{GetField<string>(entry, "mtrlCd")}");
        }

        return string.Join(";", parts);
    }

    private static string JsonString(string value)
    {
        return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }
}
