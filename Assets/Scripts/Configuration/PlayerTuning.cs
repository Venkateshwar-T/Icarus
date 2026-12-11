using UnityEngine;

namespace Icarus.Configuration
{
    /// <summary>
    /// Designer-editable horizontal steering, auto-bounce jump, ground-check, and powerup tuning values.
    /// </summary>
    [CreateAssetMenu(fileName = "PlayerTuning", menuName = "Icarus/Player Tuning")]
    public class PlayerTuning : ScriptableObject
    {
        [Header("Horizontal Movement")]
        [SerializeField, Min(0f)] private float moveSpeed = 7.8f;
        [SerializeField, Min(0f)] private float groundAcceleration = 75f;
        [SerializeField, Min(0f)] private float groundDeceleration = 85f;
        [SerializeField, Range(0f, 1.5f)] private float airControlMultiplier = 0.92f;

        [Header("Auto-Jump & Gravity")]
        [SerializeField, Min(0f)] private float jumpVelocity = 20.5f;
        [SerializeField, Min(0.1f)] private float gravityScale = 4.0f;
        [SerializeField, Min(1f)] private float fallGravityMultiplier = 1.75f;
        [SerializeField, Min(1f)] private float maxFallSpeed = 26f;

        [Header("Ground Check")]
        [SerializeField] private Vector2 groundCheckOffset = new Vector2(0f, -0.5f);
        [SerializeField] private Vector2 groundCheckSize = new Vector2(0.55f, 0.1f);
        [SerializeField, Min(0f)] private float upwardPassThroughVelocityThreshold = 0.05f;

        [Header("Powerups")]
        [SerializeField, Min(1f)] private float boostJumpMultiplier = 2.85f;
        [SerializeField, Min(0f)] private float boostLaunchGraceDuration = 1.65f;
        [SerializeField, Min(0.5f)] private float invincibilityDuration = 5f;
        [SerializeField, Min(0.1f)] private float shieldBreakGraceDuration = 0.85f;

        public float MoveSpeed => moveSpeed;
        public float GroundAcceleration => groundAcceleration;
        public float GroundDeceleration => groundDeceleration;
        public float AirControlMultiplier => airControlMultiplier;

        public float JumpVelocity => jumpVelocity;
        public float GravityScale => gravityScale;
        public float FallGravityMultiplier => fallGravityMultiplier;
        public float MaxFallSpeed => maxFallSpeed;

        public Vector2 GroundCheckOffset => groundCheckOffset;
        public Vector2 GroundCheckSize => groundCheckSize;
        public float UpwardPassThroughVelocityThreshold => upwardPassThroughVelocityThreshold;

        public float BoostJumpMultiplier => boostJumpMultiplier;
        public float BoostLaunchGraceDuration => boostLaunchGraceDuration;
        public float InvincibilityDuration => invincibilityDuration;
        public float ShieldBreakGraceDuration => shieldBreakGraceDuration;

        /// <summary>
        /// Computes the theoretical apex height in world units under rise gravity.
        /// </summary>
        public float ComputeMaxJumpHeight()
        {
            float gravity = Mathf.Abs(Physics2D.gravity.y) * gravityScale;
            if (gravity <= 0.0001f)
            {
                return 0f;
            }

            return (jumpVelocity * jumpVelocity) / (2f * gravity);
        }

        private void OnValidate()
        {
            moveSpeed = Mathf.Max(0f, moveSpeed);
            groundAcceleration = Mathf.Max(0f, groundAcceleration);
            groundDeceleration = Mathf.Max(0f, groundDeceleration);
            airControlMultiplier = Mathf.Clamp(airControlMultiplier, 0f, 1.5f);
            jumpVelocity = Mathf.Max(0f, jumpVelocity);
            gravityScale = Mathf.Max(0.1f, gravityScale);
            fallGravityMultiplier = Mathf.Max(1f, fallGravityMultiplier);
            maxFallSpeed = Mathf.Max(1f, maxFallSpeed);
            groundCheckSize = new Vector2(
                Mathf.Max(0.05f, groundCheckSize.x),
                Mathf.Max(0.02f, groundCheckSize.y));
            upwardPassThroughVelocityThreshold = Mathf.Max(0f, upwardPassThroughVelocityThreshold);
            boostJumpMultiplier = Mathf.Max(1f, boostJumpMultiplier);
            boostLaunchGraceDuration = Mathf.Max(0f, boostLaunchGraceDuration);
            invincibilityDuration = Mathf.Max(0.5f, invincibilityDuration);
            shieldBreakGraceDuration = Mathf.Max(0.1f, shieldBreakGraceDuration);
        }
    }
}
