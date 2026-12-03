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

    [Header("Entrance threshold stones")]
    [Tooltip("Width of the stone strip from the open boundary into the entrance, in millimeters.")]
    [SerializeField, Min(1f)] private float thresholdWidthMm = 200f;
    [Tooltip("Height of the stone strip above the floor, in millimeters.")]
    [SerializeField, Min(1f)] private float thresholdHeightMm = 10f;
    [Tooltip("Rooms whose type name contains any of these words get threshold stones where they open onto another room.")]
    [SerializeField] private List<string> entranceRoomTypeKeywords = new List<string> { "현관" };

    [Header("Door sills")]
    [Tooltip("Height of the sill under a door of a sill room, in millimeters.")]
    [SerializeField, Min(1f)] private float doorSillHeightMm = 20f;
    [Tooltip("Rooms whose type name contains any of these words get a sill under each of their doors; other doorways stay flush.")]
    [SerializeField] private List<string> doorSillRoomTypeKeywords = new List<string> { "욕실", "화장실" };

    [Header("Wall finishes")]
    [Tooltip("Rooms whose type name contains a rule's words get that wall texture on their side of the walls; the first matching rule wins and other rooms keep the walls' own material.")]
    [SerializeField] private List<WallFinishRule> wallFinishRules = global::WallFinishRules.Defaults();

    public float Height => MeasurementUnits.MillimetersToUnits(heightMm);
    public float Thickness => MeasurementUnits.MillimetersToUnits(thicknessMm);
    public float DoorCutMargin => MeasurementUnits.MillimetersToUnits(doorCutMarginMm);
    public Material Material => material;
    public IReadOnlyList<string> ExcludedRoomTypeKeywords => excludedRoomTypeKeywords;
    public float ThresholdWidth => MeasurementUnits.MillimetersToUnits(thresholdWidthMm);
    public float ThresholdHeight => MeasurementUnits.MillimetersToUnits(thresholdHeightMm);
    public IReadOnlyList<string> EntranceRoomTypeKeywords => entranceRoomTypeKeywords;
    public float DoorSillHeight => MeasurementUnits.MillimetersToUnits(doorSillHeightMm);
    public IReadOnlyList<string> DoorSillRoomTypeKeywords => doorSillRoomTypeKeywords;
    public IReadOnlyList<WallFinishRule> WallFinishRules => wallFinishRules;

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
        return BaseboardRules.IsRoomEligible(mode, roomTypeKey, excludedKeywords);
    }

    // Returns the first keyword the room type name contains, or null when none does.
    public static string FindExcludingKeyword(string roomTypeKey, IReadOnlyList<string> excludedKeywords)
    {
        return BaseboardRules.FindExcludingKeyword(roomTypeKey, excludedKeywords);
    }
}
