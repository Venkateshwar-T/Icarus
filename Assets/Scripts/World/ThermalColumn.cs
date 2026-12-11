using System;
using Icarus.Player;
using UnityEngine;

namespace Icarus.World
{
    /// <summary>
    /// Pooled swirling wind column that throws Icarus upward once and then smoothly diffuses into the air.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public class ThermalColumn : MonoBehaviour
    {
        [SerializeField] private BoxCollider2D columnCollider;
        [SerializeField] private Transform visualTransform = null;
        [SerializeField] private SpriteRenderer visualRenderer = null;

        private float _throwMultiplier = 1.75f;
        private float _dissipationDuration = 0.85f;
        private float _swirlPhase;
        private float _dissolveElapsed;
        private bool _hasTriggered;
        private bool _isDissipating;
        private Vector3 _baseVisualScale = Vector3.one;
        private Vector3 _baseVisualLocalPos;
        private Color _baseColor = new Color(0.97f, 0.97f, 0.96f, 0.56f);

        public bool HasTriggered => _hasTriggered;
        public bool IsDissipating => _isDissipating;
        public float ThrowMultiplier => _throwMultiplier;

        public static event Action<Vector2> Triggered;

        private void Awake()
        {
            if (columnCollider == null)
            {
                columnCollider = GetComponent<BoxCollider2D>();
            }

            if (columnCollider != null)
            {
                columnCollider.isTrigger = true;
            }

            if (visualTransform != null)
            {
                _baseVisualLocalPos = visualTransform.localPosition;
            }

            if (visualRenderer != null)
            {
                _baseColor = visualRenderer.color;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (_isDissipating)
            {
                AdvanceDissipation(dt);
                return;
            }

            AnimateIdleWind(dt);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryThrowPlayerOnce(other);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            TryThrowPlayerOnce(other);
        }

        public void Configure(
            Vector2 centerPosition,
            float width,
            float height,
            float throwMultiplier = 1.75f,
            float dissipationDuration = 0.85f)
        {
            _throwMultiplier = Mathf.Max(1.1f, throwMultiplier);
            _dissipationDuration = Mathf.Max(0.2f, dissipationDuration);
            _swirlPhase = centerPosition.y * 0.7f;
            _dissolveElapsed = 0f;
            _hasTriggered = false;
            _isDissipating = false;
            _baseVisualScale = new Vector3(Mathf.Max(0.4f, width), Mathf.Max(1f, height), 1f);

            transform.SetPositionAndRotation(new Vector3(centerPosition.x, centerPosition.y, 0f), Quaternion.identity);

            if (columnCollider == null)
            {
                columnCollider = GetComponent<BoxCollider2D>();
            }

            if (columnCollider != null)
            {
                columnCollider.size = new Vector2(width, height);
                columnCollider.isTrigger = true;
                columnCollider.enabled = true;
            }

            if (visualTransform != null)
            {
                visualTransform.localPosition = _baseVisualLocalPos;
                visualTransform.localScale = _baseVisualScale;
            }

            if (visualRenderer != null)
            {
                visualRenderer.color = _baseColor;
                visualRenderer.enabled = true;
            }
        }

        public void RebaseY(float deltaY)
        {
            transform.position += new Vector3(0f, deltaY, 0f);
        }

        public void ResetForPool()
        {
            _hasTriggered = false;
            _isDissipating = false;
            _dissolveElapsed = 0f;

            if (columnCollider != null)
            {
                columnCollider.enabled = false;
            }

            if (visualTransform != null)
            {
                visualTransform.localPosition = _baseVisualLocalPos;
                visualTransform.localScale = _baseVisualScale;
            }

            if (visualRenderer != null)
            {
                visualRenderer.color = _baseColor;
                visualRenderer.enabled = true;
            }
        }

        private void TryThrowPlayerOnce(Collider2D other)
        {
            if (_hasTriggered)
            {
                return;
            }

            PlayerMotor motor = null;
            if (!other.TryGetComponent(out motor) && other.attachedRigidbody != null)
            {
                other.attachedRigidbody.TryGetComponent(out motor);
            }

            if (motor == null)
            {
                return;
            }

            _hasTriggered = true;
            _isDissipating = true;
            _dissolveElapsed = 0f;

            if (columnCollider != null)
            {
                columnCollider.enabled = false;
            }

            motor.ApplyWindColumnThrow(_throwMultiplier);
            Triggered?.Invoke(motor.transform.position);
        }

        private void AnimateIdleWind(float dt)
        {
            _swirlPhase += dt * 4.2f;

            if (visualTransform != null)
            {
                float swayX = Mathf.Sin(_swirlPhase) * 0.09f;
                float bobY = Mathf.Sin(_swirlPhase * 1.45f) * 0.14f;
                visualTransform.localPosition = _baseVisualLocalPos + new Vector3(swayX, bobY, 0f);

                float widthBreath = 1f + 0.08f * Mathf.Sin(_swirlPhase * 1.15f);
                float heightStretch = 1f + 0.04f * Mathf.Cos(_swirlPhase * 0.9f);
                visualTransform.localScale = new Vector3(
                    _baseVisualScale.x * widthBreath,
                    _baseVisualScale.y * heightStretch,
                    1f);
            }

            if (visualRenderer != null)
            {
                Color c = _baseColor;
                c.a = Mathf.Clamp(_baseColor.a * (0.82f + 0.18f * Mathf.Sin(_swirlPhase * 1.3f)), 0.1f, 1f);
                visualRenderer.color = c;
            }
        }

        private void AdvanceDissipation(float dt)
        {
            _dissolveElapsed += dt;
            float k = Mathf.Clamp01(_dissolveElapsed / _dissipationDuration);
            float easeOut = 1f - (1f - k) * (1f - k);

            // Drift gently upward as the wind diffuses outward into the sky.
            transform.position += new Vector3(0f, 1.8f * (1f - easeOut) * dt, 0f);

            if (visualTransform != null)
            {
                float swayX = Mathf.Sin(_swirlPhase + _dissolveElapsed * 7f) * 0.12f * (1f - k);
                visualTransform.localPosition = _baseVisualLocalPos + new Vector3(swayX, 0f, 0f);
                visualTransform.localScale = new Vector3(
                    _baseVisualScale.x * Mathf.Lerp(1f, 1.85f, easeOut),
                    _baseVisualScale.y * Mathf.Lerp(1f, 1.22f, easeOut),
                    1f);
            }

            if (visualRenderer != null)
            {
                Color c = _baseColor;
                c.a = _baseColor.a * Mathf.Pow(1f - k, 1.6f);
                visualRenderer.color = c;
            }

            if (k >= 1f)
            {
                _isDissipating = false;
                if (visualRenderer != null)
                {
                    visualRenderer.enabled = false;
                }
                gameObject.SetActive(false);
            }
        }
    }
}
