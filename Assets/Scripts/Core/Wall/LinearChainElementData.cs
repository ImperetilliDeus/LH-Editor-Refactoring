using UnityEngine;

// One straight piece of a split wall line: a plain wall, or an opening container seen through its outer vertices.
// Split flags mark ends that are split points (the line continues straight through them).
public struct LinearChainElementData
{
    public int startVertexId;
    public int endVertexId;
    public Vector3 startPoint;
    public Vector3 endPoint;
    public bool isContainer;
    public bool startSplitPoint;
    public bool endSplitPoint;

    public bool ContainsVertexId(int vertexId)
    {
        return startVertexId == vertexId || endVertexId == vertexId;
    }

    // 0 when the vertex is not an end of this element.
    public int GetOppositeVertexId(int vertexId)
    {
        if (startVertexId == vertexId)
        {
            return endVertexId;
        }

        if (endVertexId == vertexId)
        {
            return startVertexId;
        }

        return 0;
    }

    // Vector3.zero when the vertex is not an end of this element.
    public Vector3 GetPointForVertex(int vertexId)
    {
        if (startVertexId == vertexId)
        {
            return startPoint;
        }

        if (endVertexId == vertexId)
        {
            return endPoint;
        }

        return Vector3.zero;
    }

    public bool IsSplitPointVertex(int vertexId)
    {
        return (startVertexId == vertexId && startSplitPoint) ||
               (endVertexId == vertexId && endSplitPoint);
    }
}
