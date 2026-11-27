using System;
using UnityEngine;

// The wall line that holds openings: its span, size, outer vertex ids, handle flags and texture code.
// WallOpeningContainer keeps one of these next to its visual state. The segment walls are rebuilt often, so the
// texture code lives here and is copied onto every rebuilt segment.
[Serializable]
public struct OpeningContainerData
{
    [SerializeField] private Vector3 wallStart;
    [SerializeField] private Vector3 wallEnd;
    [SerializeField] private float wallThickness;
    [SerializeField] private float wallHeight;
    [SerializeField] private float centerY;
    [SerializeField] private float wallBottomY;
    [SerializeField] private float wallTopY;
    [SerializeField] private string persistentWallId;
    [SerializeField] private int outerStartVertexId;
    [SerializeField] private int outerEndVertexId;
    [SerializeField] private bool suppressOuterStartHandle;
    [SerializeField] private bool suppressOuterEndHandle;
    [SerializeField] private bool outerStartSplitPoint;
    [SerializeField] private bool outerEndSplitPoint;
    [SerializeField] private string textureCode;

    public Vector3 WallStart => wallStart;
    public Vector3 WallEnd => wallEnd;
    public float WallThickness => wallThickness;
    public float WallHeight => wallHeight;
    public float CenterY => centerY;
    public float WallBottomY => wallBottomY;
    public float WallTopY => wallTopY;
    public float WallPlaneY => wallStart.y;
    public string PersistentWallId => persistentWallId ?? string.Empty;
    public int OuterStartVertexId => outerStartVertexId;
    public int OuterEndVertexId => outerEndVertexId;
    public bool SuppressOuterStartHandle => suppressOuterStartHandle;
    public bool SuppressOuterEndHandle => suppressOuterEndHandle;
    public bool OuterStartSplitPoint => outerStartSplitPoint;
    public bool OuterEndSplitPoint => outerEndSplitPoint;
    public string TextureCode => textureCode ?? string.Empty;

    public Vector3 WallDirection
    {
        get
        {
            Vector3 direction = wallEnd - wallStart;
            direction.y = 0f;
            return direction.sqrMagnitude > 0.000001f ? direction.normalized : Vector3.forward;
        }
    }

    public float WallLength
    {
        get
        {
            Vector3 direction = wallEnd - wallStart;
            direction.y = 0f;
            return direction.magnitude;
        }
    }

    // Bottom and top are derived from the center line and height.
    public void Initialize(
        Vector3 start,
        Vector3 end,
        float thickness,
        float height,
        float center,
        int startVertexId,
        int endVertexId,
        bool suppressStartHandle,
        bool suppressEndHandle,
        bool startSplitPoint,
        bool endSplitPoint)
    {
        wallStart = start;
        wallEnd = end;
        wallThickness = thickness;
        wallHeight = height;
        centerY = center;
        wallBottomY = center - height * 0.5f;
        wallTopY = wallBottomY + height;
        outerStartVertexId = startVertexId;
        outerEndVertexId = endVertexId;
        suppressOuterStartHandle = suppressStartHandle;
        suppressOuterEndHandle = suppressEndHandle;
        outerStartSplitPoint = startSplitPoint;
        outerEndSplitPoint = endSplitPoint;
    }

    public void SetOuterVertexIds(int startVertexId, int endVertexId)
    {
        outerStartVertexId = startVertexId;
        outerEndVertexId = endVertexId;
    }

    public void SetPersistentWallId(string wallId)
    {
        persistentWallId = wallId ?? string.Empty;
    }

    public void SetTextureCode(string code)
    {
        textureCode = code ?? string.Empty;
    }

    public void SetOuterSplitPointFlags(bool startSplitPoint, bool endSplitPoint)
    {
        outerStartSplitPoint = startSplitPoint;
        outerEndSplitPoint = endSplitPoint;
    }

    public void SetHandleSuppression(bool suppressStart, bool suppressEnd)
    {
        suppressOuterStartHandle = suppressStart;
        suppressOuterEndHandle = suppressEnd;
    }

    public void SetWallSpan(Vector3 start, Vector3 end)
    {
        wallStart = start;
        wallEnd = end;
    }

    public void SetWallThickness(float thickness)
    {
        wallThickness = thickness;
    }

    public void SetWallHeightKeepingBottom(float height)
    {
        wallHeight = height;
        centerY = wallBottomY + height * 0.5f;
        wallTopY = wallBottomY + height;
    }
}
