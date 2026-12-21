using StockSim.Core.News;
using StockSim.Runtime.Session;
using SISS.UI.HUD;
using UnityEngine;

namespace StockSim.Runtime.Household
{
    /// <summary>
    /// Decoupled voice-only delivery player for Wife SpikeAndFade tips (GDD §18.1).
    /// Plays AudioClip if assigned (cleanly no-ops if unassigned) and optionally shows
    /// a transient ~8s Subtitle Strip message that vanishes permanently afterward.
    /// Never writes tips to Today's News or any permanent log.
    /// </summary>
    public sealed class WifeVoiceCuePlayer : MonoBehaviour
    {
        [Header("Dependencies")]
        [SerializeField] private MarketSessionController sessionController;
        [SerializeField] private PlayerHudController hudController;

        [Header("Audio Cue (Optional)")]
        [SerializeField] private AudioSource voiceAudioSource;
        [SerializeField] private AudioClip defaultTipClip;

        [Header("Subtitle Settings")]
        [SerializeField] private bool subtitlesEnabled = true;
        [SerializeField] private float subtitleDurationSeconds = 8.0f;

        private bool _isSubscribed;

        public bool SubtitlesEnabled
        {
            get => subtitlesEnabled;
            set => subtitlesEnabled = value;
        }

        public float SubtitleDurationSeconds => subtitleDurationSeconds;
        public string LastSpokenTipMessage { get; private set; } = string.Empty;

        private void Start()
        {
            if (sessionController == null) sessionController = FindAnyObjectByType<MarketSessionController>();
            if (hudController == null) hudController = GetComponent<PlayerHudController>() ?? FindAnyObjectByType<PlayerHudController>();
            if (voiceAudioSource == null) voiceAudioSource = GetComponent<AudioSource>();
            Subscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        public void Subscribe()
        {
            if (_isSubscribed || sessionController == null) return;
            sessionController.OnWifeTipTriggered += HandleWifeTipTriggered;
            _isSubscribed = true;
        }

        public void Unsubscribe()
        {
            if (!_isSubscribed || sessionController == null) return;
            sessionController.OnWifeTipTriggered -= HandleWifeTipTriggered;
            _isSubscribed = false;
        }

        private void HandleWifeTipTriggered(ActiveSpikeAndFadeTip tip)
        {
            if (tip == null || string.IsNullOrEmpty(tip.SpokenMessage)) return;

            LastSpokenTipMessage = tip.SpokenMessage;

            if (voiceAudioSource != null && defaultTipClip != null)
            {
                voiceAudioSource.PlayOneShot(defaultTipClip);
            }

            if (subtitlesEnabled && hudController != null)
            {
                hudController.ShowTransientSubtitle("Wife: " + tip.SpokenMessage, subtitleDurationSeconds);
            }
        }
    }
}
