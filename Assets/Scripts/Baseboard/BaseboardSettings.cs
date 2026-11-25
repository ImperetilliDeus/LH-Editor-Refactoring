using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "BaseboardSettings", menuName = "LH/Baseboard Settings")]
public class BaseboardSettings : ScriptableObject
{
    public const string ResourcePath = "BaseboardSettings";

    private static readonly string[] DefaultExcludedRoomTypeKeywords =
    {
        "욕실",
        "UBR",
        "발코니",
        "실외기실",
        "보일러실",
        "세탁실",
        "다용도실",
        "대피소",
        "현관",
    };

    [SerializeField, Min(1f)] private float heightMm = 80f;
    [SerializeField, Min(1f)] private float thicknessMm = 12f;
    [Tooltip("Extra bare length kept on each side of a door, in millimeters.")]
    [SerializeField, Min(0f)] private float doorCutMarginMm;
    [SerializeField] private Material material;
    [Tooltip("Rooms whose type name contains any of these words get no baseboard unless the room forces it on.")]
    [SerializeField] private List<string> excludedRoomTypeKeywords = new List<string>(DefaultExcludedRoomTypeKeywords);

    public float Height => MeasurementUnits.MillimetersToUnits(heightMm);
    public float Thickness => MeasurementUnits.MillimetersToUnits(thicknessMm);
    public float DoorCutMargin => MeasurementUnits.MillimetersToUnits(doorCutMarginMm);
    public Material Material => material;
    public IReadOnlyList<string> ExcludedRoomTypeKeywords => excludedRoomTypeKeywords;

    // Falls back to an in-memory instance with default values so baseboards still appear without the asset.
    // The caller owns and should destroy the instance when created is true.
    public static BaseboardSettings LoadOrCreateDefault(out bool created)
    {
        BaseboardSettings settings = Resources.Load<BaseboardSettings>(ResourcePath);
        created = settings == null;
        return created ? CreateInstance<BaseboardSettings>() : settings;
    }

    public bool IsRoomEligible(RoomData data)
    {
        return data != null && IsRoomEligible(data.BaseboardMode, data.RoomTypeKey, excludedRoomTypeKeywords);
    }

    public static bool IsRoomEligible(BaseboardMode mode, string roomTypeKey, IReadOnlyList<string> excludedKeywords)
    {
        if (BaseboardMode.ForceOn == mode)
        {
            return true;
        }

        if (BaseboardMode.ForceOff == mode)
        {
            return false;
        }

        // A room whose type has not been chosen yet stays bare until someone types it.
        if (string.IsNullOrWhiteSpace(roomTypeKey))
        {
            return false;
        }

        return FindExcludingKeyword(roomTypeKey, excludedKeywords) == null;
    }

    // Returns the first keyword the room type name contains, or null when none does.
    public static string FindExcludingKeyword(string roomTypeKey, IReadOnlyList<string> excludedKeywords)
    {
        if (string.IsNullOrWhiteSpace(roomTypeKey) || excludedKeywords == null)
        {
            return null;
        }

        for (int i = 0; i < excludedKeywords.Count; i++)
        {
            string keyword = excludedKeywords[i];
            if (!string.IsNullOrWhiteSpace(keyword)
                && roomTypeKey.IndexOf(keyword.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return keyword.Trim();
            }
        }

        return null;
    }
}
