using UnityEngine;

// Spans, outer vertex ids and outer end flags of the two walls that replace a container and its neighbour when
// an outer split point is dragged past the neighbour. The inner ends share the split vertex.
public struct OpeningRepartitionSpans
{
    public Vector3 leftStart;
    public Vector3 leftEnd;
    public Vector3 rightStart;
    public Vector3 rightEnd;
    public int leftStartVertexId;
    public int rightEndVertexId;
    public bool suppressLeftStartHandle;
    public bool suppressRightEndHandle;
    public bool leftStartSplitPoint;
    public bool rightEndSplitPoint;
}
