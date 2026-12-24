using System;
using System.Collections.Generic;
using System.IO;
using StockSim.Core.Clock;
using StockSim.Core.Market;
using StockSim.Core.News;
using StockSim.Data;
using StockSim.Runtime.Session;
using StockSim.Runtime.Workstation.Graph;
using StockSim.Runtime.Workstation.Views;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StockSim.Editor
{
    public static class InvestorProUiBuilder
    {
        private const string SpritesFolder = "Assets/_Project/Art/UI/Workstation/Sprites";
        private const string PrefabPath = "Assets/_Project/Prefabs/Workstation/InvestorProMonitorUI.prefab";
        private const string SandboxScenePath = "Assets/_Project/Scenes/99_Sandbox_MarketUI.unity";
        private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";

        private const string CompanyAssetPath = "Assets/Data Sets/Companies/CompanyDatabase.asset";
        private const string NewsAssetPath = "Assets/Data Sets/News/NewsDatabase.asset";
        private const string BalanceAssetPath = "Assets/Data Sets/Other/MarketBalanceConfig.asset";
        private const string FontsFolder = "Assets/_Project/Art/Fonts";
        public const string PrebakedFontPath = FontsFolder + "/InvestorPro_Sans_SDF.asset";
        private const string LiberationSansFontGuid = "e3265ab4bf004d28a9537516768c1c75";

        private static Sprite _cardSprite => AssetDatabase.LoadAssetAtPath<Sprite>(SpritesFolder + "/UI_Card_Rounded.png");
        private static Sprite _pillSprite => AssetDatabase.LoadAssetAtPath<Sprite>(SpritesFolder + "/UI_Pill_Rounded.png");
        private static Sprite _circleSprite => AssetDatabase.LoadAssetAtPath<Sprite>(SpritesFolder + "/UI_Circle_Dot.png");
        private static Sprite _borderedCardSprite => AssetDatabase.LoadAssetAtPath<Sprite>(SpritesFolder + "/UI_Border_Rounded.png");
        private static TMP_FontAsset _font => EnsurePrebakedUiFont();

        public static TMP_FontAsset EnsurePrebakedUiFont()
        {
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(PrebakedFontPath);
            if (existing != null && existing.atlasPopulationMode == AtlasPopulationMode.Static &&
                existing.atlasTextures != null && existing.atlasTextures.Length == 1 &&
                existing.characterLookupTable != null && existing.characterLookupTable.Count >= 95)
            {
                return existing;
            }

            EnsureFolder(FontsFolder);
            if (existing != null)
            {
                AssetDatabase.DeleteAsset(PrebakedFontPath);
            }

            string ttfPath = AssetDatabase.GUIDToAssetPath(LiberationSansFontGuid);
            Font ttf = !string.IsNullOrEmpty(ttfPath) ? AssetDatabase.LoadAssetAtPath<Font>(ttfPath) : null;
            if (ttf == null)
            {
                throw new InvalidOperationException("Source LiberationSans font missing (GUID " + LiberationSansFontGuid + ").");
            }

            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                ttf,
                72,
                8,
                UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
                1024,
                1024,
                AtlasPopulationMode.Dynamic,
                enableMultiAtlasSupport: false);

            var sb = new System.Text.StringBuilder(100);
            for (int c = 32; c <= 126; c++) sb.Append((char)c);
            sb.Append('\u200B'); // Zero-width space used internally by TMP_InputField caret
            fontAsset.TryAddCharacters(sb.ToString(), out _);

            fontAsset.atlasPopulationMode = AtlasPopulationMode.Static;
            fontAsset.isMultiAtlasTexturesEnabled = false;
            fontAsset.name = "InvestorPro_Sans_SDF";
            if (fontAsset.atlasTexture != null)
            {
                fontAsset.atlasTexture.name = "InvestorPro_Sans_SDF Atlas";
                fontAsset.atlasTexture.Apply(false, false);
            }
            if (fontAsset.material != null)
            {
                fontAsset.material.name = "InvestorPro_Sans_SDF Material";
            }

            AssetDatabase.CreateAsset(fontAsset, PrebakedFontPath);
            if (fontAsset.atlasTexture != null) AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
            if (fontAsset.material != null) AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(PrebakedFontPath);
        }

        [MenuItem("StockSim/Phase 2A/Build InvestorPro UI + Sandbox + Mount")]
        public static void BuildAll()
        {
            EnsureFolders();
            GenerateAndImportSprites();
            if (_font == null)
            {
                throw new InvalidOperationException("TMP font missing at " + PrebakedFontPath);
            }

            ulong breakingSeed = FindSeedWithDay1BreakingNews();
            Debug.Log($"[InvestorProUiBuilder] Selected deterministic Day-1 Breaking News seed: {breakingSeed}");

            GameObject prefab = BuildMonitorPrefab();
            Phase2CWorkstationSetup.ApplyCursorAndHoverToPrefab();
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            BuildSandboxScene(prefab, breakingSeed);
            MountPrefabInSampleScene(prefab, breakingSeed);
            Phase2CWorkstationSetup.WireSampleScene();

            // Leave 99_Sandbox_MarketUI open for Play Mode verification
            EditorSceneManager.OpenScene(SandboxScenePath, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[InvestorProUiBuilder] Phase 2A build completed cleanly.");
        }

        private static void EnsureFolders()
        {
            EnsureFolder(SpritesFolder);
            EnsureFolder("Assets/_Project/Prefabs/Workstation");
            EnsureFolder("Assets/_Project/Scenes");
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

        private static void GenerateAndImportSprites()
        {
            WriteRoundedRectPng(SpritesFolder + "/UI_Card_Rounded.png", 64, 64, 10f, borderThickness: 0f);
            WriteRoundedRectPng(SpritesFolder + "/UI_Pill_Rounded.png", 64, 64, 12f, borderThickness: 0f);
            WriteRoundedRectPng(SpritesFolder + "/UI_Border_Rounded.png", 64, 64, 10f, borderThickness: 1.8f);
            WriteCirclePng(SpritesFolder + "/UI_Circle_Dot.png", 32);

            AssetDatabase.Refresh();

            ConfigureNineSliceSprite(SpritesFolder + "/UI_Card_Rounded.png", 16);
            ConfigureNineSliceSprite(SpritesFolder + "/UI_Pill_Rounded.png", 16);
            ConfigureNineSliceSprite(SpritesFolder + "/UI_Border_Rounded.png", 16);
            ConfigureSingleSprite(SpritesFolder + "/UI_Circle_Dot.png");
        }

        private static void WriteRoundedRectPng(string assetPath, int width, int height, float radius, float borderThickness)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            float halfW = width * 0.5f - 1f;
            float halfH = height * 0.5f - 1f;
            float cx = width * 0.5f;
            float cy = height * 0.5f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float px = Mathf.Abs(x + 0.5f - cx) - (halfW - radius);
                    float py = Mathf.Abs(y + 0.5f - cy) - (halfH - radius);
                    float qx = Mathf.Max(px, 0f);
                    float qy = Mathf.Max(py, 0f);
                    float dist = Mathf.Sqrt(qx * qx + qy * qy) + Mathf.Min(Mathf.Max(px, py), 0f) - radius;

                    float alpha;
                    if (borderThickness <= 0f)
                    {
                        alpha = Mathf.Clamp01(0.5f - dist);
                    }
                    else
                    {
                        float outer = Mathf.Clamp01(0.5f - dist);
                        float inner = Mathf.Clamp01(0.5f - (dist + borderThickness));
                        alpha = Mathf.Clamp01(outer - inner);
                    }

                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static void WriteCirclePng(string assetPath, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float center = size * 0.5f;
            float radius = size * 0.5f - 1.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - center;
                    float dy = y + 0.5f - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    float alpha = Mathf.Clamp01(0.5f - dist);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static Sprite ConfigureNineSliceSprite(string assetPath, int border)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = new Vector4(border, border, border, border);
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Sprite ConfigureSingleSprite(string assetPath)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static ulong FindSeedWithDay1BreakingNews()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<MarketBalanceConfig>(BalanceAssetPath);
            var newsDb = AssetDatabase.LoadAssetAtPath<NewsDatabase>(NewsAssetPath);
            var settings = cfg.ToCoreSettings();
            var morning = newsDb.ToCoreMorningEntries();
            var breaking = newsDb.ToCoreBreakingEntries();

            for (ulong seed = 1UL; seed <= 120UL; seed++)
            {
                var scheduler = new NewsScheduler(settings, new SeededRandomSource(seed), morning, breaking);
                scheduler.OnNewDay(new DateTime(2025, 6, 2), true);
                if (scheduler.HasScheduledBreakingToday
                    && scheduler.ScheduledBreakingTriggerSeconds >= 36900.0d  // >= 10:15 AM
                    && scheduler.ScheduledBreakingTriggerSeconds <= 42300.0d) // <= 11:45 AM
                {
                    return seed;
                }
            }
            return 7UL;
        }

        private static GameObject BuildMonitorPrefab()
        {
            GameObject root = new GameObject("InvestorProMonitorUI", typeof(RectTransform));
            RectTransform rootRect = root.GetComponent<RectTransform>();
            rootRect.sizeDelta = new Vector2(1920f, 1080f);
            rootRect.localScale = new Vector3(0.001f, 0.001f, 0.001f);

            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 10;

            var scaler = root.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 2f;
            scaler.referencePixelsPerUnit = 100f;

            root.AddComponent<GraphicRaycaster>();
            var controller = root.AddComponent<InvestorProMonitorController>();

            // Full navy background
            Image bg = CreateImage("Background", root.transform, InvestorProTheme.BgDeepNavy, null);
            StretchFull(bg.rectTransform);

            // Top Header (114px)
            MonitorHeaderView headerView = BuildHeader(root.transform);

            // Bottom Footer (68px)
            MonitorFooterView footerView = BuildFooter(root.transform);

            // Body Area (between header and footer)
            GameObject body = CreateRect("BodyArea", root.transform);
            RectTransform bodyRect = body.GetComponent<RectTransform>();
            bodyRect.anchorMin = Vector2.zero;
            bodyRect.anchorMax = Vector2.one;
            bodyRect.offsetMin = new Vector2(24f, 74f);
            bodyRect.offsetMax = new Vector2(-24f, -120f);

            // Tab 1: Companies
            CompaniesTabView companiesTab = BuildCompaniesTab(body.transform);

            // Tab 2: Trading (Phase 2B full)
            TradingTabView tradingTab = BuildTradingTab(body.transform);

            // Tab 3: Portfolio (Phase 2B full)
            PortfolioTabView portfolioTab = BuildPortfolioTab(body.transform);

            // Tab 4: Today's News
            TodaysNewsTabView newsTab = BuildTodaysNewsTab(body.transform);

            // Modals & Toasts Overlay
            CompanyInfoModalView infoModal = BuildCompanyInfoModal(root.transform);
            TradeModalView tradeModal = BuildTradeModal(root.transform);
            StopLossModalView stopLossModal = BuildStopLossModal(root.transform);
            BreakingNewsToastView toastView = BuildBreakingToast(root.transform);
            StopLossToastView slToastView = BuildStopLossToast(root.transform);

            // Wire InvestorProMonitorController serialized fields
            var so = new SerializedObject(controller);
            so.FindProperty("worldCanvas").objectReferenceValue = canvas;
            so.FindProperty("headerView").objectReferenceValue = headerView;
            so.FindProperty("footerView").objectReferenceValue = footerView;
            so.FindProperty("companiesTab").objectReferenceValue = companiesTab;
            so.FindProperty("tradingTab").objectReferenceValue = tradingTab;
            so.FindProperty("portfolioTab").objectReferenceValue = portfolioTab;
            so.FindProperty("todaysNewsTab").objectReferenceValue = newsTab;
            so.FindProperty("companyInfoModal").objectReferenceValue = infoModal;
            so.FindProperty("tradeModal").objectReferenceValue = tradeModal;
            so.FindProperty("stopLossModal").objectReferenceValue = stopLossModal;
            so.FindProperty("breakingToast").objectReferenceValue = toastView;
            so.FindProperty("stopLossToast").objectReferenceValue = slToastView;
            so.ApplyModifiedPropertiesWithoutUndo();

            tradingTab.gameObject.SetActive(false);
            portfolioTab.gameObject.SetActive(false);
            newsTab.gameObject.SetActive(false);
            infoModal.gameObject.SetActive(false);
            tradeModal.gameObject.SetActive(false);
            stopLossModal.gameObject.SetActive(false);
            toastView.gameObject.SetActive(false);
            slToastView.gameObject.SetActive(false);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            Debug.Log($"[InvestorProUiBuilder] Saved prefab {PrefabPath}");
            return saved;
        }

        private static MonitorHeaderView BuildHeader(Transform parent)
        {
            GameObject headerGo = CreateRect("TopHeader", parent);
            RectTransform rt = headerGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(0f, 114f);
            rt.anchoredPosition = Vector2.zero;

            Image bg = headerGo.AddComponent<Image>();
            bg.color = InvestorProTheme.BarNavy;

            // Subtle bottom divider
            Image divider = CreateImage("Divider", headerGo.transform, InvestorProTheme.BorderSubtle, null);
            RectTransform divRt = divider.rectTransform;
            divRt.anchorMin = new Vector2(0f, 0f);
            divRt.anchorMax = new Vector2(1f, 0f);
            divRt.pivot = new Vector2(0.5f, 0f);
            divRt.sizeDelta = new Vector2(0f, 2f);

            var view = headerGo.AddComponent<MonitorHeaderView>();

            // Left: InvestorPro Branding
            GameObject brand = CreateRect("Branding", headerGo.transform);
            RectTransform brandRt = brand.GetComponent<RectTransform>();
            brandRt.anchorMin = new Vector2(0f, 0f);
            brandRt.anchorMax = new Vector2(0f, 1f);
            brandRt.pivot = new Vector2(0f, 0.5f);
            brandRt.anchoredPosition = new Vector2(28f, 0f);
            brandRt.sizeDelta = new Vector2(300f, 0f);

            Image logoBadge = CreateRoundedImage("LogoBadge", brand.transform, InvestorProTheme.AccentCyan, _pillSprite);
            RectTransform logoRt = logoBadge.rectTransform;
            logoRt.anchorMin = new Vector2(0f, 0.5f);
            logoRt.anchorMax = new Vector2(0f, 0.5f);
            logoRt.pivot = new Vector2(0f, 0.5f);
            logoRt.sizeDelta = new Vector2(54f, 54f);
            TMP_Text logoTxt = CreateText("LogoText", logoBadge.transform, "IP", 24f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.Center);
            StretchFull(logoTxt.rectTransform);

            TMP_Text title = CreateText("Title", brand.transform, "InvestorPro", 30f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            title.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            title.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            title.rectTransform.pivot = new Vector2(0f, 0.5f);
            title.rectTransform.anchoredPosition = new Vector2(68f, 13f);
            title.rectTransform.sizeDelta = new Vector2(-68f, 36f);

            TMP_Text tagline = CreateText("Tagline", brand.transform, "Trade. Invest. Grow.", 15f, FontStyles.Normal, InvestorProTheme.AccentCyanBright, TextAlignmentOptions.MidlineLeft);
            tagline.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            tagline.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            tagline.rectTransform.pivot = new Vector2(0f, 0.5f);
            tagline.rectTransform.anchoredPosition = new Vector2(68f, -15f);
            tagline.rectTransform.sizeDelta = new Vector2(-68f, 22f);

            // Center: 4 uniform tabs
            GameObject tabsGo = CreateRect("TabsGroup", headerGo.transform);
            RectTransform tabsRt = tabsGo.GetComponent<RectTransform>();
            tabsRt.anchorMin = new Vector2(0.5f, 0.5f);
            tabsRt.anchorMax = new Vector2(0.5f, 0.5f);
            tabsRt.pivot = new Vector2(0.5f, 0.5f);
            tabsRt.anchoredPosition = new Vector2(-60f, 0f);
            tabsRt.sizeDelta = new Vector2(740f, 72f);

            var hlg = tabsGo.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            (InvestorProTab tab, string label)[] tabDefs =
            {
                (InvestorProTab.Companies, "Companies"),
                (InvestorProTab.Trading, "Trading"),
                (InvestorProTab.Portfolio, "Portfolio"),
                (InvestorProTab.TodaysNews, "Today's News")
            };

            var so = new SerializedObject(view);
            SerializedProperty tabsProp = so.FindProperty("tabButtons");
            tabsProp.arraySize = tabDefs.Length;

            for (int i = 0; i < tabDefs.Length; i++)
            {
                GameObject tabGo = CreateRect($"Tab_{tabDefs[i].tab}", tabsGo.transform);
                Image tabBg = tabGo.AddComponent<Image>();
                tabBg.sprite = _cardSprite;
                tabBg.type = Image.Type.Sliced;
                tabBg.color = InvestorProTheme.TabInactive;

                Button btn = tabGo.AddComponent<Button>();
                btn.targetGraphic = tabBg;

                Image border = CreateRoundedImage("Border", tabGo.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
                StretchFull(border.rectTransform);
                border.raycastTarget = false;

                Image underline = CreateImage("ActiveUnderline", tabGo.transform, new Color(0f, 0f, 0f, 0f), null);
                RectTransform uRt = underline.rectTransform;
                uRt.anchorMin = new Vector2(0.08f, 0f);
                uRt.anchorMax = new Vector2(0.92f, 0f);
                uRt.pivot = new Vector2(0.5f, 0f);
                uRt.sizeDelta = new Vector2(0f, 4f);
                underline.raycastTarget = false;

                TMP_Text lbl = CreateText("Label", tabGo.transform, tabDefs[i].label, 20f, FontStyles.Bold, InvestorProTheme.TextMuted, TextAlignmentOptions.Center);
                StretchFull(lbl.rectTransform);
                lbl.raycastTarget = false;

                SerializedProperty el = tabsProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("tab").enumValueIndex = (int)tabDefs[i].tab;
                el.FindPropertyRelative("button").objectReferenceValue = btn;
                el.FindPropertyRelative("background").objectReferenceValue = tabBg;
                el.FindPropertyRelative("underline").objectReferenceValue = underline;
                el.FindPropertyRelative("label").objectReferenceValue = lbl;
            }

            // Right: Clock, Status & Time Controls (fit cleanly INSIDE 114px header height)
            GameObject rightGo = CreateRect("ClockAndControls", headerGo.transform);
            RectTransform rightRt = rightGo.GetComponent<RectTransform>();
            rightRt.anchorMin = new Vector2(1f, 0.5f);
            rightRt.anchorMax = new Vector2(1f, 0.5f);
            rightRt.pivot = new Vector2(1f, 0.5f);
            rightRt.anchoredPosition = new Vector2(-24f, 0f);
            rightRt.sizeDelta = new Vector2(690f, 92f);

            // Top Row: Day X | Date | Time | Status Dot + Label
            TMP_Text dateTxt = CreateText("DateText", rightGo.transform, "Day 1 | Mon, 02 Jun 2025", 16f, FontStyles.Normal, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineRight);
            dateTxt.enableAutoSizing = true;
            dateTxt.fontSizeMin = 12f;
            dateTxt.fontSizeMax = 16f;
            dateTxt.textWrappingMode = TextWrappingModes.NoWrap;
            dateTxt.rectTransform.anchorMin = new Vector2(0f, 0.56f);
            dateTxt.rectTransform.anchorMax = new Vector2(0.42f, 0.98f);
            dateTxt.rectTransform.offsetMin = Vector2.zero;
            dateTxt.rectTransform.offsetMax = Vector2.zero;

            TMP_Text timeTxt = CreateText("TimeText", rightGo.transform, "6:00 AM", 17f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineRight);
            timeTxt.rectTransform.anchorMin = new Vector2(0.43f, 0.56f);
            timeTxt.rectTransform.anchorMax = new Vector2(0.60f, 0.98f);
            timeTxt.rectTransform.offsetMin = Vector2.zero;
            timeTxt.rectTransform.offsetMax = Vector2.zero;

            Image statusDot = CreateImage("StatusDot", rightGo.transform, InvestorProTheme.WarningAmber, _circleSprite);
            statusDot.rectTransform.anchorMin = new Vector2(0.625f, 0.77f);
            statusDot.rectTransform.anchorMax = new Vector2(0.625f, 0.77f);
            statusDot.rectTransform.sizeDelta = new Vector2(13f, 13f);

            TMP_Text statusTxt = CreateText("StatusText", rightGo.transform, "Pre-Market", 17f, FontStyles.Bold, InvestorProTheme.WarningAmber, TextAlignmentOptions.MidlineLeft);
            statusTxt.enableAutoSizing = true;
            statusTxt.fontSizeMin = 12f;
            statusTxt.fontSizeMax = 17f;
            statusTxt.textWrappingMode = TextWrappingModes.NoWrap;
            statusTxt.rectTransform.anchorMin = new Vector2(0.648f, 0.56f);
            statusTxt.rectTransform.anchorMax = new Vector2(1f, 0.98f);
            statusTxt.rectTransform.offsetMin = Vector2.zero;
            statusTxt.rectTransform.offsetMax = Vector2.zero;

            // Bottom Row: Pause | 1x | 2x | 4x | Skip to 10:00 AM
            GameObject ctrlRow = CreateRect("ControlsRow", rightGo.transform);
            RectTransform ctrlRt = ctrlRow.GetComponent<RectTransform>();
            ctrlRt.anchorMin = new Vector2(0f, 0.04f);
            ctrlRt.anchorMax = new Vector2(1f, 0.48f);
            ctrlRt.offsetMin = Vector2.zero;
            ctrlRt.offsetMax = Vector2.zero;

            var ctrlHlg = ctrlRow.AddComponent<HorizontalLayoutGroup>();
            ctrlHlg.spacing = 8f;
            ctrlHlg.childAlignment = TextAnchor.MiddleRight;
            ctrlHlg.childControlWidth = false;
            ctrlHlg.childControlHeight = false;
            ctrlHlg.childForceExpandWidth = false;
            ctrlHlg.childForceExpandHeight = false;

            Button pauseBtn = CreateCompactButton("PauseBtn", ctrlRow.transform, "Pause", 98f, InvestorProTheme.TabInactive, InvestorProTheme.TextPrimary, 16f, out Image pauseBg, out TMP_Text pauseLbl);
            Button b1x = CreateCompactButton("Speed1xBtn", ctrlRow.transform, "1x", 54f, InvestorProTheme.AccentCyan, InvestorProTheme.TextPrimary, 16f, out Image b1xBg, out _);
            Button b2x = CreateCompactButton("Speed2xBtn", ctrlRow.transform, "2x", 54f, InvestorProTheme.TabInactive, InvestorProTheme.TextPrimary, 16f, out Image b2xBg, out _);
            Button b4x = CreateCompactButton("Speed4xBtn", ctrlRow.transform, "4x", 54f, InvestorProTheme.TabInactive, InvestorProTheme.TextPrimary, 16f, out Image b4xBg, out _);
            Button skipBtn = CreateCompactButton("SkipTo10Btn", ctrlRow.transform, "Skip to 10:00 AM", 188f, InvestorProTheme.AccentCyan, InvestorProTheme.TextPrimary, 15f, out _, out _);
            var skipCg = skipBtn.gameObject.AddComponent<CanvasGroup>();

            so.FindProperty("dateText").objectReferenceValue = dateTxt;
            so.FindProperty("timeText").objectReferenceValue = timeTxt;
            so.FindProperty("statusDot").objectReferenceValue = statusDot;
            so.FindProperty("statusText").objectReferenceValue = statusTxt;
            so.FindProperty("pauseButton").objectReferenceValue = pauseBtn;
            so.FindProperty("pauseBackground").objectReferenceValue = pauseBg;
            so.FindProperty("pauseLabel").objectReferenceValue = pauseLbl;
            so.FindProperty("speed1xButton").objectReferenceValue = b1x;
            so.FindProperty("speed1xBackground").objectReferenceValue = b1xBg;
            so.FindProperty("speed2xButton").objectReferenceValue = b2x;
            so.FindProperty("speed2xBackground").objectReferenceValue = b2xBg;
            so.FindProperty("speed4xButton").objectReferenceValue = b4x;
            so.FindProperty("speed4xBackground").objectReferenceValue = b4xBg;
            so.FindProperty("skipButton").objectReferenceValue = skipBtn;
            so.FindProperty("skipCanvasGroup").objectReferenceValue = skipCg;
            so.ApplyModifiedPropertiesWithoutUndo();

            return view;
        }

        private static MonitorFooterView BuildFooter(Transform parent)
        {
            GameObject footerGo = CreateRect("BottomFooter", parent);
            RectTransform rt = footerGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(0f, 68f);

            Image bg = footerGo.AddComponent<Image>();
            bg.color = InvestorProTheme.BarNavy;

            Image divider = CreateImage("Divider", footerGo.transform, InvestorProTheme.BorderSubtle, null);
            RectTransform divRt = divider.rectTransform;
            divRt.anchorMin = new Vector2(0f, 1f);
            divRt.anchorMax = new Vector2(1f, 1f);
            divRt.pivot = new Vector2(0.5f, 1f);
            divRt.sizeDelta = new Vector2(0f, 2f);

            var view = footerGo.AddComponent<MonitorFooterView>();

            // Cash
            TMP_Text cashLbl = CreateText("CashLabel", footerGo.transform, "Cash:", 18f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            cashLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            cashLbl.rectTransform.anchorMax = new Vector2(0f, 1f);
            cashLbl.rectTransform.pivot = new Vector2(0f, 0.5f);
            cashLbl.rectTransform.anchoredPosition = new Vector2(28f, 0f);
            cashLbl.rectTransform.sizeDelta = new Vector2(64f, 0f);

            TMP_Text cashVal = CreateText("CashValue", footerGo.transform, "$5,000.00", 21f, FontStyles.Bold, InvestorProTheme.WarningAmber, TextAlignmentOptions.MidlineLeft);
            cashVal.rectTransform.anchorMin = new Vector2(0f, 0f);
            cashVal.rectTransform.anchorMax = new Vector2(0f, 1f);
            cashVal.rectTransform.pivot = new Vector2(0f, 0.5f);
            cashVal.rectTransform.anchoredPosition = new Vector2(88f, 0f);
            cashVal.rectTransform.sizeDelta = new Vector2(190f, 0f);

            // Portfolio Value
            TMP_Text pvLbl = CreateText("PortfolioLabel", footerGo.transform, "Portfolio Value:", 18f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            pvLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            pvLbl.rectTransform.anchorMax = new Vector2(0f, 1f);
            pvLbl.rectTransform.pivot = new Vector2(0f, 0.5f);
            pvLbl.rectTransform.anchoredPosition = new Vector2(310f, 0f);
            pvLbl.rectTransform.sizeDelta = new Vector2(145f, 0f);

            TMP_Text pvVal = CreateText("PortfolioValue", footerGo.transform, "$0.00", 21f, FontStyles.Bold, InvestorProTheme.PositiveGreen, TextAlignmentOptions.MidlineLeft);
            pvVal.rectTransform.anchorMin = new Vector2(0f, 0f);
            pvVal.rectTransform.anchorMax = new Vector2(0f, 1f);
            pvVal.rectTransform.pivot = new Vector2(0f, 0.5f);
            pvVal.rectTransform.anchoredPosition = new Vector2(458f, 0f);
            pvVal.rectTransform.sizeDelta = new Vector2(200f, 0f);

            // Day P/L
            TMP_Text dayLbl = CreateText("DayPnLLabel", footerGo.transform, "Day P/L:", 18f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            dayLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            dayLbl.rectTransform.anchorMax = new Vector2(0f, 1f);
            dayLbl.rectTransform.pivot = new Vector2(0f, 0.5f);
            dayLbl.rectTransform.anchoredPosition = new Vector2(690f, 0f);
            dayLbl.rectTransform.sizeDelta = new Vector2(88f, 0f);

            TMP_Text dayVal = CreateText("DayPnLValue", footerGo.transform, "$0.00 (0.00%)", 21f, FontStyles.Bold, InvestorProTheme.NeutralSlate, TextAlignmentOptions.MidlineLeft);
            dayVal.rectTransform.anchorMin = new Vector2(0f, 0f);
            dayVal.rectTransform.anchorMax = new Vector2(0f, 1f);
            dayVal.rectTransform.pivot = new Vector2(0f, 0.5f);
            dayVal.rectTransform.anchoredPosition = new Vector2(780f, 0f);
            dayVal.rectTransform.sizeDelta = new Vector2(360f, 0f);

            // Right: Close / Exit Desk button
            Button exitBtn = CreateCompactButton("ExitDeskBtn", footerGo.transform, "X   Close / Exit Desk", 230f, InvestorProTheme.CardSlateAlt, InvestorProTheme.TextPrimary, 17f, out _, out _);
            RectTransform exitRt = exitBtn.GetComponent<RectTransform>();
            exitRt.anchorMin = new Vector2(1f, 0.5f);
            exitRt.anchorMax = new Vector2(1f, 0.5f);
            exitRt.pivot = new Vector2(1f, 0.5f);
            exitRt.anchoredPosition = new Vector2(-28f, 0f);
            exitRt.sizeDelta = new Vector2(230f, 44f);

            var so = new SerializedObject(view);
            so.FindProperty("cashText").objectReferenceValue = cashVal;
            so.FindProperty("portfolioValueText").objectReferenceValue = pvVal;
            so.FindProperty("dayPnLText").objectReferenceValue = dayVal;
            so.FindProperty("exitDeskButton").objectReferenceValue = exitBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            return view;
        }

        private static CompaniesTabView BuildCompaniesTab(Transform parent)
        {
            GameObject tabGo = CreateRect("CompaniesTab", parent);
            StretchFull(tabGo.GetComponent<RectTransform>());
            var view = tabGo.AddComponent<CompaniesTabView>();

            // Filter Card (Top, height 108px)
            Image filterCard = CreateRoundedImage("FilterBar", tabGo.transform, InvestorProTheme.CardSlate, _cardSprite);
            RectTransform filterRt = filterCard.rectTransform;
            filterRt.anchorMin = new Vector2(0f, 1f);
            filterRt.anchorMax = new Vector2(1f, 1f);
            filterRt.pivot = new Vector2(0.5f, 1f);
            filterRt.sizeDelta = new Vector2(0f, 108f);

            Image filterBorder = CreateRoundedImage("Border", filterCard.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
            StretchFull(filterBorder.rectTransform);
            filterBorder.raycastTarget = false;

            // Search row (top inside filter card)
            TMP_InputField searchInput = CreateSearchInput(filterCard.transform, out Button clearBtn);
            RectTransform searchRt = searchInput.GetComponent<RectTransform>();
            searchRt.anchorMin = new Vector2(0f, 1f);
            searchRt.anchorMax = new Vector2(1f, 1f);
            searchRt.pivot = new Vector2(0f, 1f);
            searchRt.anchoredPosition = new Vector2(16f, -12f);
            searchRt.sizeDelta = new Vector2(-395f, 42f);

            TMP_Text countLabel = CreateText("MatchCount", filterCard.transform, "Showing 50 of 50 companies  (by Market Cap)", 15f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineRight);
            countLabel.rectTransform.anchorMin = new Vector2(1f, 1f);
            countLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            countLabel.rectTransform.pivot = new Vector2(1f, 1f);
            countLabel.rectTransform.anchoredPosition = new Vector2(-18f, -12f);
            countLabel.rectTransform.sizeDelta = new Vector2(360f, 42f);
            countLabel.textWrappingMode = TextWrappingModes.NoWrap;

            // Sector Chips Row (bottom inside filter card: All + 10 sectors)
            GameObject chipsRow = CreateRect("SectorChipsRow", filterCard.transform);
            RectTransform chipsRt = chipsRow.GetComponent<RectTransform>();
            chipsRt.anchorMin = new Vector2(0f, 0f);
            chipsRt.anchorMax = new Vector2(1f, 0f);
            chipsRt.pivot = new Vector2(0.5f, 0f);
            chipsRt.anchoredPosition = new Vector2(0f, 10f);
            chipsRt.sizeDelta = new Vector2(-32f, 38f);

            var chipsHlg = chipsRow.AddComponent<HorizontalLayoutGroup>();
            chipsHlg.spacing = 8f;
            chipsHlg.childControlWidth = true;
            chipsHlg.childControlHeight = true;
            chipsHlg.childForceExpandWidth = true;
            chipsHlg.childForceExpandHeight = true;

            var chipDefs = new List<(int val, string label)> { (-1, "All") };
            foreach (MarketSector s in Enum.GetValues(typeof(MarketSector)))
            {
                string shortName = s == MarketSector.Telecommunications ? "Telecom"
                    : (s == MarketSector.ConsumerGoods ? "Consumer" : s.ToDisplayName());
                chipDefs.Add(((int)s, shortName));
            }

            var so = new SerializedObject(view);
            SerializedProperty chipsProp = so.FindProperty("sectorChips");
            chipsProp.arraySize = chipDefs.Count;

            for (int i = 0; i < chipDefs.Count; i++)
            {
                GameObject chipGo = CreateRect($"Chip_{chipDefs[i].label}", chipsRow.transform);
                Image chipBg = chipGo.AddComponent<Image>();
                chipBg.sprite = _pillSprite;
                chipBg.type = Image.Type.Sliced;
                chipBg.color = i == 0 ? InvestorProTheme.ChipActive : InvestorProTheme.ChipInactive;

                Button chipBtn = chipGo.AddComponent<Button>();
                chipBtn.targetGraphic = chipBg;

                TMP_Text chipLbl = CreateText("Label", chipGo.transform, chipDefs[i].label, 14f, FontStyles.Bold,
                    i == 0 ? InvestorProTheme.TextPrimary : InvestorProTheme.TextMuted, TextAlignmentOptions.Center);
                StretchFull(chipLbl.rectTransform);
                chipLbl.raycastTarget = false;

                SerializedProperty el = chipsProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("sectorValue").intValue = chipDefs[i].val;
                el.FindPropertyRelative("button").objectReferenceValue = chipBtn;
                el.FindPropertyRelative("background").objectReferenceValue = chipBg;
                el.FindPropertyRelative("label").objectReferenceValue = chipLbl;
            }

            // Table Card (fills rest of body)
            Image tableCard = CreateRoundedImage("CompaniesTableCard", tabGo.transform, InvestorProTheme.CardSlate, _cardSprite);
            RectTransform tableRt = tableCard.rectTransform;
            tableRt.anchorMin = Vector2.zero;
            tableRt.anchorMax = Vector2.one;
            tableRt.offsetMin = Vector2.zero;
            tableRt.offsetMax = new Vector2(0f, -120f);

            Image tableBorder = CreateRoundedImage("Border", tableCard.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
            StretchFull(tableBorder.rectTransform);
            tableBorder.raycastTarget = false;

            // Column Header (44px) — sum = 1700px + 8*12=96 + 40 padding = 1836px
            float[] colWidths = { 480f, 95f, 195f, 125f, 130f, 155f, 145f, 155f, 220f };
            string[] colNames = { "Company Name", "Ticker", "Sector", "Risk Tier", "Market Cap", "Live Price", "Day %", "Monthly Div.", "Actions" };
            TextAlignmentOptions[] colAligns =
            {
                TextAlignmentOptions.MidlineLeft,
                TextAlignmentOptions.MidlineLeft,
                TextAlignmentOptions.MidlineLeft,
                TextAlignmentOptions.Center,
                TextAlignmentOptions.Center,
                TextAlignmentOptions.MidlineRight,
                TextAlignmentOptions.MidlineRight,
                TextAlignmentOptions.MidlineRight,
                TextAlignmentOptions.Center
            };

            GameObject colHeader = CreateRect("ColumnHeader", tableCard.transform);
            RectTransform chRt = colHeader.GetComponent<RectTransform>();
            chRt.anchorMin = new Vector2(0f, 1f);
            chRt.anchorMax = new Vector2(1f, 1f);
            chRt.pivot = new Vector2(0.5f, 1f);
            chRt.anchoredPosition = new Vector2(-8f, -4f);
            chRt.sizeDelta = new Vector2(-24f, 44f);
            Image chBg = colHeader.AddComponent<Image>();
            chBg.color = InvestorProTheme.BarNavy;

            var chHlg = colHeader.AddComponent<HorizontalLayoutGroup>();
            chHlg.padding = new RectOffset(20, 20, 0, 0);
            chHlg.spacing = 12f;
            chHlg.childControlWidth = false;
            chHlg.childControlHeight = true;
            chHlg.childForceExpandWidth = false;
            chHlg.childForceExpandHeight = true;

            for (int i = 0; i < colNames.Length; i++)
            {
                TMP_Text hTxt = CreateText($"Col_{colNames[i]}", colHeader.transform, colNames[i], 15f, FontStyles.Bold, InvestorProTheme.TextMuted, colAligns[i]);
                hTxt.rectTransform.sizeDelta = new Vector2(colWidths[i], 44f);
            }

            // ScrollRect
            GameObject scrollGo = CreateRect("CompaniesScrollView", tableCard.transform);
            RectTransform scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.anchorMin = Vector2.zero;
            scrollRt.anchorMax = Vector2.one;
            scrollRt.offsetMin = new Vector2(6f, 8f);
            scrollRt.offsetMax = new Vector2(-6f, -50f);

            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36f;

            // Viewport
            GameObject viewport = CreateRect("Viewport", scrollGo.transform);
            RectTransform vpRt = viewport.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = Vector2.zero;
            vpRt.offsetMax = new Vector2(-18f, 0f);
            viewport.AddComponent<RectMask2D>();
            scroll.viewport = vpRt;

            // Content
            GameObject content = CreateRect("Content", viewport.transform);
            RectTransform contentRt = content.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.sizeDelta = Vector2.zero;

            var vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 2f;
            vlg.padding = new RectOffset(4, 4, 4, 4);
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = content.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = contentRt;

            // Vertical Scrollbar
            GameObject sbGo = CreateRect("Scrollbar Vertical", scrollGo.transform);
            RectTransform sbRt = sbGo.GetComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(1f, 0f);
            sbRt.anchorMax = new Vector2(1f, 1f);
            sbRt.pivot = new Vector2(1f, 0.5f);
            sbRt.sizeDelta = new Vector2(12f, 0f);
            sbRt.anchoredPosition = new Vector2(-2f, 0f);
            Image sbTrack = sbGo.AddComponent<Image>();
            sbTrack.sprite = _pillSprite;
            sbTrack.type = Image.Type.Sliced;
            sbTrack.color = InvestorProTheme.BarNavy;

            var sb = sbGo.AddComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop;

            GameObject handleGo = CreateRect("Handle", sbGo.transform);
            RectTransform hRt = handleGo.GetComponent<RectTransform>();
            StretchFull(hRt);
            Image handleImg = handleGo.AddComponent<Image>();
            handleImg.sprite = _pillSprite;
            handleImg.type = Image.Type.Sliced;
            handleImg.color = InvestorProTheme.BorderSubtle;
            sb.handleRect = hRt;
            sb.targetGraphic = handleImg;
            scroll.verticalScrollbar = sb;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

            // Inactive Row Template
            CompanyRowView rowTemplate = BuildCompanyRowTemplate(content.transform, colWidths);
            rowTemplate.gameObject.SetActive(false);

            so.FindProperty("searchInput").objectReferenceValue = searchInput;
            so.FindProperty("clearSearchButton").objectReferenceValue = clearBtn;
            so.FindProperty("countLabel").objectReferenceValue = countLabel;
            so.FindProperty("rowsContainer").objectReferenceValue = content.transform;
            so.FindProperty("rowTemplate").objectReferenceValue = rowTemplate;
            so.ApplyModifiedPropertiesWithoutUndo();

            return view;
        }

        private static CompanyRowView BuildCompanyRowTemplate(Transform parent, float[] colWidths)
        {
            GameObject rowGo = CreateRect("CompanyRowTemplate", parent);
            RectTransform rowRt = rowGo.GetComponent<RectTransform>();
            rowRt.sizeDelta = new Vector2(0f, 52f);

            Image rowBg = rowGo.AddComponent<Image>();
            rowBg.color = InvestorProTheme.CardRowEven;

            var le = rowGo.AddComponent<LayoutElement>();
            le.preferredHeight = 52f;
            le.minHeight = 52f;

            var hlg = rowGo.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(20, 20, 0, 0);
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            TMP_Text nameTxt = CreateText("Name", rowGo.transform, "Company Name", 18f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            nameTxt.rectTransform.sizeDelta = new Vector2(colWidths[0], 44f);
            nameTxt.textWrappingMode = TextWrappingModes.NoWrap;
            nameTxt.overflowMode = TextOverflowModes.Ellipsis;

            TMP_Text tickerTxt = CreateText("Ticker", rowGo.transform, "TCKR", 17f, FontStyles.Bold, InvestorProTheme.AccentCyanBright, TextAlignmentOptions.MidlineLeft);
            tickerTxt.rectTransform.sizeDelta = new Vector2(colWidths[1], 44f);

            TMP_Text sectorTxt = CreateText("Sector", rowGo.transform, "Technology", 16f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            sectorTxt.rectTransform.sizeDelta = new Vector2(colWidths[2], 44f);

            // Risk Badge cell
            GameObject riskCell = CreateRect("RiskCell", rowGo.transform);
            riskCell.GetComponent<RectTransform>().sizeDelta = new Vector2(colWidths[3], 44f);
            Image riskBadge = CreateRoundedImage("Badge", riskCell.transform, InvestorProTheme.BadgeSafeBg, _pillSprite);
            riskBadge.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            riskBadge.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            riskBadge.rectTransform.sizeDelta = new Vector2(96f, 30f);
            TMP_Text riskTxt = CreateText("Text", riskBadge.transform, "Safe", 15f, FontStyles.Bold, InvestorProTheme.BadgeSafeText, TextAlignmentOptions.Center);
            StretchFull(riskTxt.rectTransform);

            TMP_Text capTxt = CreateText("CapSize", rowGo.transform, "Large Cap", 16f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.Center);
            capTxt.rectTransform.sizeDelta = new Vector2(colWidths[4], 44f);

            TMP_Text priceTxt = CreateText("Price", rowGo.transform, "$100.00", 18f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineRight);
            priceTxt.rectTransform.sizeDelta = new Vector2(colWidths[5], 44f);

            TMP_Text changeTxt = CreateText("DayChange", rowGo.transform, "+0.00%", 17f, FontStyles.Bold, InvestorProTheme.NeutralSlate, TextAlignmentOptions.MidlineRight);
            changeTxt.rectTransform.sizeDelta = new Vector2(colWidths[6], 44f);

            TMP_Text divTxt = CreateText("Dividend", rowGo.transform, "$0.50/mo", 16f, FontStyles.Normal, InvestorProTheme.PositiveGreen, TextAlignmentOptions.MidlineRight);
            divTxt.rectTransform.sizeDelta = new Vector2(colWidths[7], 44f);

            // Action cell with Info + Trade buttons
            GameObject actCell = CreateRect("ActionCell", rowGo.transform);
            actCell.GetComponent<RectTransform>().sizeDelta = new Vector2(colWidths[8], 44f);
            var actHlg = actCell.AddComponent<HorizontalLayoutGroup>();
            actHlg.spacing = 10f;
            actHlg.childAlignment = TextAnchor.MiddleCenter;
            actHlg.childControlWidth = false;
            actHlg.childControlHeight = false;
            actHlg.childForceExpandWidth = false;
            actHlg.childForceExpandHeight = false;

            Button infoBtn = CreateCompactButton("InfoBtn", actCell.transform, "Info", 86f, InvestorProTheme.InfoBtnBg, InvestorProTheme.TextPrimary, 15f, out _, out _);
            infoBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(86f, 34f);

            Button tradeBtn = CreateCompactButton("TradeBtn", actCell.transform, "Trade", 98f, InvestorProTheme.AccentCyan, InvestorProTheme.TextPrimary, 15f, out _, out _);
            tradeBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(98f, 34f);

            var rowView = rowGo.AddComponent<CompanyRowView>();
            var so = new SerializedObject(rowView);
            so.FindProperty("backgroundImage").objectReferenceValue = rowBg;
            so.FindProperty("nameText").objectReferenceValue = nameTxt;
            so.FindProperty("tickerText").objectReferenceValue = tickerTxt;
            so.FindProperty("sectorText").objectReferenceValue = sectorTxt;
            so.FindProperty("riskBadgeImage").objectReferenceValue = riskBadge;
            so.FindProperty("riskBadgeText").objectReferenceValue = riskTxt;
            so.FindProperty("capSizeText").objectReferenceValue = capTxt;
            so.FindProperty("priceText").objectReferenceValue = priceTxt;
            so.FindProperty("changePctText").objectReferenceValue = changeTxt;
            so.FindProperty("dividendText").objectReferenceValue = divTxt;
            so.FindProperty("infoButton").objectReferenceValue = infoBtn;
            so.FindProperty("tradeButton").objectReferenceValue = tradeBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            return rowView;
        }

        private static TradingTabView BuildTradingTab(Transform parent)
        {
            GameObject go = CreateRect("TradingTab", parent);
            StretchFull(go.GetComponent<RectTransform>());
            var view = go.AddComponent<TradingTabView>();

            // 1. Company Header Card (top, 118px)
            Image headerCard = CreateRoundedImage("TradingHeaderCard", go.transform, InvestorProTheme.CardSlate, _cardSprite);
            RectTransform hcRt = headerCard.rectTransform;
            hcRt.anchorMin = new Vector2(0f, 1f);
            hcRt.anchorMax = new Vector2(1f, 1f);
            hcRt.pivot = new Vector2(0.5f, 1f);
            hcRt.sizeDelta = new Vector2(0f, 118f);
            Image hcBorder = CreateRoundedImage("Border", headerCard.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
            StretchFull(hcBorder.rectTransform);
            hcBorder.raycastTarget = false;

            TMP_Text nameTxt = CreateText("CompanyName", headerCard.transform, "Company Name", 34f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            nameTxt.rectTransform.anchorMin = new Vector2(0f, 1f);
            nameTxt.rectTransform.anchorMax = new Vector2(0.58f, 1f);
            nameTxt.rectTransform.pivot = new Vector2(0f, 1f);
            nameTxt.rectTransform.anchoredPosition = new Vector2(28f, -16f);
            nameTxt.rectTransform.sizeDelta = new Vector2(-28f, 44f);
            nameTxt.textWrappingMode = TextWrappingModes.NoWrap;
            nameTxt.overflowMode = TextOverflowModes.Ellipsis;

            TMP_Text tickerSector = CreateText("TickerSector", headerCard.transform, "TCKR | Technology | $1.00T", 18f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            tickerSector.rectTransform.anchorMin = new Vector2(0f, 0f);
            tickerSector.rectTransform.anchorMax = new Vector2(0.58f, 0f);
            tickerSector.rectTransform.pivot = new Vector2(0f, 0f);
            tickerSector.rectTransform.anchoredPosition = new Vector2(28f, 16f);
            tickerSector.rectTransform.sizeDelta = new Vector2(-28f, 34f);

            Image riskBadge = CreateRoundedImage("RiskBadge", headerCard.transform, InvestorProTheme.BadgeSafeBg, _pillSprite);
            riskBadge.rectTransform.anchorMin = new Vector2(0.46f, 0.5f);
            riskBadge.rectTransform.anchorMax = new Vector2(0.46f, 0.5f);
            riskBadge.rectTransform.pivot = new Vector2(0f, 0.5f);
            riskBadge.rectTransform.anchoredPosition = new Vector2(0f, 16f);
            riskBadge.rectTransform.sizeDelta = new Vector2(104f, 32f);
            TMP_Text riskTxt = CreateText("Text", riskBadge.transform, "Safe", 15f, FontStyles.Bold, InvestorProTheme.BadgeSafeText, TextAlignmentOptions.Center);
            StretchFull(riskTxt.rectTransform);

            TMP_Text divBadge = CreateText("DividendBadge", headerCard.transform, "$0.50 / mo div", 16f, FontStyles.Bold, InvestorProTheme.PositiveGreen, TextAlignmentOptions.MidlineLeft);
            divBadge.rectTransform.anchorMin = new Vector2(0.46f, 0.5f);
            divBadge.rectTransform.anchorMax = new Vector2(0.46f, 0.5f);
            divBadge.rectTransform.pivot = new Vector2(0f, 0.5f);
            divBadge.rectTransform.anchoredPosition = new Vector2(118f, 16f);
            divBadge.rectTransform.sizeDelta = new Vector2(180f, 30f);

            TMP_Text livePrice = CreateText("LivePrice", headerCard.transform, "$100.00", 38f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineRight);
            livePrice.rectTransform.anchorMin = new Vector2(1f, 1f);
            livePrice.rectTransform.anchorMax = new Vector2(1f, 1f);
            livePrice.rectTransform.pivot = new Vector2(1f, 1f);
            livePrice.rectTransform.anchoredPosition = new Vector2(-210f, -14f);
            livePrice.rectTransform.sizeDelta = new Vector2(260f, 46f);

            TMP_Text dayChange = CreateText("DayChange", headerCard.transform, "+$0.00 (0.00%)", 19f, FontStyles.Bold, InvestorProTheme.NeutralSlate, TextAlignmentOptions.MidlineRight);
            dayChange.rectTransform.anchorMin = new Vector2(1f, 0f);
            dayChange.rectTransform.anchorMax = new Vector2(1f, 0f);
            dayChange.rectTransform.pivot = new Vector2(1f, 0f);
            dayChange.rectTransform.anchoredPosition = new Vector2(-210f, 16f);
            dayChange.rectTransform.sizeDelta = new Vector2(290f, 34f);

            TMP_Text openPrice = CreateText("OpenPrice", headerCard.transform, "Open: $100.00", 17f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineRight);
            openPrice.rectTransform.anchorMin = new Vector2(1f, 0f);
            openPrice.rectTransform.anchorMax = new Vector2(1f, 0f);
            openPrice.rectTransform.pivot = new Vector2(1f, 0f);
            openPrice.rectTransform.anchoredPosition = new Vector2(-470f, 16f);
            openPrice.rectTransform.sizeDelta = new Vector2(210f, 34f);

            Button infoBtn = CreateCompactButton("CompanyInfoBtn", headerCard.transform, "Company Info", 160f, InvestorProTheme.InfoBtnBg, InvestorProTheme.TextPrimary, 16f, out _, out _);
            RectTransform infoRt = infoBtn.GetComponent<RectTransform>();
            infoRt.anchorMin = new Vector2(1f, 0.5f);
            infoRt.anchorMax = new Vector2(1f, 0.5f);
            infoRt.pivot = new Vector2(1f, 0.5f);
            infoRt.anchoredPosition = new Vector2(-24f, 0f);
            infoRt.sizeDelta = new Vector2(160f, 48f);

            // 2. Your Position Strip (56px below header)
            Image posCard = CreateRoundedImage("PositionStrip", go.transform, InvestorProTheme.BarNavy, _cardSprite);
            RectTransform posRt = posCard.rectTransform;
            posRt.anchorMin = new Vector2(0f, 1f);
            posRt.anchorMax = new Vector2(1f, 1f);
            posRt.pivot = new Vector2(0.5f, 1f);
            posRt.anchoredPosition = new Vector2(0f, -128f);
            posRt.sizeDelta = new Vector2(0f, 56f);
            Image posBorder = CreateRoundedImage("Border", posCard.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
            StretchFull(posBorder.rectTransform);
            posBorder.raycastTarget = false;

            TMP_Text posLabel = CreateText("PosTitle", posCard.transform, "YOUR POSITION", 14f, FontStyles.Bold, InvestorProTheme.TextSubtle, TextAlignmentOptions.MidlineLeft);
            posLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            posLabel.rectTransform.anchorMax = new Vector2(0f, 1f);
            posLabel.rectTransform.pivot = new Vector2(0f, 0.5f);
            posLabel.rectTransform.anchoredPosition = new Vector2(28f, 0f);
            posLabel.rectTransform.sizeDelta = new Vector2(160f, 0f);

            GameObject posEmpty = CreateRect("PositionEmpty", posCard.transform);
            StretchFull(posEmpty.GetComponent<RectTransform>());
            posEmpty.GetComponent<RectTransform>().offsetMin = new Vector2(200f, 0f);
            TMP_Text posEmptyTxt = CreateText("Text", posEmpty.transform, "No shares owned  -  Use Buy Shares below during market hours (10:00 AM - 4:00 PM).", 17f, FontStyles.Italic, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            StretchFull(posEmptyTxt.rectTransform);

            GameObject posActive = CreateRect("PositionActive", posCard.transform);
            StretchFull(posActive.GetComponent<RectTransform>());
            posActive.GetComponent<RectTransform>().offsetMin = new Vector2(200f, 0f);
            var posHlg = posActive.AddComponent<HorizontalLayoutGroup>();
            posHlg.spacing = 28f;
            posHlg.childAlignment = TextAnchor.MiddleLeft;
            posHlg.childControlWidth = false;
            posHlg.childControlHeight = true;
            posHlg.childForceExpandWidth = false;

            TMP_Text posShares = CreateInlineKpi("Shares", posActive.transform, "Shares:", "0", 160f, InvestorProTheme.TextPrimary);
            TMP_Text posAvg = CreateInlineKpi("AvgCost", posActive.transform, "Avg Cost:", "$0.00", 220f, InvestorProTheme.TextPrimary);
            TMP_Text posMktVal = CreateInlineKpi("MarketVal", posActive.transform, "Value:", "$0.00", 230f, InvestorProTheme.TextPrimary);
            TMP_Text posPnl = CreateInlineKpi("UnrealizedPnL", posActive.transform, "P/L:", "$0.00 (0.00%)", 320f, InvestorProTheme.NeutralSlate);
            TMP_Text posSl = CreateInlineKpi("StopLoss", posActive.transform, "SL:", "None", 190f, InvestorProTheme.TextMuted);
            Button editSlBtn = CreateCompactButton("EditStopLossBtn", posActive.transform, "Set SL", 104f, InvestorProTheme.InfoBtnBg, InvestorProTheme.AccentCyanBright, 15f, out _, out TMP_Text editSlLbl);
            editSlBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(104f, 34f);
            posActive.SetActive(false);

            // 3. Intraday Chart Card (stretches between position strip & bottom action bar)
            Image chartCard = CreateRoundedImage("IntradayChartCard", go.transform, InvestorProTheme.CardSlate, _cardSprite);
            RectTransform ccRt = chartCard.rectTransform;
            ccRt.anchorMin = Vector2.zero;
            ccRt.anchorMax = Vector2.one;
            ccRt.offsetMin = new Vector2(0f, 88f);
            ccRt.offsetMax = new Vector2(0f, -196f);
            Image ccBorder = CreateRoundedImage("Border", chartCard.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
            StretchFull(ccBorder.rectTransform);
            ccBorder.raycastTarget = false;

            TMP_Text chartTitle = CreateText("ChartTitle", chartCard.transform, "Intraday Price Chart  (10:00 AM - 4:00 PM)", 18f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            chartTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            chartTitle.rectTransform.anchorMax = new Vector2(0.55f, 1f);
            chartTitle.rectTransform.pivot = new Vector2(0f, 1f);
            chartTitle.rectTransform.anchoredPosition = new Vector2(28f, -14f);
            chartTitle.rectTransform.sizeDelta = new Vector2(0f, 32f);

            TMP_Text chartRef = CreateText("ChartRefLabel", chartCard.transform, "Ref (Open): $100.00", 16f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineRight);
            chartRef.rectTransform.anchorMin = new Vector2(0.55f, 1f);
            chartRef.rectTransform.anchorMax = new Vector2(1f, 1f);
            chartRef.rectTransform.pivot = new Vector2(1f, 1f);
            chartRef.rectTransform.anchoredPosition = new Vector2(-28f, -14f);
            chartRef.rectTransform.sizeDelta = new Vector2(0f, 32f);

            DynamicLineGraph intradayGraph = BuildChartSurface(chartCard.transform, isIntraday: true, topInset: 62f, bottomInset: 44f);

            // 4. Bottom Action Bar (76px)
            Image actionBar = CreateRoundedImage("TradingActionBar", go.transform, InvestorProTheme.CardSlate, _cardSprite);
            RectTransform abRt = actionBar.rectTransform;
            abRt.anchorMin = new Vector2(0f, 0f);
            abRt.anchorMax = new Vector2(1f, 0f);
            abRt.pivot = new Vector2(0.5f, 0f);
            abRt.sizeDelta = new Vector2(0f, 76f);
            Image abBorder = CreateRoundedImage("Border", actionBar.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
            StretchFull(abBorder.rectTransform);
            abBorder.raycastTarget = false;

            TMP_Text mktHint = CreateText("MarketStatusHint", actionBar.transform, "Market Opens at 10:00 AM", 19f, FontStyles.Bold, InvestorProTheme.WarningAmber, TextAlignmentOptions.MidlineLeft);
            mktHint.rectTransform.anchorMin = new Vector2(0f, 0f);
            mktHint.rectTransform.anchorMax = new Vector2(0.60f, 1f);
            mktHint.rectTransform.offsetMin = new Vector2(28f, 0f);
            mktHint.rectTransform.offsetMax = Vector2.zero;

            Button buyBtn = CreateCompactButton("BuySharesBtn", actionBar.transform, "Buy Shares", 230f, InvestorProTheme.BuyGreenBg, InvestorProTheme.TextPrimary, 20f, out _, out _);
            RectTransform buyRt = buyBtn.GetComponent<RectTransform>();
            buyRt.anchorMin = new Vector2(1f, 0.5f);
            buyRt.anchorMax = new Vector2(1f, 0.5f);
            buyRt.pivot = new Vector2(1f, 0.5f);
            buyRt.anchoredPosition = new Vector2(-274f, 0f);
            buyRt.sizeDelta = new Vector2(230f, 50f);
            var buyCg = buyBtn.gameObject.AddComponent<CanvasGroup>();

            Button sellBtn = CreateCompactButton("SellSharesBtn", actionBar.transform, "Sell Shares", 230f, InvestorProTheme.SellRedBg, InvestorProTheme.TextPrimary, 20f, out _, out _);
            RectTransform sellRt = sellBtn.GetComponent<RectTransform>();
            sellRt.anchorMin = new Vector2(1f, 0.5f);
            sellRt.anchorMax = new Vector2(1f, 0.5f);
            sellRt.pivot = new Vector2(1f, 0.5f);
            sellRt.anchoredPosition = new Vector2(-28f, 0f);
            sellRt.sizeDelta = new Vector2(230f, 50f);
            var sellCg = sellBtn.gameObject.AddComponent<CanvasGroup>();

            var so = new SerializedObject(view);
            so.FindProperty("companyNameText").objectReferenceValue = nameTxt;
            so.FindProperty("tickerSectorText").objectReferenceValue = tickerSector;
            so.FindProperty("riskBadgeImage").objectReferenceValue = riskBadge;
            so.FindProperty("riskBadgeText").objectReferenceValue = riskTxt;
            so.FindProperty("dividendBadgeText").objectReferenceValue = divBadge;
            so.FindProperty("livePriceText").objectReferenceValue = livePrice;
            so.FindProperty("openPriceText").objectReferenceValue = openPrice;
            so.FindProperty("dayChangeText").objectReferenceValue = dayChange;
            so.FindProperty("companyInfoButton").objectReferenceValue = infoBtn;
            so.FindProperty("positionEmptyState").objectReferenceValue = posEmpty;
            so.FindProperty("positionActiveState").objectReferenceValue = posActive;
            so.FindProperty("posSharesText").objectReferenceValue = posShares;
            so.FindProperty("posAvgCostText").objectReferenceValue = posAvg;
            so.FindProperty("posMarketValueText").objectReferenceValue = posMktVal;
            so.FindProperty("posUnrealizedPnLText").objectReferenceValue = posPnl;
            so.FindProperty("posStopLossText").objectReferenceValue = posSl;
            so.FindProperty("editStopLossButton").objectReferenceValue = editSlBtn;
            so.FindProperty("editStopLossLabel").objectReferenceValue = editSlLbl;
            so.FindProperty("chartRefLabel").objectReferenceValue = chartRef;
            so.FindProperty("intradayGraph").objectReferenceValue = intradayGraph;
            so.FindProperty("marketStatusHintText").objectReferenceValue = mktHint;
            so.FindProperty("buyButton").objectReferenceValue = buyBtn;
            so.FindProperty("buyCanvasGroup").objectReferenceValue = buyCg;
            so.FindProperty("sellButton").objectReferenceValue = sellBtn;
            so.FindProperty("sellCanvasGroup").objectReferenceValue = sellCg;
            so.ApplyModifiedPropertiesWithoutUndo();

            return view;
        }

        private static PortfolioTabView BuildPortfolioTab(Transform parent)
        {
            GameObject go = CreateRect("PortfolioTab", parent);
            StretchFull(go.GetComponent<RectTransform>());
            var view = go.AddComponent<PortfolioTabView>();

            // Top KPI Strip (5 cards, 108px height)
            GameObject kpiStrip = CreateRect("KpiStrip", go.transform);
            RectTransform ksRt = kpiStrip.GetComponent<RectTransform>();
            ksRt.anchorMin = new Vector2(0f, 1f);
            ksRt.anchorMax = new Vector2(1f, 1f);
            ksRt.pivot = new Vector2(0.5f, 1f);
            ksRt.sizeDelta = new Vector2(0f, 106f);
            var kpiHlg = kpiStrip.AddComponent<HorizontalLayoutGroup>();
            kpiHlg.spacing = 16f;
            kpiHlg.childControlWidth = true;
            kpiHlg.childControlHeight = true;
            kpiHlg.childForceExpandWidth = true;
            kpiHlg.childForceExpandHeight = true;

            TMP_Text cashKpi = CreateKpiCard("CashCard", kpiStrip.transform, "AVAILABLE CASH", "$5,000.00", InvestorProTheme.WarningAmber);
            TMP_Text investedKpi = CreateKpiCard("InvestedCard", kpiStrip.transform, "TOTAL INVESTED", "$0.00", InvestorProTheme.TextPrimary);
            TMP_Text pvKpi = CreateKpiCard("PortfolioValCard", kpiStrip.transform, "PORTFOLIO VALUE", "$0.00", InvestorProTheme.AccentCyanBright);
            TMP_Text pnlKpi = CreateKpiCard("UnrealizedCard", kpiStrip.transform, "UNREALIZED P/L", "$0.00 (0.00%)", InvestorProTheme.NeutralSlate);
            TMP_Text divKpi = CreateKpiCard("EstDivCard", kpiStrip.transform, "EST. MONTHLY DIVIDENDS", "$0.00/mo", InvestorProTheme.TextSubtle);

            // Table Card
            Image tableCard = CreateRoundedImage("HoldingsTableCard", go.transform, InvestorProTheme.CardSlate, _cardSprite);
            RectTransform tRt = tableCard.rectTransform;
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = Vector2.zero;
            tRt.offsetMax = new Vector2(0f, -122f);
            Image tBorder = CreateRoundedImage("Border", tableCard.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
            StretchFull(tBorder.rectTransform);
            tBorder.raycastTarget = false;

            float[] colWidths = { 360f, 110f, 80f, 125f, 125f, 145f, 255f, 120f, 340f }; // sum = 1660 + 8*12 + 40 = 1796
            string[] colNames = { "Company & Ticker", "Risk Tier", "Shares", "Avg Cost", "Live Price", "Market Value", "Unrealized P/L", "Stop Loss", "Actions" };
            TextAlignmentOptions[] colAligns =
            {
                TextAlignmentOptions.MidlineLeft,
                TextAlignmentOptions.Center,
                TextAlignmentOptions.MidlineRight,
                TextAlignmentOptions.MidlineRight,
                TextAlignmentOptions.MidlineRight,
                TextAlignmentOptions.MidlineRight,
                TextAlignmentOptions.MidlineRight,
                TextAlignmentOptions.MidlineRight,
                TextAlignmentOptions.Center
            };

            GameObject colHeader = CreateRect("ColumnHeader", tableCard.transform);
            RectTransform chRt = colHeader.GetComponent<RectTransform>();
            chRt.anchorMin = new Vector2(0f, 1f);
            chRt.anchorMax = new Vector2(1f, 1f);
            chRt.pivot = new Vector2(0.5f, 1f);
            chRt.anchoredPosition = new Vector2(-8f, -4f);
            chRt.sizeDelta = new Vector2(-24f, 44f);
            colHeader.AddComponent<Image>().color = InvestorProTheme.BarNavy;
            var chHlg = colHeader.AddComponent<HorizontalLayoutGroup>();
            chHlg.padding = new RectOffset(20, 20, 0, 0);
            chHlg.spacing = 12f;
            chHlg.childControlWidth = false;
            chHlg.childControlHeight = true;
            chHlg.childForceExpandWidth = false;
            chHlg.childForceExpandHeight = true;
            for (int i = 0; i < colNames.Length; i++)
            {
                TMP_Text hTxt = CreateText($"Col_{colNames[i]}", colHeader.transform, colNames[i], 15f, FontStyles.Bold, InvestorProTheme.TextMuted, colAligns[i]);
                hTxt.rectTransform.sizeDelta = new Vector2(colWidths[i], 44f);
            }

            // ScrollRect
            GameObject scrollGo = CreateRect("HoldingsScrollView", tableCard.transform);
            RectTransform scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.anchorMin = Vector2.zero;
            scrollRt.anchorMax = Vector2.one;
            scrollRt.offsetMin = new Vector2(6f, 8f);
            scrollRt.offsetMax = new Vector2(-6f, -50f);
            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36f;

            GameObject viewport = CreateRect("Viewport", scrollGo.transform);
            RectTransform vpRt = viewport.GetComponent<RectTransform>();
            StretchFull(vpRt);
            vpRt.offsetMax = new Vector2(-18f, 0f);
            viewport.AddComponent<RectMask2D>();
            scroll.viewport = vpRt;

            GameObject content = CreateRect("Content", viewport.transform);
            RectTransform cRt = content.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.sizeDelta = Vector2.zero;
            var vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 2f;
            vlg.padding = new RectOffset(4, 4, 4, 4);
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = cRt;

            HoldingRowView rowTpl = BuildHoldingRowTemplate(content.transform, colWidths);
            rowTpl.gameObject.SetActive(false);

            // Empty State Panel (shown when 0 holdings)
            Image emptyCard = CreateRoundedImage("EmptyStatePanel", go.transform, InvestorProTheme.CardSlate, _cardSprite);
            RectTransform eRt = emptyCard.rectTransform;
            eRt.anchorMin = Vector2.zero;
            eRt.anchorMax = Vector2.one;
            eRt.offsetMin = Vector2.zero;
            eRt.offsetMax = new Vector2(0f, -122f);
            Image eBorder = CreateRoundedImage("Border", emptyCard.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
            StretchFull(eBorder.rectTransform);
            eBorder.raycastTarget = false;

            TMP_Text eTitle = CreateText("Title", emptyCard.transform, "Your Portfolio is Empty", 34f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.Center);
            eTitle.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            eTitle.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            eTitle.rectTransform.anchoredPosition = new Vector2(0f, 48f);
            eTitle.rectTransform.sizeDelta = new Vector2(-100f, 48f);

            TMP_Text eSub = CreateText("Subtitle", emptyCard.transform, "You don't own any shares yet. Browse the 50 companies in the market to start building your portfolio.", 20f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.Center);
            eSub.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            eSub.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            eSub.rectTransform.anchoredPosition = new Vector2(0f, -6f);
            eSub.rectTransform.sizeDelta = new Vector2(-200f, 56f);

            Button browseBtn = CreateCompactButton("BrowseCompaniesBtn", emptyCard.transform, "Browse Companies", 240f, InvestorProTheme.AccentCyan, InvestorProTheme.TextPrimary, 19f, out _, out _);
            RectTransform bRt = browseBtn.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0.5f, 0.5f);
            bRt.anchorMax = new Vector2(0.5f, 0.5f);
            bRt.anchoredPosition = new Vector2(0f, -76f);
            bRt.sizeDelta = new Vector2(240f, 48f);

            var so = new SerializedObject(view);
            so.FindProperty("cashKpiText").objectReferenceValue = cashKpi;
            so.FindProperty("investedKpiText").objectReferenceValue = investedKpi;
            so.FindProperty("portfolioValueKpiText").objectReferenceValue = pvKpi;
            so.FindProperty("unrealizedPnLKpiText").objectReferenceValue = pnlKpi;
            so.FindProperty("estDividendsKpiText").objectReferenceValue = divKpi;
            so.FindProperty("tableContainer").objectReferenceValue = tableCard.gameObject;
            so.FindProperty("rowsContainer").objectReferenceValue = content.transform;
            so.FindProperty("rowTemplate").objectReferenceValue = rowTpl;
            so.FindProperty("emptyStatePanel").objectReferenceValue = emptyCard.gameObject;
            so.FindProperty("browseCompaniesButton").objectReferenceValue = browseBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            return view;
        }

        private static HoldingRowView BuildHoldingRowTemplate(Transform parent, float[] colWidths)
        {
            GameObject rowGo = CreateRect("HoldingRowTemplate", parent);
            Image rowBg = rowGo.AddComponent<Image>();
            rowBg.color = InvestorProTheme.CardRowEven;
            var le = rowGo.AddComponent<LayoutElement>();
            le.preferredHeight = 56f;
            le.minHeight = 56f;

            var hlg = rowGo.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(20, 20, 0, 0);
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            TMP_Text nameTicker = CreateText("NameTicker", rowGo.transform, "Company (TCKR)", 18f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            nameTicker.rectTransform.sizeDelta = new Vector2(colWidths[0], 46f);
            nameTicker.richText = true;
            nameTicker.textWrappingMode = TextWrappingModes.NoWrap;
            nameTicker.overflowMode = TextOverflowModes.Ellipsis;

            GameObject riskCell = CreateRect("RiskCell", rowGo.transform);
            riskCell.GetComponent<RectTransform>().sizeDelta = new Vector2(colWidths[1], 46f);
            Image riskBadge = CreateRoundedImage("Badge", riskCell.transform, InvestorProTheme.BadgeSafeBg, _pillSprite);
            riskBadge.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            riskBadge.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            riskBadge.rectTransform.sizeDelta = new Vector2(96f, 30f);
            TMP_Text riskTxt = CreateText("Text", riskBadge.transform, "Safe", 15f, FontStyles.Bold, InvestorProTheme.BadgeSafeText, TextAlignmentOptions.Center);
            StretchFull(riskTxt.rectTransform);

            TMP_Text shares = CreateText("Shares", rowGo.transform, "0", 18f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineRight);
            shares.rectTransform.sizeDelta = new Vector2(colWidths[2], 46f);

            TMP_Text avgCost = CreateText("AvgCost", rowGo.transform, "$0.00", 17f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineRight);
            avgCost.rectTransform.sizeDelta = new Vector2(colWidths[3], 46f);

            TMP_Text livePx = CreateText("LivePrice", rowGo.transform, "$0.00", 18f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineRight);
            livePx.rectTransform.sizeDelta = new Vector2(colWidths[4], 46f);

            TMP_Text mktVal = CreateText("MarketValue", rowGo.transform, "$0.00", 18f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineRight);
            mktVal.rectTransform.sizeDelta = new Vector2(colWidths[5], 46f);

            TMP_Text pnl = CreateText("UnrealizedPnL", rowGo.transform, "$0.00 (0.00%)", 17f, FontStyles.Bold, InvestorProTheme.NeutralSlate, TextAlignmentOptions.MidlineRight);
            pnl.rectTransform.sizeDelta = new Vector2(colWidths[6], 46f);

            TMP_Text slTxt = CreateText("StopLoss", rowGo.transform, "-", 16f, FontStyles.Bold, InvestorProTheme.TextSubtle, TextAlignmentOptions.MidlineRight);
            slTxt.rectTransform.sizeDelta = new Vector2(colWidths[7], 46f);

            GameObject actCell = CreateRect("ActionCell", rowGo.transform);
            actCell.GetComponent<RectTransform>().sizeDelta = new Vector2(colWidths[8], 46f);
            var actHlg = actCell.AddComponent<HorizontalLayoutGroup>();
            actHlg.spacing = 8f;
            actHlg.childAlignment = TextAnchor.MiddleCenter;
            actHlg.childControlWidth = false;
            actHlg.childControlHeight = false;

            Button slBtn = CreateCompactButton("StopLossBtn", actCell.transform, "SL", 72f, InvestorProTheme.InfoBtnBg, InvestorProTheme.AccentCyanBright, 15f, out _, out _);
            slBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(72f, 34f);

            Button tradeBtn = CreateCompactButton("TradeBtn", actCell.transform, "Trade", 88f, InvestorProTheme.AccentCyan, InvestorProTheme.TextPrimary, 15f, out _, out _);
            tradeBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(88f, 34f);

            Button sellBtn = CreateCompactButton("SellBtn", actCell.transform, "Sell", 82f, InvestorProTheme.SellRedBg, InvestorProTheme.TextPrimary, 15f, out _, out _);
            sellBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(82f, 34f);
            var sellCg = sellBtn.gameObject.AddComponent<CanvasGroup>();

            var rowView = rowGo.AddComponent<HoldingRowView>();
            var so = new SerializedObject(rowView);
            so.FindProperty("backgroundImage").objectReferenceValue = rowBg;
            so.FindProperty("nameTickerText").objectReferenceValue = nameTicker;
            so.FindProperty("riskBadgeImage").objectReferenceValue = riskBadge;
            so.FindProperty("riskBadgeText").objectReferenceValue = riskTxt;
            so.FindProperty("sharesText").objectReferenceValue = shares;
            so.FindProperty("avgCostText").objectReferenceValue = avgCost;
            so.FindProperty("livePriceText").objectReferenceValue = livePx;
            so.FindProperty("marketValueText").objectReferenceValue = mktVal;
            so.FindProperty("unrealizedPnLText").objectReferenceValue = pnl;
            so.FindProperty("stopLossText").objectReferenceValue = slTxt;
            so.FindProperty("stopLossButton").objectReferenceValue = slBtn;
            so.FindProperty("tradeButton").objectReferenceValue = tradeBtn;
            so.FindProperty("sellButton").objectReferenceValue = sellBtn;
            so.FindProperty("sellCanvasGroup").objectReferenceValue = sellCg;
            so.ApplyModifiedPropertiesWithoutUndo();

            return rowView;
        }

        private static CompanyInfoModalView BuildCompanyInfoModal(Transform parent)
        {
            GameObject modalGo = CreateRect("CompanyInfoModal", parent);
            StretchFull(modalGo.GetComponent<RectTransform>());
            var view = modalGo.AddComponent<CompanyInfoModalView>();

            // Dim Backdrop (clickable to close)
            Image backdrop = modalGo.AddComponent<Image>();
            backdrop.color = InvestorProTheme.ModalBackdrop;
            Button backdropBtn = modalGo.AddComponent<Button>();
            backdropBtn.targetGraphic = backdrop;
            backdropBtn.transition = Selectable.Transition.None;

            // Modal Card (1320 x 820)
            Image card = CreateRoundedImage("Card", modalGo.transform, InvestorProTheme.CardSlate, _cardSprite);
            RectTransform cRt = card.rectTransform;
            cRt.anchorMin = new Vector2(0.5f, 0.5f);
            cRt.anchorMax = new Vector2(0.5f, 0.5f);
            cRt.sizeDelta = new Vector2(1320f, 820f);
            Image cBorder = CreateRoundedImage("Border", card.transform, InvestorProTheme.AccentCyanBright, _borderedCardSprite);
            StretchFull(cBorder.rectTransform);
            cBorder.raycastTarget = false;

            // Header
            TMP_Text nameTxt = CreateText("CompanyName", card.transform, "Company Name", 34f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            nameTxt.rectTransform.anchorMin = new Vector2(0f, 1f);
            nameTxt.rectTransform.anchorMax = new Vector2(0.75f, 1f);
            nameTxt.rectTransform.pivot = new Vector2(0f, 1f);
            nameTxt.rectTransform.anchoredPosition = new Vector2(36f, -24f);
            nameTxt.rectTransform.sizeDelta = new Vector2(0f, 44f);

            TMP_Text tickerSector = CreateText("TickerSector", card.transform, "TCKR | Sector", 18f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            tickerSector.rectTransform.anchorMin = new Vector2(0f, 1f);
            tickerSector.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            tickerSector.rectTransform.pivot = new Vector2(0f, 1f);
            tickerSector.rectTransform.anchoredPosition = new Vector2(36f, -72f);
            tickerSector.rectTransform.sizeDelta = new Vector2(0f, 28f);

            Image riskBadge = CreateRoundedImage("RiskBadge", card.transform, InvestorProTheme.BadgeSafeBg, _pillSprite);
            riskBadge.rectTransform.anchorMin = new Vector2(0f, 1f);
            riskBadge.rectTransform.anchorMax = new Vector2(0f, 1f);
            riskBadge.rectTransform.pivot = new Vector2(0f, 1f);
            riskBadge.rectTransform.anchoredPosition = new Vector2(36f, -108f);
            riskBadge.rectTransform.sizeDelta = new Vector2(106f, 30f);
            TMP_Text riskTxt = CreateText("Text", riskBadge.transform, "Safe", 15f, FontStyles.Bold, InvestorProTheme.BadgeSafeText, TextAlignmentOptions.Center);
            StretchFull(riskTxt.rectTransform);

            Button closeBtn = CreateCompactButton("CloseBtn", card.transform, "X", 44f, InvestorProTheme.BarNavy, InvestorProTheme.TextMuted, 20f, out _, out _);
            RectTransform clRt = closeBtn.GetComponent<RectTransform>();
            clRt.anchorMin = new Vector2(1f, 1f);
            clRt.anchorMax = new Vector2(1f, 1f);
            clRt.pivot = new Vector2(1f, 1f);
            clRt.anchoredPosition = new Vector2(-24f, -24f);
            clRt.sizeDelta = new Vector2(44f, 44f);

            // Description
            TMP_Text descTxt = CreateText("Description", card.transform, "Business description.", 19f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.TopLeft);
            descTxt.rectTransform.anchorMin = new Vector2(0f, 1f);
            descTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            descTxt.rectTransform.pivot = new Vector2(0.5f, 1f);
            descTxt.rectTransform.anchoredPosition = new Vector2(0f, -150f);
            descTxt.rectTransform.sizeDelta = new Vector2(-72f, 64f);
            descTxt.lineSpacing = 6f;

            // Profile KPI Tiles (6 cards)
            GameObject kpis = CreateRect("ProfileKpis", card.transform);
            RectTransform kRt = kpis.GetComponent<RectTransform>();
            kRt.anchorMin = new Vector2(0f, 1f);
            kRt.anchorMax = new Vector2(1f, 1f);
            kRt.pivot = new Vector2(0.5f, 1f);
            kRt.anchoredPosition = new Vector2(0f, -222f);
            kRt.sizeDelta = new Vector2(-72f, 92f);
            var kh = kpis.AddComponent<HorizontalLayoutGroup>();
            kh.spacing = 12f;
            kh.childControlWidth = true;
            kh.childControlHeight = true;
            kh.childForceExpandWidth = true;
            kh.childForceExpandHeight = true;

            TMP_Text mktCapVal = CreateKpiCard("MarketCapCard", kpis.transform, "MARKET CAP", "$2.85T", InvestorProTheme.TextPrimary);
            TMP_Text mktCapSize = CreateKpiCard("CapSizeCard", kpis.transform, "CAP SIZE", "Large Cap", InvestorProTheme.AccentCyanBright);
            TMP_Text divVal = CreateKpiCard("DividendCard", kpis.transform, "MONTHLY DIVIDEND", "$1.42/sh", InvestorProTheme.PositiveGreen);
            divVal.enableAutoSizing = true;
            divVal.fontSizeMin = 12f;
            divVal.fontSizeMax = 20f;
            divVal.overflowMode = TextOverflowModes.Overflow;
            TMP_Text livePxCard = CreateKpiCard("LivePriceCard", kpis.transform, "LIVE PRICE", "$284.50", InvestorProTheme.TextPrimary);
            TMP_Text trend30Card = CreateKpiCard("Trend30DCard", kpis.transform, "30D TREND", "+0.00%", InvestorProTheme.PositiveGreen);
            TMP_Text range60Card = CreateKpiCard("Range60DCard", kpis.transform, "60D RANGE", "$0.00 - $0.00", InvestorProTheme.TextPrimary);
            range60Card.enableAutoSizing = true;
            range60Card.fontSizeMin = 12f;
            range60Card.fontSizeMax = 20f;
            range60Card.overflowMode = TextOverflowModes.Overflow;

            TMP_Text dayChange = CreateText("DayChange", card.transform, "Today: +$0.00 (0.00%)", 18f, FontStyles.Bold, InvestorProTheme.NeutralSlate, TextAlignmentOptions.MidlineRight);
            dayChange.rectTransform.anchorMin = new Vector2(1f, 1f);
            dayChange.rectTransform.anchorMax = new Vector2(1f, 1f);
            dayChange.rectTransform.pivot = new Vector2(1f, 1f);
            dayChange.rectTransform.anchoredPosition = new Vector2(-88f, -72f);
            dayChange.rectTransform.sizeDelta = new Vector2(360f, 32f);

            // Lifetime Chart Container (left 66%)
            Image chartCard = CreateRoundedImage("LifetimeChartCard", card.transform, InvestorProTheme.BarNavy, _cardSprite);
            RectTransform lccRt = chartCard.rectTransform;
            lccRt.anchorMin = new Vector2(0f, 0f);
            lccRt.anchorMax = new Vector2(1f, 1f);
            lccRt.offsetMin = new Vector2(36f, 84f);
            lccRt.offsetMax = new Vector2(-436f, -330f);

            TMP_Text lcTitle = CreateText("ChartTitle", chartCard.transform, "Lifetime Daily Closing Price Chart (60D+)", 17f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            lcTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            lcTitle.rectTransform.anchorMax = new Vector2(0.6f, 1f);
            lcTitle.rectTransform.pivot = new Vector2(0f, 1f);
            lcTitle.rectTransform.anchoredPosition = new Vector2(22f, -12f);
            lcTitle.rectTransform.sizeDelta = new Vector2(0f, 28f);

            TMP_Text lcRef = CreateText("ChartRefLabel", chartCard.transform, "Ref (60D Start): $100.00", 15f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineRight);
            lcRef.rectTransform.anchorMin = new Vector2(0.6f, 1f);
            lcRef.rectTransform.anchorMax = new Vector2(1f, 1f);
            lcRef.rectTransform.pivot = new Vector2(1f, 1f);
            lcRef.rectTransform.anchoredPosition = new Vector2(-22f, -12f);
            lcRef.rectTransform.sizeDelta = new Vector2(0f, 28f);

            DynamicLineGraph lifetimeGraph = BuildChartSurface(chartCard.transform, isIntraday: false, topInset: 54f, bottomInset: 40f);

            // Historical Events Card (right 34%)
            Image historyCard = CreateRoundedImage("HistoricalBlurbsCard", card.transform, InvestorProTheme.BarNavy, _cardSprite);
            RectTransform hcRt = historyCard.rectTransform;
            hcRt.anchorMin = new Vector2(1f, 0f);
            hcRt.anchorMax = new Vector2(1f, 1f);
            hcRt.offsetMin = new Vector2(-420f, 84f);
            hcRt.offsetMax = new Vector2(-36f, -330f);

            TMP_Text hcTitle = CreateText("HistoryTitle", historyCard.transform, "RECENT 60D CATALYSTS", 15f, FontStyles.Bold, InvestorProTheme.AccentCyanBright, TextAlignmentOptions.MidlineLeft);
            hcTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            hcTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            hcTitle.rectTransform.pivot = new Vector2(0f, 1f);
            hcTitle.rectTransform.anchoredPosition = new Vector2(20f, -14f);
            hcTitle.rectTransform.sizeDelta = new Vector2(-40f, 28f);

            Image hcDiv = CreateImage("HistoryDivider", historyCard.transform, InvestorProTheme.BorderSubtle, null);
            hcDiv.rectTransform.anchorMin = new Vector2(0f, 1f);
            hcDiv.rectTransform.anchorMax = new Vector2(1f, 1f);
            hcDiv.rectTransform.pivot = new Vector2(0.5f, 1f);
            hcDiv.rectTransform.anchoredPosition = new Vector2(0f, -48f);
            hcDiv.rectTransform.sizeDelta = new Vector2(-40f, 1.5f);

            TMP_Text blurbsTxt = CreateText("HistoricalBlurbs", historyCard.transform, "- Apr 12: Enterprise contract renewals (+4.2%)", 16f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.TopLeft);
            blurbsTxt.rectTransform.anchorMin = new Vector2(0f, 0f);
            blurbsTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            blurbsTxt.rectTransform.offsetMin = new Vector2(20f, 18f);
            blurbsTxt.rectTransform.offsetMax = new Vector2(-20f, -62f);
            blurbsTxt.textWrappingMode = TextWrappingModes.Normal;
            blurbsTxt.lineSpacing = 10f;

            // Bottom Footer Buttons
            TMP_Text liveNote = CreateText("LiveNote", card.transform, "Market simulation continues running while this window is open.", 15f, FontStyles.Italic, InvestorProTheme.TextSubtle, TextAlignmentOptions.MidlineLeft);
            liveNote.rectTransform.anchorMin = new Vector2(0f, 0f);
            liveNote.rectTransform.anchorMax = new Vector2(0.6f, 0f);
            liveNote.rectTransform.pivot = new Vector2(0f, 0f);
            liveNote.rectTransform.anchoredPosition = new Vector2(36f, 20f);
            liveNote.rectTransform.sizeDelta = new Vector2(0f, 44f);

            Button tradeBtn = CreateCompactButton("TradeBtn", card.transform, "Trade Stock", 180f, InvestorProTheme.AccentCyan, InvestorProTheme.TextPrimary, 17f, out _, out _);
            RectTransform trRt = tradeBtn.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(1f, 0f);
            trRt.anchorMax = new Vector2(1f, 0f);
            trRt.pivot = new Vector2(1f, 0f);
            trRt.anchoredPosition = new Vector2(-216f, 20f);
            trRt.sizeDelta = new Vector2(180f, 46f);

            Button closeBtn2 = CreateCompactButton("CloseBottomBtn", card.transform, "Close", 160f, InvestorProTheme.CardSlateAlt, InvestorProTheme.TextPrimary, 17f, out _, out _);
            RectTransform cb2Rt = closeBtn2.GetComponent<RectTransform>();
            cb2Rt.anchorMin = new Vector2(1f, 0f);
            cb2Rt.anchorMax = new Vector2(1f, 0f);
            cb2Rt.pivot = new Vector2(1f, 0f);
            cb2Rt.anchoredPosition = new Vector2(-36f, 20f);
            cb2Rt.sizeDelta = new Vector2(160f, 46f);

            var so = new SerializedObject(view);
            so.FindProperty("companyNameText").objectReferenceValue = nameTxt;
            so.FindProperty("tickerSectorText").objectReferenceValue = tickerSector;
            so.FindProperty("riskBadgeImage").objectReferenceValue = riskBadge;
            so.FindProperty("riskBadgeText").objectReferenceValue = riskTxt;
            so.FindProperty("descriptionText").objectReferenceValue = descTxt;
            so.FindProperty("marketCapValueText").objectReferenceValue = mktCapVal;
            so.FindProperty("marketCapSizeText").objectReferenceValue = mktCapSize;
            so.FindProperty("dividendValueText").objectReferenceValue = divVal;
            so.FindProperty("livePriceText").objectReferenceValue = livePxCard;
            so.FindProperty("dayChangeText").objectReferenceValue = dayChange;
            so.FindProperty("trend30DValueText").objectReferenceValue = trend30Card;
            so.FindProperty("range60DValueText").objectReferenceValue = range60Card;
            so.FindProperty("historicalBlurbsText").objectReferenceValue = blurbsTxt;
            so.FindProperty("chartRefLabel").objectReferenceValue = lcRef;
            so.FindProperty("lifetimeGraph").objectReferenceValue = lifetimeGraph;
            so.FindProperty("closeButton").objectReferenceValue = closeBtn2;
            so.FindProperty("closeHeaderButton").objectReferenceValue = closeBtn;
            so.FindProperty("backdropButton").objectReferenceValue = backdropBtn;
            so.FindProperty("tradeButton").objectReferenceValue = tradeBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            return view;
        }

        private static TradeModalView BuildTradeModal(Transform parent)
        {
            GameObject modalGo = CreateRect("TradeModal", parent);
            StretchFull(modalGo.GetComponent<RectTransform>());
            var view = modalGo.AddComponent<TradeModalView>();

            Image backdrop = modalGo.AddComponent<Image>();
            backdrop.color = InvestorProTheme.ModalBackdrop;
            Button backdropBtn = modalGo.AddComponent<Button>();
            backdropBtn.targetGraphic = backdrop;
            backdropBtn.transition = Selectable.Transition.None;

            Image card = CreateRoundedImage("Card", modalGo.transform, InvestorProTheme.CardSlate, _cardSprite);
            RectTransform cRt = card.rectTransform;
            cRt.anchorMin = new Vector2(0.5f, 0.5f);
            cRt.anchorMax = new Vector2(0.5f, 0.5f);
            cRt.sizeDelta = new Vector2(780f, 740f);
            Image cBorder = CreateRoundedImage("Border", card.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
            StretchFull(cBorder.rectTransform);
            cBorder.raycastTarget = false;

            Image headerAccent = CreateImage("HeaderAccent", card.transform, InvestorProTheme.PositiveGreen, null);
            headerAccent.rectTransform.anchorMin = new Vector2(0f, 1f);
            headerAccent.rectTransform.anchorMax = new Vector2(1f, 1f);
            headerAccent.rectTransform.pivot = new Vector2(0.5f, 1f);
            headerAccent.rectTransform.sizeDelta = new Vector2(0f, 5f);

            TMP_Text title = CreateText("Title", card.transform, "BUY SHARES", 28f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(0.8f, 1f);
            title.rectTransform.pivot = new Vector2(0f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(32f, -22f);
            title.rectTransform.sizeDelta = new Vector2(0f, 38f);

            TMP_Text subtitle = CreateText("CompanySubtitle", card.transform, "Company Name (TCKR)", 19f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            subtitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            subtitle.rectTransform.anchorMax = new Vector2(0.9f, 1f);
            subtitle.rectTransform.pivot = new Vector2(0f, 1f);
            subtitle.rectTransform.anchoredPosition = new Vector2(32f, -62f);
            subtitle.rectTransform.sizeDelta = new Vector2(0f, 30f);

            // Locked Price Box
            Image lockBox = CreateRoundedImage("LockedPriceBox", card.transform, InvestorProTheme.BarNavy, _cardSprite);
            lockBox.rectTransform.anchorMin = new Vector2(0f, 1f);
            lockBox.rectTransform.anchorMax = new Vector2(1f, 1f);
            lockBox.rectTransform.pivot = new Vector2(0.5f, 1f);
            lockBox.rectTransform.anchoredPosition = new Vector2(0f, -104f);
            lockBox.rectTransform.sizeDelta = new Vector2(-64f, 74f);

            TMP_Text lockedTxt = CreateText("LockedPriceText", lockBox.transform, "Locked Price: $100.00", 26f, FontStyles.Bold, InvestorProTheme.AccentCyanBright, TextAlignmentOptions.MidlineLeft);
            lockedTxt.rectTransform.anchorMin = new Vector2(0f, 0.45f);
            lockedTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            lockedTxt.rectTransform.offsetMin = new Vector2(22f, 0f);
            lockedTxt.rectTransform.offsetMax = new Vector2(-22f, -6f);

            TMP_Text liveHint = CreateText("LivePriceHint", lockBox.transform, "Live Market: $100.00 (price locked while open)", 15f, FontStyles.Italic, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            liveHint.rectTransform.anchorMin = new Vector2(0f, 0f);
            liveHint.rectTransform.anchorMax = new Vector2(1f, 0.45f);
            liveHint.rectTransform.offsetMin = new Vector2(22f, 6f);
            liveHint.rectTransform.offsetMax = new Vector2(-22f, 0f);

            // Quantity Row
            TMP_Text qtyLbl = CreateText("QtyLabel", card.transform, "QUANTITY", 14f, FontStyles.Bold, InvestorProTheme.TextSubtle, TextAlignmentOptions.MidlineLeft);
            qtyLbl.rectTransform.anchorMin = new Vector2(0f, 1f);
            qtyLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            qtyLbl.rectTransform.pivot = new Vector2(0f, 1f);
            qtyLbl.rectTransform.anchoredPosition = new Vector2(32f, -196f);
            qtyLbl.rectTransform.sizeDelta = new Vector2(-64f, 24f);

            GameObject qtyRow = CreateRect("QtyRow", card.transform);
            RectTransform qrRt = qtyRow.GetComponent<RectTransform>();
            qrRt.anchorMin = new Vector2(0f, 1f);
            qrRt.anchorMax = new Vector2(1f, 1f);
            qrRt.pivot = new Vector2(0.5f, 1f);
            qrRt.anchoredPosition = new Vector2(0f, -224f);
            qrRt.sizeDelta = new Vector2(-64f, 52f);
            var qHlg = qtyRow.AddComponent<HorizontalLayoutGroup>();
            qHlg.spacing = 10f;
            qHlg.childControlWidth = false;
            qHlg.childControlHeight = true;
            qHlg.childForceExpandWidth = false;
            qHlg.childForceExpandHeight = true;

            Button minusBtn = CreateCompactButton("MinusBtn", qtyRow.transform, "-", 58f, InvestorProTheme.CardSlateAlt, InvestorProTheme.TextPrimary, 26f, out _, out _);
            TMP_InputField qtyInput = CreateQuantityInput(qtyRow.transform, 190f);
            Button plusBtn = CreateCompactButton("PlusBtn", qtyRow.transform, "+", 58f, InvestorProTheme.CardSlateAlt, InvestorProTheme.TextPrimary, 24f, out _, out _);
            Button p1 = CreateCompactButton("Preset1", qtyRow.transform, "+1", 72f, InvestorProTheme.ChipInactive, InvestorProTheme.TextPrimary, 16f, out _, out _);
            Button p5 = CreateCompactButton("Preset5", qtyRow.transform, "+5", 72f, InvestorProTheme.ChipInactive, InvestorProTheme.TextPrimary, 16f, out _, out _);
            Button p10 = CreateCompactButton("Preset10", qtyRow.transform, "+10", 72f, InvestorProTheme.ChipInactive, InvestorProTheme.TextPrimary, 16f, out _, out _);
            Button pMax = CreateCompactButton("PresetMax", qtyRow.transform, "Max", 92f, InvestorProTheme.InfoBtnBg, InvestorProTheme.AccentCyanBright, 16f, out _, out _);

            // Optional Stop Loss Row (Buy Mode Only)
            GameObject slRow = CreateRect("StopLossRow", card.transform);
            RectTransform slRt = slRow.GetComponent<RectTransform>();
            slRt.anchorMin = new Vector2(0f, 1f);
            slRt.anchorMax = new Vector2(1f, 1f);
            slRt.pivot = new Vector2(0.5f, 1f);
            slRt.anchoredPosition = new Vector2(0f, -290f);
            slRt.sizeDelta = new Vector2(-64f, 64f);

            TMP_Text slLbl = CreateText("StopLossLabel", slRow.transform, "STOP LOSS ($)  [OPTIONAL]", 14f, FontStyles.Bold, InvestorProTheme.TextSubtle, TextAlignmentOptions.MidlineLeft);
            slLbl.rectTransform.anchorMin = new Vector2(0f, 1f);
            slLbl.rectTransform.anchorMax = new Vector2(0.45f, 1f);
            slLbl.rectTransform.pivot = new Vector2(0f, 1f);
            slLbl.rectTransform.anchoredPosition = Vector2.zero;
            slLbl.rectTransform.sizeDelta = new Vector2(0f, 20f);

            TMP_InputField slInput = CreateQuantityInput(slRow.transform, 210f);
            slInput.name = "StopLossInput";
            slInput.contentType = TMP_InputField.ContentType.DecimalNumber;
            RectTransform sliRt = slInput.GetComponent<RectTransform>();
            sliRt.anchorMin = new Vector2(0f, 0f);
            sliRt.anchorMax = new Vector2(0f, 0f);
            sliRt.pivot = new Vector2(0f, 0f);
            sliRt.anchoredPosition = Vector2.zero;
            sliRt.sizeDelta = new Vector2(210f, 40f);
            slInput.textComponent.fontSize = 20f;
            if (slInput.placeholder is TMP_Text slPh)
            {
                slPh.text = "None";
                slPh.fontSize = 18f;
            }

            TMP_Text slHint = CreateText("StopLossHint", slRow.transform, "Optional: leave blank for none", 15f, FontStyles.Normal, InvestorProTheme.TextSubtle, TextAlignmentOptions.MidlineLeft);
            slHint.rectTransform.anchorMin = new Vector2(0f, 0f);
            slHint.rectTransform.anchorMax = new Vector2(1f, 0f);
            slHint.rectTransform.pivot = new Vector2(0f, 0f);
            slHint.rectTransform.offsetMin = new Vector2(228f, 0f);
            slHint.rectTransform.offsetMax = Vector2.zero;
            slHint.rectTransform.sizeDelta = new Vector2(-228f, 40f);

            // Summary Box
            Image sumBox = CreateRoundedImage("SummaryBox", card.transform, InvestorProTheme.BarNavy, _cardSprite);
            sumBox.rectTransform.anchorMin = new Vector2(0f, 1f);
            sumBox.rectTransform.anchorMax = new Vector2(1f, 1f);
            sumBox.rectTransform.pivot = new Vector2(0.5f, 1f);
            sumBox.rectTransform.anchoredPosition = new Vector2(0f, -370f);
            sumBox.rectTransform.sizeDelta = new Vector2(-64f, 218f);

            TMP_Text totalLbl = CreateSummaryRow(sumBox.transform, "TotalRow", -16f, "Total Cost:", "$100.00", 22f, FontStyles.Bold, InvestorProTheme.TextPrimary, out TMP_Text totalVal);
            CreateSummaryRow(sumBox.transform, "CashRow", -58f, "Cash:", "$5,000.00  ->  $4,900.00", 19f, FontStyles.Normal, InvestorProTheme.TextPrimary, out TMP_Text cashProj);
            CreateSummaryRow(sumBox.transform, "SharesRow", -96f, "Shares:", "0  ->  1", 19f, FontStyles.Normal, InvestorProTheme.TextPrimary, out TMP_Text sharesProj);

            GameObject avgCostRow = CreateRect("AvgCostRow", sumBox.transform);
            RectTransform acRt = avgCostRow.GetComponent<RectTransform>();
            acRt.anchorMin = new Vector2(0f, 1f);
            acRt.anchorMax = new Vector2(1f, 1f);
            acRt.pivot = new Vector2(0.5f, 1f);
            acRt.anchoredPosition = new Vector2(0f, -134f);
            acRt.sizeDelta = new Vector2(0f, 32f);
            CreateSummaryRow(avgCostRow.transform, "AvgCost", 0f, "Avg Cost:", "$0.00", 19f, FontStyles.Normal, InvestorProTheme.TextPrimary, out TMP_Text avgCostVal);

            GameObject realizedRow = CreateRect("RealizedPnLRow", sumBox.transform);
            RectTransform rpRt = realizedRow.GetComponent<RectTransform>();
            rpRt.anchorMin = new Vector2(0f, 1f);
            rpRt.anchorMax = new Vector2(1f, 1f);
            rpRt.pivot = new Vector2(0.5f, 1f);
            rpRt.anchoredPosition = new Vector2(0f, -172f);
            rpRt.sizeDelta = new Vector2(0f, 32f);
            CreateSummaryRow(realizedRow.transform, "RealizedPnL", 0f, "Est. Realized P/L:", "+$0.00", 19f, FontStyles.Bold, InvestorProTheme.PositiveGreen, out TMP_Text realizedVal);

            // Validation Text
            TMP_Text valTxt = CreateText("ValidationText", card.transform, "$0.00 commission  |  Instant execution", 16f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.Center);
            valTxt.rectTransform.anchorMin = new Vector2(0f, 0f);
            valTxt.rectTransform.anchorMax = new Vector2(1f, 0f);
            valTxt.rectTransform.pivot = new Vector2(0.5f, 0f);
            valTxt.rectTransform.anchoredPosition = new Vector2(0f, 94f);
            valTxt.rectTransform.sizeDelta = new Vector2(-64f, 40f);

            // Buttons
            Button cancelBtn = CreateCompactButton("CancelBtn", card.transform, "Cancel", 220f, InvestorProTheme.CardSlateAlt, InvestorProTheme.TextPrimary, 19f, out _, out _);
            RectTransform cnRt = cancelBtn.GetComponent<RectTransform>();
            cnRt.anchorMin = new Vector2(0f, 0f);
            cnRt.anchorMax = new Vector2(0f, 0f);
            cnRt.pivot = new Vector2(0f, 0f);
            cnRt.anchoredPosition = new Vector2(32f, 28f);
            cnRt.sizeDelta = new Vector2(220f, 52f);

            Button confirmBtn = CreateCompactButton("ConfirmBtn", card.transform, "Confirm Buy", 456f, InvestorProTheme.BuyGreenBg, InvestorProTheme.TextPrimary, 20f, out Image confirmBg, out TMP_Text confirmLbl);
            RectTransform cfRt = confirmBtn.GetComponent<RectTransform>();
            cfRt.anchorMin = new Vector2(1f, 0f);
            cfRt.anchorMax = new Vector2(1f, 0f);
            cfRt.pivot = new Vector2(1f, 0f);
            cfRt.anchoredPosition = new Vector2(-32f, 28f);
            cfRt.sizeDelta = new Vector2(456f, 52f);

            var so = new SerializedObject(view);
            so.FindProperty("titleText").objectReferenceValue = title;
            so.FindProperty("companySubtitleText").objectReferenceValue = subtitle;
            so.FindProperty("headerAccent").objectReferenceValue = headerAccent;
            so.FindProperty("lockedPriceText").objectReferenceValue = lockedTxt;
            so.FindProperty("livePriceHintText").objectReferenceValue = liveHint;
            so.FindProperty("quantityInput").objectReferenceValue = qtyInput;
            so.FindProperty("minusButton").objectReferenceValue = minusBtn;
            so.FindProperty("plusButton").objectReferenceValue = plusBtn;
            so.FindProperty("preset1Button").objectReferenceValue = p1;
            so.FindProperty("preset5Button").objectReferenceValue = p5;
            so.FindProperty("preset10Button").objectReferenceValue = p10;
            so.FindProperty("presetMaxButton").objectReferenceValue = pMax;
            so.FindProperty("stopLossRow").objectReferenceValue = slRow;
            so.FindProperty("stopLossInput").objectReferenceValue = slInput;
            so.FindProperty("stopLossHintText").objectReferenceValue = slHint;
            so.FindProperty("totalLabelText").objectReferenceValue = totalLbl;
            so.FindProperty("totalValueText").objectReferenceValue = totalVal;
            so.FindProperty("avgCostRow").objectReferenceValue = avgCostRow;
            so.FindProperty("avgCostValueText").objectReferenceValue = avgCostVal;
            so.FindProperty("realizedPnLRow").objectReferenceValue = realizedRow;
            so.FindProperty("realizedPnLValueText").objectReferenceValue = realizedVal;
            so.FindProperty("cashProjectionText").objectReferenceValue = cashProj;
            so.FindProperty("sharesProjectionText").objectReferenceValue = sharesProj;
            so.FindProperty("validationText").objectReferenceValue = valTxt;
            so.FindProperty("cancelButton").objectReferenceValue = cancelBtn;
            so.FindProperty("backdropButton").objectReferenceValue = backdropBtn;
            so.FindProperty("confirmButton").objectReferenceValue = confirmBtn;
            so.FindProperty("confirmButtonBg").objectReferenceValue = confirmBg;
            so.FindProperty("confirmButtonLabel").objectReferenceValue = confirmLbl;
            so.ApplyModifiedPropertiesWithoutUndo();

            return view;
        }

        private static StopLossModalView BuildStopLossModal(Transform parent)
        {
            GameObject modalGo = CreateRect("StopLossModal", parent);
            StretchFull(modalGo.GetComponent<RectTransform>());
            var view = modalGo.AddComponent<StopLossModalView>();

            Image backdrop = modalGo.AddComponent<Image>();
            backdrop.color = InvestorProTheme.ModalBackdrop;
            Button backdropBtn = modalGo.AddComponent<Button>();
            backdropBtn.targetGraphic = backdrop;
            backdropBtn.transition = Selectable.Transition.None;

            Image card = CreateRoundedImage("Card", modalGo.transform, InvestorProTheme.CardSlate, _cardSprite);
            RectTransform cRt = card.rectTransform;
            cRt.anchorMin = new Vector2(0.5f, 0.5f);
            cRt.anchorMax = new Vector2(0.5f, 0.5f);
            cRt.sizeDelta = new Vector2(620f, 380f);
            Image cBorder = CreateRoundedImage("Border", card.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
            StretchFull(cBorder.rectTransform);
            cBorder.raycastTarget = false;

            Image accent = CreateImage("HeaderAccent", card.transform, InvestorProTheme.WarningAmber, null);
            accent.rectTransform.anchorMin = new Vector2(0f, 1f);
            accent.rectTransform.anchorMax = new Vector2(1f, 1f);
            accent.rectTransform.pivot = new Vector2(0.5f, 1f);
            accent.rectTransform.sizeDelta = new Vector2(0f, 5f);

            TMP_Text title = CreateText("Title", card.transform, "SET STOP LOSS", 26f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(28f, -20f);
            title.rectTransform.sizeDelta = new Vector2(-56f, 34f);

            TMP_Text sub = CreateText("Subtitle", card.transform, "Company (TCKR)", 17f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            sub.rectTransform.anchorMin = new Vector2(0f, 1f);
            sub.rectTransform.anchorMax = new Vector2(1f, 1f);
            sub.rectTransform.pivot = new Vector2(0f, 1f);
            sub.rectTransform.anchoredPosition = new Vector2(28f, -56f);
            sub.rectTransform.sizeDelta = new Vector2(-56f, 26f);

            Image infoBox = CreateRoundedImage("InfoBox", card.transform, InvestorProTheme.BarNavy, _cardSprite);
            infoBox.rectTransform.anchorMin = new Vector2(0f, 1f);
            infoBox.rectTransform.anchorMax = new Vector2(1f, 1f);
            infoBox.rectTransform.pivot = new Vector2(0.5f, 1f);
            infoBox.rectTransform.anchoredPosition = new Vector2(0f, -94f);
            infoBox.rectTransform.sizeDelta = new Vector2(-56f, 64f);

            TMP_Text curPx = CreateText("CurrentPrice", infoBox.transform, "Current Price: $100.00", 17f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            curPx.rectTransform.anchorMin = new Vector2(0f, 0f);
            curPx.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            curPx.rectTransform.offsetMin = new Vector2(18f, 0f);
            curPx.rectTransform.offsetMax = Vector2.zero;

            TMP_Text curSl = CreateText("CurrentStopLoss", infoBox.transform, "Active Stop Loss: None", 17f, FontStyles.Bold, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineRight);
            curSl.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            curSl.rectTransform.anchorMax = new Vector2(1f, 1f);
            curSl.rectTransform.offsetMin = Vector2.zero;
            curSl.rectTransform.offsetMax = new Vector2(-18f, 0f);

            TMP_InputField slInput = CreateQuantityInput(card.transform, 564f);
            slInput.name = "StopLossPriceInput";
            slInput.contentType = TMP_InputField.ContentType.DecimalNumber;
            RectTransform siRt = slInput.GetComponent<RectTransform>();
            siRt.anchorMin = new Vector2(0.5f, 1f);
            siRt.anchorMax = new Vector2(0.5f, 1f);
            siRt.pivot = new Vector2(0.5f, 1f);
            siRt.anchoredPosition = new Vector2(0f, -178f);
            siRt.sizeDelta = new Vector2(564f, 52f);
            if (slInput.placeholder is TMP_Text ph) ph.text = "Enter Stop Loss price ($)";

            TMP_Text valTxt = CreateText("ValidationText", card.transform, "Enter a price below current price.", 15f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.Center);
            valTxt.rectTransform.anchorMin = new Vector2(0f, 1f);
            valTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            valTxt.rectTransform.pivot = new Vector2(0.5f, 1f);
            valTxt.rectTransform.anchoredPosition = new Vector2(0f, -242f);
            valTxt.rectTransform.sizeDelta = new Vector2(-56f, 36f);

            Button cancelBtn = CreateCompactButton("CancelBtn", card.transform, "Cancel", 160f, InvestorProTheme.CardSlateAlt, InvestorProTheme.TextPrimary, 17f, out _, out _);
            RectTransform cnRt = cancelBtn.GetComponent<RectTransform>();
            cnRt.anchorMin = new Vector2(0f, 0f);
            cnRt.anchorMax = new Vector2(0f, 0f);
            cnRt.pivot = new Vector2(0f, 0f);
            cnRt.anchoredPosition = new Vector2(28f, 26f);
            cnRt.sizeDelta = new Vector2(160f, 48f);

            Button clearBtn = CreateCompactButton("ClearBtn", card.transform, "Clear SL", 160f, InvestorProTheme.SellRedBg, InvestorProTheme.TextPrimary, 17f, out _, out _);
            RectTransform clRt = clearBtn.GetComponent<RectTransform>();
            clRt.anchorMin = new Vector2(0.5f, 0f);
            clRt.anchorMax = new Vector2(0.5f, 0f);
            clRt.pivot = new Vector2(0.5f, 0f);
            clRt.anchoredPosition = new Vector2(0f, 26f);
            clRt.sizeDelta = new Vector2(160f, 48f);

            Button setBtn = CreateCompactButton("SetBtn", card.transform, "Set SL", 200f, InvestorProTheme.BuyGreenBg, InvestorProTheme.TextPrimary, 18f, out _, out _);
            RectTransform stRt = setBtn.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(1f, 0f);
            stRt.anchorMax = new Vector2(1f, 0f);
            stRt.pivot = new Vector2(1f, 0f);
            stRt.anchoredPosition = new Vector2(-28f, 26f);
            stRt.sizeDelta = new Vector2(200f, 48f);

            var so = new SerializedObject(view);
            so.FindProperty("companySubtitleText").objectReferenceValue = sub;
            so.FindProperty("currentPriceText").objectReferenceValue = curPx;
            so.FindProperty("currentStopLossText").objectReferenceValue = curSl;
            so.FindProperty("priceInput").objectReferenceValue = slInput;
            so.FindProperty("validationText").objectReferenceValue = valTxt;
            so.FindProperty("setButton").objectReferenceValue = setBtn;
            so.FindProperty("clearButton").objectReferenceValue = clearBtn;
            so.FindProperty("cancelButton").objectReferenceValue = cancelBtn;
            so.FindProperty("backdropButton").objectReferenceValue = backdropBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            modalGo.SetActive(false);
            return view;
        }

        private static StopLossToastView BuildStopLossToast(Transform parent)
        {
            Image toast = CreateRoundedImage("StopLossToast", parent, new Color(0.14f, 0.08f, 0.09f, 0.96f), _cardSprite);
            RectTransform rt = toast.rectTransform;
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-28f, 88f);
            rt.sizeDelta = new Vector2(560f, 118f);

            Image border = CreateRoundedImage("Border", toast.transform, InvestorProTheme.NegativeRed, _borderedCardSprite);
            StretchFull(border.rectTransform);
            border.raycastTarget = false;

            TMP_Text badge = CreateText("Badge", toast.transform, "STOP LOSS EXECUTED", 14f, FontStyles.Bold, InvestorProTheme.WarningAmber, TextAlignmentOptions.MidlineLeft);
            badge.rectTransform.anchorMin = new Vector2(0f, 1f);
            badge.rectTransform.anchorMax = new Vector2(0.8f, 1f);
            badge.rectTransform.pivot = new Vector2(0f, 1f);
            badge.rectTransform.anchoredPosition = new Vector2(20f, -14f);
            badge.rectTransform.sizeDelta = new Vector2(0f, 24f);

            Button dismissBtn = CreateCompactButton("DismissBtn", toast.transform, "X", 34f, InvestorProTheme.CardSlateAlt, InvestorProTheme.TextPrimary, 15f, out _, out _);
            RectTransform dRt = dismissBtn.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(1f, 1f);
            dRt.anchorMax = new Vector2(1f, 1f);
            dRt.pivot = new Vector2(1f, 1f);
            dRt.anchoredPosition = new Vector2(-12f, -10f);
            dRt.sizeDelta = new Vector2(34f, 30f);

            TMP_Text msg = CreateText("Message", toast.transform, "Stop Loss Triggered: Sold 10 TCKR @ $95.00 (-$50.00)", 18f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            msg.rectTransform.anchorMin = new Vector2(0f, 0f);
            msg.rectTransform.anchorMax = new Vector2(1f, 1f);
            msg.rectTransform.offsetMin = new Vector2(20f, 14f);
            msg.rectTransform.offsetMax = new Vector2(-20f, -42f);

            var view = toast.gameObject.AddComponent<StopLossToastView>();
            var so = new SerializedObject(view);
            so.FindProperty("badgeText").objectReferenceValue = badge;
            so.FindProperty("messageText").objectReferenceValue = msg;
            so.FindProperty("dismissButton").objectReferenceValue = dismissBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            toast.gameObject.SetActive(false);
            return view;
        }

        private static DynamicLineGraph BuildChartSurface(Transform chartCard, bool isIntraday, float topInset, float bottomInset)
        {
            const float yAxisWidth = 104f;
            const float rightPad = 26f;

            // Y-Axis Labels Column (5 labels top -> bottom)
            GameObject yCol = CreateRect("YAxisLabels", chartCard);
            RectTransform yRt = yCol.GetComponent<RectTransform>();
            yRt.anchorMin = new Vector2(0f, 0f);
            yRt.anchorMax = new Vector2(0f, 1f);
            yRt.offsetMin = new Vector2(12f, bottomInset);
            yRt.offsetMax = new Vector2(12f + yAxisWidth, -topInset);

            var yLabels = new TMP_Text[5];
            for (int i = 0; i < 5; i++)
            {
                float anchorY = 1f - (i / 4f);
                TMP_Text yl = CreateText($"Y_{i}", yCol.transform, "$0.00", 14f, FontStyles.Normal, InvestorProTheme.ChartYAxisLabel, TextAlignmentOptions.MidlineRight);
                yl.rectTransform.anchorMin = new Vector2(0f, anchorY);
                yl.rectTransform.anchorMax = new Vector2(1f, anchorY);
                yl.rectTransform.pivot = new Vector2(1f, 0.5f);
                yl.rectTransform.sizeDelta = new Vector2(0f, 22f);
                yLabels[i] = yl;
            }

            // Plot Area (DynamicLineGraph)
            GameObject plotGo = CreateRect("LineGraphPlot", chartCard);
            RectTransform pRt = plotGo.GetComponent<RectTransform>();
            pRt.anchorMin = Vector2.zero;
            pRt.anchorMax = Vector2.one;
            pRt.offsetMin = new Vector2(yAxisWidth + 24f, bottomInset);
            pRt.offsetMax = new Vector2(-rightPad, -topInset);
            var graph = plotGo.AddComponent<DynamicLineGraph>();
            graph.raycastTarget = false;

            // Empty / Waiting overlay text
            TMP_Text emptyTxt = CreateText("EmptyOverlay", plotGo.transform, string.Empty, 20f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.Center);
            StretchFull(emptyTxt.rectTransform);
            emptyTxt.gameObject.SetActive(false);

            // X-Axis Labels Row
            int xCount = isIntraday ? 7 : 5;
            GameObject xRow = CreateRect("XAxisLabels", chartCard);
            RectTransform xRt = xRow.GetComponent<RectTransform>();
            xRt.anchorMin = new Vector2(0f, 0f);
            xRt.anchorMax = new Vector2(1f, 0f);
            xRt.offsetMin = new Vector2(yAxisWidth + 24f, 8f);
            xRt.offsetMax = new Vector2(-rightPad, bottomInset - 2f);

            var xLabels = new TMP_Text[xCount];
            for (int i = 0; i < xCount; i++)
            {
                float ax = xCount > 1 ? (float)i / (xCount - 1) : 0.5f;
                TMP_Text xl = CreateText($"X_{i}", xRow.transform, "", 14f, FontStyles.Normal, InvestorProTheme.TextSubtle,
                    i == 0 ? TextAlignmentOptions.MidlineLeft : (i == xCount - 1 ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.Center));
                xl.rectTransform.anchorMin = new Vector2(ax, 0f);
                xl.rectTransform.anchorMax = new Vector2(ax, 1f);
                xl.rectTransform.pivot = new Vector2(i == 0 ? 0f : (i == xCount - 1 ? 1f : 0.5f), 0.5f);
                xl.rectTransform.sizeDelta = new Vector2(90f, 0f);
                xLabels[i] = xl;
            }

            graph.ConfigureLabels(yLabels, xLabels, emptyTxt);
            return graph;
        }

        private static TMP_Text CreateKpiCard(string name, Transform parent, string title, string value, Color valueColor)
        {
            Image card = CreateRoundedImage(name, parent, InvestorProTheme.CardSlate, _cardSprite);
            Image border = CreateRoundedImage("Border", card.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
            StretchFull(border.rectTransform);
            border.raycastTarget = false;

            TMP_Text lbl = CreateText("Title", card.transform, title, 13f, FontStyles.Bold, InvestorProTheme.TextSubtle, TextAlignmentOptions.MidlineLeft);
            lbl.rectTransform.anchorMin = new Vector2(0f, 1f);
            lbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            lbl.rectTransform.pivot = new Vector2(0f, 1f);
            lbl.rectTransform.anchoredPosition = new Vector2(22f, -16f);
            lbl.rectTransform.sizeDelta = new Vector2(-44f, 22f);

            TMP_Text val = CreateText("Value", card.transform, value, 24f, FontStyles.Bold, valueColor, TextAlignmentOptions.MidlineLeft);
            val.rectTransform.anchorMin = new Vector2(0f, 0f);
            val.rectTransform.anchorMax = new Vector2(1f, 0f);
            val.rectTransform.pivot = new Vector2(0f, 0f);
            val.rectTransform.anchoredPosition = new Vector2(22f, 18f);
            val.rectTransform.sizeDelta = new Vector2(-44f, 38f);
            val.textWrappingMode = TextWrappingModes.NoWrap;
            val.overflowMode = TextOverflowModes.Ellipsis;
            return val;
        }

        private static TMP_Text CreateInlineKpi(string name, Transform parent, string label, string value, float width, Color valColor)
        {
            GameObject go = CreateRect(name, parent);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(width, 40f);
            TMP_Text l = CreateText("Lbl", go.transform, label, 15f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            l.rectTransform.anchorMin = new Vector2(0f, 0f);
            l.rectTransform.anchorMax = new Vector2(0f, 1f);
            l.rectTransform.pivot = new Vector2(0f, 0.5f);
            l.rectTransform.sizeDelta = new Vector2(120f, 0f);

            float offset = label.Length > 10 ? 118f : (label.Length > 7 ? 84f : 68f);
            TMP_Text v = CreateText("Val", go.transform, value, 17f, FontStyles.Bold, valColor, TextAlignmentOptions.MidlineLeft);
            v.rectTransform.anchorMin = new Vector2(0f, 0f);
            v.rectTransform.anchorMax = new Vector2(1f, 1f);
            v.rectTransform.offsetMin = new Vector2(offset, 0f);
            v.rectTransform.offsetMax = Vector2.zero;
            return v;
        }

        private static TMP_Text CreateSummaryRow(
            Transform parent,
            string name,
            float yOffset,
            string label,
            string value,
            float fontSize,
            FontStyles style,
            Color valColor,
            out TMP_Text valueText)
        {
            TMP_Text lbl = CreateText(name + "_Lbl", parent, label, fontSize, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            lbl.rectTransform.anchorMin = new Vector2(0f, 1f);
            lbl.rectTransform.anchorMax = new Vector2(0.35f, 1f);
            lbl.rectTransform.pivot = new Vector2(0f, 1f);
            lbl.rectTransform.anchoredPosition = new Vector2(22f, yOffset);
            lbl.rectTransform.sizeDelta = new Vector2(0f, 32f);

            valueText = CreateText(name + "_Val", parent, value, fontSize, style, valColor, TextAlignmentOptions.MidlineRight);
            valueText.rectTransform.anchorMin = new Vector2(0.35f, 1f);
            valueText.rectTransform.anchorMax = new Vector2(1f, 1f);
            valueText.rectTransform.pivot = new Vector2(1f, 1f);
            valueText.rectTransform.anchoredPosition = new Vector2(-22f, yOffset);
            valueText.rectTransform.sizeDelta = new Vector2(0f, 32f);
            return lbl;
        }

        private static TMP_InputField CreateQuantityInput(Transform parent, float width)
        {
            GameObject inputGo = CreateRect("QuantityInput", parent);
            inputGo.GetComponent<RectTransform>().sizeDelta = new Vector2(width, 52f);
            Image bg = inputGo.AddComponent<Image>();
            bg.sprite = _pillSprite;
            bg.type = Image.Type.Sliced;
            bg.color = InvestorProTheme.BarNavy;

            Image border = CreateRoundedImage("Border", inputGo.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
            StretchFull(border.rectTransform);
            border.raycastTarget = false;

            GameObject textArea = CreateRect("Text Area", inputGo.transform);
            RectTransform taRt = textArea.GetComponent<RectTransform>();
            StretchFull(taRt);
            taRt.offsetMin = new Vector2(14f, 4f);
            taRt.offsetMax = new Vector2(-14f, -4f);
            textArea.AddComponent<RectMask2D>();

            TMP_Text txt = CreateText("Text", textArea.transform, "1", 22f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.Center);
            StretchFull(txt.rectTransform);

            var input = inputGo.AddComponent<TMP_InputField>();
            input.targetGraphic = bg;
            input.textViewport = taRt;
            input.textComponent = txt;
            input.contentType = TMP_InputField.ContentType.IntegerNumber;
            input.fontAsset = _font;
            input.pointSize = 22f;
            input.text = "1";
            return input;
        }

        private static TodaysNewsTabView BuildTodaysNewsTab(Transform parent)
        {
            GameObject go = CreateRect("TodaysNewsTab", parent);
            StretchFull(go.GetComponent<RectTransform>());
            var view = go.AddComponent<TodaysNewsTabView>();

            // Weekday 2-column scrollable layout (Morning Edition left, Live Breaking News right)
            GameObject weekdayGo = CreateRect("WeekdayContainer", go.transform);
            StretchFull(weekdayGo.GetComponent<RectTransform>());

            var hlg = weekdayGo.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 24f;
            hlg.padding = new RectOffset(0, 0, 6, 6);
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            // Left Column: Morning Edition (2-4 scrollable cards)
            Image morningCol = CreateRoundedImage("MorningEditionColumn", weekdayGo.transform, InvestorProTheme.BarNavy, _cardSprite);
            Image mBorder = CreateRoundedImage("Border", morningCol.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
            StretchFull(mBorder.rectTransform);
            mBorder.raycastTarget = false;
            CreateImage("TopAccent", morningCol.transform, InvestorProTheme.AccentCyanBright, null).rectTransform.sizeDelta = new Vector2(0f, 5f);
            RectTransform mAccRt = morningCol.transform.Find("TopAccent").GetComponent<RectTransform>();
            mAccRt.anchorMin = new Vector2(0f, 1f);
            mAccRt.anchorMax = new Vector2(1f, 1f);
            mAccRt.pivot = new Vector2(0.5f, 1f);
            mAccRt.sizeDelta = new Vector2(0f, 4f);

            TMP_Text mTitle = CreateText("HeaderTitle", morningCol.transform, "MORNING EDITION", 20f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            mTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            mTitle.rectTransform.anchorMax = new Vector2(0.7f, 1f);
            mTitle.rectTransform.pivot = new Vector2(0f, 1f);
            mTitle.rectTransform.anchoredPosition = new Vector2(24f, -14f);
            mTitle.rectTransform.sizeDelta = new Vector2(0f, 32f);

            TMP_Text mCount = CreateText("CountLabel", morningCol.transform, "3 stories", 16f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineRight);
            mCount.rectTransform.anchorMin = new Vector2(0.7f, 1f);
            mCount.rectTransform.anchorMax = new Vector2(1f, 1f);
            mCount.rectTransform.pivot = new Vector2(1f, 1f);
            mCount.rectTransform.anchoredPosition = new Vector2(-24f, -14f);
            mCount.rectTransform.sizeDelta = new Vector2(0f, 32f);

            Transform mContent = BuildVerticalNewsScrollRect(morningCol.transform, "MorningScrollView");
            TMP_Text mEmpty = CreateText("MorningEmptyState", morningCol.transform, "No Morning News available.", 20f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.Center);
            StretchFull(mEmpty.rectTransform);
            mEmpty.gameObject.SetActive(false);

            // Right Column: Live Breaking News (scrollable)
            Image breakingCol = CreateRoundedImage("BreakingNewsColumn", weekdayGo.transform, InvestorProTheme.BarNavy, _cardSprite);
            Image bBorder = CreateRoundedImage("Border", breakingCol.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
            StretchFull(bBorder.rectTransform);
            bBorder.raycastTarget = false;
            RectTransform bAccRt = CreateImage("TopAccent", breakingCol.transform, InvestorProTheme.WarningAmber, null).rectTransform;
            bAccRt.anchorMin = new Vector2(0f, 1f);
            bAccRt.anchorMax = new Vector2(1f, 1f);
            bAccRt.pivot = new Vector2(0.5f, 1f);
            bAccRt.sizeDelta = new Vector2(0f, 4f);

            TMP_Text bTitle = CreateText("HeaderTitle", breakingCol.transform, "LIVE BREAKING NEWS", 20f, FontStyles.Bold, InvestorProTheme.WarningAmber, TextAlignmentOptions.MidlineLeft);
            bTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            bTitle.rectTransform.anchorMax = new Vector2(0.7f, 1f);
            bTitle.rectTransform.pivot = new Vector2(0f, 1f);
            bTitle.rectTransform.anchoredPosition = new Vector2(24f, -14f);
            bTitle.rectTransform.sizeDelta = new Vector2(0f, 32f);

            TMP_Text bCount = CreateText("CountLabel", breakingCol.transform, "0 bulletins", 16f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineRight);
            bCount.rectTransform.anchorMin = new Vector2(0.7f, 1f);
            bCount.rectTransform.anchorMax = new Vector2(1f, 1f);
            bCount.rectTransform.pivot = new Vector2(1f, 1f);
            bCount.rectTransform.anchoredPosition = new Vector2(-24f, -14f);
            bCount.rectTransform.sizeDelta = new Vector2(0f, 32f);

            Transform bContent = BuildVerticalNewsScrollRect(breakingCol.transform, "BreakingScrollView");

            GameObject emptyGo = CreateRect("BreakingEmptyState", breakingCol.transform);
            StretchFull(emptyGo.GetComponent<RectTransform>());
            TMP_Text emptyTitle = CreateText("EmptyTitle", emptyGo.transform, "No Breaking News Yet Today", 24f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.Center);
            emptyTitle.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            emptyTitle.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            emptyTitle.rectTransform.anchoredPosition = new Vector2(0f, 22f);
            emptyTitle.rectTransform.sizeDelta = new Vector2(-60f, 40f);
            TMP_Text emptySub = CreateText("EmptySubtitle", emptyGo.transform, "Live mid-day market bulletins may break between 10:00 AM and 1:00 PM on trading days.", 17f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.Center);
            emptySub.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            emptySub.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            emptySub.rectTransform.anchoredPosition = new Vector2(0f, -34f);
            emptySub.rectTransform.sizeDelta = new Vector2(-90f, 64f);

            // Weekend Notice Panel
            Image weekendCard = CreateRoundedImage("WeekendPanel", go.transform, InvestorProTheme.CardSlate, _cardSprite);
            weekendCard.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            weekendCard.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            weekendCard.rectTransform.sizeDelta = new Vector2(880f, 280f);
            Image wBorder = CreateRoundedImage("Border", weekendCard.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
            StretchFull(wBorder.rectTransform);
            wBorder.raycastTarget = false;
            TMP_Text wTitle = CreateText("Title", weekendCard.transform, "Market Closed for the Weekend", 34f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.Center);
            wTitle.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            wTitle.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            wTitle.rectTransform.anchoredPosition = new Vector2(0f, 34f);
            wTitle.rectTransform.sizeDelta = new Vector2(-80f, 52f);
            TMP_Text wSub = CreateText("Subtitle", weekendCard.transform, "No Morning or Breaking News is published on Saturday or Sunday. Trading resumes Monday at 10:00 AM.", 20f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.Center);
            wSub.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            wSub.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            wSub.rectTransform.anchoredPosition = new Vector2(0f, -34f);
            wSub.rectTransform.sizeDelta = new Vector2(-100f, 70f);
            weekendCard.gameObject.SetActive(false);

            // Shared Inactive Templates
            NewsCardItemView cardTpl = BuildNewsCardTemplate(go.transform);
            cardTpl.gameObject.SetActive(false);

            GameObject pillTpl = CreateRect("SectorPillTemplate", go.transform);
            Image pillBg = pillTpl.AddComponent<Image>();
            pillBg.sprite = _pillSprite;
            pillBg.type = Image.Type.Sliced;
            pillBg.color = InvestorProTheme.PositivePillBg;
            var pillLe = pillTpl.AddComponent<LayoutElement>();
            pillLe.minHeight = 28f;
            pillLe.preferredHeight = 28f;
            pillLe.minWidth = 120f;
            pillLe.preferredWidth = 195f;
            TMP_Text pillLbl = CreateText("Label", pillTpl.transform, "+ Technology", 13f, FontStyles.Bold, InvestorProTheme.PositiveGreen, TextAlignmentOptions.Center);
            pillLbl.enableAutoSizing = true;
            pillLbl.fontSizeMin = 10f;
            pillLbl.fontSizeMax = 13f;
            pillLbl.textWrappingMode = TextWrappingModes.NoWrap;
            StretchFull(pillLbl.rectTransform);
            pillLbl.rectTransform.offsetMin = new Vector2(10f, 2f);
            pillLbl.rectTransform.offsetMax = new Vector2(-10f, -2f);
            pillTpl.SetActive(false);

            var so = new SerializedObject(view);
            so.FindProperty("weekdayContainer").objectReferenceValue = weekdayGo;
            so.FindProperty("weekendPanel").objectReferenceValue = weekendCard.gameObject;
            so.FindProperty("morningCountLabel").objectReferenceValue = mCount;
            so.FindProperty("morningCardsContainer").objectReferenceValue = mContent;
            so.FindProperty("morningEmptyState").objectReferenceValue = mEmpty.gameObject;
            so.FindProperty("breakingCountLabel").objectReferenceValue = bCount;
            so.FindProperty("breakingCardsContainer").objectReferenceValue = bContent;
            so.FindProperty("breakingEmptyState").objectReferenceValue = emptyGo;
            so.FindProperty("newsCardTemplate").objectReferenceValue = cardTpl;
            so.FindProperty("sectorPillTemplate").objectReferenceValue = pillTpl;
            so.ApplyModifiedPropertiesWithoutUndo();

            return view;
        }

        private static Transform BuildVerticalNewsScrollRect(Transform parent, string name)
        {
            GameObject scrollGo = CreateRect(name, parent);
            RectTransform scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.anchorMin = Vector2.zero;
            scrollRt.anchorMax = Vector2.one;
            scrollRt.offsetMin = new Vector2(14f, 14f);
            scrollRt.offsetMax = new Vector2(-14f, -56f);

            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36f;

            GameObject viewport = CreateRect("Viewport", scrollGo.transform);
            StretchFull(viewport.GetComponent<RectTransform>());
            viewport.AddComponent<RectMask2D>();
            scroll.viewport = viewport.GetComponent<RectTransform>();

            GameObject content = CreateRect("Content", viewport.transform);
            RectTransform cRt = content.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.sizeDelta = Vector2.zero;
            var vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 14f;
            vlg.padding = new RectOffset(4, 4, 4, 8);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = cRt;

            return content.transform;
        }

        private static NewsCardItemView BuildNewsCardTemplate(Transform parent)
        {
            Image card = CreateRoundedImage("NewsCardTemplate", parent, InvestorProTheme.CardSlate, _cardSprite);
            var cardLe = card.gameObject.AddComponent<LayoutElement>();
            cardLe.minHeight = 216f;
            cardLe.preferredHeight = 216f;

            Image border = CreateRoundedImage("Border", card.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
            StretchFull(border.rectTransform);
            border.raycastTarget = false;

            Image accentBar = CreateImage("AccentBar", card.transform, InvestorProTheme.AccentCyanBright, null);
            accentBar.rectTransform.anchorMin = new Vector2(0f, 0f);
            accentBar.rectTransform.anchorMax = new Vector2(0f, 1f);
            accentBar.rectTransform.pivot = new Vector2(0f, 0.5f);
            accentBar.rectTransform.sizeDelta = new Vector2(5f, 0f);

            Image badgeBg = CreateRoundedImage("TierBadge", card.transform, InvestorProTheme.BadgeSafeBg, _pillSprite);
            badgeBg.rectTransform.anchorMin = new Vector2(0f, 1f);
            badgeBg.rectTransform.anchorMax = new Vector2(0f, 1f);
            badgeBg.rectTransform.pivot = new Vector2(0f, 1f);
            badgeBg.rectTransform.anchoredPosition = new Vector2(22f, -16f);
            badgeBg.rectTransform.sizeDelta = new Vector2(124f, 26f);
            TMP_Text badgeTxt = CreateText("Label", badgeBg.transform, "[SECTOR]", 12f, FontStyles.Bold, InvestorProTheme.BadgeSafeText, TextAlignmentOptions.Center);
            StretchFull(badgeTxt.rectTransform);

            TMP_Text tsTxt = CreateText("Timestamp", card.transform, "Today, 6:00 AM", 13f, FontStyles.Normal, InvestorProTheme.TextSubtle, TextAlignmentOptions.MidlineRight);
            tsTxt.rectTransform.anchorMin = new Vector2(0.4f, 1f);
            tsTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            tsTxt.rectTransform.pivot = new Vector2(1f, 1f);
            tsTxt.rectTransform.anchoredPosition = new Vector2(-20f, -16f);
            tsTxt.rectTransform.sizeDelta = new Vector2(0f, 26f);

            TMP_Text headlineTxt = CreateText("Headline", card.transform, "Headline goes here", 19f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.TopLeft);
            headlineTxt.rectTransform.anchorMin = new Vector2(0f, 1f);
            headlineTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            headlineTxt.rectTransform.pivot = new Vector2(0f, 1f);
            headlineTxt.rectTransform.anchoredPosition = new Vector2(22f, -48f);
            headlineTxt.rectTransform.sizeDelta = new Vector2(-44f, 48f);
            headlineTxt.overflowMode = TextOverflowModes.Ellipsis;

            TMP_Text bodyTxt = CreateText("Body", card.transform, "Summary sentence goes here.", 15f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.TopLeft);
            bodyTxt.rectTransform.anchorMin = new Vector2(0f, 1f);
            bodyTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            bodyTxt.rectTransform.pivot = new Vector2(0f, 1f);
            bodyTxt.rectTransform.anchoredPosition = new Vector2(22f, -100f);
            bodyTxt.rectTransform.sizeDelta = new Vector2(-44f, 54f);
            bodyTxt.overflowMode = TextOverflowModes.Ellipsis;

            GameObject pillsGo = CreateRect("Pills", card.transform);
            RectTransform pRt = pillsGo.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0f, 0f);
            pRt.anchorMax = new Vector2(1f, 0f);
            pRt.pivot = new Vector2(0f, 0f);
            pRt.anchoredPosition = new Vector2(22f, 16f);
            pRt.sizeDelta = new Vector2(-204f, 34f);
            var pHlg = pillsGo.AddComponent<HorizontalLayoutGroup>();
            pHlg.spacing = 10f;
            pHlg.childAlignment = TextAnchor.MiddleLeft;
            pHlg.childControlWidth = true;
            pHlg.childControlHeight = true;
            pHlg.childForceExpandWidth = false;
            pHlg.childForceExpandHeight = false;

            Button viewStockBtn = CreateCompactButton("ViewStockBtn", card.transform, "View Stock", 150f, InvestorProTheme.AccentCyan, InvestorProTheme.TextPrimary, 14f, out _, out _);
            RectTransform vsRt = viewStockBtn.GetComponent<RectTransform>();
            vsRt.anchorMin = new Vector2(1f, 0f);
            vsRt.anchorMax = new Vector2(1f, 0f);
            vsRt.pivot = new Vector2(1f, 0f);
            vsRt.anchoredPosition = new Vector2(-20f, 16f);
            vsRt.sizeDelta = new Vector2(150f, 34f);

            Button filterSectorBtn = CreateCompactButton("FilterSectorBtn", card.transform, "Filter Sector", 150f, InvestorProTheme.InfoBtnBg, InvestorProTheme.AccentCyanBright, 14f, out _, out TMP_Text fsLbl);
            RectTransform fsRt = filterSectorBtn.GetComponent<RectTransform>();
            fsRt.anchorMin = new Vector2(1f, 0f);
            fsRt.anchorMax = new Vector2(1f, 0f);
            fsRt.pivot = new Vector2(1f, 0f);
            fsRt.anchoredPosition = new Vector2(-20f, 16f);
            fsRt.sizeDelta = new Vector2(150f, 34f);

            var itemView = card.gameObject.AddComponent<NewsCardItemView>();
            var so = new SerializedObject(itemView);
            so.FindProperty("accentBar").objectReferenceValue = accentBar;
            so.FindProperty("tierBadgeImage").objectReferenceValue = badgeBg;
            so.FindProperty("tierBadgeText").objectReferenceValue = badgeTxt;
            so.FindProperty("timestampText").objectReferenceValue = tsTxt;
            so.FindProperty("headlineText").objectReferenceValue = headlineTxt;
            so.FindProperty("bodyText").objectReferenceValue = bodyTxt;
            so.FindProperty("pillsContainer").objectReferenceValue = pillsGo.transform;
            so.FindProperty("viewStockButton").objectReferenceValue = viewStockBtn;
            so.FindProperty("filterSectorButton").objectReferenceValue = filterSectorBtn;
            so.FindProperty("filterSectorLabel").objectReferenceValue = fsLbl;
            so.ApplyModifiedPropertiesWithoutUndo();

            return itemView;
        }

        private static GameObject CreatePillsContainer(string name, Transform parent)
        {
            GameObject go = CreateRect(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(36f, 34f);
            rt.sizeDelta = new Vector2(-236f, 84f);

            var grid = go.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(265f, 38f);
            grid.spacing = new Vector2(12f, 8f);
            grid.constraint = GridLayoutGroup.Constraint.Flexible;
            return go;
        }

        private static BreakingNewsToastView BuildBreakingToast(Transform parent)
        {
            GameObject toastGo = CreateRect("BreakingNewsToast", parent);
            RectTransform rt = toastGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-28f, 84f);
            rt.sizeDelta = new Vector2(560f, 182f);

            Image bg = toastGo.AddComponent<Image>();
            bg.sprite = _cardSprite;
            bg.type = Image.Type.Sliced;
            bg.color = InvestorProTheme.CardSlateAlt;

            Image border = CreateRoundedImage("Border", toastGo.transform, InvestorProTheme.WarningAmber, _borderedCardSprite);
            StretchFull(border.rectTransform);
            border.raycastTarget = false;

            Image stripe = CreateImage("LeftStripe", toastGo.transform, InvestorProTheme.WarningAmber, null);
            stripe.rectTransform.anchorMin = new Vector2(0f, 0f);
            stripe.rectTransform.anchorMax = new Vector2(0f, 1f);
            stripe.rectTransform.pivot = new Vector2(0f, 0.5f);
            stripe.rectTransform.sizeDelta = new Vector2(6f, 0f);

            TMP_Text badge = CreateText("BadgeTime", toastGo.transform, "BREAKING NEWS  |  11:15 AM", 15f, FontStyles.Bold, InvestorProTheme.WarningAmber, TextAlignmentOptions.MidlineLeft);
            badge.rectTransform.anchorMin = new Vector2(0f, 1f);
            badge.rectTransform.anchorMax = new Vector2(1f, 1f);
            badge.rectTransform.pivot = new Vector2(0f, 1f);
            badge.rectTransform.anchoredPosition = new Vector2(26f, -14f);
            badge.rectTransform.sizeDelta = new Vector2(-78f, 26f);

            Button dismissBtn = CreateCompactButton("DismissBtn", toastGo.transform, "X", 34f, InvestorProTheme.BarNavy, InvestorProTheme.TextMuted, 16f, out _, out _);
            RectTransform dRt = dismissBtn.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(1f, 1f);
            dRt.anchorMax = new Vector2(1f, 1f);
            dRt.pivot = new Vector2(1f, 1f);
            dRt.anchoredPosition = new Vector2(-12f, -10f);
            dRt.sizeDelta = new Vector2(34f, 34f);

            TMP_Text headline = CreateText("Headline", toastGo.transform, "Breaking News Headline", 19f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.TopLeft);
            headline.rectTransform.anchorMin = new Vector2(0f, 1f);
            headline.rectTransform.anchorMax = new Vector2(1f, 1f);
            headline.rectTransform.pivot = new Vector2(0f, 1f);
            headline.rectTransform.anchoredPosition = new Vector2(26f, -44f);
            headline.rectTransform.sizeDelta = new Vector2(-50f, 52f);
            headline.overflowMode = TextOverflowModes.Ellipsis;

            TMP_Text sectors = CreateText("SectorsSummary", toastGo.transform, "Affected: +Technology", 15f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            sectors.rectTransform.anchorMin = new Vector2(0f, 0f);
            sectors.rectTransform.anchorMax = new Vector2(1f, 0f);
            sectors.rectTransform.pivot = new Vector2(0f, 0f);
            sectors.rectTransform.anchoredPosition = new Vector2(26f, 58f);
            sectors.rectTransform.sizeDelta = new Vector2(-50f, 24f);
            sectors.overflowMode = TextOverflowModes.Ellipsis;

            Button viewBtn = CreateCompactButton("ViewNewsBtn", toastGo.transform, "View in Today's News", 220f, InvestorProTheme.AccentCyan, InvestorProTheme.TextPrimary, 15f, out _, out _);
            RectTransform vRt = viewBtn.GetComponent<RectTransform>();
            vRt.anchorMin = new Vector2(0f, 0f);
            vRt.anchorMax = new Vector2(0f, 0f);
            vRt.pivot = new Vector2(0f, 0f);
            vRt.anchoredPosition = new Vector2(26f, 14f);
            vRt.sizeDelta = new Vector2(220f, 36f);

            var toastView = toastGo.AddComponent<BreakingNewsToastView>();
            var so = new SerializedObject(toastView);
            so.FindProperty("badgeTimeText").objectReferenceValue = badge;
            so.FindProperty("headlineText").objectReferenceValue = headline;
            so.FindProperty("sectorsSummaryText").objectReferenceValue = sectors;
            so.FindProperty("viewNewsButton").objectReferenceValue = viewBtn;
            so.FindProperty("dismissButton").objectReferenceValue = dismissBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            return toastView;
        }

        private static TMP_InputField CreateSearchInput(Transform parent, out Button clearBtn)
        {
            GameObject inputGo = CreateRect("SearchInput", parent);
            Image bg = inputGo.AddComponent<Image>();
            bg.sprite = _pillSprite;
            bg.type = Image.Type.Sliced;
            bg.color = InvestorProTheme.BarNavy;

            Image border = CreateRoundedImage("Border", inputGo.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
            StretchFull(border.rectTransform);
            border.raycastTarget = false;

            GameObject textArea = CreateRect("Text Area", inputGo.transform);
            RectTransform taRt = textArea.GetComponent<RectTransform>();
            taRt.anchorMin = Vector2.zero;
            taRt.anchorMax = Vector2.one;
            taRt.offsetMin = new Vector2(18f, 4f);
            taRt.offsetMax = new Vector2(-46f, -4f);
            textArea.AddComponent<RectMask2D>();

            TMP_Text placeholder = CreateText("Placeholder", textArea.transform, "Search company name or ticker...", 17f, FontStyles.Italic, InvestorProTheme.TextSubtle, TextAlignmentOptions.MidlineLeft);
            StretchFull(placeholder.rectTransform);

            TMP_Text text = CreateText("Text", textArea.transform, string.Empty, 17f, FontStyles.Normal, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            StretchFull(text.rectTransform);

            clearBtn = CreateCompactButton("ClearSearchBtn", inputGo.transform, "X", 30f, InvestorProTheme.CardSlateAlt, InvestorProTheme.TextMuted, 14f, out _, out _);
            RectTransform cbRt = clearBtn.GetComponent<RectTransform>();
            cbRt.anchorMin = new Vector2(1f, 0.5f);
            cbRt.anchorMax = new Vector2(1f, 0.5f);
            cbRt.pivot = new Vector2(1f, 0.5f);
            cbRt.anchoredPosition = new Vector2(-8f, 0f);
            cbRt.sizeDelta = new Vector2(30f, 30f);
            clearBtn.gameObject.SetActive(false);

            var input = inputGo.AddComponent<TMP_InputField>();
            input.targetGraphic = bg;
            input.textViewport = taRt;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.fontAsset = _font;
            input.pointSize = 17f;
            return input;
        }

        private static void BuildSandboxScene(GameObject prefab, ulong breakingSeed)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Orthographic camera framing 1.92 x 1.08 world-unit monitor perfectly at 16:9
            var camGo = new GameObject("Main Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.orthographic = true;
            cam.orthographicSize = 0.54f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.04f, 0.08f, 1f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 50f;
            camGo.transform.position = new Vector3(0f, 0f, -5f);
            camGo.transform.rotation = Quaternion.identity;
            camGo.AddComponent<AudioListener>();

            // EventSystem using new Input System
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // MarketSessionController
            MarketSessionController sessionCtrl = CreateSessionControllerObject(breakingSeed);

            // InvestorPro World Space UI instance
            var uiInstance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            uiInstance.transform.position = Vector3.zero;
            uiInstance.transform.rotation = Quaternion.identity;
            uiInstance.transform.localScale = new Vector3(0.001f, 0.001f, 0.001f);

            var monitorCtrl = uiInstance.GetComponent<InvestorProMonitorController>();
            var so = new SerializedObject(monitorCtrl);
            so.FindProperty("sessionController").objectReferenceValue = sessionCtrl;
            so.FindProperty("worldCanvas").objectReferenceValue = uiInstance.GetComponent<Canvas>();
            so.ApplyModifiedPropertiesWithoutUndo();

            uiInstance.GetComponent<Canvas>().worldCamera = cam;

            EditorSceneManager.SaveScene(scene, SandboxScenePath);
            Debug.Log($"[InvestorProUiBuilder] Saved sandbox scene {SandboxScenePath}");
        }

        private static void MountPrefabInSampleScene(GameObject prefab, ulong breakingSeed)
        {
            Scene sample = EditorSceneManager.OpenScene(SampleScenePath, OpenSceneMode.Single);

            MarketSessionController sessionCtrl = UnityEngine.Object.FindAnyObjectByType<MarketSessionController>();
            if (sessionCtrl == null)
            {
                sessionCtrl = CreateSessionControllerObject(0UL); // Randomized/default seed in SampleScene
            }
            else
            {
                var sessSo = new SerializedObject(sessionCtrl);
                sessSo.FindProperty("randomSeed").longValue = 0L;
                sessSo.ApplyModifiedPropertiesWithoutUndo();
            }

            GameObject monitorGo = GameObject.Find("Monitor_Apt_01");
            if (monitorGo == null)
            {
                Debug.LogWarning("[InvestorProUiBuilder] Monitor_Apt_01 not found in SampleScene; skipping mount.");
                EditorSceneManager.SaveScene(sample);
                return;
            }

            Transform screenTr = monitorGo.transform.Find("Screen");
            Transform targetParent = screenTr != null ? screenTr : monitorGo.transform;

            // Remove previous mount if re-running builder
            Transform existing = targetParent.Find("InvestorProMonitorUI");
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            var uiInstance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, targetParent);
            uiInstance.name = "InvestorProMonitorUI";

            GameObject anchorGo = GameObject.Find("MonitorCameraAnchor");
            Vector3 toCameraWorld = anchorGo != null
                ? (anchorGo.transform.position - targetParent.position).normalized
                : -targetParent.forward;

            // Compute fitted size from Screen MeshFilter bounds
            var mf = targetParent.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                Bounds b = mf.sharedMesh.bounds;
                Vector3 localExtents = b.size;
                Vector3 localToCam = targetParent.InverseTransformDirection(toCameraWorld).normalized;

                // Determine the axis facing the camera (largest absolute component of localToCam)
                float ax = Mathf.Abs(localToCam.x);
                float ay = Mathf.Abs(localToCam.y);
                float az = Mathf.Abs(localToCam.z);

                Vector3 faceNormalLocal;
                float faceHalfThickness;
                float widthWorld;
                float heightWorld;
                Vector3 lossy = targetParent.lossyScale;

                if (ax >= ay && ax >= az)
                {
                    faceNormalLocal = new Vector3(Mathf.Sign(localToCam.x), 0f, 0f);
                    faceHalfThickness = localExtents.x * 0.5f;
                    widthWorld = localExtents.z * Mathf.Abs(lossy.z);
                    heightWorld = localExtents.y * Mathf.Abs(lossy.y);
                }
                else if (ay >= ax && ay >= az)
                {
                    faceNormalLocal = new Vector3(0f, Mathf.Sign(localToCam.y), 0f);
                    faceHalfThickness = localExtents.y * 0.5f;
                    widthWorld = localExtents.x * Mathf.Abs(lossy.x);
                    heightWorld = localExtents.z * Mathf.Abs(lossy.z);
                }
                else
                {
                    faceNormalLocal = new Vector3(0f, 0f, Mathf.Sign(localToCam.z));
                    faceHalfThickness = localExtents.z * 0.5f;
                    widthWorld = localExtents.x * Mathf.Abs(lossy.x);
                    heightWorld = localExtents.y * Mathf.Abs(lossy.y);
                }

                // Slightly inset inside bezel (96%) and push 2mm in front of screen face
                Vector3 worldNormal = targetParent.TransformDirection(faceNormalLocal).normalized;
                Vector3 worldCenter = targetParent.TransformPoint(b.center) + worldNormal * (faceHalfThickness * Mathf.Abs(GetAxisScale(lossy, faceNormalLocal)) + 0.002f);

                // In Unity UI World Space Canvas, the visible front faces -Z (away from viewer's +Z forward).
                uiInstance.transform.position = worldCenter;
                uiInstance.transform.rotation = Quaternion.LookRotation(-worldNormal, Vector3.up);

                float scaleX = (widthWorld * 0.96f) / 1920f;
                float scaleY = (heightWorld * 0.96f) / 1080f;
                float uniformScale = Mathf.Min(scaleX, scaleY);
                if (uniformScale <= 0.00001f) uniformScale = 0.00025f;

                Vector3 parentLossy = targetParent.lossyScale;
                uiInstance.transform.localScale = new Vector3(
                    uniformScale / Mathf.Max(0.0001f, Mathf.Abs(parentLossy.x)),
                    uniformScale / Mathf.Max(0.0001f, Mathf.Abs(parentLossy.y)),
                    uniformScale / Mathf.Max(0.0001f, Mathf.Abs(parentLossy.z)));

                Debug.Log($"[InvestorProUiBuilder] Mounted InvestorProMonitorUI on {targetParent.name}: worldSize=({widthWorld:F3}x{heightWorld:F3}m), uniformScale={uniformScale:F6}, pos={worldCenter}");
            }
            else
            {
                uiInstance.transform.localPosition = new Vector3(0f, 0f, -0.002f);
                uiInstance.transform.localRotation = Quaternion.identity;
                uiInstance.transform.localScale = new Vector3(0.00025f, 0.00025f, 0.00025f);
            }

            var monitorCtrl = uiInstance.GetComponent<InvestorProMonitorController>();
            var so = new SerializedObject(monitorCtrl);
            so.FindProperty("sessionController").objectReferenceValue = sessionCtrl;
            so.FindProperty("worldCanvas").objectReferenceValue = uiInstance.GetComponent<Canvas>();
            so.ApplyModifiedPropertiesWithoutUndo();

            if (Camera.main != null)
            {
                uiInstance.GetComponent<Canvas>().worldCamera = Camera.main;
            }

            EditorSceneManager.SaveScene(sample);
            Debug.Log("[InvestorProUiBuilder] Saved SampleScene.unity with mounted InvestorProMonitorUI.");
        }

        private static float GetAxisScale(Vector3 scale, Vector3 localAxis)
        {
            if (Mathf.Abs(localAxis.x) > 0.5f) return scale.x;
            if (Mathf.Abs(localAxis.y) > 0.5f) return scale.y;
            return scale.z;
        }

        private static MarketSessionController CreateSessionControllerObject(ulong breakingSeed)
        {
            var go = new GameObject("MarketSessionController");
            var clockCtrl = go.AddComponent<SimulationClockController>();
            var ctrl = go.AddComponent<MarketSessionController>();

            var so = new SerializedObject(ctrl);
            so.FindProperty("companyDatabase").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CompanyDatabase>(CompanyAssetPath);
            so.FindProperty("newsDatabase").objectReferenceValue = AssetDatabase.LoadAssetAtPath<NewsDatabase>(NewsAssetPath);
            so.FindProperty("balanceConfig").objectReferenceValue = AssetDatabase.LoadAssetAtPath<MarketBalanceConfig>(BalanceAssetPath);
            so.FindProperty("clockController").objectReferenceValue = clockCtrl;
            so.FindProperty("autoInitializeOnAwake").boolValue = true;
            so.FindProperty("startYear").intValue = 2025;
            so.FindProperty("startMonth").intValue = 6;
            so.FindProperty("startDay").intValue = 2;
            so.FindProperty("randomSeed").longValue = (long)breakingSeed;
            so.ApplyModifiedPropertiesWithoutUndo();

            return ctrl;
        }

        private static GameObject CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static Image CreateImage(string name, Transform parent, Color color, Sprite sprite)
        {
            GameObject go = CreateRect(name, parent);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.sprite = sprite;
            return img;
        }

        private static Image CreateRoundedImage(string name, Transform parent, Color color, Sprite sprite)
        {
            Image img = CreateImage(name, parent, color, sprite);
            img.type = Image.Type.Sliced;
            return img;
        }

        private static TMP_Text CreateText(string name, Transform parent, string text, float size, FontStyles style, Color color, TextAlignmentOptions align)
        {
            GameObject go = CreateRect(name, parent);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.font = _font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            return tmp;
        }

        private static Button CreateCompactButton(
            string name,
            Transform parent,
            string labelText,
            float width,
            Color bgColor,
            Color fgColor,
            float fontSize,
            out Image bg,
            out TMP_Text label)
        {
            GameObject go = CreateRect(name, parent);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(width, 38f);
            bg = go.AddComponent<Image>();
            bg.sprite = _pillSprite;
            bg.type = Image.Type.Sliced;
            bg.color = bgColor;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;

            label = CreateText("Label", go.transform, labelText, fontSize, FontStyles.Bold, fgColor, TextAlignmentOptions.Center);
            StretchFull(label.rectTransform);
            label.raycastTarget = false;
            return btn;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
