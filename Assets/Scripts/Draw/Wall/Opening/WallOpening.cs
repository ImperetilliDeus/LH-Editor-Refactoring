using UnityEngine;

public class WallOpening : MonoBehaviour
{
    private const float MinimumModelBoundsSize = 0.0001f;
    private static readonly Quaternion ModelToOpeningRotation = Quaternion.Euler(0f, -90f, 0f);

    [SerializeField] private OpeningData data;
    [SerializeField] private WallOpeningContainer container;
    [SerializeField] private WallOpeningPlacementManager placementManager;

    private Transform startAnchor;
    private Transform endAnchor;
    private WallOpeningMarkerUI markerUI;
    private Transform modelRoot;
    private Transform modelScaleRoot;
    private Transform modelRotationRoot;
    private GameObject activeModelInstance;
    private GameObject activeModelPrefab;
    private bool facingFlipped;
    private bool markerHidden;

    public OpeningData Data => data;
    public bool IsMarkerHidden => markerHidden;
    public OpeningPlacementType Type => data.type;
    public string DoorTypeKey => data.doorTypeKey;
    public string WindowTypeKey => data.windowTypeKey;
    public bool DoorOpensRight => data.doorOpensRight;
    public bool DoorVerticalFlip => data.doorVerticalFlip;
    public OpeningFacingMode FacingMode => data.facingMode;
    public bool IsFacingFlipped => facingFlipped;
    public float CenterDistance => data.centerDistance;
    public float Width => data.width;
    public float Height => data.height;
    public float Depth => data.depth;
    public float BottomY => data.bottomY;
    public WallOpeningContainer Container => container;

    public void Initialize(
        WallOpeningPlacementManager manager,
        WallOpeningContainer ownerContainer,
        OpeningPlacementType openingType,
        string openingDoorTypeKey,
        string openingWindowTypeKey,
        bool openingDoorOpensRight,
        bool openingDoorVerticalFlip,
        float openingCenterDistance,
        float openingWidth,
        float openingHeight,
        float openingDepth,
        float openingBottomY)
    {
        placementManager = manager;
        container = ownerContainer;
        data.Initialize(
            openingType,
            openingDoorTypeKey,
            openingWindowTypeKey,
            openingDoorOpensRight,
            openingDoorVerticalFlip,
            openingCenterDistance,
            openingWidth,
            openingHeight,
            openingDepth,
            openingBottomY);
    }

    public void SetData(OpeningData value)
    {
        data = value;
    }

    public void SetCenterDistance(float value)
    {
        data.centerDistance = value;
    }

    public void SetWidth(float value)
    {
        data.width = value;
    }

    public void SetHeight(float value)
    {
        data.height = value;
    }

    public void SetDepth(float value)
    {
        data.depth = value;
    }

    public void SetBottomY(float value)
    {
        data.bottomY = value;
    }

    public void SetDoorTypeKey(string value)
    {
        data.SetDoorTypeKey(value);
    }

    public void SetWindowTypeKey(string value)
    {
        data.SetWindowTypeKey(value);
    }

    public void SetDoorOpensRight(bool value)
    {
        data.SetDoorOpensRight(value);
    }

    public void SetDoorVerticalFlip(bool value)
    {
        data.SetDoorVerticalFlip(value);
    }

    public void SetFacingMode(OpeningFacingMode value)
    {
        data.facingMode = value;
    }

    // Resolved facing applied to the transform; recomputed from facingMode and the surrounding rooms.
    public void SetFacingFlipped(bool value)
    {
        facingFlipped = value;
    }

    // A wall handle drag moves the opening in its preview before the release decides where it ends up (it may move
    // over to the neighbouring wall), so the marker is hidden for the length of the drag.
    public void SetMarkerHidden(bool hidden)
    {
        if (markerHidden == hidden)
        {
            return;
        }

        markerHidden = hidden;
        if (markerUI != null)
        {
            markerUI.RefreshVisual();
        }
    }

    public void EnsureMarker(Canvas canvas, Camera worldCamera)
    {
        EnsureAnchors();

        if (markerUI == null)
        {
            markerUI = GetComponent<WallOpeningMarkerUI>();
            if (markerUI == null)
            {
                markerUI = gameObject.AddComponent<WallOpeningMarkerUI>();
            }
        }

        markerUI.Initialize(this, placementManager, canvas, worldCamera, startAnchor, endAnchor);
    }

    private void EnsureAnchors()
    {
        if (startAnchor == null)
        {
            Transform existing = transform.Find("MarkerStart");
            startAnchor = existing != null ? existing : new GameObject("MarkerStart").transform;
            startAnchor.SetParent(transform, false);
        }

        if (endAnchor == null)
        {
            Transform existing = transform.Find("MarkerEnd");
            endAnchor = existing != null ? existing : new GameObject("MarkerEnd").transform;
            endAnchor.SetParent(transform, false);
        }

        startAnchor.localPosition = new Vector3(0f, 0f, -0.5f);
        endAnchor.localPosition = new Vector3(0f, 0f, 0.5f);
    }

    public void ApplyModelPrefab(
        GameObject prefab,
        Vector3 localPosition,
        Vector3 localEulerAngles,
        Vector3 localScaleMultiplier,
        Vector3 openingSize,
        Vector3 modelTargetSize,
        Vector3 referenceSize,
        bool fitDepth,
        bool fitHeight,
        bool fitWidth,
        bool useParametricModel,
        string parametricProfileKey,
        Vector3 parametricAuthoredSize,
        bool parametricUsesBlenderLocalAxes)
    {
        if (prefab == null)
        {
            ClearModelPrefab();
            return;
        }

        EnsureModelHierarchy();
        if (modelRoot == null || modelScaleRoot == null || modelRotationRoot == null)
        {
            return;
        }

        bool instanceParentChanged = activeModelInstance != null && activeModelInstance.transform.parent != modelScaleRoot;
        bool prefabChanged = activeModelPrefab != prefab || activeModelInstance == null || instanceParentChanged;
        if (prefabChanged)
        {
            if (activeModelInstance != null)
            {
                Destroy(activeModelInstance);
            }

            activeModelInstance = Instantiate(prefab, modelScaleRoot);
            activeModelInstance.name = prefab.name;
            activeModelPrefab = prefab;
        }

        NormalizePrefabPivotRotations(activeModelInstance != null ? activeModelInstance.transform : null);

        modelRoot.localPosition = localPosition;
        modelRoot.localRotation = Quaternion.identity;
        modelRoot.localScale = CalculateInverseOpeningScale(openingSize);

        modelRotationRoot.localPosition = Vector3.zero;
        modelRotationRoot.localRotation = Quaternion.Euler(localEulerAngles) * ModelToOpeningRotation;
        modelRotationRoot.localScale = Vector3.one;

        modelScaleRoot.localPosition = Vector3.zero;
        modelScaleRoot.localRotation = Quaternion.identity;
        modelScaleRoot.localScale = Vector3.one;

        bool hasParametricModel = useParametricModel || HasParametricModel(activeModelInstance);
        Vector3 effectiveReferenceSize = hasParametricModel && IsValidReferenceSize(parametricAuthoredSize)
            ? parametricAuthoredSize
            : referenceSize;
        modelScaleRoot.localScale = hasParametricModel
            ? CalculateModelScaleMultiplier(localScaleMultiplier)
            : CalculateReferenceModelScale(
                localScaleMultiplier,
                modelTargetSize,
                effectiveReferenceSize,
                fitDepth,
                fitHeight,
                fitWidth);

        if (hasParametricModel)
        {
            ApplyParametricModelSize(
                activeModelInstance,
                modelTargetSize,
                effectiveReferenceSize,
                parametricUsesBlenderLocalAxes,
                parametricProfileKey);
        }
        LayerUtility.ApplyLayer(
            modelRoot.gameObject,
            data.type == OpeningPlacementType.Door
                ? LayerUtility.DoorLayerName
                : LayerUtility.WindowLayerName,
            true);
    }

    public void ClearModelPrefab()
    {
        if (activeModelInstance != null)
        {
            Destroy(activeModelInstance);
        }

        activeModelInstance = null;
        activeModelPrefab = null;
        if (modelRoot != null)
        {
            modelRoot.localPosition = Vector3.zero;
            modelRoot.localRotation = Quaternion.identity;
            modelRoot.localScale = Vector3.one;
        }

        if (modelScaleRoot != null)
        {
            modelScaleRoot.localPosition = Vector3.zero;
            modelScaleRoot.localRotation = Quaternion.identity;
            modelScaleRoot.localScale = Vector3.one;
        }

        if (modelRotationRoot != null)
        {
            modelRotationRoot.localPosition = Vector3.zero;
            modelRotationRoot.localRotation = Quaternion.identity;
            modelRotationRoot.localScale = Vector3.one;
        }
    }

    private void EnsureModelHierarchy()
    {
        if (modelRoot == null)
        {
            Transform existing = transform.Find("ModelRoot");
            modelRoot = existing != null ? existing : new GameObject("ModelRoot").transform;
            modelRoot.SetParent(transform, false);
        }

        Transform legacyScaleRoot = modelRoot.Find("ModelScaleRoot");
        if (legacyScaleRoot != null)
        {
            if (modelScaleRoot == legacyScaleRoot)
            {
                modelScaleRoot = null;
            }

            if (modelRotationRoot != null && modelRotationRoot.IsChildOf(legacyScaleRoot))
            {
                modelRotationRoot = null;
            }

            DestroyModelHierarchyObject(legacyScaleRoot.gameObject);
        }

        if (modelRotationRoot == null || modelRotationRoot.parent != modelRoot)
        {
            Transform existing = modelRoot.Find("ModelRotationRoot");
            modelRotationRoot = existing != null ? existing : new GameObject("ModelRotationRoot").transform;
            modelRotationRoot.SetParent(modelRoot, false);
        }

        if (modelScaleRoot == null || modelScaleRoot.parent != modelRotationRoot)
        {
            Transform existing = modelRotationRoot.Find("ModelScaleRoot");
            modelScaleRoot = existing != null ? existing : new GameObject("ModelScaleRoot").transform;
            modelScaleRoot.SetParent(modelRotationRoot, false);
        }
    }

    private static void DestroyModelHierarchyObject(GameObject target)
    {
        if (target == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Destroy(target);
        }
        else
        {
            DestroyImmediate(target);
        }
    }

    private static void NormalizePrefabPivotRotations(Transform root)
    {
        if (root == null)
        {
            return;
        }

        Transform[] children = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child != null && child.name == "Pivot")
            {
                child.localRotation = Quaternion.identity;
            }
        }
    }

    private static Vector3 CalculateReferenceModelScale(
        Vector3 localScaleMultiplier,
        Vector3 modelTargetSize,
        Vector3 referenceSize,
        bool fitDepth,
        bool fitHeight,
        bool fitWidth)
    {
        Vector3 clampedMultiplier = new Vector3(
            Mathf.Max(MinimumModelBoundsSize, localScaleMultiplier.x),
            Mathf.Max(MinimumModelBoundsSize, localScaleMultiplier.y),
            Mathf.Max(MinimumModelBoundsSize, localScaleMultiplier.z));

        Vector3 clampedReferenceSize = new Vector3(
            Mathf.Max(MinimumModelBoundsSize, referenceSize.x),
            Mathf.Max(MinimumModelBoundsSize, referenceSize.y),
            Mathf.Max(MinimumModelBoundsSize, referenceSize.z));

        return new Vector3(
            fitWidth ? clampedMultiplier.x * modelTargetSize.x / clampedReferenceSize.x : clampedMultiplier.x,
            fitHeight ? clampedMultiplier.y * modelTargetSize.y / clampedReferenceSize.y : clampedMultiplier.y,
            fitDepth ? clampedMultiplier.z * modelTargetSize.z / clampedReferenceSize.z : clampedMultiplier.z);
    }

    private static Vector3 CalculateModelScaleMultiplier(Vector3 localScaleMultiplier)
    {
        return new Vector3(
            Mathf.Max(MinimumModelBoundsSize, localScaleMultiplier.x),
            Mathf.Max(MinimumModelBoundsSize, localScaleMultiplier.y),
            Mathf.Max(MinimumModelBoundsSize, localScaleMultiplier.z));
    }

    private static Vector3 CalculateInverseOpeningScale(Vector3 targetSize)
    {
        return new Vector3(
            InverseScaleAxis(targetSize.x),
            InverseScaleAxis(targetSize.y),
            InverseScaleAxis(targetSize.z));
    }

    private static float InverseScaleAxis(float value)
    {
        return Mathf.Abs(value) > MinimumModelBoundsSize ? 1f / value : 1f;
    }

    private static bool HasParametricModel(GameObject modelInstance)
    {
        if (modelInstance == null)
        {
            return false;
        }

        return modelInstance.GetComponentInChildren<ParametricOpeningModel>(true) != null ||
               ParametricOpeningModel.HasParametricParts(modelInstance.transform);
    }

    private static bool IsValidReferenceSize(Vector3 value)
    {
        return value.x > MinimumModelBoundsSize &&
               value.y > MinimumModelBoundsSize &&
               value.z > MinimumModelBoundsSize;
    }

    private static void ApplyParametricModelSize(
        GameObject modelInstance,
        Vector3 modelTargetSize,
        Vector3 referenceSize,
        bool usesBlenderLocalAxes,
        string parametricProfileKey)
    {
        ParametricOpeningModel parametricModel = modelInstance.GetComponentInChildren<ParametricOpeningModel>(true);
        if (parametricModel == null)
        {
            parametricModel = modelInstance.AddComponent<ParametricOpeningModel>();
        }

        parametricModel.ApplyOpeningSize(modelTargetSize, referenceSize, usesBlenderLocalAxes, parametricProfileKey);
    }
}
