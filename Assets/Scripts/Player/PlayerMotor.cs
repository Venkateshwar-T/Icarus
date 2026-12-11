using System;
using Icarus.Configuration;
using Icarus.Input;
using Icarus.World;
using UnityEngine;

namespace Icarus.Player
{
    /// <summary>
    /// Owns player horizontal steering, automatic bounce on landing, spring/wind/stomp/boost launches, and Rigidbody2D velocity.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerMotor : MonoBehaviour
    {
        [SerializeField] private PlayerTuning tuning;
        [SerializeField] private PlayerInputReader inputReader;
        [SerializeField] private GroundCheck groundCheck;

        private Rigidbody2D _rb;
        private CapsuleCollider2D _capsuleCollider;
        private bool _isMovementFrozen;
        private bool _hasValidDependencies;
        private float _windTrailTimer;

        public bool IsGrounded => groundCheck != null && groundCheck.IsGrounded;
        public bool IsMovementFrozen => _isMovementFrozen;
        public bool IsThermalRiding => _windTrailTimer > 0f;
        public Vector2 CurrentVelocity => _rb != null ? _rb.linearVelocity : Vector2.zero;

        public event Action<Vector2> Bounced;
        public event Action<Vector2> SpringLaunched;
        public event Action<Vector2> WindLaunched;
        public event Action<Vector2> BoostLaunched;
        public event Action<Vector2> StompLaunched;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _capsuleCollider = GetComponent<CapsuleCollider2D>();
            _rb.freezeRotation = true;
            _hasValidDependencies = ValidateDependencies();
        }

        private void FixedUpdate()
        {
            if (!_hasValidDependencies || _isMovementFrozen)
            {
                return;
            }

            float dt = Time.fixedDeltaTime;
            Vector2 velocity = _rb.linearVelocity;

            bool grounded = groundCheck.Evaluate(tuning, velocity.y);
            if (grounded)
            {
                SnapFeetOntoLandedSurface(groundCheck.LastLandedCollider, ref velocity);

                bool triggeredSpring = TryResolvePlatformBounce(groundCheck.LastLandedCollider, out float springMult);
                if (triggeredSpring)
                {
                    velocity.y = tuning.JumpVelocity * springMult;
                    SpringLaunched?.Invoke(transform.position);
                }
                else
                {
                    velocity.y = tuning.JumpVelocity;
                    Bounced?.Invoke(transform.position);
                }
            }

            if (_windTrailTimer > 0f)
            {
                _windTrailTimer = Mathf.Max(0f, _windTrailTimer - dt);
            }

            float horizontalInput = inputReader.HorizontalInput;
            float targetSpeed = horizontalInput * tuning.MoveSpeed;
            bool hasMoveInput = Mathf.Abs(horizontalInput) > 0.01f;
            float baseRate = hasMoveInput ? tuning.GroundAcceleration : tuning.GroundDeceleration;
            float rate = grounded ? baseRate : baseRate * tuning.AirControlMultiplier;

            velocity.x = Mathf.MoveTowards(velocity.x, targetSpeed, rate * dt);

            _rb.gravityScale = velocity.y < 0f
                ? tuning.GravityScale * tuning.FallGravityMultiplier
                : tuning.GravityScale;

            if (velocity.y < -tuning.MaxFallSpeed)
            {
                velocity.y = -tuning.MaxFallSpeed;
            }

            _rb.linearVelocity = velocity;
        }

        /// <summary>
        /// Launches the player upward from off-screen bottom so the apex clears targetRiseHeight under active gravity.
        /// </summary>
        public void ApplyEntryJumpToTargetHeight(float targetRiseHeight)
        {
            if (_rb == null || tuning == null || _isMovementFrozen)
            {
                return;
            }

            float gravity = Mathf.Abs(Physics2D.gravity.y) * Mathf.Max(0.1f, tuning.GravityScale);
            float requiredVelocity = Mathf.Sqrt(2f * gravity * Mathf.Max(1f, targetRiseHeight));
            float clampedVelocity = Mathf.Clamp(requiredVelocity, tuning.JumpVelocity * 0.85f, tuning.JumpVelocity * 1.65f);
            LaunchFromEntryVelocity(clampedVelocity);
        }

        /// <summary>
        /// Launches the player upward from off-screen bottom onto the starting platform when starting from menu.
        /// </summary>
        public void ApplyEntryJump(float velocityMultiplier)
        {
            if (_rb == null || tuning == null || _isMovementFrozen)
            {
                return;
            }

            LaunchFromEntryVelocity(tuning.JumpVelocity * Mathf.Clamp(velocityMultiplier, 0.35f, 1.5f));
        }

        /// <summary>
        /// Immediately launches the player upward at a multiplier of normal bounce velocity.
        /// </summary>
        public void ApplyBoostLaunch(float multiplier)
        {
            if (TryLaunchUpward(multiplier))
            {
                BoostLaunched?.Invoke(transform.position);
            }
        }

        /// <summary>
        /// Rebounds the player upward after stomping an aerial foe.
        /// </summary>
        public void ApplyStompBounce(float multiplier)
        {
            if (TryLaunchUpward(multiplier))
            {
                StompLaunched?.Invoke(transform.position);
            }
        }

        /// <summary>
        /// Launches the player upward once when caught by a wind column gust.
        /// </summary>
        public void ApplyWindColumnThrow(float multiplier)
        {
            if (TryLaunchUpward(multiplier))
            {
                _windTrailTimer = 0.45f;
                WindLaunched?.Invoke(transform.position);
            }
        }

        private void LaunchFromEntryVelocity(float upwardVelocity)
        {
            _rb.position = transform.position;
            Vector2 velocity = _rb.linearVelocity;
            velocity.x = 0f;
            velocity.y = upwardVelocity;
            _rb.gravityScale = tuning.GravityScale;
            _rb.linearVelocity = velocity;
            Bounced?.Invoke(transform.position);
        }

        private bool TryLaunchUpward(float multiplier)
        {
            if (_rb == null || tuning == null || _isMovementFrozen)
            {
                return false;
            }

            Vector2 velocity = _rb.linearVelocity;
            velocity.y = Mathf.Max(velocity.y, tuning.JumpVelocity * Mathf.Max(1f, multiplier));
            _rb.gravityScale = tuning.GravityScale;
            _rb.linearVelocity = velocity;
            return true;
        }

        /// <summary>
        /// Shifts the player Transform and Rigidbody2D vertically during a world-origin rebase.
        /// </summary>
        public void RebasePosition(float deltaY)
        {
            Vector3 pos = transform.position;
            pos.y += deltaY;
            transform.position = pos;

            if (_rb != null)
            {
                RigidbodyInterpolation2D prev = _rb.interpolation;
                _rb.interpolation = RigidbodyInterpolation2D.None;
                _rb.position = new Vector2(pos.x, pos.y);
                Physics2D.SyncTransforms();
                _rb.interpolation = prev;
            }
        }

        /// <summary>
        /// Assigns dependencies at runtime (useful for tests).
        /// </summary>
        public void Initialize(PlayerTuning playerTuning, PlayerInputReader reader, GroundCheck check)
        {
            tuning = playerTuning;
            inputReader = reader;
            groundCheck = check;
            _hasValidDependencies = ValidateDependencies();
        }

        /// <summary>
        /// Freezes or unfreezes Rigidbody2D simulation control during run resets or game over.
        /// </summary>
        public void SetMovementFrozen(bool frozen)
        {
            _isMovementFrozen = frozen;
            if (frozen && _rb != null)
            {
                _rb.linearVelocity = Vector2.zero;
                _rb.simulated = false;
            }
            else if (!frozen && _rb != null)
            {
                _rb.simulated = true;
            }
        }

        /// <summary>
        /// Clears physics velocity for a clean run start.
        /// </summary>
        public void ResetMotorState()
        {
            _windTrailTimer = 0f;
            if (_rb != null)
            {
                _rb.position = transform.position;
                _rb.linearVelocity = Vector2.zero;
                _rb.angularVelocity = 0f;
                if (tuning != null)
                {
                    _rb.gravityScale = tuning.GravityScale;
                }
            }
        }

        private void SnapFeetOntoLandedSurface(Collider2D landedCollider, ref Vector2 velocity)
        {
            if (landedCollider == null || velocity.y > 0f)
            {
                return;
            }

            float feetOffset = _capsuleCollider != null
                ? -(_capsuleCollider.offset.y - _capsuleCollider.size.y * 0.5f)
                : -tuning.GroundCheckOffset.y;

            float alignedPlayerY = landedCollider.bounds.max.y + feetOffset;
            float currentY = _rb.position.y;

            // If GroundCheck caught the platform slightly above collider contact on a fast drop, seat feet flush before bounce.
            if (currentY > alignedPlayerY && currentY <= alignedPlayerY + 0.14f)
            {
                Vector2 snappedPos = new Vector2(_rb.position.x, alignedPlayerY);
                _rb.position = snappedPos;
                transform.position = new Vector3(snappedPos.x, snappedPos.y, 0f);
            }
        }

        private bool TryResolvePlatformBounce(Collider2D landedCollider, out float springMultiplier)
        {
            springMultiplier = 1f;
            if (landedCollider == null || !landedCollider.TryGetComponent(out Platform platform))
            {
                return false;
            }

            bool hitSpring = platform.HasSpringPad &&
                             Mathf.Abs(transform.position.x - platform.transform.position.x) <= platform.SpringHalfTriggerWidth;

            if (hitSpring)
            {
                springMultiplier = platform.SpringBoostMultiplier;
            }

            platform.OnPlayerBounced(hitSpring);
            return hitSpring;
        }

        private bool ValidateDependencies()
        {
            bool valid = true;

            if (tuning == null)
            {
                Debug.LogError($"{nameof(PlayerMotor)} on '{name}' is missing a {nameof(PlayerTuning)} reference.", this);
                valid = false;
            }

            if (inputReader == null)
            {
                Debug.LogError($"{nameof(PlayerMotor)} on '{name}' is missing a {nameof(PlayerInputReader)} reference.", this);
                valid = false;
            }

            if (groundCheck == null)
            {
                Debug.LogError($"{nameof(PlayerMotor)} on '{name}' is missing a {nameof(GroundCheck)} reference.", this);
                valid = false;
            }

            return valid;
        }

        private void OnDrawGizmosSelected()
        {
            if (tuning == null)
            {
                return;
            }

            Vector3 origin = groundCheck != null ? groundCheck.transform.position : transform.position;
            Gizmos.color = IsGrounded ? Color.green : Color.yellow;
            Gizmos.DrawWireCube(origin + (Vector3)tuning.GroundCheckOffset, (Vector3)tuning.GroundCheckSize);
        }
    }
}
