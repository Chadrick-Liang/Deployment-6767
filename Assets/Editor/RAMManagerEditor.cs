using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(RAMManager))]
public class RAMManagerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Debug Controls", EditorStyles.boldLabel);

        RAMManager ramManager = (RAMManager)target;

        GUI.enabled = Application.isPlaying;

        if (GUILayout.Button("Give 5 RAM"))
        {
            ramManager.AddRAM(5);
        }

        if (GUILayout.Button("Reset RAM to 0"))
        {
            ramManager.ResetRam();
        }

        if (GUILayout.Button("Reduce RAM by 5"))
        {
            bool success = ramManager.TrySpendRAM(5);

            if (!success)
            {
                Debug.LogWarning("[RAMManager] Not enough RAM to reduce by 5!");
            }
        }

        GUI.enabled = true;
    }
}