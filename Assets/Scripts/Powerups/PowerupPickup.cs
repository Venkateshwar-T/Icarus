using System;
using Icarus.Player;
using UnityEngine;

namespace Icarus.Powerups
{
    public enum PowerupType
    {
        BoostJump = 0,
        Shield = 1,
        Invincibility = 2
    }

    /// <summary>
    /// Pooled collectible pickup that grants Boosted Jump, Shield, or Invincibility on player trigger contact.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider2D))]
    public class PowerupPickup : MonoBehaviour
    {
        [SerializeField] private Collider2D pickupCollider;
        [SerializeField] private Transform visualTransform = null;
        [SerializeField] private SpriteRenderer visualRenderer = null;
        [SerializeField] private Sprite boostSprite = null;
        [SerializeField] private Sprite shieldSprite = null;
        [SerializeField] private Sprite invincibleSprite = null;

        private PowerupType _type;
        private Vector3 _baseLocalVisualPos;
        private Vector3 _baseLocalVisualScale = new Vector3(0.65f, 0.65f, 1f);
        private bool _collected;

        public PowerupType Type => _type;
        public static event Action<PowerupType, Vector2> Collected;

        private void Awake()
        {
            if (pickupCollider == null)
            {
                pickupCollider = GetComponent<Collider2D>();
            }

            if (pickupCollider != null)
            {
                pickupCollider.isTrigger = true;
            }

            if (visualTransform != null)
            {
                _baseLocalVisualPos = visualTransform.localPosition;
                _baseLocalVisualScale = visualTransform.localScale;
            }
        }

        private void Update()
        {
            if (_collected || visualTransform == null)
            {
                return;
            }

            float bobSpeed = _type == PowerupType.BoostJump ? 7f : 4.5f;
            float bobAmp = _type == PowerupType.BoostJump ? 0.14f : 0.08f;
            float bob = Mathf.Sin(Time.time * bobSpeed) * bobAmp;
            visualTransform.localPosition = _baseLocalVisualPos + new Vector3(0f, bob, 0f);

            if (_type == PowerupType.BoostJump)
            {
                float pulse = 1f + 0.12f * Mathf.Sin(Time.time * 8f);
                visualTransform.localScale = new Vector3(
                    _baseLocalVisualScale.x * 1.35f * pulse,
                    _baseLocalVisualScale.y * 1.45f * pulse,
                    1f);
            }
            else
            {
                visualTransform.localScale = _baseLocalVisualScale;
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_collected)
            {
                return;
            }

            PlayerPowerupState powerupState = null;
            if (!other.TryGetComponent(out powerupState) && other.attachedRigidbody != null)
            {
                other.attachedRigidbody.TryGetComponent(out powerupState);
            }

            if (powerupState == null)
            {
                return;
            }

            _collected = true;
            if (pickupCollider != null)
            {
                pickupCollider.enabled = false;
            }

            powerupState.GrantPowerup(_type);
            Collected?.Invoke(_type, transform.position);
            gameObject.SetActive(false);
        }

        /// <summary>
        /// Places and styles the pickup when acquired from the world generator pool.
        /// </summary>
        public void Configure(PowerupType type, Vector2 worldPosition)
        {
            _type = type;
            _collected = false;
            transform.SetPositionAndRotation(new Vector3(worldPosition.x, worldPosition.y, 0f), Quaternion.identity);

            if (pickupCollider == null)
            {
                pickupCollider = GetComponent<Collider2D>();
            }

            if (pickupCollider != null)
            {
                pickupCollider.isTrigger = true;
                pickupCollider.enabled = true;
            }

            if (visualTransform != null)
            {
                visualTransform.localPosition = _baseLocalVisualPos;
            }

            ApplyVisualStyle(type);
        }

        /// <summary>
        /// Resets state cleanly before returning to the object pool.
        /// </summary>
        public void ResetForPool()
        {
            _collected = false;
            if (pickupCollider != null)
            {
                pickupCollider.enabled = false;
            }
        }

        private void ApplyVisualStyle(PowerupType type)
        {
            if (visualRenderer == null)
            {
                return;
            }

            switch (type)
            {
                case PowerupType.BoostJump:
                    if (boostSprite != null) visualRenderer.sprite = boostSprite;
                    visualRenderer.color = new Color(0.22f, 1f, 0.55f, 1f);
                    break;
                case PowerupType.Shield:
                    if (shieldSprite != null) visualRenderer.sprite = shieldSprite;
                    visualRenderer.color = new Color(0.32f, 0.78f, 1f, 1f);
                    break;
                case PowerupType.Invincibility:
                    if (invincibleSprite != null) visualRenderer.sprite = invincibleSprite;
                    visualRenderer.color = new Color(1f, 0.85f, 0.2f, 1f);
                    break;
            }
        }
    }
}
