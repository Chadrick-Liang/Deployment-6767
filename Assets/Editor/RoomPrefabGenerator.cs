using System.IO;
using UnityEditor;
using UnityEngine;

public class RoomPrefabGenerator : EditorWindow
{
    public GameObject[] baseRooms;
    public GameObject[] lightingSets;
    public GameObject[] decorSets;
    public string outputFolder = "Assets/Prefabs/GeneratedRooms";

    SerializedObject so;

    [MenuItem("Tools/Room Prefab Generator")]
    static void Open() => GetWindow<RoomPrefabGenerator>("Room Generator");

    void OnEnable() => so = new SerializedObject(this);

    void OnGUI()
    {
        so.Update();
        EditorGUILayout.PropertyField(so.FindProperty("baseRooms"), true);
        EditorGUILayout.PropertyField(so.FindProperty("lightingSets"), true);
        EditorGUILayout.PropertyField(so.FindProperty("decorSets"), true);
        so.ApplyModifiedProperties();

        outputFolder = EditorGUILayout.TextField("Output Folder", outputFolder);

        int total = baseRooms.Length * lightingSets.Length * decorSets.Length;
        EditorGUILayout.HelpBox($"This will generate {total} prefabs.", MessageType.Info);

        if (GUILayout.Button("Generate"))
            Generate();
    }

    void Generate()
    {
        if (!AssetDatabase.IsValidFolder(outputFolder))
        {
            Directory.CreateDirectory(outputFolder);
            AssetDatabase.Refresh();
        }

        int total = baseRooms.Length * lightingSets.Length * decorSets.Length;
        int count = 0;

        try
        {
            AssetDatabase.StartAssetEditing();

            foreach (var b in baseRooms)
            foreach (var l in lightingSets)
            foreach (var d in decorSets)
            {
                if (b == null || l == null || d == null) continue;

                EditorUtility.DisplayProgressBar("Generating rooms", $"{b.name}_{l.name}_{d.name}", (float)count / total);

                // Root object
                var root = new GameObject($"{b.name}_{l.name}_{d.name}");

                // Instantiate as prefab instances so they stay linked
                var baseInst  = (GameObject)PrefabUtility.InstantiatePrefab(b, root.transform);
                var lightInst = (GameObject)PrefabUtility.InstantiatePrefab(l, root.transform);
                var decorInst = (GameObject)PrefabUtility.InstantiatePrefab(d, root.transform);

                baseInst.transform.localPosition  = Vector3.zero;
                lightInst.transform.localPosition = Vector3.zero;
                decorInst.transform.localPosition = Vector3.zero;

                string path = AssetDatabase.GenerateUniqueAssetPath($"{outputFolder}/{root.name}.prefab");
                PrefabUtility.SaveAsPrefabAsset(root, path);

                Object.DestroyImmediate(root);
                count++;
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            EditorUtility.ClearProgressBar();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        Debug.Log($"Generated {count} room prefabs in {outputFolder}");
    }
}