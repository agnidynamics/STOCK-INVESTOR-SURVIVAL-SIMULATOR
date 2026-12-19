using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class ApplyHome10amRealism
{
    private const string MatDir = "Assets/_Project/Art/Materials";
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    public static string SetupSceneAndLighting()
    {
        Directory.CreateDirectory(MatDir);
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null) return "ERROR: URP Lit shader not found.";

        // 1. Create clean URP replacement materials for Default-Material / NULL_MAT
        var matDarkMetal = GetOrCreateMat($"{MatDir}/Mat_Placeholder_DarkMetal.mat", urpLit, new Color(0.12f, 0.13f, 0.15f), 0.75f, 0.55f, Color.black);
        var matWhiteInt = GetOrCreateMat($"{MatDir}/Mat_Placeholder_WhiteInterior.mat", urpLit, new Color(0.88f, 0.90f, 0.92f), 0.0f, 0.45f, Color.black);
        var matWarmBulb = GetOrCreateMat($"{MatDir}/Mat_Placeholder_WarmBulb.mat", urpLit, new Color(1.0f, 0.95f, 0.85f), 0.0f, 0.2f, new Color(1.4f, 1.25f, 0.95f));

        var tempHome = GameObject.Find("Temp home");
        if (tempHome == null) return "ERROR: 'Temp home' not found.";

        int fixedMaterials = 0;
        int staticMarked = 0;

        foreach (var r in tempHome.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            bool changed = false;
            string lowerName = r.name.ToLowerInvariant();

            for (int i = 0; i < mats.Length; i++)
            {
                bool needsFix = mats[i] == null || mats[i].shader == null || !mats[i].shader.name.StartsWith("Universal Render Pipeline/");
                if (!needsFix) continue;

                if (lowerName.Contains("bulb") && !lowerName.Contains("base"))
                {
                    mats[i] = matWarmBulb;
                }
                else if (lowerName.Contains("candle"))
                {
                    mats[i] = matWarmBulb;
                }
                else if (lowerName.Contains("freezer"))
                {
                    mats[i] = matWhiteInt;
                }
                else
                {
                    mats[i] = matDarkMetal;
                }
                changed = true;
                fixedMaterials++;
            }

            if (changed)
            {
                r.sharedMaterials = mats;
                EditorUtility.SetDirty(r);
            }

            // Mark non-animated structural/prop meshes as ContributeGI for realistic indoor bounce
            if (r.GetComponent<Animator>() == null && !lowerName.Contains("window_0") && !lowerName.Contains("door"))
            {
                var flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                flags |= StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags);
                staticMarked++;
            }
        }

        // 2. Configure 10:00 AM Sun Directional Light + Subtle Sky Bounce Fill
        var dirGo = GameObject.Find("Directional Light");
        if (dirGo != null)
        {
            var dirLight = dirGo.GetComponent<Light>();
            dirGo.transform.eulerAngles = new Vector3(34f, 155f, 0f); // Streams morning sun through +Z windows
            dirLight.useColorTemperature = true;
            dirLight.colorTemperature = 5800f;
            dirLight.color = Color.white;
            dirLight.intensity = 3.1f;
            dirLight.shadows = LightShadows.Soft;
            dirLight.shadowStrength = 0.80f;
            dirLight.lightmapBakeType = LightmapBakeType.Realtime;
            EditorUtility.SetDirty(dirGo);
        }

        // Cool skylight indirect bounce light (zero shadows, simulates 10 AM sky fill inside rooms)
        var oldSkyBounce = GameObject.Find("SkyBounceFillLight");
        if (oldSkyBounce != null) Object.DestroyImmediate(oldSkyBounce);
        var skyBounceGo = new GameObject("SkyBounceFillLight");
        skyBounceGo.transform.eulerAngles = new Vector3(-28f, -25f, 0f);
        var skyBounce = skyBounceGo.AddComponent<Light>();
        skyBounce.type = LightType.Directional;
        skyBounce.useColorTemperature = true;
        skyBounce.colorTemperature = 8200f;
        skyBounce.color = Color.white;
        skyBounce.intensity = 0.32f;
        skyBounce.shadows = LightShadows.None;

        // 3. Tune existing apartment Point Lights for 10:00 AM daytime (subtle fill, zero shadow atlas overflow)
        int tunedLights = 0;
        foreach (var l in tempHome.GetComponentsInChildren<Light>(true))
        {
            if (l.type != LightType.Directional)
            {
                l.shadows = LightShadows.None;
                l.lightmapBakeType = LightmapBakeType.Realtime;
                l.useColorTemperature = true;
                l.colorTemperature = 4200f;
                l.intensity = Mathf.Clamp(l.intensity * 0.65f, 0.45f, 1.0f);
                l.range = Mathf.Clamp(l.range, 5f, 11f);
                EditorUtility.SetDirty(l);
                tunedLights++;
            }
        }

        // 4. Environment Ambient & Sky
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.ambientIntensity = 1.15f;
        RenderSettings.reflectionIntensity = 1.0f;

        // 5. URP Quality & Camera Anti-Aliasing
        var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
        if (urpAsset != null)
        {
            urpAsset.msaaSampleCount = 4;
            urpAsset.supportsHDR = true;
            urpAsset.shadowDistance = 55f;
            EditorUtility.SetDirty(urpAsset);
        }

        var cam = Camera.main;
        if (cam != null && cam.TryGetComponent<UniversalAdditionalCameraData>(out var camData))
        {
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camData.antialiasingQuality = AntialiasingQuality.High;
            EditorUtility.SetDirty(camData);
        }

        // 6. Configure Global Volume SampleSceneProfile for realistic 10 AM daylight
        var vol = Object.FindAnyObjectByType<Volume>();
        if (vol != null && vol.sharedProfile != null)
        {
            var prof = vol.sharedProfile;

            if (!prof.TryGet<Tonemapping>(out var tone)) tone = prof.Add<Tonemapping>(true);
            tone.active = true;
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.ACES;

            if (!prof.TryGet<Bloom>(out var bloom)) bloom = prof.Add<Bloom>(true);
            bloom.active = true;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.05f; // Keeps HDR UI sharp while blooming sunlit windows/bulbs
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.35f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.65f;
            bloom.highQualityFiltering.overrideState = true;
            bloom.highQualityFiltering.value = true;

            if (!prof.TryGet<ColorAdjustments>(out var colorAdj)) colorAdj = prof.Add<ColorAdjustments>(true);
            colorAdj.active = true;
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = 0.22f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 11f;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = 5f;

            if (!prof.TryGet<WhiteBalance>(out var wb)) wb = prof.Add<WhiteBalance>(true);
            wb.active = true;
            wb.temperature.overrideState = true;
            wb.temperature.value = 3f;

            if (!prof.TryGet<LiftGammaGain>(out var lgg)) lgg = prof.Add<LiftGammaGain>(true);
            lgg.active = true;
            lgg.lift.overrideState = true;
            lgg.lift.value = new Vector4(0.985f, 0.992f, 1.015f, -0.01f);
            lgg.gain.overrideState = true;
            lgg.gain.value = new Vector4(1.02f, 1.01f, 0.99f, 0.01f);

            if (!prof.TryGet<Vignette>(out var vig)) vig = prof.Add<Vignette>(true);
            vig.active = true;
            vig.intensity.overrideState = true;
            vig.intensity.value = 0.18f;
            vig.smoothness.overrideState = true;
            vig.smoothness.value = 0.45f;

            EditorUtility.SetDirty(prof);
        }

        // 7. Add Box-Projected Reflection Probes inside the home
        SetupReflectionProbes();

        // 8. Add Simple 10 AM Neighborhood Backdrop outside windows
        SetupExteriorBackdrop(urpLit);

        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();

        return $"OK: fixedMats={fixedMaterials}, staticMarked={staticMarked}, tunedLights={tunedLights}. Ready to bake GI/probes.";
    }

    public static string BakeLightingQuick()
    {
        // Configure lightweight fast GI settings for clean interior bounce
        if (!Lightmapping.TryGetLightingSettings(out var settings) || settings == null)
        {
            const string settingsPath = "Assets/Settings/Home10amLightingSettings.asset";
            settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(settingsPath);
            if (settings == null)
            {
                settings = new LightingSettings();
                settings.name = "Home10amLightingSettings";
                AssetDatabase.CreateAsset(settings, settingsPath);
            }
            Lightmapping.lightingSettings = settings;
        }

        settings.lightmapper = LightingSettings.Lightmapper.UnityComputeGPU;
        settings.lightmapResolution = 12f;
        settings.lightmapMaxSize = 1024;
        settings.maxBounces = 2;
        settings.ao = true;
        settings.aoMaxDistance = 1.2f;
        settings.aoExponentIndirect = 1.0f;
        settings.aoExponentDirect = 0.5f;
        EditorUtility.SetDirty(settings);

        bool baked = Lightmapping.Bake();
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();

        return $"OK: Bake finished={baked}";
    }

    private static void SetupReflectionProbes()
    {
        var oldRoot = GameObject.Find("HomeReflectionProbes");
        if (oldRoot != null) Object.DestroyImmediate(oldRoot);

        var root = new GameObject("HomeReflectionProbes");
        CreateProbe(root.transform, "Probe_LivingDining", new Vector3(-3.5f, 1.5f, 4.0f), new Vector3(16f, 4.5f, 16f));
        CreateProbe(root.transform, "Probe_KitchenHallway", new Vector3(2.0f, 1.5f, 4.5f), new Vector3(12f, 4.5f, 14f));
    }

    private static void CreateProbe(Transform parent, string name, Vector3 pos, Vector3 boxSize)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var probe = go.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
        probe.boxProjection = true;
        probe.size = boxSize;
        probe.resolution = 256;
        probe.intensity = 0.85f;
        probe.RenderProbe();
    }

    private static void SetupExteriorBackdrop(Shader urpLit)
    {
        var oldExt = GameObject.Find("NeighborhoodBackdrop_Temp");
        if (oldExt != null) Object.DestroyImmediate(oldExt);

        var extRoot = new GameObject("NeighborhoodBackdrop_Temp");

        var matGrass = GetOrCreateMat($"{MatDir}/Mat_Ext_Lawn.mat", urpLit, new Color(0.24f, 0.34f, 0.19f), 0f, 0.15f, Color.black);
        var matHouseWall = GetOrCreateMat($"{MatDir}/Mat_Ext_HouseSiding.mat", urpLit, new Color(0.76f, 0.74f, 0.70f), 0f, 0.25f, Color.black);
        var matRoof = GetOrCreateMat($"{MatDir}/Mat_Ext_Roof.mat", urpLit, new Color(0.24f, 0.23f, 0.25f), 0f, 0.3f, Color.black);
        var matFoliage = GetOrCreateMat($"{MatDir}/Mat_Ext_Foliage.mat", urpLit, new Color(0.19f, 0.32f, 0.17f), 0f, 0.2f, Color.black);
        var matFence = GetOrCreateMat($"{MatDir}/Mat_Ext_Fence.mat", urpLit, new Color(0.50f, 0.41f, 0.32f), 0f, 0.2f, Color.black);

        // Ground plane outside windows
        CreateBackdropCube(extRoot.transform, "ExteriorGround", new Vector3(-6f, -0.55f, 12f), new Vector3(140f, 0.2f, 140f), matGrass);

        // Low wooden fence & distant sunlit houses far enough back so bright 10 AM sky dominates the window view
        CreateBackdropCube(extRoot.transform, "BackFence", new Vector3(-6f, 0.45f, 22f), new Vector3(50f, 1.5f, 0.2f), matFence);

        CreateSimpleHouse(extRoot.transform, "NeighborHouse_1", new Vector3(-18f, 0f, 44f), new Vector3(10f, 4.2f, 8f), matHouseWall, matRoof);
        CreateSimpleHouse(extRoot.transform, "NeighborHouse_2", new Vector3(14f, 0f, 46f), new Vector3(10f, 4.0f, 8f), matHouseWall, matRoof);
    }

    private static void CreateSimpleHouse(Transform parent, string name, Vector3 pos, Vector3 size, Material wallMat, Material roofMat)
    {
        var h = new GameObject(name);
        h.transform.SetParent(parent, false);
        CreateBackdropCube(h.transform, "Body", pos + new Vector3(0f, size.y * 0.5f - 0.45f, 0f), size, wallMat);
        CreateBackdropCube(h.transform, "Roof", pos + new Vector3(0f, size.y + 0.35f, 0f), new Vector3(size.x + 0.8f, 1.4f, size.z + 0.8f), roofMat);
    }

    private static void CreateBackdropCube(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.localScale = scale;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = mat;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
    }

    private static void CreateBackdropSphere(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.localScale = scale;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = mat;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
    }

    private static Material GetOrCreateMat(string path, Shader shader, Color baseColor, float metallic, float smoothness, Color emission)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
        }

        mat.SetColor("_BaseColor", baseColor);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);
        if (emission != Color.black)
        {
            mat.SetColor("_EmissionColor", emission);
            mat.EnableKeyword("_EMISSION");
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
