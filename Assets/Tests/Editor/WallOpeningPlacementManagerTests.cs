using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using static TestReflection;

public class WallOpeningPlacementManagerTests
{
    private readonly List<UnityEngine.Object> createdObjects = new List<UnityEngine.Object>();

    [TearDown]
    public void TearDown()
    {
        for (int i = createdObjects.Count - 1; i >= 0; i--)
        {
            UnityEngine.Object target = createdObjects[i];
            if (target != null)
            {
                UnityEngine.Object.DestroyImmediate(target);
            }
        }

        createdObjects.Clear();
    }

    [Test]
    public void ParametricOpeningMaterialRules_WhiteWindowGlass_UsesCompatibleShader()
    {
        Type materialRulesType = GetAssemblyType("ParametricOpeningMaterialRules");
        Type profileKeysType = GetAssemblyType("ParametricOpeningProfileKeys");
        string profileKey = (string)profileKeysType.GetField("WhiteTwoPanelWindow")?.GetValue(null);

        MethodInfo method = materialRulesType.GetMethod(
            "ResolveMaterial",
            BindingFlags.Public | BindingFlags.Static);
        Assert.That(method, Is.Not.Null);

        Material material = method.Invoke(
            null,
            new object[] { "Stretch_DoorPanel_LeftGlass", profileKey }) as Material;

        Assert.That(material, Is.Not.Null);
        Assert.That(material.shader, Is.Not.Null);
        Assert.That(material.shader.name, Is.Not.EqualTo("Hidden/InternalErrorShader"));

        if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null)
        {
            Assert.That(
                material.shader.name,
                Does.StartWith("Universal Render Pipeline/"),
                "SRP projects should not reuse incompatible built-in glass materials.");
        }
    }

    [Test]
    public void OpeningContainerSplitPlanner_UsesClickedWorldPointForSplitDistance()
    {
        Type containerType = GetAssemblyType("WallOpeningContainer");
        Type wallVisualStateType = GetAssemblyType("WallVisualState");
        Type plannerType = GetAssemblyType("OpeningContainerSplitPlanner");

        Component container = AddComponent(CreateGameObject("OpeningContainer"), containerType);
        object visualState = Activator.CreateInstance(wallVisualStateType);
        containerType.GetMethod("Initialize")?.Invoke(
            container,
            new object[]
            {
                new Vector3(2f, 0f, 2f),
                new Vector3(8f, 0f, 2f),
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

        object[] arguments =
        {
            container,
            new Vector3(5.25f, 0f, 4f),
            0.01f,
            null,
        };

        MethodInfo method = plannerType.GetMethod(
            "TryGetSplitDistance",
            new[] { containerType, typeof(Vector3), typeof(float), typeof(float).MakeByRefType() });
        Assert.That(method, Is.Not.Null);

        object invoked = method.Invoke(null, arguments);
        Assert.That(invoked, Is.EqualTo(true));
        Assert.That((float)arguments[3], Is.EqualTo(3.25f).Within(0.0001f));
    }

    [Test]
    public void SplitContainerWallSegment_DoesNotSplit_WhenSplitPointTouchesOpeningBoundary()
    {
        Type managerType = GetAssemblyType("WallOpeningPlacementManager");
        Type containerType = GetAssemblyType("WallOpeningContainer");
        Type openingType = GetAssemblyType("WallOpening");
        Type wallType = GetAssemblyType("Wall");
        Type wallDataType = GetAssemblyType("WallData");
        Type wallVisualStateType = GetAssemblyType("WallVisualState");
        Type openingPlacementType = managerType.GetNestedType("OpeningPlacementType", BindingFlags.Public);

        Component manager = CreateComponent("OpeningManager", managerType);
        GameObject wallRoot = CreateGameObject("WallRoot");
        SetPrivateField(manager, "wallRoot", wallRoot.transform);

        Component container = AddComponent(CreateChildGameObject(wallRoot.transform, "OpeningContainer"), containerType);
        object visualState = Activator.CreateInstance(wallVisualStateType);
        containerType.GetMethod("Initialize")?.Invoke(
            container,
            new[]
            {
                (object)new Vector3(0f, 0f, 0f),
                new Vector3(10f, 0f, 0f),
                0.1f,
                3f,
                1.5f,
                visualState,
                0,
                0,
                false,
                false,
                false,
                false,
            });

        Component selectedSegment = AddComponent(CreateChildGameObject(container.transform, "Segment"), wallType);
        object wallData = Activator.CreateInstance(
            wallDataType,
            new Vector3(1f, 0f, 0f),
            new Vector3(3f, 0f, 0f),
            0.1f,
            3f,
            1.5f);
        wallType.GetMethod("Initialize")?.Invoke(selectedSegment, new[] { wallData });

        Component opening = AddComponent(CreateChildGameObject(container.transform, "Door"), openingType);
        object doorEnumValue = Enum.Parse(openingPlacementType, "Door");
        openingType.GetMethod("Initialize")?.Invoke(
            opening,
            new[]
            {
                manager,
                container,
                doorEnumValue,
                string.Empty,
                string.Empty,
                false,
                false,
                3f,
                2f,
                2f,
                0.1f,
                0f,
            });

        InvokePrivate(
            manager,
            "SplitContainerWallSegment",
            container,
            selectedSegment);

        Assert.That(wallRoot.transform.childCount, Is.EqualTo(1), "Split should be rejected when it touches an opening boundary.");
        Assert.That(wallRoot.GetComponentsInChildren(Type.GetType("WallOpeningContainer, Assembly-CSharp"), true).Length, Is.EqualTo(1));
    }

    [Test]
    public void ConstrainContainerOuterSplitPointDrag_ClampsDraggedStartBeforeOpeningBoundary()
    {
        Type managerType = GetAssemblyType("WallOpeningPlacementManager");
        Type containerType = GetAssemblyType("WallOpeningContainer");
        Type openingType = GetAssemblyType("WallOpening");
        Type wallVisualStateType = GetAssemblyType("WallVisualState");
        Type openingPlacementType = managerType.GetNestedType("OpeningPlacementType", BindingFlags.Public);

        Component manager = CreateComponent("OpeningManager", managerType);
        GameObject wallRoot = CreateGameObject("WallRoot");
        SetPrivateField(manager, "wallRoot", wallRoot.transform);

        Component container = AddComponent(CreateChildGameObject(wallRoot.transform, "OpeningContainer"), containerType);
        object visualState = Activator.CreateInstance(wallVisualStateType);
        containerType.GetMethod("Initialize")?.Invoke(
            container,
            new object[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(10f, 0f, 0f),
                0.1f,
                3f,
                1.5f,
                visualState,
                11,
                12,
                false,
                false,
                true,
                false,
            });

        Component opening = AddComponent(CreateChildGameObject(container.transform, "Door"), openingType);
        object doorEnumValue = Enum.Parse(openingPlacementType, "Door");
        openingType.GetMethod("Initialize")?.Invoke(
            opening,
            new object[]
            {
                manager,
                container,
                doorEnumValue,
                string.Empty,
                string.Empty,
                false,
                false,
                3f,
                2f,
                2f,
                0.1f,
                0f,
            });

        object[] arguments =
        {
            container,
            11,
            new Vector3(2f, 0f, 0f),
            null,
        };

        MethodInfo method = managerType.GetMethod(
            "TryConstrainContainerOuterSplitPointDrag",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.That(method, Is.Not.Null);

        object invoked = method.Invoke(manager, arguments);
        Assert.That(invoked, Is.EqualTo(true));

        Vector3 constrainedPoint = (Vector3)arguments[3];
        Assert.That(constrainedPoint.x, Is.LessThan(2f));
        Assert.That(constrainedPoint.x, Is.EqualTo(2f - 0.01f).Within(0.0001f));

        arguments[2] = new Vector3(4.5f, 0f, 0f);
        invoked = method.Invoke(manager, arguments);
        Assert.That(invoked, Is.EqualTo(true));

        constrainedPoint = (Vector3)arguments[3];
        Assert.That(constrainedPoint.x, Is.EqualTo(4.5f).Within(0.0001f));
    }

    [Test]
    public void RepartitionContainerWithAdjacentWallAtSplit_MovesCrossedOpeningToAdjacentLayout()
    {
        Type managerType = GetAssemblyType("WallOpeningPlacementManager");
        Type containerType = GetAssemblyType("WallOpeningContainer");
        Type openingType = GetAssemblyType("WallOpening");
        Type wallType = GetAssemblyType("Wall");
        Type wallDataType = GetAssemblyType("WallData");
        Type wallVisualStateType = GetAssemblyType("WallVisualState");
        Type openingPlacementType = managerType.GetNestedType("OpeningPlacementType", BindingFlags.Public);

        Component manager = CreateComponent("OpeningManager", managerType);
        GameObject wallRoot = CreateGameObject("WallRoot");
        SetPrivateField(manager, "wallRoot", wallRoot.transform);

        object visualState = Activator.CreateInstance(wallVisualStateType);
        Component container = AddComponent(CreateChildGameObject(wallRoot.transform, "OpeningContainer"), containerType);
        containerType.GetMethod("Initialize")?.Invoke(
            container,
            new object[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(10f, 0f, 0f),
                0.1f,
                3f,
                1.5f,
                visualState,
                11,
                12,
                false,
                false,
                true,
                false,
            });

        Component opening = AddComponent(CreateChildGameObject(container.transform, "Door"), openingType);
        object doorEnumValue = Enum.Parse(openingPlacementType, "Door");
        openingType.GetMethod("Initialize")?.Invoke(
            opening,
            new object[]
            {
                manager,
                container,
                doorEnumValue,
                string.Empty,
                string.Empty,
                false,
                false,
                3f,
                1f,
                2f,
                0.1f,
                0f,
            });

        object startSnapshot = managerType.GetMethod("CaptureLayoutSnapshot", new[] { containerType })
            ?.Invoke(manager, new object[] { container });

        containerType.GetMethod("SetWallSpan")?.Invoke(
            container,
            new object[] { new Vector3(5f, 0f, 0f), new Vector3(10f, 0f, 0f) });
        openingType.GetMethod("SetCenterDistance")?.Invoke(opening, new object[] { 0.5f });

        Component adjacentWall = AddComponent(CreateChildGameObject(wallRoot.transform, "AdjacentWall"), wallType);
        object wallData = Activator.CreateInstance(
            wallDataType,
            new Vector3(-2f, 0f, 0f),
            new Vector3(5f, 0f, 0f),
            0.1f,
            3f,
            1.5f);
        wallType.GetMethod("Initialize")?.Invoke(adjacentWall, new[] { wallData });
        wallType.GetMethod("SetVertexIds")?.Invoke(adjacentWall, new object[] { 21, 11 });
        wallType.GetMethod("SetSplitPointFlags")?.Invoke(adjacentWall, new object[] { false, true });

        object adjacentSnapshot = managerType.GetMethod("CaptureLayoutSnapshot", new[] { wallType })
            ?.Invoke(manager, new object[] { adjacentWall });

        object didRepartition = managerType.GetMethod("TryRepartitionContainerWithAdjacentWallAtSplit")
            ?.Invoke(
                manager,
                new[]
                {
                    container,
                    startSnapshot,
                    adjacentWall,
                    adjacentSnapshot,
                    (object)11,
                    new Vector3(5f, 0f, 0f),
                });

        Assert.That(didRepartition, Is.True);
        Component[] activeOpenings = wallRoot.GetComponentsInChildren(openingType, false);
        Assert.That(activeOpenings.Length, Is.EqualTo(1));
        Assert.That((float)openingType.GetProperty("CenterDistance")?.GetValue(activeOpenings[0]), Is.EqualTo(5f).Within(0.0001f));
        Assert.That(activeOpenings[0].GetComponentInParent(containerType).name, Does.EndWith("_A"));
    }

    [Test]
    public void ApplyContainerSpanFromExternalDrag_LightweightPreview_ReusesGeneratedSegments()
    {
        Type managerType = GetAssemblyType("WallOpeningPlacementManager");
        Type containerType = GetAssemblyType("WallOpeningContainer");
        Type openingType = GetAssemblyType("WallOpening");
        Type wallType = GetAssemblyType("Wall");
        Type wallVisualStateType = GetAssemblyType("WallVisualState");
        Type openingPlacementType = managerType.GetNestedType("OpeningPlacementType", BindingFlags.Public);

        Component manager = CreateComponent("OpeningManager", managerType);
        Component container = AddComponent(CreateGameObject("OpeningContainer"), containerType);
        object visualState = Activator.CreateInstance(wallVisualStateType);
        containerType.GetMethod("Initialize")?.Invoke(
            container,
            new object[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(10f, 0f, 0f),
                0.1f,
                3f,
                1.5f,
                visualState,
                11,
                12,
                false,
                false,
                true,
                false,
            });

        Component opening = AddComponent(CreateChildGameObject(container.transform, "Window"), openingType);
        object windowEnumValue = Enum.Parse(openingPlacementType, "Window");
        openingType.GetMethod("Initialize")?.Invoke(
            opening,
            new object[]
            {
                manager,
                container,
                windowEnumValue,
                string.Empty,
                "S003",
                false,
                false,
                3f,
                2f,
                2f,
                0.1f,
                0f,
            });

        managerType.GetMethod("RebuildOpeningContainer")?.Invoke(manager, new object[] { container });
        Component[] beforeWalls = container.GetComponentsInChildren(wallType, true);
        Assert.That(beforeWalls, Has.Length.EqualTo(3));

        object baselineSnapshot = managerType.GetMethod("CaptureLayoutSnapshot", new[] { containerType })
            ?.Invoke(manager, new object[] { container });
        managerType.GetMethod(
                "ApplyContainerSpanFromExternalDrag",
                new[]
                {
                    containerType,
                    typeof(Vector3),
                    typeof(Vector3),
                    GetAssemblyType("OpeningLayoutSnapshot"),
                    typeof(bool),
                })
            ?.Invoke(
                manager,
                new[]
                {
                    container,
                    new Vector3(0f, 0f, 0f),
                    new Vector3(12f, 0f, 0f),
                    baselineSnapshot,
                    false,
                });

        Component[] afterWalls = container.GetComponentsInChildren(wallType, true);
        Assert.That(afterWalls, Has.Length.EqualTo(3));
        CollectionAssert.AreEquivalent(beforeWalls, afterWalls);
        Assert.That(GetPropertyValue<Vector3>(GetPropertyValue<object>(afterWalls[2], "Data"), "endPoint").x, Is.EqualTo(12f).Within(0.0001f));
    }

    [Test]
    public void UpdateOpeningVisual_DoesNotOverlayDoorMaterial_WhenDoorPrefabExists()
    {
        Type managerType = GetAssemblyType("WallOpeningPlacementManager");
        Type containerType = GetAssemblyType("WallOpeningContainer");
        Type openingType = GetAssemblyType("WallOpening");
        Type wallVisualStateType = GetAssemblyType("WallVisualState");
        Type catalogType = GetAssemblyType("OpeningTypeCatalog");
        Type catalogItemType = GetAssemblyType("OpeningTypeCatalogItem");
        Type openingPlacementType = managerType.GetNestedType("OpeningPlacementType", BindingFlags.Public);

        Component manager = CreateComponent("OpeningManager", managerType);
        Component container = AddComponent(CreateGameObject("OpeningContainer"), containerType);
        object visualState = Activator.CreateInstance(wallVisualStateType);
        containerType.GetMethod("Initialize")?.Invoke(
            container,
            new object[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(4f, 0f, 0f),
                0.1f,
                3f,
                1.5f,
                visualState,
                1,
                2,
                false,
                false,
                false,
                false,
            });

        Material prefabMaterial = new Material(Shader.Find("Standard"));
        createdObjects.Add(prefabMaterial);
        GameObject doorPrefab = CreateGameObject("DoorPrefab");
        MeshRenderer prefabRenderer = doorPrefab.AddComponent<MeshRenderer>();
        doorPrefab.AddComponent<MeshFilter>();
        prefabRenderer.sharedMaterial = prefabMaterial;

        ScriptableObject catalog = ScriptableObject.CreateInstance(catalogType);
        createdObjects.Add(catalog);
        object catalogItem = Activator.CreateInstance(catalogItemType);
        object doorEnumValue = Enum.Parse(openingPlacementType, "Door");
        SetPrivateField(catalogItem, "openingType", doorEnumValue);
        SetPrivateField(catalogItem, "typeKey", "DoorA");
        SetPrivateField(catalogItem, "displayName", "Door A");
        SetPrivateField(catalogItem, "modelPrefab", doorPrefab);
        GetPrivateField<System.Collections.IList>(catalog, "items").Add(catalogItem);
        SetPrivateField(manager, "openingTypeCatalog", catalog);

        Component opening = AddComponent(CreateChildGameObject(container.transform, "Door"), openingType);
        openingType.GetMethod("Initialize")?.Invoke(
            opening,
            new object[]
            {
                manager,
                container,
                doorEnumValue,
                "DoorA",
                string.Empty,
                false,
                false,
                2f,
                1f,
                2f,
                0.1f,
                0f,
            });

        InvokePrivate(manager, "UpdateOpeningVisual", container, opening, 0, null);

        MeshRenderer openingRenderer = ((Component)opening).GetComponent<MeshRenderer>();
        MeshRenderer restoredPrefabRenderer = null;
        MeshRenderer[] renderers = ((Component)opening).GetComponentsInChildren<MeshRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != openingRenderer)
            {
                restoredPrefabRenderer = renderers[i];
                break;
            }
        }

        Assert.That(openingRenderer.enabled, Is.False);
        Assert.That(restoredPrefabRenderer, Is.Not.Null);
        Assert.That(restoredPrefabRenderer.sharedMaterial, Is.SameAs(prefabMaterial));
    }

    [Test]
    public void UpdateOpeningVisual_DoesNotOverlayWindowMaterial_WhenWindowPrefabExistsOnRotatedWall()
    {
        Type managerType = GetAssemblyType("WallOpeningPlacementManager");
        Type containerType = GetAssemblyType("WallOpeningContainer");
        Type openingType = GetAssemblyType("WallOpening");
        Type wallVisualStateType = GetAssemblyType("WallVisualState");
        Type catalogType = GetAssemblyType("OpeningTypeCatalog");
        Type catalogItemType = GetAssemblyType("OpeningTypeCatalogItem");
        Type openingPlacementType = managerType.GetNestedType("OpeningPlacementType", BindingFlags.Public);

        Component manager = CreateComponent("OpeningManager", managerType);
        Component container = AddComponent(CreateGameObject("OpeningContainer"), containerType);
        object visualState = Activator.CreateInstance(wallVisualStateType);
        containerType.GetMethod("Initialize")?.Invoke(
            container,
            new object[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(4f, 0f, 4f),
                0.2f,
                2.4f,
                1.5f,
                visualState,
                1,
                2,
                false,
                false,
                false,
                false,
            });

        Material prefabMaterial = new Material(Shader.Find("Standard"));
        createdObjects.Add(prefabMaterial);
        GameObject windowPrefab = CreateGameObject("WindowPrefab");
        MeshRenderer prefabRenderer = windowPrefab.AddComponent<MeshRenderer>();
        windowPrefab.AddComponent<MeshFilter>();
        prefabRenderer.sharedMaterial = prefabMaterial;

        ScriptableObject catalog = ScriptableObject.CreateInstance(catalogType);
        createdObjects.Add(catalog);
        object catalogItem = Activator.CreateInstance(catalogItemType);
        object windowEnumValue = Enum.Parse(openingPlacementType, "Window");
        SetPrivateField(catalogItem, "openingType", windowEnumValue);
        SetPrivateField(catalogItem, "typeKey", "WindowA");
        SetPrivateField(catalogItem, "displayName", "Window A");
        SetPrivateField(catalogItem, "modelPrefab", windowPrefab);
        GetPrivateField<System.Collections.IList>(catalog, "items").Add(catalogItem);
        SetPrivateField(manager, "openingTypeCatalog", catalog);

        Component opening = AddComponent(CreateChildGameObject(container.transform, "Window"), openingType);
        openingType.GetMethod("Initialize")?.Invoke(
            opening,
            new object[]
            {
                manager,
                container,
                windowEnumValue,
                string.Empty,
                "WindowA",
                false,
                false,
                2f,
                1f,
                1.2f,
                0.2f,
                0.8f,
            });

        InvokePrivate(manager, "UpdateOpeningVisual", container, opening, 0, null);

        MeshRenderer openingRenderer = ((Component)opening).GetComponent<MeshRenderer>();
        MeshRenderer restoredPrefabRenderer = null;
        MeshRenderer[] renderers = ((Component)opening).GetComponentsInChildren<MeshRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != openingRenderer)
            {
                restoredPrefabRenderer = renderers[i];
                break;
            }
        }

        Assert.That(openingRenderer.enabled, Is.False);
        Assert.That(restoredPrefabRenderer, Is.Not.Null);
        Assert.That(restoredPrefabRenderer.sharedMaterial, Is.SameAs(prefabMaterial));
    }

    [Test]
    public void UpdateOpeningVisual_ScalesDoorModelFromReferenceSize()
    {
        Type managerType = GetAssemblyType("WallOpeningPlacementManager");
        Type containerType = GetAssemblyType("WallOpeningContainer");
        Type openingType = GetAssemblyType("WallOpening");
        Type wallVisualStateType = GetAssemblyType("WallVisualState");
        Type catalogType = GetAssemblyType("OpeningTypeCatalog");
        Type catalogItemType = GetAssemblyType("OpeningTypeCatalogItem");
        Type openingPlacementType = managerType.GetNestedType("OpeningPlacementType", BindingFlags.Public);

        Component manager = CreateComponent("OpeningManager", managerType);
        Component container = AddComponent(CreateGameObject("OpeningContainer"), containerType);
        object visualState = Activator.CreateInstance(wallVisualStateType);
        containerType.GetMethod("Initialize")?.Invoke(
            container,
            new object[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(4f, 0f, 0f),
                0.2f,
                2.4f,
                1.5f,
                visualState,
                1,
                2,
                false,
                false,
                false,
                false,
            });

        GameObject doorPrefab = CreateGameObject("DoorPrefab");
        doorPrefab.AddComponent<MeshRenderer>();
        doorPrefab.AddComponent<MeshFilter>();

        ScriptableObject catalog = ScriptableObject.CreateInstance(catalogType);
        createdObjects.Add(catalog);
        object catalogItem = Activator.CreateInstance(catalogItemType);
        object doorEnumValue = Enum.Parse(openingPlacementType, "Door");
        SetPrivateField(catalogItem, "openingType", doorEnumValue);
        SetPrivateField(catalogItem, "typeKey", "DoorA");
        SetPrivateField(catalogItem, "displayName", "Door A");
        SetPrivateField(catalogItem, "modelPrefab", doorPrefab);
        SetPrivateField(catalogItem, "referenceSize", new Vector3(0.4f, 1.2f, 1f));
        GetPrivateField<System.Collections.IList>(catalog, "items").Add(catalogItem);
        SetPrivateField(manager, "openingTypeCatalog", catalog);

        Component opening = AddComponent(CreateChildGameObject(container.transform, "Door"), openingType);
        openingType.GetMethod("Initialize")?.Invoke(
            opening,
            new object[]
            {
                manager,
                container,
                doorEnumValue,
                "DoorA",
                string.Empty,
                false,
                false,
                2f,
                2f,
                2.4f,
                0.2f,
                0f,
            });
        Transform legacyModelRoot = CreateChildGameObject(((Component)opening).transform, "ModelRoot").transform;
        CreateChildGameObject(legacyModelRoot, "ModelScaleRoot");

        InvokePrivate(manager, "UpdateOpeningVisual", container, opening, 0, null);

        Transform modelRotationRoot = ((Component)opening).transform.Find("ModelRoot/ModelRotationRoot");
        Transform modelScaleRoot = modelRotationRoot != null ? modelRotationRoot.Find("ModelScaleRoot") : null;
        Assert.That(modelRotationRoot, Is.Not.Null);
        Assert.That(modelScaleRoot, Is.Not.Null);
        Assert.That(modelScaleRoot.parent, Is.EqualTo(modelRotationRoot));
        Assert.That(((Component)opening).transform.Find("ModelRoot/ModelScaleRoot"), Is.Null);
        Assert.That(modelScaleRoot.localScale.x, Is.EqualTo(5f).Within(0.0001f));
        Assert.That(modelScaleRoot.localScale.y, Is.EqualTo(2f).Within(0.0001f));
        Assert.That(modelScaleRoot.localScale.z, Is.EqualTo(0.2f).Within(0.0001f));
    }

    [Test]
    public void UpdateOpeningVisual_MapsModelWidthAxisAlongRotatedWall()
    {
        Type managerType = GetAssemblyType("WallOpeningPlacementManager");
        Type containerType = GetAssemblyType("WallOpeningContainer");
        Type openingType = GetAssemblyType("WallOpening");
        Type wallVisualStateType = GetAssemblyType("WallVisualState");
        Type catalogType = GetAssemblyType("OpeningTypeCatalog");
        Type catalogItemType = GetAssemblyType("OpeningTypeCatalogItem");
        Type openingPlacementType = managerType.GetNestedType("OpeningPlacementType", BindingFlags.Public);

        Component manager = CreateComponent("OpeningManager", managerType);
        Component container = AddComponent(CreateGameObject("OpeningContainer"), containerType);
        object visualState = Activator.CreateInstance(wallVisualStateType);
        containerType.GetMethod("Initialize")?.Invoke(
            container,
            new object[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(4f, 0f, 4f),
                0.2f,
                2.4f,
                1.5f,
                visualState,
                1,
                2,
                false,
                false,
                false,
                false,
            });

        GameObject doorPrefab = CreateGameObject("DoorPrefab");
        Transform widthAxisProbe = CreateChildGameObject(doorPrefab.transform, "WidthAxisProbe").transform;
        widthAxisProbe.localPosition = Vector3.right;

        ScriptableObject catalog = ScriptableObject.CreateInstance(catalogType);
        createdObjects.Add(catalog);
        object catalogItem = Activator.CreateInstance(catalogItemType);
        object doorEnumValue = Enum.Parse(openingPlacementType, "Door");
        SetPrivateField(catalogItem, "openingType", doorEnumValue);
        SetPrivateField(catalogItem, "typeKey", "DoorA");
        SetPrivateField(catalogItem, "displayName", "Door A");
        SetPrivateField(catalogItem, "modelPrefab", doorPrefab);
        SetPrivateField(catalogItem, "referenceSize", new Vector3(1f, 1f, 1f));
        GetPrivateField<System.Collections.IList>(catalog, "items").Add(catalogItem);
        SetPrivateField(manager, "openingTypeCatalog", catalog);

        Component opening = AddComponent(CreateChildGameObject(container.transform, "Door"), openingType);
        openingType.GetMethod("Initialize")?.Invoke(
            opening,
            new object[]
            {
                manager,
                container,
                doorEnumValue,
                "DoorA",
                string.Empty,
                false,
                false,
                2f,
                2f,
                2.4f,
                0.2f,
                0f,
            });

        InvokePrivate(manager, "UpdateOpeningVisual", container, opening, 0, null);

        Transform restoredProbe = ((Component)opening).transform.Find("ModelRoot/ModelRotationRoot/ModelScaleRoot/DoorPrefab/WidthAxisProbe");
        Assert.That(restoredProbe, Is.Not.Null);

        Vector3 widthDirection = restoredProbe.position - ((Component)opening).transform.position;
        widthDirection.y = 0f;
        widthDirection.Normalize();

        Vector3 wallDirection = ((Component)container).GetType().GetProperty("WallDirection") != null
            ? (Vector3)((Component)container).GetType().GetProperty("WallDirection").GetValue(container)
            : Vector3.zero;
        Assert.That(Vector3.Dot(widthDirection, wallDirection), Is.GreaterThan(0.99f));
    }

    [TestCase(false, "Auto", false)]
    [TestCase(true, "Auto", true)]
    [TestCase(false, "Flipped", true)]
    [TestCase(true, "Normal", false)]
    public void UpdateOpeningVisual_TurnsOpeningFrontAwayFromRoomUnlessSetManually(bool roomOnRight, string facingMode, bool expectedFlipped)
    {
        Type managerType = GetAssemblyType("WallOpeningPlacementManager");
        Type containerType = GetAssemblyType("WallOpeningContainer");
        Type openingType = GetAssemblyType("WallOpening");
        Type roomManagerType = GetAssemblyType("RoomManager");
        Type openingPlacementType = managerType.GetNestedType("OpeningPlacementType", BindingFlags.Public);

        Component manager = CreateComponent("OpeningManager", managerType);
        Component roomManager = CreateComponent("RoomManager", roomManagerType);
        SetPrivateField(manager, "roomManager", roomManager);
        ScriptableObject emptyCatalog = ScriptableObject.CreateInstance(GetAssemblyType("OpeningTypeCatalog"));
        createdObjects.Add(emptyCatalog);
        SetPrivateField(manager, "openingTypeCatalog", emptyCatalog);

        // The wall is drawn along +X, so its right-hand side is -Z.
        float roomZ = roomOnRight ? -3f : 3f;
        List<Vector3> roomPolygon = new List<Vector3>
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(4f, 0f, 0f),
            new Vector3(4f, 0f, roomZ),
            new Vector3(0f, 0f, roomZ),
        };
        roomManagerType.GetMethod("CreateRoomForWorkStateLoad")?.Invoke(roomManager, new object[] { roomPolygon, null, true });

        Component container = AddComponent(CreateGameObject("OpeningContainer"), containerType);
        containerType.GetMethod("Initialize")?.Invoke(
            container,
            new object[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(4f, 0f, 0f),
                0.2f,
                2.4f,
                1.5f,
                Activator.CreateInstance(GetAssemblyType("WallVisualState")),
                1,
                2,
                false,
                false,
                false,
                false,
            });

        object windowEnumValue = Enum.Parse(openingPlacementType, "Window");
        Component opening = AddComponent(CreateChildGameObject(container.transform, "Window"), openingType);
        openingType.GetMethod("Initialize")?.Invoke(
            opening,
            new object[]
            {
                manager,
                container,
                windowEnumValue,
                string.Empty,
                "FacingTestWindow",
                false,
                false,
                2f,
                1f,
                1.2f,
                0.2f,
                0.9f,
            });
        openingType.GetMethod("SetFacingMode")?.Invoke(opening, new[] { Enum.Parse(GetAssemblyType("OpeningFacingMode"), facingMode) });

        InvokePrivate(manager, "UpdateOpeningVisual", container, opening, 0, null);

        Assert.That(GetPropertyValue<bool>(opening, "IsFacingFlipped"), Is.EqualTo(expectedFlipped));
        // The front is the opening's local +X: -Z (right of +X) normally, +Z when flipped.
        Vector3 front = ((Component)opening).transform.right;
        Assert.That(front.z, Is.EqualTo(expectedFlipped ? 1f : -1f).Within(0.0001f));
        Vector3 widthDirection = ((Component)opening).transform.forward;
        Assert.That(Mathf.Abs(widthDirection.x), Is.EqualTo(1f).Within(0.0001f));
    }

    [Test]
    public void UpdateOpeningVisual_ResetsImportedPivotYaw()
    {
        Type managerType = GetAssemblyType("WallOpeningPlacementManager");
        Type containerType = GetAssemblyType("WallOpeningContainer");
        Type openingType = GetAssemblyType("WallOpening");
        Type wallVisualStateType = GetAssemblyType("WallVisualState");
        Type catalogType = GetAssemblyType("OpeningTypeCatalog");
        Type catalogItemType = GetAssemblyType("OpeningTypeCatalogItem");
        Type openingPlacementType = managerType.GetNestedType("OpeningPlacementType", BindingFlags.Public);

        Component manager = CreateComponent("OpeningManager", managerType);
        Component container = AddComponent(CreateGameObject("OpeningContainer"), containerType);
        object visualState = Activator.CreateInstance(wallVisualStateType);
        containerType.GetMethod("Initialize")?.Invoke(
            container,
            new object[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(4f, 0f, 0f),
                0.2f,
                2.4f,
                1.5f,
                visualState,
                1,
                2,
                false,
                false,
                false,
                false,
            });

        GameObject doorPrefab = CreateGameObject("DoorPrefab");
        Transform pivot = CreateChildGameObject(doorPrefab.transform, "Pivot").transform;
        pivot.localRotation = Quaternion.Euler(0f, 9f, 0f);
        CreateChildGameObject(pivot, "DoorPanel");

        ScriptableObject catalog = ScriptableObject.CreateInstance(catalogType);
        createdObjects.Add(catalog);
        object catalogItem = Activator.CreateInstance(catalogItemType);
        object doorEnumValue = Enum.Parse(openingPlacementType, "Door");
        SetPrivateField(catalogItem, "openingType", doorEnumValue);
        SetPrivateField(catalogItem, "typeKey", "DoorA");
        SetPrivateField(catalogItem, "displayName", "Door A");
        SetPrivateField(catalogItem, "modelPrefab", doorPrefab);
        GetPrivateField<System.Collections.IList>(catalog, "items").Add(catalogItem);
        SetPrivateField(manager, "openingTypeCatalog", catalog);

        Component opening = AddComponent(CreateChildGameObject(container.transform, "Door"), openingType);
        openingType.GetMethod("Initialize")?.Invoke(
            opening,
            new object[]
            {
                manager,
                container,
                doorEnumValue,
                "DoorA",
                string.Empty,
                false,
                false,
                2f,
                2f,
                2.4f,
                0.2f,
                0f,
            });

        InvokePrivate(manager, "UpdateOpeningVisual", container, opening, 0, null);

        Transform restoredPivot = ((Component)opening).transform.Find("ModelRoot/ModelRotationRoot/ModelScaleRoot/DoorPrefab/Pivot");
        Assert.That(restoredPivot, Is.Not.Null);
        Assert.That(NormalizeAngle(restoredPivot.localEulerAngles.y), Is.EqualTo(0f).Within(0.0001f));
    }

    [Test]
    public void ParametricOpeningModel_StretchesRailingRailsWithoutScalingVerticalBars()
    {
        GameObject root = CreateRailingFixture(out Component parametric, out Transform topRail);

        ApplyParametricOpeningSize(parametric, new Vector3(24f, 24f, 0.5f), new Vector3(18f, 21f, 1.4f));

        Assert.That(topRail.localScale.x, Is.EqualTo(24f / 18f).Within(0.0001f));
        Assert.That(topRail.localScale.y, Is.EqualTo(1f).Within(0.0001f));
        Assert.That(topRail.localScale.z, Is.EqualTo(1f).Within(0.0001f));
        List<Transform> bars = CollectActiveRailingBars(root.transform);
        Assert.That(bars, Is.Not.Empty);
        for (int i = 0; i < bars.Count; i++)
        {
            Assert.That(bars[i].localScale, Is.EqualTo(Vector3.one), bars[i].name);
        }
    }

    // Authored pitch is 1.2 and each post sits 0.14 inside the opening edge, so the span between posts is width - 0.28.
    [TestCase(24f, 19, 1.06f)]
    [TestCase(18f, 14, 1.06f)]
    [TestCase(15f, 12, 0.76f)]
    [TestCase(10f, 8, 0.66f)]
    public void ParametricOpeningModel_KeepsRailingBarPitchConstantAcrossWidths(float width, int expectedBarCount, float expectedEndGap)
    {
        const float Pitch = 1.2f;
        const float PostInset = 0.14f;
        GameObject root = CreateRailingFixture(out Component parametric, out _);

        ApplyParametricOpeningSize(parametric, new Vector3(width, 24f, 0.5f), new Vector3(18f, 21f, 1.4f));

        List<Transform> bars = CollectActiveRailingBars(root.transform);
        Assert.That(bars, Has.Count.EqualTo(expectedBarCount));
        for (int i = 1; i < bars.Count; i++)
        {
            Assert.That(bars[i].localPosition.x - bars[i - 1].localPosition.x, Is.EqualTo(Pitch).Within(0.0001f));
            Assert.That(bars[i].localPosition.y, Is.EqualTo(bars[0].localPosition.y).Within(0.0001f));
            Assert.That(bars[i].localPosition.z, Is.EqualTo(bars[0].localPosition.z).Within(0.0001f));
        }

        Transform leftPost = root.transform.Find("Fixed_Railing_Left_Post");
        Transform rightPost = root.transform.Find("Fixed_Railing_Right_Post");
        Assert.That(leftPost.localPosition.x, Is.EqualTo(-width * 0.5f + PostInset).Within(0.0001f));
        Assert.That(rightPost.localPosition.x, Is.EqualTo(width * 0.5f - PostInset).Within(0.0001f));
        float leftGap = bars[0].localPosition.x - leftPost.localPosition.x;
        float rightGap = rightPost.localPosition.x - bars[bars.Count - 1].localPosition.x;
        Assert.That(leftGap, Is.EqualTo(expectedEndGap).Within(0.0001f));
        Assert.That(rightGap, Is.EqualTo(expectedEndGap).Within(0.0001f));
        Assert.That(leftGap, Is.GreaterThan(Pitch * 0.5f).And.LessThanOrEqualTo(Pitch + 0.0001f));
    }

    [Test]
    public void ParametricOpeningModel_ReusesGeneratedRailingBarsWhenWidthShrinks()
    {
        GameObject root = CreateRailingFixture(out Component parametric, out _);

        ApplyParametricOpeningSize(parametric, new Vector3(24f, 24f, 0.5f), new Vector3(18f, 21f, 1.4f));
        ApplyParametricOpeningSize(parametric, new Vector3(15f, 24f, 0.5f), new Vector3(18f, 21f, 1.4f));
        ApplyParametricOpeningSize(parametric, new Vector3(24f, 24f, 0.5f), new Vector3(18f, 21f, 1.4f));

        int generatedCount = 0;
        foreach (Transform child in root.transform)
        {
            if (child.name.StartsWith("Generated_Railing_Vertical_Bar_", StringComparison.Ordinal))
            {
                generatedCount++;
            }
        }

        Assert.That(generatedCount, Is.EqualTo(1));
        Assert.That(CollectActiveRailingBars(root.transform), Has.Count.EqualTo(19));
    }

    // Mirrors B001_1: posts at +-8.86 for an 18-unit reference width, 14 active bars and 4 spare inactive bars at a 1.2 pitch.
    private GameObject CreateRailingFixture(out Component parametric, out Transform topRail)
    {
        Type parametricType = GetAssemblyType("ParametricOpeningModel");
        GameObject root = CreateGameObject("BalconyPrefab");
        parametric = root.AddComponent(parametricType);

        topRail = CreateChildGameObject(root.transform, "Stretch_Railing_Top_Rail").transform;
        topRail.localPosition = new Vector3(0f, -0.48f, 0.72f);
        CreateChildGameObject(root.transform, "Fixed_Railing_Left_Post").transform.localPosition = new Vector3(-8.86f, -0.72f, -0.78f);
        CreateChildGameObject(root.transform, "Fixed_Railing_Right_Post").transform.localPosition = new Vector3(8.86f, -0.72f, -0.78f);
        for (int i = 0; i < 18; i++)
        {
            GameObject bar = CreateChildGameObject(root.transform, $"Fixed_Railing_Vertical_Bar_{i + 1:00}");
            bar.transform.localPosition = new Vector3(-7.55f + 1.2f * i, -0.72f, -0.78f);
            bar.SetActive(i < 14);
        }

        return root;
    }

    private static void ApplyParametricOpeningSize(Component parametric, Vector3 targetSize, Vector3 referenceSize)
    {
        MethodInfo applyOpeningSize = parametric.GetType().GetMethod(
            "ApplyOpeningSize",
            new[] { typeof(Vector3), typeof(Vector3) });
        Assert.That(applyOpeningSize, Is.Not.Null);
        applyOpeningSize.Invoke(parametric, new object[] { targetSize, referenceSize });
    }

    private static List<Transform> CollectActiveRailingBars(Transform root)
    {
        List<Transform> bars = new List<Transform>();
        foreach (Transform child in root)
        {
            if (child.gameObject.activeSelf && child.name.Contains("Railing_Vertical_Bar"))
            {
                bars.Add(child);
            }
        }

        bars.Sort((left, right) => left.localPosition.x.CompareTo(right.localPosition.x));
        return bars;
    }

    [Test]
    public void ParametricOpeningModel_WhiteGlassFrameDoor_ResizesRailsFromAuthoredRailSize()
    {
        Type parametricType = GetAssemblyType("ParametricOpeningModel");
        GameObject root = CreateGameObject("WhiteGlassFrameDoorPrefab");
        Component parametric = root.AddComponent(parametricType);

        Transform topRail = CreateChildGameObject(root.transform, "Stretch_Top_Rail").transform;
        topRail.localScale = Vector3.one;
        Transform bottomRail = CreateChildGameObject(root.transform, "Stretch_Bottom_Rail").transform;
        bottomRail.localScale = Vector3.one;

        string profileKey = (string)parametricType.GetField("WhiteGlassFrameDoorProfile")?.GetValue(null);
        parametricType.GetMethod(
                "ApplyOpeningSize",
                new[] { typeof(Vector3), typeof(Vector3), typeof(bool), typeof(string) })
            ?.Invoke(
                parametric,
                new object[]
                {
                    new Vector3(12f, 1f, 8f),
                    new Vector3(10f, 1f, 6f),
                    false,
                    profileKey,
                });

        float expectedRailScaleX = (12f - 0.45f * 2f) / (10f - 0.45f * 2f);
        Assert.That(topRail.localScale.x, Is.EqualTo(expectedRailScaleX).Within(0.0001f));
        Assert.That(topRail.localScale.y, Is.EqualTo(1f).Within(0.0001f));
        Assert.That(topRail.localScale.z, Is.EqualTo(1f).Within(0.0001f));
        Assert.That(bottomRail.localScale.x, Is.EqualTo(expectedRailScaleX).Within(0.0001f));
        Assert.That(bottomRail.localScale.y, Is.EqualTo(1f).Within(0.0001f));
        Assert.That(bottomRail.localScale.z, Is.EqualTo(1f).Within(0.0001f));
    }

    [Test]
    public void SelectOpening_IgnoresOpening_WhenNotInDetailEditMode()
    {
        Type managerType = GetAssemblyType("WallOpeningPlacementManager");
        Type modeManagerType = GetAssemblyType("ModeManager");
        Type openingType = GetAssemblyType("WallOpening");

        Component manager = CreateComponent("OpeningManager", managerType);
        Component modeManager = CreateComponent("ModeManager", modeManagerType);
        modeManagerType.GetMethod("SetMode")?.Invoke(modeManager, new object[] { Enum.Parse(GetAssemblyType("EditorMode"), "RoomCreate") });
        SetPrivateField(manager, "modeManager", modeManager);

        Component opening = AddComponent(CreateGameObject("Door"), openingType);

        managerType.GetMethod("SelectOpening")?.Invoke(manager, new object[] { opening });

        object selectedOpening = managerType.GetProperty("SelectedOpening")?.GetValue(manager);
        Assert.That(selectedOpening, Is.Null);
    }

    [Test]
    public void ApplyLayoutSnapshot_DeactivatesRemovedStandaloneWallImmediately()
    {
        Type managerType = GetAssemblyType("WallOpeningPlacementManager");
        Type wallType = GetAssemblyType("Wall");
        Type wallDataType = GetAssemblyType("WallData");
        Type snapshotType = GetAssemblyType("OpeningLayoutSnapshot");
        Type sceneHierarchyModelType = GetAssemblyType("SceneHierarchyTreeModel");

        Component manager = CreateComponent("OpeningManager", managerType);
        GameObject wallRoot = CreateGameObject("WallRoot");
        SetPrivateField(manager, "wallRoot", wallRoot.transform);

        Component wall = AddComponent(CreateChildGameObject(wallRoot.transform, "wall04"), wallType);
        object wallData = Activator.CreateInstance(
            wallDataType,
            new Vector3(0f, 0f, 0f),
            new Vector3(4f, 0f, 0f),
            0.2f,
            2.4f,
            1.2f);
        wallType.GetMethod("Initialize")?.Invoke(wall, new[] { wallData });

        object currentSnapshot = managerType.GetMethod("CaptureLayoutSnapshot", new[] { wallType })
            ?.Invoke(manager, new object[] { wall });
        object emptyTargetSnapshot = Activator.CreateInstance(snapshotType);

        managerType.GetMethod("ApplyLayoutSnapshot")?.Invoke(manager, new[] { emptyTargetSnapshot, currentSnapshot });

        Assert.That(wall == null || !wall.gameObject.activeInHierarchy, Is.True);

        object hierarchyRows = sceneHierarchyModelType.GetMethod("BuildRows")
            ?.Invoke(null, new object[] { wallRoot.transform, null });
        Assert.That(((System.Collections.ICollection)hierarchyRows).Count, Is.EqualTo(0));
    }

    private Component CreateComponent(string name, Type componentType)
    {
        return AddComponent(CreateGameObject(name), componentType);
    }

    private GameObject CreateGameObject(string name)
    {
        GameObject gameObject = new GameObject(name);
        createdObjects.Add(gameObject);
        return gameObject;
    }

    private GameObject CreateChildGameObject(Transform parent, string name)
    {
        GameObject gameObject = CreateGameObject(name);
        gameObject.transform.SetParent(parent, false);
        return gameObject;
    }

    private static Component AddComponent(GameObject gameObject, Type componentType)
    {
        return gameObject.AddComponent(componentType);
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.That(field, Is.Not.Null);
        field.SetValue(target, value);
    }

    private static T GetPrivateField<T>(object target, string fieldName)
    {
        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.That(field, Is.Not.Null);
        return (T)field.GetValue(target);
    }

    private static void InvokePrivate(object target, string methodName, params object[] args)
    {
        MethodInfo method = ResolvePrivateMethod(target.GetType(), methodName, args);
        Assert.That(method, Is.Not.Null);
        method.Invoke(target, args);
    }

    private static MethodInfo ResolvePrivateMethod(Type targetType, string methodName, object[] args)
    {
        MethodInfo[] methods = targetType.GetMethods(BindingFlags.Instance | BindingFlags.NonPublic);
        for (int i = 0; i < methods.Length; i++)
        {
            MethodInfo method = methods[i];
            if (method.Name != methodName)
            {
                continue;
            }

            ParameterInfo[] parameters = method.GetParameters();
            if (parameters.Length != args.Length)
            {
                continue;
            }

            bool matches = true;
            for (int j = 0; j < parameters.Length; j++)
            {
                if (args[j] != null && !parameters[j].ParameterType.IsInstanceOfType(args[j]))
                {
                    matches = false;
                    break;
                }
            }

            if (matches)
            {
                return method;
            }
        }

        return null;
    }

    private static T GetPropertyValue<T>(object target, string propertyName)
    {
        PropertyInfo property = target.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
        Assert.That(property, Is.Not.Null);
        return (T)property.GetValue(target);
    }

    private static float NormalizeAngle(float value)
    {
        while (value > 180f)
        {
            value -= 360f;
        }

        while (value < -180f)
        {
            value += 360f;
        }

        return value;
    }
}
