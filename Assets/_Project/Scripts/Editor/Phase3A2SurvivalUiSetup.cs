using SISS.UI.HUD;
using StockSim.Core.Household;
using StockSim.Data;
using StockSim.Runtime.Household;
using StockSim.Runtime.Household.Modals;
using StockSim.Runtime.Player;
using StockSim.Runtime.Session;
using StockSim.Runtime.Workstation.Views;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StockSim.Editor
{
    /// <summary>
    /// Phase 3A-2 Editor Setup:
    /// - Rebuilds/polishes InvestorProMonitorUI (Defense spelling, Y-axis contrast/padding, Sell P/L, Weekend status)
    /// - Creates Sleep, Home, Shop, Morning Statement, Family Dialogue, and Outcome modals on PlayerHUD.prefab
    /// - Structures decoupled NPC_Wife and NPC_Daughter prefabs (with swappable VisualMesh child)
    /// - Wires everything cleanly in SampleScene.unity without modifying LiberationSans SDF.asset
    /// </summary>
    public static class Phase3A2SurvivalUiSetup
    {
        private const string SpritesFolder = "Assets/_Project/Art/UI/Workstation/Sprites";
        private const string OutingsSpritesFolder = "Assets/_Project/Art/UI/Outings";
        private const string OutingCatalogAssetPath = "Assets/Data Sets/Other/OutingPhotoCatalog.asset";
        private const string PlayerHudPrefabPath = "Assets/_Project/Prefabs/UI/PlayerHUD.prefab";
        private const string WifePrefabPath = "Assets/_Project/Prefabs/Characters/NPC_Wife.prefab";
        private const string DaughterPrefabPath = "Assets/_Project/Prefabs/Characters/NPC_Daughter.prefab";
        private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";

        private static Sprite _cardSprite => AssetDatabase.LoadAssetAtPath<Sprite>(SpritesFolder + "/UI_Card_Rounded.png");
        private static Sprite _pillSprite => AssetDatabase.LoadAssetAtPath<Sprite>(SpritesFolder + "/UI_Pill_Rounded.png");
        private static Sprite _borderedCardSprite => AssetDatabase.LoadAssetAtPath<Sprite>(SpritesFolder + "/UI_Border_Rounded.png");
        private static TMP_FontAsset _font => InvestorProUiBuilder.EnsurePrebakedUiFont();

        [MenuItem("StockSim/Phase 3A-2/Setup Survival Modals, NPCs & SampleScene")]
        public static void SetupAll()
        {
            // 1. Rebuild InvestorProMonitorUI + 99_Sandbox + SampleScene mount + Phase 2C + Phase 3A-1 config
            InvestorProUiBuilder.BuildAll();
            Phase3A1DataSetup.SetupAll();

            // 2. Generate placeholder Weekend Outing photo cards & catalog asset
            OutingPhotoCatalog outingCatalog = CreateOrUpdateOutingPhotoCatalog();

            // 3. Build survival modals inside PlayerHUD.prefab
            BuildModalsInPlayerHudPrefab(outingCatalog);

            // 3. Create NPC_Wife & NPC_Daughter prefabs with decoupled VisualMesh children
            GameObject wifePrefab = BuildNpcPrefab(
                WifePrefabPath,
                "NPC_Wife",
                FamilyRole.Wife,
                "Wife",
                "Assets/_Project/Art/Materials/Mat_Placeholder_Wife.mat",
                new Vector3(0.58f, 0.86f, 0.58f),
                0.86f,
                0.42f);

            GameObject daughterPrefab = BuildNpcPrefab(
                DaughterPrefabPath,
                "NPC_Daughter",
                FamilyRole.Daughter,
                "Daughter",
                "Assets/_Project/Art/Materials/Mat_Placeholder_Daughter.mat",
                new Vector3(0.45f, 0.58f, 0.45f),
                0.58f,
                0.34f);

            // 4. Wire SampleScene.unity cleanly
            WireSampleScene(wifePrefab, daughterPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Phase3A2SurvivalUiSetup] Phase 3A-2 modals, NPC prefabs, and SampleScene wiring completed.");
        }

        private static void BuildModalsInPlayerHudPrefab(OutingPhotoCatalog outingCatalog)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerHudPrefabPath);
            if (root == null)
            {
                Debug.LogError("[Phase3A2SurvivalUiSetup] Missing PlayerHUD.prefab at " + PlayerHudPrefabPath);
                return;
            }

            try
            {
                // Disable legacy stub bridge if present
                HouseholdStateBridge legacyBridge = root.GetComponent<HouseholdStateBridge>();
                if (legacyBridge != null) legacyBridge.enabled = false;

                HudPreviewState previewState = root.GetComponent<HudPreviewState>();
                if (previewState != null) previewState.enabled = false;

                // Remove prior generated objects for clean idempotent rebuild
                string[] generatedNames =
                {
                    "SleepModalPanel",
                    "HomeModalPanel",
                    "FamilyAndBillsModalPanel",
                    "WeekendOutingModalPanel",
                    "ShopModalPanel",
                    "MorningStatementModalPanel",
                    "MonthlyLoanPaymentModalPanel",
                    "FamilyDialogueModalPanel",
                    "DaughterInterruptionModalPanel",
                    "OutcomeModalPanel",
                    "SleepFadeOverlay"
                };
                for (int i = 0; i < generatedNames.Length; i++)
                {
                    Transform existing = root.transform.Find(generatedNames[i]);
                    if (existing != null) Object.DestroyImmediate(existing.gameObject);
                }

                SleepModalView sleepModal = BuildSleepModal(root.transform);
                FamilyAndBillsModalView familyAndBillsModal = BuildFamilyAndBillsModal(root.transform);
                WeekendOutingModalView outingModal = BuildWeekendOutingModal(root.transform);
                ShopModalView shopModal = BuildShopModal(root.transform);
                MorningStatementModalView morningModal = BuildMorningStatementModal(root.transform);
                MonthlyLoanPaymentModalView monthlyLoanModal = BuildMonthlyLoanPaymentModal(root.transform);
                FamilyDialogueModalView dialogueModal = BuildFamilyDialogueModal(root.transform);
                DaughterInterruptionModalView daughterInterruptModal = BuildDaughterInterruptionModal(root.transform);
                OutcomeModalView outcomeModal = BuildOutcomeModal(root.transform);
                CanvasGroup fadeOverlay = BuildSleepFadeOverlay(root.transform);

                // Ensure SubtitleStrip has a crisp dark translucent scrim and renders cleanly above modals & Trading Mode
                Transform subTr = root.transform.Find("SubtitleStrip");
                if (subTr != null)
                {
                    RectTransform subRt = subTr.GetComponent<RectTransform>();
                    if (subRt != null)
                    {
                        subRt.anchoredPosition = new Vector2(0f, 114f);
                        subRt.sizeDelta = new Vector2(0f, 58f);
                    }
                    Image subBg = subTr.GetComponent<Image>();
                    if (subBg != null)
                    {
                        subBg.sprite = _pillSprite;
                        subBg.type = Image.Type.Sliced;
                        subBg.color = new Color(10f / 255f, 16f / 255f, 26f / 255f, 0.78f);
                        subBg.raycastTarget = false;
                    }
                    CanvasGroup subCg = subTr.GetComponent<CanvasGroup>();
                    if (subCg != null)
                    {
                        subCg.blocksRaycasts = false;
                        subCg.interactable = false;
                    }
                    Transform subTxtTr = subTr.Find("SubtitleText");
                    if (subTxtTr != null)
                    {
                        RectTransform stRt = subTxtTr.GetComponent<RectTransform>();
                        if (stRt != null)
                        {
                            stRt.anchorMin = Vector2.zero;
                            stRt.anchorMax = Vector2.one;
                            stRt.offsetMin = new Vector2(24f, 8f);
                            stRt.offsetMax = new Vector2(-24f, -8f);
                        }
                        TMP_Text subTmp = subTxtTr.GetComponent<TMP_Text>();
                        if (subTmp != null)
                        {
                            subTmp.color = InvestorProTheme.TextPrimary;
                            subTmp.raycastTarget = false;
                        }
                    }
                    subTr.SetSiblingIndex(Mathf.Max(0, fadeOverlay.transform.GetSiblingIndex()));
                }

                PlayerHudController hudCtrl = root.GetComponent<PlayerHudController>();
                HouseholdUiCoordinator coord = root.GetComponent<HouseholdUiCoordinator>();
                if (coord == null) coord = root.AddComponent<HouseholdUiCoordinator>();

                var so = new SerializedObject(coord);
                so.FindProperty("hudController").objectReferenceValue = hudCtrl;
                so.FindProperty("hudSync").objectReferenceValue = root.GetComponent<PlayerHudMarketSync>();
                so.FindProperty("sleepModal").objectReferenceValue = sleepModal;
                so.FindProperty("familyAndBillsModal").objectReferenceValue = familyAndBillsModal;
                so.FindProperty("weekendOutingModal").objectReferenceValue = outingModal;
                so.FindProperty("shopModal").objectReferenceValue = shopModal;
                so.FindProperty("morningStatementModal").objectReferenceValue = morningModal;
                so.FindProperty("monthlyLoanPaymentModal").objectReferenceValue = monthlyLoanModal;
                so.FindProperty("familyDialogueModal").objectReferenceValue = dialogueModal;
                so.FindProperty("daughterInterruptionModal").objectReferenceValue = daughterInterruptModal;
                so.FindProperty("outcomeModal").objectReferenceValue = outcomeModal;
                so.FindProperty("outingPhotoCatalog").objectReferenceValue = outingCatalog;
                so.FindProperty("sleepFadeOverlay").objectReferenceValue = fadeOverlay;
                so.ApplyModifiedPropertiesWithoutUndo();

                // Attach decoupled WifeVoiceCuePlayer + AudioSource on PlayerHUD
                AudioSource voiceSource = root.GetComponent<AudioSource>();
                if (voiceSource == null) voiceSource = root.AddComponent<AudioSource>();
                voiceSource.playOnAwake = false;
                WifeVoiceCuePlayer voicePlayer = root.GetComponent<WifeVoiceCuePlayer>();
                if (voicePlayer == null) voicePlayer = root.AddComponent<WifeVoiceCuePlayer>();
                var vpSo = new SerializedObject(voicePlayer);
                vpSo.FindProperty("hudController").objectReferenceValue = hudCtrl;
                vpSo.FindProperty("voiceAudioSource").objectReferenceValue = voiceSource;
                vpSo.FindProperty("subtitlesEnabled").boolValue = true;
                vpSo.FindProperty("subtitleDurationSeconds").floatValue = 8.0f;
                vpSo.ApplyModifiedPropertiesWithoutUndo();

                Transform hudBar = root.transform.Find("BottomHudBar");
                if (hudCtrl != null && hudBar != null)
                {
                    var hudSo = new SerializedObject(hudCtrl);
                    Transform divTr = hudBar.Find("NavDivider");
                    Transform dateTr = hudBar.Find("DatePill");
                    if (dateTr != null)
                    {
                        LayoutElement dLe = dateTr.GetComponent<LayoutElement>();
                        if (dLe != null)
                        {
                            dLe.minWidth = 248f;
                            dLe.preferredWidth = 316f;
                        }
                        TMP_Text dateTmp = dateTr.GetComponentInChildren<TMP_Text>(true);
                        if (dateTmp != null)
                        {
                            dateTmp.enableAutoSizing = true;
                            dateTmp.fontSizeMin = 17f;
                            dateTmp.fontSizeMax = 24f;
                            dateTmp.textWrappingMode = TextWrappingModes.NoWrap;
                            dateTmp.overflowMode = TextOverflowModes.Overflow;
                        }
                    }
                    Transform homeTr = hudBar.Find("HomeNavButton");
                    Transform shopTr = hudBar.Find("ShopNavButton");
                    Transform sleepTr = hudBar.Find("SleepNavButton");

                    TMP_Text hLbl = homeTr != null ? homeTr.GetComponentInChildren<TMP_Text>(true) : null;
                    TMP_Text shLbl = shopTr != null ? shopTr.GetComponentInChildren<TMP_Text>(true) : null;
                    TMP_Text slLbl = sleepTr != null ? sleepTr.GetComponentInChildren<TMP_Text>(true) : null;

                    if (hLbl != null) hLbl.text = "Family [H]";
                    if (shLbl != null) shLbl.text = "Shop [B]";
                    if (slLbl != null) slLbl.text = "Sleep [L]";

                    hudSo.FindProperty("navDivider").objectReferenceValue = divTr != null ? divTr.gameObject : null;
                    hudSo.FindProperty("homeLabel").objectReferenceValue = hLbl;
                    hudSo.FindProperty("shopLabel").objectReferenceValue = shLbl;
                    hudSo.FindProperty("sleepLabel").objectReferenceValue = slLbl;
                    hudSo.ApplyModifiedPropertiesWithoutUndo();
                }

                InteractionOptionsBarView optBar = root.GetComponentInChildren<InteractionOptionsBarView>(true);
                if (optBar != null)
                {
                    var optSo = new SerializedObject(optBar);
                    SerializedProperty fontProp = optSo.FindProperty("buttonFont");
                    if (fontProp != null)
                    {
                        fontProp.objectReferenceValue = _font;
                        optSo.ApplyModifiedPropertiesWithoutUndo();
                    }
                }

                SanitizeTmpHierarchy(root, _font);

                PrefabUtility.SaveAsPrefabAsset(root, PlayerHudPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static SleepModalView BuildSleepModal(Transform parent)
        {
            GameObject modal = CreateModalShell("SleepModalPanel", parent, new Vector2(760f, 500f), out Image card, out Button backdropBtn);
            AddTopAccent(card.transform, InvestorProTheme.AccentCyanBright);

            TMP_Text title = CreateText("Title", card.transform, "SLEEP", 16f, FontStyles.Bold, InvestorProTheme.TextSubtle, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(title.rectTransform, 32f, -18f, 300f, 22f);

            TMP_Text promptTxt = CreateText("PromptQuestion", card.transform, "Do you want to sleep till tomorrow 6am?", 26f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(promptTxt.rectTransform, 32f, -44f, 696f, 38f);

            TMP_Text datesTxt = CreateText("TransitionDates", card.transform, "Mon, Jun 02 (4:00 PM)   ->   Tue, Jun 03, 6:00 AM", 18f, FontStyles.Bold, InvestorProTheme.AccentCyanBright, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(datesTxt.rectTransform, 32f, -88f, 696f, 28f);

            GameObject stack = CreateRect("ContentStack", card.transform);
            RectTransform stRt = stack.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0f, 0f);
            stRt.anchorMax = new Vector2(1f, 1f);
            stRt.offsetMin = new Vector2(32f, 96f);
            stRt.offsetMax = new Vector2(-32f, -128f);
            var stVlg = stack.AddComponent<VerticalLayoutGroup>();
            stVlg.spacing = 12f;
            stVlg.childControlWidth = true;
            stVlg.childControlHeight = false;
            stVlg.childForceExpandWidth = true;
            stVlg.childForceExpandHeight = false;

            Image decayBox = CreateRoundedImage("MoodDecayBox", stack.transform, InvestorProTheme.BarNavy, _cardSprite);
            decayBox.gameObject.AddComponent<LayoutElement>().preferredHeight = 60f;
            TMP_Text decayTxt = CreateText("DecayText", decayBox.transform, "Overnight Family Mood Decay: -3% per person", 18f, FontStyles.Normal, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            StretchPadding(decayTxt.rectTransform, 20f, 0f);

            Image milestoneBox = CreateRoundedImage("MilestoneBanner", stack.transform, InvestorProTheme.BadgeSteadyBg, _cardSprite);
            milestoneBox.gameObject.AddComponent<LayoutElement>().preferredHeight = 86f;
            TMP_Text milestoneTxt = CreateText("MilestoneText", milestoneBox.transform, "Tomorrow Milestone", 17f, FontStyles.Bold, InvestorProTheme.WarningAmber, TextAlignmentOptions.MidlineLeft);
            StretchPadding(milestoneTxt.rectTransform, 20f, 8f);

            Image warningBox = CreateRoundedImage("WarningBanner", stack.transform, InvestorProTheme.CardSlateAlt, _cardSprite);
            warningBox.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;
            TMP_Text warningTxt = CreateText("WarningText", warningBox.transform, "Market status note", 16f, FontStyles.Normal, InvestorProTheme.WarningAmber, TextAlignmentOptions.MidlineLeft);
            StretchPadding(warningTxt.rectTransform, 20f, 6f);

            Button cancelBtn = CreateCompactButton("CancelBtn", card.transform, "No", 240f, 52f, InvestorProTheme.CardSlateAlt, InvestorProTheme.TextPrimary, 20f, out _, out TMP_Text cancelLbl);
            SetBottomLeftRect(cancelBtn.GetComponent<RectTransform>(), 32f, 28f, 240f, 52f);

            Button confirmBtn = CreateCompactButton("ConfirmSleepBtn", card.transform, "Yes", 430f, 52f, InvestorProTheme.AccentCyan, InvestorProTheme.TextPrimary, 20f, out _, out TMP_Text confirmLbl);
            SetBottomRightRect(confirmBtn.GetComponent<RectTransform>(), -32f, 28f, 430f, 52f);

            var view = modal.AddComponent<SleepModalView>();
            var so = new SerializedObject(view);
            so.FindProperty("promptQuestionText").objectReferenceValue = promptTxt;
            so.FindProperty("transitionDatesText").objectReferenceValue = datesTxt;
            so.FindProperty("moodDecayPreviewText").objectReferenceValue = decayTxt;
            so.FindProperty("milestoneBanner").objectReferenceValue = milestoneBox.gameObject;
            so.FindProperty("milestoneBannerText").objectReferenceValue = milestoneTxt;
            so.FindProperty("warningBanner").objectReferenceValue = warningBox.gameObject;
            so.FindProperty("warningBannerText").objectReferenceValue = warningTxt;
            so.FindProperty("confirmSleepButton").objectReferenceValue = confirmBtn;
            so.FindProperty("confirmSleepLabel").objectReferenceValue = confirmLbl;
            so.FindProperty("cancelButton").objectReferenceValue = cancelBtn;
            so.FindProperty("cancelLabel").objectReferenceValue = cancelLbl;
            so.FindProperty("backdropButton").objectReferenceValue = backdropBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            modal.SetActive(false);
            return view;
        }

        private static FamilyAndBillsModalView BuildFamilyAndBillsModal(Transform parent)
        {
            GameObject modal = CreateModalShell("FamilyAndBillsModalPanel", parent, new Vector2(1040f, 790f), out Image card, out Button backdropBtn);
            AddTopAccent(card.transform, InvestorProTheme.AccentCyanBright);

            TMP_Text title = CreateText("Title", card.transform, "FAMILY & BILLS", 28f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(title.rectTransform, 32f, -20f, 400f, 38f);

            // 2-Tab Bar
            GameObject tabBar = CreateRect("TabBar", card.transform);
            RectTransform tbRt = tabBar.GetComponent<RectTransform>();
            tbRt.anchorMin = new Vector2(0f, 1f);
            tbRt.anchorMax = new Vector2(0f, 1f);
            tbRt.pivot = new Vector2(0f, 1f);
            tbRt.anchoredPosition = new Vector2(360f, -20f);
            tbRt.sizeDelta = new Vector2(440f, 44f);
            var tbHlg = tabBar.AddComponent<HorizontalLayoutGroup>();
            tbHlg.spacing = 12f;
            tbHlg.childControlWidth = false;
            tbHlg.childControlHeight = true;

            Button familyTabBtn = CreateCompactButton("FamilyTabBtn", tabBar.transform, "Family", 200f, 44f, InvestorProTheme.AccentCyan, InvestorProTheme.TextPrimary, 17f, out Image familyTabBg, out TMP_Text familyTabLbl);
            Button loanTabBtn = CreateCompactButton("LoanTabBtn", tabBar.transform, "Loan & Bills", 210f, 44f, InvestorProTheme.CardSlateAlt, InvestorProTheme.TextMuted, 17f, out Image loanTabBg, out TMP_Text loanTabLbl);

            Button closeBtn = CreateCompactButton("CloseBtn", card.transform, "Close", 128f, 44f, InvestorProTheme.CardSlateAlt, InvestorProTheme.TextPrimary, 17f, out _, out _);
            RectTransform clRt = closeBtn.GetComponent<RectTransform>();
            clRt.anchorMin = new Vector2(1f, 1f);
            clRt.anchorMax = new Vector2(1f, 1f);
            clRt.pivot = new Vector2(1f, 1f);
            clRt.anchoredPosition = new Vector2(-28f, -20f);
            clRt.sizeDelta = new Vector2(128f, 44f);

            // ==================== TAB 1: FAMILY ====================
            GameObject familyPanel = CreateRect("FamilyTabPanel", card.transform);
            RectTransform fpRt = familyPanel.GetComponent<RectTransform>();
            fpRt.anchorMin = Vector2.zero;
            fpRt.anchorMax = Vector2.one;
            fpRt.offsetMin = new Vector2(32f, 24f);
            fpRt.offsetMax = new Vector2(-32f, -78f);

            // Moods Row Box
            Image moodBox = CreateRoundedImage("MoodsBox", familyPanel.transform, InvestorProTheme.BarNavy, _cardSprite);
            RectTransform mbRt = moodBox.rectTransform;
            mbRt.anchorMin = new Vector2(0f, 1f);
            mbRt.anchorMax = new Vector2(1f, 1f);
            mbRt.pivot = new Vector2(0.5f, 1f);
            mbRt.anchoredPosition = Vector2.zero;
            mbRt.sizeDelta = new Vector2(0f, 122f);

            TMP_Text moodHdr = CreateText("MoodHdr", moodBox.transform, "FAMILY MOOD", 14f, FontStyles.Bold, InvestorProTheme.TextSubtle, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(moodHdr.rectTransform, 22f, -12f, 240f, 22f);
            TMP_Text combinedBadge = CreateText("CombinedBadge", moodBox.transform, "Combined: 75% (Happy)", 18f, FontStyles.Bold, InvestorProTheme.PositiveGreen, TextAlignmentOptions.MidlineRight);
            combinedBadge.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            combinedBadge.rectTransform.anchorMax = new Vector2(1f, 1f);
            combinedBadge.rectTransform.pivot = new Vector2(1f, 1f);
            combinedBadge.rectTransform.anchoredPosition = new Vector2(-22f, -10f);
            combinedBadge.rectTransform.sizeDelta = new Vector2(0f, 26f);

            GameObject moodCols = CreateRect("MoodCols", moodBox.transform);
            RectTransform mcRt = moodCols.GetComponent<RectTransform>();
            mcRt.anchorMin = new Vector2(0f, 0f);
            mcRt.anchorMax = new Vector2(1f, 1f);
            mcRt.offsetMin = new Vector2(22f, 16f);
            mcRt.offsetMax = new Vector2(-22f, -42f);
            var mcHlg = moodCols.AddComponent<HorizontalLayoutGroup>();
            mcHlg.spacing = 24f;
            mcHlg.childControlWidth = true;
            mcHlg.childControlHeight = true;
            mcHlg.childForceExpandWidth = true;
            mcHlg.childForceExpandHeight = true;

            BuildMoodBarColumn("FatherMood", moodCols.transform, "Father: 75% (Happy)", out Image fatherFill, out TMP_Text fatherTxt);
            BuildMoodBarColumn("WifeMood", moodCols.transform, "Wife: 75% (Happy)", out Image wifeFill, out TMP_Text wifeTxt);
            BuildMoodBarColumn("DaughterMood", moodCols.transform, "Daughter: 75% (Happy)", out Image daughterFill, out TMP_Text daughterTxt);

            // Daily Family Actions Stack
            GameObject actionsStack = CreateRect("DailyActions", familyPanel.transform);
            RectTransform asRt = actionsStack.GetComponent<RectTransform>();
            asRt.anchorMin = new Vector2(0f, 1f);
            asRt.anchorMax = new Vector2(1f, 1f);
            asRt.pivot = new Vector2(0.5f, 1f);
            asRt.anchoredPosition = new Vector2(0f, -138f);
            asRt.sizeDelta = new Vector2(0f, 276f);
            var asVlg = actionsStack.AddComponent<VerticalLayoutGroup>();
            asVlg.spacing = 12f;
            asVlg.childControlWidth = true;
            asVlg.childControlHeight = false;
            asVlg.childForceExpandWidth = true;

            BuildFamilyActionCard("WifeTimeCard", actionsStack.transform, "Spend Time with Wife", "$0 | Skips 3 hrs", "Start",
                out Button wifeTimeBtn, out TMP_Text wifeTimeTitle, out TMP_Text wifeTimeDesc, out TMP_Text wifeTimeStatus);
            BuildFamilyActionCard("DaughterTimeCard", actionsStack.transform, "Play with Daughter", "$0 | Skips 3 hrs", "Start",
                out Button daughterTimeBtn, out TMP_Text daughterTimeTitle, out TMP_Text daughterTimeDesc, out TMP_Text daughterTimeStatus);
            BuildFamilyActionCard("EveningFamilyCard", actionsStack.transform, "Evening Family Time (5:00 PM - 11:00 PM)", "$0 | Book before 4:30 PM", "Book",
                out Button eveningFamilyBtn, out TMP_Text eveningFamilyTitle, out TMP_Text eveningFamilyDesc, out TMP_Text eveningFamilyStatus);

            // Weekend Outings Section
            TMP_Text outingsHdr = CreateText("OutingsHdr", familyPanel.transform, "WEEKEND OUTINGS (FULL DAY -> NEXT DAY 6:00 AM)", 14f, FontStyles.Bold, InvestorProTheme.TextSubtle, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(outingsHdr.rectTransform, 2f, -434f, 620f, 24f);
            TMP_Text outingsLocked = CreateText("OutingsLockedHint", familyPanel.transform, "Available Saturday & Sunday", 15f, FontStyles.Bold, InvestorProTheme.WarningAmber, TextAlignmentOptions.MidlineRight);
            outingsLocked.rectTransform.anchorMin = new Vector2(0.55f, 1f);
            outingsLocked.rectTransform.anchorMax = new Vector2(1f, 1f);
            outingsLocked.rectTransform.pivot = new Vector2(1f, 1f);
            outingsLocked.rectTransform.anchoredPosition = new Vector2(-2f, -434f);
            outingsLocked.rectTransform.sizeDelta = new Vector2(0f, 24f);

            GameObject outingRow = CreateRect("WeekendOutingRow", familyPanel.transform);
            RectTransform orRt = outingRow.GetComponent<RectTransform>();
            orRt.anchorMin = new Vector2(0f, 1f);
            orRt.anchorMax = new Vector2(1f, 1f);
            orRt.pivot = new Vector2(0.5f, 1f);
            orRt.anchoredPosition = new Vector2(0f, -464f);
            orRt.sizeDelta = new Vector2(0f, 174f);
            var orHlg = outingRow.AddComponent<HorizontalLayoutGroup>();
            orHlg.spacing = 16f;
            orHlg.childControlWidth = true;
            orHlg.childControlHeight = true;
            orHlg.childForceExpandWidth = true;
            orHlg.childForceExpandHeight = true;

            BuildOutingTierCard("OutingParkCard", outingRow.transform, "Park & Ice Cream", "$40", "+8 Father | +10 Wife | +12 Daughter", out Button outingParkBtn, out TMP_Text outingParkStatus);
            BuildOutingTierCard("OutingMovieCard", outingRow.transform, "Movie & Dinner", "$110", "+12 Father | +16 Wife | +15 Daughter", out Button outingMovieBtn, out TMP_Text outingMovieStatus);
            BuildOutingTierCard("OutingMallCard", outingRow.transform, "Shopping Mall & Treat", "$220", "+16 Father | +22 Wife | +22 Daughter", out Button outingMallBtn, out TMP_Text outingMallStatus);

            TMP_Text famFeedback = CreateText("FamilyFeedbackText", familyPanel.transform, "Tip: Pick 1 person per day (Wife OR Daughter). Takes 1 hr during trading hours (10 AM - 4 PM) or 3 hrs outside trading hours.", 14f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            SetBottomLeftRect(famFeedback.rectTransform, 2f, 4f, 960f, 28f);

            // ==================== TAB 2: LOAN & BILLS ====================
            GameObject loanPanel = CreateRect("LoanTabPanel", card.transform);
            RectTransform lpRt = loanPanel.GetComponent<RectTransform>();
            lpRt.anchorMin = Vector2.zero;
            lpRt.anchorMax = Vector2.one;
            lpRt.offsetMin = new Vector2(32f, 24f);
            lpRt.offsetMax = new Vector2(-32f, -78f);

            Image loanBox = CreateCardBox("LoanSection", loanPanel.transform, 0f, -6f, 0f, 356f, InvestorProTheme.BarNavy);

            TMP_Text loanHdr = CreateText("LoanSectionHdr", loanBox.transform, "MEDICAL LOAN", 14f, FontStyles.Bold, InvestorProTheme.TextSubtle, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(loanHdr.rectTransform, 22f, -14f, 240f, 22f);

            TMP_Text principalTxt = CreateText("LoanPrincipalText", loanBox.transform, "$10,000.00", 30f, FontStyles.Bold, InvestorProTheme.NegativeRed, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(principalTxt.rectTransform, 22f, -38f, 290f, 40f);

            TMP_Text emiTxt = CreateText("EmiRateAndDueText", loanBox.transform, "Rate: 4%/mo  |  Next EMI (Jun 25): $400.00", 17f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineRight);
            emiTxt.rectTransform.anchorMin = new Vector2(0.32f, 1f);
            emiTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            emiTxt.rectTransform.pivot = new Vector2(1f, 1f);
            emiTxt.rectTransform.anchoredPosition = new Vector2(-22f, -42f);
            emiTxt.rectTransform.sizeDelta = new Vector2(0f, 32f);

            Image overdueEmiBg = CreateCardBox("OverdueEmiBanner", loanBox.transform, 22f, -84f, -44f, 44f, InvestorProTheme.NegativePillBg);
            TMP_Text overdueEmiTxt = CreateText("OverdueEmiText", overdueEmiBg.transform, "OVERDUE EMI: $400.00", 16f, FontStyles.Bold, InvestorProTheme.NegativeRed, TextAlignmentOptions.MidlineLeft);
            overdueEmiTxt.rectTransform.anchorMin = Vector2.zero;
            overdueEmiTxt.rectTransform.anchorMax = new Vector2(0.70f, 1f);
            overdueEmiTxt.rectTransform.offsetMin = new Vector2(14f, 0f);
            overdueEmiTxt.rectTransform.offsetMax = Vector2.zero;
            Button payOverdueEmiBtn = CreateCompactButton("PayOverdueEmiBtn", overdueEmiBg.transform, "Pay Overdue EMI", 210f, 34f, InvestorProTheme.SellRedBg, InvestorProTheme.TextPrimary, 15f, out _, out _);
            RectTransform poeRt = payOverdueEmiBtn.GetComponent<RectTransform>();
            poeRt.anchorMin = new Vector2(1f, 0.5f);
            poeRt.anchorMax = new Vector2(1f, 0.5f);
            poeRt.pivot = new Vector2(1f, 0.5f);
            poeRt.anchoredPosition = new Vector2(-10f, 0f);
            poeRt.sizeDelta = new Vector2(210f, 34f);
            overdueEmiBg.gameObject.SetActive(false);

            TMP_Text repayHdr = CreateText("RepayHdr", loanBox.transform, "REPAY PRINCIPAL", 14f, FontStyles.Bold, InvestorProTheme.TextSubtle, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(repayHdr.rectTransform, 22f, -138f, 300f, 22f);

            GameObject ctrlRow = CreateRect("RepayControlsRow", loanBox.transform);
            RectTransform rcRt = ctrlRow.GetComponent<RectTransform>();
            rcRt.anchorMin = new Vector2(0f, 1f);
            rcRt.anchorMax = new Vector2(1f, 1f);
            rcRt.pivot = new Vector2(0.5f, 1f);
            rcRt.anchoredPosition = new Vector2(0f, -166f);
            rcRt.sizeDelta = new Vector2(-44f, 48f);
            var hlg = ctrlRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childControlWidth = false;
            hlg.childControlHeight = true;

            Button minusBtn = CreateCompactButton("MinusBtn", ctrlRow.transform, "-$50", 78f, 48f, InvestorProTheme.CardSlateAlt, InvestorProTheme.TextPrimary, 17f, out _, out _);
            Image amtPill = CreateRoundedImage("AmountPill", ctrlRow.transform, InvestorProTheme.CardSlate, _pillSprite);
            amtPill.GetComponent<RectTransform>().sizeDelta = new Vector2(170f, 48f);
            amtPill.gameObject.AddComponent<LayoutElement>().preferredWidth = 170f;
            TMP_Text repayAmtTxt = CreateText("AmountText", amtPill.transform, "$500.00", 20f, FontStyles.Bold, InvestorProTheme.AccentCyanBright, TextAlignmentOptions.Center);
            StretchFull(repayAmtTxt.rectTransform);
            Button plusBtn = CreateCompactButton("PlusBtn", ctrlRow.transform, "+$50", 78f, 48f, InvestorProTheme.CardSlateAlt, InvestorProTheme.TextPrimary, 17f, out _, out _);
            Button p100 = CreateCompactButton("Preset100", ctrlRow.transform, "$100", 92f, 48f, InvestorProTheme.ChipInactive, InvestorProTheme.TextPrimary, 16f, out _, out _);
            Button p500 = CreateCompactButton("Preset500", ctrlRow.transform, "$500", 92f, 48f, InvestorProTheme.ChipInactive, InvestorProTheme.TextPrimary, 16f, out _, out _);
            Button p1000 = CreateCompactButton("Preset1000", ctrlRow.transform, "$1,000", 104f, 48f, InvestorProTheme.ChipInactive, InvestorProTheme.TextPrimary, 16f, out _, out _);
            Button pMax = CreateCompactButton("PresetMax", ctrlRow.transform, "Max", 92f, 48f, InvestorProTheme.InfoBtnBg, InvestorProTheme.AccentCyanBright, 16f, out _, out _);

            TMP_Text cashPrev = CreateText("CashPreview", loanBox.transform, "Cash: $5,000.00  ->  $4,500.00", 18f, FontStyles.Normal, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(cashPrev.rectTransform, 22f, -228f, 430f, 28f);
            TMP_Text loanPrev = CreateText("LoanPreview", loanBox.transform, "Loan: $10,000.00  ->  $9,500.00", 18f, FontStyles.Bold, InvestorProTheme.AccentCyanBright, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(loanPrev.rectTransform, 460f, -228f, 430f, 28f);

            TMP_Text feedbackTxt = CreateText("FeedbackText", loanBox.transform, "", 15f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(feedbackTxt.rectTransform, 22f, -270f, 640f, 56f);

            Button confirmPayBtn = CreateCompactButton("ConfirmPaymentBtn", loanBox.transform, "Confirm Payment", 240f, 48f, InvestorProTheme.BuyGreenBg, InvestorProTheme.TextPrimary, 18f, out _, out _);
            SetBottomRightRect(confirmPayBtn.GetComponent<RectTransform>(), -22f, 20f, 240f, 48f);

            Image billsBox = CreateCardBox("BillsDividendsSection", loanPanel.transform, 0f, -382f, 0f, 164f, InvestorProTheme.BarNavy);
            TMP_Text billsHdr = CreateText("BillsHdr", billsBox.transform, "UPCOMING BILLS & DIVIDENDS", 14f, FontStyles.Bold, InvestorProTheme.TextSubtle, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(billsHdr.rectTransform, 22f, -14f, 400f, 22f);
            TMP_Text nextBillTxt = CreateText("NextBillDueText", billsBox.transform, "Household bills arrive on the 5th of each month.", 17f, FontStyles.Normal, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            nextBillTxt.enableAutoSizing = true;
            nextBillTxt.fontSizeMin = 13f;
            nextBillTxt.fontSizeMax = 17f;
            SetTopLeftRect(nextBillTxt.rectTransform, 22f, -46f, 470f, 28f);
            TMP_Text estDivTxt = CreateText("EstDividendsText", billsBox.transform, "Est. Dividends (Jul 01): +$0.00/mo", 17f, FontStyles.Bold, InvestorProTheme.PositiveGreen, TextAlignmentOptions.MidlineLeft);
            estDivTxt.enableAutoSizing = true;
            estDivTxt.fontSizeMin = 13f;
            estDivTxt.fontSizeMax = 17f;
            SetTopLeftRect(estDivTxt.rectTransform, 504f, -46f, 430f, 28f);

            Image overdueBillBg = CreateCardBox("OverdueBillBanner", billsBox.transform, 22f, -92f, -44f, 48f, InvestorProTheme.NegativePillBg);
            TMP_Text overdueBillTxt = CreateText("OverdueBillText", overdueBillBg.transform, "OVERDUE BILL: $75.00", 16f, FontStyles.Bold, InvestorProTheme.NegativeRed, TextAlignmentOptions.MidlineLeft);
            overdueBillTxt.rectTransform.anchorMin = Vector2.zero;
            overdueBillTxt.rectTransform.anchorMax = new Vector2(0.70f, 1f);
            overdueBillTxt.rectTransform.offsetMin = new Vector2(14f, 0f);
            overdueBillTxt.rectTransform.offsetMax = Vector2.zero;
            Button payOverdueBillBtn = CreateCompactButton("PayOverdueBillBtn", overdueBillBg.transform, "Pay Overdue Bill", 210f, 34f, InvestorProTheme.SellRedBg, InvestorProTheme.TextPrimary, 15f, out _, out _);
            RectTransform pobRt = payOverdueBillBtn.GetComponent<RectTransform>();
            pobRt.anchorMin = new Vector2(1f, 0.5f);
            pobRt.anchorMax = new Vector2(1f, 0.5f);
            pobRt.pivot = new Vector2(1f, 0.5f);
            pobRt.anchoredPosition = new Vector2(-10f, 0f);
            pobRt.sizeDelta = new Vector2(210f, 34f);
            overdueBillBg.gameObject.SetActive(false);

            Image decayBox = CreateCardBox("ComfortDecaySection", loanPanel.transform, 0f, -566f, 0f, 92f, InvestorProTheme.BarNavy);
            TMP_Text decayHdr = CreateText("DecayHdr", decayBox.transform, "HOME COMFORT & MOOD DECAY", 14f, FontStyles.Bold, InvestorProTheme.TextSubtle, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(decayHdr.rectTransform, 22f, -14f, 400f, 22f);
            TMP_Text decaySummaryTxt = CreateText("MoodDecaySummaryText", decayBox.transform, "Daily Mood Decay: -3%/day", 18f, FontStyles.Normal, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(decaySummaryTxt.rectTransform, 22f, -44f, 900f, 28f);

            loanPanel.SetActive(false);

            var view = modal.AddComponent<FamilyAndBillsModalView>();
            var so = new SerializedObject(view);
            so.FindProperty("familyTabButton").objectReferenceValue = familyTabBtn;
            so.FindProperty("familyTabBg").objectReferenceValue = familyTabBg;
            so.FindProperty("familyTabLabel").objectReferenceValue = familyTabLbl;
            so.FindProperty("loanTabButton").objectReferenceValue = loanTabBtn;
            so.FindProperty("loanTabBg").objectReferenceValue = loanTabBg;
            so.FindProperty("loanTabLabel").objectReferenceValue = loanTabLbl;
            so.FindProperty("familyTabPanel").objectReferenceValue = familyPanel;
            so.FindProperty("loanTabPanel").objectReferenceValue = loanPanel;
            so.FindProperty("combinedMoodBadgeText").objectReferenceValue = combinedBadge;
            so.FindProperty("fatherMoodFill").objectReferenceValue = fatherFill;
            so.FindProperty("fatherMoodText").objectReferenceValue = fatherTxt;
            so.FindProperty("wifeMoodFill").objectReferenceValue = wifeFill;
            so.FindProperty("wifeMoodText").objectReferenceValue = wifeTxt;
            so.FindProperty("daughterMoodFill").objectReferenceValue = daughterFill;
            so.FindProperty("daughterMoodText").objectReferenceValue = daughterTxt;
            so.FindProperty("wifeTimeButton").objectReferenceValue = wifeTimeBtn;
            so.FindProperty("wifeTimeTitleText").objectReferenceValue = wifeTimeTitle;
            so.FindProperty("wifeTimeDescText").objectReferenceValue = wifeTimeDesc;
            so.FindProperty("wifeTimeStatusText").objectReferenceValue = wifeTimeStatus;
            so.FindProperty("daughterTimeButton").objectReferenceValue = daughterTimeBtn;
            so.FindProperty("daughterTimeTitleText").objectReferenceValue = daughterTimeTitle;
            so.FindProperty("daughterTimeDescText").objectReferenceValue = daughterTimeDesc;
            so.FindProperty("daughterTimeStatusText").objectReferenceValue = daughterTimeStatus;
            so.FindProperty("eveningFamilyButton").objectReferenceValue = eveningFamilyBtn;
            so.FindProperty("eveningFamilyTitleText").objectReferenceValue = eveningFamilyTitle;
            so.FindProperty("eveningFamilyDescText").objectReferenceValue = eveningFamilyDesc;
            so.FindProperty("eveningFamilyStatusText").objectReferenceValue = eveningFamilyStatus;
            so.FindProperty("weekendOutingsLockedHint").objectReferenceValue = outingsLocked.gameObject;
            so.FindProperty("outingParkButton").objectReferenceValue = outingParkBtn;
            so.FindProperty("outingParkStatusText").objectReferenceValue = outingParkStatus;
            so.FindProperty("outingMovieButton").objectReferenceValue = outingMovieBtn;
            so.FindProperty("outingMovieStatusText").objectReferenceValue = outingMovieStatus;
            so.FindProperty("outingMallButton").objectReferenceValue = outingMallBtn;
            so.FindProperty("outingMallStatusText").objectReferenceValue = outingMallStatus;
            so.FindProperty("familyFeedbackText").objectReferenceValue = famFeedback;
            so.FindProperty("loanPrincipalText").objectReferenceValue = principalTxt;
            so.FindProperty("emiRateAndDueText").objectReferenceValue = emiTxt;
            so.FindProperty("overdueEmiBanner").objectReferenceValue = overdueEmiBg.gameObject;
            so.FindProperty("overdueEmiText").objectReferenceValue = overdueEmiTxt;
            so.FindProperty("payOverdueEmiButton").objectReferenceValue = payOverdueEmiBtn;
            so.FindProperty("repayAmountValueText").objectReferenceValue = repayAmtTxt;
            so.FindProperty("repayCashPreviewText").objectReferenceValue = cashPrev;
            so.FindProperty("repayLoanPreviewText").objectReferenceValue = loanPrev;
            so.FindProperty("feedbackText").objectReferenceValue = feedbackTxt;
            so.FindProperty("minusButton").objectReferenceValue = minusBtn;
            so.FindProperty("plusButton").objectReferenceValue = plusBtn;
            so.FindProperty("preset100Button").objectReferenceValue = p100;
            so.FindProperty("preset500Button").objectReferenceValue = p500;
            so.FindProperty("preset1000Button").objectReferenceValue = p1000;
            so.FindProperty("presetMaxButton").objectReferenceValue = pMax;
            so.FindProperty("confirmPaymentButton").objectReferenceValue = confirmPayBtn;
            so.FindProperty("nextBillDueText").objectReferenceValue = nextBillTxt;
            so.FindProperty("estDividendsText").objectReferenceValue = estDivTxt;
            so.FindProperty("overdueBillBanner").objectReferenceValue = overdueBillBg.gameObject;
            so.FindProperty("overdueBillText").objectReferenceValue = overdueBillTxt;
            so.FindProperty("payOverdueBillButton").objectReferenceValue = payOverdueBillBtn;
            so.FindProperty("moodDecaySummaryText").objectReferenceValue = decaySummaryTxt;
            so.FindProperty("closeButton").objectReferenceValue = closeBtn;
            so.FindProperty("backdropButton").objectReferenceValue = backdropBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            modal.SetActive(false);
            return view;
        }

        private static void BuildMoodBarColumn(string name, Transform parent, string initialLabel, out Image fillImg, out TMP_Text labelTxt)
        {
            GameObject col = CreateRect(name, parent);
            labelTxt = CreateText("Label", col.transform, initialLabel, 17f, FontStyles.Bold, InvestorProTheme.PositiveGreen, TextAlignmentOptions.MidlineLeft);
            labelTxt.rectTransform.anchorMin = new Vector2(0f, 0.55f);
            labelTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            labelTxt.rectTransform.offsetMin = Vector2.zero;
            labelTxt.rectTransform.offsetMax = Vector2.zero;

            Image track = CreateRoundedImage("Track", col.transform, InvestorProTheme.CardSlateAlt, _pillSprite);
            track.rectTransform.anchorMin = new Vector2(0f, 0.14f);
            track.rectTransform.anchorMax = new Vector2(1f, 0.44f);
            track.rectTransform.offsetMin = Vector2.zero;
            track.rectTransform.offsetMax = Vector2.zero;

            fillImg = CreateRoundedImage("Fill", track.transform, InvestorProTheme.PositiveGreen, _pillSprite);
            StretchFull(fillImg.rectTransform);
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillAmount = 0.75f;
        }

        private static void BuildFamilyActionCard(
            string name, Transform parent, string title, string desc, string btnLabel,
            out Button actionBtn, out TMP_Text titleTxt, out TMP_Text descTxt, out TMP_Text statusTxt)
        {
            Image bg = CreateRoundedImage(name, parent, InvestorProTheme.BarNavy, _cardSprite);
            bg.gameObject.AddComponent<LayoutElement>().preferredHeight = 84f;

            titleTxt = CreateText("Title", bg.transform, title, 19f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(titleTxt.rectTransform, 22f, -12f, 600f, 28f);

            descTxt = CreateText("Desc", bg.transform, desc, 15f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            descTxt.enableAutoSizing = true;
            descTxt.fontSizeMin = 11.5f;
            descTxt.fontSizeMax = 15f;
            descTxt.textWrappingMode = TextWrappingModes.NoWrap;
            SetTopLeftRect(descTxt.rectTransform, 22f, -44f, 480f, 24f);

            statusTxt = CreateText("Status", bg.transform, "Available", 14f, FontStyles.Bold, InvestorProTheme.PositiveGreen, TextAlignmentOptions.MidlineRight);
            statusTxt.enableAutoSizing = true;
            statusTxt.fontSizeMin = 10.5f;
            statusTxt.fontSizeMax = 14f;
            statusTxt.rectTransform.anchorMin = new Vector2(0.54f, 0.5f);
            statusTxt.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            statusTxt.rectTransform.pivot = new Vector2(1f, 0.5f);
            statusTxt.rectTransform.anchoredPosition = new Vector2(-172f, 0f);
            statusTxt.rectTransform.sizeDelta = new Vector2(0f, 44f);

            actionBtn = CreateCompactButton("ActionBtn", bg.transform, btnLabel, 136f, 44f, InvestorProTheme.AccentCyan, InvestorProTheme.TextPrimary, 16f, out _, out _);
            RectTransform abRt = actionBtn.GetComponent<RectTransform>();
            abRt.anchorMin = new Vector2(1f, 0.5f);
            abRt.anchorMax = new Vector2(1f, 0.5f);
            abRt.pivot = new Vector2(1f, 0.5f);
            abRt.anchoredPosition = new Vector2(-20f, 0f);
            abRt.sizeDelta = new Vector2(136f, 44f);
        }

        private static void BuildOutingTierCard(
            string name, Transform parent, string title, string price, string boosts,
            out Button goBtn, out TMP_Text statusTxt)
        {
            Image bg = CreateRoundedImage(name, parent, InvestorProTheme.BarNavy, _cardSprite);
            Image border = CreateRoundedImage("Border", bg.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
            StretchFull(border.rectTransform);
            border.raycastTarget = false;

            TMP_Text t = CreateText("Title", bg.transform, title, 17f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            t.enableAutoSizing = true;
            t.fontSizeMin = 13f;
            t.fontSizeMax = 17f;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            SetTopLeftRect(t.rectTransform, 18f, -14f, 212f, 26f);

            TMP_Text p = CreateText("Price", bg.transform, price, 20f, FontStyles.Bold, InvestorProTheme.WarningAmber, TextAlignmentOptions.MidlineRight);
            p.rectTransform.anchorMin = new Vector2(0.65f, 1f);
            p.rectTransform.anchorMax = new Vector2(1f, 1f);
            p.rectTransform.pivot = new Vector2(1f, 1f);
            p.rectTransform.anchoredPosition = new Vector2(-18f, -14f);
            p.rectTransform.sizeDelta = new Vector2(0f, 26f);

            TMP_Text b = CreateText("Boosts", bg.transform, boosts, 14f, FontStyles.Normal, InvestorProTheme.PositiveGreen, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(b.rectTransform, 18f, -48f, 280f, 28f);

            statusTxt = CreateText("Status", bg.transform, "Sat/Sun Only", 13f, FontStyles.Bold, InvestorProTheme.TextSubtle, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(statusTxt.rectTransform, 18f, -84f, 260f, 22f);

            goBtn = CreateCompactButton("OutingBtn", bg.transform, "Go Out", 140f, 38f, InvestorProTheme.BuyGreenBg, InvestorProTheme.TextPrimary, 15f, out _, out _);
            RectTransform rt = goBtn.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 14f);
            rt.sizeDelta = new Vector2(-36f, 38f);
        }

        private static WeekendOutingModalView BuildWeekendOutingModal(Transform parent)
        {
            GameObject modal = CreateModalShell("WeekendOutingModalPanel", parent, new Vector2(780f, 640f), out Image card, out Button backdropBtn);
            AddTopAccent(card.transform, InvestorProTheme.PositiveGreen);

            TMP_Text badge = CreateText("Badge", card.transform, "WEEKEND MEMORY", 14f, FontStyles.Bold, InvestorProTheme.PositiveGreen, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(badge.rectTransform, 32f, -20f, 260f, 22f);

            TMP_Text title = CreateText("Title", card.transform, "Park & Ice Cream", 30f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(title.rectTransform, 32f, -44f, 710f, 40f);

            Image photoFrame = CreateRoundedImage("PhotoFrame", card.transform, InvestorProTheme.BarNavy, _cardSprite);
            RectTransform pfRt = photoFrame.rectTransform;
            pfRt.anchorMin = new Vector2(0.5f, 1f);
            pfRt.anchorMax = new Vector2(0.5f, 1f);
            pfRt.pivot = new Vector2(0.5f, 1f);
            pfRt.anchoredPosition = new Vector2(0f, -96f);
            pfRt.sizeDelta = new Vector2(716f, 310f);

            Image photoImg = CreateRoundedImage("PhotoImage", photoFrame.transform, Color.white, null);
            StretchPadding(photoImg.rectTransform, 6f, 6f);
            photoImg.preserveAspect = false;

            TMP_Text caption = CreateText("Caption", card.transform, "Sunny afternoon at the park", 21f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.Center);
            SetTopLeftRect(caption.rectTransform, 32f, -422f, 716f, 30f);

            TMP_Text summary = CreateText("Summary", card.transform, "The whole family laughed and enjoyed cones under the trees.", 16f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.Center);
            SetTopLeftRect(summary.rectTransform, 32f, -456f, 716f, 38f);

            TMP_Text deltas = CreateText("MoodDeltas", card.transform, "Father +8   |   Wife +10   |   Daughter +12", 20f, FontStyles.Bold, InvestorProTheme.PositiveGreen, TextAlignmentOptions.Center);
            SetTopLeftRect(deltas.rectTransform, 32f, -502f, 716f, 30f);

            TMP_Text costTxt = CreateText("CostText", card.transform, "Spent: -$40.00  |  Full Day -> Tomorrow 6:00 AM", 15f, FontStyles.Normal, InvestorProTheme.WarningAmber, TextAlignmentOptions.Center);
            SetTopLeftRect(costTxt.rectTransform, 32f, -536f, 716f, 24f);

            Button contBtn = CreateCompactButton("ContinueBtn", card.transform, "Continue", 260f, 48f, InvestorProTheme.AccentCyan, InvestorProTheme.TextPrimary, 19f, out _, out _);
            RectTransform cbRt = contBtn.GetComponent<RectTransform>();
            cbRt.anchorMin = new Vector2(0.5f, 0f);
            cbRt.anchorMax = new Vector2(0.5f, 0f);
            cbRt.pivot = new Vector2(0.5f, 0f);
            cbRt.anchoredPosition = new Vector2(0f, 24f);
            cbRt.sizeDelta = new Vector2(260f, 48f);

            var view = modal.AddComponent<WeekendOutingModalView>();
            var so = new SerializedObject(view);
            so.FindProperty("badgeText").objectReferenceValue = badge;
            so.FindProperty("titleText").objectReferenceValue = title;
            so.FindProperty("photoImage").objectReferenceValue = photoImg;
            so.FindProperty("captionText").objectReferenceValue = caption;
            so.FindProperty("summaryText").objectReferenceValue = summary;
            so.FindProperty("costText").objectReferenceValue = costTxt;
            so.FindProperty("moodDeltasText").objectReferenceValue = deltas;
            so.FindProperty("continueButton").objectReferenceValue = contBtn;
            so.FindProperty("backdropButton").objectReferenceValue = backdropBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            modal.SetActive(false);
            return view;
        }

        private static OutingPhotoCatalog CreateOrUpdateOutingPhotoCatalog()
        {
            EnsureFolder(OutingsSpritesFolder);
            EnsureFolder("Assets/Data Sets/Other");

            OutingPhotoCatalog catalog = AssetDatabase.LoadAssetAtPath<OutingPhotoCatalog>(OutingCatalogAssetPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<OutingPhotoCatalog>();
                AssetDatabase.CreateAsset(catalog, OutingCatalogAssetPath);
            }

            catalog.SetTierEntries(WeekendOutingTier.ParkAndIceCream, new System.Collections.Generic.List<OutingPhotoEntry>
            {
                new OutingPhotoEntry(CreateOutingSprite("Outing_Park_1.png", new Color(0.28f, 0.68f, 0.90f), new Color(0.22f, 0.56f, 0.30f), new Color(1.00f, 0.88f, 0.42f)), "Afternoon Walk by the Pond", "Sunny breeze, ice cream cones, and ducks splashing near the bridge."),
                new OutingPhotoEntry(CreateOutingSprite("Outing_Park_2.png", new Color(0.45f, 0.78f, 0.95f), new Color(0.26f, 0.62f, 0.34f), new Color(0.98f, 0.72f, 0.55f)), "Playground Laughter", "Your daughter cheered from the swings while you shared vanilla scoops."),
                new OutingPhotoEntry(CreateOutingSprite("Outing_Park_3.png", new Color(0.95f, 0.66f, 0.44f), new Color(0.20f, 0.46f, 0.28f), new Color(1.00f, 0.92f, 0.62f)), "Golden Hour Bench", "Watched the sunset fade over the oak trees together before heading home.")
            });

            catalog.SetTierEntries(WeekendOutingTier.MovieAndDinner, new System.Collections.Generic.List<OutingPhotoEntry>
            {
                new OutingPhotoEntry(CreateOutingSprite("Outing_Movie_1.png", new Color(0.14f, 0.18f, 0.36f), new Color(0.32f, 0.18f, 0.28f), new Color(0.96f, 0.78f, 0.32f)), "Evening Matinee & Popcorn", "Cozy theater seats and a heartwarming family adventure on the big screen."),
                new OutingPhotoEntry(CreateOutingSprite("Outing_Movie_2.png", new Color(0.18f, 0.22f, 0.42f), new Color(0.42f, 0.22f, 0.20f), new Color(0.98f, 0.64f, 0.34f)), "Corner Diner Booth", "Warm pasta, milkshakes, and everyone talking about their favorite scene."),
                new OutingPhotoEntry(CreateOutingSprite("Outing_Movie_3.png", new Color(0.12f, 0.14f, 0.28f), new Color(0.22f, 0.26f, 0.44f), new Color(0.48f, 0.84f, 0.98f)), "City Lights Stroll", "Walked past glowing storefront windows after a relaxing dinner.")
            });

            catalog.SetTierEntries(WeekendOutingTier.ShoppingMallAndTreat, new System.Collections.Generic.List<OutingPhotoEntry>
            {
                new OutingPhotoEntry(CreateOutingSprite("Outing_Mall_1.png", new Color(0.68f, 0.56f, 0.78f), new Color(0.26f, 0.28f, 0.40f), new Color(0.98f, 0.86f, 0.52f)), "Weekend Atrium Trip", "Bright skylights, boutique displays, and bags of cozy essentials."),
                new OutingPhotoEntry(CreateOutingSprite("Outing_Mall_2.png", new Color(0.84f, 0.58f, 0.68f), new Color(0.34f, 0.24f, 0.36f), new Color(1.00f, 0.90f, 0.72f)), "Bakery & Treats Stop", "Picked up warm pastries and hot cocoa after finishing the shopping list."),
                new OutingPhotoEntry(CreateOutingSprite("Outing_Mall_3.png", new Color(0.44f, 0.62f, 0.84f), new Color(0.28f, 0.32f, 0.46f), new Color(0.96f, 0.74f, 0.42f)), "Toy Aisle Surprise", "Your daughter picked out a colorful storybook while your wife smiled nearby.")
            });

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return catalog;
        }

        private static Sprite CreateOutingSprite(string fileName, Color topSky, Color bottomGround, Color accentSun)
        {
            string path = OutingsSpritesFolder + "/" + fileName;
            const int w = 512;
            const int h = 224;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Vector2 sunPos = new Vector2(w * 0.74f, h * 0.66f);

            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / (w - 1);
                    Color baseCol = ny > 0.34f
                        ? Color.Lerp(Color.Lerp(topSky, accentSun, 0.22f), topSky, Mathf.Clamp01((ny - 0.34f) / 0.66f))
                        : Color.Lerp(bottomGround * 0.82f, bottomGround, ny / 0.34f);

                    float hill = 0.34f + Mathf.Sin(nx * 5.2f) * 0.05f + Mathf.Cos(nx * 9.1f) * 0.02f;
                    if (ny <= hill)
                    {
                        baseCol = Color.Lerp(bottomGround * 0.75f, bottomGround * 1.1f, Mathf.Clamp01(ny / hill));
                    }
                    else
                    {
                        float dist = Vector2.Distance(new Vector2(x, y), sunPos);
                        if (dist < 42f)
                        {
                            float glow = Mathf.Clamp01(1f - dist / 42f);
                            baseCol = Color.Lerp(baseCol, accentSun, glow * glow * 0.9f);
                        }
                    }

                    tex.SetPixel(x, y, baseCol);
                }
            }
            tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static ShopModalView BuildShopModal(Transform parent)
        {
            GameObject modal = CreateModalShell("ShopModalPanel", parent, new Vector2(1060f, 780f), out Image card, out Button backdropBtn);
            AddTopAccent(card.transform, InvestorProTheme.PositiveGreen);

            TMP_Text title = CreateText("Title", card.transform, "FAMILY & HOME SHOP", 28f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(title.rectTransform, 32f, -22f, 440f, 38f);

            TMP_Text cashHdr = CreateText("CashHeaderText", card.transform, "Available Cash: $5,000.00", 20f, FontStyles.Bold, InvestorProTheme.WarningAmber, TextAlignmentOptions.MidlineRight);
            cashHdr.rectTransform.anchorMin = new Vector2(0.45f, 1f);
            cashHdr.rectTransform.anchorMax = new Vector2(1f, 1f);
            cashHdr.rectTransform.pivot = new Vector2(1f, 1f);
            cashHdr.rectTransform.anchoredPosition = new Vector2(-176f, -24f);
            cashHdr.rectTransform.sizeDelta = new Vector2(0f, 34f);

            Button closeBtn = CreateCompactButton("CloseBtn", card.transform, "Close", 128f, 44f, InvestorProTheme.CardSlateAlt, InvestorProTheme.TextPrimary, 17f, out _, out _);
            RectTransform clRt = closeBtn.GetComponent<RectTransform>();
            clRt.anchorMin = new Vector2(1f, 1f);
            clRt.anchorMax = new Vector2(1f, 1f);
            clRt.pivot = new Vector2(1f, 1f);
            clRt.anchoredPosition = new Vector2(-28f, -20f);
            clRt.sizeDelta = new Vector2(128f, 44f);

            TMP_Text feedbackTxt = CreateText("FeedbackText", card.transform, "Buy gifts or comfort upgrades.", 16f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(feedbackTxt.rectTransform, 32f, -68f, 990f, 28f);

            // ScrollRect for catalog items
            Image listFrame = CreateRoundedImage("ShopListFrame", card.transform, InvestorProTheme.BarNavy, _cardSprite);
            RectTransform lfRt = listFrame.rectTransform;
            lfRt.anchorMin = Vector2.zero;
            lfRt.anchorMax = Vector2.one;
            lfRt.offsetMin = new Vector2(32f, 28f);
            lfRt.offsetMax = new Vector2(-32f, -108f);

            GameObject viewport = CreateRect("Viewport", listFrame.transform);
            StretchFull(viewport.GetComponent<RectTransform>());
            viewport.GetComponent<RectTransform>().offsetMin = new Vector2(10f, 10f);
            viewport.GetComponent<RectTransform>().offsetMax = new Vector2(-10f, -10f);
            viewport.AddComponent<RectMask2D>();

            GameObject content = CreateRect("Content", viewport.transform);
            RectTransform cntRt = content.GetComponent<RectTransform>();
            cntRt.anchorMin = new Vector2(0f, 1f);
            cntRt.anchorMax = new Vector2(1f, 1f);
            cntRt.pivot = new Vector2(0.5f, 1f);
            cntRt.sizeDelta = new Vector2(0f, 0f);
            var vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var csf = content.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = listFrame.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport.GetComponent<RectTransform>();
            scroll.content = cntRt;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 36f;

            // ShopItemRowTemplate (inactive)
            ShopItemRowView rowTemplate = BuildShopItemRowTemplate(content.transform);

            var view = modal.AddComponent<ShopModalView>();
            var so = new SerializedObject(view);
            so.FindProperty("cashHeaderText").objectReferenceValue = cashHdr;
            so.FindProperty("feedbackText").objectReferenceValue = feedbackTxt;
            so.FindProperty("rowsContainer").objectReferenceValue = content.transform;
            so.FindProperty("rowTemplate").objectReferenceValue = rowTemplate;
            so.FindProperty("closeButton").objectReferenceValue = closeBtn;
            so.FindProperty("backdropButton").objectReferenceValue = backdropBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            modal.SetActive(false);
            return view;
        }

        private static ShopItemRowView BuildShopItemRowTemplate(Transform parent)
        {
            GameObject rowGo = CreateRect("ShopItemRowTemplate", parent);
            rowGo.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 82f);
            var le = rowGo.AddComponent<LayoutElement>();
            le.preferredHeight = 82f;

            Image bg = rowGo.AddComponent<Image>();
            bg.sprite = _cardSprite;
            bg.type = Image.Type.Sliced;
            bg.color = InvestorProTheme.CardRowEven;

            TMP_Text titleTxt = CreateText("Title", rowGo.transform, "Item Name", 19f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(titleTxt.rectTransform, 18f, -10f, 430f, 26f);

            Image badgeBg = CreateRoundedImage("CategoryBadge", rowGo.transform, InvestorProTheme.BadgeSafeBg, _pillSprite);
            SetTopLeftRect(badgeBg.rectTransform, 456f, -11f, 146f, 24f);
            TMP_Text badgeTxt = CreateText("Text", badgeBg.transform, "Home Upgrade", 13f, FontStyles.Bold, InvestorProTheme.BadgeSafeText, TextAlignmentOptions.Center);
            StretchFull(badgeTxt.rectTransform);

            TMP_Text descTxt = CreateText("Description", rowGo.transform, "Description text.", 14f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(descTxt.rectTransform, 18f, -38f, 610f, 22f);

            TMP_Text effectsTxt = CreateText("Effects", rowGo.transform, "+5% Father  |  +5% Wife", 14f, FontStyles.Bold, InvestorProTheme.PositiveGreen, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(effectsTxt.rectTransform, 18f, -60f, 610f, 22f);

            TMP_Text priceTxt = CreateText("Price", rowGo.transform, "$120.00", 20f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineRight);
            priceTxt.rectTransform.anchorMin = new Vector2(1f, 0.5f);
            priceTxt.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            priceTxt.rectTransform.pivot = new Vector2(1f, 0.5f);
            priceTxt.rectTransform.anchoredPosition = new Vector2(-176f, 0f);
            priceTxt.rectTransform.sizeDelta = new Vector2(140f, 34f);

            Button buyBtn = CreateCompactButton("BuyBtn", rowGo.transform, "Buy", 142f, 44f, InvestorProTheme.BuyGreenBg, InvestorProTheme.TextPrimary, 16f, out Image buyBg, out TMP_Text buyLbl);
            RectTransform bRt = buyBtn.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(1f, 0.5f);
            bRt.anchorMax = new Vector2(1f, 0.5f);
            bRt.pivot = new Vector2(1f, 0.5f);
            bRt.anchoredPosition = new Vector2(-18f, 0f);
            bRt.sizeDelta = new Vector2(142f, 44f);

            var rowView = rowGo.AddComponent<ShopItemRowView>();
            var so = new SerializedObject(rowView);
            so.FindProperty("backgroundImage").objectReferenceValue = bg;
            so.FindProperty("titleText").objectReferenceValue = titleTxt;
            so.FindProperty("categoryBadgeImage").objectReferenceValue = badgeBg;
            so.FindProperty("categoryBadgeText").objectReferenceValue = badgeTxt;
            so.FindProperty("descriptionText").objectReferenceValue = descTxt;
            so.FindProperty("effectsText").objectReferenceValue = effectsTxt;
            so.FindProperty("priceText").objectReferenceValue = priceTxt;
            so.FindProperty("buyButton").objectReferenceValue = buyBtn;
            so.FindProperty("buyButtonBg").objectReferenceValue = buyBg;
            so.FindProperty("buyButtonLabel").objectReferenceValue = buyLbl;
            so.ApplyModifiedPropertiesWithoutUndo();

            rowGo.SetActive(false);
            return rowView;
        }

        private static MorningStatementModalView BuildMorningStatementModal(Transform parent)
        {
            GameObject modal = CreateModalShell("MorningStatementModalPanel", parent, new Vector2(820f, 540f), out Image card, out Button backdropBtn);
            AddTopAccent(card.transform, InvestorProTheme.WarningAmber);

            TMP_Text title = CreateText("Title", card.transform, "MORNING HOUSEHOLD STATEMENT", 27f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(title.rectTransform, 32f, -22f, 756f, 36f);

            TMP_Text subtitle = CreateText("DateSubtitle", card.transform, "Thu, Jun 05, 2025  |  6:00 AM", 18f, FontStyles.Bold, InvestorProTheme.AccentCyanBright, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(subtitle.rectTransform, 32f, -66f, 756f, 28f);

            Image bodyBox = CreateCardBox("StatementBodyBox", card.transform, 32f, -108f, -64f, 210f, InvestorProTheme.BarNavy);
            TMP_Text bodyTxt = CreateText("StatementBodyText", bodyBox.transform, "Statement details", 19f, FontStyles.Normal, InvestorProTheme.TextPrimary, TextAlignmentOptions.TopLeft);
            bodyTxt.lineSpacing = 8f;
            StretchPadding(bodyTxt.rectTransform, 22f, 18f);

            Image alertBox = CreateCardBox("AlertBanner", card.transform, 32f, -330f, -64f, 62f, InvestorProTheme.NegativePillBg);
            TMP_Text alertTxt = CreateText("AlertText", alertBox.transform, "Overdue notice", 16f, FontStyles.Bold, InvestorProTheme.NegativeRed, TextAlignmentOptions.MidlineLeft);
            StretchPadding(alertTxt.rectTransform, 18f, 6f);
            alertBox.gameObject.SetActive(false);

            TMP_Text footerTxt = CreateText("BalancesFooter", card.transform, "New Cash: $5,000.00  |  Loan: $10,000.00", 18f, FontStyles.Bold, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(footerTxt.rectTransform, 32f, -406f, 756f, 30f);

            Button contBtn = CreateCompactButton("ContinueBtn", card.transform, "Continue", 260f, 52f, InvestorProTheme.AccentCyan, InvestorProTheme.TextPrimary, 20f, out _, out _);
            RectTransform cRt = contBtn.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.5f, 0f);
            cRt.anchorMax = new Vector2(0.5f, 0f);
            cRt.pivot = new Vector2(0.5f, 0f);
            cRt.anchoredPosition = new Vector2(0f, 28f);
            cRt.sizeDelta = new Vector2(260f, 52f);

            var view = modal.AddComponent<MorningStatementModalView>();
            var so = new SerializedObject(view);
            so.FindProperty("titleText").objectReferenceValue = title;
            so.FindProperty("dateSubtitleText").objectReferenceValue = subtitle;
            so.FindProperty("statementBodyText").objectReferenceValue = bodyTxt;
            so.FindProperty("balancesFooterText").objectReferenceValue = footerTxt;
            so.FindProperty("alertBanner").objectReferenceValue = alertBox.gameObject;
            so.FindProperty("alertBannerText").objectReferenceValue = alertTxt;
            so.FindProperty("continueButton").objectReferenceValue = contBtn;
            so.FindProperty("backdropButton").objectReferenceValue = backdropBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            modal.SetActive(false);
            return view;
        }

        private static MonthlyLoanPaymentModalView BuildMonthlyLoanPaymentModal(Transform parent)
        {
            GameObject modal = CreateModalShell("MonthlyLoanPaymentModalPanel", parent, new Vector2(960f, 690f), out Image card, out _);
            AddTopAccent(card.transform, InvestorProTheme.WarningAmber);

            // Non-dismissible header badge
            Image badgeBg = CreateRoundedImage("Badge", card.transform, InvestorProTheme.BadgeSteadyBg, _pillSprite);
            SetTopLeftRect(badgeBg.rectTransform, 32f, -24f, 250f, 28f);
            TMP_Text badgeTxt = CreateText("Text", badgeBg.transform, "MONTHLY PAYMENT DUE", 13f, FontStyles.Bold, InvestorProTheme.WarningAmber, TextAlignmentOptions.Center);
            StretchFull(badgeTxt.rectTransform);

            TMP_Text dateSubTxt = CreateText("DateSubtitle", card.transform, "Wed, Jun 25, 2025  |  6:00 AM  (Day 24)", 15f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineRight);
            dateSubTxt.rectTransform.anchorMin = new Vector2(0.45f, 1f);
            dateSubTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            dateSubTxt.rectTransform.pivot = new Vector2(1f, 1f);
            dateSubTxt.rectTransform.anchoredPosition = new Vector2(-32f, -24f);
            dateSubTxt.rectTransform.sizeDelta = new Vector2(0f, 28f);

            TMP_Text titleTxt = CreateText("Title", card.transform, "Monthly Loan Payment Due", 30f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(titleTxt.rectTransform, 32f, -62f, 896f, 40f);

            TMP_Text subTxt = CreateText("Subtitle", card.transform, "Choose how much to pay today (minimum 4% monthly interest, or add extra principal) or defer.", 15f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(subTxt.rectTransform, 32f, -100f, 896f, 24f);

            // 4-Tile Balance Summary Strip
            GameObject statsRow = CreateRect("BalancesRow", card.transform);
            RectTransform srRt = statsRow.GetComponent<RectTransform>();
            srRt.anchorMin = new Vector2(0f, 1f);
            srRt.anchorMax = new Vector2(1f, 1f);
            srRt.pivot = new Vector2(0.5f, 1f);
            srRt.anchoredPosition = new Vector2(0f, -138f);
            srRt.sizeDelta = new Vector2(-64f, 82f);
            var srHlg = statsRow.AddComponent<HorizontalLayoutGroup>();
            srHlg.spacing = 12f;
            srHlg.childControlWidth = true;
            srHlg.childControlHeight = true;
            srHlg.childForceExpandWidth = true;
            srHlg.childForceExpandHeight = true;

            TMP_Text cashValTxt = BuildLoanStatTile(statsRow.transform, "CashTile", "CURRENT CASH", "$5,000.00", InvestorProTheme.PositiveGreen);
            TMP_Text loanValTxt = BuildLoanStatTile(statsRow.transform, "LoanTile", "OUTSTANDING LOAN", "$10,000.00", InvestorProTheme.TextPrimary);
            TMP_Text minEmiValTxt = BuildLoanStatTile(statsRow.transform, "MinEmiTile", "MINIMUM EMI DUE (4%)", "$400.00", InvestorProTheme.WarningAmber);
            TMP_Text strikesValTxt = BuildLoanStatTile(statsRow.transform, "StrikesTile", "MISSED EMI STRIKES", "0 / 4", InvestorProTheme.TextPrimary);

            // Payment Controls Box
            Image ctrlBox = CreateCardBox("PaymentControlsBox", card.transform, 32f, -236f, -64f, 118f, InvestorProTheme.BarNavy);
            TMP_Text ctrlHdr = CreateText("CtrlHdr", ctrlBox.transform, "SELECT PAYMENT AMOUNT", 13f, FontStyles.Bold, InvestorProTheme.TextSubtle, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(ctrlHdr.rectTransform, 20f, -12f, 400f, 20f);

            GameObject ctrlRow = CreateRect("ControlsRow", ctrlBox.transform);
            RectTransform crRt = ctrlRow.GetComponent<RectTransform>();
            crRt.anchorMin = new Vector2(0f, 1f);
            crRt.anchorMax = new Vector2(1f, 1f);
            crRt.pivot = new Vector2(0f, 1f);
            crRt.anchoredPosition = new Vector2(20f, -44f);
            crRt.sizeDelta = new Vector2(-40f, 52f);
            var crHlg = ctrlRow.AddComponent<HorizontalLayoutGroup>();
            crHlg.spacing = 8f;
            crHlg.childControlWidth = false;
            crHlg.childControlHeight = true;

            Button minusBtn = CreateCompactButton("MinusBtn", ctrlRow.transform, "-$50", 66f, 50f, InvestorProTheme.CardSlateAlt, InvestorProTheme.TextPrimary, 15f, out _, out _);
            Image amtPill = CreateRoundedImage("AmountPill", ctrlRow.transform, InvestorProTheme.CardSlate, _pillSprite);
            amtPill.GetComponent<RectTransform>().sizeDelta = new Vector2(154f, 50f);
            amtPill.gameObject.AddComponent<LayoutElement>().preferredWidth = 154f;
            TMP_Text amtValTxt = CreateText("AmountValue", amtPill.transform, "$400.00", 20f, FontStyles.Bold, InvestorProTheme.AccentCyanBright, TextAlignmentOptions.Center);
            StretchFull(amtValTxt.rectTransform);
            Button plusBtn = CreateCompactButton("PlusBtn", ctrlRow.transform, "+$50", 66f, 50f, InvestorProTheme.CardSlateAlt, InvestorProTheme.TextPrimary, 15f, out _, out _);
            Button minEmiBtn = CreateCompactButton("MinEmiBtn", ctrlRow.transform, "Min EMI", 92f, 50f, InvestorProTheme.ChipInactive, InvestorProTheme.WarningAmber, 14f, out _, out _);
            Button add100Btn = CreateCompactButton("Add100Btn", ctrlRow.transform, "+$100", 86f, 50f, InvestorProTheme.ChipInactive, InvestorProTheme.TextPrimary, 14f, out _, out _);
            Button add500Btn = CreateCompactButton("Add500Btn", ctrlRow.transform, "+$500", 86f, 50f, InvestorProTheme.ChipInactive, InvestorProTheme.TextPrimary, 14f, out _, out _);
            Button add1000Btn = CreateCompactButton("Add1000Btn", ctrlRow.transform, "+$1,000", 98f, 50f, InvestorProTheme.ChipInactive, InvestorProTheme.TextPrimary, 14f, out _, out _);
            Button payFullBtn = CreateCompactButton("PayFullLoanBtn", ctrlRow.transform, "Pay Full Loan", 132f, 50f, InvestorProTheme.InfoBtnBg, InvestorProTheme.AccentCyanBright, 14f, out _, out _);

            // Live Preview Strip
            Image prevBox = CreateCardBox("LivePreviewBox", card.transform, 32f, -370f, -64f, 118f, InvestorProTheme.CardSlateAlt);
            TMP_Text prevHdr = CreateText("PrevHdr", prevBox.transform, "LIVE PAYMENT PREVIEW", 13f, FontStyles.Bold, InvestorProTheme.AccentCyanBright, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(prevHdr.rectTransform, 20f, -12f, 400f, 20f);

            TMP_Text prevTotalTxt = CreateText("PreviewTotal", prevBox.transform, "Payment Total: $400.00", 18f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(prevTotalTxt.rectTransform, 20f, -38f, 340f, 28f);

            TMP_Text prevBreakdownTxt = CreateText("PreviewBreakdown", prevBox.transform, "Interest Covered: $400.00  +  Extra Principal: $0.00", 15f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineRight);
            prevBreakdownTxt.enableAutoSizing = true;
            prevBreakdownTxt.fontSizeMin = 12f;
            prevBreakdownTxt.fontSizeMax = 15f;
            prevBreakdownTxt.rectTransform.anchorMin = new Vector2(0.38f, 1f);
            prevBreakdownTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            prevBreakdownTxt.rectTransform.pivot = new Vector2(1f, 1f);
            prevBreakdownTxt.rectTransform.anchoredPosition = new Vector2(-20f, -38f);
            prevBreakdownTxt.rectTransform.sizeDelta = new Vector2(0f, 28f);

            TMP_Text prevCashAfterTxt = CreateText("PreviewCashAfter", prevBox.transform, "Cash After Payment: $4,600.00", 17f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(prevCashAfterTxt.rectTransform, 20f, -74f, 410f, 28f);

            TMP_Text prevLoanAfterTxt = CreateText("PreviewLoanAfter", prevBox.transform, "Remaining Loan After: $10,000.00", 17f, FontStyles.Bold, InvestorProTheme.AccentCyanBright, TextAlignmentOptions.MidlineRight);
            prevLoanAfterTxt.rectTransform.anchorMin = new Vector2(0.48f, 1f);
            prevLoanAfterTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            prevLoanAfterTxt.rectTransform.pivot = new Vector2(1f, 1f);
            prevLoanAfterTxt.rectTransform.anchoredPosition = new Vector2(-20f, -74f);
            prevLoanAfterTxt.rectTransform.sizeDelta = new Vector2(0f, 28f);

            // Warning Banner for Deferral
            Image warnBox = CreateCardBox("DeferWarningBanner", card.transform, 32f, -504f, -64f, 54f, InvestorProTheme.NegativePillBg);
            TMP_Text deferWarnTxt = CreateText("DeferWarningText", warnBox.transform, "Adds $400.00 unpaid interest to loan & counts as Missed EMI 1/4.", 15f, FontStyles.Bold, InvestorProTheme.NegativeRed, TextAlignmentOptions.Center);
            deferWarnTxt.enableAutoSizing = true;
            deferWarnTxt.fontSizeMin = 12f;
            deferWarnTxt.fontSizeMax = 15f;
            StretchPadding(deferWarnTxt.rectTransform, 18f, 8f);

            // Confirm Hint
            TMP_Text confirmHintTxt = CreateText("ConfirmHintText", card.transform, "Clears this month's EMI and resets missed strikes to 0.", 14f, FontStyles.Bold, InvestorProTheme.PositiveGreen, TextAlignmentOptions.MidlineRight);
            confirmHintTxt.rectTransform.anchorMin = new Vector2(0.40f, 0f);
            confirmHintTxt.rectTransform.anchorMax = new Vector2(1f, 0f);
            confirmHintTxt.rectTransform.pivot = new Vector2(1f, 0f);
            confirmHintTxt.rectTransform.anchoredPosition = new Vector2(-32f, 92f);
            confirmHintTxt.rectTransform.sizeDelta = new Vector2(0f, 24f);

            // Action Buttons (Non-dismissible: must Confirm or Defer)
            Button deferBtn = CreateCompactButton("DeferPaymentBtn", card.transform, "Defer / Miss Payment", 300f, 56f, InvestorProTheme.SellRedBg, InvestorProTheme.TextPrimary, 18f, out _, out _);
            SetBottomLeftRect(deferBtn.GetComponent<RectTransform>(), 32f, 26f, 300f, 56f);

            Button confirmBtn = CreateCompactButton("ConfirmPaymentBtn", card.transform, "Confirm Payment", 340f, 56f, InvestorProTheme.BuyGreenBg, InvestorProTheme.TextPrimary, 19f, out _, out _);
            SetBottomRightRect(confirmBtn.GetComponent<RectTransform>(), -32f, 26f, 340f, 56f);

            var view = modal.AddComponent<MonthlyLoanPaymentModalView>();
            var so = new SerializedObject(view);
            so.FindProperty("badgeText").objectReferenceValue = badgeTxt;
            so.FindProperty("dateSubtitleText").objectReferenceValue = dateSubTxt;
            so.FindProperty("currentCashText").objectReferenceValue = cashValTxt;
            so.FindProperty("outstandingLoanText").objectReferenceValue = loanValTxt;
            so.FindProperty("minEmiDueText").objectReferenceValue = minEmiValTxt;
            so.FindProperty("missedStrikesText").objectReferenceValue = strikesValTxt;
            so.FindProperty("paymentAmountValueText").objectReferenceValue = amtValTxt;
            so.FindProperty("minusButton").objectReferenceValue = minusBtn;
            so.FindProperty("plusButton").objectReferenceValue = plusBtn;
            so.FindProperty("minEmiButton").objectReferenceValue = minEmiBtn;
            so.FindProperty("add100Button").objectReferenceValue = add100Btn;
            so.FindProperty("add500Button").objectReferenceValue = add500Btn;
            so.FindProperty("add1000Button").objectReferenceValue = add1000Btn;
            so.FindProperty("payFullLoanButton").objectReferenceValue = payFullBtn;
            so.FindProperty("previewTotalText").objectReferenceValue = prevTotalTxt;
            so.FindProperty("previewBreakdownText").objectReferenceValue = prevBreakdownTxt;
            so.FindProperty("previewCashAfterText").objectReferenceValue = prevCashAfterTxt;
            so.FindProperty("previewLoanAfterText").objectReferenceValue = prevLoanAfterTxt;
            so.FindProperty("confirmHintText").objectReferenceValue = confirmHintTxt;
            so.FindProperty("deferWarningText").objectReferenceValue = deferWarnTxt;
            so.FindProperty("confirmPaymentButton").objectReferenceValue = confirmBtn;
            so.FindProperty("deferPaymentButton").objectReferenceValue = deferBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            modal.SetActive(false);
            return view;
        }

        private static TMP_Text BuildLoanStatTile(Transform parent, string name, string label, string value, Color valueColor)
        {
            Image bg = CreateRoundedImage(name, parent, InvestorProTheme.BarNavy, _cardSprite);
            TMP_Text lbl = CreateText("Label", bg.transform, label, 12f, FontStyles.Bold, InvestorProTheme.TextSubtle, TextAlignmentOptions.Center);
            lbl.rectTransform.anchorMin = new Vector2(0f, 1f);
            lbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            lbl.rectTransform.pivot = new Vector2(0.5f, 1f);
            lbl.rectTransform.anchoredPosition = new Vector2(0f, -12f);
            lbl.rectTransform.sizeDelta = new Vector2(-12f, 20f);

            TMP_Text val = CreateText("Value", bg.transform, value, 22f, FontStyles.Bold, valueColor, TextAlignmentOptions.Center);
            val.enableAutoSizing = true;
            val.fontSizeMin = 15f;
            val.fontSizeMax = 22f;
            val.rectTransform.anchorMin = new Vector2(0f, 0f);
            val.rectTransform.anchorMax = new Vector2(1f, 0f);
            val.rectTransform.pivot = new Vector2(0.5f, 0f);
            val.rectTransform.anchoredPosition = new Vector2(0f, 12f);
            val.rectTransform.sizeDelta = new Vector2(-12f, 34f);
            return val;
        }

        private static FamilyDialogueModalView BuildFamilyDialogueModal(Transform parent)
        {
            GameObject modal = CreateModalShell("FamilyDialogueModalPanel", parent, new Vector2(820f, 450f), out Image card, out Button backdropBtn);
            AddTopAccent(card.transform, InvestorProTheme.AccentCyanBright);

            Image portraitBg = CreateRoundedImage("PortraitBadge", card.transform, InvestorProTheme.ChipActive, _pillSprite);
            SetTopLeftRect(portraitBg.rectTransform, 32f, -26f, 64f, 64f);
            TMP_Text portraitTxt = CreateText("Initial", portraitBg.transform, "W", 30f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.Center);
            StretchFull(portraitTxt.rectTransform);

            TMP_Text speakerTxt = CreateText("SpeakerName", card.transform, "Wife", 28f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(speakerTxt.rectTransform, 112f, -24f, 280f, 36f);

            Image moodBg = CreateRoundedImage("MoodBadge", card.transform, InvestorProTheme.BadgeSafeBg, _pillSprite);
            SetTopLeftRect(moodBg.rectTransform, 112f, -64f, 380f, 28f);
            TMP_Text moodTxt = CreateText("MoodText", moodBg.transform, "Mood: 75% (Happy)", 15f, FontStyles.Bold, InvestorProTheme.PositiveGreen, TextAlignmentOptions.Center);
            StretchFull(moodTxt.rectTransform);

            TMP_Text loanProgTxt = CreateText("LoanProgress", card.transform, "Medical Loan Left: $10,000.00", 16f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineRight);
            loanProgTxt.rectTransform.anchorMin = new Vector2(0.55f, 1f);
            loanProgTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            loanProgTxt.rectTransform.pivot = new Vector2(1f, 1f);
            loanProgTxt.rectTransform.anchoredPosition = new Vector2(-28f, -28f);
            loanProgTxt.rectTransform.sizeDelta = new Vector2(0f, 28f);

            Image quoteBox = CreateCardBox("DialogueBox", card.transform, 32f, -112f, -64f, 180f, InvestorProTheme.BarNavy);
            TMP_Text bodyTxt = CreateText("DialogueBody", quoteBox.transform, "\"Dialogue line.\"", 21f, FontStyles.Normal, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            bodyTxt.lineSpacing = 6f;
            StretchPadding(bodyTxt.rectTransform, 24f, 16f);

            TMP_Text feedbackTxt = CreateText("FeedbackText", card.transform, "Quality time status", 15f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(feedbackTxt.rectTransform, 32f, -304f, 756f, 28f);

            Button qtBtn = CreateCompactButton("QualityTimeBtn", card.transform, "Spend Quality Time (60m, +5% Mood)", 420f, 52f, InvestorProTheme.BuyGreenBg, InvestorProTheme.TextPrimary, 18f, out _, out TMP_Text qtLbl);
            SetBottomLeftRect(qtBtn.GetComponent<RectTransform>(), 32f, 28f, 420f, 52f);

            Button closeBtn = CreateCompactButton("CloseBtn", card.transform, "Close", 220f, 52f, InvestorProTheme.CardSlateAlt, InvestorProTheme.TextPrimary, 19f, out _, out _);
            SetBottomRightRect(closeBtn.GetComponent<RectTransform>(), -32f, 28f, 220f, 52f);

            var view = modal.AddComponent<FamilyDialogueModalView>();
            var so = new SerializedObject(view);
            so.FindProperty("speakerNameText").objectReferenceValue = speakerTxt;
            so.FindProperty("portraitInitialText").objectReferenceValue = portraitTxt;
            so.FindProperty("portraitBadgeImage").objectReferenceValue = portraitBg;
            so.FindProperty("moodBadgeText").objectReferenceValue = moodTxt;
            so.FindProperty("moodBadgeBg").objectReferenceValue = moodBg;
            so.FindProperty("loanProgressText").objectReferenceValue = loanProgTxt;
            so.FindProperty("dialogueBodyText").objectReferenceValue = bodyTxt;
            so.FindProperty("feedbackText").objectReferenceValue = feedbackTxt;
            so.FindProperty("qualityTimeButton").objectReferenceValue = qtBtn;
            so.FindProperty("qualityTimeLabel").objectReferenceValue = qtLbl;
            so.FindProperty("closeButton").objectReferenceValue = closeBtn;
            so.FindProperty("backdropButton").objectReferenceValue = backdropBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            modal.SetActive(false);
            return view;
        }

        private static DaughterInterruptionModalView BuildDaughterInterruptionModal(Transform parent)
        {
            GameObject modal = CreateModalShell("DaughterInterruptionModalPanel", parent, new Vector2(840f, 580f), out Image card, out _);
            AddTopAccent(card.transform, InvestorProTheme.WarningAmber);

            Image badgeBg = CreateRoundedImage("Badge", card.transform, InvestorProTheme.BadgeSteadyBg, _pillSprite);
            SetTopLeftRect(badgeBg.rectTransform, 32f, -24f, 228f, 28f);
            TMP_Text badgeTxt = CreateText("Text", badgeBg.transform, "FAMILY INTERRUPTION", 13f, FontStyles.Bold, InvestorProTheme.WarningAmber, TextAlignmentOptions.Center);
            StretchFull(badgeTxt.rectTransform);

            TMP_Text moodTxt = CreateText("MoodText", card.transform, "Daughter Mood: 50% (Neutral)", 17f, FontStyles.Bold, InvestorProTheme.WarningAmber, TextAlignmentOptions.MidlineRight);
            moodTxt.rectTransform.anchorMin = new Vector2(0.45f, 1f);
            moodTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            moodTxt.rectTransform.pivot = new Vector2(1f, 1f);
            moodTxt.rectTransform.anchoredPosition = new Vector2(-32f, -24f);
            moodTxt.rectTransform.sizeDelta = new Vector2(0f, 28f);

            TMP_Text titleTxt = CreateText("Title", card.transform, "Your Daughter Needs You", 28f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(titleTxt.rectTransform, 32f, -62f, 776f, 38f);

            Image quoteBox = CreateCardBox("RequestBox", card.transform, 32f, -108f, -64f, 78f, InvestorProTheme.BarNavy);
            TMP_Text requestTxt = CreateText("RequestText", quoteBox.transform, "\"Daddy, can we play? Or can you buy me a toy?\"", 20f, FontStyles.Italic, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            StretchPadding(requestTxt.rectTransform, 22f, 10f);

            // 3 Choice Cards Container
            GameObject stack = CreateRect("ChoicesStack", card.transform);
            RectTransform stRt = stack.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0f, 1f);
            stRt.anchorMax = new Vector2(1f, 1f);
            stRt.pivot = new Vector2(0.5f, 1f);
            stRt.anchoredPosition = new Vector2(0f, -206f);
            stRt.sizeDelta = new Vector2(-64f, 286f);
            var vlg = stack.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 14f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            BuildInterruptChoiceCard(stack.transform, "BuyToyCard", "Buy Her a Toy ($25)", "0 min lost  |  +10 Daughter mood  |  Calm 24 hrs", InvestorProTheme.BuyGreenBg, InvestorProTheme.PositiveGreen, out Button toyBtn, out TMP_Text toyLbl, out TMP_Text toyHint);
            BuildInterruptChoiceCard(stack.transform, "HugCard", "Hug Her (5 min)", "$0  |  +5 min  |  +0 mood  |  Calm 2 hrs", InvestorProTheme.InfoBtnBg, InvestorProTheme.AccentCyanBright, out Button hugBtn, out TMP_Text hugLbl, out TMP_Text hugHint);
            BuildInterruptChoiceCard(stack.transform, "PlayCard", "Play With Her (1 hr)", "$0  |  +60 min  |  +5 Daughter mood  |  Calm 18 hrs", InvestorProTheme.AccentCyan, InvestorProTheme.PositiveGreen, out Button playBtn, out TMP_Text playLbl, out TMP_Text playHint);

            TMP_Text feedbackTxt = CreateText("FeedbackText", card.transform, "Choose how to respond to continue.", 15f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.Center);
            RectTransform fbRt = feedbackTxt.rectTransform;
            fbRt.anchorMin = new Vector2(0f, 0f);
            fbRt.anchorMax = new Vector2(1f, 0f);
            fbRt.pivot = new Vector2(0.5f, 0f);
            fbRt.anchoredPosition = new Vector2(0f, 20f);
            fbRt.sizeDelta = new Vector2(-64f, 28f);

            var view = modal.AddComponent<DaughterInterruptionModalView>();
            var so = new SerializedObject(view);
            so.FindProperty("badgeText").objectReferenceValue = badgeTxt;
            so.FindProperty("titleText").objectReferenceValue = titleTxt;
            so.FindProperty("moodText").objectReferenceValue = moodTxt;
            so.FindProperty("requestText").objectReferenceValue = requestTxt;
            so.FindProperty("feedbackText").objectReferenceValue = feedbackTxt;
            so.FindProperty("buyToyButton").objectReferenceValue = toyBtn;
            so.FindProperty("buyToyLabel").objectReferenceValue = toyLbl;
            so.FindProperty("buyToyHintText").objectReferenceValue = toyHint;
            so.FindProperty("hugButton").objectReferenceValue = hugBtn;
            so.FindProperty("hugLabel").objectReferenceValue = hugLbl;
            so.FindProperty("hugHintText").objectReferenceValue = hugHint;
            so.FindProperty("playButton").objectReferenceValue = playBtn;
            so.FindProperty("playLabel").objectReferenceValue = playLbl;
            so.FindProperty("playHintText").objectReferenceValue = playHint;
            so.ApplyModifiedPropertiesWithoutUndo();

            modal.SetActive(false);
            return view;
        }

        private static void BuildInterruptChoiceCard(
            Transform parent,
            string name,
            string label,
            string hint,
            Color btnColor,
            Color hintColor,
            out Button button,
            out TMP_Text labelText,
            out TMP_Text hintText)
        {
            Image cardBg = CreateRoundedImage(name, parent, InvestorProTheme.CardRowEven, _cardSprite);
            cardBg.gameObject.AddComponent<LayoutElement>().preferredHeight = 84f;

            button = CreateCompactButton("ActionBtn", cardBg.transform, label, 280f, 54f, btnColor, InvestorProTheme.TextPrimary, 18f, out _, out labelText);
            RectTransform bRt = button.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 0.5f);
            bRt.anchorMax = new Vector2(0f, 0.5f);
            bRt.pivot = new Vector2(0f, 0.5f);
            bRt.anchoredPosition = new Vector2(18f, 0f);
            bRt.sizeDelta = new Vector2(280f, 54f);

            hintText = CreateText("Hint", cardBg.transform, hint, 15f, FontStyles.Bold, hintColor, TextAlignmentOptions.MidlineLeft);
            hintText.enableAutoSizing = true;
            hintText.fontSizeMin = 12.5f;
            hintText.fontSizeMax = 15f;
            hintText.textWrappingMode = TextWrappingModes.NoWrap;
            RectTransform hRt = hintText.rectTransform;
            hRt.anchorMin = new Vector2(0f, 0f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.offsetMin = new Vector2(318f, 10f);
            hRt.offsetMax = new Vector2(-18f, -10f);
        }

        private static OutcomeModalView BuildOutcomeModal(Transform parent)
        {
            GameObject modal = CreateModalShell("OutcomeModalPanel", parent, new Vector2(960f, 650f), out Image card, out _);
            Image accent = AddTopAccent(card.transform, InvestorProTheme.PositiveGreen);

            Image badgeBg = CreateRoundedImage("OutcomeBadge", card.transform, InvestorProTheme.PositivePillBg, _pillSprite);
            SetTopLeftRect(badgeBg.rectTransform, 36f, -28f, 320f, 34f);
            TMP_Text badgeLbl = CreateText("Label", badgeBg.transform, "VICTORY", 15f, FontStyles.Bold, InvestorProTheme.PositiveGreen, TextAlignmentOptions.Center);
            StretchFull(badgeLbl.rectTransform);

            TMP_Text title = CreateText("Title", card.transform, "Run Outcome", 34f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(title.rectTransform, 36f, -72f, 888f, 44f);

            TMP_Text sub = CreateText("Subtitle", card.transform, "Outcome description.", 18f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.TopLeft);
            SetTopLeftRect(sub.rectTransform, 36f, -124f, 888f, 58f);

            // 5 Stats Row
            GameObject statsRow = CreateRect("StatsRow", card.transform);
            RectTransform srRt = statsRow.GetComponent<RectTransform>();
            srRt.anchorMin = new Vector2(0f, 1f);
            srRt.anchorMax = new Vector2(1f, 1f);
            srRt.pivot = new Vector2(0.5f, 1f);
            srRt.anchoredPosition = new Vector2(0f, -204f);
            srRt.sizeDelta = new Vector2(-72f, 118f);
            var hlg = statsRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            TMP_Text daysVal = CreateStatCard("DaysCard", statsRow.transform, "DAYS SURVIVED", "30 Days", InvestorProTheme.TextPrimary);
            TMP_Text cashVal = CreateStatCard("CashCard", statsRow.transform, "ENDING CASH", "$5,000.00", InvestorProTheme.WarningAmber);
            TMP_Text portVal = CreateStatCard("PortfolioCard", statsRow.transform, "PORTFOLIO VALUE", "$0.00", InvestorProTheme.AccentCyanBright);
            TMP_Text loanVal = CreateStatCard("LoanCard", statsRow.transform, "LOAN REPAID", "$0.00", InvestorProTheme.PositiveGreen);
            TMP_Text moodVal = CreateStatCard("MoodCard", statsRow.transform, "FINAL MOOD", "75%", InvestorProTheme.PositiveGreen);

            Image breakdownBox = CreateCardBox("BreakdownBox", card.transform, 36f, -346f, -72f, 64f, InvestorProTheme.BarNavy);
            TMP_Text breakdownTxt = CreateText("BreakdownText", breakdownBox.transform, "Net Worth: $0.00 | Dividends: $0.00 | Bills & EMI Paid: $0.00", 17f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.Center);
            StretchPadding(breakdownTxt.rectTransform, 18f, 4f);

            GameObject btnRow = CreateRect("OutcomeButtons", card.transform);
            RectTransform brRt = btnRow.GetComponent<RectTransform>();
            brRt.anchorMin = new Vector2(0f, 0f);
            brRt.anchorMax = new Vector2(1f, 0f);
            brRt.pivot = new Vector2(0.5f, 0f);
            brRt.anchoredPosition = new Vector2(0f, 34f);
            brRt.sizeDelta = new Vector2(-72f, 56f);
            var bHlg = btnRow.AddComponent<HorizontalLayoutGroup>();
            bHlg.spacing = 16f;
            bHlg.childAlignment = TextAnchor.MiddleCenter;
            bHlg.childControlWidth = true;
            bHlg.childControlHeight = true;
            bHlg.childForceExpandWidth = true;
            bHlg.childForceExpandHeight = true;

            Button continueBtn = CreateCompactButton("ContinuePlayingBtn", btnRow.transform, "Continue Playing", 260f, 56f, InvestorProTheme.InfoBtnBg, InvestorProTheme.AccentCyanBright, 19f, out _, out _);
            Button newRunBtn = CreateCompactButton("StartNewRunBtn", btnRow.transform, "Start New Run", 260f, 56f, InvestorProTheme.BuyGreenBg, InvestorProTheme.TextPrimary, 20f, out _, out _);
            Button quitBtn = CreateCompactButton("QuitBtn", btnRow.transform, "Quit", 220f, 56f, InvestorProTheme.CardSlateAlt, InvestorProTheme.TextPrimary, 19f, out _, out _);

            var view = modal.AddComponent<OutcomeModalView>();
            var so = new SerializedObject(view);
            so.FindProperty("topAccent").objectReferenceValue = accent;
            so.FindProperty("badgeBackground").objectReferenceValue = badgeBg;
            so.FindProperty("badgeLabel").objectReferenceValue = badgeLbl;
            so.FindProperty("titleText").objectReferenceValue = title;
            so.FindProperty("subtitleText").objectReferenceValue = sub;
            so.FindProperty("daysSurvivedValue").objectReferenceValue = daysVal;
            so.FindProperty("endingCashValue").objectReferenceValue = cashVal;
            so.FindProperty("portfolioValueText").objectReferenceValue = portVal;
            so.FindProperty("loanPaidValue").objectReferenceValue = loanVal;
            so.FindProperty("finalMoodValue").objectReferenceValue = moodVal;
            so.FindProperty("extraBreakdownText").objectReferenceValue = breakdownTxt;
            so.FindProperty("continuePlayingButton").objectReferenceValue = continueBtn;
            so.FindProperty("startNewRunButton").objectReferenceValue = newRunBtn;
            so.FindProperty("quitButton").objectReferenceValue = quitBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            modal.SetActive(false);
            return view;
        }

        private static CanvasGroup BuildSleepFadeOverlay(Transform parent)
        {
            GameObject fadeGo = CreateRect("SleepFadeOverlay", parent);
            StretchFull(fadeGo.GetComponent<RectTransform>());
            Image img = fadeGo.AddComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = false;
            CanvasGroup cg = fadeGo.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.blocksRaycasts = false;
            cg.interactable = false;
            fadeGo.SetActive(false);
            return cg;
        }

        private static GameObject BuildNpcPrefab(
            string prefabPath,
            string rootName,
            FamilyRole role,
            string displayName,
            string matPath,
            Vector3 meshScale,
            float halfHeight,
            float colliderRadius)
        {
            EnsureFolder("Assets/_Project/Prefabs/Characters");

            var root = new GameObject(rootName);
            CapsuleCollider col = root.AddComponent<CapsuleCollider>();
            col.radius = colliderRadius;
            col.height = halfHeight * 2f;
            col.center = new Vector3(0f, halfHeight, 0f);

            FamilyNpcInteractable npc = root.AddComponent<FamilyNpcInteractable>();
            var so = new SerializedObject(npc);
            so.FindProperty("role").enumValueIndex = (int)role;
            so.FindProperty("displayName").stringValue = displayName;
            so.FindProperty("interactionRadius").floatValue = 2.4f;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Clean child visual mesh so 3D artist .fbx drops right under here without touching scripts
            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            visual.name = "VisualMesh";
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = new Vector3(0f, halfHeight, 0f);
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = meshScale;

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat != null)
            {
                visual.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return savedPrefab;
        }

        private static void WireSampleScene(GameObject wifePrefab, GameObject daughterPrefab)
        {
            Scene scene = EditorSceneManager.OpenScene(SampleScenePath, OpenSceneMode.Single);

            MarketSessionController sessionCtrl = FindInScene<MarketSessionController>(scene);
            if (sessionCtrl != null)
            {
                SimulationClockController clockCtrl = sessionCtrl.GetComponent<SimulationClockController>();
                if (clockCtrl == null)
                {
                    clockCtrl = sessionCtrl.gameObject.AddComponent<SimulationClockController>();
                }
                var mscSo = new SerializedObject(sessionCtrl);
                mscSo.FindProperty("clockController").objectReferenceValue = clockCtrl;
                mscSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(clockCtrl);
                EditorUtility.SetDirty(sessionCtrl);
            }
            PlayerInteractionCoordinator coordinator = FindInScene<PlayerInteractionCoordinator>(scene);
            PlayerHudController hudCtrl = FindInScene<PlayerHudController>(scene);
            UpgradePanelView upgradePanel = FindInScene<UpgradePanelView>(scene);

            // Disable legacy stub bridge in scene
            if (hudCtrl != null)
            {
                HouseholdStateBridge bridge = hudCtrl.GetComponent<HouseholdStateBridge>();
                if (bridge != null)
                {
                    bridge.enabled = false;
                    EditorUtility.SetDirty(bridge);
                }
            }

            HouseholdUiCoordinator uiCoord = FindInScene<HouseholdUiCoordinator>(scene);
            if (uiCoord != null)
            {
                var so = new SerializedObject(uiCoord);
                so.FindProperty("sessionController").objectReferenceValue = sessionCtrl;
                so.FindProperty("hudController").objectReferenceValue = hudCtrl;
                so.FindProperty("hudSync").objectReferenceValue = hudCtrl != null ? hudCtrl.GetComponent<PlayerHudMarketSync>() : null;
                so.FindProperty("interactionCoordinator").objectReferenceValue = coordinator;
                so.FindProperty("upgradePanelView").objectReferenceValue = upgradePanel;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(uiCoord);
            }

            // Replace old placeholder NPCs with structured NPC_Wife / NPC_Daughter prefab instances
            ReplaceOrUpdateNpc(scene, "Wife_Placeholder", "NPC_Wife", wifePrefab, new Vector3(-0.80f, 0.10f, 2.20f), uiCoord, sessionCtrl);
            ReplaceOrUpdateNpc(scene, "Daughter_Placeholder", "NPC_Daughter", daughterPrefab, new Vector3(2.40f, 0.10f, -1.60f), uiCoord, sessionCtrl);

            // Wire reusable FamilyCutsceneRig (decoupled anchors for future 1BHK & .fbx swap)
            GameObject wifeObj = FindGameObjectInScene(scene, "NPC_Wife");
            GameObject daughterObj = FindGameObjectInScene(scene, "NPC_Daughter");
            PlayerFpsController fpsCtrl = FindInScene<PlayerFpsController>(scene);
            FamilyTimeCutsceneController cutsceneCtrl = SetupFamilyCutsceneRig(scene, wifeObj, fpsCtrl);

            if (uiCoord != null)
            {
                var uSo = new SerializedObject(uiCoord);
                uSo.FindProperty("familyCutsceneController").objectReferenceValue = cutsceneCtrl;
                uSo.FindProperty("npcDaughterTransform").objectReferenceValue = daughterObj != null ? daughterObj.transform : null;
                uSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(uiCoord);
            }

            WifeVoiceCuePlayer voicePlayer = FindInScene<WifeVoiceCuePlayer>(scene);
            if (voicePlayer != null)
            {
                var vSo = new SerializedObject(voicePlayer);
                vSo.FindProperty("sessionController").objectReferenceValue = sessionCtrl;
                vSo.FindProperty("hudController").objectReferenceValue = hudCtrl;
                vSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(voicePlayer);
            }

            foreach (GameObject rootObj in scene.GetRootGameObjects())
            {
                SanitizeTmpHierarchy(rootObj, _font);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static FamilyTimeCutsceneController SetupFamilyCutsceneRig(Scene scene, GameObject npcWife, PlayerFpsController fpsCtrl)
        {
            GameObject oldRig = FindGameObjectInScene(scene, "FamilyCutsceneRig");
            if (oldRig != null) Object.DestroyImmediate(oldRig);

            var rig = new GameObject("FamilyCutsceneRig");

            var sitFather = new GameObject("SitAnchor_Father");
            sitFather.transform.SetParent(rig.transform, false);
            sitFather.transform.position = new Vector3(-0.35f, 0.10f, 1.55f);
            sitFather.transform.rotation = Quaternion.Euler(0f, -110f, 0f);

            var sitWife = new GameObject("SitAnchor_Wife");
            sitWife.transform.SetParent(rig.transform, false);
            sitWife.transform.position = new Vector3(-1.05f, 0.10f, 1.55f);
            sitWife.transform.rotation = Quaternion.Euler(0f, 110f, 0f);

            GameObject fatherPlaceholder = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            fatherPlaceholder.name = "FatherSitPlaceholder";
            Object.DestroyImmediate(fatherPlaceholder.GetComponent<Collider>());
            fatherPlaceholder.transform.SetParent(rig.transform, false);
            fatherPlaceholder.transform.position = sitFather.transform.position + new Vector3(0f, 0.65f, 0f);
            fatherPlaceholder.transform.localScale = new Vector3(0.55f, 0.65f, 0.55f);
            fatherPlaceholder.SetActive(false);

            var camStart = new GameObject("FamilyTimeCameraStart");
            camStart.transform.SetParent(rig.transform, false);
            camStart.transform.position = new Vector3(-0.70f, 1.35f, 0.05f);
            camStart.transform.LookAt(new Vector3(-0.70f, 1.00f, 1.55f));

            var camEnd = new GameObject("FamilyTimeCameraEnd");
            camEnd.transform.SetParent(rig.transform, false);
            camEnd.transform.position = new Vector3(-0.70f, 1.75f, -1.25f);
            camEnd.transform.LookAt(new Vector3(-0.70f, 0.95f, 1.55f));

            var ctrl = rig.AddComponent<FamilyTimeCutsceneController>();
            var so = new SerializedObject(ctrl);
            so.FindProperty("sitAnchorFather").objectReferenceValue = sitFather.transform;
            so.FindProperty("sitAnchorWife").objectReferenceValue = sitWife.transform;
            so.FindProperty("fatherSitPlaceholder").objectReferenceValue = fatherPlaceholder;
            so.FindProperty("familyTimeCameraStart").objectReferenceValue = camStart.transform;
            so.FindProperty("familyTimeCameraEnd").objectReferenceValue = camEnd.transform;
            so.FindProperty("npcWifeRoot").objectReferenceValue = npcWife;
            so.FindProperty("fpsController").objectReferenceValue = fpsCtrl;
            so.FindProperty("cameraZoomDuration").floatValue = 2.5f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        private static void SanitizeTmpHierarchy(GameObject root, TMP_FontAsset safeFont)
        {
            if (root == null || safeFont == null) return;

            TMP_SubMeshUI[] subs = root.GetComponentsInChildren<TMP_SubMeshUI>(true);
            for (int i = 0; i < subs.Length; i++)
            {
                if (subs[i] != null)
                {
                    Object.DestroyImmediate(subs[i].gameObject);
                }
            }

            TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                TMP_Text t = texts[i];
                if (t == null) continue;

                t.font = safeFont;
                if (safeFont.material != null)
                {
                    t.fontSharedMaterial = safeFont.material;
                }

                if (!string.IsNullOrEmpty(t.text))
                {
                    string cleaned = t.text
                        .Replace("\u2022", "|")
                        .Replace("\u2192", "->")
                        .Replace("\u2014", "-")
                        .Replace("\u2013", "-")
                        .Replace("\u2713", "OK")
                        .Replace("\u2715", "X")
                        .Replace("\u26A0", "!");
                    if (!string.Equals(cleaned, t.text, System.StringComparison.Ordinal))
                    {
                        t.text = cleaned;
                    }
                }
                EditorUtility.SetDirty(t);
            }

            TMP_InputField[] inputs = root.GetComponentsInChildren<TMP_InputField>(true);
            for (int i = 0; i < inputs.Length; i++)
            {
                if (inputs[i] != null)
                {
                    inputs[i].fontAsset = safeFont;
                    EditorUtility.SetDirty(inputs[i]);
                }
            }
        }

        private static void ReplaceOrUpdateNpc(
            Scene scene,
            string legacyName,
            string newName,
            GameObject prefab,
            Vector3 defaultFloorPos,
            HouseholdUiCoordinator uiCoord,
            MarketSessionController sessionCtrl)
        {
            GameObject legacy = FindGameObjectInScene(scene, legacyName);
            Vector3 pos = defaultFloorPos;
            Quaternion rot = Quaternion.identity;
            if (legacy != null)
            {
                pos = new Vector3(legacy.transform.position.x, defaultFloorPos.y, legacy.transform.position.z);
                rot = legacy.transform.rotation;
                Object.DestroyImmediate(legacy);
            }

            GameObject existing = FindGameObjectInScene(scene, newName);
            if (existing != null)
            {
                pos = existing.transform.position;
                rot = existing.transform.rotation;
                Object.DestroyImmediate(existing);
            }

            if (prefab == null) return;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.name = newName;
            instance.transform.SetPositionAndRotation(pos, rot);

            FamilyNpcInteractable npc = instance.GetComponent<FamilyNpcInteractable>();
            if (npc != null)
            {
                var so = new SerializedObject(npc);
                so.FindProperty("uiCoordinator").objectReferenceValue = uiCoord;
                so.FindProperty("sessionController").objectReferenceValue = sessionCtrl;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(npc);
            }
        }

        private static GameObject CreateModalShell(string name, Transform parent, Vector2 cardSize, out Image card, out Button backdropBtn)
        {
            GameObject modal = CreateRect(name, parent);
            StretchFull(modal.GetComponent<RectTransform>());

            Image backdrop = modal.AddComponent<Image>();
            backdrop.color = InvestorProTheme.ModalBackdrop;
            backdropBtn = modal.AddComponent<Button>();
            backdropBtn.targetGraphic = backdrop;
            backdropBtn.transition = Selectable.Transition.None;

            card = CreateRoundedImage("Card", modal.transform, InvestorProTheme.CardSlate, _cardSprite);
            RectTransform cRt = card.rectTransform;
            cRt.anchorMin = new Vector2(0.5f, 0.5f);
            cRt.anchorMax = new Vector2(0.5f, 0.5f);
            cRt.sizeDelta = cardSize;

            Image border = CreateRoundedImage("Border", card.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
            StretchFull(border.rectTransform);
            border.raycastTarget = false;

            return modal;
        }

        private static Image AddTopAccent(Transform cardTransform, Color color)
        {
            GameObject go = CreateRect("TopAccent", cardTransform);
            Image img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            img.rectTransform.anchorMin = new Vector2(0f, 1f);
            img.rectTransform.anchorMax = new Vector2(1f, 1f);
            img.rectTransform.pivot = new Vector2(0.5f, 1f);
            img.rectTransform.sizeDelta = new Vector2(0f, 5f);
            return img;
        }

        private static Image CreateCardBox(string name, Transform parent, float x, float y, float widthDelta, float height, Color color)
        {
            Image img = CreateRoundedImage(name, parent, color, _cardSprite);
            RectTransform rt = img.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = new Vector2(widthDelta, height);
            return img;
        }

        private static TMP_Text CreateStatCard(string name, Transform parent, string header, string value, Color valueColor)
        {
            Image card = CreateRoundedImage(name, parent, InvestorProTheme.BarNavy, _cardSprite);
            Image border = CreateRoundedImage("Border", card.transform, InvestorProTheme.BorderSubtle, _borderedCardSprite);
            StretchFull(border.rectTransform);
            border.raycastTarget = false;

            TMP_Text h = CreateText("Header", card.transform, header, 13f, FontStyles.Bold, InvestorProTheme.TextSubtle, TextAlignmentOptions.Center);
            h.rectTransform.anchorMin = new Vector2(0f, 0.55f);
            h.rectTransform.anchorMax = new Vector2(1f, 1f);
            h.rectTransform.offsetMin = new Vector2(8f, 0f);
            h.rectTransform.offsetMax = new Vector2(-8f, -10f);

            TMP_Text v = CreateText("Value", card.transform, value, 22f, FontStyles.Bold, valueColor, TextAlignmentOptions.Center);
            v.enableAutoSizing = true;
            v.fontSizeMin = 15f;
            v.fontSizeMax = 22f;
            v.rectTransform.anchorMin = new Vector2(0f, 0f);
            v.rectTransform.anchorMax = new Vector2(1f, 0.60f);
            v.rectTransform.offsetMin = new Vector2(8f, 10f);
            v.rectTransform.offsetMax = new Vector2(-8f, 0f);
            return v;
        }

        private static GameObject CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static Image CreateRoundedImage(string name, Transform parent, Color color, Sprite sprite)
        {
            GameObject go = CreateRect(name, parent);
            Image img = go.AddComponent<Image>();
            img.color = color;
            img.sprite = sprite;
            img.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            return img;
        }

        private static TMP_Text CreateText(string name, Transform parent, string content, float fontSize, FontStyles style, Color color, TextAlignmentOptions alignment)
        {
            GameObject go = CreateRect(name, parent);
            TMP_Text txt = go.AddComponent<TextMeshProUGUI>();
            if (_font != null) txt.font = _font;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = alignment;
            txt.raycastTarget = false;
            return txt;
        }

        private static Button CreateCompactButton(
            string name,
            Transform parent,
            string label,
            float width,
            float height,
            Color bgColor,
            Color textColor,
            float fontSize,
            out Image bgImg,
            out TMP_Text lblTxt)
        {
            GameObject go = CreateRect(name, parent);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(width, height);
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = height;

            bgImg = go.AddComponent<Image>();
            bgImg.sprite = _pillSprite;
            bgImg.type = _pillSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            bgImg.color = bgColor;

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bgImg;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            cb.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.55f);
            btn.colors = cb;

            lblTxt = CreateText("Label", go.transform, label, fontSize, FontStyles.Bold, textColor, TextAlignmentOptions.Center);
            StretchFull(lblTxt.rectTransform);
            return btn;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void StretchPadding(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        private static void SetTopLeftRect(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void SetBottomLeftRect(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void SetBottomRightRect(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static T FindInScene<T>(Scene scene) where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                T found = roots[i].GetComponentInChildren<T>(includeInactive: true);
                if (found != null) return found;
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
                    if (all[j].name == name) return all[j].gameObject;
                }
            }
            return null;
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
