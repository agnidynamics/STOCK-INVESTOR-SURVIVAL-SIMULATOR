using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StockSim.Runtime.Player
{
    /// <summary>
    /// Lightweight indoor first-person controller built on CharacterController and the Unity Input System.
    /// Supports clean explore/UI mode toggling and smooth camera blending to the workstation monitor.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerFpsController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform cameraHeadPivot;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private InputActionAsset inputActions;

        [Header("Movement")]
        [SerializeField] private float walkSpeed = 3.2f;
        [SerializeField] private float sprintSpeed = 4.6f;
        [SerializeField] private float gravity = -15f;

        [Header("Look")]
        [SerializeField] private float lookSensitivity = 0.14f;
        [SerializeField] private float minPitch = -78f;
        [SerializeField] private float maxPitch = 78f;

        private CharacterController _characterController;
        private InputAction _moveAction;
        private InputAction _lookAction;
        private InputAction _sprintAction;

        private float _yaw;
        private float _pitch;
        private float _verticalVelocity;
        private bool _exploreActive = true;
        private bool _cameraDetached;
        private Coroutine _cameraBlendRoutine;

        public bool IsExploreActive => _exploreActive;
        public Camera PlayerCamera => playerCamera;

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
            if (playerCamera == null)
            {
                playerCamera = Camera.main;
            }

            _yaw = transform.eulerAngles.y;
            if (cameraHeadPivot != null)
            {
                float x = cameraHeadPivot.localEulerAngles.x;
                _pitch = x > 180f ? x - 360f : x;
            }

            BindInputActions();
            ApplyCursorState(true);
        }

        private void OnEnable()
        {
            _moveAction?.Enable();
            _lookAction?.Enable();
            _sprintAction?.Enable();
        }

        private void OnDisable()
        {
            _moveAction?.Disable();
            _lookAction?.Disable();
            _sprintAction?.Disable();
        }

        private void Update()
        {
            if (!_exploreActive || _cameraDetached)
            {
                return;
            }

            HandleLook();
            HandleMove();
        }

        public void SetExploreActive(bool active, bool? overrideCursorLocked = null)
        {
            _exploreActive = active;
            ApplyCursorState(overrideCursorLocked ?? active);
        }

        public void BlendCameraToTarget(Transform target, float duration = 0.45f)
        {
            if (playerCamera == null || target == null)
            {
                return;
            }

            _cameraDetached = true;
            playerCamera.transform.SetParent(null, true);
            if (_cameraBlendRoutine != null)
            {
                StopCoroutine(_cameraBlendRoutine);
            }
            _cameraBlendRoutine = StartCoroutine(BlendCameraRoutine(target.position, target.rotation, duration));
        }

        public void ReturnCameraToHead(float duration = 0.38f)
        {
            if (playerCamera == null || cameraHeadPivot == null)
            {
                _cameraDetached = false;
                return;
            }

            if (_cameraBlendRoutine != null)
            {
                StopCoroutine(_cameraBlendRoutine);
            }
            _cameraBlendRoutine = StartCoroutine(ReturnCameraRoutine(duration));
        }

        public void SetCameraCutscenePose(Vector3 worldPos, Quaternion worldRot)
        {
            if (playerCamera == null) return;
            if (_cameraBlendRoutine != null)
            {
                StopCoroutine(_cameraBlendRoutine);
                _cameraBlendRoutine = null;
            }
            _cameraDetached = true;
            playerCamera.transform.SetParent(null, true);
            playerCamera.transform.SetPositionAndRotation(worldPos, worldRot);
        }

        public void EndCameraCutsceneImmediate()
        {
            if (_cameraBlendRoutine != null)
            {
                StopCoroutine(_cameraBlendRoutine);
                _cameraBlendRoutine = null;
            }
            if (playerCamera != null && cameraHeadPivot != null)
            {
                playerCamera.transform.SetParent(cameraHeadPivot, false);
                playerCamera.transform.localPosition = Vector3.zero;
                playerCamera.transform.localRotation = Quaternion.identity;
            }
            _cameraDetached = false;
        }

        private IEnumerator BlendCameraRoutine(Vector3 targetPos, Quaternion targetRot, float duration)
        {
            Transform camTransform = playerCamera.transform;
            Vector3 startPos = camTransform.position;
            Quaternion startRot = camTransform.rotation;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration)));
                camTransform.position = Vector3.Lerp(startPos, targetPos, t);
                camTransform.rotation = Quaternion.Slerp(startRot, targetRot, t);
                yield return null;
            }

            camTransform.position = targetPos;
            camTransform.rotation = targetRot;
            _cameraBlendRoutine = null;
        }

        private IEnumerator ReturnCameraRoutine(float duration)
        {
            Transform camTransform = playerCamera.transform;
            Vector3 startPos = camTransform.position;
            Quaternion startRot = camTransform.rotation;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration)));
                camTransform.position = Vector3.Lerp(startPos, cameraHeadPivot.position, t);
                camTransform.rotation = Quaternion.Slerp(startRot, cameraHeadPivot.rotation, t);
                yield return null;
            }

            camTransform.SetParent(cameraHeadPivot, false);
            camTransform.localPosition = Vector3.zero;
            camTransform.localRotation = Quaternion.identity;
            _cameraDetached = false;
            _cameraBlendRoutine = null;
        }

        private void HandleLook()
        {
            Vector2 delta = _lookAction != null ? _lookAction.ReadValue<Vector2>() : Vector2.zero;
            if (delta.sqrMagnitude < 0.0001f)
            {
                return;
            }

            _yaw += delta.x * lookSensitivity;
            _pitch = Mathf.Clamp(_pitch - delta.y * lookSensitivity, minPitch, maxPitch);

            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraHeadPivot != null)
            {
                cameraHeadPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }

        private void HandleMove()
        {
            Vector2 moveInput = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
            bool sprinting = _sprintAction != null && _sprintAction.IsPressed();
            float speed = sprinting ? sprintSpeed : walkSpeed;

            Vector3 forward = transform.forward;
            Vector3 right = transform.right;
            Vector3 horizontal = (forward * moveInput.y + right * moveInput.x);
            if (horizontal.sqrMagnitude > 1f)
            {
                horizontal.Normalize();
            }

            if (_characterController.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }
            else
            {
                _verticalVelocity += gravity * Time.deltaTime;
            }

            Vector3 velocity = horizontal * speed + Vector3.up * _verticalVelocity;
            _characterController.Move(velocity * Time.deltaTime);
        }

        private void BindInputActions()
        {
            if (inputActions == null)
            {
                return;
            }

            var playerMap = inputActions.FindActionMap("Player", false);
            if (playerMap == null)
            {
                return;
            }

            _moveAction = playerMap.FindAction("Move", false);
            _lookAction = playerMap.FindAction("Look", false);
            _sprintAction = playerMap.FindAction("Sprint", false);
        }

        private static void ApplyCursorState(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
