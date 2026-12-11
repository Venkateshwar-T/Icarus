using Icarus.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Icarus.UI
{
    /// <summary>
    /// Event-driven controller for the Start Menu, top-left expandable Audio/Music settings drawer,
    /// enlarged Gameplay HUD with Coin icon, thick Pause button, Pause overlay, and Game Over popup.
    /// </summary>
    [DisallowMultipleComponent]
    public class HudOverlayController : MonoBehaviour
    {
        private const string AudioMutedPrefsKey = "Icarus_AudioMuted";
        private const string MusicMutedPrefsKey = "Icarus_MusicMuted";

        [Header("Core References")]
        [SerializeField] private RunController runController = null;
        [SerializeField] private RunScoreTracker scoreTracker = null;

        [Header("Start Menu Overlay")]
        [SerializeField] private GameObject startMenuPanel = null;
        [SerializeField] private Text startMenuBestText = null;
        [SerializeField] private Button playButton = null;
        [SerializeField] private Button settingsButton = null;
        [SerializeField] private RectTransform settingsDrawerRect = null;
        [SerializeField] private CanvasGroup settingsDrawerGroup = null;
        [SerializeField] private Button audioMuteButton = null;
        [SerializeField] private GameObject audioMuteSlash = null;
        [SerializeField] private Button musicMuteButton = null;
        [SerializeField] private GameObject musicMuteSlash = null;

        [Header("Gameplay HUD")]
        [SerializeField] private GameObject gameplayHudGroup = null;
        [SerializeField] private Text altitudeText = null;
        [SerializeField] private Text bestText = null;
        [SerializeField] private Text coinText = null;
        [SerializeField] private Button pauseButton = null;

        [Header("Pause Overlay")]
        [SerializeField] private GameObject pausePanel = null;
        [SerializeField] private Button resumeButton = null;
        [SerializeField] private Button pauseRestartButton = null;
        [SerializeField] private Button pauseHomeButton = null;

        [Header("Game Over Overlay")]
        [SerializeField] private GameObject gameOverPanel = null;
        [SerializeField] private Text gameOverAltitudeText = null;
        [SerializeField] private Text gameOverBestText = null;
        [SerializeField] private Text gameOverCoinsText = null;
        [SerializeField] private RectTransform gameOverCoinRow = null;
        [SerializeField] private Button retryButton = null;
        [SerializeField] private Button gameOverHomeButton = null;

        private bool _isSettingsOpen;
        private float _settingsDrawerAnim;
        private bool _audioMuted;
        private bool _musicMuted;

        public bool IsSettingsOpen => _isSettingsOpen;
        public bool IsAudioMuted => _audioMuted;
        public bool IsMusicMuted => _musicMuted;

        private void Awake()
        {
            EnsureBuiltinFonts();
            LoadAudioPreferences();
            ApplyDrawerImmediate(open: false);
            HideAllOverlays();
        }

        private void Start()
        {
            SyncInitialState();
        }

        private void OnEnable()
        {
            if (scoreTracker != null)
            {
                scoreTracker.AltitudeChanged += HandleAltitudeChanged;
                scoreTracker.CoinsChanged += HandleCoinsChanged;
                scoreTracker.BestAltitudeChanged += HandleBestChanged;
            }

            if (runController != null)
            {
                runController.MainMenuEntered += HandleMainMenuEntered;
                runController.PausedChanged += HandlePausedChanged;
                runController.GameOverTriggered += HandleGameOver;
                runController.RunStarted += HandleRunStarted;
            }

            if (playButton != null) playButton.onClick.AddListener(HandlePlayClicked);
            if (settingsButton != null) settingsButton.onClick.AddListener(HandleSettingsClicked);
            if (audioMuteButton != null) audioMuteButton.onClick.AddListener(HandleAudioToggleClicked);
            if (musicMuteButton != null) musicMuteButton.onClick.AddListener(HandleMusicToggleClicked);
            if (pauseButton != null) pauseButton.onClick.AddListener(HandlePauseClicked);
            if (resumeButton != null) resumeButton.onClick.AddListener(HandleResumeClicked);
            if (pauseRestartButton != null) pauseRestartButton.onClick.AddListener(HandleRestartClicked);
            if (pauseHomeButton != null) pauseHomeButton.onClick.AddListener(HandleHomeClicked);
            if (retryButton != null) retryButton.onClick.AddListener(HandleRestartClicked);
            if (gameOverHomeButton != null) gameOverHomeButton.onClick.AddListener(HandleHomeClicked);
        }

        private void OnDisable()
        {
            if (scoreTracker != null)
            {
                scoreTracker.AltitudeChanged -= HandleAltitudeChanged;
                scoreTracker.CoinsChanged -= HandleCoinsChanged;
                scoreTracker.BestAltitudeChanged -= HandleBestChanged;
            }

            if (runController != null)
            {
                runController.MainMenuEntered -= HandleMainMenuEntered;
                runController.PausedChanged -= HandlePausedChanged;
                runController.GameOverTriggered -= HandleGameOver;
                runController.RunStarted -= HandleRunStarted;
            }

            if (playButton != null) playButton.onClick.RemoveListener(HandlePlayClicked);
            if (settingsButton != null) settingsButton.onClick.RemoveListener(HandleSettingsClicked);
            if (audioMuteButton != null) audioMuteButton.onClick.RemoveListener(HandleAudioToggleClicked);
            if (musicMuteButton != null) musicMuteButton.onClick.RemoveListener(HandleMusicToggleClicked);
            if (pauseButton != null) pauseButton.onClick.RemoveListener(HandlePauseClicked);
            if (resumeButton != null) resumeButton.onClick.RemoveListener(HandleResumeClicked);
            if (pauseRestartButton != null) pauseRestartButton.onClick.RemoveListener(HandleRestartClicked);
            if (pauseHomeButton != null) pauseHomeButton.onClick.RemoveListener(HandleHomeClicked);
            if (retryButton != null) retryButton.onClick.RemoveListener(HandleRestartClicked);
            if (gameOverHomeButton != null) gameOverHomeButton.onClick.RemoveListener(HandleHomeClicked);
        }

        private void Update()
        {
            float target = _isSettingsOpen ? 1f : 0f;
            if (Mathf.Approximately(_settingsDrawerAnim, target))
            {
                return;
            }

            _settingsDrawerAnim = Mathf.MoveTowards(_settingsDrawerAnim, target, Time.unscaledDeltaTime * 9f);
            ApplyDrawerVisual(_settingsDrawerAnim);
        }

        public void Initialize(RunController controller, RunScoreTracker tracker)
        {
            if (isActiveAndEnabled)
            {
                OnDisable();
            }

            runController = controller;
            scoreTracker = tracker;

            if (isActiveAndEnabled)
            {
                OnEnable();
                SyncInitialState();
            }
        }

        public void ToggleSettingsDrawer()
        {
            _isSettingsOpen = !_isSettingsOpen;
            if (settingsDrawerGroup != null)
            {
                settingsDrawerGroup.interactable = _isSettingsOpen;
                settingsDrawerGroup.blocksRaycasts = _isSettingsOpen;
            }
        }

        public void ToggleAudioMute()
        {
            _audioMuted = !_audioMuted;
            PlayerPrefs.SetInt(AudioMutedPrefsKey, _audioMuted ? 1 : 0);
            PlayerPrefs.Save();
            ApplyAudioPreferences();
        }

        public void ToggleMusicMute()
        {
            _musicMuted = !_musicMuted;
            PlayerPrefs.SetInt(MusicMutedPrefsKey, _musicMuted ? 1 : 0);
            PlayerPrefs.Save();
            ApplyAudioPreferences();
        }

        private void SyncInitialState()
        {
            if (runController == null)
            {
                return;
            }

            if (runController.IsInMainMenu)
            {
                int bestMeters = scoreTracker != null ? scoreTracker.BestAltitudeMeters : 0;
                HandleMainMenuEntered(bestMeters);
            }
            else if (!runController.IsGameOver)
            {
                HandleRunStarted();
            }
        }

        private void HandleMainMenuEntered(int bestMeters)
        {
            HideAllOverlays();
            ApplyDrawerImmediate(open: false);
            if (gameplayHudGroup != null) gameplayHudGroup.SetActive(false);
            if (startMenuPanel != null) startMenuPanel.SetActive(true);
            if (startMenuBestText != null)
            {
                startMenuBestText.text = $"HIGH SCORE: {bestMeters}m";
            }

            if (playButton != null && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(playButton.gameObject);
            }
        }

        private void HandleRunStarted()
        {
            HideAllOverlays();
            ApplyDrawerImmediate(open: false);
            if (gameplayHudGroup != null) gameplayHudGroup.SetActive(true);
            if (pauseButton != null) pauseButton.gameObject.SetActive(true);

            if (scoreTracker != null)
            {
                HandleAltitudeChanged(scoreTracker.CurrentAltitudeMeters);
                HandleCoinsChanged(scoreTracker.CoinsCollected);
                HandleBestChanged(scoreTracker.BestAltitudeMeters);
            }
        }

        private void HandleAltitudeChanged(int meters)
        {
            if (altitudeText != null)
            {
                altitudeText.text = $"{meters}m";
            }
        }

        private void HandleCoinsChanged(int coins)
        {
            if (coinText != null)
            {
                coinText.text = coins.ToString();
            }
        }

        private void HandleBestChanged(int bestMeters)
        {
            if (bestText != null)
            {
                bestText.text = $"BEST {bestMeters}m";
            }
        }

        private void HandlePausedChanged(bool paused)
        {
            if (pausePanel != null)
            {
                pausePanel.SetActive(paused);
            }

            if (paused && resumeButton != null && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(resumeButton.gameObject);
            }
        }

        private void HandleGameOver(RunSummary summary)
        {
            if (pausePanel != null) pausePanel.SetActive(false);
            if (pauseButton != null) pauseButton.gameObject.SetActive(false);
            if (gameOverPanel != null) gameOverPanel.SetActive(true);

            if (gameOverAltitudeText != null)
            {
                gameOverAltitudeText.text = $"HEIGHT: {summary.AltitudeMeters}m";
            }

            if (gameOverBestText != null)
            {
                gameOverBestText.text = summary.IsNewBest
                    ? $"NEW BEST! {summary.BestAltitudeMeters}m"
                    : $"BEST: {summary.BestAltitudeMeters}m";
            }

            if (gameOverCoinsText != null)
            {
                gameOverCoinsText.text = summary.CoinsCollected.ToString();
            }

            if (gameOverCoinRow != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(gameOverCoinRow);
            }

            if (retryButton != null && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(retryButton.gameObject);
            }
        }

        private void HandlePlayClicked()
        {
            if (runController != null) runController.StartGameFromMenu();
        }

        private void HandleSettingsClicked()
        {
            ToggleSettingsDrawer();
        }

        private void HandleAudioToggleClicked()
        {
            ToggleAudioMute();
        }

        private void HandleMusicToggleClicked()
        {
            ToggleMusicMute();
        }

        private void HandlePauseClicked()
        {
            if (runController != null) runController.TogglePause();
        }

        private void HandleResumeClicked()
        {
            if (runController != null) runController.SetPaused(false);
        }

        private void HandleRestartClicked()
        {
            if (runController != null) runController.RequestRetry();
        }

        private void HandleHomeClicked()
        {
            if (runController != null) runController.ReturnToMainMenu();
        }

        private void HideAllOverlays()
        {
            if (startMenuPanel != null) startMenuPanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);
            if (gameOverPanel != null) gameOverPanel.SetActive(false);
        }

        private void LoadAudioPreferences()
        {
            _audioMuted = PlayerPrefs.GetInt(AudioMutedPrefsKey, 0) == 1;
            _musicMuted = PlayerPrefs.GetInt(MusicMutedPrefsKey, 0) == 1;
            ApplyAudioPreferences();
        }

        private void ApplyAudioPreferences()
        {
            AudioListener.volume = _audioMuted ? 0f : 1f;
            if (audioMuteSlash != null) audioMuteSlash.SetActive(_audioMuted);
            if (musicMuteSlash != null) musicMuteSlash.SetActive(_musicMuted);
        }

        private void ApplyDrawerImmediate(bool open)
        {
            _isSettingsOpen = open;
            _settingsDrawerAnim = open ? 1f : 0f;
            ApplyDrawerVisual(_settingsDrawerAnim);
            if (settingsDrawerGroup != null)
            {
                settingsDrawerGroup.interactable = open;
                settingsDrawerGroup.blocksRaycasts = open;
            }
        }

        private void ApplyDrawerVisual(float t)
        {
            float eased = 1f - (1f - t) * (1f - t);
            if (settingsDrawerRect != null)
            {
                settingsDrawerRect.localScale = new Vector3(Mathf.Max(0.001f, eased), 1f, 1f);
            }

            if (settingsDrawerGroup != null)
            {
                settingsDrawerGroup.alpha = eased;
            }
        }

        private void EnsureBuiltinFonts()
        {
            Font builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (builtin == null)
            {
                return;
            }

            Text[] childTexts = GetComponentsInChildren<Text>(includeInactive: true);
            for (int i = 0; i < childTexts.Length; i++)
            {
                if (childTexts[i] != null && childTexts[i].font == null)
                {
                    childTexts[i].font = builtin;
                }
            }
        }
    }
}
