using System.Collections.Generic;
using UnityEngine;

// Where a catalog piece sits in the world without its prefab: the renderer boxes the catalog keeps, moved by the
// piece's transform, as FurnitureInstance.CalculateWorldBounds encloses its renderers' bounds.
public static class LhWebFurnitureGeometry
{
    public static Bounds WorldBounds(LhWebFurnitureItem item, Vector3 position, Vector3 eulerAngles, Vector3 scale)
    {
        LhExportRotation rotation = LhExportRotationMath.Euler(eulerAngles);
        bool any = false;
        Vector3 min = Vector3.zero;
        Vector3 max = Vector3.zero;
        if (item.rendererBoxes != null)
        {
            for (int i = 0; i < item.rendererBoxes.Count; i++)
            {
                LhWebRendererBox box = item.rendererBoxes[i];
                if (box?.corners == null)
                {
                    continue;
                }

                for (int j = 0; j < box.corners.Count; j++)
                {
                    Vector3 local = Vector3.Scale(box.corners[j].ToVector3(), scale);
                    Vector3 world = position + LhExportRotationMath.RotatePoint(rotation, local);
                    if (!any)
                    {
                        min = max = world;
                        any = true;
                    }
                    else
                    {
                        min = Vector3.Min(min, world);
                        max = Vector3.Max(max, world);
                    }
                }
            }
        }

        if (any)
        {
            return new Bounds((min + max) * 0.5f, max - min);
        }

        Vector3 size = Vector3.Scale(item.boundsSize.ToVector3(), scale);
        if (size.sqrMagnitude <= 0.000001f)
        {
            size = Vector3.one;
        }

        return new Bounds(position, size);
    }

    // The piece's floor outline for a plan view: the box around its renderer boxes in its own XZ, scaled, turned by
    // the transform and moved to its position. Four corners in order.
    public static List<Vector3> Footprint(LhWebFurnitureItem item, Vector3 position, Vector3 eulerAngles, Vector3 scale)
    {
        bool any = false;
        float minX = 0f;
        float maxX = 0f;
        float minZ = 0f;
        float maxZ = 0f;
        if (item.rendererBoxes != null)
        {
            foreach (LhWebRendererBox box in item.rendererBoxes)
            {
                if (box?.corners == null)
                {
                    continue;
                }

                foreach (LhWorkVector3Dto corner in box.corners)
                {
                    Vector3 local = Vector3.Scale(corner.ToVector3(), scale);
                    if (!any)
                    {
                        minX = maxX = local.x;
                        minZ = maxZ = local.z;
                        any = true;
                    }
                    else
                    {
                        minX = Mathf.Min(minX, local.x);
                        maxX = Mathf.Max(maxX, local.x);
                        minZ = Mathf.Min(minZ, local.z);
                        maxZ = Mathf.Max(maxZ, local.z);
                    }
                }
            }
        }

        if (!any)
        {
            Vector3 half = Vector3.Scale(item.boundsSize.ToVector3(), scale) * 0.5f;
            minX = -half.x;
            maxX = half.x;
            minZ = -half.z;
            maxZ = half.z;
        }

        LhExportRotation rotation = LhExportRotationMath.Euler(eulerAngles);
        var corners = new List<Vector3>(4);
        foreach (Vector3 local in new[] { new Vector3(minX, 0f, minZ), new Vector3(maxX, 0f, minZ), new Vector3(maxX, 0f, maxZ), new Vector3(minX, 0f, maxZ) })
        {
            Vector3 world = position + LhExportRotationMath.RotatePoint(rotation, local);
            world.y = position.y;
            corners.Add(world);
        }

        return corners;
    }

    // Whether the bounds, shrunk by the padding on every side as the editor's overlap box is, run into any of the
    // other pieces' bounds. The web has no colliders, so only other furniture blocks a placement.
    public static bool Overlaps(Bounds bounds, IEnumerable<Bounds> others, float padding)
    {
        Vector3 halfExtents = FurniturePlacementMath.OverlapHalfExtents(bounds.extents, padding);
        Vector3 min = bounds.center - halfExtents;
        Vector3 max = bounds.center + halfExtents;
        foreach (Bounds other in others)
        {
            if (min.x <= other.max.x && max.x >= other.min.x &&
                min.y <= other.max.y && max.y >= other.min.y &&
                min.z <= other.max.z && max.z >= other.min.z)
            {
                return true;
            }
        }

        return false;
    }
}
