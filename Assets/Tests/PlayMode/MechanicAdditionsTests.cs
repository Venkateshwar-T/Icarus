using System.Collections;
using Icarus.CameraControl;
using Icarus.Configuration;
using Icarus.Core;
using Icarus.Hazards;
using Icarus.Input;
using Icarus.Player;
using Icarus.Powerups;
using Icarus.UI;
using Icarus.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Icarus.Tests.PlayMode
{
    public class MechanicAdditionsTests : InputTestFixture
    {
        private GameObject _cameraObj;
        private VerticalCameraFollow _cameraFollow;
        private GameObject _playerObj;
        private PlayerInputReader _inputReader;
        private PlayerMotor _playerMotor;
        private PlayerPowerupState _powerupState;
        private PlayerDeathReceiver _deathReceiver;
        private GameObject _generatorObj;
        private EndlessWorldGenerator _generator;
        private GameObject _runControllerObj;
        private RunController _runController;
        private RunScoreTracker _scoreTracker;
        private Platform _platformPrefab;
        private PlayerTuning _playerTuning;
        private WorldGenerationTuning _worldTuning;
        private InputActionAsset _actions;

        [SetUp]
        public override void Setup()
        {
            base.Setup();
            Time.timeScale = 1f;
            InputSystem.AddDevice<Gamepad>();

            _playerTuning = ScriptableObject.CreateInstance<PlayerTuning>();
            _worldTuning = ScriptableObject.CreateInstance<WorldGenerationTuning>();

            _actions = ScriptableObject.CreateInstance<InputActionAsset>();
            InputActionMap map = new InputActionMap("Gameplay");
            InputAction move = map.AddAction("Move", InputActionType.Value);
            move.expectedControlType = "Vector2";
            move.AddBinding("<Gamepad>/dpad");
            _actions.AddActionMap(map);

            GameObject platGo = new GameObject("TestPlatformPrefab");
            platGo.SetActive(false);
            BoxCollider2D platBox = platGo.AddComponent<BoxCollider2D>();
            platBox.usedByEffector = true;
            PlatformEffector2D eff = platGo.AddComponent<PlatformEffector2D>();
            eff.useOneWay = true;
            _platformPrefab = platGo.AddComponent<Platform>();

            _cameraObj = new GameObject("TestCamera");
            Camera cam = _cameraObj.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 8f;
            _cameraObj.transform.position = new Vector3(0f, 6f, -10f);
            _cameraFollow = _cameraObj.AddComponent<VerticalCameraFollow>();

            _playerObj = new GameObject("TestPlayer");
            _playerObj.layer = 6;
            _playerObj.transform.position = new Vector3(0f, 0.85f, 0f);
            Rigidbody2D rb = _playerObj.AddComponent<Rigidbody2D>();
            rb.freezeRotation = true;
            _playerObj.AddComponent<CapsuleCollider2D>();
            _inputReader = _playerObj.AddComponent<PlayerInputReader>();
            _inputReader.SetInputActions(_actions);
            GroundCheck groundCheck = _playerObj.AddComponent<GroundCheck>();
            _playerMotor = _playerObj.AddComponent<PlayerMotor>();
            _playerMotor.Initialize(_playerTuning, _inputReader, groundCheck);
            _powerupState = _playerObj.AddComponent<PlayerPowerupState>();
            _powerupState.Initialize(_playerTuning, _playerMotor);
            _deathReceiver = _playerObj.AddComponent<PlayerDeathReceiver>();

            _cameraFollow.Initialize(_playerObj.transform, 6f);

            _generatorObj = new GameObject("TestGenerator");
            _generator = _generatorObj.AddComponent<EndlessWorldGenerator>();
            _generator.Configure(_worldTuning, _platformPrefab, cam, _generatorObj.transform);

            _runControllerObj = new GameObject("TestRunController");
            _scoreTracker = _runControllerObj.AddComponent<RunScoreTracker>();
            _scoreTracker.Initialize(_playerObj.transform, persist: false);
            _runController = _runControllerObj.AddComponent<RunController>();
            _runController.Initialize(
                _playerMotor,
                _inputReader,
                _deathReceiver,
                _playerObj.transform,
                _cameraFollow,
                _generator,
                0.05f,
                null,
                _powerupState,
                null,
                autoRestart: false,
                tracker: _scoreTracker,
                tuning: _worldTuning);
        }

        [TearDown]
        public override void TearDown()
        {
            Time.timeScale = 1f;
            if (_runControllerObj != null) Object.DestroyImmediate(_runControllerObj);
            if (_generatorObj != null) Object.DestroyImmediate(_generatorObj);
            if (_playerObj != null) Object.DestroyImmediate(_playerObj);
            if (_cameraObj != null) Object.DestroyImmediate(_cameraObj);
            if (_platformPrefab != null) Object.DestroyImmediate(_platformPrefab.gameObject);
            if (_playerTuning != null) Object.DestroyImmediate(_playerTuning);
            if (_worldTuning != null) Object.DestroyImmediate(_worldTuning);
            if (_actions != null) Object.DestroyImmediate(_actions);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator ThermalColumn_ThrowsPlayerOnceThenSmoothlyDissipates()
        {
            _runController.StartFreshRun();
            Rigidbody2D rb = _playerObj.GetComponent<Rigidbody2D>();

            GameObject thermalGo = new GameObject("TestThermal");
            thermalGo.layer = 10;
            BoxCollider2D col = thermalGo.AddComponent<BoxCollider2D>();
            GameObject visGo = new GameObject("Visual");
            visGo.transform.SetParent(thermalGo.transform, false);
            SpriteRenderer sr = visGo.AddComponent<SpriteRenderer>();
            sr.color = new Color(0.97f, 0.97f, 0.95f, 0.56f);
            ThermalColumn thermal = thermalGo.AddComponent<ThermalColumn>();
            thermal.Configure(new Vector2(0f, 5f), 2f, 8f, 1.75f, 0.35f);

            int triggerCount = 0;
            void OnTriggered(Vector2 _) => triggerCount++;
            ThermalColumn.Triggered += OnTriggered;
            try
            {
                rb.position = new Vector2(0f, 5f);
                rb.linearVelocity = new Vector2(0f, -2f);
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();

                Assert.AreEqual(1, triggerCount);
                Assert.IsTrue(thermal.HasTriggered);
                Assert.IsTrue(thermal.IsDissipating);
                Assert.IsFalse(col.enabled);
                Assert.Greater(rb.linearVelocity.y, _playerTuning.JumpVelocity * 1.4f);

                // Keep player inside column area while downward: must never throw a second time.
                rb.position = new Vector2(0f, 5f);
                rb.linearVelocity = new Vector2(0f, -4f);
                yield return new WaitForFixedUpdate();
                Assert.AreEqual(1, triggerCount);
                Assert.Less(rb.linearVelocity.y, 0f);

                // Wait for dissipation duration to complete and confirm wind fades/deactivates.
                yield return new WaitForSeconds(0.45f);
                Assert.IsFalse(thermal.IsDissipating);
                Assert.IsFalse(thermalGo.activeSelf);
            }
            finally
            {
                ThermalColumn.Triggered -= OnTriggered;
                Object.DestroyImmediate(thermalGo);
            }
        }

        [UnityTest]
        public IEnumerator AerialFoe_StompFromAboveDefeatsFoeReboundsAndAwardsCoins()
        {
            _runController.StartFreshRun();
            Rigidbody2D rb = _playerObj.GetComponent<Rigidbody2D>();

            GameObject foeGo = new GameObject("TestAerialFoe");
            foeGo.layer = 8;
            foeGo.AddComponent<BoxCollider2D>();
            AerialFoe foe = foeGo.AddComponent<AerialFoe>();
            foe.Configure(new Vector2(0f, 10f), patrolHalfRange: 0f, patrolSpeed: 0f, phaseOffset: 0f, stompBounceMultiplier: 1.4f);

            bool stompedFired = false;
            void OnStomp(Vector2 _) => stompedFired = true;
            AerialFoe.Stomped += OnStomp;
            try
            {
                rb.position = new Vector2(0f, 10.25f);
                rb.linearVelocity = new Vector2(0f, -5f);
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();

                Assert.IsTrue(stompedFired);
                Assert.IsFalse(foeGo.activeSelf);
                Assert.Greater(rb.linearVelocity.y, _playerTuning.JumpVelocity * 1.2f);
                Assert.GreaterOrEqual(_scoreTracker.CoinsCollected, 2);
            }
            finally
            {
                AerialFoe.Stomped -= OnStomp;
                Object.DestroyImmediate(foeGo);
            }
        }

        [UnityTest]
        public IEnumerator AerialFoe_BottomHitWithoutShieldTriggersDeath()
        {
            _runController.StartFreshRun();
            Rigidbody2D rb = _playerObj.GetComponent<Rigidbody2D>();

            GameObject foeGo = new GameObject("TestAerialFoe");
            foeGo.layer = 8;
            foeGo.AddComponent<BoxCollider2D>();
            AerialFoe foe = foeGo.AddComponent<AerialFoe>();
            foe.Configure(new Vector2(0f, 10f), patrolHalfRange: 0f, patrolSpeed: 0f, phaseOffset: 0f, stompBounceMultiplier: 1.4f);

            rb.position = new Vector2(0f, 9.65f);
            rb.linearVelocity = new Vector2(0f, 12f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            Assert.IsTrue(_deathReceiver.IsDead);
            Object.DestroyImmediate(foeGo);
        }

        [Test]
        public void DoubleArrowsBoost_IsSignificantlyStrongerThanSpringPad()
        {
            Assert.Greater(_playerTuning.BoostJumpMultiplier, _worldTuning.SpringPadBoostMultiplier + 1.0f);

            _runController.StartFreshRun();
            _powerupState.GrantPowerup(PowerupType.BoostJump);
            float expectedMinBoostVelocity = _playerTuning.JumpVelocity * _playerTuning.BoostJumpMultiplier;
            Assert.GreaterOrEqual(_playerMotor.CurrentVelocity.y, expectedMinBoostVelocity - 0.1f);
        }

        [UnityTest]
        public IEnumerator PlatformSpike_IgnoresJumpFromBelowButHitsWhenLandingFromAbove()
        {
            _runController.StartFreshRun();
            Rigidbody2D rb = _playerObj.GetComponent<Rigidbody2D>();

            GameObject spikeGo = new GameObject("TestPlatformSpike");
            spikeGo.layer = 8;
            BoxCollider2D col = spikeGo.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.45f, 0.2f);
            HazardDamage spike = spikeGo.AddComponent<HazardDamage>();
            spike.Configure(new Vector2(0f, 10f), topOnly: true);

            // Jumping up from underneath should pass through safely
            rb.position = new Vector2(0f, 9.75f);
            rb.linearVelocity = new Vector2(0f, 14f);
            yield return new WaitForFixedUpdate();
            Assert.IsFalse(_deathReceiver.IsDead);

            // Landing downward from above should trigger hit/death
            rb.position = new Vector2(0f, 10.22f);
            rb.linearVelocity = new Vector2(0f, -6f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(_deathReceiver.IsDead);

            Object.DestroyImmediate(spikeGo);
        }

        [Test]
        public void StartMenuAndAudioSettings_ToggleCleanlyWithoutAllocatingErrors()
        {
            _runController.Initialize(
                _playerMotor,
                _inputReader,
                _deathReceiver,
                _playerObj.transform,
                _cameraFollow,
                _generator,
                0.05f,
                null,
                _powerupState,
                null,
                autoRestart: false,
                tracker: _scoreTracker,
                tuning: _worldTuning,
                startInMenu: true);

            _runController.EnterMainMenu();
            Assert.IsTrue(_runController.IsInMainMenu);
            Assert.IsTrue(_playerMotor.IsMovementFrozen);
            Assert.IsFalse(_playerObj.activeSelf);

            _runController.StartGameFromMenu();
            Assert.IsFalse(_runController.IsInMainMenu);
            Assert.IsFalse(_playerMotor.IsMovementFrozen);
            Assert.IsTrue(_playerObj.activeSelf);
            Assert.Less(_playerObj.transform.position.y, -2.0f);
            Assert.Greater(_playerObj.GetComponent<Rigidbody2D>().linearVelocity.y, 10f);

            _runController.ReturnToMainMenu();
            Assert.IsTrue(_runController.IsInMainMenu);
            Assert.IsFalse(_playerObj.activeSelf);

            GameObject hudGo = new GameObject("TestHud");
            HudOverlayController hud = hudGo.AddComponent<HudOverlayController>();
            hud.Initialize(_runController, _scoreTracker);

            Assert.IsFalse(hud.IsSettingsOpen);
            hud.ToggleSettingsDrawer();
            Assert.IsTrue(hud.IsSettingsOpen);

            bool prevAudio = hud.IsAudioMuted;
            hud.ToggleAudioMute();
            Assert.AreNotEqual(prevAudio, hud.IsAudioMuted);

            bool prevMusic = hud.IsMusicMuted;
            hud.ToggleMusicMute();
            Assert.AreNotEqual(prevMusic, hud.IsMusicMuted);

            // Restore initial prefs cleanly
            hud.ToggleAudioMute();
            hud.ToggleMusicMute();
            Object.DestroyImmediate(hudGo);
        }

        [UnityTest]
        public IEnumerator SplitScreenTouch_LeftHalfSteersLeftAndRightHalfSteersRightWithoutVisibleButtons()
        {
            Assert.AreEqual(-1f, PlayerInputReader.EvaluateHorizontalForScreenPosition(100f, 1080f), 0.001f);
            Assert.AreEqual(1f, PlayerInputReader.EvaluateHorizontalForScreenPosition(900f, 1080f), 0.001f);

            Touchscreen touch = InputSystem.AddDevice<Touchscreen>();
            _runController.StartFreshRun();

            Vector2 leftHalf = new Vector2(Mathf.Max(10f, Screen.width * 0.25f), Screen.height * 0.5f);
            BeginTouch(touch.primaryTouch.touchId.ReadValue(), leftHalf, queueEventOnly: false, screen: touch);
            yield return null;
            Assert.Less(_inputReader.HorizontalInput, -0.5f);

            Vector2 rightHalf = new Vector2(Mathf.Max(Screen.width * 0.75f, 600f), Screen.height * 0.5f);
            MoveTouch(touch.primaryTouch.touchId.ReadValue(), rightHalf, queueEventOnly: false, screen: touch);
            yield return null;
            Assert.Greater(_inputReader.HorizontalInput, 0.5f);

            EndTouch(touch.primaryTouch.touchId.ReadValue(), rightHalf, queueEventOnly: false, screen: touch);
            yield return null;
            Assert.AreEqual(0f, _inputReader.HorizontalInput, 0.01f);
        }

        [UnityTest]
        public IEnumerator StartGameFromMenu_OnTallPhoneViewport_PreservesPreviewSeedAndClearsStartingPlatform()
        {
            Camera cam = _cameraObj.GetComponent<Camera>();
            cam.orthographicSize = 10f; // 20:9 mobile portrait aspect ratio

            _runController.Initialize(
                _playerMotor,
                _inputReader,
                _deathReceiver,
                _playerObj.transform,
                _cameraFollow,
                _generator,
                0.05f,
                null,
                _powerupState,
                null,
                autoRestart: false,
                tracker: _scoreTracker,
                tuning: _worldTuning,
                startInMenu: true);

            _runController.EnterMainMenu();
            int menuSeed = _generator.CurrentRunSeed;

            _runController.StartGameFromMenu();
            Assert.AreEqual(menuSeed, _generator.CurrentRunSeed, "Starting from menu should keep the visible preview world.");
            Assert.Greater(_playerObj.GetComponent<Rigidbody2D>().linearVelocity.y, 20f);

            float peakY = _playerObj.transform.position.y;
            for (int i = 0; i < 45; i++)
            {
                yield return new WaitForFixedUpdate();
                peakY = Mathf.Max(peakY, _playerObj.transform.position.y);
            }

            Assert.IsFalse(_deathReceiver.IsDead, "Player should not die launching onto the starting platform on a 20:9 screen.");
            Assert.Greater(peakY, 0.85f, "Player launch apex should exceed starting platform level on a 20:9 screen.");

            _runController.RequestRetry();
            Assert.AreNotEqual(menuSeed, _generator.CurrentRunSeed, "Retry should still generate a fresh run seed.");
        }
    }
}
