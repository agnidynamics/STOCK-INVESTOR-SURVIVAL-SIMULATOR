using SISS.UI.HUD;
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

            // 2. Build survival modals inside PlayerHUD.prefab
            BuildModalsInPlayerHudPrefab();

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

        private static void BuildModalsInPlayerHudPrefab()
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

                // Remove prior generated Phase 3A-2 objects for clean idempotent rebuild
                string[] generatedNames =
                {
                    "SleepModalPanel",
                    "HomeModalPanel",
                    "ShopModalPanel",
                    "MorningStatementModalPanel",
                    "FamilyDialogueModalPanel",
                    "OutcomeModalPanel",
                    "SleepFadeOverlay"
                };
                for (int i = 0; i < generatedNames.Length; i++)
                {
                    Transform existing = root.transform.Find(generatedNames[i]);
                    if (existing != null) Object.DestroyImmediate(existing.gameObject);
                }

                SleepModalView sleepModal = BuildSleepModal(root.transform);
                HomeModalView homeModal = BuildHomeModal(root.transform);
                ShopModalView shopModal = BuildShopModal(root.transform);
                MorningStatementModalView morningModal = BuildMorningStatementModal(root.transform);
                FamilyDialogueModalView dialogueModal = BuildFamilyDialogueModal(root.transform);
                OutcomeModalView outcomeModal = BuildOutcomeModal(root.transform);
                CanvasGroup fadeOverlay = BuildSleepFadeOverlay(root.transform);

                HouseholdUiCoordinator coord = root.GetComponent<HouseholdUiCoordinator>();
                if (coord == null) coord = root.AddComponent<HouseholdUiCoordinator>();

                var so = new SerializedObject(coord);
                so.FindProperty("hudController").objectReferenceValue = root.GetComponent<PlayerHudController>();
                so.FindProperty("hudSync").objectReferenceValue = root.GetComponent<PlayerHudMarketSync>();
                so.FindProperty("sleepModal").objectReferenceValue = sleepModal;
                so.FindProperty("homeModal").objectReferenceValue = homeModal;
                so.FindProperty("shopModal").objectReferenceValue = shopModal;
                so.FindProperty("morningStatementModal").objectReferenceValue = morningModal;
                so.FindProperty("familyDialogueModal").objectReferenceValue = dialogueModal;
                so.FindProperty("outcomeModal").objectReferenceValue = outcomeModal;
                so.FindProperty("sleepFadeOverlay").objectReferenceValue = fadeOverlay;
                so.ApplyModifiedPropertiesWithoutUndo();

                PlayerHudController hudCtrl = root.GetComponent<PlayerHudController>();
                Transform hudBar = root.transform.Find("BottomHudBar");
                if (hudCtrl != null && hudBar != null)
                {
                    var hudSo = new SerializedObject(hudCtrl);
                    Transform divTr = hudBar.Find("NavDivider");
                    Transform homeTr = hudBar.Find("HomeNavButton");
                    Transform shopTr = hudBar.Find("ShopNavButton");
                    Transform sleepTr = hudBar.Find("SleepNavButton");

                    TMP_Text hLbl = homeTr != null ? homeTr.GetComponentInChildren<TMP_Text>(true) : null;
                    TMP_Text shLbl = shopTr != null ? shopTr.GetComponentInChildren<TMP_Text>(true) : null;
                    TMP_Text slLbl = sleepTr != null ? sleepTr.GetComponentInChildren<TMP_Text>(true) : null;

                    if (hLbl != null) hLbl.text = "Home [H]";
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

        private static HomeModalView BuildHomeModal(Transform parent)
        {
            GameObject modal = CreateModalShell("HomeModalPanel", parent, new Vector2(980f, 760f), out Image card, out Button backdropBtn);
            AddTopAccent(card.transform, InvestorProTheme.AccentCyanBright);

            TMP_Text title = CreateText("Title", card.transform, "HOUSEHOLD & MEDICAL LOAN", 28f, FontStyles.Bold, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(title.rectTransform, 32f, -22f, 680f, 38f);

            Button closeBtn = CreateCompactButton("CloseBtn", card.transform, "Close", 128f, 44f, InvestorProTheme.CardSlateAlt, InvestorProTheme.TextPrimary, 17f, out _, out _);
            RectTransform clRt = closeBtn.GetComponent<RectTransform>();
            clRt.anchorMin = new Vector2(1f, 1f);
            clRt.anchorMax = new Vector2(1f, 1f);
            clRt.pivot = new Vector2(1f, 1f);
            clRt.anchoredPosition = new Vector2(-28f, -20f);
            clRt.sizeDelta = new Vector2(128f, 44f);

            // Section 1: Medical Loan & Repay Principal (Top Box)
            Image loanBox = CreateCardBox("LoanSection", card.transform, 32f, -76f, -64f, 344f, InvestorProTheme.BarNavy);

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

            // Overdue EMI Banner (conditional)
            Image overdueEmiBg = CreateCardBox("OverdueEmiBanner", loanBox.transform, 22f, -82f, -44f, 44f, InvestorProTheme.NegativePillBg);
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

            // Repay Controls Row
            TMP_Text repayHdr = CreateText("RepayHdr", loanBox.transform, "REPAY PRINCIPAL", 14f, FontStyles.Bold, InvestorProTheme.TextSubtle, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(repayHdr.rectTransform, 22f, -134f, 300f, 22f);

            GameObject ctrlRow = CreateRect("RepayControlsRow", loanBox.transform);
            RectTransform rcRt = ctrlRow.GetComponent<RectTransform>();
            rcRt.anchorMin = new Vector2(0f, 1f);
            rcRt.anchorMax = new Vector2(1f, 1f);
            rcRt.pivot = new Vector2(0.5f, 1f);
            rcRt.anchoredPosition = new Vector2(0f, -162f);
            rcRt.sizeDelta = new Vector2(-44f, 48f);
            var hlg = ctrlRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childControlWidth = false;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            Button minusBtn = CreateCompactButton("MinusBtn", ctrlRow.transform, "-$50", 78f, 48f, InvestorProTheme.CardSlateAlt, InvestorProTheme.TextPrimary, 17f, out _, out _);
            Image amtPill = CreateRoundedImage("AmountPill", ctrlRow.transform, InvestorProTheme.CardSlate, _pillSprite);
            amtPill.GetComponent<RectTransform>().sizeDelta = new Vector2(170f, 48f);
            var amtLe = amtPill.gameObject.AddComponent<LayoutElement>();
            amtLe.preferredWidth = 170f;
            TMP_Text repayAmtTxt = CreateText("AmountText", amtPill.transform, "$500.00", 20f, FontStyles.Bold, InvestorProTheme.AccentCyanBright, TextAlignmentOptions.Center);
            StretchFull(repayAmtTxt.rectTransform);
            Button plusBtn = CreateCompactButton("PlusBtn", ctrlRow.transform, "+$50", 78f, 48f, InvestorProTheme.CardSlateAlt, InvestorProTheme.TextPrimary, 17f, out _, out _);
            Button p100 = CreateCompactButton("Preset100", ctrlRow.transform, "$100", 92f, 48f, InvestorProTheme.ChipInactive, InvestorProTheme.TextPrimary, 16f, out _, out _);
            Button p500 = CreateCompactButton("Preset500", ctrlRow.transform, "$500", 92f, 48f, InvestorProTheme.ChipInactive, InvestorProTheme.TextPrimary, 16f, out _, out _);
            Button p1000 = CreateCompactButton("Preset1000", ctrlRow.transform, "$1,000", 104f, 48f, InvestorProTheme.ChipInactive, InvestorProTheme.TextPrimary, 16f, out _, out _);
            Button pMax = CreateCompactButton("PresetMax", ctrlRow.transform, "Max", 92f, 48f, InvestorProTheme.InfoBtnBg, InvestorProTheme.AccentCyanBright, 16f, out _, out _);

            TMP_Text cashPrev = CreateText("CashPreview", loanBox.transform, "Cash: $5,000.00  ->  $4,500.00", 18f, FontStyles.Normal, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(cashPrev.rectTransform, 22f, -222f, 420f, 28f);

            TMP_Text loanPrev = CreateText("LoanPreview", loanBox.transform, "Loan: $10,000.00  ->  $9,500.00", 18f, FontStyles.Bold, InvestorProTheme.AccentCyanBright, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(loanPrev.rectTransform, 450f, -222f, 400f, 28f);

            TMP_Text feedbackTxt = CreateText("FeedbackText", loanBox.transform, "", 15f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(feedbackTxt.rectTransform, 22f, -264f, 610f, 56f);

            Button confirmPayBtn = CreateCompactButton("ConfirmPaymentBtn", loanBox.transform, "Confirm Payment", 240f, 48f, InvestorProTheme.BuyGreenBg, InvestorProTheme.TextPrimary, 18f, out _, out _);
            RectTransform cpRt = confirmPayBtn.GetComponent<RectTransform>();
            cpRt.anchorMin = new Vector2(1f, 0f);
            cpRt.anchorMax = new Vector2(1f, 0f);
            cpRt.pivot = new Vector2(1f, 0f);
            cpRt.anchoredPosition = new Vector2(-22f, 18f);
            cpRt.sizeDelta = new Vector2(240f, 48f);

            // Section 2: Bills & Dividends
            Image billsBox = CreateCardBox("BillsDividendsSection", card.transform, 32f, -434f, -64f, 140f, InvestorProTheme.BarNavy);
            TMP_Text billsHdr = CreateText("BillsHdr", billsBox.transform, "UPCOMING BILLS & DIVIDENDS", 14f, FontStyles.Bold, InvestorProTheme.TextSubtle, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(billsHdr.rectTransform, 22f, -12f, 400f, 22f);

            TMP_Text nextBillTxt = CreateText("NextBillDueText", billsBox.transform, "Next Bill (Jul 05): ~$50 - $100", 18f, FontStyles.Normal, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(nextBillTxt.rectTransform, 22f, -42f, 430f, 28f);

            TMP_Text estDivTxt = CreateText("EstDividendsText", billsBox.transform, "Est. Dividends (Jul 01): +$0.00/mo", 18f, FontStyles.Bold, InvestorProTheme.PositiveGreen, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(estDivTxt.rectTransform, 460f, -42f, 420f, 28f);

            Image overdueBillBg = CreateCardBox("OverdueBillBanner", billsBox.transform, 22f, -80f, -44f, 44f, InvestorProTheme.NegativePillBg);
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

            // Section 3: Family Status
            Image familyBox = CreateCardBox("FamilyStatusSection", card.transform, 32f, -588f, -64f, 140f, InvestorProTheme.BarNavy);
            TMP_Text famHdr = CreateText("FamilyHdr", familyBox.transform, "FAMILY MOOD & COMFORT", 14f, FontStyles.Bold, InvestorProTheme.TextSubtle, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(famHdr.rectTransform, 22f, -12f, 400f, 22f);

            TMP_Text combMoodTxt = CreateText("CombinedMoodText", familyBox.transform, "Family Mood: 75% (Happy)", 22f, FontStyles.Bold, InvestorProTheme.PositiveGreen, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(combMoodTxt.rectTransform, 22f, -38f, 420f, 32f);

            TMP_Text memberMoodsTxt = CreateText("MemberMoodsText", familyBox.transform, "Father: 75%   |   Wife: 75%   |   Daughter: 75%", 17f, FontStyles.Normal, InvestorProTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(memberMoodsTxt.rectTransform, 22f, -74f, 840f, 26f);

            TMP_Text decaySummaryTxt = CreateText("MoodDecaySummaryText", familyBox.transform, "Daily Decay: -3%/day", 16f, FontStyles.Normal, InvestorProTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(decaySummaryTxt.rectTransform, 22f, -104f, 840f, 24f);

            var view = modal.AddComponent<HomeModalView>();
            var so = new SerializedObject(view);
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
            so.FindProperty("combinedMoodText").objectReferenceValue = combMoodTxt;
            so.FindProperty("memberMoodsText").objectReferenceValue = memberMoodsTxt;
            so.FindProperty("moodDecaySummaryText").objectReferenceValue = decaySummaryTxt;
            so.FindProperty("closeButton").objectReferenceValue = closeBtn;
            so.FindProperty("backdropButton").objectReferenceValue = backdropBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            modal.SetActive(false);
            return view;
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

            foreach (GameObject rootObj in scene.GetRootGameObjects())
            {
                SanitizeTmpHierarchy(rootObj, _font);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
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
