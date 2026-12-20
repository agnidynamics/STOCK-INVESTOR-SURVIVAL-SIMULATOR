using System.IO;
using SISS.UI.HUD;
using StockSim.Runtime.Household;
using StockSim.Runtime.Player;
using StockSim.Runtime.Session;
using StockSim.Runtime.Workstation.Cursor;
using StockSim.Runtime.Workstation.Views;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StockSim.Editor
{
    /// <summary>
    /// Phase 2C setup utility: generates the crisp virtual cursor sprite, adds MonitorCursorController
    /// + hover ColorBlocks to InvestorProMonitorUI.prefab, and wires SampleScene.unity for Trading Mode
    /// framing, input suppression, and real-time PlayerHUD sync.
    /// </summary>
    public static class Phase2CWorkstationSetup
    {
        private const string CursorFolder = "Assets/_Project/Art/UI/Workstation/Cursor";
        private const string CursorSpritePath = CursorFolder + "/UI_VirtualCursor.png";
        private const string MonitorPrefabPath = "Assets/_Project/Prefabs/Workstation/InvestorProMonitorUI.prefab";
        private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";

        [MenuItem("StockSim/Phase 2C/Setup Virtual Cursor & Wire SampleScene")]
        public static void SetupAll()
        {
            Sprite cursorSprite = GenerateAndImportCursorSprite();
            ApplyCursorAndHoverToPrefab(cursorSprite);
            WireSampleScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Phase2CWorkstationSetup] Phase 2C cursor, prefab, and SampleScene wiring completed.");
        }

        public static Sprite GenerateAndImportCursorSprite()
        {
            EnsureFolder(CursorFolder);

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);

            // Standard arrow polygon in top-left-origin pixel coordinates (y increases downward),
            // then written flipped to Unity texture coordinates (y=size-1 is top).
            Vector2[] poly =
            {
                new Vector2(2f, 2f),
                new Vector2(2f, 52f),
                new Vector2(15f, 40f),
                new Vector2(25f, 60f),
                new Vector2(33f, 56f),
                new Vector2(23f, 36f),
                new Vector2(40f, 35f)
            };

            Color fillColor = new Color32(0xF8, 0xFA, 0xFC, 0xFF);
            Color borderColor = new Color32(0x0B, 0x12, 0x20, 0xFF);
            Color shadowColor = new Color32(0x00, 0x00, 0x00, 0x70);

            const float borderWidth = 2.6f;

            for (int yTex = 0; yTex < size; yTex++)
            {
                float py = (size - 1) - yTex + 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f;
                    float sd = SignedDistanceToPolygon(new Vector2(px, py), poly);
                    float sdShadow = SignedDistanceToPolygon(new Vector2(px - 2.0f, py - 3.0f), poly);

                    Color col = Color.clear;

                    // Soft drop shadow behind arrow
                    float shadowAlpha = Mathf.Clamp01((borderWidth + 2.0f - sdShadow) / 3.0f) * shadowColor.a;
                    if (shadowAlpha > 0f)
                    {
                        col = new Color(shadowColor.r, shadowColor.g, shadowColor.b, shadowAlpha);
                    }

                    // Crisp dark navy outline
                    float outerAlpha = Mathf.Clamp01(0.5f - (sd - borderWidth));
                    if (outerAlpha > 0f)
                    {
                        col = BlendOver(col, new Color(borderColor.r, borderColor.g, borderColor.b, outerAlpha));
                    }

                    // Crisp off-white fill
                    float fillAlpha = Mathf.Clamp01(0.5f - sd);
                    if (fillAlpha > 0f)
                    {
                        col = BlendOver(col, new Color(fillColor.r, fillColor.g, fillColor.b, fillAlpha));
                    }

                    tex.SetPixel(x, yTex, col);
                }
            }

            tex.Apply();
            File.WriteAllBytes(CursorSpritePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(CursorSpritePath, ImportAssetOptions.ForceUpdate);

            var importer = (TextureImporter)AssetImporter.GetAtPath(CursorSpritePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.TopLeft;
            settings.spritePivot = new Vector2(0f, 1f);
            importer.SetTextureSettings(settings);

            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(CursorSpritePath);
        }

        public static void ApplyCursorAndHoverToPrefab(Sprite cursorSprite = null)
        {
            if (cursorSprite == null)
            {
                cursorSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CursorSpritePath);
                if (cursorSprite == null)
                {
                    cursorSprite = GenerateAndImportCursorSprite();
                }
            }

            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(MonitorPrefabPath);
            if (prefabRoot == null)
            {
                Debug.LogError("[Phase2CWorkstationSetup] Could not load prefab at " + MonitorPrefabPath);
                return;
            }

            try
            {
                Canvas canvas = prefabRoot.GetComponent<Canvas>();
                GraphicRaycaster raycaster = prefabRoot.GetComponent<GraphicRaycaster>();
                InvestorProMonitorController monitorCtrl = prefabRoot.GetComponent<InvestorProMonitorController>();

                MonitorCursorController cursorCtrl = prefabRoot.GetComponent<MonitorCursorController>();
                if (cursorCtrl == null)
                {
                    cursorCtrl = prefabRoot.AddComponent<MonitorCursorController>();
                }

                Transform cursorTr = prefabRoot.transform.Find("VirtualCursor");
                GameObject cursorGo;
                if (cursorTr == null)
                {
                    cursorGo = new GameObject("VirtualCursor", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    cursorGo.transform.SetParent(prefabRoot.transform, false);
                }
                else
                {
                    cursorGo = cursorTr.gameObject;
                }

                RectTransform cursorRt = cursorGo.GetComponent<RectTransform>();
                cursorRt.anchorMin = Vector2.zero;
                cursorRt.anchorMax = Vector2.zero;
                cursorRt.pivot = new Vector2(0f, 1f);
                cursorRt.sizeDelta = new Vector2(36f, 36f);
                cursorRt.anchoredPosition = new Vector2(960f, 540f);
                cursorRt.SetAsLastSibling();

                Image cursorImg = cursorGo.GetComponent<Image>();
                if (cursorImg == null)
                {
                    cursorImg = cursorGo.AddComponent<Image>();
                }
                cursorImg.sprite = cursorSprite;
                cursorImg.color = Color.white;
                cursorImg.preserveAspect = true;
                cursorImg.raycastTarget = false;
                cursorGo.SetActive(false);

                var cursorSo = new SerializedObject(cursorCtrl);
                cursorSo.FindProperty("monitorCanvas").objectReferenceValue = canvas;
                cursorSo.FindProperty("graphicRaycaster").objectReferenceValue = raycaster;
                cursorSo.FindProperty("cursorRect").objectReferenceValue = cursorRt;
                cursorSo.FindProperty("baseSensitivity").floatValue = 1.6f;
                cursorSo.FindProperty("scrollWheelMultiplier").floatValue = 1.5f;
                cursorSo.ApplyModifiedPropertiesWithoutUndo();

                if (monitorCtrl != null)
                {
                    var monitorSo = new SerializedObject(monitorCtrl);
                    SerializedProperty prop = monitorSo.FindProperty("cursorController");
                    if (prop != null)
                    {
                        prop.objectReferenceValue = cursorCtrl;
                        monitorSo.ApplyModifiedPropertiesWithoutUndo();
                    }
                }

                // Apply crisp LDR hover/press ColorBlocks to all interactive buttons inside the monitor prefab.
                Button[] buttons = prefabRoot.GetComponentsInChildren<Button>(includeInactive: true);
                ColorBlock hoverColors = new ColorBlock
                {
                    normalColor = new Color(0.80f, 0.80f, 0.80f, 1f),
                    highlightedColor = Color.white,
                    pressedColor = new Color(0.64f, 0.64f, 0.64f, 1f),
                    selectedColor = new Color(0.86f, 0.86f, 0.86f, 1f),
                    disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.50f),
                    colorMultiplier = 1.25f,
                    fadeDuration = 0.08f
                };

                for (int i = 0; i < buttons.Length; i++)
                {
                    Button btn = buttons[i];
                    if (btn.transition == Selectable.Transition.None)
                    {
                        continue;
                    }
                    btn.colors = hoverColors;
                }

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, MonitorPrefabPath);
                Debug.Log($"[Phase2CWorkstationSetup] Updated {MonitorPrefabPath} with VirtualCursor, MonitorCursorController, and hover colors on {buttons.Length} buttons.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        public static void WireSampleScene()
        {
            Scene scene = EditorSceneManager.OpenScene(SampleScenePath, OpenSceneMode.Single);

            MarketSessionController sessionCtrl = FindInScene<MarketSessionController>(scene);
            InvestorProMonitorController monitorCtrl = FindInScene<InvestorProMonitorController>(scene);
            PlayerInteractionCoordinator coordinator = FindInScene<PlayerInteractionCoordinator>(scene);
            PlayerHudController hudCtrl = FindInScene<PlayerHudController>(scene);
            Camera mainCam = Camera.main ?? FindInScene<Camera>(scene);

            // 1. Offset InvestorProMonitorUI 4mm strictly in front of Monitor_Apt_01/Screen to prevent
            //    coplanar z-fighting (recording prefab override explicitly on RectTransform),
            //    assign a matte dark backing material to Screen in SampleScene,
            //    and wire MonitorCameraAnchor dead-center in front of InvestorProMonitorUI at 0.48m.
            GameObject anchorGo = FindGameObjectInScene(scene, "MonitorCameraAnchor");
            if (monitorCtrl != null)
            {
                RectTransform uiRt = (RectTransform)monitorCtrl.transform;
                Transform uiTr = monitorCtrl.transform;
                Transform screenTr = uiTr.parent;
                if (screenTr != null && screenTr.name == "Screen")
                {
                    MeshFilter mf = screenTr.GetComponent<MeshFilter>();
                    Vector3 screenWorldCenter = (mf != null && mf.sharedMesh != null)
                        ? screenTr.TransformPoint(mf.sharedMesh.bounds.center)
                        : screenTr.position;

                    Vector3 targetWorldPos = screenWorldCenter - uiTr.forward * 0.004f;
                    Vector3 targetLocalPos = screenTr.InverseTransformPoint(targetWorldPos);
                    uiRt.localPosition = targetLocalPos;
                    uiRt.anchoredPosition3D = targetLocalPos;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(uiRt);
                    EditorUtility.SetDirty(uiRt);
                    Debug.Log($"[Phase2CWorkstationSetup] Set InvestorProMonitorUI localPos={uiRt.localPosition:F5}, worldPos={uiRt.position:F5}");

                    MeshRenderer mr = screenTr.GetComponent<MeshRenderer>();
                    Material darkBacking = AssetDatabase.LoadAssetAtPath<Material>(
                        "Assets/_Project/Art/Materials/Mat_Placeholder_DarkMetal.mat");
                    if (mr != null && darkBacking != null)
                    {
                        mr.sharedMaterial = darkBacking;
                        EditorUtility.SetDirty(mr);
                    }
                }

                if (anchorGo != null)
                {
                    anchorGo.transform.position = uiTr.position - uiTr.forward * 0.48f;
                    anchorGo.transform.rotation = Quaternion.LookRotation(uiTr.forward, Vector3.up);
                    EditorUtility.SetDirty(anchorGo.transform);
                    Debug.Log($"[Phase2CWorkstationSetup] Positioned MonitorCameraAnchor at {anchorGo.transform.position:F4}, rot={anchorGo.transform.eulerAngles:F1}");
                }
                else
                {
                    Debug.LogWarning("[Phase2CWorkstationSetup] MonitorCameraAnchor missing in SampleScene.");
                }
            }
            else
            {
                Debug.LogWarning("[Phase2CWorkstationSetup] InvestorProMonitorController missing in SampleScene.");
            }

            // 2. Wire monitor Canvas worldCamera and MonitorCursorController sessionController.
            if (monitorCtrl != null)
            {
                Canvas monitorCanvas = monitorCtrl.GetComponent<Canvas>();
                if (monitorCanvas != null && mainCam != null)
                {
                    monitorCanvas.worldCamera = mainCam;
                    EditorUtility.SetDirty(monitorCanvas);
                }

                MonitorCursorController cursorCtrl = monitorCtrl.GetComponent<MonitorCursorController>();
                if (cursorCtrl != null && sessionCtrl != null)
                {
                    var cursorSo = new SerializedObject(cursorCtrl);
                    cursorSo.FindProperty("sessionController").objectReferenceValue = sessionCtrl;
                    cursorSo.FindProperty("renderCamera").objectReferenceValue = mainCam;
                    cursorSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(cursorCtrl);
                }

                var monitorSo = new SerializedObject(monitorCtrl);
                if (sessionCtrl != null)
                {
                    monitorSo.FindProperty("sessionController").objectReferenceValue = sessionCtrl;
                }
                if (monitorCanvas != null)
                {
                    monitorSo.FindProperty("worldCanvas").objectReferenceValue = monitorCanvas;
                }
                if (cursorCtrl != null)
                {
                    monitorSo.FindProperty("cursorController").objectReferenceValue = cursorCtrl;
                }
                monitorSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(monitorCtrl);
            }

            // 3. Wire PlayerInteractionCoordinator.monitorController and deactivate legacy TradingModeOverlay.
            if (coordinator != null)
            {
                var coordSo = new SerializedObject(coordinator);
                SerializedProperty monProp = coordSo.FindProperty("monitorController");
                if (monProp != null)
                {
                    monProp.objectReferenceValue = monitorCtrl;
                }
                coordSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(coordinator);
            }

            GameObject legacyOverlay = FindGameObjectInScene(scene, "TradingModeOverlay");
            if (legacyOverlay != null)
            {
                legacyOverlay.SetActive(false);
                EditorUtility.SetDirty(legacyOverlay);
            }

            // 4. Add & wire PlayerHudMarketSync on PlayerHUDCanvas, disable HudPreviewState.
            if (hudCtrl != null)
            {
                HudPreviewState preview = hudCtrl.GetComponent<HudPreviewState>();
                if (preview != null)
                {
                    preview.enabled = false;
                    EditorUtility.SetDirty(preview);
                }

                PlayerHudMarketSync hudSync = hudCtrl.GetComponent<PlayerHudMarketSync>();
                if (hudSync == null)
                {
                    hudSync = hudCtrl.gameObject.AddComponent<PlayerHudMarketSync>();
                }

                Transform barTr = hudCtrl.transform.Find("BottomHudBar");
                RectTransform barRt = barTr != null ? barTr.GetComponent<RectTransform>() : null;

                var syncSo = new SerializedObject(hudSync);
                syncSo.FindProperty("sessionController").objectReferenceValue = sessionCtrl;
                syncSo.FindProperty("hudController").objectReferenceValue = hudCtrl;
                syncSo.FindProperty("interactionCoordinator").objectReferenceValue = coordinator;
                syncSo.FindProperty("bottomHudBar").objectReferenceValue = barRt;
                syncSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(hudSync);
            }
            else
            {
                Debug.LogWarning("[Phase2CWorkstationSetup] PlayerHudController not found in SampleScene.");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Phase2CWorkstationSetup] Saved SampleScene.unity.");
        }

        private static T FindInScene<T>(Scene scene) where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                T found = roots[i].GetComponentInChildren<T>(includeInactive: true);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        private static GameObject FindGameObjectInScene(Scene scene, string name)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform[] all = roots[i].GetComponentsInChildren<Transform>(includeInactive: true);
                for (int j = 0; j < all.Length; j++)
                {
                    if (all[j].name == name)
                    {
                        return all[j].gameObject;
                    }
                }
            }
            return null;
        }

        private static float SignedDistanceToPolygon(Vector2 p, Vector2[] v)
        {
            int n = v.Length;
            float d = Vector2.Dot(p - v[0], p - v[0]);
            float s = 1f;

            for (int i = 0, j = n - 1; i < n; j = i, i++)
            {
                Vector2 e = v[j] - v[i];
                Vector2 w = p - v[i];
                float t = Mathf.Clamp01(Vector2.Dot(w, e) / Mathf.Max(0.00001f, Vector2.Dot(e, e)));
                Vector2 b = w - e * t;
                d = Mathf.Min(d, Vector2.Dot(b, b));

                bool c1 = p.y >= v[i].y;
                bool c2 = p.y < v[j].y;
                bool c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3))
                {
                    s *= -1f;
                }
            }

            return s * Mathf.Sqrt(d);
        }

        private static Color BlendOver(Color dst, Color src)
        {
            float outA = src.a + dst.a * (1f - src.a);
            if (outA <= 0.0001f)
            {
                return Color.clear;
            }
            float r = (src.r * src.a + dst.r * dst.a * (1f - src.a)) / outA;
            float g = (src.g * src.a + dst.g * dst.a * (1f - src.a)) / outA;
            float b = (src.b * src.a + dst.b * dst.a * (1f - src.a)) / outA;
            return new Color(r, g, b, outA);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
