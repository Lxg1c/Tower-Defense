using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(LevelDefinition))]
public sealed class LevelDefinitionEditor : Editor
{
    public override void OnInspectorGUI()
    {
        int number = ((LevelDefinition)target).CampaignNumber;
        if (number != 0)
        {
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
            {
                if (GUILayout.Button($"Показать карту {number:00}"))
                    CampaignMapStage.RequestView(number);
                if (GUILayout.Button("Редактировать карту"))
                    CampaignMapStage.RequestGrid(number);
            }
            EditorGUILayout.Space();
        }
        DrawDefaultInspector();
    }
}
