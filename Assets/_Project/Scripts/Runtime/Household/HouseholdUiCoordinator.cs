using System.Collections;
using SISS.UI.HUD;
using StockSim.Core.Household;
using StockSim.Data;
using StockSim.Runtime.Household.Modals;
using StockSim.Runtime.Player;
using StockSim.Runtime.Session;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace StockSim.Runtime.Household
{
    /// <summary>
    /// Coordinates all Phase 3A-2 HUD modals (Home, Shop, Sleep, Morning Statement, Family Dialogue, Outcome)
    /// cleanly with MarketSessionController, PlayerHudController, and PlayerInteractionCoordinator.
    /// </summary>
    public sealed class HouseholdUiCoordinator : MonoBehaviour
    {
        [Header("Core Dependencies")]
        [SerializeField] private MarketSessionController sessionController;
        [SerializeField] private PlayerHudController hudController;
        [SerializeField] private PlayerHudMarketSync hudSync;
        [SerializeField] private PlayerInteractionCoordinator interactionCoordinator;
        [SerializeField] private UpgradePanelView upgradePanelView;

        [Header("Modal Views")]
        [SerializeField] private SleepModalView sleepModal;
        [SerializeField] private FamilyAndBillsModalView familyAndBillsModal;
        [SerializeField] private WeekendOutingModalView weekendOutingModal;
        [SerializeField] private ShopModalView shopModal;
        [SerializeField] private MorningStatementModalView morningStatementModal;
        [SerializeField] private MonthlyLoanPaymentModalView monthlyLoanPaymentModal;
        [SerializeField] private FamilyDialogueModalView familyDialogueModal;
        [SerializeField] private DaughterInterruptionModalView daughterInterruptionModal;
        [SerializeField] private OutcomeModalView outcomeModal;

        [Header("Outings & Cutscenes")]
        [SerializeField] private OutingPhotoCatalog outingPhotoCatalog;
        [SerializeField] private FamilyTimeCutsceneController familyCutsceneController;
        [SerializeField] private Transform npcDaughterTransform;

        [Header("Screen Transition")]
        [SerializeField] private CanvasGroup sleepFadeOverlay;
        [SerializeField] private float fadeDurationSeconds = 0.16f;

        private bool _isSleepingTransition;
        private bool _suppressNextRolloverStatement;
        private RunSummarySnapshot _pendingOutcomeAfterStatement;
        private MonthlyLoanPaymentDueEvent _pendingLoanDueAfterStatement;
        private SleepRolloverSummary _pendingRolloverAfterOuting;
        private DaughterInterruptionEvent _pendingDaughterInterrupt;
        private Vector3 _savedDaughterPos;
        private Quaternion _savedDaughterRot;
        private bool _movedDaughterForInterrupt;
        private bool _isSubscribed;

        public SleepModalView SleepModal => sleepModal;
        public FamilyAndBillsModalView FamilyAndBillsModal => familyAndBillsModal;
        public WeekendOutingModalView WeekendOutingModal => weekendOutingModal;
        public ShopModalView ShopModal => shopModal;
        public MorningStatementModalView MorningStatementModal => morningStatementModal;
        public MonthlyLoanPaymentModalView MonthlyLoanPaymentModal => monthlyLoanPaymentModal;
        public FamilyDialogueModalView FamilyDialogueModal => familyDialogueModal;
        public DaughterInterruptionModalView DaughterInterruptionModal => daughterInterruptionModal;
        public OutcomeModalView OutcomeModal => outcomeModal;

        public bool IsAnyModalOpen =>
            (sleepModal != null && sleepModal.IsOpen) ||
            (familyAndBillsModal != null && familyAndBillsModal.IsOpen) ||
            (weekendOutingModal != null && weekendOutingModal.IsOpen) ||
            (shopModal != null && shopModal.IsOpen) ||
            (morningStatementModal != null && morningStatementModal.IsOpen) ||
            (monthlyLoanPaymentModal != null && monthlyLoanPaymentModal.IsOpen) ||
            (familyDialogueModal != null && familyDialogueModal.IsOpen) ||
            (daughterInterruptionModal != null && daughterInterruptionModal.IsOpen) ||
            (outcomeModal != null && outcomeModal.IsOpen);

        private void Awake()
        {
            if (hudController == null) hudController = GetComponent<PlayerHudController>() ?? FindAnyObjectByType<PlayerHudController>();
            if (hudSync == null) hudSync = GetComponent<PlayerHudMarketSync>() ?? FindAnyObjectByType<PlayerHudMarketSync>();
            if (sleepFadeOverlay != null)
            {
                sleepFadeOverlay.alpha = 0f;
                sleepFadeOverlay.blocksRaycasts = false;
                sleepFadeOverlay.gameObject.SetActive(false);
            }
        }

        private void Start()
        {
            if (sessionController == null) sessionController = FindAnyObjectByType<MarketSessionController>();
            if (interactionCoordinator == null) interactionCoordinator = FindAnyObjectByType<PlayerInteractionCoordinator>();
            if (upgradePanelView == null) upgradePanelView = FindAnyObjectByType<UpgradePanelView>(FindObjectsInactive.Include);
            if (familyCutsceneController == null) familyCutsceneController = FindAnyObjectByType<FamilyTimeCutsceneController>(FindObjectsInactive.Include);
            if (npcDaughterTransform == null)
            {
                GameObject daughterGo = GameObject.Find("NPC_Daughter");
                if (daughterGo != null) npcDaughterTransform = daughterGo.transform;
            }

            InitializeModals();
            Subscribe();

            if (sessionController != null && sessionController.IsInitialized && sessionController.IsMonthlyLoanPaymentDue && monthlyLoanPaymentModal != null)
            {
                PresentMonthlyLoanPaymentModal(null);
            }
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void Update()
        {
            if (interactionCoordinator == null || sessionController == null || !sessionController.IsInitialized)
            {
                return;
            }

            if (!CanUseExploreShortcuts() || Keyboard.current == null)
            {
                return;
            }

            // Family [H] is available all day on weekdays & weekends in FPS Explore mode.
            if (Keyboard.current.hKey.wasPressedThisFrame)
            {
                hudController?.SetActiveNavTab(HudNavTab.Home);
                OpenFamilyAndBillsModal();
            }
            else if (sessionController.AreAfterHoursActionsAvailable && Keyboard.current.bKey.wasPressedThisFrame)
            {
                hudController?.SetActiveNavTab(HudNavTab.Shop);
                OpenShopModal();
            }
            else if (sessionController.AreAfterHoursActionsAvailable && Keyboard.current.lKey.wasPressedThisFrame)
            {
                hudController?.SetActiveNavTab(HudNavTab.Sleep);
                OpenSleepModal();
            }
        }

        private bool CanUseExploreShortcuts()
        {
            if (_isSleepingTransition) return false;
            if (familyCutsceneController != null && familyCutsceneController.IsPlaying) return false;
            if (sessionController == null || !sessionController.IsInitialized) return false;
            if (interactionCoordinator == null ||
                interactionCoordinator.IsInTradingMode ||
                interactionCoordinator.IsInModalPanel ||
                interactionCoordinator.IsInteractionMenuOpen)
            {
                return false;
            }
            if (IsAnyModalOpen) return false;
            if (upgradePanelView != null && upgradePanelView.gameObject.activeSelf) return false;

            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
            {
                TMP_InputField focusedInput = EventSystem.current.currentSelectedGameObject.GetComponent<TMP_InputField>();
                if (focusedInput != null && focusedInput.isFocused)
                {
                    return false;
                }
            }

            return true;
        }

        private void InitializeModals()
        {
            sleepModal?.Initialize(sessionController, HandleConfirmSleepClicked, CloseAllModalsAndRestoreExplore);
            familyAndBillsModal?.Initialize(
                sessionController,
                CloseAllModalsAndRestoreExplore,
                HandleSpendTimeWithWifeClicked,
                HandlePlayWithDaughterClicked,
                HandleBookEveningFamilyTimeClicked,
                HandleTakeWeekendOutingClicked);
            weekendOutingModal?.Initialize(HandleWeekendOutingContinue);
            shopModal?.Initialize(sessionController, CloseAllModalsAndRestoreExplore);
            morningStatementModal?.Initialize(sessionController, HandleMorningStatementContinue);
            monthlyLoanPaymentModal?.Initialize(sessionController, HandleMonthlyLoanConfirmClicked, HandleMonthlyLoanDeferClicked);
            familyDialogueModal?.Initialize(sessionController, CloseAllModalsAndRestoreExplore);
            daughterInterruptionModal?.Initialize(sessionController, HandleDaughterInterruptChoiceSelected);
            outcomeModal?.Initialize(HandleContinuePlayingAfterDemo, HandleStartNewRun, HandleQuitRequested);
        }

        private void Subscribe()
        {
            if (_isSubscribed) return;

            if (hudController != null)
            {
                hudController.OnHomeClicked += OpenHomeModal;
                hudController.OnShopClicked += OpenShopModal;
                hudController.OnSleepClicked += OpenSleepModal;
            }

            if (sessionController != null)
            {
                sessionController.OnSleepRolloverCompleted += HandleSleepRolloverCompleted;
                sessionController.OnRunOutcomeChanged += HandleRunOutcomeChanged;
                sessionController.OnDaughterInterruptionTriggered += HandleDaughterInterruptionTriggered;
            }

            if (interactionCoordinator != null)
            {
                interactionCoordinator.OnTradingModeChanged += HandleTradingModeChanged;
            }

            _isSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_isSubscribed) return;

            if (hudController != null)
            {
                hudController.OnHomeClicked -= OpenHomeModal;
                hudController.OnShopClicked -= OpenShopModal;
                hudController.OnSleepClicked -= OpenSleepModal;
            }

            if (sessionController != null)
            {
                sessionController.OnSleepRolloverCompleted -= HandleSleepRolloverCompleted;
                sessionController.OnRunOutcomeChanged -= HandleRunOutcomeChanged;
                sessionController.OnDaughterInterruptionTriggered -= HandleDaughterInterruptionTriggered;
            }

            if (interactionCoordinator != null)
            {
                interactionCoordinator.OnTradingModeChanged -= HandleTradingModeChanged;
            }

            _isSubscribed = false;
        }

        public void OpenHomeModal() => OpenFamilyAndBillsModal();

        public void OpenFamilyAndBillsModal(FamilyAndBillsTab tab = FamilyAndBillsTab.Family)
        {
            if (!CanOpenHudModal()) return;
            PrepareForModal(dismissible: true);
            familyAndBillsModal?.Open(tab);
        }

        public void OpenShopModal()
        {
            if (!CanOpenAfterHoursHudModal()) return;
            PrepareForModal(dismissible: true);
            shopModal?.Open();
        }

        public void OpenSleepModal()
        {
            if (!CanOpenAfterHoursHudModal()) return;
            PrepareForModal(dismissible: true);
            sleepModal?.Open();
        }

        public void OpenFamilyDialogue(FamilyRole role)
        {
            if (!CanOpenHudModal()) return;
            PrepareForModal(dismissible: true);
            familyDialogueModal?.Open(role);
        }

        public void CloseAllModalsAndRestoreExplore()
        {
            CloseAllModalViews();
            if (interactionCoordinator != null && interactionCoordinator.IsInModalPanel)
            {
                interactionCoordinator.NotifyModalClosed();
            }
            hudSync?.SyncAll();
        }

        private bool CanOpenAfterHoursHudModal()
        {
            return CanOpenHudModal() && sessionController != null && sessionController.AreAfterHoursActionsAvailable;
        }

        private bool CanOpenHudModal()
        {
            if (_isSleepingTransition) return false;
            if (familyCutsceneController != null && familyCutsceneController.IsPlaying) return false;
            if (sessionController == null || !sessionController.IsInitialized) return false;
            if (interactionCoordinator != null && interactionCoordinator.IsInTradingMode) return false;
            if (monthlyLoanPaymentModal != null && monthlyLoanPaymentModal.IsOpen) return false;
            if (outcomeModal != null && outcomeModal.IsOpen) return false;
            return true;
        }

        private void PrepareForModal(bool dismissible)
        {
            hudController?.CloseMoodPopupImmediate();
            if (upgradePanelView != null && upgradePanelView.gameObject.activeSelf)
            {
                upgradePanelView.ClosePanel();
            }
            CloseAllModalViews();
            interactionCoordinator?.NotifyModalOpened(dismissible ? CloseAllModalsAndRestoreExplore : () => { });
        }

        private void CloseAllModalViews()
        {
            sleepModal?.Close();
            familyAndBillsModal?.Close();
            weekendOutingModal?.Close();
            shopModal?.Close();
            morningStatementModal?.Close();
            monthlyLoanPaymentModal?.Close();
            familyDialogueModal?.Close();
            daughterInterruptionModal?.Close();
            outcomeModal?.Close();
        }

        private void HandleSpendTimeWithWifeClicked()
        {
            if (_isSleepingTransition || sessionController == null || !sessionController.IsInitialized) return;
            HouseholdActionResult check = sessionController.Session.Survival.CanSpendTimeWithWife(sessionController.Session.Clock.InGameSeconds);
            if (!check.Success)
            {
                familyAndBillsModal?.SetFamilyFeedback(check.Message, isError: true);
                return;
            }

            familyAndBillsModal?.Close();
            if (familyCutsceneController != null)
            {
                _isSleepingTransition = true;
                familyCutsceneController.PlaySpendTimeWithWifeCutscene(
                    sleepFadeOverlay,
                    fadeDurationSeconds,
                    executeMidFadeAction: () =>
                    {
                        sessionController.SpendTimeWithWife();
                        hudSync?.SyncAll();
                    },
                    onComplete: () =>
                    {
                        _isSleepingTransition = false;
                        CloseAllModalsAndRestoreExplore();
                    });
            }
            else
            {
                sessionController.SpendTimeWithWife();
                hudSync?.SyncAll();
                CloseAllModalsAndRestoreExplore();
            }
        }

        private void HandlePlayWithDaughterClicked()
        {
            if (_isSleepingTransition || sessionController == null || !sessionController.IsInitialized) return;
            HouseholdActionResult check = sessionController.Session.Survival.CanPlayWithDaughter(sessionController.Session.Clock.InGameSeconds);
            if (!check.Success)
            {
                familyAndBillsModal?.SetFamilyFeedback(check.Message, isError: true);
                return;
            }

            StartCoroutine(PlayWithDaughterRoutine());
        }

        private IEnumerator PlayWithDaughterRoutine()
        {
            _isSleepingTransition = true;
            familyAndBillsModal?.Close();

            if (sleepFadeOverlay != null)
            {
                sleepFadeOverlay.gameObject.SetActive(true);
                sleepFadeOverlay.blocksRaycasts = true;
                yield return FadeOverlay(0f, 1f, fadeDurationSeconds);
            }

            sessionController.PlayWithDaughter();
            hudSync?.SyncAll();
            yield return new WaitForSecondsRealtime(0.08f);

            if (sleepFadeOverlay != null)
            {
                yield return FadeOverlay(1f, 0f, fadeDurationSeconds);
                sleepFadeOverlay.blocksRaycasts = false;
                sleepFadeOverlay.gameObject.SetActive(false);
            }

            _isSleepingTransition = false;
            CloseAllModalsAndRestoreExplore();
        }

        private void HandleBookEveningFamilyTimeClicked()
        {
            if (_isSleepingTransition || sessionController == null || !sessionController.IsInitialized) return;
            _suppressNextRolloverStatement = true;
            HouseholdActionResult result = sessionController.BookEveningFamilyTime(out bool rolledOver);
            _suppressNextRolloverStatement = false;
            hudSync?.SyncAll();

            if (!result.Success)
            {
                familyAndBillsModal?.SetFamilyFeedback(result.Message, isError: true);
                return;
            }

            if (rolledOver)
            {
                familyAndBillsModal?.Close();
                PresentRolloverModals(sessionController.Session.LastSleepSummary);
            }
            else
            {
                familyAndBillsModal?.SetFamilyFeedback(result.Message, isError: false);
            }
        }

        private void HandleTakeWeekendOutingClicked(WeekendOutingTier tier)
        {
            if (_isSleepingTransition || sessionController == null || !sessionController.IsInitialized) return;
            int poolCount = outingPhotoCatalog != null ? outingPhotoCatalog.GetPhotoCount(tier) : 3;

            _suppressNextRolloverStatement = true;
            WeekendOutingResult result = sessionController.TakeWeekendOuting(tier, poolCount, rolloverImmediately: true);
            _suppressNextRolloverStatement = false;

            if (!result.Success)
            {
                familyAndBillsModal?.SetFamilyFeedback(result.Message, isError: true);
                return;
            }

            hudSync?.SyncAll();
            _pendingRolloverAfterOuting = result.RolloverSummary;
            familyAndBillsModal?.Close();
            PrepareForModal(dismissible: false);
            weekendOutingModal?.Open(result, outingPhotoCatalog);
        }

        private void HandleWeekendOutingContinue()
        {
            weekendOutingModal?.Close();
            SleepRolloverSummary summary = _pendingRolloverAfterOuting;
            _pendingRolloverAfterOuting = null;
            if (summary != null)
            {
                PresentRolloverModals(summary);
            }
            else
            {
                CloseAllModalsAndRestoreExplore();
            }
        }

        private void HandleTradingModeChanged(bool inTradingMode)
        {
            if (inTradingMode)
            {
                CloseAllModalViews();
            }
        }

        private void HandleConfirmSleepClicked()
        {
            if (_isSleepingTransition || sessionController == null || !sessionController.IsInitialized) return;
            StartCoroutine(PerformSleepTransitionRoutine());
        }

        private IEnumerator PerformSleepTransitionRoutine()
        {
            _isSleepingTransition = true;
            sleepModal?.Close();

            if (sleepFadeOverlay != null)
            {
                sleepFadeOverlay.gameObject.SetActive(true);
                sleepFadeOverlay.blocksRaycasts = true;
                yield return FadeOverlay(0f, 1f, fadeDurationSeconds);
            }

            _suppressNextRolloverStatement = true;
            SleepRolloverSummary summary = sessionController.SleepToNextMorning();
            _suppressNextRolloverStatement = false;
            hudSync?.SyncAll();

            yield return new WaitForSecondsRealtime(0.06f);

            if (sleepFadeOverlay != null)
            {
                yield return FadeOverlay(1f, 0f, fadeDurationSeconds);
                sleepFadeOverlay.blocksRaycasts = false;
                sleepFadeOverlay.gameObject.SetActive(false);
            }

            _isSleepingTransition = false;
            PresentRolloverModals(summary);
        }

        private IEnumerator FadeOverlay(float from, float to, float duration)
        {
            float elapsed = 0f;
            float safeDur = Mathf.Max(0.02f, duration);
            while (elapsed < safeDur)
            {
                elapsed += Time.unscaledDeltaTime;
                sleepFadeOverlay.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / safeDur));
                yield return null;
            }
            sleepFadeOverlay.alpha = to;
        }

        private void HandleSleepRolloverCompleted(SleepRolloverSummary summary)
        {
            if (_suppressNextRolloverStatement || _isSleepingTransition || summary == null)
            {
                return;
            }

            // Triggered by 11:00 PM curfew auto-sleep while exploring or even inside Trading Mode.
            if (interactionCoordinator != null && interactionCoordinator.IsInTradingMode)
            {
                interactionCoordinator.ExitTradingMode();
            }
            hudSync?.SyncAll();
            PresentRolloverModals(summary);
        }

        private void PresentRolloverModals(SleepRolloverSummary summary)
        {
            if (summary == null)
            {
                CloseAllModalsAndRestoreExplore();
                return;
            }

            bool showStatement = MorningStatementModalView.ShouldDisplayFor(summary);
            MonthlyLoanPaymentDueEvent loanDue = summary.LoanPaymentDueEvent;
            if (loanDue == null && sessionController != null && sessionController.IsMonthlyLoanPaymentDue)
            {
                loanDue = new MonthlyLoanPaymentDueEvent(
                    summary.NewDate,
                    sessionController.Session.Financials.OutstandingLoan,
                    sessionController.PendingLoanMinimumEmi,
                    sessionController.Session.Settings.MonthlyLoanInterestRate,
                    sessionController.Session.Financials.MissedEmiCount,
                    sessionController.Session.Settings.MaxMissedEmisBeforeDefeat);
            }
            RunSummarySnapshot outcomeSnap = (summary.RunOutcome != RunOutcomeState.Active)
                ? sessionController.GetRunSummary()
                : null;

            if (showStatement && morningStatementModal != null)
            {
                _pendingLoanDueAfterStatement = loanDue;
                _pendingOutcomeAfterStatement = outcomeSnap;
                PrepareForModal(dismissible: true);
                morningStatementModal.Open(summary);
            }
            else if (loanDue != null && monthlyLoanPaymentModal != null)
            {
                _pendingLoanDueAfterStatement = null;
                _pendingOutcomeAfterStatement = outcomeSnap;
                PresentMonthlyLoanPaymentModal(loanDue);
            }
            else if (outcomeSnap != null && outcomeModal != null)
            {
                _pendingLoanDueAfterStatement = null;
                _pendingOutcomeAfterStatement = null;
                OpenOutcomeModal(outcomeSnap);
            }
            else
            {
                _pendingLoanDueAfterStatement = null;
                _pendingOutcomeAfterStatement = null;
                CloseAllModalsAndRestoreExplore();
            }
        }

        private void HandleMorningStatementContinue()
        {
            morningStatementModal?.Close();
            if (_pendingLoanDueAfterStatement != null && monthlyLoanPaymentModal != null)
            {
                MonthlyLoanPaymentDueEvent due = _pendingLoanDueAfterStatement;
                _pendingLoanDueAfterStatement = null;
                PresentMonthlyLoanPaymentModal(due);
            }
            else if (sessionController != null && sessionController.IsMonthlyLoanPaymentDue && monthlyLoanPaymentModal != null)
            {
                PresentMonthlyLoanPaymentModal(null);
            }
            else if (_pendingOutcomeAfterStatement != null && outcomeModal != null)
            {
                RunSummarySnapshot snap = _pendingOutcomeAfterStatement;
                _pendingOutcomeAfterStatement = null;
                OpenOutcomeModal(snap);
            }
            else if (_pendingDaughterInterrupt != null)
            {
                DaughterInterruptionEvent evt = _pendingDaughterInterrupt;
                _pendingDaughterInterrupt = null;
                PresentDaughterInterruption(evt);
            }
            else
            {
                CloseAllModalsAndRestoreExplore();
            }
        }

        private void PresentMonthlyLoanPaymentModal(MonthlyLoanPaymentDueEvent evt)
        {
            if (monthlyLoanPaymentModal == null) return;
            if (interactionCoordinator != null && interactionCoordinator.IsInTradingMode)
            {
                interactionCoordinator.ForceExitTradingMode("MonthlyLoanPaymentDue", keepCursorUnlocked: true);
            }
            PrepareForModal(dismissible: false);
            monthlyLoanPaymentModal.Open(evt);
        }

        private void HandleMonthlyLoanConfirmClicked(double paymentAmount)
        {
            if (sessionController == null || !sessionController.IsInitialized) return;
            MonthlyLoanPaymentResult result = sessionController.ConfirmMonthlyLoanPayment(paymentAmount);
            if (!result.Success)
            {
                monthlyLoanPaymentModal?.Refresh();
                return;
            }

            FinishMonthlyLoanModalFlow();
        }

        private void HandleMonthlyLoanDeferClicked()
        {
            if (sessionController == null || !sessionController.IsInitialized) return;
            MonthlyLoanPaymentResult result = sessionController.DeferMonthlyLoanPayment();
            if (!result.Success)
            {
                monthlyLoanPaymentModal?.Refresh();
                return;
            }

            FinishMonthlyLoanModalFlow();
        }

        private void FinishMonthlyLoanModalFlow()
        {
            monthlyLoanPaymentModal?.Close();
            hudSync?.SyncAll();

            if (_pendingOutcomeAfterStatement != null && outcomeModal != null)
            {
                RunSummarySnapshot snap = _pendingOutcomeAfterStatement;
                _pendingOutcomeAfterStatement = null;
                OpenOutcomeModal(snap);
            }
            else if (_pendingDaughterInterrupt != null)
            {
                DaughterInterruptionEvent evt = _pendingDaughterInterrupt;
                _pendingDaughterInterrupt = null;
                PresentDaughterInterruption(evt);
            }
            else
            {
                CloseAllModalsAndRestoreExplore();
            }
        }

        private void HandleDaughterInterruptionTriggered(DaughterInterruptionEvent evt)
        {
            if (evt == null) return;

            bool blockedByOverlay = _isSleepingTransition ||
                (familyCutsceneController != null && familyCutsceneController.IsPlaying) ||
                (outcomeModal != null && outcomeModal.IsOpen) ||
                (morningStatementModal != null && morningStatementModal.IsOpen) ||
                (monthlyLoanPaymentModal != null && monthlyLoanPaymentModal.IsOpen) ||
                (weekendOutingModal != null && weekendOutingModal.IsOpen);

            if (blockedByOverlay)
            {
                _pendingDaughterInterrupt = evt;
                return;
            }

            PresentDaughterInterruption(evt);
        }

        private void PresentDaughterInterruption(DaughterInterruptionEvent evt)
        {
            if (evt == null || daughterInterruptionModal == null) return;

            if (interactionCoordinator != null && interactionCoordinator.IsInTradingMode)
            {
                interactionCoordinator.ForceExitTradingMode("DaughterInterruption", keepCursorUnlocked: true);
            }

            MoveDaughterNearPlayerForInterruption();
            PrepareForModal(dismissible: false);
            daughterInterruptionModal.Open(evt);
        }

        private void HandleDaughterInterruptChoiceSelected(DaughterInterruptionChoice choice)
        {
            if (sessionController == null || !sessionController.IsInitialized) return;

            DaughterInterruptionResolutionResult result = sessionController.ResolveDaughterInterruption(choice);
            if (!result.Success)
            {
                daughterInterruptionModal?.Refresh();
                if (daughterInterruptionModal != null && daughterInterruptionModal.FeedbackText != null)
                {
                    daughterInterruptionModal.FeedbackText.text = result.Message;
                }
                return;
            }

            RestoreDaughterAfterInterruption();
            _pendingDaughterInterrupt = null;
            daughterInterruptionModal?.Close();
            CloseAllModalsAndRestoreExplore();
        }

        private void MoveDaughterNearPlayerForInterruption()
        {
            if (npcDaughterTransform == null) return;
            if (!_movedDaughterForInterrupt)
            {
                _savedDaughterPos = npcDaughterTransform.position;
                _savedDaughterRot = npcDaughterTransform.rotation;
                _movedDaughterForInterrupt = true;
            }

            Transform reference = Camera.main != null
                ? Camera.main.transform
                : (interactionCoordinator != null ? interactionCoordinator.transform : null);
            if (reference == null) return;

            Vector3 flatForward = reference.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
            flatForward.Normalize();

            Vector3 targetPos = reference.position + flatForward * 1.8f;
            targetPos.y = _savedDaughterPos.y;
            npcDaughterTransform.position = targetPos;

            Vector3 lookTarget = reference.position;
            lookTarget.y = targetPos.y;
            Vector3 toPlayer = lookTarget - targetPos;
            if (toPlayer.sqrMagnitude > 0.001f)
            {
                npcDaughterTransform.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
            }
        }

        private void RestoreDaughterAfterInterruption()
        {
            if (npcDaughterTransform == null || !_movedDaughterForInterrupt) return;
            npcDaughterTransform.position = _savedDaughterPos;
            npcDaughterTransform.rotation = _savedDaughterRot;
            _movedDaughterForInterrupt = false;
        }

        private void HandleRunOutcomeChanged(RunSummarySnapshot summary)
        {
            if (summary == null || summary.Outcome == RunOutcomeState.Active) return;

            // If a morning statement or interactive loan modal is currently open, queue outcome right after it closes.
            if (_isSleepingTransition ||
                (morningStatementModal != null && morningStatementModal.IsOpen) ||
                (monthlyLoanPaymentModal != null && monthlyLoanPaymentModal.IsOpen))
            {
                _pendingOutcomeAfterStatement = summary;
                return;
            }

            if (interactionCoordinator != null && interactionCoordinator.IsInTradingMode)
            {
                interactionCoordinator.ExitTradingMode();
            }

            OpenOutcomeModal(summary);
        }

        private void OpenOutcomeModal(RunSummarySnapshot summary)
        {
            if (outcomeModal == null || summary == null) return;
            if (sessionController != null && sessionController.IsInitialized && !sessionController.Session.Clock.IsPaused)
            {
                sessionController.TogglePause();
            }
            PrepareForModal(dismissible: false);
            outcomeModal.Open(summary);
        }

        private void HandleContinuePlayingAfterDemo()
        {
            outcomeModal?.Close();
            if (sessionController != null && sessionController.IsInitialized && sessionController.Session.Clock.IsPaused)
            {
                sessionController.TogglePause();
            }
            CloseAllModalsAndRestoreExplore();
        }

        private void HandleStartNewRun()
        {
            RestoreDaughterAfterInterruption();
            _pendingDaughterInterrupt = null;
            _pendingOutcomeAfterStatement = null;
            _pendingLoanDueAfterStatement = null;
            CloseAllModalViews();
            sessionController?.InitializeSession(forceNewRun: true);
            hudSync?.SyncAll();
            CloseAllModalsAndRestoreExplore();
        }

        private void HandleQuitRequested()
        {
            outcomeModal?.Close();
            CloseAllModalsAndRestoreExplore();
#if UNITY_EDITOR
            Debug.Log("[HouseholdUiCoordinator] Quit requested in Editor Play Mode.");
#else
            Application.Quit();
#endif
        }
    }
}
