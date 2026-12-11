using Icarus.Player;
using UnityEngine;

namespace Icarus.CameraControl
{
    /// <summary>
    /// Detects when the player falls below the camera's visible lower play area plus a safety margin.
    /// </summary>
    [DisallowMultipleComponent]
    public class FallDeathBoundary : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private PlayerDeathReceiver deathReceiver;
        [SerializeField, Min(0f)] private float deathMarginBelowCamera = 1.5f;

        private PlayerMotor _playerMotor;
        private bool _hasValidDependencies;

        private void Awake()
        {
            _hasValidDependencies = ValidateDependencies();
            CachePlayerMotor();
        }

        private void LateUpdate()
        {
            if (!_hasValidDependencies || deathReceiver.IsDead || !playerTransform.gameObject.activeInHierarchy)
            {
                return;
            }

            float deathY = ComputeDeathY();
            if (playerTransform.position.y < deathY)
            {
                // Protect upward off-screen menu launch from triggering fall death if rising toward starting platform.
                if (_playerMotor != null && _playerMotor.CurrentVelocity.y > 0.5f && playerTransform.position.y >= deathY - 1.5f)
                {
                    return;
                }

                if (deathReceiver.IsInvincibleMode)
                {
                    if (_playerMotor != null && _playerMotor.CurrentVelocity.y <= 0.1f)
                    {
                        Vector3 pos = playerTransform.position;
                        pos.y = deathY + 0.35f;
                        playerTransform.position = pos;
                        _playerMotor.ApplyEntryJump(1.25f);
                    }
                    return;
                }

                deathReceiver.RequestDeath();
            }
        }

        /// <summary>
        /// Assigns dependencies at runtime (useful for tests).
        /// </summary>
        public void Initialize(Camera cam, Transform player, PlayerDeathReceiver receiver, float margin = 1.5f)
        {
            targetCamera = cam;
            playerTransform = player;
            deathReceiver = receiver;
            deathMarginBelowCamera = Mathf.Max(0f, margin);
            _hasValidDependencies = ValidateDependencies();
            CachePlayerMotor();
        }

        private void CachePlayerMotor()
        {
            _playerMotor = playerTransform != null ? playerTransform.GetComponent<PlayerMotor>() : null;
        }

        public float ComputeDeathY()
        {
            if (targetCamera == null)
            {
                return float.NegativeInfinity;
            }

            float cameraBottom = targetCamera.transform.position.y - targetCamera.orthographicSize;
            return cameraBottom - deathMarginBelowCamera;
        }

        private bool ValidateDependencies()
        {
            bool valid = true;

            if (targetCamera == null)
            {
                Debug.LogError($"{nameof(FallDeathBoundary)} on '{name}' is missing a Camera reference.", this);
                valid = false;
            }

            if (playerTransform == null)
            {
                Debug.LogError($"{nameof(FallDeathBoundary)} on '{name}' is missing a player Transform reference.", this);
                valid = false;
            }

            if (deathReceiver == null)
            {
                Debug.LogError($"{nameof(FallDeathBoundary)} on '{name}' is missing a {nameof(PlayerDeathReceiver)} reference.", this);
                valid = false;
            }

            return valid;
        }

        private void OnDrawGizmosSelected()
        {
            if (targetCamera == null)
            {
                return;
            }

            float y = ComputeDeathY();
            Gizmos.color = Color.red;
            Gizmos.DrawLine(new Vector3(-6f, y, 0f), new Vector3(6f, y, 0f));
        }
    }
}
