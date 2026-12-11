using UnityEngine;

namespace Icarus.CameraControl
{
    /// <summary>
    /// Decaying quadratic trauma camera shake driven by summed sines and applied through VerticalCameraFollow.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-10)]
    public class CameraShake : MonoBehaviour
    {
        [SerializeField] private VerticalCameraFollow cameraFollow;
        [SerializeField, Min(0.1f)] private float traumaDecayPerSecond = 1.4f;
        [SerializeField] private Vector2 maxOffset = new Vector2(0.32f, 0.24f);
        [SerializeField, Range(0f, 10f)] private float maxRollDegrees = 2.5f;
        [SerializeField, Min(1f)] private float noiseSpeed = 28f;

        private float _trauma;
        private float _noiseTime;

        public float CurrentTrauma => _trauma;

        private void Awake()
        {
            if (cameraFollow == null)
            {
                cameraFollow = GetComponent<VerticalCameraFollow>();
            }
        }

        private void LateUpdate()
        {
            if (cameraFollow == null)
            {
                return;
            }

            if (_trauma <= 0f)
            {
                cameraFollow.SetShakeOffset(Vector2.zero, 0f);
                return;
            }

            float dt = Time.unscaledDeltaTime;
            _trauma = Mathf.Max(0f, _trauma - traumaDecayPerSecond * dt);
            float shake = _trauma * _trauma;
            _noiseTime += dt * noiseSpeed;

            float offsetX = maxOffset.x * shake * SampleWave(_noiseTime, 1.3f);
            float offsetY = maxOffset.y * shake * SampleWave(_noiseTime, 2.7f);
            float roll = maxRollDegrees * shake * SampleWave(_noiseTime, 4.1f);

            cameraFollow.SetShakeOffset(new Vector2(offsetX, offsetY), roll);
        }

        /// <summary>
        /// Adds trauma in [0, 1]; hits stack cleanly without resetting existing shake.
        /// </summary>
        public void AddTrauma(float amount)
        {
            _trauma = Mathf.Clamp01(_trauma + Mathf.Max(0f, amount));
        }

        /// <summary>
        /// Immediately clears trauma and shake offsets on run reset.
        /// </summary>
        public void ClearTrauma()
        {
            _trauma = 0f;
            if (cameraFollow != null)
            {
                cameraFollow.SetShakeOffset(Vector2.zero, 0f);
            }
        }

        private static float SampleWave(float t, float seed)
        {
            return 0.6f * Mathf.Sin(t * 1.1f + seed) + 0.4f * Mathf.Sin(t * 2.3f + seed * 2f);
        }
    }
}
