// One-dimensional spans measured as distances along a straight wall. An opening is a span given by its center
// distance and width.
public static class LinearSpan
{
    // True when distance lies within [center - width/2 - margin, center + width/2 + margin].
    public static bool Covers(float distance, float center, float width, float margin)
    {
        return distance >= center - width * 0.5f - margin &&
            distance <= center + width * 0.5f + margin;
    }

    // Moves a covered distance to the nearer edge of the span widened by clearance; other distances are returned
    // unchanged.
    public static float PushOutside(float distance, float center, float width, float clearance)
    {
        float spanStart = center - width * 0.5f - clearance;
        float spanEnd = center + width * 0.5f + clearance;
        if (distance < spanStart || distance > spanEnd)
        {
            return distance;
        }

        return distance < center ? spanStart : spanEnd;
    }

    // True when distance is strictly more than margin away from both ends of [0, length].
    public static bool IsInterior(float distance, float length, float margin)
    {
        return distance > margin && distance < length - margin;
    }

    // Center distance of an opening after its wall changes length. Moving only the start keeps the distance to the
    // end; moving only the end keeps the distance to the start; moving both scales proportionally. A translated
    // wall keeps the center unchanged.
    public static float ResolveCenterAfterSpanChange(
        float centerDistance,
        float oldLength,
        float newLength,
        bool movedStart,
        bool movedEnd,
        bool translated)
    {
        if (translated || (!movedStart && !movedEnd))
        {
            return centerDistance;
        }

        if (movedStart && !movedEnd)
        {
            float distanceFromEnd = oldLength - centerDistance;
            return newLength - distanceFromEnd;
        }

        if (!movedStart && movedEnd)
        {
            return centerDistance;
        }

        return oldLength > 0.001f ? (centerDistance / oldLength) * newLength : newLength * 0.5f;
    }
}
