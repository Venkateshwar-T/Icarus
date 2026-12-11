using System.Collections;
using UnityEngine;

namespace Icarus.Player
{
    /// <summary>
    /// Drives child visual squash-and-stretch, jump/flight sprite states, facing flip, velocity lean, boost trail, and flashes without touching physics.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerVisualFeedback : MonoBehaviour
    {
        [SerializeField] private Transform visualTransform = null;
        [SerializeField] private SpriteRenderer visualRenderer = null;
        [SerializeField] private PlayerMotor playerMotor = null;
        [SerializeField] private PlayerPowerupState powerupState = null;
        [SerializeField] private TrailRenderer boostTrail = null;
        [SerializeField] private Sprite idleSprite = null;
        [SerializeField] private Sprite jumpFlightSprite = null;
        [SerializeField, Min(0.05f)] private float jumpFlapInterval = 0.14f;
        [SerializeField] private float maxLeanDegrees = 12f;
        [SerializeField] private float leanVelocityFactor = 1.5f;

        private Color _baseColor = Color.white;
        private Vector3 _baseLocalPosition = Vector3.zero;
        private Vector3 _baseScale = Vector3.one;
        private Coroutine _scaleCoroutine;
        private Coroutine _flashCoroutine;
        private bool _isSpecialFlight;
        private float _jumpAnimTimer;

        public bool IsSpecialFlightActive => _isSpecialFlight;

        private void Awake()
        {
            if (visualTransform != null)
            {
                _baseLocalPosition = visualTransform.localPosition;
                _baseScale = visualTransform.localScale;
            }

            if (visualRenderer != null)
            {
                _baseColor = visualRenderer.color;
            }

            if (boostTrail != null)
            {
                boostTrail.emitting = false;
            }
        }

        private void OnEnable()
        {
            if (playerMotor != null)
            {
                playerMotor.Bounced -= HandleNormalJump;
                playerMotor.Bounced += HandleNormalJump;
                playerMotor.StompLaunched -= HandleNormalJump;
                playerMotor.StompLaunched += HandleNormalJump;
                playerMotor.SpringLaunched -= HandleSpecialFlight;
                playerMotor.SpringLaunched += HandleSpecialFlight;
                playerMotor.WindLaunched -= HandleSpecialFlight;
                playerMotor.WindLaunched += HandleSpecialFlight;
                playerMotor.BoostLaunched -= HandleSpecialFlight;
                playerMotor.BoostLaunched += HandleSpecialFlight;
            }
        }

        private void OnDisable()
        {
            if (playerMotor != null)
            {
                playerMotor.Bounced -= HandleNormalJump;
                playerMotor.StompLaunched -= HandleNormalJump;
                playerMotor.SpringLaunched -= HandleSpecialFlight;
                playerMotor.WindLaunched -= HandleSpecialFlight;
                playerMotor.BoostLaunched -= HandleSpecialFlight;
            }
        }

        private void LateUpdate()
        {
            if (visualTransform == null || playerMotor == null)
            {
                return;
            }

            Vector2 vel = playerMotor.CurrentVelocity;
            float targetTilt = Mathf.Clamp(-vel.x * leanVelocityFactor, -maxLeanDegrees, maxLeanDegrees);
            Quaternion targetRotation = Quaternion.Euler(0f, 0f, targetTilt);
            visualTransform.localRotation = Quaternion.Slerp(visualTransform.localRotation, targetRotation, 14f * Time.deltaTime);

            if (visualRenderer != null)
            {
                if (vel.x < -0.25f) visualRenderer.flipX = true;
                else if (vel.x > 0.25f) visualRenderer.flipX = false;

                UpdateCharacterSprite(vel);
            }

            if (boostTrail != null)
            {
                bool shouldEmit = (powerupState != null && powerupState.IsBoostLaunching) ||
                                  playerMotor.IsThermalRiding ||
                                  vel.y > 22f;
                boostTrail.emitting = shouldEmit && !playerMotor.IsMovementFrozen;
            }
        }

        public void SetAnimationSprites(Sprite idle, Sprite jumpFlight)
        {
            idleSprite = idle;
            jumpFlightSprite = jumpFlight;
            if (visualRenderer != null && idleSprite != null)
            {
                visualRenderer.sprite = idleSprite;
            }
        }

        public void PlayBounceSquash()
        {
            PlayScalePop(new Vector3(1.28f, 0.72f, 1f), 0.18f);
        }

        public void PlayBoostStretch()
        {
            PlayScalePop(new Vector3(0.76f, 1.32f, 1f), 0.26f);
            PlayFlash(new Color(0.45f, 1f, 0.72f, 1f), 0.18f);
        }

        public void PlayPickupPop(Color flashColor)
        {
            PlayScalePop(new Vector3(1.22f, 1.22f, 1f), 0.18f);
            PlayFlash(flashColor, 0.16f);
        }

        public void PlayFlash(Color flashColor, float duration = 0.14f)
        {
            if (visualRenderer == null || !gameObject.activeInHierarchy)
            {
                return;
            }

            if (_flashCoroutine != null)
            {
                StopCoroutine(_flashCoroutine);
            }

            _flashCoroutine = StartCoroutine(AnimateFlash(flashColor, duration));
        }

        public void ClearTrail()
        {
            if (boostTrail != null)
            {
                boostTrail.Clear();
            }
        }

        public void ResetVisuals()
        {
            _isSpecialFlight = false;
            _jumpAnimTimer = 0f;

            if (_scaleCoroutine != null)
            {
                StopCoroutine(_scaleCoroutine);
                _scaleCoroutine = null;
            }

            if (_flashCoroutine != null)
            {
                StopCoroutine(_flashCoroutine);
                _flashCoroutine = null;
            }

            if (visualTransform != null)
            {
                visualTransform.localPosition = _baseLocalPosition;
                visualTransform.localScale = _baseScale;
                visualTransform.localRotation = Quaternion.identity;
            }

            if (visualRenderer != null)
            {
                visualRenderer.color = _baseColor;
                visualRenderer.flipX = false;
                if (idleSprite != null)
                {
                    visualRenderer.sprite = idleSprite;
                }
            }

            if (boostTrail != null)
            {
                boostTrail.emitting = false;
                boostTrail.Clear();
            }
        }

        private void HandleNormalJump(Vector2 _)
        {
            _isSpecialFlight = false;
            _jumpAnimTimer = 0f;
        }

        private void HandleSpecialFlight(Vector2 _)
        {
            _isSpecialFlight = true;
        }

        private void UpdateCharacterSprite(Vector2 velocity)
        {
            if (idleSprite == null || jumpFlightSprite == null)
            {
                return;
            }

            bool powerupFlight = powerupState != null && powerupState.IsBoostLaunching;
            bool thermalFlight = playerMotor.IsThermalRiding;
            if (powerupFlight || thermalFlight)
            {
                _isSpecialFlight = true;
            }
            else if (_isSpecialFlight && velocity.y <= -0.5f)
            {
                _isSpecialFlight = false;
            }

            Sprite desired;
            if (_isSpecialFlight)
            {
                desired = jumpFlightSprite;
            }
            else if (velocity.y > 1.2f)
            {
                _jumpAnimTimer += Time.deltaTime;
                int frame = Mathf.FloorToInt(_jumpAnimTimer / Mathf.Max(0.05f, jumpFlapInterval)) & 1;
                desired = frame == 0 ? jumpFlightSprite : idleSprite;
            }
            else
            {
                desired = idleSprite;
            }

            if (visualRenderer.sprite != desired)
            {
                visualRenderer.sprite = desired;
            }
        }

        private void PlayScalePop(Vector3 scaleMultiplier, float duration)
        {
            if (visualTransform == null || !gameObject.activeInHierarchy)
            {
                return;
            }

            if (_scaleCoroutine != null)
            {
                StopCoroutine(_scaleCoroutine);
            }

            Vector3 startScale = new Vector3(
                _baseScale.x * scaleMultiplier.x,
                _baseScale.y * scaleMultiplier.y,
                _baseScale.z * scaleMultiplier.z);
            _scaleCoroutine = StartCoroutine(AnimateScalePop(startScale, duration));
        }

        private IEnumerator AnimateScalePop(Vector3 startScale, float duration)
        {
            ApplyScaleKeepingFeetAnchored(startScale);
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                float k = Mathf.Clamp01(elapsed / duration);
                ApplyScaleKeepingFeetAnchored(Vector3.LerpUnclamped(startScale, _baseScale, EaseOutBack(k)));
                yield return null;
            }

            visualTransform.localScale = _baseScale;
            visualTransform.localPosition = _baseLocalPosition;
            _scaleCoroutine = null;
        }

        private void ApplyScaleKeepingFeetAnchored(Vector3 scale)
        {
            visualTransform.localScale = scale;

            // Keep the bottom of the sprite anchored when squashing so the character stays flush on the platform.
            float feetShiftY = scale.y < _baseScale.y
                ? -0.5f * (_baseScale.y - scale.y)
                : 0f;
            visualTransform.localPosition = new Vector3(
                _baseLocalPosition.x,
                _baseLocalPosition.y + feetShiftY,
                _baseLocalPosition.z);
        }

        private IEnumerator AnimateFlash(Color flashColor, float duration)
        {
            visualRenderer.color = flashColor;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(elapsed / duration);
                visualRenderer.color = Color.Lerp(flashColor, _baseColor, k);
                yield return null;
            }

            visualRenderer.color = _baseColor;
            _flashCoroutine = null;
        }

        private static float EaseOutBack(float k)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float m = k - 1f;
            return 1f + c3 * m * m * m + c1 * m * m;
        }
    }
}
