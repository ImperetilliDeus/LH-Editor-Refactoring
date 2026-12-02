using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using static TestReflection;

// Characterization tests for wall vertex-handle dragging in HandleManager. They pin what the code does today;
// the drag is driven through the private pending -> begin -> apply -> end methods, plus two tests that go through
// HandleEditorInput. Units: one unit is 100 mm, so the default minimum side wall next to an opening is 1.0.
public class HandleManagerDragTests
{
    private const float Tolerance = 1e-3f;
    private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private readonly List<UnityEngine.Object> createdObjects = new List<UnityEngine.Object>();
    private Camera camera;
    private Canvas canvas;
    private GameObject wallRootObject;
    private Component handleManager;
    private Component openingManager;
    private int wallCounter;

    private static Type WallType => GetAssemblyType("Wall");
    private static Type ContainerType => GetAssemblyType("WallOpeningContainer");
    private static Type OpeningType => GetAssemblyType("WallOpening");

    [SetUp]
    public void SetUp()
    {
        GameObject cameraObject = CreateGameObject("Camera");
        camera = cameraObject.AddComponent<Camera>();
        camera.orthographic = true;
        camera.transform.position = new Vector3(2f, 10f, 2f);
        camera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

        GameObject canvasObject = CreateGameObject("HandleCanvas");
        canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        wallRootObject = CreateGameObject("WallRoot");

        GameObject managerObject = CreateGameObject("HandleManager");
        handleManager = managerObject.AddComponent(GetAssemblyType("HandleManager"));
        SetField(handleManager, "mainCamera", camera);
        SetField(handleManager, "targetCanvas", canvas);
        SetField(handleManager, "wallRoot", wallRootObject.transform);

        // Reset() may have bound scene objects; the drag must run against nothing but this fixture.
        SetField(handleManager, "snapManager", null);
        SetField(handleManager, "wallLengthDisplay", null);
        SetField(handleManager, "modeManager", null);
        SetField(handleManager, "roomManager", null);
        SetField(handleManager, "wallOpeningPlacementManager", null);

        Invoke(handleManager, "RefreshDragPlane");
    }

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

    // ---- Plain walls ----

    [Test]
    public void CornerDrag_MovesSharedEndpointOfBothWalls_AndLeavesOtherEndpointsUntouched()
    {
        Component first = CreateWall(new Vector3(0f, 0f, 0f), new Vector3(4f, 0f, 0f), 1, 2);
        Component second = CreateWall(new Vector3(4f, 0f, 0f), new Vector3(4f, 0f, 4f), 2, 3);
        Assert.That(GroupCount(), Is.EqualTo(3));

        BeginDrag(2);
        DragTo(new Vector3(5f, 0f, 1f));

        AssertXZ(StartOf(first), 0f, 0f);
        AssertXZ(EndOf(first), 5f, 1f);
        AssertXZ(StartOf(second), 5f, 1f);
        AssertXZ(EndOf(second), 4f, 4f);
        AssertXZ(GroupPoint(GetGroup(2)), 5f, 1f);
        Assert.That(GroupCount(), Is.EqualTo(3));
    }

    [Test]
    public void CornerDrag_ThroughInputFrames_MovesBothWallsToPointerPosition()
    {
        Component first = CreateWall(new Vector3(0f, 0f, 0f), new Vector3(4f, 0f, 0f), 1, 2);
        Component second = CreateWall(new Vector3(4f, 0f, 0f), new Vector3(4f, 0f, 4f), 2, 3);

        Vector2 press = ToUnityScreenPoint(camera, new Vector3(4f, 0f, 0f));
        Vector2 target = ToUnityScreenPoint(camera, new Vector3(5f, 0f, 1f));

        SendFrame(press, pressedThisFrame: true, releasedThisFrame: false, pressed: true);
        Assert.That(Read<bool>(handleManager, "IsDraggingHandle"), Is.False, "Pressing alone must not start a drag.");

        SendFrame(target, pressedThisFrame: false, releasedThisFrame: false, pressed: true);
        Assert.That(Read<bool>(handleManager, "IsDraggingHandle"), Is.True);
        AssertXZ(EndOf(first), 5f, 1f);
        AssertXZ(StartOf(second), 5f, 1f);

        SendFrame(target, pressedThisFrame: false, releasedThisFrame: true, pressed: false);
        Assert.That(Read<bool>(handleManager, "IsDraggingHandle"), Is.False);
        AssertXZ(EndOf(first), 5f, 1f);
        AssertXZ(StartOf(second), 5f, 1f);
    }

    [Test]
    public void ReleaseNearAnotherVertex_MergesVertexIdsAndReducesGroupCount()
    {
        Component first = CreateWall(new Vector3(0f, 0f, 0f), new Vector3(4f, 0f, 0f), 1, 2);
        Component second = CreateWall(new Vector3(6f, 0f, 0f), new Vector3(6f, 0f, 4f), 3, 4);
        Assert.That(GroupCount(), Is.EqualTo(4));

        BeginDrag(3);
        DragTo(new Vector3(4.05f, 0f, 0f));
        EndDrag();

        Assert.That(Read<int>(second, "StartVertexId"), Is.EqualTo(2));
        Assert.That(Read<int>(first, "EndVertexId"), Is.EqualTo(2));
        Assert.That(GroupCount(), Is.EqualTo(3));
        Assert.That(GetGroup(3), Is.Null);
        Assert.That(GroupEndpointCount(GetGroup(2)), Is.EqualTo(2));
        Assert.That(Read<bool>(handleManager, "IsDraggingHandle"), Is.False);

        // The dropped endpoint lands exactly on the vertex it merged into, so the walls really touch.
        AssertXZ(StartOf(second), 4f, 0f);
        AssertXZ(EndOf(first), 4f, 0f);
        AssertXZ(GroupPoint(GetGroup(2)), 4f, 0f);
    }

    [Test]
    public void ContainerOuterEnd_ReleasedNearAnotherVertex_MovesOntoItAndKeepsTheMerge()
    {
        CreateOpeningManager();
        Component container = CreateContainer(new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), 11, 12, false, false, 5f, 2f);
        Component wall = CreateWall(new Vector3(12f, 0f, 0f), new Vector3(12f, 0f, 4f), 21, 22);

        BeginDrag(12);
        DragTo(new Vector3(11.95f, 0f, 0.05f));
        EndDrag();

        AssertXZ(Read<Vector3>(container, "WallEnd"), 12f, 0f);
        Assert.That(Read<int>(container, "OuterEndVertexId"), Is.EqualTo(21));
        AssertXZ(EndOf(FindWallByEndVertex(container, 21)), 12f, 0f);
        Assert.That(Read<int>(wall, "StartVertexId"), Is.EqualTo(21));
        Assert.That(GetGroup(12), Is.Null);
        Assert.That(GroupEndpointCount(GetGroup(21)), Is.EqualTo(2));
        Assert.That(OpeningCenter(container), Is.EqualTo(5f).Within(Tolerance));
    }

    [Test]
    public void ReleaseFarFromOtherVertices_DoesNotMerge()
    {
        Component first = CreateWall(new Vector3(0f, 0f, 0f), new Vector3(4f, 0f, 0f), 1, 2);
        Component second = CreateWall(new Vector3(6f, 0f, 0f), new Vector3(6f, 0f, 4f), 3, 4);

        BeginDrag(3);
        DragTo(new Vector3(4.3f, 0f, 0f));
        EndDrag();

        Assert.That(Read<int>(second, "StartVertexId"), Is.EqualTo(3));
        Assert.That(Read<int>(first, "EndVertexId"), Is.EqualTo(2));
        Assert.That(GroupCount(), Is.EqualTo(4));
        Assert.That(GroupEndpointCount(GetGroup(2)), Is.EqualTo(1));
        AssertXZ(StartOf(second), 4.3f, 0f);
    }

    // ---- Split chains and split points ----

    [Test]
    public void SplitChain_DraggingOuterEndpointAway_KeepsOtherEndFixedAndScalesSplitPointsProportionally()
    {
        Component[] chain = BuildSplitChain();

        BeginDrag(4);
        DragTo(new Vector3(12f, 0f, 0f));

        // Original lengths 3 : 3 : 4 of 10 become 3.6 : 3.6 : 4.8 of 12, measured from the fixed end A.
        AssertXZ(StartOf(chain[0]), 0f, 0f);
        AssertXZ(EndOf(chain[0]), 3.6f, 0f);
        AssertXZ(StartOf(chain[1]), 3.6f, 0f);
        AssertXZ(EndOf(chain[1]), 7.2f, 0f);
        AssertXZ(StartOf(chain[2]), 7.2f, 0f);
        AssertXZ(EndOf(chain[2]), 12f, 0f);
        AssertXZ(GroupPoint(GetGroup(4)), 12f, 0f);
        AssertXZ(GroupPoint(GetGroup(2)), 3.6f, 0f);
        AssertXZ(GroupPoint(GetGroup(3)), 7.2f, 0f);
    }

    [Test]
    public void SplitChain_DraggingOuterEndpointToward_ShrinksSplitPointsProportionally()
    {
        Component[] chain = BuildSplitChain();

        BeginDrag(4);
        DragTo(new Vector3(5f, 0f, 0f));

        AssertXZ(StartOf(chain[0]), 0f, 0f);
        AssertXZ(EndOf(chain[0]), 1.5f, 0f);
        AssertXZ(StartOf(chain[1]), 1.5f, 0f);
        AssertXZ(EndOf(chain[1]), 3f, 0f);
        AssertXZ(StartOf(chain[2]), 3f, 0f);
        AssertXZ(EndOf(chain[2]), 5f, 0f);
    }

    [Test]
    public void SplitChain_DraggingOuterEndpointOffAxis_StaysCollinearWithFixedEnd()
    {
        Component[] chain = BuildSplitChain();

        // The new distance to A is 10 again, so the chain only rotates about A.
        BeginDrag(4);
        DragTo(new Vector3(8f, 0f, 6f));

        AssertXZ(StartOf(chain[0]), 0f, 0f);
        AssertXZ(EndOf(chain[0]), 2.4f, 1.8f);
        AssertXZ(StartOf(chain[1]), 2.4f, 1.8f);
        AssertXZ(EndOf(chain[1]), 4.8f, 3.6f);
        AssertXZ(StartOf(chain[2]), 4.8f, 3.6f);
        AssertXZ(EndOf(chain[2]), 8f, 6f);
    }

    [Test]
    public void SplitPointDrag_AlongLine_MovesBothAdjacentWallEndsAndNothingElse()
    {
        Component[] chain = BuildSplitChain();

        BeginDrag(2);
        DragTo(new Vector3(4.5f, 0f, 0f));

        AssertXZ(StartOf(chain[0]), 0f, 0f);
        AssertXZ(EndOf(chain[0]), 4.5f, 0f);
        AssertXZ(StartOf(chain[1]), 4.5f, 0f);
        AssertXZ(EndOf(chain[1]), 6f, 0f);
        AssertXZ(StartOf(chain[2]), 6f, 0f);
        AssertXZ(EndOf(chain[2]), 10f, 0f);
        AssertXZ(GroupPoint(GetGroup(2)), 4.5f, 0f);
        AssertXZ(GroupPoint(GetGroup(3)), 6f, 0f);
    }

    [Test]
    public void SplitPointDrag_CollapsingAnAdjacentWall_IsRejectedAndLeavesEndpointsUnchanged()
    {
        Component[] chain = BuildSplitChain();

        BeginDrag(2);
        DragTo(new Vector3(6f, 0f, 0f));
        DragTo(new Vector3(0f, 0f, 0f));

        AssertXZ(StartOf(chain[0]), 0f, 0f);
        AssertXZ(EndOf(chain[0]), 3f, 0f);
        AssertXZ(StartOf(chain[1]), 3f, 0f);
        AssertXZ(EndOf(chain[1]), 6f, 0f);
        AssertXZ(StartOf(chain[2]), 6f, 0f);
        AssertXZ(EndOf(chain[2]), 10f, 0f);
        AssertXZ(GroupPoint(GetGroup(2)), 3f, 0f);
    }

    [Test]
    public void SplitPointDrag_ThroughInputFrames_ProjectsOffLinePointOntoTheLine()
    {
        Component[] chain = BuildSplitChain();

        Vector2 press = ToUnityScreenPoint(camera, new Vector3(3f, 0f, 0f));
        Vector2 target = ToUnityScreenPoint(camera, new Vector3(4.5f, 0f, 2f));

        SendFrame(press, pressedThisFrame: true, releasedThisFrame: false, pressed: true);
        SendFrame(target, pressedThisFrame: false, releasedThisFrame: false, pressed: true);
        Assert.That(Read<bool>(handleManager, "IsDraggingHandle"), Is.True);

        AssertXZ(EndOf(chain[0]), 4.5f, 0f);
        AssertXZ(StartOf(chain[1]), 4.5f, 0f);
        AssertXZ(GroupPoint(GetGroup(2)), 4.5f, 0f);

        SendFrame(target, pressedThisFrame: false, releasedThisFrame: true, pressed: false);
        Assert.That(Read<bool>(handleManager, "IsDraggingHandle"), Is.False);
        AssertXZ(EndOf(chain[0]), 4.5f, 0f);
        AssertXZ(StartOf(chain[1]), 4.5f, 0f);
    }

    // ---- Opening container outer vertices (container is the only wall line at the vertex) ----

    [Test]
    public void ContainerOuterEnd_Lengthen_KeepsOpeningCenterDistance()
    {
        CreateOpeningManager();
        Component container = CreateContainer(new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), 11, 12, false, false, 5f, 2f);
        Assert.That(GroupCount(), Is.EqualTo(2));
        Assert.That(WallsOf(container), Has.Length.EqualTo(3));

        BeginDrag(12);
        DragTo(new Vector3(14f, 0f, 0f));

        AssertXZ(Read<Vector3>(container, "WallStart"), 0f, 0f);
        AssertXZ(Read<Vector3>(container, "WallEnd"), 14f, 0f);
        Assert.That(OpeningCenter(container), Is.EqualTo(5f).Within(Tolerance));
        Assert.That(WallsOf(container), Has.Length.EqualTo(3));
        AssertXZ(EndOf(FindWallByEndVertex(container, 12)), 14f, 0f);
    }

    [Test]
    public void ContainerOuterEnd_Shrink_StopsJustPastOpeningEndAndPushesOpeningInsideSideWallLimit()
    {
        CreateOpeningManager();
        Component container = CreateContainer(new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), 11, 12, false, false, 5f, 2f);

        BeginDrag(12);
        DragTo(new Vector3(3f, 0f, 0f));

        // The opening spans 4..6, so the container cannot end before 6 + the minimum wall length (0.01).
        AssertXZ(Read<Vector3>(container, "WallEnd"), 6.01f, 0f);
        // Keeping the 1.0 side wall behind the opening moves its center from 5 to 6.01 - 1 - 1.
        Assert.That(OpeningCenter(container), Is.EqualTo(4.01f).Within(Tolerance));

        EndDrag();

        AssertXZ(Read<Vector3>(container, "WallStart"), 0f, 0f);
        AssertXZ(Read<Vector3>(container, "WallEnd"), 6.01f, 0f);
        Assert.That(OpeningCenter(container), Is.EqualTo(4.01f).Within(Tolerance));
        Assert.That(WallsOf(container), Has.Length.EqualTo(3));
        Assert.That(GroupCount(), Is.EqualTo(2));
        AssertXZ(GroupPoint(GetGroup(12)), 6.01f, 0f);
        Assert.That(Read<bool>(handleManager, "IsDraggingHandle"), Is.False);
    }

    [Test]
    public void ContainerOuterEnd_ShrinkThenDragBack_ReturnsThePushedOpening()
    {
        CreateOpeningManager();
        Component container = CreateContainer(new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), 11, 12, false, false, 5f, 2f);

        BeginDrag(12);
        DragTo(new Vector3(3f, 0f, 0f));
        DragTo(new Vector3(10f, 0f, 0f));

        AssertXZ(Read<Vector3>(container, "WallEnd"), 10f, 0f);
        Assert.That(OpeningCenter(container), Is.EqualTo(5f).Within(Tolerance));
    }

    [Test]
    public void ContainerOuterEnd_HoldingTheShrinkPointer_DoesNotKeepShrinking()
    {
        CreateOpeningManager();
        Component container = CreateContainer(new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), 11, 12, false, false, 5f, 2f);

        BeginDrag(12);
        DragTo(new Vector3(3f, 0f, 0f));
        DragTo(new Vector3(3f, 0f, 0f));
        DragTo(new Vector3(3f, 0f, 0f));

        AssertXZ(Read<Vector3>(container, "WallEnd"), 6.01f, 0f);
        Assert.That(OpeningCenter(container), Is.EqualTo(4.01f).Within(Tolerance));
    }

    [Test]
    public void ContainerOuterEnd_TwoOpeningsCreatedRightToLeft_KeepTheirOwnPositions()
    {
        CreateOpeningManager();
        Component container = CreateContainer(new Vector3(0f, 0f, 0f), new Vector3(20f, 0f, 0f), 11, 12, false, false, 14f, 2f);
        AddDoor(container, 6f, 2f);

        BeginDrag(12);
        DragTo(new Vector3(22f, 0f, 0f));

        CollectionAssert.AreEqual(new[] { 6f, 14f }, OpeningCenters(container));
    }

    [Test]
    public void ContainerOuterStart_Lengthen_KeepsOpeningAtTheSameWorldPosition()
    {
        CreateOpeningManager();
        Component container = CreateContainer(new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), 11, 12, false, false, 5f, 2f);

        BeginDrag(11);
        DragTo(new Vector3(-3f, 0f, 0f));

        AssertXZ(Read<Vector3>(container, "WallStart"), -3f, 0f);
        AssertXZ(Read<Vector3>(container, "WallEnd"), 10f, 0f);
        // The distance to the end stays 5, so the center measured from the new start is 13 - 5.
        Assert.That(OpeningCenter(container), Is.EqualTo(8f).Within(Tolerance));
        AssertXZ(StartOf(FindWallByStartVertex(container, 11)), -3f, 0f);
    }

    [Test]
    public void ContainerOuterEnd_DragPreviewsWithoutRebuild_AndReleaseRebuildsAndRelinksTheGroup()
    {
        CreateOpeningManager();
        Component container = CreateContainer(new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), 11, 12, false, false, 5f, 2f);
        Component[] wallsBefore = WallsOf(container);

        object startGroup = BeginDrag(12);
        DragTo(new Vector3(14f, 0f, 0f));

        // The lightweight preview moves the generated segments, so the dragged vertex group stays the same.
        CollectionAssert.AreEquivalent(wallsBefore, WallsOf(container));
        Assert.That(GetField(handleManager, "draggingGroup"), Is.SameAs(startGroup));
        AssertXZ(GroupPoint(startGroup), 14f, 0f);

        DragTo(new Vector3(12f, 0f, 0f));

        AssertXZ(Read<Vector3>(container, "WallEnd"), 12f, 0f);
        Assert.That(OpeningCenter(container), Is.EqualTo(5f).Within(Tolerance));
        AssertXZ(GroupPoint(startGroup), 12f, 0f);

        EndDrag();

        AssertXZ(Read<Vector3>(container, "WallEnd"), 12f, 0f);
        Assert.That(OpeningCenter(container), Is.EqualTo(5f).Within(Tolerance));
        AssertXZ(GroupPoint(GetGroup(12)), 12f, 0f);
    }

    [Test]
    public void ContainerOuterEnd_DragOffTheLine_TurnsTheWallAroundItsFixedEnd()
    {
        CreateOpeningManager();
        Component container = CreateContainer(new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), 11, 12, false, false, 5f, 2f);

        BeginDrag(12);
        DragTo(new Vector3(6f, 0f, 8f));

        AssertXZ(Read<Vector3>(container, "WallStart"), 0f, 0f);
        AssertXZ(Read<Vector3>(container, "WallEnd"), 6f, 8f);
        Assert.That(OpeningCenter(container), Is.EqualTo(5f).Within(Tolerance));
        AssertXZ(GroupPoint(GetGroup(12)), 6f, 8f);

        EndDrag();

        AssertXZ(Read<Vector3>(container, "WallEnd"), 6f, 8f);
        AssertXZ(GroupPoint(GetGroup(12)), 6f, 8f);
    }

    // ---- Split point next to a container ----

    [Test]
    public void SplitPointNextToContainer_DragOutsideOpeningSpan_MovesPlainWallEndAndContainerStartWithoutRebuild()
    {
        CreateOpeningManager();
        Component plain = CreateWall(new Vector3(-4f, 0f, 0f), new Vector3(0f, 0f, 0f), 21, 11, false, true);
        Component container = CreateContainer(new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), 11, 12, true, false, 5f, 2f);
        Component[] wallsBefore = WallsOf(container);

        BeginDrag(11);
        DragTo(new Vector3(2f, 0f, 0f));

        AssertXZ(StartOf(plain), -4f, 0f);
        AssertXZ(EndOf(plain), 2f, 0f);
        AssertXZ(Read<Vector3>(container, "WallStart"), 2f, 0f);
        AssertXZ(Read<Vector3>(container, "WallEnd"), 10f, 0f);
        // The opening keeps its world position (5): center 5 - 2 measured from the new start.
        Assert.That(OpeningCenter(container), Is.EqualTo(3f).Within(Tolerance));
        AssertXZ(GroupPoint(GetGroup(11)), 2f, 0f);

        // The lightweight preview reuses the generated segments instead of rebuilding them.
        CollectionAssert.AreEquivalent(wallsBefore, WallsOf(container));
    }

    [Test]
    public void SplitPointNextToContainer_DragIntoOpeningSpan_IsPushedToTheNearerOpeningEdge()
    {
        CreateOpeningManager();
        Component plain = CreateWall(new Vector3(-4f, 0f, 0f), new Vector3(0f, 0f, 0f), 21, 11, false, true);
        Component container = CreateContainer(new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), 11, 12, true, false, 5f, 2f);

        BeginDrag(11);
        DragTo(new Vector3(4.5f, 0f, 0f));

        // Opening edge 4 minus the 0.01 clearance.
        AssertXZ(EndOf(plain), 3.99f, 0f);
        AssertXZ(Read<Vector3>(container, "WallStart"), 3.99f, 0f);
        // The clearance (0.01) is smaller than the 1.0 side wall, so the opening is then nudged to center 2.
        Assert.That(OpeningCenter(container), Is.EqualTo(2f).Within(Tolerance));
        AssertXZ(GroupPoint(GetGroup(11)), 3.99f, 0f);
    }

    [Test]
    public void SplitPointNextToContainer_SamePointTwice_IsPushedTheSameWay()
    {
        CreateOpeningManager();
        Component plain = CreateWall(new Vector3(-4f, 0f, 0f), new Vector3(0f, 0f, 0f), 21, 11, false, true);
        Component container = CreateContainer(new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), 11, 12, true, false, 5f, 2f);

        BeginDrag(11);
        DragTo(new Vector3(4.5f, 0f, 0f));
        DragTo(new Vector3(4.5f, 0f, 0f));

        AssertXZ(EndOf(plain), 3.99f, 0f);
        AssertXZ(Read<Vector3>(container, "WallStart"), 3.99f, 0f);
        Assert.That(OpeningCenter(container), Is.EqualTo(2f).Within(Tolerance));
    }

    [Test]
    public void SplitPointNextToContainer_DragPastOpeningAndRelease_RepartitionsOpeningOntoThePlainWallSide()
    {
        CreateOpeningManager();
        Component plain = CreateWall(new Vector3(-4f, 0f, 0f), new Vector3(0f, 0f, 0f), 21, 11, false, true);
        Component container = CreateContainer(new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), 11, 12, true, false, 5f, 2f);

        BeginDrag(11);
        DragTo(new Vector3(6.5f, 0f, 0f));

        // Mid-drag the opening is squeezed into the shrunken container (3.5 long, so center 1.75).
        AssertXZ(EndOf(plain), 6.5f, 0f);
        AssertXZ(Read<Vector3>(container, "WallStart"), 6.5f, 0f);
        Assert.That(OpeningCenter(container), Is.EqualTo(1.75f).Within(Tolerance));

        EndDrag();

        // Release replaces the container and the plain wall: the opening (still at world x = 5) joins the plain
        // wall in a container -4..6.5, and the rest becomes a plain wall 6.5..10 that starts at the split point.
        Component[] containers = ActiveContainers();
        Assert.That(containers, Has.Length.EqualTo(1));
        Component merged = containers[0];
        AssertXZ(Read<Vector3>(merged, "WallStart"), -4f, 0f);
        AssertXZ(Read<Vector3>(merged, "WallEnd"), 6.5f, 0f);
        Assert.That(Read<int>(merged, "OuterStartVertexId"), Is.EqualTo(21));
        Assert.That(Read<int>(merged, "OuterEndVertexId"), Is.EqualTo(11));
        Assert.That(Read<bool>(merged, "OuterEndSplitPoint"), Is.True);
        Assert.That(OpeningsOf(merged), Has.Length.EqualTo(1));
        Assert.That(OpeningCenter(merged), Is.EqualTo(9f).Within(Tolerance));

        List<Component> standaloneWalls = ActiveStandaloneWalls();
        Assert.That(standaloneWalls, Has.Count.EqualTo(1));
        Component tail = standaloneWalls[0];
        AssertXZ(StartOf(tail), 6.5f, 0f);
        AssertXZ(EndOf(tail), 10f, 0f);
        Assert.That(Read<int>(tail, "StartVertexId"), Is.EqualTo(11));
        Assert.That(Read<int>(tail, "EndVertexId"), Is.EqualTo(12));
        Assert.That(Read<bool>(tail, "IsStartSplitPoint"), Is.True);

        Assert.That(GroupCount(), Is.EqualTo(3));
        Assert.That(GroupEndpointCount(GetGroup(11)), Is.EqualTo(2));
        Assert.That(Read<bool>(handleManager, "IsDraggingHandle"), Is.False);
    }

    [Test]
    public void ContainerOuterEndBeforeASplitPoint_TakesTheCornerWallAlong()
    {
        CreateOpeningManager();
        Component container = CreateContainer(new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), 1, 2, false, true, 5f, 2f);
        Component tail = CreateWall(new Vector3(10f, 0f, 0f), new Vector3(14f, 0f, 0f), 2, 3, true, false);
        Component corner = CreateWall(new Vector3(0f, 0f, -10f), new Vector3(0f, 0f, 0f), 4, 1);

        BeginDrag(1);
        DragTo(new Vector3(-7f, 0f, 0f));

        AssertXZ(Read<Vector3>(container, "WallStart"), -7f, 0f);
        AssertXZ(EndOf(tail), 14f, 0f);
        AssertXZ(EndOf(corner), -7f, 0f);
        AssertXZ(StartOf(corner), 0f, -10f);
    }

    [Test]
    public void PlainOuterEndBeforeASplitPoint_RotatingTheChain_KeepsItJoinedAtTheSplit()
    {
        CreateOpeningManager();
        Component plain = CreateWall(new Vector3(-10f, 0f, 0f), new Vector3(0f, 0f, 0f), 21, 11, false, true);
        Component container = CreateContainer(new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), 11, 12, true, false, 5f, 2f);

        BeginDrag(21);
        DragTo(new Vector3(-10f, 0f, 8f));

        Vector3 split = EndOf(plain);
        AssertXZ(StartOf(plain), -10f, 8f);
        AssertXZ(Read<Vector3>(container, "WallStart"), split.x, split.z);
        AssertXZ(Read<Vector3>(container, "WallEnd"), 10f, 0f);
    }

    // ---- Split point between two containers ----

    [Test]
    public void SplitPointBetweenTwoContainers_DragPastTheRoomForTheOpening_StopsWhereItStillFits()
    {
        CreateTwoContainers(out Component first, out Component second);
        Component[] secondWallsBefore = WallsOf(second);

        object startGroup = BeginDrag(12);
        Assert.That(startGroup, Is.SameAs(GetGroup(12)));

        // The first container must keep its 2-wide opening with a wall of 0.01 (plus the 0.001 layout margin) on
        // each side, so it stops at 2.022.
        DragTo(new Vector3(1.5f, 0f, 0f));

        AssertXZ(Read<Vector3>(first, "WallEnd"), 2.022f, 0f);
        AssertXZ(Read<Vector3>(second, "WallStart"), 2.022f, 0f);
        AssertSegmentsRunForward(first);
        AssertSegmentsRunForward(second);
        Assert.That(WallsOf(first), Has.Length.EqualTo(3));
        CollectionAssert.AreEquivalent(secondWallsBefore, WallsOf(second));

        Assert.That(GetField(handleManager, "draggingGroup"), Is.SameAs(GetGroup(12)));
        Assert.That(GetGroup(12), Is.SameAs(startGroup));
        AssertXZ(GroupPoint(GetGroup(12)), 2.022f, 0f);

        // 7 is clear of the opening the drag started with (4..6), so the point is not pushed.
        DragTo(new Vector3(7f, 0f, 0f));

        AssertXZ(Read<Vector3>(first, "WallEnd"), 7f, 0f);
        AssertXZ(Read<Vector3>(second, "WallStart"), 7f, 0f);
        Assert.That(GetField(handleManager, "draggingGroup"), Is.SameAs(GetGroup(12)));
        AssertXZ(GroupPoint(GetGroup(12)), 7f, 0f);
        Assert.That(OpeningCenter(first), Is.EqualTo(5f).Within(Tolerance));
        Assert.That(OpeningCenter(second), Is.EqualTo(8f).Within(Tolerance));
    }

    [Test]
    public void SplitPointBetweenTwoContainers_ReleaseAfterReachingTheLimit_FinishesBothContainers()
    {
        CreateTwoContainers(out Component first, out Component second);

        BeginDrag(12);
        DragTo(new Vector3(1.5f, 0f, 0f));
        DragTo(new Vector3(7f, 0f, 0f));
        EndDrag();

        Assert.That(Read<bool>(handleManager, "IsDraggingHandle"), Is.False);
        AssertXZ(Read<Vector3>(first, "WallStart"), 0f, 0f);
        AssertXZ(Read<Vector3>(first, "WallEnd"), 7f, 0f);
        AssertXZ(Read<Vector3>(second, "WallStart"), 7f, 0f);
        AssertXZ(Read<Vector3>(second, "WallEnd"), 20f, 0f);
        Assert.That(Read<int>(first, "OuterEndVertexId"), Is.EqualTo(12));
        Assert.That(Read<int>(second, "OuterStartVertexId"), Is.EqualTo(12));
        Assert.That(Read<bool>(first, "OuterEndSplitPoint"), Is.True);
        Assert.That(Read<bool>(second, "OuterStartSplitPoint"), Is.True);
        Assert.That(OpeningCenter(first), Is.EqualTo(5f).Within(Tolerance));
        Assert.That(OpeningCenter(second), Is.EqualTo(8f).Within(Tolerance));
        Assert.That(WallsOf(first), Has.Length.EqualTo(3));
        Assert.That(WallsOf(second), Has.Length.EqualTo(3));
        Assert.That(ActiveContainers(), Has.Length.EqualTo(2));

        Assert.That(GroupCount(), Is.EqualTo(3));
        Assert.That(GroupEndpointCount(GetGroup(12)), Is.EqualTo(2));
        AssertXZ(GroupPoint(GetGroup(12)), 7f, 0f);
    }

    [Test]
    public void SplitPointBetweenTwoContainers_ShrinkingTheSecond_KeepsItsSegmentsForward()
    {
        CreateTwoContainers(out Component first, out Component second);

        BeginDrag(12);
        DragTo(new Vector3(18.5f, 0f, 0f));

        AssertXZ(Read<Vector3>(first, "WallEnd"), 17.978f, 0f);
        AssertXZ(Read<Vector3>(second, "WallStart"), 17.978f, 0f);
        AssertSegmentsRunForward(first);
        AssertSegmentsRunForward(second);

        EndDrag();

        AssertXZ(Read<Vector3>(second, "WallStart"), 17.978f, 0f);
        AssertXZ(Read<Vector3>(second, "WallEnd"), 20f, 0f);
        AssertSegmentsRunForward(first);
        AssertSegmentsRunForward(second);
    }

    [Test]
    public void SplitPointBetweenTwoContainers_WithoutSideWallMinimum_KeepsAPieceBesideThePushedOpening()
    {
        CreateTwoContainers(out Component first, out Component second);
        // The editor scene allows openings right at the wall end.
        SetField(openingManager, "minimumSideWallMillimeters", 0f);

        BeginDrag(12);
        DragTo(new Vector3(3f, 0f, 0f));

        AssertXZ(Read<Vector3>(first, "WallEnd"), 3f, 0f);
        // Pushed back from the end only as far as a 0.011 wall piece needs.
        Assert.That(OpeningCenter(first), Is.EqualTo(1.989f).Within(Tolerance));
        Assert.That(WallsOf(first), Has.Length.EqualTo(3));
        AssertSegmentsRunForward(first);

        // Release may carry the crossed opening over to the second container; either way no piece is reversed.
        EndDrag();

        AssertSegmentsRunForward(first);
        AssertSegmentsRunForward(second);
    }

    [Test]
    public void SplitPointNextToContainer_Drag_HidesTheOpeningMarkerUntilRelease()
    {
        CreateOpeningManager();
        CreateWall(new Vector3(-4f, 0f, 0f), new Vector3(0f, 0f, 0f), 21, 11, false, true);
        Component container = CreateContainer(new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), 11, 12, true, false, 5f, 2f);
        Component opening = OpeningsOf(container)[0];
        Assert.That(Read<bool>(opening, "IsMarkerHidden"), Is.False);

        BeginDrag(11);
        Assert.That(Read<bool>(opening, "IsMarkerHidden"), Is.True, "Hidden as soon as the drag starts.");
        DragTo(new Vector3(2f, 0f, 0f));
        Assert.That(Read<bool>(opening, "IsMarkerHidden"), Is.True);

        EndDrag();

        foreach (Component remaining in OpeningsOf(container))
        {
            Assert.That(Read<bool>(remaining, "IsMarkerHidden"), Is.False);
        }
    }

    // ---- Fixture helpers ----

    private Component[] BuildSplitChain()
    {
        // A(0) - B(3) - C(6) - D(10) along +X; B and C are split points.
        Component ab = CreateWall(new Vector3(0f, 0f, 0f), new Vector3(3f, 0f, 0f), 1, 2, false, true);
        Component bc = CreateWall(new Vector3(3f, 0f, 0f), new Vector3(6f, 0f, 0f), 2, 3, true, true);
        Component cd = CreateWall(new Vector3(6f, 0f, 0f), new Vector3(10f, 0f, 0f), 3, 4, true, false);
        return new[] { ab, bc, cd };
    }

    private void CreateTwoContainers(out Component first, out Component second)
    {
        CreateOpeningManager();
        first = CreateContainer(new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), 11, 12, false, true, 5f, 2f);
        second = CreateContainer(new Vector3(10f, 0f, 0f), new Vector3(20f, 0f, 0f), 12, 13, true, false, 5f, 2f);
        Assert.That(GroupCount(), Is.EqualTo(3));
        Assert.That(GroupEndpointCount(GetGroup(12)), Is.EqualTo(2));
    }

    private Component CreateWall(
        Vector3 start,
        Vector3 end,
        int startVertexId,
        int endVertexId,
        bool startSplitPoint = false,
        bool endSplitPoint = false)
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
                startVertexId,
                endVertexId,
                false,
                false,
                startSplitPoint,
                endSplitPoint,
                0.01f,
                null,
                false,
            });

        Invoke(handleManager, "RegisterWall", wallObject);
        return wallObject.GetComponent(WallType);
    }

    // Wires a WallOpeningPlacementManager and the HandleManager to each other the way the scene does.
    private void CreateOpeningManager()
    {
        GameObject managerObject = CreateGameObject("OpeningManager");
        openingManager = managerObject.AddComponent(GetAssemblyType("WallOpeningPlacementManager"));
        SetField(openingManager, "mainCamera", null);
        SetField(openingManager, "wallLengthDisplay", null);
        SetField(openingManager, "modeManager", null);
        SetField(openingManager, "wallSelectionManager", null);
        SetField(openingManager, "roomManager", null);
        SetField(openingManager, "wallRoot", wallRootObject.transform);
        SetField(openingManager, "handleManager", handleManager);
        SetField(handleManager, "wallOpeningPlacementManager", openingManager);
        Invoke(openingManager, "CreateDeactivatedWallsHolder");
        Invoke(openingManager, "EnsureCachedResources");
    }

    // Creates a container with one door and lets the manager generate and register its wall segments.
    private Component CreateContainer(
        Vector3 start,
        Vector3 end,
        int startVertexId,
        int endVertexId,
        bool startSplitPoint,
        bool endSplitPoint,
        float openingCenter,
        float openingWidth)
    {
        GameObject containerObject = CreateGameObject("OpeningContainer");
        containerObject.transform.SetParent(wallRootObject.transform, false);
        Component container = containerObject.AddComponent(ContainerType);
        object visualState = Activator.CreateInstance(GetAssemblyType("WallVisualState"));
        ContainerType.GetMethod("Initialize").Invoke(
            container,
            new object[]
            {
                start,
                end,
                0.1f,
                3f,
                1.5f,
                visualState,
                startVertexId,
                endVertexId,
                false,
                false,
                startSplitPoint,
                endSplitPoint,
            });

        GameObject openingObject = CreateGameObject("Door");
        openingObject.transform.SetParent(containerObject.transform, false);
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

        Invoke(openingManager, "RebuildOpeningContainer", container);
        return container;
    }

    // Adds a door as the container's last child, so hierarchy order can differ from order along the wall.
    private void AddDoor(Component container, float center, float width)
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
                center,
                width,
                2f,
                0.1f,
                0f,
            });

        Invoke(openingManager, "RebuildOpeningContainer", container);
    }

    private static float[] OpeningCenters(Component container)
    {
        Component[] openings = OpeningsOf(container);
        var centers = new float[openings.Length];
        for (int i = 0; i < openings.Length; i++)
        {
            centers[i] = (float)Math.Round(Read<float>(openings[i], "CenterDistance"), 3);
        }

        Array.Sort(centers);
        return centers;
    }

    private GameObject CreateGameObject(string name)
    {
        GameObject gameObject = new GameObject(name);
        createdObjects.Add(gameObject);
        return gameObject;
    }

    // ---- Drag driving ----

    private object BeginDrag(int vertexId)
    {
        object group = GetGroup(vertexId);
        Assert.That(group, Is.Not.Null, $"No vertex group {vertexId}.");
        SetField(handleManager, "pendingGroup", group);
        Invoke(handleManager, "BeginHandleDragFromPending");
        Assert.That(GetField(handleManager, "draggingGroup"), Is.SameAs(group));
        return group;
    }

    private void DragTo(Vector3 point)
    {
        Invoke(handleManager, "ApplyVertexDrag", GetField(handleManager, "draggingGroup"), point);
    }

    private void EndDrag()
    {
        Invoke(handleManager, "EndHandleDrag");
    }

    private void SendFrame(Vector2 position, bool pressedThisFrame, bool releasedThisFrame, bool pressed)
    {
        object frame = Activator.CreateInstance(
            GetAssemblyType("EditorInputFrame"),
            new object[]
            {
                Enum.Parse(GetAssemblyType("EditorMode"), "Default"),
                true,
                position,
                false,
                pressedThisFrame,
                releasedThisFrame,
                pressed,
                false,
                false,
                false,
                false,
                false,
                Vector2.zero,
                0f,
                false,
                false,
                false,
                false,
                false,
                false,
            });
        Invoke(handleManager, "HandleEditorInput", frame);
    }

    // ---- State readers ----

    private object GetGroup(int vertexId)
    {
        IDictionary groups = (IDictionary)GetField(handleManager, "groupsByVertexId");
        return groups.Contains(vertexId) ? groups[vertexId] : null;
    }

    private int GroupCount()
    {
        return ((ICollection)GetField(handleManager, "vertexGroups")).Count;
    }

    private static Vector3 GroupPoint(object group)
    {
        return (Vector3)group.GetType().GetField("worldPoint").GetValue(group);
    }

    private static int GroupEndpointCount(object group)
    {
        return ((ICollection)group.GetType().GetField("endpoints").GetValue(group)).Count;
    }

    private static Vector3 StartOf(Component wall)
    {
        return Read<Vector3>(Read<object>(wall, "Data"), "startPoint");
    }

    private static Vector3 EndOf(Component wall)
    {
        return Read<Vector3>(Read<object>(wall, "Data"), "endPoint");
    }

    private static Component[] WallsOf(Component container)
    {
        return container.GetComponentsInChildren(WallType, true);
    }

    // Every segment must run the same way as its container; a reversed one means the rebuild lost the layout.
    private static void AssertSegmentsRunForward(Component container)
    {
        Vector3 direction = Read<Vector3>(container, "WallEnd") - Read<Vector3>(container, "WallStart");
        foreach (Component wall in WallsOf(container))
        {
            Assert.That(Vector3.Dot(EndOf(wall) - StartOf(wall), direction), Is.GreaterThan(0f), wall.name);
        }
    }

    private static Component[] OpeningsOf(Component container)
    {
        return container.GetComponentsInChildren(OpeningType, true);
    }

    private static float OpeningCenter(Component container)
    {
        Component[] openings = OpeningsOf(container);
        Assert.That(openings, Has.Length.EqualTo(1));
        return Read<float>(openings[0], "CenterDistance");
    }

    private static Component FindWallByEndVertex(Component container, int vertexId)
    {
        foreach (Component wall in WallsOf(container))
        {
            if (Read<int>(wall, "EndVertexId") == vertexId)
            {
                return wall;
            }
        }

        Assert.Fail($"No wall ends at vertex {vertexId}.");
        return null;
    }

    private static Component FindWallByStartVertex(Component container, int vertexId)
    {
        foreach (Component wall in WallsOf(container))
        {
            if (Read<int>(wall, "StartVertexId") == vertexId)
            {
                return wall;
            }
        }

        Assert.Fail($"No wall starts at vertex {vertexId}.");
        return null;
    }

    private Component[] ActiveContainers()
    {
        return wallRootObject.GetComponentsInChildren(ContainerType, false);
    }

    private List<Component> ActiveStandaloneWalls()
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

    private static void AssertXZ(Vector3 actual, float x, float z)
    {
        Assert.That(actual.x, Is.EqualTo(x).Within(Tolerance), $"x of {actual}");
        Assert.That(actual.z, Is.EqualTo(z).Within(Tolerance), $"z of {actual}");
    }

    // ---- Reflection ----

    private static object GetField(object target, string name)
    {
        FieldInfo field = target.GetType().GetField(name, AnyInstance);
        Assert.That(field, Is.Not.Null, $"Field '{name}' was not found on {target.GetType().Name}.");
        return field.GetValue(target);
    }

    private static void SetField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, AnyInstance);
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

    // Production code maps camera pixels to Unity screen pixels; in the GUI test runner Screen is the editor window,
    // so expectations must go through the same conversion instead of raw WorldToScreenPoint.
    private static Vector2 ToUnityScreenPoint(Camera sourceCamera, Vector3 worldPoint)
    {
        MethodInfo method = GetAssemblyType("EditorScreenCoordinateUtility").GetMethod(
            "ToUnityScreenPoint",
            BindingFlags.Public | BindingFlags.Static,
            null,
            new[] { typeof(Camera), typeof(Vector2) },
            null);
        Assert.That(method, Is.Not.Null);
        return (Vector2)method.Invoke(null, new object[] { sourceCamera, (Vector2)sourceCamera.WorldToScreenPoint(worldPoint) });
    }
}
