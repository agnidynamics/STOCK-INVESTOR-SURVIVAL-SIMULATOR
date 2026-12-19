using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class InspectSceneRealism
{
    public static string Audit()
    {
        var urp = UniversalRenderPipeline.asset;
        var cam = Camera.main;
        var camData = cam != null ? cam.GetComponent<UniversalAdditionalCameraData>() : null;
        var vols = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None);
        var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
        var probes = Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None);

        int dirLights = 0, pointLights = 0, spotLights = 0, shadowLights = 0;
        foreach (var l in lights)
        {
            if (l.type == LightType.Directional) dirLights++;
            else if (l.type == LightType.Point) pointLights++;
            else if (l.type == LightType.Spot) spotLights++;
            if (l.shadows != LightShadows.None) shadowLights++;
        }

        var volInfo = new List<string>();
        foreach (var v in vols)
        {
            var prof = v.sharedProfile;
            volInfo.Add($"{v.name}(global={v.isGlobal}, profile={(prof != null ? prof.name : "null")}, comps={(prof != null ? prof.components.Count : 0)})");
        }

        // Check renderer features (e.g., SSAO)
        var rendererAsset = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
        int rendererFeatures = rendererAsset != null ? rendererAsset.rendererFeatures.Count : -1;
        var featureNames = new List<string>();
        if (rendererAsset != null)
        {
            foreach (var f in rendererAsset.rendererFeatures)
            {
                if (f != null) featureNames.Add($"{f.name}(active={f.isActive})");
            }
        }

        return $"URP={(urp != null ? urp.name : "null")}, HDR={(urp != null && urp.supportsHDR)}, MSAA={(urp != null ? urp.msaaSampleCount : 0)}, ShadowDist={(urp != null ? urp.shadowDistance : 0)}, " +
               $"CamPostProc={(camData != null && camData.renderPostProcessing)}, CamPos={(cam != null ? cam.transform.position : Vector3.zero)}, " +
               $"Lights=(dir={dirLights}, pt={pointLights}, spot={spotLights}, shadows={shadowLights}), Probes={probes.Length}, " +
               $"Volumes=[{string.Join(", ", volInfo)}], RendererFeatures=[{string.Join(", ", featureNames)}], " +
               $"AmbientMode={RenderSettings.ambientMode}, Fog={RenderSettings.fog}";
    }
}
