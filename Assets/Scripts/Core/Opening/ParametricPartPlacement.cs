using System.Collections.Generic;
using UnityEngine;

public enum ParametricPartVisibility
{
    // Leave the part's active state alone.
    Keep,
    Show,

    // Deactivate the part and leave its transform as it is.
    Hide,
}

public enum ParametricPartRotation
{
    // The rotation the part had when the model was cached.
    Original,
    Identity,

    // Quaternion.Euler(eulerAngles).
    Euler,
}

// Where one named part of a parametric door/window model goes: local position and target local size. The
// scene side turns the size into a scale from the part's authored size; rotation follows the rotation mode.
public struct ParametricPartPlacement
{
    public string name;
    public Vector3 position;
    public Vector3 size;
    public ParametricPartVisibility visibility;
    public ParametricPartRotation rotation;
    public Vector3 eulerAngles;

    public ParametricPartPlacement(string name, Vector3 position, Vector3 size)
    {
        this.name = name;
        this.position = position;
        this.size = size;
        visibility = ParametricPartVisibility.Keep;
        rotation = ParametricPartRotation.Original;
        eulerAngles = Vector3.zero;
    }

    // Layouts list placements in the order the parts must be written; a later placement for the same part wins.
    public static void Add(List<ParametricPartPlacement> output, string name, Vector3 position, Vector3 size)
    {
        output.Add(new ParametricPartPlacement(name, position, size));
    }

    // Shows or hides the part; a hidden part keeps its current transform.
    public static void AddWithVisibility(
        List<ParametricPartPlacement> output,
        string name,
        bool active,
        Vector3 position,
        Vector3 size,
        ParametricPartRotation rotation = ParametricPartRotation.Original,
        Vector3 eulerAngles = default)
    {
        output.Add(new ParametricPartPlacement(name, position, size)
        {
            visibility = active ? ParametricPartVisibility.Show : ParametricPartVisibility.Hide,
            rotation = rotation,
            eulerAngles = eulerAngles,
        });
    }
}
