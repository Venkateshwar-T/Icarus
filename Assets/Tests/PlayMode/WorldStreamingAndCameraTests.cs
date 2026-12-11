using System.Collections;
using Icarus.CameraControl;
using Icarus.Configuration;
using Icarus.Core;
using Icarus.Input;
using Icarus.Player;
using Icarus.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Icarus.Tests.PlayMode
{
    public class WorldStreamingAndCameraTests
    {
        private GameObject _cameraObj;
        private Camera _camera;
        private VerticalCameraFollow _cameraFollow;
        private FallDeathBoundary _fallBoundary;
        private GameObject _playerObj;
        private PlayerDeathReceiver _deathReceiver;
        private PlayerInputReader _inputReader;
        private PlayerMotor _playerMotor;
        private GameObject _generatorObj;
        private EndlessWorldGenerator _generator;
        private GameObject _runControllerObj;
        private RunController _runController;
        private Platform _platformPrefab;
        private PlayerTuning _playerTuning;
        private WorldGenerationTuning _worldTuning;
        private InputActionAsset _actions;

        [SetUp]
        public void Setup()
        {
            _playerTuning = ScriptableObject.CreateInstance<PlayerTuning>();
            _worldTuning = ScriptableObject.CreateInstance<WorldGenerationTuning>();

            _actions = ScriptableObject.CreateInstance<InputActionAsset>();
            InputActionMap map = new InputActionMap("Gameplay");
            InputAction move = map.AddAction("Move", InputActionType.Value);
            move.expectedControlType = "Vector2";
            map.AddAction("Jump", InputActionType.Button);
            _actions.AddActionMap(map);

            GameObject prefabGo = new GameObject("PlatformPrefab");
            prefabGo.SetActive(false);
            BoxCollider2D box = prefabGo.AddComponent<BoxCollider2D>();
            box.usedByEffector = true;
            PlatformEffector2D eff = prefabGo.AddComponent<PlatformEffector2D>();
            eff.useOneWay = true;
            _platformPrefab = prefabGo.AddComponent<Platform>();

            _cameraObj = new GameObject("TestCamera");
            _camera = _cameraObj.AddComponent<Camera>();
            _camera.orthographic = true;
            _camera.orthographicSize = 8f;
            _cameraObj.transform.position = new Vector3(0f, 6f, -10f);
            _cameraFollow = _cameraObj.AddComponent<VerticalCameraFollow>();
            _fallBoundary = _cameraObj.AddComponent<FallDeathBoundary>();

            _playerObj = new GameObject("TestPlayer");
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
            _fallBoundary.Initialize(_camera, _playerObj.transform, _deathReceiver, 1.5f);

            _generatorObj = new GameObject("TestGenerator");
            _generator = _generatorObj.AddComponent<EndlessWorldGenerator>();
            _generator.Configure(_worldTuning, _platformPrefab, _camera, _generatorObj.transform);

            _runControllerObj = new GameObject("TestRunController");
            _runController = _runControllerObj.AddComponent<RunController>();
            _runController.Initialize(
                _playerMotor,
                _inputReader,
                _deathReceiver,
                _playerObj.transform,
                _cameraFollow,
                _generator,
                pauseDuration: 0f);
        }

        [TearDown]
        public void TearDown()
        {
            if (_runControllerObj != null) Object.Destroy(_runControllerObj);
            if (_generatorObj != null) Object.Destroy(_generatorObj);
            if (_playerObj != null) Object.Destroy(_playerObj);
            if (_cameraObj != null) Object.Destroy(_cameraObj);
            if (_platformPrefab != null) Object.Destroy(_platformPrefab.gameObject);
            if (_playerTuning != null) Object.Destroy(_playerTuning);
            if (_worldTuning != null) Object.Destroy(_worldTuning);
            if (_actions != null) Object.Destroy(_actions);
        }

        [UnityTest]
        public IEnumerator VerticalCameraFollow_MovesUpwardOnly()
        {
            _playerObj.transform.position = new Vector3(0f, 15f, 0f);
            for (int i = 0; i < 20; i++)
            {
                yield return null;
            }

            float climbedCamY = _cameraObj.transform.position.y;
            Assert.Greater(climbedCamY, 7f, "Camera should follow upward when player climbs above threshold.");

            _playerObj.transform.position = new Vector3(0f, 1f, 0f);
            for (int i = 0; i < 10; i++)
            {
                yield return null;
            }

            Assert.GreaterOrEqual(_cameraObj.transform.position.y, climbedCamY - 0.001f, "Camera must not drift downward when player falls.");
        }

        [UnityTest]
        public IEnumerator DeathReceiver_FiresOnceAndRunControllerResetsCleanly()
        {
            yield return null;

            int deathCount = 0;
            _deathReceiver.DeathTriggered += () => deathCount++;

            _playerObj.transform.position = new Vector3(0f, 18f, 0f);
            for (int i = 0; i < 10; i++)
            {
                yield return null;
            }

            _deathReceiver.RequestDeath();
            _deathReceiver.RequestDeath();

            yield return null;
            yield return null;

            Assert.AreEqual(1, deathCount, "Duplicate death requests before reset must be ignored.");
            Assert.IsFalse(_deathReceiver.IsDead, "Death state should be cleared after reset.");
            Assert.AreEqual(0.85f, _playerObj.transform.position.y, 0.05f, "Player should return to spawn Y after reset.");
            Assert.AreEqual(6f, _cameraObj.transform.position.y, 0.05f, "Camera should reset to initial Y.");
        }

        [UnityTest]
        public IEnumerator EndlessWorldGenerator_RecyclesWithoutGrowingPoolCount()
        {
            yield return null;
            int initialCreated = _generator.TotalCreatedPlatforms;

            for (float camY = 10f; camY <= 160f; camY += 10f)
            {
                _cameraObj.transform.position = new Vector3(0f, camY, -10f);
                yield return null;
            }

            Assert.AreEqual(initialCreated, _generator.TotalCreatedPlatforms, "Prewarmed pool should cover endless climbing without instantiating extra platforms.");
            Assert.Greater(_generator.ActiveChunkCount, 0);
        }
    }
}
