using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ExtractHomePrefab
{
    private const string BrickScenePath = "Assets/ThirdParty/Brick Project Studio/Apartment Kit/Scenes/Scene_01.unity";
    private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";
    private const string OutputPrefabPath = "Assets/_Project/Prefabs/Environment/Home_1BHK_Placeholder.prefab";

    public static string InspectScene01Roots()
    {
        var brickScene = EditorSceneManager.OpenScene(BrickScenePath, OpenSceneMode.Additive);
        var roots = brickScene.GetRootGameObjects();
        var list = new List<string>();
        foreach (var go in roots)
        {
            list.Add($"{go.name} (children={go.transform.childCount})");
        }
        EditorSceneManager.CloseScene(brickScene, true);
        return string.Join("\n", list);
    }

    public static string CreateHomePrefabAndPlaceInSampleScene()
    {
        var sampleScene = EditorSceneManager.OpenScene(SampleScenePath, OpenSceneMode.Single);
        var brickScene = EditorSceneManager.OpenScene(BrickScenePath, OpenSceneMode.Additive);

        var existing = GameObject.Find("Home_1BHK_Placeholder");
        if (existing != null)
        {
            Object.DestroyImmediate(existing);
        }

        var container = new GameObject("Home_1BHK_Placeholder");
        SceneManager.MoveGameObjectToScene(container, sampleScene);

        var roots = brickScene.GetRootGameObjects();
        int moved = 0;
        foreach (var go in roots)
        {
            string lower = go.name.ToLowerInvariant();
            if (lower.Contains("camera") || lower.Contains("event") || lower.Contains("canvas") || lower.Contains("directional"))
            {
                continue;
            }

            var copy = Object.Instantiate(go);
            copy.name = go.name;
            SceneManager.MoveGameObjectToScene(copy, sampleScene);
            copy.transform.SetParent(container.transform, true);

            // Clean any missing scripts and nested demo Cameras/AudioListeners
            foreach (var t in copy.GetComponentsInChildren<Transform>(true))
            {
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                var cam = t.GetComponent<Camera>();
                if (cam != null) Object.DestroyImmediate(cam);
                var listener = t.GetComponent<AudioListener>();
                if (listener != null) Object.DestroyImmediate(listener);
            }

            moved++;
        }

        EditorSceneManager.CloseScene(brickScene, true);

        var prefab = PrefabUtility.SaveAsPrefabAssetAndConnect(container, OutputPrefabPath, InteractionMode.AutomatedAction);
        EditorSceneManager.MarkSceneDirty(sampleScene);
        EditorSceneManager.SaveScene(sampleScene);
        AssetDatabase.SaveAssets();

        return $"OK: Packed {moved} root groups into {OutputPrefabPath} and placed in {SampleScenePath} (prefab={(prefab != null)})";
    }
}
