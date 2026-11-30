using System.Collections.Generic;
using UnityEngine;

public sealed partial class ParametricOpeningModel
{
    private const string GeneratedRailingBarPrefix = "Generated_Railing_Vertical_Bar_";

    [Tooltip("Center-to-center spacing of railing vertical bars in model local units. 0 uses the authored bar spacing.")]
    [SerializeField] private float railingBarPitch;

    // Clones are named without the Fixed_/Stretch_ prefix so the part cache never treats them as authored parts.
    private readonly List<Transform> generatedRailingBars = new List<Transform>();
    private readonly List<Transform> railingBarSlots = new List<Transform>();
    private readonly List<ParametricPartSnapshot> railingBarSnapshots = new List<ParametricPartSnapshot>();
    private readonly List<ParametricPartSnapshot> partSnapshots = new List<ParametricPartSnapshot>();

    private void ApplyRailingVerticalBars(Vector3 referenceSize, Vector3 targetSize)
    {
        if (railingVerticalBars.Count == 0)
        {
            return;
        }

        float pitch = RailingBarLayout.ResolvePitch(railingBarPitch, CollectSnapshots(railingVerticalBars, false, railingBarSnapshots), MinimumSize);
        if (pitch <= MinimumSize)
        {
            return;
        }

        RailingBarLayout.ResolveBounds(CollectSnapshots(parts, true, partSnapshots), referenceSize.x * 0.5f, targetSize.x * 0.5f, out float left, out float right);
        float span = right - left;
        int barCount = RailingBarLayout.ResolveBarCount(span, pitch);
        float endGap = RailingBarLayout.ResolveEndGap(span, pitch, barCount);

        PartState template = railingVerticalBars[0];
        CollectRailingBarSlots(template.Transform, barCount);
        for (int i = 0; i < railingBarSlots.Count; i++)
        {
            Transform bar = railingBarSlots[i];
            bool active = i < barCount;
            bar.gameObject.SetActive(active);
            if (!active)
            {
                continue;
            }

            // Bars are never scaled; y/z follow the template bar that ApplyPart already placed.
            Vector3 position = template.Transform.localPosition;
            position.x = RailingBarLayout.ResolveBarX(left, endGap, pitch, i);
            bar.localPosition = position;
            bar.localRotation = template.LocalRotation;
            bar.localScale = template.LocalScale;
        }
    }

    // Bar pitch uses every cached bar; post bounds skip parts whose transform is gone, as the cache lookups do.
    private static List<ParametricPartSnapshot> CollectSnapshots(List<PartState> source, bool skipMissingTransforms, List<ParametricPartSnapshot> output)
    {
        output.Clear();
        for (int i = 0; i < source.Count; i++)
        {
            PartState part = source[i];
            if (part == null || (skipMissingTransforms && part.Transform == null))
            {
                continue;
            }

            output.Add(part.Snapshot);
        }

        return output;
    }

    private void CollectRailingBarSlots(Transform template, int requiredCount)
    {
        railingBarSlots.Clear();
        for (int i = 0; i < railingVerticalBars.Count; i++)
        {
            if (railingVerticalBars[i].Transform != null)
            {
                railingBarSlots.Add(railingVerticalBars[i].Transform);
            }
        }

        generatedRailingBars.RemoveAll(bar => bar == null);
        while (railingBarSlots.Count + generatedRailingBars.Count < requiredCount)
        {
            GameObject clone = Instantiate(template.gameObject, template.parent);
            clone.name = GeneratedRailingBarPrefix + (railingBarSlots.Count + generatedRailingBars.Count + 1).ToString("00");
            generatedRailingBars.Add(clone.transform);
        }

        railingBarSlots.AddRange(generatedRailingBars);
    }
}
