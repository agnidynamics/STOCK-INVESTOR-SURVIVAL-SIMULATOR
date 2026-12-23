using System.Collections.Generic;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace StockSim.Editor
{
    /// <summary>
    /// Strips provably unused URP shader keyword variants during player builds
    /// to eliminate massive shader compilation times without affecting scene visuals.
    /// Keeps all material surface keywords, Main Light Shadows, Forward+ Additional Lights,
    /// Reflection Probes, and SSAO intact.
    /// </summary>
    public sealed class ShaderVariantStripper : IPreprocessShaders
    {
        private readonly ShaderKeyword[] _strippedKeywords;

        public ShaderVariantStripper()
        {
            _strippedKeywords = new[]
            {
                new ShaderKeyword("DEBUG_DISPLAY"),
                new ShaderKeyword("_DBUFFER_MRT1"),
                new ShaderKeyword("_DBUFFER_MRT2"),
                new ShaderKeyword("_DBUFFER_MRT3"),
                new ShaderKeyword("_DECAL_NORMAL_BLEND_LOW"),
                new ShaderKeyword("_DECAL_NORMAL_BLEND_MEDIUM"),
                new ShaderKeyword("_DECAL_NORMAL_BLEND_HIGH"),
                new ShaderKeyword("_LIGHT_COOKIES"),
                new ShaderKeyword("_LIGHT_LAYERS"),
                new ShaderKeyword("_ADDITIONAL_LIGHT_SHADOWS"),
                new ShaderKeyword("_CASTING_PUNCTUAL_LIGHT_SHADOW"),
                new ShaderKeyword("LOD_FADE_CROSSFADE"),
                new ShaderKeyword("FOG_LINEAR"),
                new ShaderKeyword("FOG_EXP"),
                new ShaderKeyword("FOG_EXP2"),
                new ShaderKeyword("LIGHTMAP_ON"),
                new ShaderKeyword("DIRLIGHTMAP_COMBINED"),
                new ShaderKeyword("DYNAMICLIGHTMAP_ON"),
                new ShaderKeyword("LIGHTMAP_SHADOW_MIXING"),
                new ShaderKeyword("SHADOWS_SHADOWMASK"),
                new ShaderKeyword("LIGHTMAP_BICUBIC_SAMPLING"),
                new ShaderKeyword("PROBE_VOLUMES_L1"),
                new ShaderKeyword("PROBE_VOLUMES_L2"),
                new ShaderKeyword("STEREO_INSTANCING_ON"),
                new ShaderKeyword("STEREO_MULTIVIEW_ON"),
                new ShaderKeyword("STEREO_CUBEMAP_RENDER_ON"),
                new ShaderKeyword("UNITY_SINGLE_PASS_STEREO")
            };
        }

        public int callbackOrder => 100;

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            if (data == null || data.Count == 0)
            {
                return;
            }

            for (int i = data.Count - 1; i >= 0; i--)
            {
                ShaderKeywordSet keywordSet = data[i].shaderKeywordSet;
                for (int k = 0; k < _strippedKeywords.Length; k++)
                {
                    if (keywordSet.IsEnabled(_strippedKeywords[k]))
                    {
                        data.RemoveAt(i);
                        break;
                    }
                }
            }
        }
    }
}
