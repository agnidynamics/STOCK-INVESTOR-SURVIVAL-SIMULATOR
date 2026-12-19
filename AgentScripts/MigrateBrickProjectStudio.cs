using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class MigrateBrickProjectStudio
{
    private const string OldPath = "Assets/Brick Project Studio";
    private const string NewPath = "Assets/ThirdParty/Brick Project Studio";

    public static string MoveAndConvert()
    {
        // 1. Move folder safely via AssetDatabase.MoveAsset
        if (AssetDatabase.IsValidFolder(OldPath))
        {
            string err = AssetDatabase.MoveAsset(OldPath, NewPath);
            if (!string.IsNullOrEmpty(err))
            {
                return "ERROR moving folder: " + err;
            }
            AssetDatabase.Refresh();
        }

        if (!AssetDatabase.IsValidFolder(NewPath))
        {
            return "ERROR: Folder not found at " + NewPath;
        }

        // 2. Find all materials under Assets/ThirdParty/Brick Project Studio
        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { NewPath });
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");

        if (urpLit == null)
        {
            return "ERROR: Could not find 'Universal Render Pipeline/Lit' shader.";
        }

        int converted = 0;
        int alreadyUrp = 0;
        var unsupported = new List<string>();

        foreach (string guid in guids)
        {
            string matPath = AssetDatabase.GUIDToAssetPath(guid);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null || mat.shader == null) continue;

            string shaderName = mat.shader.name;
            if (shaderName.StartsWith("Universal Render Pipeline/"))
            {
                alreadyUrp++;
                continue;
            }

            if (shaderName == "Standard" ||
                shaderName == "Standard (Specular setup)" ||
                shaderName.StartsWith("Legacy Shaders/") ||
                shaderName.StartsWith("Mobile/"))
            {
                ConvertToUrpLit(mat, urpLit, shaderName);
                EditorUtility.SetDirty(mat);
                converted++;
            }
            else if (shaderName.StartsWith("Unlit/") && urpUnlit != null)
            {
                Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                Color col = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
                mat.shader = urpUnlit;
                if (mainTex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                EditorUtility.SetDirty(mat);
                converted++;
            }
            else
            {
                unsupported.Add($"{matPath} ({shaderName})");
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        return $"OK: total={guids.Length}, converted={converted}, alreadyUrp={alreadyUrp}, unsupported={unsupported.Count}" +
               (unsupported.Count > 0 ? " [" + string.Join(", ", unsupported) + "]" : "");
    }

    private static void ConvertToUrpLit(Material mat, Shader urpLit, string oldShader)
    {
        Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
        Vector2 mainScale = mat.HasProperty("_MainTex") ? mat.GetTextureScale("_MainTex") : Vector2.one;
        Vector2 mainOffset = mat.HasProperty("_MainTex") ? mat.GetTextureOffset("_MainTex") : Vector2.zero;
        Color color = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;

        Texture bumpMap = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
        float bumpScale = mat.HasProperty("_BumpScale") ? mat.GetFloat("_BumpScale") : 1f;

        Texture metallicMap = mat.HasProperty("_MetallicGlossMap") ? mat.GetTexture("_MetallicGlossMap") : null;
        float metallic = mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : 0f;
        float smoothness = mat.HasProperty("_Glossiness") ? mat.GetFloat("_Glossiness") : 0.5f;

        Texture occMap = mat.HasProperty("_OcclusionMap") ? mat.GetTexture("_OcclusionMap") : null;
        float occStrength = mat.HasProperty("_OcclusionStrength") ? mat.GetFloat("_OcclusionStrength") : 1f;

        Texture emissionMap = mat.HasProperty("_EmissionMap") ? mat.GetTexture("_EmissionMap") : null;
        Color emissionColor = mat.HasProperty("_EmissionColor") ? mat.GetColor("_EmissionColor") : Color.black;
        bool hasEmission = mat.IsKeywordEnabled("_EMISSION");

        float mode = mat.HasProperty("_Mode") ? mat.GetFloat("_Mode") : 0f; // 0=Opaque, 1=Cutout, 2=Fade, 3=Transparent
        float cutoff = mat.HasProperty("_Cutoff") ? mat.GetFloat("_Cutoff") : 0.5f;

        mat.shader = urpLit;

        if (mainTex != null) mat.SetTexture("_BaseMap", mainTex);
        mat.SetTextureScale("_BaseMap", mainScale);
        mat.SetTextureOffset("_BaseMap", mainOffset);
        mat.SetColor("_BaseColor", color);

        if (bumpMap != null)
        {
            mat.SetTexture("_BumpMap", bumpMap);
            mat.SetFloat("_BumpScale", bumpScale);
            mat.EnableKeyword("_NORMALMAP");
        }

        if (metallicMap != null)
        {
            mat.SetTexture("_MetallicGlossMap", metallicMap);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        }
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);

        if (occMap != null)
        {
            mat.SetTexture("_OcclusionMap", occMap);
            mat.SetFloat("_OcclusionStrength", occStrength);
        }

        if (hasEmission || emissionMap != null)
        {
            if (emissionMap != null) mat.SetTexture("_EmissionMap", emissionMap);
            mat.SetColor("_EmissionColor", emissionColor);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        }

        // Surface & Alpha Clipping
        if (mode >= 2f || oldShader.Contains("Transparent"))
        {
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = (int)RenderQueue.Transparent;
        }
        else if (mode == 1f || oldShader.Contains("Cutout"))
        {
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", cutoff);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
        }
        else
        {
            mat.SetFloat("_Surface", 0f); // Opaque
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.One);
            mat.SetInt("_DstBlend", (int)BlendMode.Zero);
            mat.SetInt("_ZWrite", 1);
            mat.renderQueue = (int)RenderQueue.Geometry;
        }
    }
}
