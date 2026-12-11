using Icarus.Player;
using UnityEngine;

namespace Icarus.Hazards
{
    /// <summary>
    /// Detects trigger contact with the player, checks Shield/Invincibility absorption, and requests death when vulnerable.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider2D))]
    public class HazardDamage : MonoBehaviour
    {
        [SerializeField] private Collider2D hazardCollider;
        [SerializeField] private Transform visualTransform = null;
        [SerializeField] private bool onlyHitWhenLandingFromAbove = false;
        [SerializeField] private float topSurfaceOffset = 0.05f;

        private bool _isTriggered;

        private void Awake()
        {
            if (hazardCollider == null)
            {
                hazardCollider = GetComponent<Collider2D>();
            }

            if (hazardCollider != null)
            {
                hazardCollider.isTrigger = true;
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryResolvePlayerHit(other);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            TryResolvePlayerHit(other);
        }

        private void TryResolvePlayerHit(Collider2D other)
        {
            if (_isTriggered)
            {
                return;
            }

            if (onlyHitWhenLandingFromAbove)
            {
                PlayerMotor motor = FindComponent<PlayerMotor>(other);
                if (motor == null)
                {
                    return;
                }

                // Ignore when jumping upward from below or when player center is still underneath the hazard top surface.
                if (motor.CurrentVelocity.y > 0.05f || motor.transform.position.y < transform.position.y + topSurfaceOffset)
                {
                    return;
                }
            }

            PlayerPowerupState powerupState = FindComponent<PlayerPowerupState>(other);
            if (powerupState != null && powerupState.TryAbsorbHazardHit(transform.position, out bool shouldShatterHazard))
            {
                _isTriggered = true;
                if (hazardCollider != null)
                {
                    hazardCollider.enabled = false;
                }

                if (shouldShatterHazard)
                {
                    gameObject.SetActive(false);
                }

                return;
            }

            PlayerDeathReceiver receiver = FindComponent<PlayerDeathReceiver>(other);
            if (receiver != null)
            {
                _isTriggered = true;
                receiver.RequestDeath();
            }
        }

        /// <summary>
        /// Places and activates a fixed-size hazard when acquired from a pool.
        /// </summary>
        public void Configure(Vector2 worldPosition, bool? topOnly = null)
        {
            _isTriggered = false;
            if (topOnly.HasValue)
            {
                onlyHitWhenLandingFromAbove = topOnly.Value;
            }

            transform.SetPositionAndRotation(new Vector3(worldPosition.x, worldPosition.y, 0f), Quaternion.identity);

            if (hazardCollider == null)
            {
                hazardCollider = GetComponent<Collider2D>();
            }

            if (hazardCollider != null)
            {
                hazardCollider.isTrigger = true;
                hazardCollider.enabled = true;
            }
        }

        /// <summary>
        /// Places and sizes a box-shaped hazard (such as a TrapPlatform) when acquired from a pool.
        /// </summary>
        public void ConfigureSized(Vector2 worldPosition, float width, float height, bool? topOnly = null)
        {
            Configure(worldPosition, topOnly);

            if (hazardCollider is BoxCollider2D box)
            {
                box.size = new Vector2(width, height);
            }

            if (visualTransform != null)
            {
                visualTransform.localScale = new Vector3(width, height, 1f);
            }
        }

        /// <summary>
        /// Clears collider state before returning to the pool.
        /// </summary>
        public void ResetForPool()
        {
            _isTriggered = false;
            if (hazardCollider != null)
            {
                hazardCollider.enabled = false;
            }
        }

        private static T FindComponent<T>(Collider2D col) where T : Component
        {
            if (col.TryGetComponent(out T component))
            {
                return component;
            }

            if (col.attachedRigidbody != null && col.attachedRigidbody.TryGetComponent(out component))
            {
                return component;
            }

            return null;
        }
    }
}
