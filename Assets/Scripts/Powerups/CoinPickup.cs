using System;
using Icarus.Player;
using UnityEngine;

namespace Icarus.Powerups
{
    /// <summary>
    /// Pooled coin collectible placed along bonus routes and wind columns with 4-frame spin animation.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider2D))]
    public class CoinPickup : MonoBehaviour
    {
        [SerializeField] private Collider2D coinCollider;
        [SerializeField] private Transform visualTransform = null;
        [SerializeField] private SpriteRenderer visualRenderer = null;
        [SerializeField] private Sprite[] spinFrames = null;
        [SerializeField, Min(0.03f)] private float spinFrameDuration = 0.11f;

        private bool _collected;
        private int _spinIndex;
        private float _spinTimer;

        public int CurrentFrameIndex => _spinIndex;
        public static event Action<Vector2> Collected;

        private void Awake()
        {
            if (coinCollider == null)
            {
                coinCollider = GetComponent<Collider2D>();
            }

            if (coinCollider != null)
            {
                coinCollider.isTrigger = true;
            }

            if (visualRenderer == null && visualTransform != null)
            {
                visualRenderer = visualTransform.GetComponent<SpriteRenderer>();
            }
        }

        private void Update()
        {
            if (_collected || spinFrames == null || spinFrames.Length <= 1 || visualRenderer == null)
            {
                return;
            }

            _spinTimer += Time.deltaTime;
            if (_spinTimer >= spinFrameDuration)
            {
                _spinTimer -= spinFrameDuration;
                _spinIndex = (_spinIndex + 1) % spinFrames.Length;
                Sprite frame = spinFrames[_spinIndex];
                if (frame != null)
                {
                    visualRenderer.sprite = frame;
                }
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_collected)
            {
                return;
            }

            if (!other.TryGetComponent(out PlayerMotor _) &&
                (other.attachedRigidbody == null || !other.attachedRigidbody.TryGetComponent(out PlayerMotor _)))
            {
                return;
            }

            _collected = true;
            if (coinCollider != null)
            {
                coinCollider.enabled = false;
            }

            Collected?.Invoke(transform.position);
            gameObject.SetActive(false);
        }

        public void Configure(Vector2 worldPosition)
        {
            _collected = false;
            _spinIndex = 0;
            _spinTimer = 0f;
            transform.SetPositionAndRotation(new Vector3(worldPosition.x, worldPosition.y, 0f), Quaternion.identity);

            if (visualRenderer == null && visualTransform != null)
            {
                visualRenderer = visualTransform.GetComponent<SpriteRenderer>();
            }

            if (visualRenderer != null && spinFrames != null && spinFrames.Length > 0 && spinFrames[0] != null)
            {
                visualRenderer.sprite = spinFrames[0];
            }

            if (coinCollider == null)
            {
                coinCollider = GetComponent<Collider2D>();
            }

            if (coinCollider != null)
            {
                coinCollider.isTrigger = true;
                coinCollider.enabled = true;
            }
        }

        public void SetSpinFrames(Sprite[] frames, float frameDuration = 0.11f)
        {
            spinFrames = frames;
            spinFrameDuration = Mathf.Max(0.03f, frameDuration);
            _spinIndex = 0;
            _spinTimer = 0f;
            if (visualRenderer != null && spinFrames != null && spinFrames.Length > 0 && spinFrames[0] != null)
            {
                visualRenderer.sprite = spinFrames[0];
            }
        }

        public void ResetForPool()
        {
            _collected = false;
            _spinIndex = 0;
            _spinTimer = 0f;
            if (visualRenderer != null && spinFrames != null && spinFrames.Length > 0 && spinFrames[0] != null)
            {
                visualRenderer.sprite = spinFrames[0];
            }

            if (coinCollider != null)
            {
                coinCollider.enabled = false;
            }
        }
    }
}
