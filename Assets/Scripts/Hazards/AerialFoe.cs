using System;
using Icarus.Player;
using UnityEngine;

namespace Icarus.Hazards
{
    /// <summary>
    /// Patrolling sky enemy that harms on side/bottom contact but launches the player higher when stomped from above.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public class AerialFoe : MonoBehaviour
    {
        private const float StompMaxVerticalVelocity = 2.2f;
        private const float StompMinRelativeY = -0.18f;

        [SerializeField] private BoxCollider2D foeCollider;
        [SerializeField] private Transform visualTransform = null;
        [SerializeField] private SpriteRenderer visualRenderer = null;

        private Vector2 _anchorPosition;
        private float _patrolHalfRange = 1.6f;
        private float _patrolSpeed = 1.8f;
        private float _phase;
        private float _stompBounceMultiplier = 1.38f;
        private bool _defeated;

        public static event Action<Vector2> Stomped;

        private void Awake()
        {
            if (foeCollider == null)
            {
                foeCollider = GetComponent<BoxCollider2D>();
            }

            if (foeCollider != null)
            {
                foeCollider.isTrigger = true;
            }
        }

        private void FixedUpdate()
        {
            if (_defeated)
            {
                return;
            }

            float prevX = transform.position.x;
            _phase += Time.fixedDeltaTime * _patrolSpeed;
            float x = _anchorPosition.x + Mathf.Sin(_phase) * _patrolHalfRange;
            float y = _anchorPosition.y + Mathf.Sin(_phase * 2.1f) * 0.14f;
            transform.position = new Vector3(x, y, 0f);

            if (visualRenderer != null)
            {
                float dx = x - prevX;
                if (dx < -0.001f) visualRenderer.flipX = true;
                else if (dx > 0.001f) visualRenderer.flipX = false;
            }

            if (visualTransform != null)
            {
                float wiggleAngle = Mathf.Sin(_phase * 5.5f) * 8.5f;
                float jitterY = Mathf.Cos(_phase * 8.5f) * 0.045f;
                visualTransform.localRotation = Quaternion.Euler(0f, 0f, wiggleAngle);
                visualTransform.localPosition = new Vector3(0f, jitterY, 0f);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_defeated)
            {
                return;
            }

            PlayerMotor motor = FindComponent<PlayerMotor>(other);
            if (motor == null)
            {
                return;
            }

            PlayerPowerupState powerupState = FindComponent<PlayerPowerupState>(other);
            bool playerStomping = motor.CurrentVelocity.y <= StompMaxVerticalVelocity &&
                                  motor.transform.position.y >= transform.position.y + StompMinRelativeY;

            if (playerStomping)
            {
                DefeatWithStomp(motor);
                return;
            }

            if (powerupState != null && powerupState.TryAbsorbHazardHit(transform.position, out bool shouldShatter))
            {
                if (shouldShatter || powerupState.IsBoostLaunching)
                {
                    _defeated = true;
                    if (foeCollider != null) foeCollider.enabled = false;
                    Stomped?.Invoke(transform.position);
                    gameObject.SetActive(false);
                }
                else
                {
                    // Shield broke against side hit: disable foe cleanly so player doesn't double-trigger.
                    _defeated = true;
                    if (foeCollider != null) foeCollider.enabled = false;
                    gameObject.SetActive(false);
                }

                return;
            }

            PlayerDeathReceiver deathReceiver = FindComponent<PlayerDeathReceiver>(other);
            if (deathReceiver != null)
            {
                deathReceiver.RequestDeath();
            }
        }

        public void Configure(
            Vector2 centerPosition,
            float patrolHalfRange = 1.6f,
            float patrolSpeed = 1.8f,
            float phaseOffset = 0f,
            float stompBounceMultiplier = 1.38f)
        {
            _anchorPosition = centerPosition;
            _patrolHalfRange = Mathf.Max(0f, patrolHalfRange);
            _patrolSpeed = Mathf.Max(0f, patrolSpeed);
            _phase = phaseOffset;
            _stompBounceMultiplier = Mathf.Max(1.05f, stompBounceMultiplier);
            _defeated = false;

            float initialX = _anchorPosition.x + Mathf.Sin(_phase) * _patrolHalfRange;
            transform.SetPositionAndRotation(new Vector3(initialX, _anchorPosition.y, 0f), Quaternion.identity);

            if (foeCollider == null)
            {
                foeCollider = GetComponent<BoxCollider2D>();
            }

            if (foeCollider != null)
            {
                foeCollider.isTrigger = true;
                foeCollider.enabled = true;
            }

            if (visualTransform != null)
            {
                visualTransform.localPosition = Vector3.zero;
                visualTransform.localRotation = Quaternion.identity;
                visualTransform.localScale = new Vector3(1.45f, 1.45f, 1f);
            }
        }

        public void RebaseY(float deltaY)
        {
            _anchorPosition.y += deltaY;
            transform.position += new Vector3(0f, deltaY, 0f);
        }

        public void ResetForPool()
        {
            _defeated = false;
            if (visualTransform != null)
            {
                visualTransform.localPosition = Vector3.zero;
                visualTransform.localRotation = Quaternion.identity;
            }
            if (foeCollider != null)
            {
                foeCollider.enabled = false;
            }
        }

        private void DefeatWithStomp(PlayerMotor motor)
        {
            _defeated = true;
            if (foeCollider != null)
            {
                foeCollider.enabled = false;
            }

            motor.ApplyStompBounce(_stompBounceMultiplier);
            Stomped?.Invoke(transform.position);
            gameObject.SetActive(false);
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
