using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class InspectHome10am
{
    public static string Inspect()
    {
        var tempHome = GameObject.Find("Temp home");
        if (tempHome == null) return "ERROR: 'Temp home' not found in SampleScene";

        // Compute bounds of Temp home
        var renderers = tempHome.GetComponentsInChildren<Renderer>(true);
        Bounds bounds = new Bounds(tempHome.transform.position, Vector3.zero);
        bool hasBounds = false;
        var pinkOrUnlit = new List<string>();
        var windowList = new List<string>();
        var roomList = new List<string>();

        foreach (Transform child in tempHome.transform)
        {
            roomList.Add($"{child.name}@{child.position}");
        }

        foreach (var r in renderers)
        {
            if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
            else bounds.Encapsulate(r.bounds);

            if (r.name.ToLowerInvariant().Contains("window") || r.name.ToLowerInvariant().Contains("glass"))
            {
                windowList.Add($"{r.name}@{r.bounds.center}(fwd={r.transform.forward})");
            }

            foreach (var mat in r.sharedMaterials)
            {
                if (mat == null)
                {
                    pinkOrUnlit.Add($"NULL_MAT:{r.name}");
                }
                else if (mat.shader == null || !mat.shader.name.StartsWith("Universal Render Pipeline/"))
                {
                    pinkOrUnlit.Add($"{r.name}->{mat.name}({mat.shader?.name})");
                }
            }
        }

        // Check SampleSceneProfile overrides
        var vol = Object.FindAnyObjectByType<Volume>();
        var prof = vol != null ? vol.sharedProfile : null;
        var profList = new List<string>();
        if (prof != null)
        {
            foreach (var c in prof.components)
            {
                profList.Add($"{c.GetType().Name}(active={c.active})");
            }
        }

        // Check Directional Light
        var dirLight = GameObject.Find("Directional Light")?.GetComponent<Light>();
        string dirInfo = dirLight != null
            ? $"rot={dirLight.transform.eulerAngles}, intensity={dirLight.intensity}, color={dirLight.color}, temp={dirLight.colorTemperature}, useTemp={dirLight.useColorTemperature}"
            : "none";

        return $"Bounds=center:{bounds.center}, size:{bounds.size}\nRooms=[{string.Join(", ", roomList)}]\nWindows(first 8)=[{string.Join(", ", windowList.GetRange(0, Mathf.Min(8, windowList.Count)))}]\nNonUrpMats=[{string.Join(", ", pinkOrUnlit)}]\nProfileComps=[{string.Join(", ", profList)}]\nDirLight=[{dirInfo}]";
    }
}
