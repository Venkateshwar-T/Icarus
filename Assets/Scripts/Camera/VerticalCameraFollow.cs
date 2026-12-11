using UnityEngine;

namespace Icarus.CameraControl
{
    /// <summary>
    /// Tracks the player upward past a threshold in LateUpdate and applies transient camera shake offsets safely.
    /// </summary>
    [DisallowMultipleComponent]
    public class VerticalCameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private float initialY = 6f;
        [SerializeField] private float followThresholdOffsetY = -1f;
        [SerializeField, Min(0.01f)] private float smoothTime = 0.14f;
        [SerializeField, Min(0f)] private float maxFollowSpeed = 40f;

        private float _highestTargetCameraY;
        private float _basePositionY;
        private float _basePositionZ;
        private float _velocityY;
        private Vector2 _shakeOffset;
        private float _shakeRollDegrees;

        public float HighestTargetCameraY => _highestTargetCameraY;
        public float BasePositionY => _basePositionY;

        private void Awake()
        {
            _highestTargetCameraY = initialY;
            _basePositionY = initialY;
            _basePositionZ = transform.position.z;
        }

        private void LateUpdate()
        {
            if (target != null)
            {
                float desiredCameraY = target.position.y - followThresholdOffsetY;
                if (desiredCameraY > _highestTargetCameraY)
                {
                    _highestTargetCameraY = desiredCameraY;
                }

                if (_basePositionY < _highestTargetCameraY - 0.0001f)
                {
                    float nextY = Mathf.SmoothDamp(
                        _basePositionY,
                        _highestTargetCameraY,
                        ref _velocityY,
                        smoothTime,
                        maxFollowSpeed,
                        Time.deltaTime);

                    _basePositionY = Mathf.Max(_basePositionY, nextY);
                }
                else
                {
                    _velocityY = 0f;
                }
            }

            transform.position = new Vector3(_shakeOffset.x, _basePositionY + _shakeOffset.y, _basePositionZ);
            transform.localRotation = Quaternion.Euler(0f, 0f, _shakeRollDegrees);
        }

        /// <summary>
        /// Supplies a transient visual shake offset without polluting the follow baseline.
        /// </summary>
        public void SetShakeOffset(Vector2 offset, float rollDegrees)
        {
            _shakeOffset = offset;
            _shakeRollDegrees = rollDegrees;
        }

        /// <summary>
        /// Shifts follow baseline and camera transform vertically during a world-origin rebase.
        /// </summary>
        public void RebaseCamera(float deltaY)
        {
            _highestTargetCameraY += deltaY;
            _basePositionY += deltaY;
            Vector3 pos = transform.position;
            pos.y += deltaY;
            transform.position = pos;
        }

        /// <summary>
        /// Assigns target and initial Y at runtime (useful for tests).
        /// </summary>
        public void Initialize(Transform followTarget, float startY)
        {
            target = followTarget;
            initialY = startY;
            _basePositionZ = transform.position.z;
            ResetCamera();
        }

        /// <summary>
        /// Snaps the camera back to its starting height and clears smoothing and shake offsets.
        /// </summary>
        public void ResetCamera()
        {
            _highestTargetCameraY = initialY;
            _basePositionY = initialY;
            _velocityY = 0f;
            _shakeOffset = Vector2.zero;
            _shakeRollDegrees = 0f;

            transform.position = new Vector3(0f, initialY, _basePositionZ);
            transform.localRotation = Quaternion.identity;
        }
    }
}
