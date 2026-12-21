using System.Collections;
using SISS.UI.HUD;
using StockSim.Core.Household;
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
        [SerializeField] private HomeModalView homeModal;
        [SerializeField] private ShopModalView shopModal;
        [SerializeField] private MorningStatementModalView morningStatementModal;
        [SerializeField] private FamilyDialogueModalView familyDialogueModal;
        [SerializeField] private OutcomeModalView outcomeModal;

        [Header("Screen Transition")]
        [SerializeField] private CanvasGroup sleepFadeOverlay;
        [SerializeField] private float fadeDurationSeconds = 0.16f;

        private bool _isSleepingTransition;
        private bool _suppressNextRolloverStatement;
        private RunSummarySnapshot _pendingOutcomeAfterStatement;
        private bool _isSubscribed;

        public SleepModalView SleepModal => sleepModal;
        public HomeModalView HomeModal => homeModal;
        public ShopModalView ShopModal => shopModal;
        public MorningStatementModalView MorningStatementModal => morningStatementModal;
        public FamilyDialogueModalView FamilyDialogueModal => familyDialogueModal;
        public OutcomeModalView OutcomeModal => outcomeModal;

        public bool IsAnyModalOpen =>
            (sleepModal != null && sleepModal.IsOpen) ||
            (homeModal != null && homeModal.IsOpen) ||
            (shopModal != null && shopModal.IsOpen) ||
            (morningStatementModal != null && morningStatementModal.IsOpen) ||
            (familyDialogueModal != null && familyDialogueModal.IsOpen) ||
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

            InitializeModals();
            Subscribe();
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

            if (!CanUseAfterHoursShortcuts() || Keyboard.current == null)
            {
                return;
            }

            if (Keyboard.current.hKey.wasPressedThisFrame)
            {
                hudController?.SetActiveNavTab(HudNavTab.Home);
                OpenHomeModal();
            }
            else if (Keyboard.current.bKey.wasPressedThisFrame)
            {
                hudController?.SetActiveNavTab(HudNavTab.Shop);
                OpenShopModal();
            }
            else if (Keyboard.current.lKey.wasPressedThisFrame)
            {
                hudController?.SetActiveNavTab(HudNavTab.Sleep);
                OpenSleepModal();
            }
        }

        private bool CanUseAfterHoursShortcuts()
        {
            if (_isSleepingTransition) return false;
            if (sessionController == null || !sessionController.IsInitialized) return false;
            if (!sessionController.AreAfterHoursActionsAvailable) return false;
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
            homeModal?.Initialize(sessionController, CloseAllModalsAndRestoreExplore);
            shopModal?.Initialize(sessionController, CloseAllModalsAndRestoreExplore);
            morningStatementModal?.Initialize(sessionController, HandleMorningStatementContinue);
            familyDialogueModal?.Initialize(sessionController, CloseAllModalsAndRestoreExplore);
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
            }

            if (interactionCoordinator != null)
            {
                interactionCoordinator.OnTradingModeChanged -= HandleTradingModeChanged;
            }

            _isSubscribed = false;
        }

        public void OpenHomeModal()
        {
            if (!CanOpenAfterHoursHudModal()) return;
            PrepareForModal(dismissible: true);
            homeModal?.Open();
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
            if (sessionController == null || !sessionController.IsInitialized) return false;
            if (interactionCoordinator != null && interactionCoordinator.IsInTradingMode) return false;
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
            homeModal?.Close();
            shopModal?.Close();
            morningStatementModal?.Close();
            familyDialogueModal?.Close();
            outcomeModal?.Close();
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
            RunSummarySnapshot outcomeSnap = (summary.RunOutcome != RunOutcomeState.Active)
                ? sessionController.GetRunSummary()
                : null;

            if (showStatement && morningStatementModal != null)
            {
                _pendingOutcomeAfterStatement = outcomeSnap;
                PrepareForModal(dismissible: true);
                morningStatementModal.Open(summary);
            }
            else if (outcomeSnap != null && outcomeModal != null)
            {
                _pendingOutcomeAfterStatement = null;
                OpenOutcomeModal(outcomeSnap);
            }
            else
            {
                _pendingOutcomeAfterStatement = null;
                CloseAllModalsAndRestoreExplore();
            }
        }

        private void HandleMorningStatementContinue()
        {
            morningStatementModal?.Close();
            if (_pendingOutcomeAfterStatement != null && outcomeModal != null)
            {
                RunSummarySnapshot snap = _pendingOutcomeAfterStatement;
                _pendingOutcomeAfterStatement = null;
                OpenOutcomeModal(snap);
            }
            else
            {
                CloseAllModalsAndRestoreExplore();
            }
        }

        private void HandleRunOutcomeChanged(RunSummarySnapshot summary)
        {
            if (summary == null || summary.Outcome == RunOutcomeState.Active) return;

            // If a morning statement is currently open for this same wake-up, queue outcome right after Continue.
            if (_isSleepingTransition || (morningStatementModal != null && morningStatementModal.IsOpen))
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
            _pendingOutcomeAfterStatement = null;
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
