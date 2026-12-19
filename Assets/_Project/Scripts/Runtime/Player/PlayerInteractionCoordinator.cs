using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StockSim.Runtime.Player
{
    /// <summary>
    /// Detects nearby interactables, displays bottom contextual option buttons with a Close button,
    /// and coordinates transitions between Explore Mode, Trading Mode, and Upgrade UI.
    /// </summary>
    public sealed class PlayerInteractionCoordinator : MonoBehaviour
    {
        [SerializeField] private PlayerFpsController fpsController;
        [SerializeField] private MonoBehaviour optionsBarBehaviour;
        [SerializeField] private MonoBehaviour upgradePanelBehaviour;
        [SerializeField] private GameObject tradingModeOverlay;
        [SerializeField] private UnityEngine.UI.Button exitTradingButton;
        [SerializeField] private float scanInterval = 0.08f;
        [SerializeField] private float exitHysteresis = 0.45f;

        private readonly List<IProximityInteractable> _registered = new List<IProximityInteractable>();
        private IProximityInteractable _activeInteractable;
        private IProximityInteractable _dismissedInteractable;
        private float _nextScanTime;
        private bool _inTradingMode;
        private bool _inModalPanel;

        public event Action<IProximityInteractable, IReadOnlyList<InteractionOption>> OnOptionsShown;
        public event Action OnOptionsHidden;
        public event Action<bool> OnTradingModeChanged;

        public bool IsInTradingMode => _inTradingMode;
        public PlayerFpsController FpsController => fpsController;
        public MonoBehaviour UpgradePanelBehaviour => upgradePanelBehaviour;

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
        }

        private void Start()
        {
            RefreshRegistry();
        }

        private void Update()
        {
            if (_inTradingMode)
            {
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    ExitTradingMode();
                }
                return;
            }

            if (_inModalPanel)
            {
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    NotifyModalClosed();
                }
                return;
            }

            if (_activeInteractable != null && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                DismissCurrentOptions();
                return;
            }

            // Allow [E] to re-open options if player previously closed while standing near target
            if (_activeInteractable == null && _dismissedInteractable != null &&
                Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                float dist = Vector3.Distance(transform.position, _dismissedInteractable.InteractionOrigin.position);
                if (dist <= _dismissedInteractable.InteractionRadius)
                {
                    _dismissedInteractable = null;
                }
            }

            if (Time.unscaledTime >= _nextScanTime)
            {
                _nextScanTime = Time.unscaledTime + scanInterval;
                EvaluateProximity();
            }
        }

        public void RefreshRegistry()
        {
            _registered.Clear();
            var behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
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
            if (_activeInteractable != null)
            {
                _dismissedInteractable = _activeInteractable;
                _activeInteractable = null;
            }

            OnOptionsHidden?.Invoke();

            if (!_inTradingMode && !_inModalPanel && fpsController != null)
            {
                fpsController.SetExploreActive(true);
            }
        }

        public void EnterTradingMode(Transform monitorCameraAnchor)
        {
            _inModalPanel = false;
            if (upgradePanelBehaviour != null && upgradePanelBehaviour.gameObject.activeSelf)
            {
                upgradePanelBehaviour.SendMessage("ClosePanel", SendMessageOptions.DontRequireReceiver);
            }

            _inTradingMode = true;
            _dismissedInteractable = _activeInteractable;
            _activeInteractable = null;
            OnOptionsHidden?.Invoke();

            if (fpsController != null)
            {
                fpsController.SetExploreActive(false);
                if (monitorCameraAnchor != null)
                {
                    fpsController.BlendCameraToTarget(monitorCameraAnchor, 0.48f);
                }
            }

            if (tradingModeOverlay != null)
            {
                tradingModeOverlay.SetActive(true);
            }

            OnTradingModeChanged?.Invoke(true);
        }

        public void ExitTradingMode()
        {
            if (!_inTradingMode)
            {
                return;
            }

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

            OnTradingModeChanged?.Invoke(false);
        }

        public void NotifyModalOpened()
        {
            _inModalPanel = true;
            _dismissedInteractable = _activeInteractable;
            _activeInteractable = null;
            OnOptionsHidden?.Invoke();

            if (fpsController != null)
            {
                fpsController.SetExploreActive(false);
            }
        }

        public void NotifyModalClosed()
        {
            _inModalPanel = false;
            if (upgradePanelBehaviour != null && upgradePanelBehaviour.gameObject.activeSelf)
            {
                upgradePanelBehaviour.SendMessage("ClosePanel", SendMessageOptions.DontRequireReceiver);
            }

            if (!_inTradingMode && fpsController != null)
            {
                fpsController.SetExploreActive(true);
            }
        }

        private void EvaluateProximity()
        {
            Vector3 playerPos = transform.position;

            if (_dismissedInteractable != null)
            {
                float dismissedDist = Vector3.Distance(playerPos, _dismissedInteractable.InteractionOrigin.position);
                if (dismissedDist > _dismissedInteractable.InteractionRadius + exitHysteresis)
                {
                    _dismissedInteractable = null;
                }
            }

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

            if (closest == _dismissedInteractable)
            {
                closest = null;
            }

            if (closest == _activeInteractable)
            {
                return;
            }

            _activeInteractable = closest;

            if (_activeInteractable != null)
            {
                var options = _activeInteractable.GetInteractionOptions();
                if (fpsController != null)
                {
                    fpsController.SetExploreActive(false);
                }
                OnOptionsShown?.Invoke(_activeInteractable, options);
            }
            else
            {
                OnOptionsHidden?.Invoke();
                if (fpsController != null)
                {
                    fpsController.SetExploreActive(true);
                }
            }
        }
    }
}
