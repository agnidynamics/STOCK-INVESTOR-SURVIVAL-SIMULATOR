using System.Collections.Generic;
using StockSim.Runtime.Session;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StockSim.Runtime.Workstation.Cursor
{
    /// <summary>
    /// SDD v1.2 §10.5 virtual monitor cursor confined strictly to the World Space InvestorProMonitorUI canvas.
    /// Reads raw mouse deltas while the hardware cursor stays locked and hidden, and routes hover, click,
    /// drag, scroll-wheel, and TMP_InputField focus events through the monitor's GraphicRaycaster.
    /// Runs after EventSystem (-1000) so InputSystemUIInputModule cannot clear our selection while locked.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public sealed class MonitorCursorController : MonoBehaviour
    {
        [Header("Monitor References")]
        [SerializeField] private Canvas monitorCanvas;
        [SerializeField] private GraphicRaycaster graphicRaycaster;
        [SerializeField] private RectTransform cursorRect;
        [SerializeField] private MarketSessionController sessionController;
        [SerializeField] private Camera renderCamera;

        [Header("Cursor Tuning")]
        [SerializeField] private float baseSensitivity = 1.6f;
        [SerializeField] private float scrollWheelMultiplier = 1.5f;

        private readonly List<RaycastResult> _raycastResults = new List<RaycastResult>(16);
        private readonly List<GameObject> _hoveredHierarchy = new List<GameObject>(16);
        private readonly List<GameObject> _newHoverHierarchy = new List<GameObject>(16);

        private RectTransform _canvasRect;
        private PointerEventData _pointerData;
        private GameObject _currentHover;
        private Vector2 _cursorPos;
        private Vector2 _lastScreenPos;
        private bool _isActive;

        public bool IsActive => _isActive;
        public Vector2 CanvasPosition => _cursorPos;
        public GameObject CurrentHoveredObject => _currentHover;
        public RectTransform CursorRect => cursorRect;

        public bool IsTextInputFocused
        {
            get
            {
                EventSystem es = EventSystem.current;
                if (es == null || es.currentSelectedGameObject == null)
                {
                    return false;
                }

                GameObject selected = es.currentSelectedGameObject;
                TMP_InputField inputField = selected.GetComponent<TMP_InputField>()
                    ?? selected.GetComponentInParent<TMP_InputField>();
                return inputField != null && inputField.isFocused;
            }
        }

        private void Awake()
        {
            ResolveReferences();
            EnforceNonBlockingCursorGraphic();
            if (cursorRect != null && !_isActive)
            {
                cursorRect.gameObject.SetActive(false);
            }
        }

        private void OnDisable()
        {
            if (_isActive)
            {
                Deactivate();
            }
        }

        public void Activate(Camera cam = null)
        {
            ResolveReferences();

            if (cam != null)
            {
                renderCamera = cam;
            }
            else if (renderCamera == null)
            {
                renderCamera = monitorCanvas != null && monitorCanvas.worldCamera != null
                    ? monitorCanvas.worldCamera
                    : Camera.main;
            }

            if (monitorCanvas != null && renderCamera != null)
            {
                monitorCanvas.worldCamera = renderCamera;
            }

            if (sessionController == null)
            {
                sessionController = FindAnyObjectByType<MarketSessionController>();
            }

            _isActive = true;

            Vector2 size = GetCanvasSize();
            _cursorPos = size * 0.5f;

            if (cursorRect != null)
            {
                EnforceNonBlockingCursorGraphic();
                cursorRect.anchorMin = Vector2.zero;
                cursorRect.anchorMax = Vector2.zero;
                cursorRect.pivot = new Vector2(0f, 1f);
                cursorRect.anchoredPosition = _cursorPos;
                cursorRect.gameObject.SetActive(true);
                cursorRect.SetAsLastSibling();
            }

            UnityEngine.Cursor.lockState = CursorLockMode.Locked;
            UnityEngine.Cursor.visible = false;

            EnsurePointerData();
            _lastScreenPos = ProjectCursorToScreenPosition();
            PerformRaycastAndHover(Vector2.zero);
        }

        public void Deactivate()
        {
            ClearHoverState();
            ClearPressAndDragState();
            ClearTextInputFocus();

            if (cursorRect != null)
            {
                cursorRect.gameObject.SetActive(false);
            }

            _isActive = false;
        }

        public void ClearTextInputFocus()
        {
            EventSystem es = EventSystem.current;
            if (es == null)
            {
                return;
            }

            GameObject selected = es.currentSelectedGameObject;
            if (selected != null)
            {
                TMP_InputField inputField = selected.GetComponent<TMP_InputField>()
                    ?? selected.GetComponentInParent<TMP_InputField>();
                if (inputField != null)
                {
                    inputField.DeactivateInputField(clearSelection: true);
                }
            }

            es.SetSelectedGameObject(null);
        }

        public void ApplyMouseDelta(Vector2 rawDelta)
        {
            if (!_isActive)
            {
                return;
            }

            float sensitivity = GetEffectiveSensitivity();
            SetCanvasPositionInternal(_cursorPos + rawDelta * sensitivity, rawDelta);
        }

        public void SetCanvasPosition(Vector2 canvasPos)
        {
            if (!_isActive)
            {
                return;
            }

            SetCanvasPositionInternal(canvasPos, canvasPos - _cursorPos);
        }

        public bool MoveCursorToTarget(RectTransform target)
        {
            if (!_isActive || target == null || _canvasRect == null)
            {
                return false;
            }

            Vector3 worldCenter = target.TransformPoint(target.rect.center);
            Vector3 localPos = _canvasRect.InverseTransformPoint(worldCenter);
            Rect rect = _canvasRect.rect;

            // Convert from RectTransform local space (pivot-centered) to bottom-left [0..width, 0..height].
            Vector2 canvasPos = new Vector2(localPos.x - rect.xMin, localPos.y - rect.yMin);
            SetCanvasPositionInternal(canvasPos, canvasPos - _cursorPos);
            return true;
        }

        public void SimulateLeftDown()
        {
            if (!_isActive)
            {
                return;
            }

            EnsurePointerData();
            RaycastResult topHit = PerformRaycastAndHover(Vector2.zero);
            HandleLeftButtonDown(topHit);
        }

        public void SimulateLeftUp()
        {
            if (!_isActive)
            {
                return;
            }

            EnsurePointerData();
            RaycastResult topHit = PerformRaycastAndHover(Vector2.zero);
            HandleLeftButtonUp(topHit);
        }

        public void SimulateLeftClick()
        {
            SimulateLeftDown();
            SimulateLeftUp();
        }

        public void SimulateScroll(float scrollDeltaY)
        {
            if (!_isActive || Mathf.Abs(scrollDeltaY) < 0.0001f)
            {
                return;
            }

            EnsurePointerData();
            RaycastResult topHit = PerformRaycastAndHover(Vector2.zero);
            DispatchScroll(topHit.gameObject, new Vector2(0f, scrollDeltaY));
        }

        private void Update()
        {
            if (!_isActive)
            {
                return;
            }

            if (UnityEngine.Cursor.lockState != CursorLockMode.Locked)
            {
                UnityEngine.Cursor.lockState = CursorLockMode.Locked;
            }
            if (UnityEngine.Cursor.visible)
            {
                UnityEngine.Cursor.visible = false;
            }

            Mouse mouse = Mouse.current;
            Vector2 delta = mouse != null ? mouse.delta.ReadValue() : Vector2.zero;
            float sensitivity = GetEffectiveSensitivity();

            Vector2 size = GetCanvasSize();
            _cursorPos.x = Mathf.Clamp(_cursorPos.x + delta.x * sensitivity, 0f, size.x);
            _cursorPos.y = Mathf.Clamp(_cursorPos.y + delta.y * sensitivity, 0f, size.y);

            if (cursorRect != null)
            {
                cursorRect.anchoredPosition = _cursorPos;
            }

            EnsurePointerData();
            RaycastResult topHit = PerformRaycastAndHover(delta);

            if (mouse != null)
            {
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    HandleLeftButtonDown(topHit);
                }

                if (mouse.leftButton.isPressed)
                {
                    HandleLeftButtonHeld();
                }

                if (mouse.leftButton.wasReleasedThisFrame)
                {
                    HandleLeftButtonUp(topHit);
                }

                Vector2 scrollRaw = mouse.scroll.ReadValue();
                if (scrollRaw.sqrMagnitude > 0.0001f)
                {
                    DispatchScroll(topHit.gameObject, NormalizeScrollDelta(scrollRaw));
                }
            }
        }

        private void LateUpdate()
        {
            if (!_isActive || cursorRect == null || cursorRect.parent == null)
            {
                return;
            }

            // Modals and toasts call SetAsLastSibling() when opening; keep virtual cursor strictly on top.
            int lastIndex = cursorRect.parent.childCount - 1;
            if (cursorRect.GetSiblingIndex() != lastIndex)
            {
                cursorRect.SetAsLastSibling();
            }
        }

        private void SetCanvasPositionInternal(Vector2 canvasPos, Vector2 delta)
        {
            Vector2 size = GetCanvasSize();
            _cursorPos.x = Mathf.Clamp(canvasPos.x, 0f, size.x);
            _cursorPos.y = Mathf.Clamp(canvasPos.y, 0f, size.y);

            if (cursorRect != null)
            {
                cursorRect.anchoredPosition = _cursorPos;
            }

            EnsurePointerData();
            PerformRaycastAndHover(delta);
        }

        private RaycastResult PerformRaycastAndHover(Vector2 rawDelta)
        {
            Vector2 screenPos = ProjectCursorToScreenPosition();
            _pointerData.position = screenPos;
            _pointerData.delta = screenPos - _lastScreenPos;
            if (_pointerData.delta.sqrMagnitude < 0.0001f && rawDelta.sqrMagnitude > 0.0001f)
            {
                _pointerData.delta = rawDelta;
            }
            _lastScreenPos = screenPos;

            _raycastResults.Clear();
            if (graphicRaycaster != null)
            {
                graphicRaycaster.Raycast(_pointerData, _raycastResults);
            }

            RaycastResult topHit = _raycastResults.Count > 0 ? _raycastResults[0] : default;
            _pointerData.pointerCurrentRaycast = topHit;

            UpdateHoverHierarchy(topHit.gameObject);
            return topHit;
        }

        private void UpdateHoverHierarchy(GameObject hitGo)
        {
            if (hitGo == _currentHover)
            {
                return;
            }

            _newHoverHierarchy.Clear();
            Transform t = hitGo != null ? hitGo.transform : null;
            while (t != null)
            {
                _newHoverHierarchy.Add(t.gameObject);
                t = t.parent;
            }

            // Exit objects that are no longer under the virtual cursor.
            for (int i = 0; i < _hoveredHierarchy.Count; i++)
            {
                GameObject prev = _hoveredHierarchy[i];
                if (prev != null && !_newHoverHierarchy.Contains(prev))
                {
                    ExecuteEvents.Execute(prev, _pointerData, ExecuteEvents.pointerExitHandler);
                }
            }

            // Enter new objects that were not previously hovered.
            for (int i = 0; i < _newHoverHierarchy.Count; i++)
            {
                GameObject next = _newHoverHierarchy[i];
                if (next != null && !_hoveredHierarchy.Contains(next))
                {
                    ExecuteEvents.Execute(next, _pointerData, ExecuteEvents.pointerEnterHandler);
                }
            }

            _hoveredHierarchy.Clear();
            _hoveredHierarchy.AddRange(_newHoverHierarchy);
            _currentHover = hitGo;
            _pointerData.pointerEnter = hitGo;
        }

        private void ClearHoverState()
        {
            if (_pointerData != null)
            {
                for (int i = 0; i < _hoveredHierarchy.Count; i++)
                {
                    GameObject prev = _hoveredHierarchy[i];
                    if (prev != null)
                    {
                        ExecuteEvents.Execute(prev, _pointerData, ExecuteEvents.pointerExitHandler);
                    }
                }
                _pointerData.pointerEnter = null;
            }

            _hoveredHierarchy.Clear();
            _newHoverHierarchy.Clear();
            _currentHover = null;
        }

        private void HandleLeftButtonDown(RaycastResult topHit)
        {
            GameObject hitGo = topHit.gameObject;

            _pointerData.eligibleForClick = true;
            _pointerData.button = PointerEventData.InputButton.Left;
            _pointerData.pressPosition = _pointerData.position;
            _pointerData.pointerPressRaycast = topHit;
            _pointerData.dragging = false;
            _pointerData.useDragThreshold = true;
            _pointerData.rawPointerPress = hitGo;

            GameObject pressed = null;
            GameObject dragTarget = null;
            GameObject selectTarget = null;

            if (hitGo != null)
            {
                pressed = ExecuteEvents.ExecuteHierarchy(hitGo, _pointerData, ExecuteEvents.pointerDownHandler);
                if (pressed == null)
                {
                    pressed = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hitGo);
                }

                dragTarget = ExecuteEvents.GetEventHandler<IDragHandler>(hitGo);
                if (dragTarget != null)
                {
                    ExecuteEvents.Execute(dragTarget, _pointerData, ExecuteEvents.initializePotentialDrag);
                }

                selectTarget = ExecuteEvents.GetEventHandler<ISelectHandler>(hitGo);
            }

            _pointerData.pointerPress = pressed;
            _pointerData.pointerDrag = dragTarget;

            EventSystem es = EventSystem.current;
            if (es != null)
            {
                if (selectTarget != null)
                {
                    es.SetSelectedGameObject(selectTarget, _pointerData);
                    TMP_InputField inputField = selectTarget.GetComponent<TMP_InputField>()
                        ?? selectTarget.GetComponentInParent<TMP_InputField>();
                    if (inputField != null)
                    {
                        inputField.ActivateInputField();
                    }
                }
                else
                {
                    ClearTextInputFocus();
                }
            }
        }

        private void HandleLeftButtonHeld()
        {
            if (_pointerData.pointerDrag == null)
            {
                return;
            }

            if (!_pointerData.dragging)
            {
                Vector2 move = _pointerData.position - _pointerData.pressPosition;
                if (move.sqrMagnitude > 25f)
                {
                    _pointerData.dragging = true;
                    ExecuteEvents.Execute(_pointerData.pointerDrag, _pointerData, ExecuteEvents.beginDragHandler);
                    if (_pointerData.pointerPress != null && _pointerData.pointerDrag != _pointerData.pointerPress)
                    {
                        _pointerData.eligibleForClick = false;
                    }
                }
            }

            if (_pointerData.dragging)
            {
                ExecuteEvents.Execute(_pointerData.pointerDrag, _pointerData, ExecuteEvents.dragHandler);
            }
        }

        private void HandleLeftButtonUp(RaycastResult topHit)
        {
            GameObject hitGo = topHit.gameObject;

            if (_pointerData.pointerPress != null)
            {
                ExecuteEvents.Execute(_pointerData.pointerPress, _pointerData, ExecuteEvents.pointerUpHandler);
            }

            GameObject clickTarget = hitGo != null
                ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(hitGo)
                : null;

            if (_pointerData.eligibleForClick && _pointerData.pointerPress != null && clickTarget == _pointerData.pointerPress)
            {
                ExecuteEvents.Execute(_pointerData.pointerPress, _pointerData, ExecuteEvents.pointerClickHandler);
            }

            if (_pointerData.dragging && _pointerData.pointerDrag != null)
            {
                ExecuteEvents.Execute(_pointerData.pointerDrag, _pointerData, ExecuteEvents.endDragHandler);
            }

            ClearPressAndDragState();
        }

        private void ClearPressAndDragState()
        {
            if (_pointerData == null)
            {
                return;
            }

            _pointerData.eligibleForClick = false;
            _pointerData.pointerPress = null;
            _pointerData.rawPointerPress = null;
            _pointerData.pointerDrag = null;
            _pointerData.dragging = false;
        }

        private void DispatchScroll(GameObject hitGo, Vector2 scrollDelta)
        {
            if (hitGo == null)
            {
                return;
            }

            GameObject scrollTarget = ExecuteEvents.GetEventHandler<IScrollHandler>(hitGo);
            if (scrollTarget == null)
            {
                return;
            }

            _pointerData.scrollDelta = scrollDelta * scrollWheelMultiplier;
            ExecuteEvents.Execute(scrollTarget, _pointerData, ExecuteEvents.scrollHandler);
            _pointerData.scrollDelta = Vector2.zero;
        }

        private static Vector2 NormalizeScrollDelta(Vector2 rawScroll)
        {
            // On Windows, Input System reports ±120 per wheel detent; normalize to line units.
            float x = Mathf.Abs(rawScroll.x) >= 20f ? rawScroll.x / 120f : rawScroll.x;
            float y = Mathf.Abs(rawScroll.y) >= 20f ? rawScroll.y / 120f : rawScroll.y;
            return new Vector2(x, y);
        }

        private Vector2 ProjectCursorToScreenPosition()
        {
            Camera cam = renderCamera != null
                ? renderCamera
                : (monitorCanvas != null && monitorCanvas.worldCamera != null ? monitorCanvas.worldCamera : Camera.main);

            if (cursorRect == null || cam == null)
            {
                return _cursorPos;
            }

            Vector3 screenPos3 = cam.WorldToScreenPoint(cursorRect.position);
            return new Vector2(screenPos3.x, screenPos3.y);
        }

        private float GetEffectiveSensitivity()
        {
            float configMultiplier = 1f;
            if (sessionController != null && sessionController.IsInitialized)
            {
                configMultiplier = (float)sessionController.Session.Settings.CursorSensitivity;
            }
            return Mathf.Max(0.1f, baseSensitivity * configMultiplier);
        }

        private Vector2 GetCanvasSize()
        {
            if (_canvasRect == null)
            {
                ResolveReferences();
            }

            if (_canvasRect != null && _canvasRect.rect.width > 1f && _canvasRect.rect.height > 1f)
            {
                return _canvasRect.rect.size;
            }

            return new Vector2(1920f, 1080f);
        }

        private void EnsurePointerData()
        {
            if (_pointerData == null)
            {
                _pointerData = new PointerEventData(EventSystem.current)
                {
                    pointerId = -100
                };
            }
        }

        private void ResolveReferences()
        {
            if (monitorCanvas == null)
            {
                monitorCanvas = GetComponent<Canvas>();
            }
            if (_canvasRect == null && monitorCanvas != null)
            {
                _canvasRect = monitorCanvas.GetComponent<RectTransform>();
            }
            if (graphicRaycaster == null)
            {
                graphicRaycaster = GetComponent<GraphicRaycaster>();
            }
            if (cursorRect == null)
            {
                Transform child = transform.Find("VirtualCursor");
                if (child != null)
                {
                    cursorRect = child.GetComponent<RectTransform>();
                }
            }
        }

        private void EnforceNonBlockingCursorGraphic()
        {
            if (cursorRect == null)
            {
                return;
            }

            Graphic[] graphics = cursorRect.GetComponentsInChildren<Graphic>(includeInactive: true);
            for (int i = 0; i < graphics.Length; i++)
            {
                graphics[i].raycastTarget = false;
            }
        }
    }
}
