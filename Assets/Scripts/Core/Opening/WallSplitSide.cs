using System.Collections.Generic;
using UnityEngine;

// One of the two walls that replace a wall split at a point: its line, the vertex ids and flags of its ends, and
// the openings it takes (measured from its own start). Without openings it becomes a plain wall. A vertex id of 0
// is a new end that gets an id when the vertex ids are assigned.
public struct WallSplitSide
{
    public Vector3 start;
    public Vector3 end;
    public int startVertexId;
    public int endVertexId;
    public bool suppressStartHandle;
    public bool suppressEndHandle;
    public bool startSplitPoint;
    public bool endSplitPoint;
    public List<OpeningData> openings;

    public bool HasOpenings => openings != null && openings.Count > 0;

    // A side no longer than a wall piece is not built.
    public bool IsKept(float minimumSegmentLength)
    {
        return Vector3.Distance(start, end) > minimumSegmentLength;
    }
}

// The far end of a wall: where it is, its vertex id and its flags.
public struct WallEndInfo
{
    public Vector3 point;
    public int vertexId;
    public bool suppressHandle;
    public bool splitPoint;
}
