using System.Collections;
using Icarus.CameraControl;
using Icarus.Configuration;
using Icarus.Core;
using Icarus.Hazards;
using Icarus.Input;
using Icarus.Player;
using Icarus.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Icarus.Tests.PlayMode
{
    public class HazardAndTouchTests : InputTestFixture
    {
        private GameObject _cameraObj;
        private Camera _camera;
        private VerticalCameraFollow _cameraFollow;
        private GameObject _playerObj;
        private PlayerInputReader _inputReader;
        private PlayerMotor _playerMotor;
        private PlayerDeathReceiver _deathReceiver;
        private GameObject _generatorObj;
        private EndlessWorldGenerator _generator;
        private GameObject _spawnerObj;
        private FallingHazardSpawner _spawner;
        private GameObject _runControllerObj;
        private RunController _runController;
        private Platform _platformPrefab;
        private FallingHazard _fallingHazardPrefab;
        private Transform _warningPrefab;
        private PlayerTuning _playerTuning;
        private WorldGenerationTuning _worldTuning;
        private InputActionAsset _actions;
        private Gamepad _gamepad;

        [SetUp]
        public override void Setup()
        {
            base.Setup();
            _gamepad = InputSystem.AddDevice<Gamepad>();

            _playerTuning = ScriptableObject.CreateInstance<PlayerTuning>();
            _worldTuning = ScriptableObject.CreateInstance<WorldGenerationTuning>();

            _actions = ScriptableObject.CreateInstance<InputActionAsset>();
            InputActionMap map = new InputActionMap("Gameplay");
            InputAction move = map.AddAction("Move", InputActionType.Value);
            move.expectedControlType = "Vector2";
            move.AddBinding("<Gamepad>/dpad");
            _actions.AddActionMap(map);

            GameObject platGo = new GameObject("PlatformPrefab");
            platGo.SetActive(false);
            BoxCollider2D platBox = platGo.AddComponent<BoxCollider2D>();
            platBox.usedByEffector = true;
            PlatformEffector2D eff = platGo.AddComponent<PlatformEffector2D>();
            eff.useOneWay = true;
            _platformPrefab = platGo.AddComponent<Platform>();

            GameObject fallGo = new GameObject("FallingHazardPrefab");
            fallGo.SetActive(false);
            fallGo.layer = 8;
            Rigidbody2D fallRb = fallGo.AddComponent<Rigidbody2D>();
            fallRb.freezeRotation = true;
            CircleCollider2D fallCol = fallGo.AddComponent<CircleCollider2D>();
            fallCol.isTrigger = true;
            fallCol.radius = 0.3f;
            fallGo.AddComponent<HazardDamage>();
            _fallingHazardPrefab = fallGo.AddComponent<FallingHazard>();

            GameObject warnGo = new GameObject("WarningPrefab");
            warnGo.SetActive(false);
            _warningPrefab = warnGo.transform;

            _cameraObj = new GameObject("TestCamera");
            _camera = _cameraObj.AddComponent<Camera>();
            _camera.orthographic = true;
            _camera.orthographicSize = 8f;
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

            _cameraFollow.Initialize(_playerObj.transform, 6f);

            _generatorObj = new GameObject("TestGenerator");
            _generator = _generatorObj.AddComponent<EndlessWorldGenerator>();
            _generator.Configure(_worldTuning, _platformPrefab, _camera, _generatorObj.transform);

            _spawnerObj = new GameObject("TestFallingSpawner");
            _spawner = _spawnerObj.AddComponent<FallingHazardSpawner>();
            _spawner.Configure(_worldTuning, _fallingHazardPrefab, _warningPrefab, _camera, _spawnerObj.transform);

            _runControllerObj = new GameObject("TestRunController");
            _runController = _runControllerObj.AddComponent<RunController>();
            _runController.Initialize(
                _playerMotor,
                _inputReader,
                _deathReceiver,
                _playerObj.transform,
                _cameraFollow,
                _generator,
                pauseDuration: 0f,
                spawner: _spawner);
        }

        [TearDown]
        public override void TearDown()
        {
            if (_runControllerObj != null) Object.Destroy(_runControllerObj);
            if (_spawnerObj != null) Object.Destroy(_spawnerObj);
            if (_generatorObj != null) Object.Destroy(_generatorObj);
            if (_playerObj != null) Object.Destroy(_playerObj);
            if (_cameraObj != null) Object.Destroy(_cameraObj);
            if (_platformPrefab != null) Object.Destroy(_platformPrefab.gameObject);
            if (_fallingHazardPrefab != null) Object.Destroy(_fallingHazardPrefab.gameObject);
            if (_warningPrefab != null) Object.Destroy(_warningPrefab.gameObject);
            if (_playerTuning != null) Object.Destroy(_playerTuning);
            if (_worldTuning != null) Object.Destroy(_worldTuning);
            if (_actions != null) Object.Destroy(_actions);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator HazardContact_TriggersSingleDeathAndResetsRun()
        {
            yield return null;

            int deathCount = 0;
            _deathReceiver.DeathTriggered += () => deathCount++;

            GameObject hazardObj = new GameObject("TriggerHazard");
            hazardObj.layer = 8;
            hazardObj.transform.position = _playerObj.transform.position;
            BoxCollider2D col = hazardObj.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(1f, 1f);
            hazardObj.AddComponent<HazardDamage>();

            yield return new WaitForFixedUpdate();
            yield return null;

            Object.Destroy(hazardObj);
            Assert.AreEqual(1, deathCount, "Hazard trigger contact should trigger exactly one death.");
            Assert.IsFalse(_deathReceiver.IsDead, "RunController should reset death state cleanly.");
        }

        [UnityTest]
        public IEnumerator FallingHazardSpawner_StopAndClearReturnsAllActiveItems()
        {
            yield return null;
            int prewarmCreated = _spawner.TotalCreatedHazards;

            _spawner.StopAndClear();
            Assert.AreEqual(0, _spawner.ActiveHazardCount);
            Assert.AreEqual(0, _spawner.PendingWarningCount);
            Assert.AreEqual(prewarmCreated, _spawner.TotalCreatedHazards);
        }

        [UnityTest]
        public IEnumerator TouchOnScreenControlBinding_DrivesSamePlayerMotor()
        {
            yield return null;
            Rigidbody2D rb = _playerObj.GetComponent<Rigidbody2D>();

            Press(_gamepad.dpad.right);
            for (int i = 0; i < 6; i++)
            {
                yield return new WaitForFixedUpdate();
            }
            Release(_gamepad.dpad.right);

            Assert.Greater(rb.linearVelocity.x, 0.5f, "Dpad/OnScreenButton right binding should steer the same PlayerMotor.");
        }
    }
}
