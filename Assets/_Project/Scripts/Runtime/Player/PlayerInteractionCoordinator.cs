using System;
using System.Collections.Generic;
using StockSim.Runtime.Workstation.Views;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StockSim.Runtime.Player
{
    /// <summary>
    /// Detects nearby interactables, shows a non-intrusive "Press E" proximity hint while walking,
    /// opens the bottom option buttons on E press, and coordinates Explore / Trading / Modal transitions.
    /// </summary>
    public sealed class PlayerInteractionCoordinator : MonoBehaviour
    {
        [SerializeField] private PlayerFpsController fpsController;
        [SerializeField] private MonoBehaviour optionsBarBehaviour;
        [SerializeField] private MonoBehaviour upgradePanelBehaviour;
        [SerializeField] private InvestorProMonitorController monitorController;
        [SerializeField] private GameObject tradingModeOverlay;
        [SerializeField] private UnityEngine.UI.Button exitTradingButton;
        [SerializeField] private float scanInterval = 0.08f;

        private readonly List<IProximityInteractable> _registered = new List<IProximityInteractable>();
        private IProximityInteractable _nearbyInteractable;
        private IProximityInteractable _activeInteractable;
        private float _nextScanTime;
        private bool _inTradingMode;
        private bool _inModalPanel;
        private Action _onModalEscape;

        public event Action<string> OnHintShown;
        public event Action OnHintHidden;
        public event Action<IProximityInteractable, IReadOnlyList<InteractionOption>> OnOptionsShown;
        public event Action OnOptionsHidden;
        public event Action<bool> OnTradingModeChanged;

        public bool IsInTradingMode => _inTradingMode;
        public bool IsInModalPanel => _inModalPanel;
        public bool IsInteractionMenuOpen => _activeInteractable != null;
        public IProximityInteractable NearbyInteractable => _nearbyInteractable;
        public PlayerFpsController FpsController => fpsController;
        public MonoBehaviour UpgradePanelBehaviour => upgradePanelBehaviour;
        public InvestorProMonitorController MonitorController => monitorController;

        private void Awake()
        {
            if (exitTradingButton != null)
            {
                exitTradingButton.onClick.AddListener(ExitTradingMode);
            }

            if (tradingModeOverlay != null)
            {
                tradingModeOverlay.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (exitTradingButton != null)
            {
                exitTradingButton.onClick.RemoveListener(ExitTradingMode);
            }
            UnbindMonitorController();
        }

        private void Start()
        {
            BindMonitorController();
            RefreshRegistry();
        }

        private void BindMonitorController()
        {
            if (monitorController == null)
            {
                monitorController = FindAnyObjectByType<InvestorProMonitorController>();
            }
            if (monitorController != null)
            {
                monitorController.OnExitDeskRequested -= HandleMonitorExitDeskRequested;
                monitorController.OnExitDeskRequested += HandleMonitorExitDeskRequested;
            }
        }

        private void UnbindMonitorController()
        {
            if (monitorController != null)
            {
                monitorController.OnExitDeskRequested -= HandleMonitorExitDeskRequested;
            }
        }

        private void HandleMonitorExitDeskRequested()
        {
            ExitTradingMode();
        }

        private void Update()
        {
            if (_inTradingMode)
            {
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    HandleTradingModeEscape();
                }
                return;
            }

            if (_inModalPanel)
            {
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    if (_onModalEscape != null)
                    {
                        _onModalEscape.Invoke();
                    }
                    else
                    {
                        NotifyModalClosed();
                    }
                }
                return;
            }

            if (_activeInteractable != null)
            {
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    DismissCurrentOptions();
                }
                return;
            }

            if (Time.unscaledTime >= _nextScanTime)
            {
                _nextScanTime = Time.unscaledTime + scanInterval;
                EvaluateProximity();
            }

            if (_nearbyInteractable != null && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                OpenActiveInteraction();
            }
        }

        public void RefreshRegistry()
        {
            _registered.Clear();
            var behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude);
            foreach (var b in behaviours)
            {
                if (b is IProximityInteractable interactable)
                {
                    _registered.Add(interactable);
                }
            }
        }

        public void RegisterInteractable(IProximityInteractable interactable)
        {
            if (interactable != null && !_registered.Contains(interactable))
            {
                _registered.Add(interactable);
            }
        }

        public void OpenActiveInteraction()
        {
            if (_nearbyInteractable == null || _inTradingMode || _inModalPanel)
            {
                return;
            }

            if (_nearbyInteractable is IDirectProximityInteractable direct)
            {
                direct.ExecuteDirect(this);
                return;
            }

            _activeInteractable = _nearbyInteractable;
            OnHintHidden?.Invoke();

            if (fpsController != null)
            {
                fpsController.SetExploreActive(false);
            }

            OnOptionsShown?.Invoke(_activeInteractable, _activeInteractable.GetInteractionOptions());
        }

        public void SelectOption(string optionId)
        {
            if (_activeInteractable == null)
            {
                return;
            }

            _activeInteractable.ExecuteOption(optionId, this);
        }

        public void DismissCurrentOptions()
        {
            _activeInteractable = null;
            OnOptionsHidden?.Invoke();

            if (!_inTradingMode && !_inModalPanel && fpsController != null)
            {
                fpsController.SetExploreActive(true);
            }

            if (!_inTradingMode && !_inModalPanel && _nearbyInteractable != null)
            {
                OnHintShown?.Invoke(_nearbyInteractable.ProximityHintText);
            }
        }

        public void HandleTradingModeEscape()
        {
            if (!_inTradingMode)
            {
                return;
            }

            if (monitorController != null && monitorController.CursorController != null && monitorController.CursorController.IsTextInputFocused)
            {
                monitorController.CursorController.ClearTextInputFocus();
                return;
            }

            if (monitorController != null && monitorController.TryCloseTopModal())
            {
                return;
            }

            ExitTradingMode();
        }

        public void EnterTradingMode(Transform monitorCameraAnchor)
        {
            _inModalPanel = false;
            if (upgradePanelBehaviour != null && upgradePanelBehaviour.gameObject.activeSelf)
            {
                upgradePanelBehaviour.SendMessage("ClosePanel", SendMessageOptions.DontRequireReceiver);
            }

            BindMonitorController();

            _inTradingMode = true;
            _activeInteractable = null;
            OnHintHidden?.Invoke();
            OnOptionsHidden?.Invoke();

            Camera activeCam = fpsController != null && fpsController.PlayerCamera != null
                ? fpsController.PlayerCamera
                : Camera.main;

            if (fpsController != null)
            {
                // Keep OS cursor locked & hidden while driving the virtual monitor cursor.
                fpsController.SetExploreActive(false, overrideCursorLocked: true);
                if (monitorCameraAnchor != null)
                {
                    fpsController.BlendCameraToTarget(monitorCameraAnchor, 0.45f);
                }
            }

            if (tradingModeOverlay != null)
            {
                tradingModeOverlay.SetActive(monitorController == null);
            }

            monitorController?.SetTradingModeActive(true, activeCam);
            OnTradingModeChanged?.Invoke(true);
        }

        public void ExitTradingMode()
        {
            if (!_inTradingMode)
            {
                return;
            }

            monitorController?.SetTradingModeActive(false);

            _inTradingMode = false;
            if (tradingModeOverlay != null)
            {
                tradingModeOverlay.SetActive(false);
            }

            if (fpsController != null)
            {
                fpsController.ReturnCameraToHead(0.38f);
                fpsController.SetExploreActive(true);
            }

            if (_nearbyInteractable != null)
            {
                OnHintShown?.Invoke(_nearbyInteractable.ProximityHintText);
            }

            OnTradingModeChanged?.Invoke(false);
        }

        /// <summary>
        /// Safely exits Trading Mode (e.g. Daughter &lt;55% interruption per SDD v1.3 §§6.2, 7.2).
        /// Cancels any unconfirmed TradeModal with zero cash/holding mutation, clears input focus,
        /// disables the virtual cursor, and returns camera control without trapping cursor lock state.
        /// </summary>
        public void ForceExitTradingMode(string reason, bool keepCursorUnlocked = true)
        {
            if (!_inTradingMode)
            {
                if (_activeInteractable != null)
                {
                    _activeInteractable = null;
                    OnOptionsHidden?.Invoke();
                }
                if (keepCursorUnlocked && fpsController != null)
                {
                    fpsController.SetExploreActive(false, overrideCursorLocked: false);
                }
                return;
            }

            monitorController?.ForceExitTradingMode(reason);

            _inTradingMode = false;
            _activeInteractable = null;
            OnHintHidden?.Invoke();
            OnOptionsHidden?.Invoke();

            if (tradingModeOverlay != null)
            {
                tradingModeOverlay.SetActive(false);
            }

            if (fpsController != null)
            {
                fpsController.ReturnCameraToHead(0.28f);
                fpsController.SetExploreActive(false, overrideCursorLocked: !keepCursorUnlocked);
            }

            OnTradingModeChanged?.Invoke(false);
        }

        public void NotifyModalOpened(Action onEscapeClose = null)
        {
            _inModalPanel = true;
            _onModalEscape = onEscapeClose;
            _activeInteractable = null;
            OnHintHidden?.Invoke();
            OnOptionsHidden?.Invoke();

            if (fpsController != null)
            {
                fpsController.SetExploreActive(false);
            }
        }

        public void NotifyModalClosed()
        {
            _inModalPanel = false;
            _onModalEscape = null;
            if (upgradePanelBehaviour != null && upgradePanelBehaviour.gameObject.activeSelf)
            {
                upgradePanelBehaviour.SendMessage("ClosePanel", SendMessageOptions.DontRequireReceiver);
            }

            if (!_inTradingMode && fpsController != null)
            {
                fpsController.SetExploreActive(true);
            }

            if (!_inTradingMode && _nearbyInteractable != null)
            {
                OnHintShown?.Invoke(_nearbyInteractable.ProximityHintText);
            }
        }

        private void EvaluateProximity()
        {
            Vector3 playerPos = transform.position;
            IProximityInteractable closest = null;
            float closestDist = float.MaxValue;

            for (int i = 0; i < _registered.Count; i++)
            {
                var candidate = _registered[i];
                if (candidate == null || candidate.InteractionOrigin == null)
                {
                    continue;
                }

                float dist = Vector3.Distance(playerPos, candidate.InteractionOrigin.position);
                if (dist <= candidate.InteractionRadius && dist < closestDist)
                {
                    closest = candidate;
                    closestDist = dist;
                }
            }

            if (closest == _nearbyInteractable)
            {
                return;
            }

            _nearbyInteractable = closest;

            if (_nearbyInteractable != null)
            {
                OnHintShown?.Invoke(_nearbyInteractable.ProximityHintText);
            }
            else
            {
                OnHintHidden?.Invoke();
            }
        }
    }
}
