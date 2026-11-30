using UnityEngine;

public partial class WallOpeningPlacementManager
{
    private bool CanEditOpenings()
    {
        return modeManager != null && modeManager.IsMode(EditorMode.DetailEdit);
    }

    private Wall GetSelectedWallComponent()
    {
        if (wallSelectionManager == null)
        {
            return null;
        }

        if (wallSelectionManager.SelectedWall != null)
        {
            return wallSelectionManager.SelectedWall.GetComponent<Wall>();
        }

        WallOpeningContainer selectedContainer = wallSelectionManager.GetSelectedContainer();
        return selectedContainer != null ? ResolveDefaultSplitSegment(selectedContainer) : null;
    }

    public float UnitsToMillimeters(float units)
    {
        return MeasurementUnits.UnitsToMillimeters(units);
    }

    public float GetSelectedOpeningBottomOffsetMillimeters(float fallbackValue, OpeningPlacementType requiredType)
    {
        if (!CanUseSelectedOpeningBottomOffset(requiredType))
        {
            return fallbackValue;
        }

        return UnitsToMillimeters(SelectedOpening.BottomY - SelectedOpening.Container.WallBottomY);
    }

    private bool CanUseSelectedOpeningBottomOffset(OpeningPlacementType requiredType)
    {
        return SelectedOpening != null
            && SelectedOpening.Type == requiredType
            && SelectedOpening.Container != null;
    }

    public void ApplySelectedDoorWidthFromInput(string inputText)
    {
        ApplySelectedOpeningWidthFromInput(inputText, OpeningPlacementType.Door, value => defaultDoorWidthMillimeters = value);
    }

    public void ApplySelectedDoorHeightFromInput(string inputText)
    {
        ApplySelectedOpeningHeightFromInput(inputText, OpeningPlacementType.Door, value => defaultDoorHeightMillimeters = value);
    }

    public void ApplySelectedWindowWidthFromInput(string inputText)
    {
        ApplySelectedOpeningWidthFromInput(inputText, OpeningPlacementType.Window, value => defaultWindowWidthMillimeters = value);
    }

    public void ApplySelectedWindowHeightFromInput(string inputText)
    {
        ApplySelectedOpeningHeightFromInput(inputText, OpeningPlacementType.Window, value => defaultWindowHeightMillimeters = value);
    }

    private void ApplySelectedOpeningWidthFromInput(
        string inputText,
        OpeningPlacementType requiredType,
        System.Action<float> updateDefaultValue)
    {
        ApplySelectedOpeningDimensionFromInput(
            inputText,
            requiredType,
            updateDefaultValue,
            (opening, container, valueInUnits) =>
            {
                if (!TryResolveOpeningWidth(container, opening, valueInUnits, out float clampedWidth))
                {
                    return false;
                }

                opening.SetWidth(clampedWidth);
                return true;
            });
    }

    private void ApplySelectedOpeningHeightFromInput(
        string inputText,
        OpeningPlacementType requiredType,
        System.Action<float> updateDefaultValue)
    {
        ApplySelectedOpeningDimensionFromInput(
            inputText,
            requiredType,
            updateDefaultValue,
            (opening, container, valueInUnits) =>
            {
                if (!TryResolveOpeningHeight(container, opening, valueInUnits, out float clampedHeight))
                {
                    return false;
                }

                opening.SetHeight(clampedHeight);
                return true;
            });
    }

    public void ApplySelectedDoorDepthFromInput(string inputText)
    {
        ApplySelectedOpeningDepthFromInput(inputText, OpeningPlacementType.Door, value => defaultDoorDepthMillimeters = value);
    }

    public void ApplySelectedWindowDepthFromInput(string inputText)
    {
        ApplySelectedOpeningDepthFromInput(inputText, OpeningPlacementType.Window, value => defaultWindowDepthMillimeters = value);
    }

    private void ApplySelectedOpeningDepthFromInput(
        string inputText,
        OpeningPlacementType requiredType,
        System.Action<float> updateDefaultValue)
    {
        if (!TryParsePositiveMillimeters(inputText, out float millimeters))
        {
            RefreshOpeningDetailInputs(true);
            return;
        }

        if (SelectedOpening == null || SelectedOpening.Container == null || SelectedOpening.Type != requiredType)
        {
            updateDefaultValue?.Invoke(millimeters);
            RefreshOpeningDetailInputs(true);
            return;
        }

        float depth = ResolveSelectedOpeningDepthFromInputMillimeters(SelectedOpening, millimeters);

        SelectedOpening.SetDepth(depth);
        RebuildSelectedOpening();
    }

    private float ResolveSelectedOpeningDepthFromInputMillimeters(WallOpening opening, float millimeters)
    {
        TryGetOpeningTypeDefinition(opening, out OpeningTypeCatalogItem definition);
        return OpeningEditRules.ResolveDepth(
            opening.Container.WallThickness,
            MillimetersToUnits(millimeters),
            ResolveSizeLimits(definition));
    }

    public void ApplySelectedDoorBottomOffsetFromInput(string inputText)
    {
        ApplySelectedOpeningBottomOffsetFromInput(inputText, OpeningPlacementType.Door);
    }

    public void ApplySelectedWindowBottomOffsetFromInput(string inputText)
    {
        ApplySelectedOpeningBottomOffsetFromInput(inputText, OpeningPlacementType.Window);
    }

    public void ApplySelectedDoorTypeFromDropdown(int optionIndex)
    {
        ApplySelectedOpeningTypeFromDropdown(
            optionIndex,
            OpeningPlacementType.Door,
            GetDoorTypeKeyForOption,
            key => SelectedOpening.SetDoorTypeKey(key));
    }

    public void ApplySelectedWindowTypeFromDropdown(int optionIndex)
    {
        ApplySelectedOpeningTypeFromDropdown(
            optionIndex,
            OpeningPlacementType.Window,
            GetWindowTypeKeyForOption,
            key => SelectedOpening.SetWindowTypeKey(key));
    }

    private void ApplySelectedOpeningTypeFromDropdown(
        int optionIndex,
        OpeningPlacementType requiredType,
        System.Func<int, string> resolveTypeKey,
        System.Action<string> applyTypeKey)
    {
        if (SelectedOpening == null || SelectedOpening.Type != requiredType)
        {
            return;
        }

        string nextTypeKey = resolveTypeKey(optionIndex);
        applyTypeKey(nextTypeKey);
        ApplySelectedOpeningTypeSizeConstraints();
        RebuildSelectedOpening();
    }

    private void ApplySelectedOpeningDimensionFromInput(
        string inputText,
        OpeningPlacementType? requiredType,
        System.Action<float> updateDefaultValue,
        System.Func<WallOpening, WallOpeningContainer, float, bool> applyToOpening)
    {
        if (!TryParsePositiveMillimeters(inputText, out float millimeters))
        {
            RefreshOpeningDetailInputs(true);
            return;
        }

        if (!CanApplySelectedOpeningDimension(requiredType))
        {
            updateDefaultValue?.Invoke(millimeters);
            RefreshOpeningDetailInputs(true);
            return;
        }

        WallOpeningContainer container = SelectedOpening.Container;
        if (container == null || applyToOpening == null)
        {
            RefreshOpeningDetailInputs(true);
            return;
        }

        float units = MillimetersToUnits(millimeters);
        if (!applyToOpening(SelectedOpening, container, units))
        {
            RefreshOpeningDetailInputs(true);
            return;
        }

        RebuildSelectedOpening();
    }

    private bool CanApplySelectedOpeningDimension(OpeningPlacementType? requiredType)
    {
        return SelectedOpening != null
            && (!requiredType.HasValue || SelectedOpening.Type == requiredType.Value);
    }

    private void ApplySelectedOpeningTypeSizeConstraints()
    {
        if (SelectedOpening == null || SelectedOpening.Container == null)
        {
            return;
        }

        WallOpening opening = SelectedOpening;
        string typeKey = OpeningTypeResolver.ResolveTypeKey(opening);
        CollectOpenings(opening.Container, cachedOpenings);
        int targetIndex = CollectOpeningData(cachedOpenings, opening, cachedOpeningData);
        opening.SetData(OpeningEditRules.ChangeModel(
            opening.Container.Data,
            cachedOpeningData,
            targetIndex,
            opening.Data,
            typeKey,
            ResolveSizeDefinition(opening.Type, typeKey),
            MillimetersToUnits(minimumSideWallMillimeters),
            MinimumWallSegmentLength));
    }

    private void ApplySelectedOpeningBottomOffsetFromInput(string inputText, OpeningPlacementType requiredType)
    {
        if (!UnitDisplayUtility.TryParseMillimeters(inputText, out float millimeters))
        {
            RefreshOpeningDetailInputs(true);
            return;
        }

        if (SelectedOpening == null || SelectedOpening.Type != requiredType)
        {
            UpdateDefaultBottomOffsetMillimeters(requiredType, millimeters);
            RefreshOpeningDetailInputs(true);
            return;
        }

        WallOpeningContainer container = SelectedOpening.Container;
        if (container == null)
        {
            RefreshOpeningDetailInputs(true);
            return;
        }

        ApplySelectedOpeningBottomOffset(container, millimeters);
        RebuildSelectedOpening();
    }

    private void ApplySelectedOpeningBottomOffset(WallOpeningContainer container, float millimeters)
    {
        TryGetOpeningTypeDefinition(SelectedOpening, out OpeningTypeCatalogItem definition);
        OpeningEditRules.ResolveBottomOffset(
            container.Data,
            SelectedOpening.Height,
            MillimetersToUnits(millimeters),
            MinimumWallSegmentLength,
            ResolveSizeLimits(definition),
            out float bottomY,
            out float height);
        SelectedOpening.SetBottomY(bottomY);
        SelectedOpening.SetHeight(height);
    }

    private void UpdateDefaultBottomOffsetMillimeters(OpeningPlacementType requiredType, float millimeters)
    {
        if (requiredType == OpeningPlacementType.Door)
        {
            defaultDoorBottomOffsetMillimeters = millimeters;
            return;
        }

        defaultWindowBottomOffsetMillimeters = millimeters;
    }

    private void RebuildSelectedOpening()
    {
        if (SelectedOpening == null || SelectedOpening.Container == null)
        {
            RefreshOpeningDetailInputs(true);
            return;
        }

        RebuildContainer(SelectedOpening.Container, false);
        RefreshSelectedWallForContainer(SelectedOpening.Container, SelectedOpening.CenterDistance);

        RefreshOpeningDetailInputs(true);
    }

    private void RefreshOpeningDetailInputs(bool force)
    {
        presentationController.RefreshOpeningDetailInputs(
            doorUIController,
            windowUIController,
            SelectedOpening,
            defaultDoorWidthMillimeters,
            defaultDoorHeightMillimeters,
            defaultDoorDepthMillimeters,
            defaultDoorBottomOffsetMillimeters,
            defaultWindowWidthMillimeters,
            defaultWindowHeightMillimeters,
            defaultWindowDepthMillimeters,
            defaultWindowBottomOffsetMillimeters,
            force);
    }

    private void BindButtons()
    {
        if (addDoorButton != null)
        {
            addDoorButton.onClick.AddListener(CreateDoorOnSelectedWall);
        }

        if (addWindowButton != null)
        {
            addWindowButton.onClick.AddListener(CreateWindowOnSelectedWall);
        }

        if (addSplitPointButton != null)
        {
            addSplitPointButton.onClick.AddListener(BeginSplitPointPlacementMode);
        }
    }

    private void UnbindButtons()
    {
        if (addDoorButton != null)
        {
            addDoorButton.onClick.RemoveListener(CreateDoorOnSelectedWall);
        }

        if (addWindowButton != null)
        {
            addWindowButton.onClick.RemoveListener(CreateWindowOnSelectedWall);
        }

        if (addSplitPointButton != null)
        {
            addSplitPointButton.onClick.RemoveListener(BeginSplitPointPlacementMode);
        }
    }

    private void SetOpeningDetailMenuVisible(bool visible)
    {
        presentationController.SetOpeningDetailMenuVisible(
            doorUIController,
            windowUIController,
            SelectedOpening,
            OpeningPlacementType.Door,
            visible);
    }

    private bool IsCurrentDetailMenuActive()
    {
        return presentationController.IsCurrentDetailMenuActive(
            doorUIController,
            windowUIController,
            SelectedOpening,
            OpeningPlacementType.Door);
    }

    public int GetDoorTypeOptionIndex(string doorTypeKey)
    {
        return doorUIController != null ? doorUIController.FindDoorTypeOptionIndex(doorTypeKey) : -1;
    }

    public int GetWindowTypeOptionIndex(string windowTypeKey)
    {
        return windowUIController != null ? windowUIController.FindWindowTypeOptionIndex(windowTypeKey) : -1;
    }

    private string GetCurrentDoorTypeKey()
    {
        return doorUIController != null ? doorUIController.GetCurrentDoorTypeKey() : string.Empty;
    }

    private string GetCurrentWindowTypeKey()
    {
        return windowUIController != null ? windowUIController.GetCurrentWindowTypeKey() : string.Empty;
    }

    private string GetDoorTypeKeyForOption(int optionIndex)
    {
        return doorUIController != null ? doorUIController.GetDoorTypeKeyForOption(optionIndex) : string.Empty;
    }

    private string GetWindowTypeKeyForOption(int optionIndex)
    {
        return windowUIController != null ? windowUIController.GetWindowTypeKeyForOption(optionIndex) : string.Empty;
    }
}
