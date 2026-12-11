using System.Collections;
using Icarus.CameraControl;
using Icarus.Configuration;
using Icarus.Core;
using Icarus.Hazards;
using Icarus.Input;
using Icarus.Player;
using Icarus.Powerups;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Icarus.Tests.PlayMode
{
    public class PowerupAndFeedbackTests
    {
        private GameObject _playerObj;
        private Rigidbody2D _rb;
        private PlayerTuning _playerTuning;
        private InputActionAsset _actions;
        private PlayerMotor _motor;
        private PlayerPowerupState _powerups;
        private PlayerDeathReceiver _deathReceiver;
        private GameObject _cameraObj;
        private VerticalCameraFollow _cameraFollow;
        private CameraShake _cameraShake;
        private GameObject _hitStopObj;
        private HitStopController _hitStop;

        [SetUp]
        public void Setup()
        {
            _playerTuning = ScriptableObject.CreateInstance<PlayerTuning>();
            _actions = ScriptableObject.CreateInstance<InputActionAsset>();
            InputActionMap map = new InputActionMap("Gameplay");
            InputAction move = map.AddAction("Move", InputActionType.Value);
            move.expectedControlType = "Vector2";
            _actions.AddActionMap(map);

            _playerObj = new GameObject("TestPlayer");
            _playerObj.layer = 6;
            _rb = _playerObj.AddComponent<Rigidbody2D>();
            _rb.freezeRotation = true;
            _playerObj.AddComponent<CapsuleCollider2D>();

            PlayerInputReader reader = _playerObj.AddComponent<PlayerInputReader>();
            reader.SetInputActions(_actions);
            GroundCheck check = _playerObj.AddComponent<GroundCheck>();

            _motor = _playerObj.AddComponent<PlayerMotor>();
            _motor.Initialize(_playerTuning, reader, check);

            _powerups = _playerObj.AddComponent<PlayerPowerupState>();
            _powerups.Initialize(_playerTuning, _motor);

            _deathReceiver = _playerObj.AddComponent<PlayerDeathReceiver>();

            _cameraObj = new GameObject("TestCamera");
            _cameraFollow = _cameraObj.AddComponent<VerticalCameraFollow>();
            _cameraFollow.Initialize(_playerObj.transform, 6f);
            _cameraShake = _cameraObj.AddComponent<CameraShake>();

            _hitStopObj = new GameObject("TestHitStop");
            _hitStop = _hitStopObj.AddComponent<HitStopController>();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (_hitStopObj != null) Object.Destroy(_hitStopObj);
            if (_cameraObj != null) Object.Destroy(_cameraObj);
            if (_playerObj != null) Object.Destroy(_playerObj);
            if (_playerTuning != null) Object.Destroy(_playerTuning);
            if (_actions != null) Object.Destroy(_actions);
        }

        [UnityTest]
        public IEnumerator BoostJumpPowerup_LaunchesPlayerAboveNormalJumpVelocity()
        {
            yield return null;
            _powerups.GrantPowerup(PowerupType.BoostJump);

            Assert.GreaterOrEqual(_rb.linearVelocity.y, _playerTuning.JumpVelocity * _playerTuning.BoostJumpMultiplier - 0.1f);
            Assert.IsTrue(_powerups.IsBoostLaunching);
        }

        [UnityTest]
        public IEnumerator ShieldPowerup_AbsorbsOneHazardHitWithoutDeath()
        {
            yield return null;
            _powerups.GrantPowerup(PowerupType.Shield);
            Assert.IsTrue(_powerups.HasShield);

            GameObject hazardObj = new GameObject("TestHazard");
            hazardObj.layer = 8;
            hazardObj.transform.position = _playerObj.transform.position;
            BoxCollider2D col = hazardObj.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = Vector2.one;
            hazardObj.AddComponent<HazardDamage>();

            yield return new WaitForFixedUpdate();
            yield return null;
            Object.Destroy(hazardObj);

            Assert.IsFalse(_powerups.HasShield, "Shield should be consumed after absorbing one hit.");
            Assert.IsFalse(_deathReceiver.IsDead, "Player should survive the absorbed hit.");
            Assert.IsTrue(_powerups.HasPostHitGrace, "Post-hit grace frames should activate after shield break.");
        }

        [UnityTest]
        public IEnumerator InvincibilityPowerup_ShattersHazardAndExpiresCleanly()
        {
            yield return null;
            _powerups.GrantPowerup(PowerupType.Invincibility);
            Assert.IsTrue(_powerups.IsInvincible);

            bool absorbed = _powerups.TryAbsorbHazardHit(Vector2.zero, out bool shatter);
            Assert.IsTrue(absorbed);
            Assert.IsTrue(shatter);
            Assert.IsFalse(_deathReceiver.IsDead);

            _powerups.ResetPowerups();
            Assert.IsFalse(_powerups.IsInvincible);
        }

        [UnityTest]
        public IEnumerator CameraShake_AddsTraumaAndDecaysBackToRest()
        {
            _cameraShake.AddTrauma(0.8f);
            Assert.AreEqual(0.8f, _cameraShake.CurrentTrauma, 0.001f);

            for (int i = 0; i < 60; i++)
            {
                yield return null;
            }

            Assert.Less(_cameraShake.CurrentTrauma, 0.8f);
            _cameraShake.ClearTrauma();
            Assert.AreEqual(0f, _cameraShake.CurrentTrauma);
        }

        [UnityTest]
        public IEnumerator HitStopController_RestoresTimeScaleInRealTime()
        {
            _hitStop.TriggerHitStop(0.05f, 0.05f);
            Assert.AreEqual(0.05f, Time.timeScale, 0.001f);

            yield return new WaitForSecondsRealtime(0.08f);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);
        }
    }
}
