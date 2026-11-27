using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using static TestReflection;

// Wall lines that hold doors and windows are WallOpeningContainers whose segment walls are destroyed and recreated
// on every rebuild. These tests pin that the texture code (and the material it names) survives rebuilds, splits,
// painting, saving and loading.
public class WallTextureCodeRetentionTests
{
    private const float Tolerance = 1e-4f;
    private const string FurnitureCatalogPath = "Assets/Prefabs/Furniture/FurnitureCatalog.asset";
    private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private readonly List<UnityEngine.Object> createdObjects = new List<UnityEngine.Object>();
    private HashSet<GameObject> rootsBefore;
    private GameObject wallRootObject;
    private GameObject furnitureRootObject;
    private Component roomManager;
    private Component openingManager;
    private Material materialW002;
    private int wallCounter;

    private static Type WallType => GetAssemblyType("Wall");
    private static Type ContainerType => GetAssemblyType("WallOpeningContainer");
    private static Type OpeningType => GetAssemblyType("WallOpening");

    [SetUp]
    public void SetUp()
    {
        rootsBefore = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
        wallRootObject = CreateGameObject("WallRoot");
        furnitureRootObject = CreateGameObject("FurnitureRoot");

        roomManager = CreateGameObject("RoomManager").AddComponent(GetAssemblyType("RoomManager"));
        materialW002 = CreateMaterial("W002");
        SetWallMaterials(materialW002);

        openingManager = CreateGameObject("OpeningManager").AddComponent(GetAssemblyType("WallOpeningPlacementManager"));

        // Reset() may have bound scene objects; the manager must run against nothing but this fixture.
        SetField(openingManager, "mainCamera", null);
        SetField(openingManager, "wallLengthDisplay", null);
        SetField(openingManager, "modeManager", null);
        SetField(openingManager, "wallSelectionManager", null);
        SetField(openingManager, "handleManager", null);
        SetField(openingManager, "roomManager", roomManager);
        SetField(openingManager, "wallRoot", wallRootObject.transform);
        Invoke(openingManager, "CreateDeactivatedWallsHolder");
        Invoke(openingManager, "EnsureCachedResources");
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = createdObjects.Count - 1; i >= 0; i--)
        {
            if (createdObjects[i] != null)
            {
                UnityEngine.Object.DestroyImmediate(createdObjects[i]);
            }
        }

        createdObjects.Clear();
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (!rootsBefore.Contains(root))
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }

    // ---- Loading and saving ----

    [Test]
    public void Load_ContainerWall_KeepsTextureCodeOnSegmentsAndContainer_AndSurvivesRebuildAndResave()
    {
        object state = CreateState();
        AddContainerWallDto(state, "door-wall", Vector3.zero, new Vector3(10f, 0f, 0f), "W002");

        LoadState(state);

        Component container = SingleContainer();
        Assert.That(Read<string>(container, "TextureCode"), Is.EqualTo("W002"));
        AssertAllSegmentCodes(container, "W002");

        Invoke(openingManager, "RebuildOpeningContainer", container);
        Assert.That(Read<string>(container, "TextureCode"), Is.EqualTo("W002"));
        AssertAllSegmentCodes(container, "W002");

        object resaved = BuildWorkState();
        IList walls = (IList)GetPublicField(resaved, "walls");
        Assert.That(walls, Has.Count.EqualTo(1));
        Assert.That((string)GetPublicField(walls[0], "textureCode"), Is.EqualTo("W002"));
    }

    [Test]
    public void Load_AppliesRoomManagerMaterialByCode_ToPlainAndContainerWalls_AndKeepsDefaultForUnknownCode()
    {
        object state = CreateState();
        AddPlainWallDto(state, "plain-known", new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), "W002");
        AddPlainWallDto(state, "plain-unknown", new Vector3(0f, 0f, 20f), new Vector3(10f, 0f, 20f), "ZZZ");
        AddContainerWallDto(state, "door-known", new Vector3(0f, 0f, 40f), new Vector3(10f, 0f, 40f), "W002");
        AddContainerWallDto(state, "door-unknown", new Vector3(0f, 0f, 60f), new Vector3(10f, 0f, 60f), "ZZZ");

        LoadState(state);

        List<Component> plainWalls = StandaloneWalls();
        Assert.That(plainWalls, Has.Count.EqualTo(2));
        Component plainKnown = plainWalls.Find(wall => WallCode(wall) == "W002");
        Component plainUnknown = plainWalls.Find(wall => WallCode(wall) == "ZZZ");
        Assert.That(plainKnown, Is.Not.Null);
        Assert.That(plainUnknown, Is.Not.Null);
        Assert.That(plainKnown.GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(materialW002));
        Assert.That(plainUnknown.GetComponent<MeshRenderer>().sharedMaterial, Is.Not.SameAs(materialW002));

        Component containerKnown = FindContainerByCode("W002");
        Component containerUnknown = FindContainerByCode("ZZZ");
        Assert.That(VisualWallMaterial(containerKnown), Is.SameAs(materialW002));
        AssertEnabledSegmentMaterials(containerKnown, materialW002);

        // No DrawManager is given, so the default wall material is null and an unknown code must not pick up W002.
        Assert.That(VisualWallMaterial(containerUnknown), Is.Null);
        foreach (Component segment in EnabledSegments(containerUnknown))
        {
            Assert.That(segment.GetComponent<MeshRenderer>().sharedMaterial, Is.Not.SameAs(materialW002));
        }
    }

    // ---- Rebuilds ----

    [Test]
    public void Rebuild_KeepsContainerCodeOnAllSegments_AfterMovingOpeningAndRebuildingAgain()
    {
        Component container = CreateContainer(5f, 2f);
        Invoke(container, "SetTextureCode", "W001");

        Invoke(openingManager, "RebuildOpeningContainer", container);
        Assert.That(WallsOf(container).Length, Is.GreaterThan(1));
        AssertAllSegmentCodes(container, "W001");

        Component opening = OpeningsOf(container)[0];
        Invoke(opening, "SetCenterDistance", 3f);
        Invoke(openingManager, "RebuildOpeningContainer", container);
        Assert.That(Read<float>(opening, "CenterDistance"), Is.EqualTo(3f).Within(Tolerance));
        AssertAllSegmentCodes(container, "W001");

        Invoke(openingManager, "RebuildOpeningContainer", container);
        Assert.That(Read<string>(container, "TextureCode"), Is.EqualTo("W001"));
        AssertAllSegmentCodes(container, "W001");
    }

    [Test]
    public void Rebuild_ContainerWithoutCode_AdoptsCodeFromExistingSegments()
    {
        Component container = CreateContainer(5f, 2f);
        Assert.That(Read<string>(container, "TextureCode"), Is.Empty);

        // A scene saved before wall lines stored a code: only the segments carry it.
        foreach (Component wall in WallsOf(container))
        {
            Read<WallData>(wall, "Data").TextureCode = "W003";
        }

        Invoke(openingManager, "RebuildOpeningContainer", container);

        Assert.That(Read<string>(container, "TextureCode"), Is.EqualTo("W003"));
        AssertAllSegmentCodes(container, "W003");

        Invoke(openingManager, "RebuildOpeningContainer", container);
        AssertAllSegmentCodes(container, "W003");
    }

    // ---- First door on a plain wall ----

    [Test]
    public void FirstOpeningOnPlainTexturedWall_CopiesCodeToContainerAndSegments()
    {
        Component plainWall = CreatePlainWall(Vector3.zero, new Vector3(10f, 0f, 0f), "W004");

        Transform containerTransform = (Transform)Invoke(openingManager, "GetOrCreateOpeningContainer", plainWall);
        Assert.That(containerTransform, Is.Not.Null);
        Component container = containerTransform.GetComponent(ContainerType);
        Assert.That(Read<string>(container, "TextureCode"), Is.EqualTo("W004"));

        AddDoor(container, 5f, 2f);
        Invoke(openingManager, "RebuildOpeningContainer", container);

        Assert.That(WallsOf(container).Length, Is.GreaterThan(1));
        AssertAllSegmentCodes(container, "W004");
    }

    // ---- Painting ----

    [Test]
    public void PaintingASegment_PaintsWholeWallLine_AndSurvivesRebuild()
    {
        Component container = CreateContainer(5f, 2f);
        Invoke(container, "SetTextureCode", "W001");
        Invoke(openingManager, "RebuildOpeningContainer", container);

        Material painted = CreateMaterial("W005");
        List<Component> segments = EnabledSegments(container);
        Assert.That(segments, Is.Not.Empty);

        MethodInfo apply = GetAssemblyType("WallSelectionManager").GetMethod(
            "ApplyMaterialToWallSelectionObject",
            BindingFlags.Static | BindingFlags.NonPublic,
            null,
            new[] { typeof(GameObject), typeof(Material), typeof(string) },
            null);
        Assert.That(apply, Is.Not.Null);
        int applied = (int)apply.Invoke(null, new object[] { segments[0].gameObject, painted, "W005" });
        Assert.That(applied, Is.GreaterThan(0));

        Assert.That(Read<string>(container, "TextureCode"), Is.EqualTo("W005"));
        Assert.That(VisualWallMaterial(container), Is.SameAs(painted));
        AssertAllSegmentCodes(container, "W005");
        AssertEnabledSegmentMaterials(container, painted);

        Invoke(openingManager, "RebuildOpeningContainer", container);

        Assert.That(Read<string>(container, "TextureCode"), Is.EqualTo("W005"));
        AssertAllSegmentCodes(container, "W005");
        AssertEnabledSegmentMaterials(container, painted);
    }

    // ---- Splitting ----

    [Test]
    public void SplittingAStandaloneTexturedWall_GivesBothHalvesTheCode()
    {
        Component plainWall = CreatePlainWall(Vector3.zero, new Vector3(10f, 0f, 0f), "W004");
        string baseName = plainWall.gameObject.name;

        Invoke(openingManager, "SplitStandaloneWallAtPoint", plainWall, new Vector3(5f, 0f, 0f));

        Component first = FindStandaloneWallByName(baseName + "_A");
        Component second = FindStandaloneWallByName(baseName + "_B");
        Assert.That(WallCode(first), Is.EqualTo("W004"));
        Assert.That(WallCode(second), Is.EqualTo("W004"));
    }

    // ---- Scene building ----

    private Component CreateContainer(float openingCenter, float openingWidth)
    {
        GameObject containerObject = CreateGameObject("OpeningContainer");
        containerObject.transform.SetParent(wallRootObject.transform, false);
        Component container = containerObject.AddComponent(ContainerType);
        object visualState = Activator.CreateInstance(GetAssemblyType("WallVisualState"));
        ContainerType.GetMethod("Initialize").Invoke(
            container,
            new object[]
            {
                Vector3.zero,
                new Vector3(10f, 0f, 0f),
                0.1f,
                3f,
                1.5f,
                visualState,
                11,
                12,
                false,
                false,
                false,
                false,
            });

        AddDoor(container, openingCenter, openingWidth);
        Invoke(openingManager, "RebuildOpeningContainer", container);
        return container;
    }

    private void AddDoor(Component container, float openingCenter, float openingWidth)
    {
        GameObject openingObject = CreateGameObject("Door");
        openingObject.transform.SetParent(container.transform, false);
        Component opening = openingObject.AddComponent(OpeningType);
        OpeningType.GetMethod("Initialize").Invoke(
            opening,
            new object[]
            {
                openingManager,
                container,
                Enum.Parse(GetAssemblyType("OpeningPlacementType"), "Door"),
                string.Empty,
                string.Empty,
                false,
                false,
                openingCenter,
                openingWidth,
                2f,
                0.1f,
                0f,
            });
    }

    private Component CreatePlainWall(Vector3 start, Vector3 end, string textureCode)
    {
        wallCounter++;
        object visualState = Activator.CreateInstance(GetAssemblyType("WallVisualState"));
        MethodInfo create = GetAssemblyType("WallObjectFactory").GetMethod("CreateWallObject", BindingFlags.Public | BindingFlags.Static);
        Assert.That(create, Is.Not.Null);
        GameObject wallObject = (GameObject)create.Invoke(null, new object[] { "TestWall" + wallCounter, wallRootObject.transform, null, visualState });
        createdObjects.Add(wallObject);

        object wallData = Activator.CreateInstance(GetAssemblyType("WallData"), start, end, 0.2f, 3f, 1.5f);
        MethodInfo configure = GetAssemblyType("WallObjectFactory").GetMethod("ConfigureWall", BindingFlags.Public | BindingFlags.Static);
        Assert.That(configure, Is.Not.Null);
        configure.Invoke(
            null,
            new object[]
            {
                wallObject,
                wallData,
                1,
                2,
                false,
                false,
                false,
                false,
                0.01f,
                null,
                false,
            });

        Component wall = wallObject.GetComponent(WallType);
        Read<WallData>(wall, "Data").TextureCode = textureCode;
        return wall;
    }

    private void LoadState(object state)
    {
        UnityEngine.Object furnitureCatalog = AssetDatabase.LoadAssetAtPath(FurnitureCatalogPath, GetAssemblyType("FurnitureCatalog"));
        Assert.That(furnitureCatalog, Is.Not.Null, $"Furniture catalog not found at {FurnitureCatalogPath}.");

        ConstructorInfo servicesConstructor = GetAssemblyType("LhWorkStateLoadServices").GetConstructor(new[]
        {
            GetAssemblyType("HandleManager"),
            GetAssemblyType("WallSelectionManager"),
            GetAssemblyType("WallLengthDisplay"),
            GetAssemblyType("WallOpeningPlacementManager"),
            GetAssemblyType("FurniturePlacementManager"),
            GetAssemblyType("DrawManager"),
            GetAssemblyType("DrawingOverlayManager"),
        });
        Assert.That(servicesConstructor, Is.Not.Null);
        object services = servicesConstructor.Invoke(new object[] { null, null, null, openingManager, null, null, null });

        MethodInfo load = GetAssemblyType("LhWorkStateLoader").GetMethod(
            "Load",
            BindingFlags.Public | BindingFlags.Static,
            null,
            new[]
            {
                GetAssemblyType("LhWorkStateDto"),
                typeof(Transform),
                GetAssemblyType("RoomManager"),
                typeof(Transform),
                GetAssemblyType("FurnitureCatalog"),
                GetAssemblyType("LhWorkStateLoadServices"),
            },
            null);
        Assert.That(load, Is.Not.Null);
        object result = load.Invoke(null, new object[] { state, wallRootObject.transform, roomManager, furnitureRootObject.transform, furnitureCatalog, services });
        Assert.That(Read<bool>(result, "Success"), Is.True, Read<string>(result, "Message"));
    }

    private object BuildWorkState()
    {
        return GetAssemblyType("LhWorkStateBuilder").GetMethod("Build", BindingFlags.Public | BindingFlags.Static)
            .Invoke(null, new object[] { wallRootObject.transform, roomManager, furnitureRootObject.transform });
    }

    private Material CreateMaterial(string name)
    {
        Shader shader = Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
        Assert.That(shader, Is.Not.Null, "No shader available for the test material.");
        Material material = new Material(shader) { name = name };
        createdObjects.Add(material);
        return material;
    }

    private void SetWallMaterials(params Material[] materials)
    {
        FieldInfo field = roomManager.GetType().GetField("wallMaterials", AnyInstance);
        Assert.That(field, Is.Not.Null);
        field.SetValue(roomManager, new List<Material>(materials));
    }

    private GameObject CreateGameObject(string name)
    {
        GameObject gameObject = new GameObject(name);
        createdObjects.Add(gameObject);
        return gameObject;
    }

    // ---- DTO building ----

    private static object CreateState()
    {
        return GetAssemblyType("LhWorkStateDto").GetMethod("CreateEmpty", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
    }

    private static object AddPlainWallDto(object state, string id, Vector3 start, Vector3 end, string textureCode)
    {
        object wall = Activator.CreateInstance(GetAssemblyType("LhWorkWallDto"));
        SetPublicField(wall, "id", id);
        SetPublicField(wall, "name", id);
        SetPublicField(wall, "start", ToVectorDto(start));
        SetPublicField(wall, "end", ToVectorDto(end));
        SetPublicField(wall, "thickness", 0.2f);
        SetPublicField(wall, "height", 3f);
        SetPublicField(wall, "centerY", 1.5f);
        SetPublicField(wall, "textureCode", textureCode);
        ((IList)GetPublicField(state, "walls")).Add(wall);
        return wall;
    }

    private static object AddContainerWallDto(object state, string id, Vector3 start, Vector3 end, string textureCode)
    {
        object wall = AddPlainWallDto(state, id, start, end, textureCode);
        float center = (end - start).magnitude * 0.5f;

        object opening = Activator.CreateInstance(GetAssemblyType("LhWorkOpeningDto"));
        SetPublicField(opening, "type", "Door");
        SetPublicField(opening, "doorTypeKey", "Pass");
        SetPublicField(opening, "windowTypeKey", string.Empty);
        SetPublicField(opening, "doorOpensRight", false);
        SetPublicField(opening, "doorVerticalFlip", false);
        SetPublicField(opening, "centerDistance", center);
        SetPublicField(opening, "width", 0.9f);
        SetPublicField(opening, "height", 2.1f);
        SetPublicField(opening, "depth", 0.1f);
        SetPublicField(opening, "bottomY", 0f);
        ((IList)GetPublicField(wall, "openings")).Add(opening);
        return wall;
    }

    private static object ToVectorDto(Vector3 value)
    {
        return GetAssemblyType("LhWorkVector3Dto")
            .GetMethod("FromVector3", BindingFlags.Public | BindingFlags.Static)
            .Invoke(null, new object[] { value });
    }

    // ---- State readers and assertions ----

    private static Component[] WallsOf(Component container)
    {
        return container.GetComponentsInChildren(WallType, true);
    }

    private static Component[] OpeningsOf(Component container)
    {
        return container.GetComponentsInChildren(OpeningType, true);
    }

    // Segments that draw: the span under an opening is a hidden base wall with its renderer disabled.
    private static List<Component> EnabledSegments(Component container)
    {
        List<Component> result = new List<Component>();
        foreach (Component wall in WallsOf(container))
        {
            MeshRenderer renderer = wall.GetComponent<MeshRenderer>();
            if (renderer != null && renderer.enabled)
            {
                result.Add(wall);
            }
        }

        return result;
    }

    private static string WallCode(Component wall)
    {
        return Read<WallData>(wall, "Data").TextureCode;
    }

    private static void AssertAllSegmentCodes(Component container, string expected)
    {
        Component[] walls = WallsOf(container);
        Assert.That(walls, Is.Not.Empty);
        foreach (Component wall in walls)
        {
            Assert.That(WallCode(wall), Is.EqualTo(expected), $"segment {wall.name}");
        }
    }

    private static void AssertEnabledSegmentMaterials(Component container, Material expected)
    {
        List<Component> segments = EnabledSegments(container);
        Assert.That(segments, Is.Not.Empty);
        foreach (Component segment in segments)
        {
            Assert.That(segment.GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(expected), $"segment {segment.name}");
        }
    }

    private static Material VisualWallMaterial(Component container)
    {
        object visualState = Read<object>(container, "VisualState");
        return (Material)visualState.GetType().GetField("wallMaterial").GetValue(visualState);
    }

    private Component SingleContainer()
    {
        Component[] containers = wallRootObject.GetComponentsInChildren(ContainerType, false);
        Assert.That(containers, Has.Length.EqualTo(1));
        return containers[0];
    }

    private Component FindContainerByCode(string code)
    {
        foreach (Component container in wallRootObject.GetComponentsInChildren(ContainerType, false))
        {
            if (Read<string>(container, "TextureCode") == code)
            {
                return container;
            }
        }

        Assert.Fail($"No container with texture code {code}.");
        return null;
    }

    private List<Component> StandaloneWalls()
    {
        List<Component> result = new List<Component>();
        foreach (Component wall in wallRootObject.GetComponentsInChildren(WallType, false))
        {
            if (wall.GetComponentInParent(ContainerType) == null)
            {
                result.Add(wall);
            }
        }

        return result;
    }

    private Component FindStandaloneWallByName(string name)
    {
        foreach (Component wall in StandaloneWalls())
        {
            if (wall.gameObject.name == name)
            {
                return wall;
            }
        }

        Assert.Fail($"No standalone wall named {name}.");
        return null;
    }

    // ---- Reflection ----

    private static void SetField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, AnyInstance);
        Assert.That(field, Is.Not.Null, $"Field '{name}' was not found on {target.GetType().Name}.");
        field.SetValue(target, value);
    }

    private static object GetPublicField(object target, string name)
    {
        FieldInfo field = target.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance);
        Assert.That(field, Is.Not.Null, $"Field '{name}' was not found on {target.GetType().Name}.");
        return field.GetValue(target);
    }

    private static void SetPublicField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance);
        Assert.That(field, Is.Not.Null, $"Field '{name}' was not found on {target.GetType().Name}.");
        field.SetValue(target, value);
    }

    private static T Read<T>(object target, string propertyName)
    {
        PropertyInfo property = target.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
        Assert.That(property, Is.Not.Null, $"Property '{propertyName}' was not found on {target.GetType().Name}.");
        return (T)property.GetValue(target);
    }

    private static object Invoke(object target, string name, params object[] args)
    {
        MethodInfo[] methods = target.GetType().GetMethods(AnyInstance);
        for (int i = 0; i < methods.Length; i++)
        {
            if (methods[i].Name == name && methods[i].GetParameters().Length == args.Length)
            {
                return methods[i].Invoke(target, args);
            }
        }

        Assert.Fail($"Method '{name}' with {args.Length} parameter(s) was not found on {target.GetType().Name}.");
        return null;
    }
}
