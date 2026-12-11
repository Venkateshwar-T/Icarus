using System;
using Icarus.Configuration;
using Icarus.Powerups;
using UnityEngine;

namespace Icarus.Player
{
    /// <summary>
    /// Tracks active player powerup states (Boosted Jump launch grace, Shield, Invincibility) and resolves hazard hits.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerPowerupState : MonoBehaviour
    {
        [SerializeField] private PlayerTuning tuning;
        [SerializeField] private PlayerMotor playerMotor;
        [SerializeField] private GameObject shieldVisual = null;
        [SerializeField] private GameObject invincibilityAuraVisual = null;
        [SerializeField] private SpriteRenderer invincibilityAuraRenderer = null;

        private float _invincibilityTimer;
        private float _boostGraceTimer;
        private float _postHitGraceTimer;

        public bool HasShield { get; private set; }
        public bool IsInvincible => _invincibilityTimer > 0f;
        public bool IsBoostLaunching => _boostGraceTimer > 0f;
        public bool HasPostHitGrace => _postHitGraceTimer > 0f;
        public float InvincibilityRemainingNormalized => tuning != null && tuning.InvincibilityDuration > 0f
            ? Mathf.Clamp01(_invincibilityTimer / tuning.InvincibilityDuration)
            : 0f;

        public event Action<PowerupType> PowerupActivated;
        public event Action<Vector2> ShieldBroken;
        public event Action<Vector2> HazardShattered;

        private void Awake()
        {
            RefreshVisualStates();
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (_boostGraceTimer > 0f)
            {
                _boostGraceTimer = Mathf.Max(0f, _boostGraceTimer - dt);
            }

            if (_postHitGraceTimer > 0f)
            {
                _postHitGraceTimer = Mathf.Max(0f, _postHitGraceTimer - dt);
            }

            if (_invincibilityTimer > 0f)
            {
                _invincibilityTimer = Mathf.Max(0f, _invincibilityTimer - dt);
                UpdateInvincibilityAuraPulse();
                if (_invincibilityTimer <= 0f)
                {
                    RefreshVisualStates();
                }
            }
        }

        /// <summary>
        /// Assigns dependencies at runtime (useful for tests).
        /// </summary>
        public void Initialize(PlayerTuning playerTuning, PlayerMotor motor)
        {
            tuning = playerTuning;
            playerMotor = motor;
            ResetPowerups();
        }

        /// <summary>
        /// Grants the matching powerup effect to the player.
        /// </summary>
        public void GrantPowerup(PowerupType type)
        {
            if (tuning == null)
            {
                return;
            }

            switch (type)
            {
                case PowerupType.BoostJump:
                    _boostGraceTimer = tuning.BoostLaunchGraceDuration;
                    if (playerMotor != null)
                    {
                        playerMotor.ApplyBoostLaunch(tuning.BoostJumpMultiplier);
                    }
                    break;

                case PowerupType.Shield:
                    HasShield = true;
                    RefreshVisualStates();
                    break;

                case PowerupType.Invincibility:
                    _invincibilityTimer = tuning.InvincibilityDuration;
                    RefreshVisualStates();
                    break;
            }

            PowerupActivated?.Invoke(type);
        }

        /// <summary>
        /// Attempts to neutralize a hazard collision via Invincibility, Boost launch grace, Shield, or post-hit grace.
        /// </summary>
        public bool TryAbsorbHazardHit(Vector2 hitPosition, out bool shouldShatterHazard)
        {
            shouldShatterHazard = false;

            if (IsInvincible)
            {
                shouldShatterHazard = true;
                HazardShattered?.Invoke(hitPosition);
                return true;
            }

            if (IsBoostLaunching || HasPostHitGrace)
            {
                return true;
            }

            if (HasShield)
            {
                HasShield = false;
                _postHitGraceTimer = tuning != null ? tuning.ShieldBreakGraceDuration : 0.85f;
                RefreshVisualStates();
                ShieldBroken?.Invoke(hitPosition);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Clears all active powerups and grace timers for a fresh run.
        /// </summary>
        public void ResetPowerups()
        {
            HasShield = false;
            _invincibilityTimer = 0f;
            _boostGraceTimer = 0f;
            _postHitGraceTimer = 0f;
            RefreshVisualStates();
        }

        private void RefreshVisualStates()
        {
            if (shieldVisual != null)
            {
                shieldVisual.SetActive(HasShield);
            }

            if (invincibilityAuraVisual != null)
            {
                invincibilityAuraVisual.SetActive(IsInvincible);
            }
        }

        private void UpdateInvincibilityAuraPulse()
        {
            if (invincibilityAuraVisual == null)
            {
                return;
            }

            float pulseSpeed = _invincibilityTimer <= 1.5f ? 18f : 7f;
            float alpha = 0.35f + 0.35f * Mathf.Sin(Time.time * pulseSpeed);
            if (invincibilityAuraRenderer != null)
            {
                Color c = invincibilityAuraRenderer.color;
                c.a = alpha;
                invincibilityAuraRenderer.color = c;
            }
        }
    }
}
