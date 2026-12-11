using System.Collections;
using Icarus.Configuration;
using Icarus.Input;
using Icarus.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Icarus.Tests.PlayMode
{
    public class PlayerMovementTests : InputTestFixture
    {
        private const int PlatformLayer = 7;
        private const int HazardLayer = 8;

        private GameObject _playerObject;
        private GameObject _platformObject;
        private PlayerTuning _tuning;
        private InputActionAsset _actions;
        private Keyboard _keyboard;
        private Rigidbody2D _rb;
        private GroundCheck _groundCheck;
        private PlayerMotor _motor;

        [SetUp]
        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();

            _tuning = ScriptableObject.CreateInstance<PlayerTuning>();

            _actions = ScriptableObject.CreateInstance<InputActionAsset>();
            InputActionMap gameplayMap = new InputActionMap("Gameplay");
            InputAction moveAction = gameplayMap.AddAction("Move", InputActionType.Value);
            moveAction.expectedControlType = "Vector2";
            moveAction.AddCompositeBinding("2DVector")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            _actions.AddActionMap(gameplayMap);

            _platformObject = new GameObject("TestPlatform");
            _platformObject.layer = PlatformLayer;
            _platformObject.transform.position = new Vector3(0f, 0f, 0f);
            BoxCollider2D platformCollider = _platformObject.AddComponent<BoxCollider2D>();
            platformCollider.size = new Vector2(6f, 0.35f);
            platformCollider.usedByEffector = true;
            PlatformEffector2D effector = _platformObject.AddComponent<PlatformEffector2D>();
            effector.useOneWay = true;

            _playerObject = new GameObject("TestPlayer");
            _playerObject.layer = 6;
            _playerObject.transform.position = new Vector3(0f, 0.85f, 0f);
            _rb = _playerObject.AddComponent<Rigidbody2D>();
            _rb.freezeRotation = true;
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            CapsuleCollider2D playerCollider = _playerObject.AddComponent<CapsuleCollider2D>();
            playerCollider.size = new Vector2(0.65f, 1f);

            PlayerInputReader reader = _playerObject.AddComponent<PlayerInputReader>();
            reader.SetInputActions(_actions);

            _groundCheck = _playerObject.AddComponent<GroundCheck>();
            _groundCheck.SetPlatformLayerMask(1 << PlatformLayer);

            _motor = _playerObject.AddComponent<PlayerMotor>();
            _motor.Initialize(_tuning, reader, _groundCheck);
        }

        [TearDown]
        public override void TearDown()
        {
            if (_playerObject != null) Object.Destroy(_playerObject);
            if (_platformObject != null) Object.Destroy(_platformObject);
            if (_tuning != null) Object.Destroy(_tuning);
            if (_actions != null) Object.Destroy(_actions);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator Player_AutoJumpsOnLandingAndDoesNotStayGroundedWhileRising()
        {
            bool sawUpwardBounce = false;
            for (int i = 0; i < 30; i++)
            {
                yield return new WaitForFixedUpdate();
                if (_rb.linearVelocity.y > 1f)
                {
                    sawUpwardBounce = true;
                    break;
                }
            }

            Assert.IsTrue(sawUpwardBounce, "Player should automatically bounce upward upon landing on the platform.");
            Assert.IsFalse(_motor.IsGrounded, "GroundCheck must return false while rising.");
        }

        [UnityTest]
        public IEnumerator Player_SteersHorizontallyInAirWithKeyboard()
        {
            Press(_keyboard.dKey);
            yield return WaitFixedSteps(8);
            Release(_keyboard.dKey);

            Assert.Greater(_rb.linearVelocity.x, 1f, "Holding right should accelerate the player horizontally.");
        }

        [UnityTest]
        public IEnumerator GroundCheck_IgnoresNonPlatformLayer()
        {
            _platformObject.layer = HazardLayer;
            yield return WaitFixedSteps(4);

            bool grounded = _groundCheck.Evaluate(_tuning, 0f);
            Assert.IsFalse(grounded, "GroundCheck must ignore non-Platform layers such as Hazard.");
        }

        private static IEnumerator WaitFixedSteps(int steps)
        {
            for (int i = 0; i < steps; i++)
            {
                yield return new WaitForFixedUpdate();
            }
        }
    }
}
