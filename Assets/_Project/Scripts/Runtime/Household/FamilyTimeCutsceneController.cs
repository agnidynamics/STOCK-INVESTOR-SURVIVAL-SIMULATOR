using System;
using System.Collections;
using StockSim.Runtime.Player;
using UnityEngine;

namespace StockSim.Runtime.Household
{
    /// <summary>
    /// Decoupled cutscene controller for "Spend Time with Wife".
    /// Uses reusable SitAnchor_Father, SitAnchor_Wife, and FamilyTimeCamera transforms so
    /// swapping temporary apartment geometry and .fbx character models requires zero code changes.
    /// </summary>
    public sealed class FamilyTimeCutsceneController : MonoBehaviour
    {
        [Header("Reusable Cutscene Anchors")]
        [SerializeField] private Transform sitAnchorFather;
        [SerializeField] private Transform sitAnchorWife;
        [SerializeField] private GameObject fatherSitPlaceholder;
        [SerializeField] private Transform familyTimeCameraStart;
        [SerializeField] private Transform familyTimeCameraEnd;

        [Header("Scene Actors")]
        [SerializeField] private GameObject npcWifeRoot;
        [SerializeField] private PlayerFpsController fpsController;

        [Header("Timing")]
        [SerializeField] private float cameraZoomDuration = 2.5f;

        public bool IsPlaying { get; private set; }
        public Transform SitAnchorFather => sitAnchorFather;
        public Transform SitAnchorWife => sitAnchorWife;
        public Transform FamilyTimeCameraStart => familyTimeCameraStart;
        public Transform FamilyTimeCameraEnd => familyTimeCameraEnd;

        public void PlaySpendTimeWithWifeCutscene(
            CanvasGroup fadeOverlay,
            float fadeDuration,
            Action executeMidFadeAction,
            Action onComplete)
        {
            if (IsPlaying)
            {
                return;
            }
            StartCoroutine(RunCutsceneRoutine(fadeOverlay, fadeDuration, executeMidFadeAction, onComplete));
        }

        private IEnumerator RunCutsceneRoutine(
            CanvasGroup fadeOverlay,
            float fadeDuration,
            Action executeMidFadeAction,
            Action onComplete)
        {
            IsPlaying = true;
            float safeFade = Mathf.Max(0.05f, fadeDuration);

            // 1. Fade to black
            if (fadeOverlay != null)
            {
                fadeOverlay.gameObject.SetActive(true);
                fadeOverlay.blocksRaycasts = true;
                yield return FadeCanvasGroup(fadeOverlay, 0f, 1f, safeFade);
            }

            // 2. Stage actors at reusable sit anchors
            Vector3 savedWifePos = Vector3.zero;
            Quaternion savedWifeRot = Quaternion.identity;
            bool movedWife = false;
            if (npcWifeRoot != null && sitAnchorWife != null)
            {
                savedWifePos = npcWifeRoot.transform.position;
                savedWifeRot = npcWifeRoot.transform.rotation;
                npcWifeRoot.transform.SetPositionAndRotation(sitAnchorWife.position, sitAnchorWife.rotation);
                movedWife = true;
            }

            if (fatherSitPlaceholder != null)
            {
                if (sitAnchorFather != null)
                {
                    fatherSitPlaceholder.transform.SetPositionAndRotation(sitAnchorFather.position, sitAnchorFather.rotation);
                }
                fatherSitPlaceholder.SetActive(true);
            }

            if (fpsController != null && familyTimeCameraStart != null)
            {
                fpsController.SetCameraCutscenePose(familyTimeCameraStart.position, familyTimeCameraStart.rotation);
            }

            // 3. Fade in and smoothly zoom camera out over ~2.5s
            if (fadeOverlay != null)
            {
                yield return FadeCanvasGroup(fadeOverlay, 1f, 0f, safeFade);
            }

            if (fpsController != null && familyTimeCameraStart != null && familyTimeCameraEnd != null)
            {
                float elapsed = 0f;
                float safeZoom = Mathf.Max(0.25f, cameraZoomDuration);
                while (elapsed < safeZoom)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / safeZoom));
                    Vector3 p = Vector3.Lerp(familyTimeCameraStart.position, familyTimeCameraEnd.position, t);
                    Quaternion r = Quaternion.Slerp(familyTimeCameraStart.rotation, familyTimeCameraEnd.rotation, t);
                    fpsController.SetCameraCutscenePose(p, r);
                    yield return null;
                }
            }
            else
            {
                yield return new WaitForSecondsRealtime(Mathf.Min(1.0f, cameraZoomDuration));
            }

            // 4. Fade to black, advance clock + apply mood boost, restore actors/camera
            if (fadeOverlay != null)
            {
                yield return FadeCanvasGroup(fadeOverlay, 0f, 1f, safeFade);
            }

            executeMidFadeAction?.Invoke();

            if (movedWife && npcWifeRoot != null)
            {
                npcWifeRoot.transform.SetPositionAndRotation(savedWifePos, savedWifeRot);
            }
            if (fatherSitPlaceholder != null)
            {
                fatherSitPlaceholder.SetActive(false);
            }
            if (fpsController != null)
            {
                fpsController.EndCameraCutsceneImmediate();
            }

            yield return new WaitForSecondsRealtime(0.05f);

            // 5. Fade back in
            if (fadeOverlay != null)
            {
                yield return FadeCanvasGroup(fadeOverlay, 1f, 0f, safeFade);
                fadeOverlay.blocksRaycasts = false;
                fadeOverlay.gameObject.SetActive(false);
            }

            IsPlaying = false;
            onComplete?.Invoke();
        }

        private static IEnumerator FadeCanvasGroup(CanvasGroup cg, float from, float to, float duration)
        {
            float elapsed = 0f;
            float safeDur = Mathf.Max(0.02f, duration);
            while (elapsed < safeDur)
            {
                elapsed += Time.unscaledDeltaTime;
                cg.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / safeDur));
                yield return null;
            }
            cg.alpha = to;
        }
    }
}
