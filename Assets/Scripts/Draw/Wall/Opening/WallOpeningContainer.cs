using UnityEngine;

public class WallOpeningContainer : MonoBehaviour
{
    [SerializeField] private OpeningContainerData data;
    [SerializeField] private WallVisualState visualState;

    public OpeningContainerData Data => data;
    public Vector3 WallStart => data.WallStart;
    public Vector3 WallEnd => data.WallEnd;
    public float WallThickness => data.WallThickness;
    public float WallHeight => data.WallHeight;
    public float CenterY => data.CenterY;
    public float WallBottomY => data.WallBottomY;
    public float WallTopY => data.WallTopY;
    public float WallPlaneY => data.WallPlaneY;
    public Material WallMaterial => visualState.wallMaterial;
    public Material WallTopMaterial => visualState.topMaterial;
    public WallVisualState VisualState => visualState;
    public string PersistentWallId => data.PersistentWallId;
    public string TextureCode => data.TextureCode;
    public bool SuppressOuterStartHandle => data.SuppressOuterStartHandle;
    public bool SuppressOuterEndHandle => data.SuppressOuterEndHandle;
    public bool OuterStartSplitPoint => data.OuterStartSplitPoint;
    public bool OuterEndSplitPoint => data.OuterEndSplitPoint;
    public Vector3 WallDirection => data.WallDirection;
    public float WallLength => data.WallLength;
    public int OuterStartVertexId => data.OuterStartVertexId;
    public int OuterEndVertexId => data.OuterEndVertexId;

    public void Initialize(
        Vector3 start,
        Vector3 end,
        float thickness,
        float height,
        float center,
        WallVisualState state,
        int startVertexId,
        int endVertexId,
        bool suppressStartHandle,
        bool suppressEndHandle,
        bool startSplitPoint = false,
        bool endSplitPoint = false)
    {
        data.Initialize(
            start,
            end,
            thickness,
            height,
            center,
            startVertexId,
            endVertexId,
            suppressStartHandle,
            suppressEndHandle,
            startSplitPoint,
            endSplitPoint);
        visualState = state;
    }

    public void SetOuterVertexIds(int startVertexId, int endVertexId)
    {
        data.SetOuterVertexIds(startVertexId, endVertexId);
    }

    public void SetPersistentWallId(string wallId)
    {
        data.SetPersistentWallId(wallId);
    }

    public void SetTextureCode(string code)
    {
        data.SetTextureCode(code);
    }

    // Painting the wall line: the next segment rebuild uses this material and code for every segment.
    public void SetSurface(Material wallMaterial, string code)
    {
        visualState.wallMaterial = wallMaterial;
        data.SetTextureCode(code);
    }

    public void SetOuterSplitPointFlags(bool startSplitPoint, bool endSplitPoint)
    {
        data.SetOuterSplitPointFlags(startSplitPoint, endSplitPoint);
    }

    public void SetHandleSuppression(bool suppressStart, bool suppressEnd)
    {
        data.SetHandleSuppression(suppressStart, suppressEnd);
    }

    public void SetWallSpan(Vector3 start, Vector3 end)
    {
        data.SetWallSpan(start, end);
    }

    public void SetWallThickness(float thickness)
    {
        data.SetWallThickness(thickness);
    }

    public void SetWallHeightKeepingBottom(float height)
    {
        data.SetWallHeightKeepingBottom(height);
    }
}
