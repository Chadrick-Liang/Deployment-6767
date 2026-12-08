#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace LobbyUpgrades.EditorTools
{
    /// <summary>
    /// Adds a "Reset Lobby Upgrades" button to the UpgradeManager and UpgradeTreePanel inspectors.
    /// In play mode it resets the live upgrades (panel and player stats update at once).
    /// In edit mode it resets the save file, so the next time you press Play everything is at level 1.
    /// This file must live in a folder named "Editor".
    /// </summary>
    static class UpgradeResetUtility
    {
        public static void Reset(UpgradeManager manager)
        {
            string where = Application.isPlaying
                ? "This resets the live upgrades and the player's stat bonuses."
                : "The game isn't running, so this resets the upgrades in the save file.";

            if (!EditorUtility.DisplayDialog("Reset lobby upgrades",
                    "Set every lobby upgrade back to level 1?\n\n" + where, "Reset", "Cancel"))
                return;

            if (Application.isPlaying)
            {
                if (manager != null) manager.ResetAllUpgrades();
                else Debug.LogWarning("[UpgradeReset] No UpgradeManager is assigned.");
            }
            else if (SaveManager.ResetUpgradesInSaveFile())
            {
                Debug.Log($"[UpgradeReset] Lobby upgrades reset in the save file ({SaveManager.SaveFilePath}).");
            }
            else
            {
                Debug.Log("[UpgradeReset] No save file yet, so there is nothing to reset.");
            }
        }

        public static void DrawButton(UpgradeManager manager)
        {
            EditorGUILayout.Space();
            if (GUILayout.Button("Reset Lobby Upgrades to Level 1", GUILayout.Height(28)))
                Reset(manager);
        }
    }

    [CustomEditor(typeof(UpgradeManager))]
    public class UpgradeManagerEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            UpgradeResetUtility.DrawButton((UpgradeManager)target);
        }
    }

    [CustomEditor(typeof(UpgradeTreePanel))]
    public class UpgradeTreePanelEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            UpgradeResetUtility.DrawButton(((UpgradeTreePanel)target).Manager);
        }
    }
}
#endif