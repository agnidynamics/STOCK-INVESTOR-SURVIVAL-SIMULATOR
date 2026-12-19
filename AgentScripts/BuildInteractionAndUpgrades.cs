using System.Collections.Generic;
using System.IO;
using SISS.UI.HUD;
using StockSim.Data;
using StockSim.Runtime.Household;
using StockSim.Runtime.Player;
using StockSim.Runtime.Workstation;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public static class BuildInteractionAndUpgrades
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string HudSpritesDir = "Assets/_Project/Art/UI/HUD/Sprites";
    private const string UpgradeArtDir = "Assets/_Project/Art/UI/Upgrades";
    private const string MatDir = "Assets/_Project/Art/Materials";
    private const string CatalogPath = "Assets/Data Sets/Other/TvUpgradeCatalog.asset";

    public static string Run()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        // 1. Configure TV upgrade images as Sprites
        var tvTier1 = ConfigureUpgradeSprite($"{UpgradeArtDir}/TV_Tier1.jpg");
        var tvTier2 = ConfigureUpgradeSprite($"{UpgradeArtDir}/TV_Tier2.jpg");
        var tvTier3 = ConfigureUpgradeSprite($"{UpgradeArtDir}/TV_Tier3.jpg");

        // 2. Create/Update TvUpgradeCatalog.asset
        var tvCatalog = CreateOrUpdateTvCatalog(tvTier1, tvTier2, tvTier3);

        // 3. Load shared UI sprites
        var pillDark = LoadHudSprite("Pill_Dark.png");
        var pillHover = LoadHudSprite("Pill_Hover.png");
        var pillActiveBlue = LoadHudSprite("Pill_ActiveBlue.png");
        var panelSlideUp = LoadHudSprite("Panel_SlideUp.png");

        // 4. Setup PlayerRig + Main Camera + PlayerFpsController + PlayerInteractionCoordinator
        var playerRig = SetupPlayerRig();
        var fpsController = playerRig.GetComponent<PlayerFpsController>();
        var coordinator = playerRig.GetComponent<PlayerInteractionCoordinator>();

        // 5. Setup HUD Canvas additions (HouseholdStateBridge, InteractionOptionsBar, UpgradeModalPanel, TradingModeOverlay)
        var hudCanvas = GameObject.Find("PlayerHUDCanvas");
        if (hudCanvas == null) return "ERROR: PlayerHUDCanvas not found in SampleScene.";

        var hudController = hudCanvas.GetComponent<PlayerHudController>();

        var stateBridge = hudCanvas.GetComponent<HouseholdStateBridge>();
        if (stateBridge == null) stateBridge = hudCanvas.AddComponent<HouseholdStateBridge>();
        var soBridge = new SerializedObject(stateBridge);
        soBridge.FindProperty("hudController").objectReferenceValue = hudController;
        soBridge.FindProperty("availableCash").intValue = 5000;
        soBridge.FindProperty("outstandingLoan").intValue = 10000;
        soBridge.FindProperty("fatherMood").intValue = 74;
        soBridge.FindProperty("wifeMood").intValue = 80;
        soBridge.FindProperty("daughterMood").intValue = 80;
        soBridge.ApplyModifiedPropertiesWithoutUndo();

        // Remove old interaction/upgrade/trading UI if rebuilding
        DestroyChildIfExists(hudCanvas.transform, "InteractionHintPill");
        DestroyChildIfExists(hudCanvas.transform, "InteractionOptionsBar");
        DestroyChildIfExists(hudCanvas.transform, "UpgradeModalPanel");
        DestroyChildIfExists(hudCanvas.transform, "TradingModeOverlay");

        BuildInteractionHintPill(hudCanvas.transform, coordinator, pillDark);
        var optionsBar = BuildInteractionOptionsBar(hudCanvas.transform, coordinator, hudController, pillDark, pillHover, pillActiveBlue, panelSlideUp);
        var upgradePanel = BuildUpgradeModalPanel(hudCanvas.transform, coordinator, hudController, stateBridge, panelSlideUp, pillDark, pillActiveBlue);
        var (tradingOverlay, exitTradingBtn) = BuildTradingModeOverlay(hudCanvas.transform, pillDark, pillActiveBlue);

        // Wire Coordinator
        var soCoord = new SerializedObject(coordinator);
        soCoord.FindProperty("fpsController").objectReferenceValue = fpsController;
        soCoord.FindProperty("optionsBarBehaviour").objectReferenceValue = optionsBar;
        soCoord.FindProperty("upgradePanelBehaviour").objectReferenceValue = upgradePanel;
        soCoord.FindProperty("tradingModeOverlay").objectReferenceValue = tradingOverlay;
        soCoord.FindProperty("exitTradingButton").objectReferenceValue = exitTradingBtn;
        soCoord.ApplyModifiedPropertiesWithoutUndo();

        // 6. Place Wife & Daughter capsule placeholders
        SetupFamilyCapsules(stateBridge);

        // 7. Wire Computer / Monitor_Apt_01 + MonitorCameraAnchor
        string compResult = SetupComputerInteractable();

        // 8. Wire Living Room TV_Apt_01 with UpgradeableObject
        string tvResult = SetupTvUpgradeable(tvCatalog, upgradePanel);

        // Save scene (keep PlayerHUDCanvas prefab overrides local to scene or clean)
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();

        return $"OK: Built PlayerRig, InteractionOptionsBar, UpgradeModalPanel, Wife/Daughter capsules. {compResult} | {tvResult}";
    }

    private static Sprite ConfigureUpgradeSprite(string assetPath)
    {
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer != null)
        {
            bool changed = false;
            if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
            if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
            if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; changed = true; }
            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
            if (changed) importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
    }

    private static UpgradeItemData CreateOrUpdateTvCatalog(Sprite t1, Sprite t2, Sprite t3)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(CatalogPath));
        var catalog = AssetDatabase.LoadAssetAtPath<UpgradeItemData>(CatalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<UpgradeItemData>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
        }

        catalog.Configure("tv_livingroom", "Living Room TV", new List<UpgradeTierEntry>
        {
            new UpgradeTierEntry
            {
                tierName = "Budget 32\" LCD TV",
                description = "A modest 32-inch 1080p LCD television with thick matte black bezels. Functional for basic news and cartoons.",
                upgradeCost = 0,
                moodBoostAllFamily = 0,
                equipmentImage = t1
            },
            new UpgradeTierEntry
            {
                tierName = "50\" 4K Smart LED TV",
                description = "Slim-bezel 50-inch 4K Smart LED screen on brushed metallic legs. Crisp picture makes family movie nights feel special.",
                upgradeCost = 450,
                moodBoostAllFamily = 6,
                equipmentImage = t2
            },
            new UpgradeTierEntry
            {
                tierName = "65\" OLED Cinema TV + Soundbar",
                description = "Ultra-thin flagship 65-inch OLED panel with ambient backlight and wireless cinema soundbar. Transforms the living room.",
                upgradeCost = 1200,
                moodBoostAllFamily = 14,
                equipmentImage = t3
            }
        });

        EditorUtility.SetDirty(catalog);
        return catalog;
    }

    private static GameObject SetupPlayerRig()
    {
        var mainCam = Camera.main;
        if (mainCam != null && mainCam.transform.parent != null && mainCam.transform.parent.name == "CameraHeadPivot")
        {
            mainCam.transform.SetParent(null, true);
        }

        var oldRig = GameObject.Find("PlayerRig");
        if (oldRig != null) Object.DestroyImmediate(oldRig);

        var rig = new GameObject("PlayerRig");
        rig.transform.position = new Vector3(1.4f, 0.12f, 0.6f);
        rig.transform.eulerAngles = new Vector3(0f, 180f, 0f); // Facing living room (-Z)

        var cc = rig.AddComponent<CharacterController>();
        cc.center = new Vector3(0f, 0.9f, 0f);
        cc.height = 1.75f;
        cc.radius = 0.28f;
        cc.stepOffset = 0.35f;
        cc.slopeLimit = 45f;

        var headPivot = new GameObject("CameraHeadPivot");
        headPivot.transform.SetParent(rig.transform, false);
        headPivot.transform.localPosition = new Vector3(0f, 1.62f, 0f);
        headPivot.transform.localRotation = Quaternion.identity;

        if (mainCam != null)
        {
            mainCam.transform.SetParent(headPivot.transform, false);
            mainCam.transform.localPosition = Vector3.zero;
            mainCam.transform.localRotation = Quaternion.identity;
        }

        var fps = rig.AddComponent<PlayerFpsController>();
        var inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
        var soFps = new SerializedObject(fps);
        soFps.FindProperty("cameraHeadPivot").objectReferenceValue = headPivot.transform;
        soFps.FindProperty("playerCamera").objectReferenceValue = mainCam;
        soFps.FindProperty("inputActions").objectReferenceValue = inputAsset;
        soFps.ApplyModifiedPropertiesWithoutUndo();

        rig.AddComponent<PlayerInteractionCoordinator>();
        return rig;
    }

    private static InteractionHintView BuildInteractionHintPill(
        Transform canvasTransform, PlayerInteractionCoordinator coordinator, Sprite pillDark)
    {
        var hintGo = CreateRect("InteractionHintPill", canvasTransform);
        var rect = hintGo.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 118f);
        rect.sizeDelta = new Vector2(460f, 76f);

        var cg = hintGo.AddComponent<CanvasGroup>();
        var bg = hintGo.AddComponent<UnityEngine.UI.Image>();
        bg.sprite = pillDark;
        bg.type = UnityEngine.UI.Image.Type.Sliced;
        bg.raycastTarget = false;

        var csf = hintGo.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        csf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

        var hlg = hintGo.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(38, 38, 18, 18);
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;

        var textGo = CreateRect("HintText", hintGo.transform);
        var le = textGo.AddComponent<LayoutElement>();
        le.preferredHeight = 36f;
        var tmp = AddTmpText(textGo, "Press E to interact", 20f, FontStyles.Bold, TextAlignmentOptions.Center, HudColorPalette.TextPrimary);
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;

        var view = hintGo.AddComponent<InteractionHintView>();
        var so = new SerializedObject(view);
        so.FindProperty("coordinator").objectReferenceValue = coordinator;
        so.FindProperty("canvasGroup").objectReferenceValue = cg;
        so.FindProperty("hintText").objectReferenceValue = tmp;
        so.ApplyModifiedPropertiesWithoutUndo();

        return view;
    }

    private static InteractionOptionsBarView BuildInteractionOptionsBar(
        Transform canvasTransform, PlayerInteractionCoordinator coordinator, PlayerHudController hudController,
        Sprite pillDark, Sprite pillHover, Sprite pillActiveBlue, Sprite panelSprite)
    {
        var barGo = CreateRect("InteractionOptionsBar", canvasTransform);
        var rect = barGo.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 118f);
        rect.sizeDelta = new Vector2(960f, 88f);

        var cg = barGo.AddComponent<CanvasGroup>();
        var bg = barGo.AddComponent<UnityEngine.UI.Image>();
        bg.sprite = panelSprite;
        bg.type = UnityEngine.UI.Image.Type.Sliced;
        bg.raycastTarget = true;

        var csf = barGo.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        csf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

        var hlg = barGo.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(34, 34, 16, 16);
        hlg.spacing = -8f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        // Target badge on the left
        var badgeGo = CreateRect("TargetBadge", barGo.transform);
        var badgeLe = badgeGo.AddComponent<LayoutElement>();
        badgeLe.preferredHeight = 52f;
        badgeLe.minWidth = 130f;
        var badgeText = AddTmpText(badgeGo, "Target", 18f, FontStyles.Bold, TextAlignmentOptions.Center, HudColorPalette.TextSecondary);
        badgeText.margin = new Vector4(10f, 0f, 18f, 0f);
        badgeText.textWrappingMode = TextWrappingModes.NoWrap;

        // Button container
        var btnContainerGo = CreateRect("ButtonsContainer", barGo.transform);
        var btnHlg = btnContainerGo.AddComponent<HorizontalLayoutGroup>();
        btnHlg.spacing = -10f;
        btnHlg.childAlignment = TextAnchor.MiddleCenter;
        btnHlg.childControlWidth = true;
        btnHlg.childControlHeight = true;
        btnHlg.childForceExpandWidth = false;
        btnHlg.childForceExpandHeight = false;

        var view = barGo.AddComponent<InteractionOptionsBarView>();
        var so = new SerializedObject(view);
        so.FindProperty("coordinator").objectReferenceValue = coordinator;
        so.FindProperty("hudController").objectReferenceValue = hudController;
        so.FindProperty("canvasGroup").objectReferenceValue = cg;
        so.FindProperty("targetLabelText").objectReferenceValue = badgeText;
        so.FindProperty("buttonContainer").objectReferenceValue = btnContainerGo.transform;
        so.FindProperty("defaultButtonSprite").objectReferenceValue = pillDark;
        so.FindProperty("hoverButtonSprite").objectReferenceValue = pillHover;
        so.FindProperty("activeBlueSprite").objectReferenceValue = pillActiveBlue;
        so.ApplyModifiedPropertiesWithoutUndo();

        return view;
    }

    private static UpgradePanelView BuildUpgradeModalPanel(
        Transform canvasTransform, PlayerInteractionCoordinator coordinator, PlayerHudController hudController,
        HouseholdStateBridge stateBridge, Sprite panelSprite, Sprite pillDark, Sprite pillActiveBlue)
    {
        var modalGo = CreateRect("UpgradeModalPanel", canvasTransform);
        var rect = modalGo.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, 24f);
        rect.sizeDelta = new Vector2(820f, 520f);

        var bg = modalGo.AddComponent<UnityEngine.UI.Image>();
        bg.sprite = panelSprite;
        bg.type = UnityEngine.UI.Image.Type.Sliced;
        bg.raycastTarget = true;

        var vlg = modalGo.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(42, 42, 34, 34);
        vlg.spacing = 16f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        // Header Row
        var headerGo = CreateRect("Header", modalGo.transform);
        headerGo.AddComponent<LayoutElement>().preferredHeight = 62f;
        var headerHlg = headerGo.AddComponent<HorizontalLayoutGroup>();
        headerHlg.spacing = 12f;
        headerHlg.childControlWidth = true;
        headerHlg.childControlHeight = true;
        headerHlg.childForceExpandWidth = false;

        var titleCol = CreateRect("TitleGroup", headerGo.transform);
        titleCol.AddComponent<LayoutElement>().flexibleWidth = 1f;
        var titleVlg = titleCol.AddComponent<VerticalLayoutGroup>();
        titleVlg.spacing = 2f;
        titleVlg.childControlWidth = true;
        titleVlg.childControlHeight = true;

        var titleGo = CreateRect("Title", titleCol.transform);
        var titleTmp = AddTmpText(titleGo, "Living Room TV Upgrade", 26f, FontStyles.Bold, TextAlignmentOptions.Left, HudColorPalette.TextPrimary);
        var tierBadgeGo = CreateRect("TierBadge", titleCol.transform);
        var tierBadgeTmp = AddTmpText(tierBadgeGo, "Current: Tier 1 of 3  →  Next: Tier 2", 15f, FontStyles.Normal, TextAlignmentOptions.Left, HudColorPalette.MoodNeutral);

        var closeBtnGo = CreateRect("CloseButton", headerGo.transform);
        var closeLe = closeBtnGo.AddComponent<LayoutElement>();
        closeLe.preferredWidth = 136f;
        closeLe.preferredHeight = 56f;
        var closeImg = closeBtnGo.AddComponent<UnityEngine.UI.Image>();
        closeImg.sprite = pillDark;
        closeImg.type = UnityEngine.UI.Image.Type.Sliced;
        var closeBtn = closeBtnGo.AddComponent<UnityEngine.UI.Button>();
        ConfigureButtonColors(closeBtn, closeImg);
        var closeLabelGo = CreateRect("Label", closeBtnGo.transform);
        StretchFull(closeLabelGo.GetComponent<RectTransform>(), 16f, 12f);
        AddTmpText(closeLabelGo, "Close", 19f, FontStyles.Bold, TextAlignmentOptions.Center, new Color32(235, 110, 110, 255));

        // Body 2-column Row
        var bodyGo = CreateRect("Body", modalGo.transform);
        var bodyLe = bodyGo.AddComponent<LayoutElement>();
        bodyLe.flexibleHeight = 1f;
        var bodyHlg = bodyGo.AddComponent<HorizontalLayoutGroup>();
        bodyHlg.spacing = 22f;
        bodyHlg.childControlWidth = true;
        bodyHlg.childControlHeight = true;
        bodyHlg.childForceExpandWidth = false;
        bodyHlg.childForceExpandHeight = true;

        // Left: Equipment Preview Frame
        var previewFrameGo = CreateRect("PreviewFrame", bodyGo.transform);
        var pfLe = previewFrameGo.AddComponent<LayoutElement>();
        pfLe.preferredWidth = 385f;
        pfLe.flexibleWidth = 0f;
        var pfImg = previewFrameGo.AddComponent<UnityEngine.UI.Image>();
        pfImg.sprite = pillDark;
        pfImg.type = UnityEngine.UI.Image.Type.Sliced;

        var previewImgGo = CreateRect("EquipmentPreviewImage", previewFrameGo.transform);
        StretchFull(previewImgGo.GetComponent<RectTransform>(), 12f, 12f);
        var previewImg = previewImgGo.AddComponent<UnityEngine.UI.Image>();
        previewImg.preserveAspect = true;
        previewImg.raycastTarget = false;

        // Right: Details + Purchase
        var infoColGo = CreateRect("DetailsColumn", bodyGo.transform);
        infoColGo.AddComponent<LayoutElement>().flexibleWidth = 1f;
        var infoVlg = infoColGo.AddComponent<VerticalLayoutGroup>();
        infoVlg.padding = new RectOffset(4, 4, 8, 8);
        infoVlg.spacing = 12f;
        infoVlg.childControlWidth = true;
        infoVlg.childControlHeight = true;
        infoVlg.childForceExpandWidth = true;
        infoVlg.childForceExpandHeight = false;

        var nextNameGo = CreateRect("NextTierName", infoColGo.transform);
        nextNameGo.AddComponent<LayoutElement>().preferredHeight = 32f;
        var nextNameTmp = AddTmpText(nextNameGo, "50\" 4K Smart LED TV", 23f, FontStyles.Bold, TextAlignmentOptions.Left, HudColorPalette.TextPrimary);

        var descGo = CreateRect("Description", infoColGo.transform);
        descGo.AddComponent<LayoutElement>().flexibleHeight = 1f;
        var descTmp = AddTmpText(descGo, "Description", 16f, FontStyles.Normal, TextAlignmentOptions.TopLeft, HudColorPalette.TextSecondary);
        descTmp.textWrappingMode = TextWrappingModes.Normal;

        var costGo = CreateRect("CostText", infoColGo.transform);
        costGo.AddComponent<LayoutElement>().preferredHeight = 26f;
        var costTmp = AddTmpText(costGo, "Upgrade Cost: $450", 19f, FontStyles.Bold, TextAlignmentOptions.Left, HudColorPalette.TextPrimary);

        var moodGo = CreateRect("MoodBonusText", infoColGo.transform);
        moodGo.AddComponent<LayoutElement>().preferredHeight = 24f;
        var moodTmp = AddTmpText(moodGo, "Family Mood Boost: +6 (All Members)", 17f, FontStyles.Bold, TextAlignmentOptions.Left, HudColorPalette.MoodHappy);

        var cashGo = CreateRect("AvailableCashText", infoColGo.transform);
        cashGo.AddComponent<LayoutElement>().preferredHeight = 22f;
        var cashTmp = AddTmpText(cashGo, "Available Cash: $5,000", 15f, FontStyles.Normal, TextAlignmentOptions.Left, HudColorPalette.TextSecondary);

        var buyBtnGo = CreateRect("PurchaseButton", infoColGo.transform);
        buyBtnGo.AddComponent<LayoutElement>().preferredHeight = 76f;
        var buyImg = buyBtnGo.AddComponent<UnityEngine.UI.Image>();
        buyImg.sprite = pillActiveBlue;
        buyImg.type = UnityEngine.UI.Image.Type.Sliced;
        var buyBtn = buyBtnGo.AddComponent<UnityEngine.UI.Button>();
        ConfigureButtonColors(buyBtn, buyImg);
        var buyLabelGo = CreateRect("Label", buyBtnGo.transform);
        StretchFull(buyLabelGo.GetComponent<RectTransform>(), 24f, 16f);
        var buyLabelTmp = AddTmpText(buyLabelGo, "Upgrade ($450)", 21f, FontStyles.Bold, TextAlignmentOptions.Center, HudColorPalette.TextPrimary);

        var view = modalGo.AddComponent<UpgradePanelView>();
        var so = new SerializedObject(view);
        so.FindProperty("coordinator").objectReferenceValue = coordinator;
        so.FindProperty("hudController").objectReferenceValue = hudController;
        so.FindProperty("householdState").objectReferenceValue = stateBridge;
        so.FindProperty("titleText").objectReferenceValue = titleTmp;
        so.FindProperty("tierBadgeText").objectReferenceValue = tierBadgeTmp;
        so.FindProperty("equipmentPreviewImage").objectReferenceValue = previewImg;
        so.FindProperty("nextTierNameText").objectReferenceValue = nextNameTmp;
        so.FindProperty("descriptionText").objectReferenceValue = descTmp;
        so.FindProperty("costText").objectReferenceValue = costTmp;
        so.FindProperty("moodBonusText").objectReferenceValue = moodTmp;
        so.FindProperty("availableCashText").objectReferenceValue = cashTmp;
        so.FindProperty("purchaseButton").objectReferenceValue = buyBtn;
        so.FindProperty("purchaseButtonLabel").objectReferenceValue = buyLabelTmp;
        so.FindProperty("closeButton").objectReferenceValue = closeBtn;
        so.ApplyModifiedPropertiesWithoutUndo();

        return view;
    }

    private static (GameObject overlay, UnityEngine.UI.Button exitBtn) BuildTradingModeOverlay(
        Transform canvasTransform, Sprite pillDark, Sprite pillActiveBlue)
    {
        var overlayGo = CreateRect("TradingModeOverlay", canvasTransform);
        var rect = overlayGo.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 118f);
        rect.sizeDelta = new Vector2(560f, 78f);

        var bg = overlayGo.AddComponent<UnityEngine.UI.Image>();
        bg.sprite = pillDark;
        bg.type = UnityEngine.UI.Image.Type.Sliced;

        var hlg = overlayGo.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(32, 24, 16, 16);
        hlg.spacing = 12f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;

        var statusGo = CreateRect("StatusText", overlayGo.transform);
        statusGo.AddComponent<LayoutElement>().flexibleWidth = 1f;
        AddTmpText(statusGo, "Trading / Research Mode Active", 18f, FontStyles.Bold, TextAlignmentOptions.Left, HudColorPalette.MoodNeutral);

        var exitBtnGo = CreateRect("ExitDeskButton", overlayGo.transform);
        var exitLe = exitBtnGo.AddComponent<LayoutElement>();
        exitLe.preferredWidth = 210f;
        exitLe.preferredHeight = 56f;
        var exitImg = exitBtnGo.AddComponent<UnityEngine.UI.Image>();
        exitImg.sprite = pillActiveBlue;
        exitImg.type = UnityEngine.UI.Image.Type.Sliced;
        var exitBtn = exitBtnGo.AddComponent<UnityEngine.UI.Button>();
        ConfigureButtonColors(exitBtn, exitImg);

        var exitLabelGo = CreateRect("Label", exitBtnGo.transform);
        StretchFull(exitLabelGo.GetComponent<RectTransform>(), 16f, 12f);
        AddTmpText(exitLabelGo, "Exit Desk (Esc)", 18f, FontStyles.Bold, TextAlignmentOptions.Center, HudColorPalette.TextPrimary);

        return (overlayGo, exitBtn);
    }

    private static void SetupFamilyCapsules(HouseholdStateBridge stateBridge)
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        var wifeMat = GetOrCreateColorMat($"{MatDir}/Mat_Placeholder_Wife.mat", urpLit, new Color(0.78f, 0.42f, 0.54f));
        var daughterMat = GetOrCreateColorMat($"{MatDir}/Mat_Placeholder_Daughter.mat", urpLit, new Color(0.32f, 0.68f, 0.85f));

        CreateCapsuleNpc("Wife_Placeholder", new Vector3(-0.8f, 0.96f, 2.2f), new Vector3(0.58f, 0.86f, 0.58f), wifeMat, FamilyRole.Wife, "Wife", stateBridge);
        CreateCapsuleNpc("Daughter_Placeholder", new Vector3(2.4f, 0.68f, -1.6f), new Vector3(0.45f, 0.58f, 0.45f), daughterMat, FamilyRole.Daughter, "Daughter", stateBridge);
    }

    private static void CreateCapsuleNpc(
        string goName, Vector3 pos, Vector3 scale, Material mat, FamilyRole role, string displayName, HouseholdStateBridge stateBridge)
    {
        var existing = GameObject.Find(goName);
        if (existing != null) Object.DestroyImmediate(existing);

        var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        go.name = goName;
        go.transform.position = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;

        var npc = go.AddComponent<FamilyNpcInteractable>();
        var so = new SerializedObject(npc);
        so.FindProperty("role").enumValueIndex = (int)role;
        so.FindProperty("displayName").stringValue = displayName;
        so.FindProperty("interactionRadius").floatValue = 2.4f;
        so.FindProperty("householdState").objectReferenceValue = stateBridge;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static string SetupComputerInteractable()
    {
        var monitor = GameObject.Find("Monitor_Apt_01");
        if (monitor == null) return "WARN: Monitor_Apt_01 not found";

        var oldAnchor = GameObject.Find("MonitorCameraAnchor");
        if (oldAnchor != null) Object.DestroyImmediate(oldAnchor);

        var rend = monitor.GetComponent<Renderer>();
        Vector3 center = rend != null ? rend.bounds.center : monitor.transform.position;

        // Place camera directly in front (+Z) of Monitor_Apt_01 so monitor fills Game window
        var anchor = new GameObject("MonitorCameraAnchor");
        anchor.transform.position = center + new Vector3(0f, 0.05f, 0.44f);
        anchor.transform.rotation = Quaternion.LookRotation(center + new Vector3(0f, 0.05f, 0f) - anchor.transform.position, Vector3.up);

        var comp = monitor.GetComponent<ComputerInteractable>();
        if (comp == null) comp = monitor.AddComponent<ComputerInteractable>();
        var so = new SerializedObject(comp);
        so.FindProperty("displayName").stringValue = "Workstation Computer";
        so.FindProperty("interactionRadius").floatValue = 2.5f;
        so.FindProperty("monitorCameraAnchor").objectReferenceValue = anchor.transform;
        so.ApplyModifiedPropertiesWithoutUndo();

        return $"MonitorAnchor@{anchor.transform.position}";
    }

    private static string SetupTvUpgradeable(UpgradeItemData tvCatalog, UpgradePanelView upgradePanel)
    {
        var tv = GameObject.Find("TV_Apt_01");
        if (tv == null) return "WARN: TV_Apt_01 not found";

        var upg = tv.GetComponent<UpgradeableObject>();
        if (upg == null) upg = tv.AddComponent<UpgradeableObject>();
        var so = new SerializedObject(upg);
        so.FindProperty("catalog").objectReferenceValue = tvCatalog;
        so.FindProperty("currentTierIndex").intValue = 0;
        so.FindProperty("interactionRadius").floatValue = 2.7f;
        so.FindProperty("upgradePanelView").objectReferenceValue = upgradePanel;
        so.ApplyModifiedPropertiesWithoutUndo();

        return $"TV@{tv.transform.position}";
    }

    private static Material GetOrCreateColorMat(string path, Shader shader, Color color)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", 0.35f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Sprite LoadHudSprite(string fileName) => AssetDatabase.LoadAssetAtPath<Sprite>($"{HudSpritesDir}/{fileName}");

    private static void DestroyChildIfExists(Transform parent, string name)
    {
        var child = parent.Find(name);
        if (child != null) Object.DestroyImmediate(child.gameObject);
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

    private static void ConfigureButtonColors(UnityEngine.UI.Button btn, UnityEngine.UI.Image targetGraphic)
    {
        btn.targetGraphic = targetGraphic;
        btn.transition = Selectable.Transition.ColorTint;
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        colors.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
        colors.fadeDuration = 0.1f;
        btn.colors = colors;
    }
}
