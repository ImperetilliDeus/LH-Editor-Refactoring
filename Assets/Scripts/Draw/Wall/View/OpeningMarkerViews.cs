using System.Collections.Generic;
using UnityEngine;

// Registered opening marker UIs and the cached view/geometry state that decides when they need a refresh.
// Camera, canvas and wall root are passed per call because WallOpeningPlacementManager owns and may replace them.
public sealed class OpeningMarkerViews
{
    private readonly HashSet<WallOpeningMarkerUI> markers = new HashSet<WallOpeningMarkerUI>();
    private readonly List<WallOpeningMarkerUI> removedMarkers = new List<WallOpeningMarkerUI>();
    private Vector3 lastCameraPosition;
    private Quaternion lastCameraRotation;
    private float lastCameraOrthoSize;
    private int lastScreenWidth;
    private int lastScreenHeight;
    private float lastCanvasScaleFactor;
    private Camera lastCanvasWorldCamera;
    private int lastGeometryHash;

    public void Register(WallOpeningMarkerUI marker)
    {
        markers.Add(marker);
    }

    public void Unregister(WallOpeningMarkerUI marker)
    {
        markers.Remove(marker);
    }

    // Refreshes every live marker and forgets markers whose objects were destroyed.
    public void RefreshAll()
    {
        if (markers.Count == 0)
        {
            return;
        }

        removedMarkers.Clear();
        foreach (WallOpeningMarkerUI marker in markers)
        {
            if (marker == null)
            {
                removedMarkers.Add(marker);
                continue;
            }

            marker.RefreshVisual();
        }

        for (int i = 0; i < removedMarkers.Count; i++)
        {
            markers.Remove(removedMarkers[i]);
        }
    }

    public void CacheViewState(Camera camera, Canvas canvas)
    {
        if (camera == null)
        {
            return;
        }

        Transform cameraTransform = camera.transform;
        lastCameraPosition = cameraTransform.position;
        lastCameraRotation = cameraTransform.rotation;
        lastCameraOrthoSize = camera.orthographicSize;
        lastScreenWidth = Screen.width;
        lastScreenHeight = Screen.height;
        if (canvas != null)
        {
            lastCanvasScaleFactor = canvas.scaleFactor;
            lastCanvasWorldCamera = canvas.worldCamera;
        }
        else
        {
            lastCanvasScaleFactor = 0f;
            lastCanvasWorldCamera = null;
        }
    }

    public bool HasViewStateChanged(Camera camera, Canvas canvas)
    {
        bool cameraChanged = HasCameraChanged(camera);
        bool screenChanged = Screen.width != lastScreenWidth || Screen.height != lastScreenHeight;
        bool canvasChanged = HasCanvasChanged(canvas);

        return cameraChanged || screenChanged || canvasChanged;
    }

    public bool HasGeometryChanged(Transform wallRoot)
    {
        return CalculateGeometryHash(wallRoot) != lastGeometryHash;
    }

    public void CaptureGeometry(Transform wallRoot)
    {
        lastGeometryHash = CalculateGeometryHash(wallRoot);
    }

    private bool HasCameraChanged(Camera camera)
    {
        if (camera == null)
        {
            return false;
        }

        Transform cameraTransform = camera.transform;
        return cameraTransform.position != lastCameraPosition ||
            cameraTransform.rotation != lastCameraRotation ||
            !Mathf.Approximately(camera.orthographicSize, lastCameraOrthoSize);
    }

    private bool HasCanvasChanged(Canvas canvas)
    {
        float currentCanvasScale = canvas != null ? canvas.scaleFactor : 0f;
        Camera currentCanvasCamera = canvas != null ? canvas.worldCamera : null;
        return !Mathf.Approximately(currentCanvasScale, lastCanvasScaleFactor) ||
            currentCanvasCamera != lastCanvasWorldCamera;
    }

    private static int CalculateGeometryHash(Transform wallRoot)
    {
        unchecked
        {
            int hash = 17;
            if (wallRoot == null)
            {
                return hash;
            }

            WallOpening[] openings = wallRoot.GetComponentsInChildren<WallOpening>(true);
            hash = hash * 31 + openings.Length;
            for (int i = 0; i < openings.Length; i++)
            {
                WallOpening opening = openings[i];
                if (opening == null || !opening.gameObject.activeInHierarchy)
                {
                    continue;
                }

                hash = AddOpeningGeometryToHash(hash, opening);
            }

            return hash;
        }
    }

    private static int AddOpeningGeometryToHash(int hash, WallOpening opening)
    {
        unchecked
        {
            Transform openingTransform = opening.transform;
            hash = hash * 31 + openingTransform.position.GetHashCode();
            hash = hash * 31 + openingTransform.rotation.GetHashCode();
            hash = hash * 31 + openingTransform.localScale.GetHashCode();
            hash = hash * 31 + opening.CenterDistance.GetHashCode();
            hash = hash * 31 + opening.Width.GetHashCode();
            hash = hash * 31 + opening.Depth.GetHashCode();

            WallOpeningContainer container = opening.Container;
            if (container != null)
            {
                hash = hash * 31 + container.WallStart.GetHashCode();
                hash = hash * 31 + container.WallEnd.GetHashCode();
                hash = hash * 31 + container.WallThickness.GetHashCode();
            }

            return hash;
        }
    }
}
