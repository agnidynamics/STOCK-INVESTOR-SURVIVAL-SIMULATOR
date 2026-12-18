using System.IO;
using SISS.UI.HUD;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public static class BuildHud
{
    private const string SpritesDir = "Assets/UI/HUD/Sprites";
    private const string PrefabDir = "Assets/UI/HUD";
    private const string PrefabPath = "Assets/UI/HUD/PlayerHUD.prefab";
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string ClickSoundPath = "Assets/Audio/UI/UI_Click.wav";

    public static string Run()
    {
        EnsureTmpEssentials();
        ConfigureSprites();
        var clickClip = ConfigureAndLoadClickAudio();

        var pillDark = LoadSprite("Pill_Dark.png");
        var pillActiveBlue = LoadSprite("Pill_ActiveBlue.png");
        var barTrack = LoadSprite("Bar_Track.png");
        var barFill = LoadSprite("Bar_Fill.png");
        var panelSlideUp = LoadSprite("Panel_SlideUp.png");
        var subtitleBackdrop = LoadSprite("Subtitle_Backdrop.png");

        var iconCalendar = LoadSprite("Icon_Calendar.png");
        var iconClock = LoadSprite("Icon_Clock.png");
        var iconWallet = LoadSprite("Icon_Wallet.png");
        var iconBank = LoadSprite("Icon_Bank.png");
        var iconMoodHappy = LoadSprite("Icon_Mood_Happy.png");
        var iconHome = LoadSprite("Icon_Home.png");
        var iconShop = LoadSprite("Icon_Shop.png");
        var iconSleep = LoadSprite("Icon_Sleep.png");

        if (pillDark == null || pillActiveBlue == null || iconCalendar == null)
        {
            return "ERROR: Required HUD sprites missing in " + SpritesDir;
        }

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        EnsureEventSystem();

        // Remove any previous PlayerHUDCanvas to rebuild cleanly
        var existingCanvas = GameObject.Find("PlayerHUDCanvas");
        if (existingCanvas != null)
        {
            Object.DestroyImmediate(existingCanvas);
        }

        // Root Canvas (1080p reference, adaptive across any resolution)
        var canvasGo = new GameObject("PlayerHUDCanvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        scaler.referencePixelsPerUnit = 100f;

        canvasGo.AddComponent<GraphicRaycaster>();

        var hudController = canvasGo.AddComponent<PlayerHudController>();
        var previewState = canvasGo.AddComponent<HudPreviewState>();
        var sfxSource = canvasGo.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.loop = false;
        sfxSource.spatialBlend = 0f;
        sfxSource.volume = 0.75f;

        // 1. Subtitle Strip (above bottom HUD, centered, responsive width)
        var subtitleGo = CreateRect("SubtitleStrip", canvasGo.transform);
        var subtitleRect = subtitleGo.GetComponent<RectTransform>();
        subtitleRect.anchorMin = new Vector2(0.12f, 0f);
        subtitleRect.anchorMax = new Vector2(0.88f, 0f);
        subtitleRect.pivot = new Vector2(0.5f, 0f);
        subtitleRect.anchoredPosition = new Vector2(0f, 110f);
        subtitleRect.sizeDelta = new Vector2(0f, 50f);

        var subtitleGroup = subtitleGo.AddComponent<CanvasGroup>();
        var subtitleBg = subtitleGo.AddComponent<UnityEngine.UI.Image>();
        subtitleBg.sprite = subtitleBackdrop;
        subtitleBg.type = UnityEngine.UI.Image.Type.Simple;
        subtitleBg.color = Color.white;
        subtitleBg.raycastTarget = false;

        var subtitleTextGo = CreateRect("SubtitleText", subtitleGo.transform);
        StretchFull(subtitleTextGo.GetComponent<RectTransform>(), 32f, 6f);
        var subtitleTmp = AddTmpText(subtitleTextGo, "Markets are showing positive momentum today.", 23f, FontStyles.Normal, TextAlignmentOptions.Center, HudColorPalette.TextPrimary);
        subtitleTmp.enableAutoSizing = true;
        subtitleTmp.fontSizeMin = 15f;
        subtitleTmp.fontSizeMax = 24f;
        subtitleTmp.raycastTarget = false;

        // 2. Bottom HUD Bar (responsive horizontal container)
        var barGo = CreateRect("BottomHudBar", canvasGo.transform);
        var barRect = barGo.GetComponent<RectTransform>();
        barRect.anchorMin = new Vector2(0.5f, 0f);
        barRect.anchorMax = new Vector2(0.5f, 0f);
        barRect.pivot = new Vector2(0.5f, 0f);
        barRect.anchoredPosition = new Vector2(0f, 4f);
        barRect.sizeDelta = new Vector2(1896f, 106f);

        var barLayout = barGo.AddComponent<HorizontalLayoutGroup>();
        barLayout.padding = new RectOffset(0, 0, 0, 0);
        barLayout.spacing = -22f;
        barLayout.childAlignment = TextAnchor.MiddleCenter;
        barLayout.childControlWidth = true;
        barLayout.childControlHeight = true;
        barLayout.childForceExpandWidth = false;
        barLayout.childForceExpandHeight = true;

        var responsiveLayout = barGo.AddComponent<HudResponsiveLayout>();

        // Build left status pills
        var dateText = CreateInfoPill("DatePill", barGo.transform, pillDark, iconCalendar, "Tue, Apr 15", HudColorPalette.TextPrimary, FontStyles.Normal, 252f, 185f, 1.05f);
        var timeText = CreateInfoPill("TimePill", barGo.transform, pillDark, iconClock, "7:45 PM", HudColorPalette.TextPrimary, FontStyles.Normal, 204f, 152f, 0.85f);
        var cashText = CreateInfoPill("CashPill", barGo.transform, pillDark, iconWallet, "$5,000", HudColorPalette.TextPrimary, FontStyles.Bold, 200f, 150f, 0.85f);
        var loanText = CreateInfoPill("LoanPill", barGo.transform, pillDark, iconBank, "$10,000 (Loan)", HudColorPalette.LoanRed, FontStyles.Bold, 310f, 232f, 1.32f);

        // Mood Pill Button
        var (moodBtn, moodPctText, moodFillImg) = CreateMoodPill(barGo.transform, pillDark, iconMoodHappy, barTrack, barFill, 266f, 198f, 1.12f);

        // Vertical Divider
        CreateDivider(barGo.transform);

        // Navigation Buttons (Home, Shop, Sleep)
        var (homeBtn, homeBg) = CreateNavButton("HomeNavButton", barGo.transform, pillActiveBlue, iconHome, "Home", 242f, 180f, 1.0f);
        var (shopBtn, shopBg) = CreateNavButton("ShopNavButton", barGo.transform, pillDark, iconShop, "Shop", 242f, 180f, 1.0f);
        var (sleepBtn, sleepBg) = CreateNavButton("SleepNavButton", barGo.transform, pillDark, iconSleep, "Sleep", 242f, 180f, 1.0f);

        // 3. Individual Mood Slide-Up Panel (opens above Mood Pill)
        var moodPopup = CreateMoodSlideUpPanel(canvasGo.transform, panelSlideUp, barTrack, barFill);

        // Wire Serialized Fields on PlayerHudController
        var soHud = new SerializedObject(hudController);
        soHud.FindProperty("dateText").objectReferenceValue = dateText;
        soHud.FindProperty("timeText").objectReferenceValue = timeText;
        soHud.FindProperty("cashText").objectReferenceValue = cashText;
        soHud.FindProperty("loanText").objectReferenceValue = loanText;
        soHud.FindProperty("moodButton").objectReferenceValue = moodBtn;
        soHud.FindProperty("moodPercentText").objectReferenceValue = moodPctText;
        soHud.FindProperty("moodFillImage").objectReferenceValue = moodFillImg;
        soHud.FindProperty("moodPopupView").objectReferenceValue = moodPopup;
        soHud.FindProperty("homeButton").objectReferenceValue = homeBtn;
        soHud.FindProperty("shopButton").objectReferenceValue = shopBtn;
        soHud.FindProperty("sleepButton").objectReferenceValue = sleepBtn;
        soHud.FindProperty("homeBackground").objectReferenceValue = homeBg;
        soHud.FindProperty("shopBackground").objectReferenceValue = shopBg;
        soHud.FindProperty("sleepBackground").objectReferenceValue = sleepBg;
        soHud.FindProperty("normalPillSprite").objectReferenceValue = pillDark;
        soHud.FindProperty("activeNavPillSprite").objectReferenceValue = pillActiveBlue;
        soHud.FindProperty("subtitleCanvasGroup").objectReferenceValue = subtitleGroup;
        soHud.FindProperty("subtitleText").objectReferenceValue = subtitleTmp;
        soHud.FindProperty("sfxAudioSource").objectReferenceValue = sfxSource;
        soHud.FindProperty("buttonClickClip").objectReferenceValue = clickClip;
        soHud.ApplyModifiedPropertiesWithoutUndo();

        var soPreview = new SerializedObject(previewState);
        soPreview.FindProperty("hudController").objectReferenceValue = hudController;
        soPreview.ApplyModifiedPropertiesWithoutUndo();

        var soResp = new SerializedObject(responsiveLayout);
        soResp.FindProperty("horizontalMargin").floatValue = 12f;
        soResp.FindProperty("maxBarWidth").floatValue = 1896f;
        soResp.FindProperty("baseSpacing").floatValue = -22f;
        soResp.FindProperty("narrowSpacing").floatValue = -24f;
        soResp.FindProperty("narrowThresholdWidth").floatValue = 1620f;
        soResp.FindProperty("moodAnchorTarget").objectReferenceValue = moodBtn.GetComponent<RectTransform>();
        soResp.FindProperty("moodPopupRect").objectReferenceValue = moodPopup.GetComponent<RectTransform>();
        soResp.ApplyModifiedPropertiesWithoutUndo();

        responsiveLayout.ApplyResponsiveWidth();

        Directory.CreateDirectory(PrefabDir);
        PrefabUtility.SaveAsPrefabAssetAndConnect(canvasGo, PrefabPath, InteractionMode.AutomatedAction);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();

        return "OK: Built PlayerHUDCanvas in " + ScenePath + " and saved prefab at " + PrefabPath;
    }

    private static void EnsureTmpEssentials()
    {
        if (!AssetDatabase.IsValidFolder("Assets/TextMesh Pro"))
        {
            TMP_PackageResourceImporter.ImportResources(true, false, false);
            AssetDatabase.Refresh();
        }
    }

    private static AudioClip ConfigureAndLoadClickAudio()
    {
        AssetDatabase.ImportAsset(ClickSoundPath, ImportAssetOptions.ForceUpdate);
        var importer = AssetImporter.GetAtPath(ClickSoundPath) as AudioImporter;
        if (importer != null)
        {
            importer.forceToMono = true;
            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.PCM;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<AudioClip>(ClickSoundPath);
    }

    private static void ConfigureSprites()
    {
        string[] files = Directory.GetFiles(SpritesDir, "*.png");
        foreach (string file in files)
        {
            string assetPath = file.Replace("\\", "/");
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            }

            if (importer == null) continue;

            string fileName = Path.GetFileNameWithoutExtension(assetPath);
            bool changed = false;

            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                changed = true;
            }

            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                changed = true;
            }

            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                changed = true;
            }

            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                changed = true;
            }

            if (importer.wrapMode != TextureWrapMode.Clamp)
            {
                importer.wrapMode = TextureWrapMode.Clamp;
                changed = true;
            }

            if (importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.npotScale = TextureImporterNPOTScale.None;
                changed = true;
            }

            Vector4 targetBorder = Vector4.zero;
            if (fileName.StartsWith("Pill_") || fileName == "Panel_SlideUp")
            {
                targetBorder = new Vector4(36f, 36f, 36f, 36f);
            }
            else if (fileName.StartsWith("Bar_"))
            {
                targetBorder = new Vector4(14f, 14f, 14f, 14f);
            }

            if (importer.spriteBorder != targetBorder)
            {
                importer.spriteBorder = targetBorder;
                changed = true;
            }

            if (changed)
            {
                importer.SaveAndReimport();
            }
        }
    }

    private static Sprite LoadSprite(string fileName)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>($"{SpritesDir}/{fileName}");
    }

    private static void EnsureEventSystem()
    {
        var existing = Object.FindAnyObjectByType<EventSystem>();
        if (existing != null)
        {
            if (existing.GetComponent<InputSystemUIInputModule>() == null)
            {
                var oldStandalone = existing.GetComponent<StandaloneInputModule>();
                if (oldStandalone != null) Object.DestroyImmediate(oldStandalone);
                existing.gameObject.AddComponent<InputSystemUIInputModule>();
            }
            return;
        }

        var esGo = new GameObject("EventSystem");
        esGo.AddComponent<EventSystem>();
        esGo.AddComponent<InputSystemUIInputModule>();
    }

    private static TMP_Text CreateInfoPill(
        string name, Transform parent, Sprite bgSprite, Sprite iconSprite,
        string initialText, Color textColor, FontStyles fontStyle,
        float preferredWidth, float minWidth, float flexibleWidth)
    {
        var pillGo = CreateRect(name, parent);
        var le = pillGo.AddComponent<LayoutElement>();
        le.preferredWidth = preferredWidth;
        le.minWidth = minWidth;
        le.flexibleWidth = flexibleWidth;

        var bg = pillGo.AddComponent<UnityEngine.UI.Image>();
        bg.sprite = bgSprite;
        bg.type = UnityEngine.UI.Image.Type.Sliced;
        bg.raycastTarget = false;

        var hlg = pillGo.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(30, 28, 22, 22);
        hlg.spacing = 12f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        var iconGo = CreateRect("Icon", pillGo.transform);
        var iconLe = iconGo.AddComponent<LayoutElement>();
        iconLe.preferredWidth = 34f;
        iconLe.preferredHeight = 34f;
        iconLe.minWidth = 26f;
        iconLe.minHeight = 26f;
        var iconImg = iconGo.AddComponent<UnityEngine.UI.Image>();
        iconImg.sprite = iconSprite;
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        var textGo = CreateRect("Label", pillGo.transform);
        var textLe = textGo.AddComponent<LayoutElement>();
        textLe.flexibleWidth = 1f;
        textLe.preferredHeight = 38f;
        var tmp = AddTmpText(textGo, initialText, 25f, fontStyle, TextAlignmentOptions.Left, textColor);
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 15f;
        tmp.fontSizeMax = 26f;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        tmp.raycastTarget = false;

        return tmp;
    }

    private static (UnityEngine.UI.Button button, TMP_Text pctText, UnityEngine.UI.Image fillImg) CreateMoodPill(
        Transform parent, Sprite bgSprite, Sprite moodIcon, Sprite trackSprite, Sprite fillSprite,
        float preferredWidth, float minWidth, float flexibleWidth)
    {
        var pillGo = CreateRect("MoodPillButton", parent);
        var le = pillGo.AddComponent<LayoutElement>();
        le.preferredWidth = preferredWidth;
        le.minWidth = minWidth;
        le.flexibleWidth = flexibleWidth;

        var bg = pillGo.AddComponent<UnityEngine.UI.Image>();
        bg.sprite = bgSprite;
        bg.type = UnityEngine.UI.Image.Type.Sliced;
        bg.raycastTarget = true;

        var btn = pillGo.AddComponent<UnityEngine.UI.Button>();
        ConfigureButtonColors(btn, bg);

        var hlg = pillGo.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(30, 30, 22, 22);
        hlg.spacing = 12f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        var iconGo = CreateRect("MoodIcon", pillGo.transform);
        var iconLe = iconGo.AddComponent<LayoutElement>();
        iconLe.preferredWidth = 38f;
        iconLe.preferredHeight = 38f;
        iconLe.minWidth = 30f;
        iconLe.minHeight = 30f;
        var iconImg = iconGo.AddComponent<UnityEngine.UI.Image>();
        iconImg.sprite = moodIcon;
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        var rightCol = CreateRect("MoodContent", pillGo.transform);
        var colLe = rightCol.AddComponent<LayoutElement>();
        colLe.flexibleWidth = 1f;
        colLe.preferredHeight = 44f;

        var vlg = rightCol.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 5f;
        vlg.childAlignment = TextAnchor.MiddleLeft;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var pctGo = CreateRect("MoodPercentText", rightCol.transform);
        var pctLe = pctGo.AddComponent<LayoutElement>();
        pctLe.preferredHeight = 30f;
        var pctTmp = AddTmpText(pctGo, "78%", 28f, FontStyles.Bold, TextAlignmentOptions.Left, HudColorPalette.MoodHappy);
        pctTmp.enableAutoSizing = true;
        pctTmp.fontSizeMin = 17f;
        pctTmp.fontSizeMax = 29f;
        pctTmp.textWrappingMode = TextWrappingModes.NoWrap;
        pctTmp.raycastTarget = false;

        var trackGo = CreateRect("MoodBarTrack", rightCol.transform);
        var trackLe = trackGo.AddComponent<LayoutElement>();
        trackLe.preferredHeight = 11f;
        trackLe.minHeight = 8f;
        var trackImg = trackGo.AddComponent<UnityEngine.UI.Image>();
        trackImg.sprite = trackSprite;
        trackImg.type = UnityEngine.UI.Image.Type.Sliced;
        trackImg.raycastTarget = false;

        var fillGo = CreateRect("MoodBarFill", trackGo.transform);
        StretchFull(fillGo.GetComponent<RectTransform>(), 0f, 0f);
        var fillImg = fillGo.AddComponent<UnityEngine.UI.Image>();
        fillImg.sprite = fillSprite;
        fillImg.type = UnityEngine.UI.Image.Type.Filled;
        fillImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
        fillImg.fillOrigin = 0;
        fillImg.fillAmount = 0.78f;
        fillImg.color = HudColorPalette.MoodHappy;
        fillImg.raycastTarget = false;

        return (btn, pctTmp, fillImg);
    }

    private static void CreateDivider(Transform parent)
    {
        var divContainer = CreateRect("NavDivider", parent);
        var le = divContainer.AddComponent<LayoutElement>();
        le.preferredWidth = 36f;
        le.minWidth = 32f;
        le.flexibleWidth = 0f;

        var lineGo = CreateRect("Line", divContainer.transform);
        var lineRect = lineGo.GetComponent<RectTransform>();
        lineRect.anchorMin = new Vector2(0.5f, 0.5f);
        lineRect.anchorMax = new Vector2(0.5f, 0.5f);
        lineRect.pivot = new Vector2(0.5f, 0.5f);
        lineRect.sizeDelta = new Vector2(2f, 50f);

        var lineImg = lineGo.AddComponent<UnityEngine.UI.Image>();
        lineImg.color = HudColorPalette.Divider;
        lineImg.raycastTarget = false;
    }

    private static (UnityEngine.UI.Button button, UnityEngine.UI.Image background) CreateNavButton(
        string name, Transform parent, Sprite bgSprite, Sprite iconSprite, string label,
        float preferredWidth, float minWidth, float flexibleWidth)
    {
        var pillGo = CreateRect(name, parent);
        var le = pillGo.AddComponent<LayoutElement>();
        le.preferredWidth = preferredWidth;
        le.minWidth = minWidth;
        le.flexibleWidth = flexibleWidth;

        var bg = pillGo.AddComponent<UnityEngine.UI.Image>();
        bg.sprite = bgSprite;
        bg.type = UnityEngine.UI.Image.Type.Sliced;
        bg.raycastTarget = true;

        var btn = pillGo.AddComponent<UnityEngine.UI.Button>();
        ConfigureButtonColors(btn, bg);

        var hlg = pillGo.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(32, 32, 22, 22);
        hlg.spacing = 12f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        var iconGo = CreateRect("Icon", pillGo.transform);
        var iconLe = iconGo.AddComponent<LayoutElement>();
        iconLe.preferredWidth = 34f;
        iconLe.preferredHeight = 34f;
        iconLe.minWidth = 26f;
        iconLe.minHeight = 26f;
        var iconImg = iconGo.AddComponent<UnityEngine.UI.Image>();
        iconImg.sprite = iconSprite;
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        var labelGo = CreateRect("Label", pillGo.transform);
        var labelLe = labelGo.AddComponent<LayoutElement>();
        labelLe.preferredHeight = 38f;
        var tmp = AddTmpText(labelGo, label, 26f, FontStyles.Bold, TextAlignmentOptions.Left, HudColorPalette.TextPrimary);
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 17f;
        tmp.fontSizeMax = 27f;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;

        return (btn, bg);
    }

    private static FamilyMoodPopupView CreateMoodSlideUpPanel(
        Transform parent, Sprite panelSprite, Sprite trackSprite, Sprite fillSprite)
    {
        var panelGo = CreateRect("FamilyMoodSlideUpPanel", parent);
        var rect = panelGo.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 166f);
        rect.sizeDelta = new Vector2(390f, 260f);

        panelGo.AddComponent<CanvasGroup>();
        var bg = panelGo.AddComponent<UnityEngine.UI.Image>();
        bg.sprite = panelSprite;
        bg.type = UnityEngine.UI.Image.Type.Sliced;
        bg.raycastTarget = true;

        var vlg = panelGo.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(34, 34, 30, 32);
        vlg.spacing = 14f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var titleGo = CreateRect("Title", panelGo.transform);
        var titleLe = titleGo.AddComponent<LayoutElement>();
        titleLe.preferredHeight = 28f;
        var titleTmp = AddTmpText(titleGo, "Family Mood", 20f, FontStyles.Bold, TextAlignmentOptions.Left, HudColorPalette.TextPrimary);
        titleTmp.raycastTarget = false;

        var (fatherText, fatherFill) = CreateMoodPopupRow(panelGo.transform, "You (Father)", trackSprite, fillSprite);
        var (wifeText, wifeFill) = CreateMoodPopupRow(panelGo.transform, "Wife", trackSprite, fillSprite);
        var (daughterText, daughterFill) = CreateMoodPopupRow(panelGo.transform, "Daughter", trackSprite, fillSprite);

        var popup = panelGo.AddComponent<FamilyMoodPopupView>();
        var so = new SerializedObject(popup);
        so.FindProperty("fatherValueText").objectReferenceValue = fatherText;
        so.FindProperty("fatherFillImage").objectReferenceValue = fatherFill;
        so.FindProperty("wifeValueText").objectReferenceValue = wifeText;
        so.FindProperty("wifeFillImage").objectReferenceValue = wifeFill;
        so.FindProperty("daughterValueText").objectReferenceValue = daughterText;
        so.FindProperty("daughterFillImage").objectReferenceValue = daughterFill;
        so.ApplyModifiedPropertiesWithoutUndo();

        return popup;
    }

    private static (TMP_Text valueText, UnityEngine.UI.Image fillImg) CreateMoodPopupRow(
        Transform parent, string memberName, Sprite trackSprite, Sprite fillSprite)
    {
        var rowGo = CreateRect(memberName.Replace(" ", ""), parent);
        var rowLe = rowGo.AddComponent<LayoutElement>();
        rowLe.preferredHeight = 38f;

        var vlg = rowGo.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 4f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var headerGo = CreateRect("Header", rowGo.transform);
        var headerLe = headerGo.AddComponent<LayoutElement>();
        headerLe.preferredHeight = 22f;

        var hlg = headerGo.AddComponent<HorizontalLayoutGroup>();
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;

        var nameGo = CreateRect("Name", headerGo.transform);
        var nameLe = nameGo.AddComponent<LayoutElement>();
        nameLe.flexibleWidth = 1f;
        var nameTmp = AddTmpText(nameGo, memberName, 16f, FontStyles.Normal, TextAlignmentOptions.Left, HudColorPalette.TextSecondary);
        nameTmp.raycastTarget = false;

        var valGo = CreateRect("Value", headerGo.transform);
        var valLe = valGo.AddComponent<LayoutElement>();
        valLe.preferredWidth = 130f;
        var valTmp = AddTmpText(valGo, "78%  Happy", 16f, FontStyles.Bold, TextAlignmentOptions.Right, HudColorPalette.MoodHappy);
        valTmp.raycastTarget = false;

        var trackGo = CreateRect("Track", rowGo.transform);
        var trackLe = trackGo.AddComponent<LayoutElement>();
        trackLe.preferredHeight = 8f;
        var trackImg = trackGo.AddComponent<UnityEngine.UI.Image>();
        trackImg.sprite = trackSprite;
        trackImg.type = UnityEngine.UI.Image.Type.Sliced;
        trackImg.raycastTarget = false;

        var fillGo = CreateRect("Fill", trackGo.transform);
        StretchFull(fillGo.GetComponent<RectTransform>(), 0f, 0f);
        var fillImg = fillGo.AddComponent<UnityEngine.UI.Image>();
        fillImg.sprite = fillSprite;
        fillImg.type = UnityEngine.UI.Image.Type.Filled;
        fillImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
        fillImg.fillOrigin = 0;
        fillImg.fillAmount = 0.78f;
        fillImg.color = HudColorPalette.MoodHappy;
        fillImg.raycastTarget = false;

        return (valTmp, fillImg);
    }

    private static void ConfigureButtonColors(UnityEngine.UI.Button btn, UnityEngine.UI.Image targetGraphic)
    {
        btn.targetGraphic = targetGraphic;
        btn.transition = Selectable.Transition.ColorTint;
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        colors.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.65f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.12f;
        btn.colors = colors;
    }

    private static GameObject CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void StretchFull(RectTransform rect, float padX, float padY)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(padX, padY);
        rect.offsetMax = new Vector2(-padX, -padY);
    }

    private static TMP_Text AddTmpText(GameObject go, string text, float size, FontStyles style, TextAlignmentOptions align, Color color)
    {
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.alignment = align;
        tmp.color = color;
        return tmp;
    }
}
