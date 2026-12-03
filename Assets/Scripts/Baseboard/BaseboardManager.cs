using System.Collections.Generic;
using UnityEngine;

// Keeps one baseboard mesh per eligible room, one threshold stone mesh per entrance that opens onto another room,
// one sill mesh per door of a room such as a bathroom, and one wall finish mesh per room whose type has one, in step
// with rooms, walls and openings.
// Pieces live under this object rather than under rooms because automatic rooms are destroyed and recreated.
public sealed partial class BaseboardManager : MonoBehaviour
{
    private const string PiecesRootName = "Baseboards";
    private static readonly Color FallbackColor = new Color(0.95f, 0.95f, 0.93f, 1f);
    private static readonly Color ThresholdStoneColor = new Color(0.86f, 0.85f, 0.82f, 1f);

    [SerializeField] private RoomManager roomManager;
    [SerializeField] private Transform wallRoot;
    [Tooltip("Leave empty to load Resources/BaseboardSettings, or built-in defaults when that asset is missing.")]
    [SerializeField] private BaseboardSettings settings;

    private readonly List<Room> rooms = new List<Room>();
    private readonly List<BaseboardWallInput> wallInputs = new List<BaseboardWallInput>();
    private readonly Dictionary<string, string> logicalIdsById = new Dictionary<string, string>();
    private readonly HashSet<string> excludedIds = new HashSet<string>();
    private readonly List<BaseboardRun> runs = new List<BaseboardRun>();
    private readonly List<MeshFilter> pieces = new List<MeshFilter>();
    private readonly List<IReadOnlyList<Vector3>> otherRoomOutlines = new List<IReadOnlyList<Vector3>>();
    private readonly List<IReadOnlyList<Vector3>> roomOutlines = new List<IReadOnlyList<Vector3>>();
    private readonly List<bool> sillRooms = new List<bool>();
    private readonly List<DoorSill> sills = new List<DoorSill>();
    private Transform piecesRoot;
    private Material fallbackMaterial;
    private Material thresholdMaterial;
    private bool ownsSettings;
    private bool isDirty = true;

    public BaseboardSettings Settings => settings;

    private void Awake()
    {
        ResolveReferences();
        if (roomManager != null)
        {
            roomManager.RoomsChanged += MarkDirty;
        }

        WallRegistry.RegistryChanged += MarkDirty;
        MarkDirty();
    }

    private void OnDestroy()
    {
        if (roomManager != null)
        {
            roomManager.RoomsChanged -= MarkDirty;
        }

        WallRegistry.RegistryChanged -= MarkDirty;
        for (int i = 0; i < pieces.Count; i++)
        {
            if (pieces[i] != null && pieces[i].sharedMesh != null)
            {
                Destroy(pieces[i].sharedMesh);
            }
        }

        if (fallbackMaterial != null)
        {
            Destroy(fallbackMaterial);
        }

        if (thresholdMaterial != null)
        {
            Destroy(thresholdMaterial);
        }

        if (ownsSettings && settings != null)
        {
            Destroy(settings);
        }
    }

    private void Update()
    {
        if (!isDirty)
        {
            return;
        }

        isDirty = false;
        RebuildNow();
    }

    public void MarkDirty()
    {
        isDirty = true;
    }

    public bool IsRoomEligible(Room room)
    {
        ResolveReferences();
        return room != null && settings != null && settings.IsRoomEligible(room.Data);
    }

    // Whether the room's type alone, with the mode left on Auto, would give it baseboards.
    public bool IsRoomTypeEligible(Room room)
    {
        ResolveReferences();
        return room != null
            && settings != null
            && BaseboardSettings.IsRoomEligible(BaseboardMode.Auto, room.RoomTypeKey, settings.ExcludedRoomTypeKeywords);
    }

    // Logical ids of the walls whose face toward the room can carry a baseboard, ignoring the room's mode and exclusions.
    public void CollectCandidateWallIds(Room room, HashSet<string> results)
    {
        results.Clear();
        ResolveReferences();
        if (room == null || wallRoot == null || settings == null)
        {
            return;
        }

        BaseboardInputCollector.CollectWalls(
            wallRoot,
            settings.Height,
            settings.DoorCutMargin,
            wallInputs,
            logicalIdsById);
        BaseboardLayoutXZ.CollectCandidateWallIds(room.BoundaryVertices, wallInputs, settings.Thickness, results);
    }

    public void RebuildNow()
    {
        ResolveReferences();
        int usedPieces = 0;
        if (roomManager != null && wallRoot != null && settings != null)
        {
            BaseboardInputCollector.CollectWalls(
                wallRoot,
                settings.Height,
                settings.DoorCutMargin,
                wallInputs,
                logicalIdsById);
            roomManager.GetAllRooms(rooms);
            for (int i = 0; i < rooms.Count; i++)
            {
                Room room = rooms[i];
                if (room == null || !settings.IsRoomEligible(room.Data))
                {
                    continue;
                }

                runs.Clear();
                BaseboardInputCollector.ResolveExcludedIds(room.BaseboardExcludedWallIds, logicalIdsById, excludedIds);
                BaseboardLayoutXZ.BuildRuns(room.BoundaryVertices, wallInputs, excludedIds, settings.Thickness, runs);
                MeshFilter piece = GetOrCreatePiece(usedPieces);
                if (!BaseboardMeshBuilder.Build(
                        runs,
                        settings.Height,
                        settings.Thickness,
                        RoomVisualizer.FloorWorldY,
                        Vector3.zero,
                        piece.sharedMesh))
                {
                    continue;
                }

                piece.gameObject.name = $"Baseboard_{room.RoomName}";
                piece.GetComponent<MeshRenderer>().sharedMaterial = ResolveMaterial();
                piece.gameObject.SetActive(true);
                usedPieces++;
            }

            usedPieces = BuildThresholdStones(usedPieces);
            usedPieces = BuildDoorSills(usedPieces);
            usedPieces = BuildWallFinishes(usedPieces);
            rooms.Clear();
            runs.Clear();
        }

        for (int i = usedPieces; i < pieces.Count; i++)
        {
            if (pieces[i] == null)
            {
                continue;
            }

            pieces[i].sharedMesh.Clear();
            pieces[i].gameObject.SetActive(false);
        }
    }

    // The stones run along each entrance's open boundary with other rooms (EntranceThresholdLayoutXZ), the same
    // strips the viewer export carries.
    private int BuildThresholdStones(int usedPieces)
    {
        if (settings.ThresholdWidth <= 0f || settings.ThresholdHeight <= 0f)
        {
            return usedPieces;
        }

        for (int i = 0; i < rooms.Count; i++)
        {
            Room room = rooms[i];
            if (room == null || room.Data == null || !BaseboardRules.IsEntrance(room.Data.RoomTypeKey, room.RoomName, settings.EntranceRoomTypeKeywords))
            {
                continue;
            }

            otherRoomOutlines.Clear();
            for (int j = 0; j < rooms.Count; j++)
            {
                if (j != i && rooms[j] != null)
                {
                    otherRoomOutlines.Add(rooms[j].BoundaryVertices);
                }
            }

            runs.Clear();
            EntranceThresholdLayoutXZ.BuildStrips(room.BoundaryVertices, otherRoomOutlines, wallInputs, runs);
            MeshFilter piece = GetOrCreatePiece(usedPieces);
            if (!BaseboardMeshBuilder.Build(
                    runs,
                    settings.ThresholdHeight,
                    settings.ThresholdWidth,
                    RoomVisualizer.FloorWorldY,
                    Vector3.zero,
                    piece.sharedMesh,
                    includeBackFace: true))
            {
                continue;
            }

            piece.gameObject.name = $"Threshold_{room.RoomName}";
            piece.GetComponent<MeshRenderer>().sharedMaterial = ResolveThresholdMaterial();
            piece.gameObject.SetActive(true);
            usedPieces++;
        }

        otherRoomOutlines.Clear();
        return usedPieces;
    }

    // A sill under each door of a room such as a bathroom (DoorSillLayoutXZ), one piece per sill because walls
    // differ in thickness; the viewer export carries the same sills in the room's threshold mesh.
    private int BuildDoorSills(int usedPieces)
    {
        if (settings.DoorSillHeight <= 0f)
        {
            return usedPieces;
        }

        roomOutlines.Clear();
        sillRooms.Clear();
        for (int i = 0; i < rooms.Count; i++)
        {
            Room room = rooms[i];
            roomOutlines.Add(room != null ? room.BoundaryVertices : null);
            sillRooms.Add(room != null
                && room.Data != null
                && BaseboardRules.HasDoorSill(room.Data.RoomTypeKey, room.RoomName, settings.DoorSillRoomTypeKeywords));
        }

        for (int i = 0; i < rooms.Count; i++)
        {
            sills.Clear();
            DoorSillLayoutXZ.BuildSills(i, roomOutlines, sillRooms, wallInputs, sills);
            for (int j = 0; j < sills.Count; j++)
            {
                runs.Clear();
                runs.Add(sills[j].Run);
                MeshFilter piece = GetOrCreatePiece(usedPieces);
                if (!BaseboardMeshBuilder.Build(
                        runs,
                        settings.DoorSillHeight,
                        sills[j].Depth,
                        RoomVisualizer.FloorWorldY,
                        Vector3.zero,
                        piece.sharedMesh,
                        includeBackFace: true))
                {
                    continue;
                }

                piece.gameObject.name = $"DoorSill_{rooms[i].RoomName}";
                piece.GetComponent<MeshRenderer>().sharedMaterial = ResolveThresholdMaterial();
                piece.gameObject.SetActive(true);
                usedPieces++;
            }
        }

        roomOutlines.Clear();
        sillRooms.Clear();
        sills.Clear();
        return usedPieces;
    }

    private Material ResolveThresholdMaterial()
    {
        if (thresholdMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            if (shader != null)
            {
                thresholdMaterial = new Material(shader) { name = "ThresholdStone", color = ThresholdStoneColor };
            }
        }

        return thresholdMaterial;
    }

    private void ResolveReferences()
    {
        LayerUtility.ResolveObject(ref roomManager);
        LayerUtility.ResolveWallRoot(ref wallRoot);
        if (settings == null)
        {
            settings = BaseboardSettings.LoadOrCreateDefault(out ownsSettings);
        }
    }

    private MeshFilter GetOrCreatePiece(int index)
    {
        pieces.RemoveAll(piece => piece == null);
        if (index < pieces.Count)
        {
            return pieces[index];
        }

        if (piecesRoot == null)
        {
            piecesRoot = new GameObject(PiecesRootName).transform;
            piecesRoot.SetParent(transform, false);
        }

        // Meshes are built in world space, so the root must not carry this object's transform.
        piecesRoot.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        GameObject pieceObject = new GameObject("Baseboard");
        pieceObject.transform.SetParent(piecesRoot, false);
        LayerUtility.ApplyLayer(pieceObject, LayerUtility.WallLayerName);
        MeshFilter filter = pieceObject.AddComponent<MeshFilter>();
        filter.sharedMesh = new Mesh { name = "BaseboardMesh" };
        pieceObject.AddComponent<MeshRenderer>();
        pieces.Add(filter);
        return filter;
    }

    private Material ResolveMaterial()
    {
        if (settings != null && settings.Material != null)
        {
            return settings.Material;
        }

        if (fallbackMaterial != null)
        {
            return fallbackMaterial;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        if (shader != null)
        {
            fallbackMaterial = new Material(shader) { name = "BaseboardFallback", color = FallbackColor };
        }

        return fallbackMaterial;
    }
}
