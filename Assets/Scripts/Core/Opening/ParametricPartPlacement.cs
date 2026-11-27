using System.Collections.Generic;
using UnityEngine;

// Where one named part of a parametric door/window model goes: local position and target local size. The
// scene side turns the size into a scale from the part's authored size and keeps the part's original rotation.
public struct ParametricPartPlacement
{
    public string name;
    public Vector3 position;
    public Vector3 size;

    public ParametricPartPlacement(string name, Vector3 position, Vector3 size)
    {
        this.name = name;
        this.position = position;
        this.size = size;
    }

    // Layouts list placements in the order the parts must be written; a later placement for the same part wins.
    public static void Add(List<ParametricPartPlacement> output, string name, Vector3 position, Vector3 size)
    {
        output.Add(new ParametricPartPlacement(name, position, size));
    }
}
