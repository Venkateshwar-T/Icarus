using System.Collections;
using Icarus.CameraControl;
using Icarus.Configuration;
using Icarus.Core;
using Icarus.Input;
using Icarus.Player;
using Icarus.Powerups;
using Icarus.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Icarus.Tests.PlayMode
{
    public class ArcadeLoopAndRebaseTests : InputTestFixture
    {
        private GameObject _cameraObj;
        private VerticalCameraFollow _cameraFollow;
        private GameObject _playerObj;
        private PlayerInputReader _inputReader;
        private PlayerMotor _playerMotor;
        private PlayerDeathReceiver _deathReceiver;
        private GameObject _boundsObj;
        private PlayfieldBoundaryWall _boundaryWall;
        private GameObject _generatorObj;
        private EndlessWorldGenerator _generator;
        private GameObject _runControllerObj;
        private RunController _runController;
        private RunScoreTracker _scoreTracker;
        private Platform _platformPrefab;
        private CoinPickup _coinPrefab;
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

            GameObject coinGo = new GameObject("TestCoinPrefab");
            coinGo.SetActive(false);
            CircleCollider2D coinCol = coinGo.AddComponent<CircleCollider2D>();
            coinCol.isTrigger = true;
            coinCol.radius = 0.3f;
            _coinPrefab = coinGo.AddComponent<CoinPickup>();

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
            _deathReceiver = _playerObj.AddComponent<PlayerDeathReceiver>();

            _boundsObj = new GameObject("TestBounds");
            _boundsObj.layer = 9;
            _boundaryWall = _boundsObj.AddComponent<PlayfieldBoundaryWall>();
            GameObject rightWallGo = new GameObject("RightWall");
            rightWallGo.layer = 9;
            rightWallGo.transform.SetParent(_boundsObj.transform, false);
            rightWallGo.transform.localPosition = new Vector3(5f, 0f, 0f);
            BoxCollider2D rightWallCol = rightWallGo.AddComponent<BoxCollider2D>();
            rightWallCol.size = new Vector2(1f, 40f);
            _boundaryWall.Initialize(_cameraObj.transform, null, rightWallCol);

            _cameraFollow.Initialize(_playerObj.transform, 6f);

            _generatorObj = new GameObject("TestGenerator");
            _generator = _generatorObj.AddComponent<EndlessWorldGenerator>();
            _generator.Configure(_worldTuning, _platformPrefab, cam, _generatorObj.transform, coinPickupPrefab: _coinPrefab);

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
                null,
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
            if (_boundsObj != null) Object.DestroyImmediate(_boundsObj);
            if (_playerObj != null) Object.DestroyImmediate(_playerObj);
            if (_cameraObj != null) Object.DestroyImmediate(_cameraObj);
            if (_platformPrefab != null) Object.DestroyImmediate(_platformPrefab.gameObject);
            if (_coinPrefab != null) Object.DestroyImmediate(_coinPrefab.gameObject);
            if (_playerTuning != null) Object.DestroyImmediate(_playerTuning);
            if (_worldTuning != null) Object.DestroyImmediate(_worldTuning);
            if (_actions != null) Object.DestroyImmediate(_actions);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator MovingPlatform_OscillatesHorizontallyOverFixedUpdates()
        {
            GameObject platGo = new GameObject("MovingPlatform");
            platGo.AddComponent<BoxCollider2D>();
            Platform moving = platGo.AddComponent<Platform>();
            moving.Configure(new Vector2(0f, 2f), 2f, 0.3f, PlatformBehavior.Moving, 1.5f, 2.0f, 0f, 0f);

            float startX = moving.transform.position.x;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            Assert.Greater(Mathf.Abs(moving.transform.position.x - startX), 0.01f);
            Object.DestroyImmediate(platGo);
        }

        [Test]
        public void BreakablePlatform_BreaksAndDisablesColliderAfterSingleBounce()
        {
            GameObject platGo = new GameObject("BreakablePlatform");
            BoxCollider2D col = platGo.AddComponent<BoxCollider2D>();
            Platform breakable = platGo.AddComponent<Platform>();
            breakable.Configure(new Vector2(0f, 3f), 2f, 0.3f, PlatformBehavior.Breakable);

            bool brokenEventFired = false;
            void OnBroken(Vector2 _) => brokenEventFired = true;
            Platform.Broken += OnBroken;
            try
            {
                Assert.IsTrue(col.enabled);
                breakable.OnPlayerBounced(false);
                Assert.IsTrue(brokenEventFired);
                Assert.IsFalse(col.enabled);
            }
            finally
            {
                Platform.Broken -= OnBroken;
                Object.DestroyImmediate(platGo);
            }
        }

        [UnityTest]
        public IEnumerator InvisibleSideWalls_FollowCameraAndBlockPlayerAtPlayfieldEdge()
        {
            _runController.StartFreshRun();
            _cameraObj.transform.position = new Vector3(0f, 120f, -10f);
            _boundaryWall.SyncToTarget();
            Assert.AreEqual(120f, _boundsObj.transform.position.y, 0.05f);

            Rigidbody2D rb = _playerObj.GetComponent<Rigidbody2D>();
            rb.position = new Vector2(4.15f, 120f);
            rb.linearVelocity = new Vector2(12f, 0f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            Assert.LessOrEqual(rb.position.x, 4.55f);
        }

        [UnityTest]
        public IEnumerator CoinPickup_UpdatesScoreTrackerOnOverlap()
        {
            _runController.StartFreshRun();
            GameObject coinGo = Object.Instantiate(_coinPrefab.gameObject);
            coinGo.SetActive(true);
            CoinPickup coin = coinGo.GetComponent<CoinPickup>();
            coin.Configure(_playerObj.transform.position);

            yield return new WaitForFixedUpdate();
            yield return null;

            Assert.AreEqual(1, _scoreTracker.CoinsCollected);
            Assert.IsFalse(coinGo.activeSelf);
            Object.DestroyImmediate(coinGo);
        }

        [Test]
        public void OriginRebase_PreservesLogicalAltitudeWhileShiftingWorldDown()
        {
            _runController.StartFreshRun();
            _playerObj.transform.position = new Vector3(0f, 520.85f, 0f);
            _cameraObj.transform.position = new Vector3(0f, 520f, -10f);

            _runController.PerformOriginRebase(500f);

            Assert.AreEqual(20.85f, _playerObj.transform.position.y, 0.05f);
            Assert.AreEqual(500f, _scoreTracker.RebasedOffsetY, 0.01f);
            Assert.Less(_cameraObj.transform.position.y, 100f);
        }

        [UnityTest]
        public IEnumerator OriginRebase_AcrossFrames_DoesNotSpikeAltitudeOrTriggerCameraFeedbackLoop()
        {
            _runController.StartFreshRun();
            Rigidbody2D rb = _playerObj.GetComponent<Rigidbody2D>();
            rb.position = new Vector2(0f, 502.85f);
            _playerObj.transform.position = new Vector3(0f, 502.85f, 0f);
            rb.linearVelocity = new Vector2(0f, 6f);
            _cameraObj.transform.position = new Vector3(0f, 502f, -10f);

            // Wait several frames covering LateUpdate + FixedUpdate around the 500m rebase threshold.
            for (int frame = 0; frame < 5; frame++)
            {
                yield return null;
            }

            Assert.Less(_cameraObj.transform.position.y, 50f, "Camera must remain near rebased origin instead of climbing back toward +500.");
            Assert.Less(_playerObj.transform.position.y, 50f, "Player transform must stay synced with rebased Rigidbody2D position.");
            Assert.Less(_scoreTracker.ContinuousAltitudeMeters, 550f, "Logical altitude must stay near 502m instead of double-counting 500m.");
            Assert.AreEqual(500f, _scoreTracker.RebasedOffsetY, 0.01f, "Origin rebase should trigger once at 500m, not loop infinitely.");
        }

        [UnityTest]
        public IEnumerator PauseAndGameOverRetry_UpdatesTimeScaleAndRestartsRun()
        {
            _runController.StartFreshRun();
            _runController.TogglePause();
            Assert.IsTrue(_runController.IsPaused);
            Assert.AreEqual(0f, Time.timeScale, 0.001f);

            _runController.SetPaused(false);
            Assert.IsFalse(_runController.IsPaused);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);

            bool gameOverFired = false;
            RunSummary receivedSummary = default;
            _runController.GameOverTriggered += summary =>
            {
                gameOverFired = true;
                receivedSummary = summary;
            };

            _playerObj.transform.position = new Vector3(0f, -20f, 0f);
            yield return new WaitForSecondsRealtime(0.25f);

            Assert.IsTrue(gameOverFired);
            Assert.IsTrue(_runController.IsGameOver);
            Assert.GreaterOrEqual(receivedSummary.AltitudeMeters, 0);

            _runController.RequestRetry();
            Assert.IsFalse(_runController.IsGameOver);
            Assert.AreEqual(0.85f, _playerObj.transform.position.y, 0.1f);
        }
    }
}
