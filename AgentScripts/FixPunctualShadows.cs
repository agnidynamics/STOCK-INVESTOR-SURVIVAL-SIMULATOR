using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FixPunctualShadows
{
    public static string InspectLights()
    {
        var scene = EditorSceneManager.GetActiveScene();
        var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
        int total = lights.Length;
        int pointShadow = 0;
        int spotShadow = 0;

        foreach (var l in lights)
        {
            if (l.shadows == LightShadows.None) continue;
            if (l.type == LightType.Point) pointShadow++;
            else if (l.type == LightType.Spot) spotShadow++;
        }

        return $"scene={scene.path}, totalLights={total}, shadowPoint={pointShadow}, shadowSpot={spotShadow}";
    }

    public static string DisableExcessPunctualShadows()
    {
        var scene = EditorSceneManager.GetActiveScene();
        var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
        int disabled = 0;

        foreach (var l in lights)
        {
            if (l.type != LightType.Directional && l.shadows != LightShadows.None)
            {
                Undo.RecordObject(l, "Disable punctual light shadows");
                l.shadows = LightShadows.None;
                EditorUtility.SetDirty(l);
                disabled++;
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return $"OK: Disabled shadows on {disabled} punctual lights in {scene.path} and saved scene.";
    }
}
