#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Lists every known room type under the current keywords, so types added by the room code API can be checked at a glance.
[CustomEditor(typeof(BaseboardSettings))]
public sealed class BaseboardSettingsEditor : Editor
{
    private readonly List<RoomTypeCatalog.Entry> included = new List<RoomTypeCatalog.Entry>();
    private readonly List<RoomTypeCatalog.Entry> excluded = new List<RoomTypeCatalog.Entry>();
    private readonly List<string> excludedBy = new List<string>();
    private IReadOnlyList<RoomTypeCatalog.Entry> roomTypes;
    private bool showIncluded = true;
    private bool showExcluded = true;

    private void OnEnable()
    {
        ReloadRoomTypes();
    }

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space();
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("Room Type Preview", EditorStyles.boldLabel);
            if (GUILayout.Button("Reload", GUILayout.Width(70f)))
            {
                ReloadRoomTypes();
            }
        }

        if (roomTypes == null || roomTypes.Count == 0)
        {
            EditorGUILayout.HelpBox(
                "No room types found. They come from StreamingAssets/RoomType.json or Assets/Prefabs/RoomType.asset, "
                + "which the room code API refreshes when Play starts.",
                MessageType.Warning);
            return;
        }

        EditorGUILayout.HelpBox(
            "Rooms left on Auto follow this preview. A room can still force baseboards on or off in the room panel.",
            MessageType.Info);
        Classify(((BaseboardSettings)target).ExcludedRoomTypeKeywords);

        showIncluded = EditorGUILayout.Foldout(showIncluded, $"Baseboard ({included.Count})", true);
        if (showIncluded)
        {
            using (new EditorGUI.IndentLevelScope())
            {
                for (int i = 0; i < included.Count; i++)
                {
                    EditorGUILayout.LabelField(included[i].Name, included[i].Code.ToString());
                }
            }
        }

        showExcluded = EditorGUILayout.Foldout(showExcluded, $"No baseboard ({excluded.Count})", true);
        if (showExcluded)
        {
            using (new EditorGUI.IndentLevelScope())
            {
                for (int i = 0; i < excluded.Count; i++)
                {
                    EditorGUILayout.LabelField(excluded[i].Name, $"{excluded[i].Code}   matches \"{excludedBy[i]}\"");
                }
            }
        }
    }

    private void ReloadRoomTypes()
    {
        roomTypes = RoomTypeCatalog.LoadEntries();
    }

    private void Classify(IReadOnlyList<string> keywords)
    {
        included.Clear();
        excluded.Clear();
        excludedBy.Clear();
        for (int i = 0; i < roomTypes.Count; i++)
        {
            RoomTypeCatalog.Entry entry = roomTypes[i];
            string keyword = BaseboardSettings.FindExcludingKeyword(entry.Name, keywords);
            if (keyword == null)
            {
                included.Add(entry);
                continue;
            }

            excluded.Add(entry);
            excludedBy.Add(keyword);
        }
    }
}
#endif
