using System;
using System.Collections;
using Icarus.Background;
using Icarus.CameraControl;
using Icarus.Configuration;
using Icarus.Hazards;
using Icarus.Input;
using Icarus.Player;
using Icarus.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Icarus.Core
{
    /// <summary>
    /// Coordinates run lifecycle, origin rebasing, pause state, and death/game-over/retry orchestration.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    [DisallowMultipleComponent]
    public class RunController : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private PlayerMotor playerMotor;
        [SerializeField] private PlayerInputReader inputReader;
        [SerializeField] private PlayerDeathReceiver deathReceiver;
        [SerializeField] private PlayerPowerupState powerupState = null;
        [SerializeField] private PlayerVisualFeedback playerVisualFeedback = null;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private VerticalCameraFollow cameraFollow;
        [SerializeField] private EndlessWorldGenerator worldGenerator;
        [SerializeField] private WorldGenerationTuning worldTuning = null;
        [SerializeField] private FallingHazardSpawner fallingHazardSpawner = null;
        [SerializeField] private BackgroundBirdSpawner backgroundBirdSpawner = null;
        [SerializeField] private FeedbackCoordinator feedbackCoordinator = null;
        [SerializeField] private RunScoreTracker scoreTracker = null;
        [SerializeField] private PlayfieldBoundaryWall boundaryWall = null;
        [SerializeField] private CameraParallaxBackground parallaxBackground = null;

        [Header("Run Reset & Game Over")]
        [SerializeField] private Vector2 playerSpawnPosition = new Vector2(0f, 0.85f);
        [SerializeField, Min(0f)] private float deathPauseDuration = 0.35f;
        [SerializeField] private bool autoRestartOnDeath = false;
        [SerializeField] private bool startInMainMenu = false;
        [SerializeField, Min(0.25f)] private float menuEntryBottomOffset = 0.55f;

        private Coroutine _deathCoroutine;
        private WaitForSecondsRealtime _deathPauseWait;
        private bool _isDyingOrGameOver;
        private bool _isPaused;
        private bool _hasValidDependencies;
        private bool _hasMenuPreviewWorld;
        private int _menuPreviewSeed;
        private int _nextSeedBase;

        public bool IsResetting => _isDyingOrGameOver;
        public bool IsPaused => _isPaused;
        public bool IsInMainMenu { get; private set; }
        public bool IsGameOver { get; private set; }

        public event Action<int> MainMenuEntered;
        public event Action<bool> PausedChanged;
        public event Action<RunSummary> GameOverTriggered;
        public event Action RunStarted;

        private void Awake()
        {
            _nextSeedBase = Environment.TickCount;
            _hasValidDependencies = ValidateDependencies();
            if (deathPauseDuration > 0f)
            {
                _deathPauseWait = new WaitForSecondsRealtime(deathPauseDuration);
            }
        }

        private void OnEnable()
        {
            if (deathReceiver != null)
            {
                deathReceiver.DeathTriggered -= HandlePlayerDeath;
                deathReceiver.DeathTriggered += HandlePlayerDeath;
            }
        }

        private void OnDisable()
        {
            if (deathReceiver != null)
            {
                deathReceiver.DeathTriggered -= HandlePlayerDeath;
            }

            if (_deathCoroutine != null)
            {
                StopCoroutine(_deathCoroutine);
                _deathCoroutine = null;
            }

            Time.timeScale = 1f;
            _isPaused = false;
            _isDyingOrGameOver = false;
            IsInMainMenu = false;
            IsGameOver = false;
        }

        private void Start()
        {
            if (!_hasValidDependencies)
            {
                return;
            }

            if (startInMainMenu)
            {
                EnterMainMenu();
            }
            else
            {
                StartFreshRun();
            }
        }

        private void Update()
        {
            if (!_hasValidDependencies)
            {
                return;
            }

            if (Keyboard.current != null &&
                (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.pKey.wasPressedThisFrame))
            {
                if (!IsInMainMenu && !IsGameOver && !_isDyingOrGameOver)
                {
                    TogglePause();
                }
            }

            if (!IsInMainMenu && !_isPaused && !_isDyingOrGameOver && !IsGameOver && worldTuning != null)
            {
                if (cameraFollow.BasePositionY >= worldTuning.OriginRebaseThreshold)
                {
                    PerformOriginRebase(worldTuning.OriginRebaseThreshold);
                }
            }
        }

        /// <summary>
        /// Assigns dependencies at runtime (primarily for tests).
        /// </summary>
        public void Initialize(
            PlayerMotor motor,
            PlayerInputReader reader,
            PlayerDeathReceiver receiver,
            Transform player,
            VerticalCameraFollow camera,
            EndlessWorldGenerator generator,
            float pauseDuration = 0.35f,
            FallingHazardSpawner spawner = null,
            PlayerPowerupState powerups = null,
            FeedbackCoordinator feedback = null,
            bool autoRestart = true,
            RunScoreTracker tracker = null,
            WorldGenerationTuning tuning = null,
            bool startInMenu = false)
        {
            if (deathReceiver != null)
            {
                deathReceiver.DeathTriggered -= HandlePlayerDeath;
            }

            playerMotor = motor;
            inputReader = reader;
            deathReceiver = receiver;
            powerupState = powerups;
            playerTransform = player;
            cameraFollow = camera;
            worldGenerator = generator;
            worldTuning = tuning;
            fallingHazardSpawner = spawner;
            feedbackCoordinator = feedback;
            scoreTracker = tracker;
            autoRestartOnDeath = autoRestart;
            startInMainMenu = startInMenu;
            deathPauseDuration = Mathf.Max(0f, pauseDuration);
            _deathPauseWait = deathPauseDuration > 0f ? new WaitForSecondsRealtime(deathPauseDuration) : null;
            _hasValidDependencies = ValidateDependencies();

            if (isActiveAndEnabled && deathReceiver != null)
            {
                deathReceiver.DeathTriggered += HandlePlayerDeath;
            }
        }

        public void StartGameFromMenu()
        {
            StartFreshRunInternal(launchFromBottom: true);
        }

        public void ReturnToMainMenu()
        {
            if (_deathCoroutine != null)
            {
                StopCoroutine(_deathCoroutine);
                _deathCoroutine = null;
            }

            EnterMainMenu();
        }

        public void EnterMainMenu()
        {
            if (!_hasValidDependencies)
            {
                return;
            }

            _isPaused = false;
            _isDyingOrGameOver = false;
            IsGameOver = false;
            IsInMainMenu = true;
            Time.timeScale = 1f;
            PausedChanged?.Invoke(false);

            inputReader.SetInputEnabled(false);
            playerMotor.SetMovementFrozen(true);
            playerMotor.ResetMotorState();

            if (fallingHazardSpawner != null) fallingHazardSpawner.StopAndClear();
            if (backgroundBirdSpawner != null) backgroundBirdSpawner.StopAndClear();
            if (feedbackCoordinator != null) feedbackCoordinator.ResetFeedback();

            worldGenerator.ResetRun();
            playerTransform.position = new Vector3(playerSpawnPosition.x, playerSpawnPosition.y, 0f);
            playerMotor.ResetMotorState();
            if (playerVisualFeedback != null) playerVisualFeedback.ClearTrail();
            deathReceiver.ResetDeathState();
            if (powerupState != null) powerupState.ResetPowerups();
            playerTransform.gameObject.SetActive(false);

            cameraFollow.ResetCamera();
            if (parallaxBackground != null) parallaxBackground.ResetParallax();
            if (boundaryWall != null) boundaryWall.SyncToTarget();

            _menuPreviewSeed = worldGenerator.ResolveRunSeed(_nextSeedBase++);
            worldGenerator.InitializeRun(_menuPreviewSeed);
            _hasMenuPreviewWorld = true;
            if (backgroundBirdSpawner != null) backgroundBirdSpawner.BeginRun(_menuPreviewSeed);

            int bestMeters = scoreTracker != null ? scoreTracker.BestAltitudeMeters : 0;
            MainMenuEntered?.Invoke(bestMeters);
        }

        public void TogglePause()
        {
            SetPaused(!_isPaused);
        }

        public void SetPaused(bool paused)
        {
            if (!_hasValidDependencies || IsInMainMenu || IsGameOver || _isDyingOrGameOver || _isPaused == paused)
            {
                return;
            }

            _isPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            inputReader.SetInputEnabled(!paused);
            PausedChanged?.Invoke(_isPaused);
        }

        public void RequestRetry()
        {
            if (_deathCoroutine != null)
            {
                StopCoroutine(_deathCoroutine);
                _deathCoroutine = null;
            }

            StartFreshRun();
        }

        /// <summary>
        /// Shifts the entire active world down by rebaseAmount while keeping logical altitude continuous.
        /// </summary>
        public void PerformOriginRebase(float rebaseAmount)
        {
            if (rebaseAmount <= 0f)
            {
                return;
            }

            float deltaY = -rebaseAmount;
            playerMotor.RebasePosition(deltaY);
            if (playerVisualFeedback != null) playerVisualFeedback.ClearTrail();
            cameraFollow.RebaseCamera(deltaY);
            if (parallaxBackground != null) parallaxBackground.NotifyOriginRebase(deltaY);
            if (boundaryWall != null) boundaryWall.SyncToTarget();
            worldGenerator.RebaseWorld(deltaY);
            if (fallingHazardSpawner != null) fallingHazardSpawner.RebaseHazards(deltaY);
            if (backgroundBirdSpawner != null) backgroundBirdSpawner.RebaseBirds(deltaY);
            if (feedbackCoordinator != null) feedbackCoordinator.RebaseParticles(deltaY);
            if (scoreTracker != null) scoreTracker.OnOriginRebased(rebaseAmount);
            Physics2D.SyncTransforms();
        }

        /// <summary>
        /// Resets player, powerups, camera, generator, hazards, score, and feedback into a clean playable state.
        /// </summary>
        public void StartFreshRun()
        {
            StartFreshRunInternal(launchFromBottom: false);
        }

        private void StartFreshRunInternal(bool launchFromBottom)
        {
            if (!_hasValidDependencies)
            {
                return;
            }

            bool reuseMenuPreview = launchFromBottom && _hasMenuPreviewWorld;
            _hasMenuPreviewWorld = false;

            _isPaused = false;
            _isDyingOrGameOver = false;
            IsInMainMenu = false;
            IsGameOver = false;
            Time.timeScale = 1f;
            PausedChanged?.Invoke(false);

            inputReader.SetInputEnabled(false);
            playerTransform.gameObject.SetActive(true);
            playerMotor.SetMovementFrozen(true);
            playerMotor.ResetMotorState();

            if (fallingHazardSpawner != null) fallingHazardSpawner.StopAndClear();
            if (feedbackCoordinator != null) feedbackCoordinator.ResetFeedback();

            if (!reuseMenuPreview)
            {
                if (backgroundBirdSpawner != null) backgroundBirdSpawner.StopAndClear();
                worldGenerator.ResetRun();
            }

            cameraFollow.ResetCamera();
            if (parallaxBackground != null) parallaxBackground.ResetParallax();
            if (boundaryWall != null) boundaryWall.SyncToTarget();

            float startY = ResolveStartY(launchFromBottom);
            playerTransform.position = new Vector3(playerSpawnPosition.x, startY, 0f);
            playerMotor.ResetMotorState();
            if (playerVisualFeedback != null) playerVisualFeedback.ClearTrail();
            deathReceiver.ResetDeathState();

            if (powerupState != null) powerupState.ResetPowerups();
            if (scoreTracker != null) scoreTracker.BeginRun();

            int seed = reuseMenuPreview
                ? _menuPreviewSeed
                : worldGenerator.ResolveRunSeed(_nextSeedBase++);

            if (!reuseMenuPreview)
            {
                worldGenerator.InitializeRun(seed);
                if (backgroundBirdSpawner != null) backgroundBirdSpawner.BeginRun(seed);
            }

            if (fallingHazardSpawner != null) fallingHazardSpawner.BeginRun(seed);

            playerMotor.SetMovementFrozen(false);
            if (launchFromBottom)
            {
                float targetApexY = playerSpawnPosition.y + 0.55f;
                playerMotor.ApplyEntryJumpToTargetHeight(targetApexY - startY);
            }

            inputReader.SetInputEnabled(true);
            RunStarted?.Invoke();
        }

        private float ResolveStartY(bool launchFromBottom)
        {
            if (!launchFromBottom)
            {
                return playerSpawnPosition.y;
            }

            float halfHeight = 8f;
            if (cameraFollow != null && cameraFollow.TryGetComponent(out Camera cam))
            {
                halfHeight = cam.orthographicSize;
            }

            float baseCameraY = cameraFollow != null ? cameraFollow.BasePositionY : 6f;
            return baseCameraY - halfHeight - Mathf.Max(0.25f, menuEntryBottomOffset);
        }

        private void HandlePlayerDeath()
        {
            if (!_hasValidDependencies || _isDyingOrGameOver)
            {
                return;
            }

            _deathCoroutine = StartCoroutine(ExecuteDeathSequence());
        }

        private IEnumerator ExecuteDeathSequence()
        {
            _isDyingOrGameOver = true;
            _isPaused = false;
            inputReader.SetInputEnabled(false);
            playerMotor.SetMovementFrozen(true);
            playerMotor.ResetMotorState();

            if (fallingHazardSpawner != null)
            {
                fallingHazardSpawner.StopAndClear();
            }

            if (backgroundBirdSpawner != null)
            {
                backgroundBirdSpawner.StopAndClear();
            }

            if (_deathPauseWait != null)
            {
                yield return _deathPauseWait;
            }

            if (autoRestartOnDeath)
            {
                StartFreshRun();
                _deathCoroutine = null;
                yield break;
            }

            IsGameOver = true;
            _isDyingOrGameOver = false;
            _deathCoroutine = null;

            RunSummary summary = scoreTracker != null
                ? scoreTracker.FinalizeRun()
                : default;

            GameOverTriggered?.Invoke(summary);
        }

        private bool ValidateDependencies()
        {
            bool valid = true;

            if (playerMotor == null) { Debug.LogError($"{nameof(RunController)} missing {nameof(PlayerMotor)}.", this); valid = false; }
            if (inputReader == null) { Debug.LogError($"{nameof(RunController)} missing {nameof(PlayerInputReader)}.", this); valid = false; }
            if (deathReceiver == null) { Debug.LogError($"{nameof(RunController)} missing {nameof(PlayerDeathReceiver)}.", this); valid = false; }
            if (playerTransform == null) { Debug.LogError($"{nameof(RunController)} missing player Transform.", this); valid = false; }
            if (cameraFollow == null) { Debug.LogError($"{nameof(RunController)} missing {nameof(VerticalCameraFollow)}.", this); valid = false; }
            if (worldGenerator == null) { Debug.LogError($"{nameof(RunController)} missing {nameof(EndlessWorldGenerator)}.", this); valid = false; }

            return valid;
        }
    }
}
