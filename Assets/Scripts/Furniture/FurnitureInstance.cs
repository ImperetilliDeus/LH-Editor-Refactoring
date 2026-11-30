using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class FurnitureInstance : MonoBehaviour
{
    [SerializeField] private string catalogCode = string.Empty;
    [SerializeField] private string exportCode = string.Empty;
    [SerializeField] private string nativeCode = string.Empty;
    [SerializeField] private string furnishLocationCode = string.Empty;
    [SerializeField] private List<FurnitureDefectCatalogEntry> exportDefects = new List<FurnitureDefectCatalogEntry>();
    [SerializeField] private bool isPlaced;
    [SerializeField] private Room currentRoom;
    [SerializeField] private Vector3 boundsSize = Vector3.one;
    [SerializeField] private Vector3 placementOffset = Vector3.zero;
    [SerializeField] private Vector3 defaultEulerAngles = Vector3.zero;
    [SerializeField] private float catalogScaleMultiplier = FurnitureCatalogItem.DefaultScaleMultiplier;

    private readonly List<Renderer> cachedRenderers = new List<Renderer>();

    public string CatalogCode => catalogCode;
    public string ExportCode => FurnitureCatalogRules.ResolveExportCode(exportCode, catalogCode);
    public string NativeCode => nativeCode;
    public string FurnishLocationCode => furnishLocationCode;
    public IReadOnlyList<FurnitureDefectCatalogEntry> ExportDefects => exportDefects;
    public bool IsPlaced => isPlaced;
    public Room CurrentRoom => currentRoom;
    public Vector3 BoundsSize => boundsSize;
    public Vector3 PlacementOffset => placementOffset;
    public Vector3 DefaultEulerAngles => defaultEulerAngles;
    public float CatalogScaleMultiplier => catalogScaleMultiplier;

    public void Initialize(FurnitureCatalogItem item)
    {
        if (item == null)
        {
            return;
        }

        catalogCode = item.code ?? string.Empty;
        exportCode = FurnitureCatalogRules.ResolveExportCode(item.exportCode, catalogCode);
        nativeCode = item.nativeCode ?? string.Empty;
        boundsSize = item.boundsSize;
        placementOffset = item.placementOffset;
        defaultEulerAngles = item.defaultEulerAngles;
        catalogScaleMultiplier = item.ResolvedScaleMultiplier;
        FurnitureDefects.CopyInto(item.defects, exportDefects);
        furnishLocationCode = FurnitureDefects.FirstLocationCode(item.defects);
    }

    public void SetPlaced(bool value)
    {
        isPlaced = value;
    }

    public void SetCurrentRoom(Room room)
    {
        currentRoom = room;
    }

    public void SetFurnishLocationCode(string locationCode)
    {
        furnishLocationCode = locationCode ?? string.Empty;
    }

    public void SetExportDefects(IEnumerable<FurnitureDefectCatalogEntry> defects)
    {
        FurnitureDefects.CopyInto(defects, exportDefects);
    }

    public Bounds CalculateWorldBounds()
    {
        CacheRenderers();
        bool hasRendererBounds = false;
        Bounds bounds = new Bounds(transform.position, Vector3.zero);

        for (int i = 0; i < cachedRenderers.Count; i++)
        {
            Renderer currentRenderer = cachedRenderers[i];
            if (currentRenderer == null || !currentRenderer.enabled)
            {
                continue;
            }

            if (!hasRendererBounds)
            {
                bounds = currentRenderer.bounds;
                hasRendererBounds = true;
            }
            else
            {
                bounds.Encapsulate(currentRenderer.bounds);
            }
        }

        if (hasRendererBounds)
        {
            boundsSize = bounds.size;
            return bounds;
        }

        Vector3 scaledSize = Vector3.Scale(boundsSize, transform.lossyScale);
        if (scaledSize.sqrMagnitude <= 0.000001f)
        {
            scaledSize = Vector3.one;
        }

        return new Bounds(transform.position, scaledSize);
    }

    public void ApplyLayerRecursively()
    {
        LayerUtility.ApplyLayer(gameObject, LayerUtility.FurnishLayerName, true);
    }

    private void CacheRenderers()
    {
        cachedRenderers.Clear();
        cachedRenderers.AddRange(GetComponentsInChildren<Renderer>(true));
    }
}
