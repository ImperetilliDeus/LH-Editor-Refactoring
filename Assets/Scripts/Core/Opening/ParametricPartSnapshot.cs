using UnityEngine;

// What a parametric model part looked like when the model was cached, plus how it reacts to resizing. All
// resize math works from this snapshot, never from the part's current transform.
public struct ParametricPartSnapshot
{
    public string name;
    public Vector3 localPosition;
    public Vector3 localScale;

    // Authored size in model-local units (mesh bounds times scale, or a per-profile authored size).
    public Vector3 size;
    public bool stretchX;
    public bool stretchY;
    public bool stretchZ;
    public bool additiveStretchX;
    public bool additiveStretchY;
    public bool additiveStretchZ;
    public bool isRailingVerticalBar;
    public AxisAnchor anchorX;
    public AxisAnchor anchorY;
    public AxisAnchor anchorZ;
}
