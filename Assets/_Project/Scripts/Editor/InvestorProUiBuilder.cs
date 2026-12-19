using System;
using System.Collections.Generic;
using System.IO;
using StockSim.Core.Clock;
using StockSim.Core.Market;
using StockSim.Core.News;
using StockSim.Data;
using StockSim.Runtime.Session;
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
        private const string TmpFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        private static Sprite _cardSprite => AssetDatabase.LoadAssetAtPath<Sprite>(SpritesFolder + "/UI_Card_Rounded.png");
        private static Sprite _pillSprite => AssetDatabase.LoadAssetAtPath<Sprite>(SpritesFolder + "/UI_Pill_Rounded.png");
        private static Sprite _circleSprite => AssetDatabase.LoadAssetAtPath<Sprite>(SpritesFolder + "/UI_Circle_Dot.png");
        private static Sprite _borderedCardSprite => AssetDatabase.LoadAssetAtPath<Sprite>(SpritesFolder + "/UI_Border_Rounded.png");
        private static TMP_FontAsset _font => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpFontPath);

        [MenuItem("StockSim/Phase 2A/Build InvestorPro UI + Sandbox + Mount")]
        public static void BuildAll()
        {
            EnsureFolders();
            GenerateAndImportSprites();
            if (_font == null)
            {
                throw new InvalidOperationException("TMP font missing at " + TmpFontPath);
            }

            ulong breakingSeed = FindSeedWithDay1BreakingNews();
            Debug.Log($"[InvestorProUiBuilder] Selected deterministic Day-1 Breaking News seed: {breakingSeed}");

            GameObject prefab = BuildMonitorPrefab();
            BuildSandboxScene(prefab, breakingSeed);
            MountPrefabInSampleScene(prefab, breakingSeed);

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

            // Tab 2: Trading Placeholder
            PlaceholderTabView tradingTab = BuildPlaceholderTab(
                body.transform,
                "TradingTabPlaceholder",
                "Trading  -  Phase 2B",
                "Live intraday price graph, timeline controls, and Buy / Sell order ticket will be connected here.",
                trackSelected: true);

            // Tab 3: Portfolio Placeholder
            PlaceholderTabView portfolioTab = BuildPlaceholderTab(
                body.transform,
                "PortfolioTabPlaceholder",
                "Portfolio  -  Phase 2B",
                "Active positions, cost basis, unrealized P/L, and Safe-tier monthly dividend summary will be connected here.",
                trackSelected: false);

            // Tab 4: Today's News
            TodaysNewsTabView newsTab = BuildTodaysNewsTab(body.transform);

            // Breaking News Toast Overlay (bottom-right above footer)
            BreakingNewsToastView toastView = BuildBreakingToast(root.transform);

            // Wire InvestorProMonitorController serialized fields
            var so = new SerializedObject(controller);
            so.FindProperty("worldCanvas").objectReferenceValue = canvas;
            so.FindProperty("headerView").objectReferenceValue = headerView;
            so.FindProperty("footerView").objectReferenceValue = footerView;
            so.FindProperty("companiesTab").objectReferenceValue = companiesTab;
            so.FindProperty("tradingPlaceholder").objectReferenceValue = tradingTab;
            so.FindProperty("portfolioPlaceholder").objectReferenceValue = portfolioTab;
            so.FindProperty("todaysNewsTab").objectReferenceValue = newsTab;
            so.FindProperty("breakingToast").objectReferenceValue = toastView;
            so.ApplyModifiedPropertiesWithoutUndo();

            tradingTab.gameObject.SetActive(false);
            portfolioTab.gameObject.SetActive(false);
            newsTab.gameObject.SetActive(false);
            toastView.gameObject.SetActive(false);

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
            rightRt.sizeDelta = new Vector2(540f, 92f);

            // Top Row: Date | Time | Status Dot + Label
            TMP_Text dateTxt = CreateText("DateText", rightGo.transform, "Mon, 02 Jun 2025", 18f, FontStyles.Normal, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineRight);
            dateTxt.rectTransform.anchorMin = new Vector2(0f, 0.56f);
            dateTxt.rectTransform.anchorMax = new Vector2(0.43f, 0.98f);
            dateTxt.rectTransform.offsetMin = Vector2.zero;
            dateTxt.rectTransform.offsetMax = Vector2.zero;

            TMP_Text timeTxt = CreateText("TimeText", rightGo.transform, "6:00 AM", 19f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineRight);
            timeTxt.rectTransform.anchorMin = new Vector2(0.44f, 0.56f);
            timeTxt.rectTransform.anchorMax = new Vector2(0.67f, 0.98f);
            timeTxt.rectTransform.offsetMin = Vector2.zero;
            timeTxt.rectTransform.offsetMax = Vector2.zero;

            Image statusDot = CreateImage("StatusDot", rightGo.transform, InvestorProTheme.WarningAmber, _circleSprite);
            statusDot.rectTransform.anchorMin = new Vector2(0.705f, 0.77f);
            statusDot.rectTransform.anchorMax = new Vector2(0.705f, 0.77f);
            statusDot.rectTransform.sizeDelta = new Vector2(13f, 13f);

            TMP_Text statusTxt = CreateText("StatusText", rightGo.transform, "Pre-Market", 18f, FontStyles.Bold, InvestorProTheme.WarningAmber, TextAlignmentOptions.MidlineLeft);
            statusTxt.rectTransform.anchorMin = new Vector2(0.73f, 0.56f);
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
            searchRt.sizeDelta = new Vector2(-310f, 42f);

            TMP_Text countLabel = CreateText("MatchCount", filterCard.transform, "Showing 50 of 50 companies", 16f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineRight);
            countLabel.rectTransform.anchorMin = new Vector2(1f, 1f);
            countLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            countLabel.rectTransform.pivot = new Vector2(1f, 1f);
            countLabel.rectTransform.anchoredPosition = new Vector2(-18f, -12f);
            countLabel.rectTransform.sizeDelta = new Vector2(265f, 42f);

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

            // Column Header (44px)
            float[] colWidths = { 430f, 110f, 220f, 140f, 150f, 175f, 165f, 175f, 165f }; // sum = 1730px + spacing/padding fits nicely in 1852px
            string[] colNames = { "Company Name", "Ticker", "Sector", "Risk Tier", "Cap Size", "Live Price", "Day %", "Monthly Div.", "Action" };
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

            // Action cell with Trade button
            GameObject actCell = CreateRect("ActionCell", rowGo.transform);
            actCell.GetComponent<RectTransform>().sizeDelta = new Vector2(colWidths[8], 44f);
            Button tradeBtn = CreateCompactButton("TradeBtn", actCell.transform, "Trade", 112f, InvestorProTheme.AccentCyan, InvestorProTheme.TextPrimary, 16f, out _, out _);
            RectTransform tRt = tradeBtn.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0.5f, 0.5f);
            tRt.anchorMax = new Vector2(0.5f, 0.5f);
            tRt.sizeDelta = new Vector2(112f, 34f);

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
            so.FindProperty("tradeButton").objectReferenceValue = tradeBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            return rowView;
        }

        private static PlaceholderTabView BuildPlaceholderTab(Transform parent, string name, string title, string subtitle, bool trackSelected)
        {
            GameObject go = CreateRect(name, parent);
            StretchFull(go.GetComponent<RectTransform>());
            var view = go.AddComponent<PlaceholderTabView>();

            Image card = CreateRoundedImage("PlaceholderCard", go.transform, InvestorProTheme.CardSlate, _cardSprite);
            RectTransform cRt = card.rectTransform;
            cRt.anchorMin = new Vector2(0.5f, 0.5f);
            cRt.anchorMax = new Vector2(0.5f, 0.5f);
            cRt.sizeDelta = new Vector2(960f, 360f);

            Image border = CreateRoundedImage("Border", card.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
            StretchFull(border.rectTransform);
            border.raycastTarget = false;

            TMP_Text t = CreateText("Title", card.transform, title, 40f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.Center);
            t.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            t.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            t.rectTransform.anchoredPosition = new Vector2(0f, 70f);
            t.rectTransform.sizeDelta = new Vector2(-80f, 60f);

            TMP_Text sub = CreateText("Subtitle", card.transform, subtitle, 21f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.Center);
            sub.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            sub.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            sub.rectTransform.anchoredPosition = new Vector2(0f, 0f);
            sub.rectTransform.sizeDelta = new Vector2(-100f, 72f);

            TMP_Text sel = null;
            if (trackSelected)
            {
                Image selPill = CreateRoundedImage("SelectedCompanyBox", card.transform, InvestorProTheme.BarNavy, _cardSprite);
                selPill.rectTransform.anchorMin = new Vector2(0.5f, 0f);
                selPill.rectTransform.anchorMax = new Vector2(0.5f, 0f);
                selPill.rectTransform.pivot = new Vector2(0.5f, 0f);
                selPill.rectTransform.anchoredPosition = new Vector2(0f, 34f);
                selPill.rectTransform.sizeDelta = new Vector2(820f, 84f);

                sel = CreateText("SelectedCompanyText", selPill.transform, "Selected Company: -", 19f, FontStyles.Bold, InvestorProTheme.AccentCyanBright, TextAlignmentOptions.Center);
                StretchFull(sel.rectTransform);
            }

            var so = new SerializedObject(view);
            so.FindProperty("titleText").objectReferenceValue = t;
            so.FindProperty("subtitleText").objectReferenceValue = sub;
            so.FindProperty("selectedCompanyText").objectReferenceValue = sel;
            so.FindProperty("trackSelectedCompany").boolValue = trackSelected;
            so.ApplyModifiedPropertiesWithoutUndo();

            return view;
        }

        private static TodaysNewsTabView BuildTodaysNewsTab(Transform parent)
        {
            GameObject go = CreateRect("TodaysNewsTab", parent);
            StretchFull(go.GetComponent<RectTransform>());
            var view = go.AddComponent<TodaysNewsTabView>();

            // Weekday 2-column layout (Morning News left, Breaking News right)
            GameObject weekdayGo = CreateRect("WeekdayContainer", go.transform);
            StretchFull(weekdayGo.GetComponent<RectTransform>());

            var hlg = weekdayGo.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 24f;
            hlg.padding = new RectOffset(0, 0, 8, 8);
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            // Morning News Card
            Image morningCard = CreateRoundedImage("MorningNewsCard", weekdayGo.transform, InvestorProTheme.CardSlate, _cardSprite);
            Image mBorder = CreateRoundedImage("Border", morningCard.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
            StretchFull(mBorder.rectTransform);
            mBorder.raycastTarget = false;

            Image mAccent = CreateImage("TopAccent", morningCard.transform, InvestorProTheme.AccentCyanBright, null);
            mAccent.rectTransform.anchorMin = new Vector2(0f, 1f);
            mAccent.rectTransform.anchorMax = new Vector2(1f, 1f);
            mAccent.rectTransform.pivot = new Vector2(0.5f, 1f);
            mAccent.rectTransform.sizeDelta = new Vector2(0f, 5f);

            Image mBadge = CreateRoundedImage("Badge", morningCard.transform, InvestorProTheme.BadgeSafeBg, _pillSprite);
            mBadge.rectTransform.anchorMin = new Vector2(0f, 1f);
            mBadge.rectTransform.anchorMax = new Vector2(0f, 1f);
            mBadge.rectTransform.pivot = new Vector2(0f, 1f);
            mBadge.rectTransform.anchoredPosition = new Vector2(36f, -34f);
            mBadge.rectTransform.sizeDelta = new Vector2(190f, 34f);
            TMP_Text mBadgeTxt = CreateText("Text", mBadge.transform, "MORNING NEWS", 15f, FontStyles.Bold, InvestorProTheme.BadgeSafeText, TextAlignmentOptions.Center);
            StretchFull(mBadgeTxt.rectTransform);

            TMP_Text mTime = CreateText("Timestamp", morningCard.transform, "Today, 6:00 AM  |  Morning News", 18f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            mTime.rectTransform.anchorMin = new Vector2(0f, 1f);
            mTime.rectTransform.anchorMax = new Vector2(1f, 1f);
            mTime.rectTransform.pivot = new Vector2(0f, 1f);
            mTime.rectTransform.anchoredPosition = new Vector2(36f, -84f);
            mTime.rectTransform.sizeDelta = new Vector2(-72f, 32f);

            TMP_Text mHeadline = CreateText("Headline", morningCard.transform, "Morning Headline", 32f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.TopLeft);
            mHeadline.rectTransform.anchorMin = new Vector2(0f, 1f);
            mHeadline.rectTransform.anchorMax = new Vector2(1f, 1f);
            mHeadline.rectTransform.pivot = new Vector2(0f, 1f);
            mHeadline.rectTransform.anchoredPosition = new Vector2(36f, -134f);
            mHeadline.rectTransform.sizeDelta = new Vector2(-72f, 125f);

            Image mDiv = CreateImage("Divider", morningCard.transform, InvestorProTheme.BorderSubtle, null);
            mDiv.rectTransform.anchorMin = new Vector2(0f, 1f);
            mDiv.rectTransform.anchorMax = new Vector2(1f, 1f);
            mDiv.rectTransform.pivot = new Vector2(0.5f, 1f);
            mDiv.rectTransform.anchoredPosition = new Vector2(0f, -276f);
            mDiv.rectTransform.sizeDelta = new Vector2(-72f, 2f);

            TMP_Text mBody = CreateText("Body", morningCard.transform, "Morning report body text.", 22f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.TopLeft);
            mBody.rectTransform.anchorMin = new Vector2(0f, 0f);
            mBody.rectTransform.anchorMax = new Vector2(1f, 1f);
            mBody.rectTransform.offsetMin = new Vector2(36f, 175f);
            mBody.rectTransform.offsetMax = new Vector2(-36f, -306f);
            mBody.lineSpacing = 8f;

            TMP_Text mSecLbl = CreateText("AffectedLabel", morningCard.transform, "AFFECTED SECTORS", 14f, FontStyles.Bold, InvestorProTheme.TextSubtle, TextAlignmentOptions.MidlineLeft);
            mSecLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            mSecLbl.rectTransform.anchorMax = new Vector2(1f, 0f);
            mSecLbl.rectTransform.pivot = new Vector2(0f, 0f);
            mSecLbl.rectTransform.anchoredPosition = new Vector2(36f, 124f);
            mSecLbl.rectTransform.sizeDelta = new Vector2(-72f, 26f);

            GameObject mPills = CreatePillsContainer("MorningPills", morningCard.transform);

            // Breaking News Card
            Image breakingCard = CreateRoundedImage("BreakingNewsCard", weekdayGo.transform, InvestorProTheme.CardSlate, _cardSprite);
            Image bBorder = CreateRoundedImage("Border", breakingCard.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
            StretchFull(bBorder.rectTransform);
            bBorder.raycastTarget = false;

            Image bAccent = CreateImage("TopAccent", breakingCard.transform, InvestorProTheme.WarningAmber, null);
            bAccent.rectTransform.anchorMin = new Vector2(0f, 1f);
            bAccent.rectTransform.anchorMax = new Vector2(1f, 1f);
            bAccent.rectTransform.pivot = new Vector2(0.5f, 1f);
            bAccent.rectTransform.sizeDelta = new Vector2(0f, 5f);

            // Breaking Empty State
            GameObject emptyGo = CreateRect("BreakingEmptyState", breakingCard.transform);
            StretchFull(emptyGo.GetComponent<RectTransform>());
            TMP_Text emptyTitle = CreateText("EmptyTitle", emptyGo.transform, "No Breaking News Yet Today", 28f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.Center);
            emptyTitle.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            emptyTitle.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            emptyTitle.rectTransform.anchoredPosition = new Vector2(0f, 24f);
            emptyTitle.rectTransform.sizeDelta = new Vector2(-80f, 48f);

            TMP_Text emptySub = CreateText("EmptySubtitle", emptyGo.transform, "Live mid-day market bulletins may break between 10:00 AM and 1:00 PM on trading days.", 20f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.Center);
            emptySub.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            emptySub.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            emptySub.rectTransform.anchoredPosition = new Vector2(0f, -38f);
            emptySub.rectTransform.sizeDelta = new Vector2(-120f, 70f);

            // Breaking Active State
            GameObject bContent = CreateRect("BreakingContentState", breakingCard.transform);
            StretchFull(bContent.GetComponent<RectTransform>());

            Image bBadge = CreateRoundedImage("Badge", bContent.transform, InvestorProTheme.BadgeSteadyBg, _pillSprite);
            bBadge.rectTransform.anchorMin = new Vector2(0f, 1f);
            bBadge.rectTransform.anchorMax = new Vector2(0f, 1f);
            bBadge.rectTransform.pivot = new Vector2(0f, 1f);
            bBadge.rectTransform.anchoredPosition = new Vector2(36f, -34f);
            bBadge.rectTransform.sizeDelta = new Vector2(204f, 34f);
            TMP_Text bBadgeTxt = CreateText("Text", bBadge.transform, "BREAKING NEWS", 15f, FontStyles.Bold, InvestorProTheme.WarningAmber, TextAlignmentOptions.Center);
            StretchFull(bBadgeTxt.rectTransform);

            TMP_Text bTime = CreateText("Timestamp", bContent.transform, "Today, 11:00 AM  |  Breaking News", 18f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            bTime.rectTransform.anchorMin = new Vector2(0f, 1f);
            bTime.rectTransform.anchorMax = new Vector2(1f, 1f);
            bTime.rectTransform.pivot = new Vector2(0f, 1f);
            bTime.rectTransform.anchoredPosition = new Vector2(36f, -84f);
            bTime.rectTransform.sizeDelta = new Vector2(-72f, 32f);

            TMP_Text bHeadline = CreateText("Headline", bContent.transform, "Breaking Headline", 32f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.TopLeft);
            bHeadline.rectTransform.anchorMin = new Vector2(0f, 1f);
            bHeadline.rectTransform.anchorMax = new Vector2(1f, 1f);
            bHeadline.rectTransform.pivot = new Vector2(0f, 1f);
            bHeadline.rectTransform.anchoredPosition = new Vector2(36f, -134f);
            bHeadline.rectTransform.sizeDelta = new Vector2(-72f, 125f);

            Image bDiv = CreateImage("Divider", bContent.transform, InvestorProTheme.BorderSubtle, null);
            bDiv.rectTransform.anchorMin = new Vector2(0f, 1f);
            bDiv.rectTransform.anchorMax = new Vector2(1f, 1f);
            bDiv.rectTransform.pivot = new Vector2(0.5f, 1f);
            bDiv.rectTransform.anchoredPosition = new Vector2(0f, -276f);
            bDiv.rectTransform.sizeDelta = new Vector2(-72f, 2f);

            TMP_Text bBody = CreateText("Body", bContent.transform, "Breaking bulletin body text.", 22f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.TopLeft);
            bBody.rectTransform.anchorMin = new Vector2(0f, 0f);
            bBody.rectTransform.anchorMax = new Vector2(1f, 1f);
            bBody.rectTransform.offsetMin = new Vector2(36f, 175f);
            bBody.rectTransform.offsetMax = new Vector2(-36f, -306f);
            bBody.lineSpacing = 8f;

            TMP_Text bSecLbl = CreateText("AffectedLabel", bContent.transform, "AFFECTED SECTORS", 14f, FontStyles.Bold, InvestorProTheme.TextSubtle, TextAlignmentOptions.MidlineLeft);
            bSecLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            bSecLbl.rectTransform.anchorMax = new Vector2(1f, 0f);
            bSecLbl.rectTransform.pivot = new Vector2(0f, 0f);
            bSecLbl.rectTransform.anchoredPosition = new Vector2(36f, 124f);
            bSecLbl.rectTransform.sizeDelta = new Vector2(-72f, 26f);

            GameObject bPills = CreatePillsContainer("BreakingPills", bContent.transform);
            bContent.SetActive(false);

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

            // Shared Sector Pill Template (inactive)
            GameObject pillTpl = CreateRect("SectorPillTemplate", go.transform);
            Image pillBg = pillTpl.AddComponent<Image>();
            pillBg.sprite = _pillSprite;
            pillBg.type = Image.Type.Sliced;
            pillBg.color = InvestorProTheme.PositivePillBg;
            var pillLe = pillTpl.AddComponent<LayoutElement>();
            pillLe.preferredHeight = 40f;
            pillLe.preferredWidth = 265f;
            TMP_Text pillLbl = CreateText("Label", pillTpl.transform, "+ Technology (Positive)", 16f, FontStyles.Bold, InvestorProTheme.PositiveGreen, TextAlignmentOptions.Center);
            StretchFull(pillLbl.rectTransform);
            pillTpl.SetActive(false);

            var so = new SerializedObject(view);
            so.FindProperty("weekdayContainer").objectReferenceValue = weekdayGo;
            so.FindProperty("weekendPanel").objectReferenceValue = weekendCard.gameObject;
            so.FindProperty("morningTimestampText").objectReferenceValue = mTime;
            so.FindProperty("morningHeadlineText").objectReferenceValue = mHeadline;
            so.FindProperty("morningBodyText").objectReferenceValue = mBody;
            so.FindProperty("morningPillsContainer").objectReferenceValue = mPills.transform;
            so.FindProperty("breakingEmptyState").objectReferenceValue = emptyGo;
            so.FindProperty("breakingContentState").objectReferenceValue = bContent;
            so.FindProperty("breakingTimestampText").objectReferenceValue = bTime;
            so.FindProperty("breakingHeadlineText").objectReferenceValue = bHeadline;
            so.FindProperty("breakingBodyText").objectReferenceValue = bBody;
            so.FindProperty("breakingPillsContainer").objectReferenceValue = bPills.transform;
            so.FindProperty("sectorPillTemplate").objectReferenceValue = pillTpl;
            so.ApplyModifiedPropertiesWithoutUndo();

            return view;
        }

        private static GameObject CreatePillsContainer(string name, Transform parent)
        {
            GameObject go = CreateRect(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(36f, 34f);
            rt.sizeDelta = new Vector2(-72f, 84f);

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

            TMP_Text badge = CreateText("BadgeTime", toastGo.transform, "BREAKING NEWS  •  11:15 AM", 15f, FontStyles.Bold, InvestorProTheme.WarningAmber, TextAlignmentOptions.MidlineLeft);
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
                sessionCtrl = CreateSessionControllerObject(breakingSeed);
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
            var ctrl = go.AddComponent<MarketSessionController>();

            var so = new SerializedObject(ctrl);
            so.FindProperty("companyDatabase").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CompanyDatabase>(CompanyAssetPath);
            so.FindProperty("newsDatabase").objectReferenceValue = AssetDatabase.LoadAssetAtPath<NewsDatabase>(NewsAssetPath);
            so.FindProperty("balanceConfig").objectReferenceValue = AssetDatabase.LoadAssetAtPath<MarketBalanceConfig>(BalanceAssetPath);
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
