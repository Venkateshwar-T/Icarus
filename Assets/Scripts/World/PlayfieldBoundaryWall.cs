using UnityEngine;

namespace Icarus.World
{
    /// <summary>
    /// Keeps the invisible playfield side boundary walls aligned vertically with the camera across climbs and origin rebases.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayfieldBoundaryWall : MonoBehaviour
    {
        [SerializeField] private Transform followTarget = null;
        [SerializeField] private BoxCollider2D leftWallCollider = null;
        [SerializeField] private BoxCollider2D rightWallCollider = null;

        private Rigidbody2D _rb;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.freezeRotation = true;
            _rb.simulated = true;
        }

        private void FixedUpdate()
        {
            SyncToTarget();
        }

        private void LateUpdate()
        {
            SyncToTarget();
        }

        public void Initialize(Transform cameraTransform, BoxCollider2D leftWall = null, BoxCollider2D rightWall = null)
        {
            followTarget = cameraTransform;
            if (leftWall != null) leftWallCollider = leftWall;
            if (rightWall != null) rightWallCollider = rightWall;
            SyncToTarget();
        }

        public void SyncToTarget()
        {
            if (followTarget == null)
            {
                return;
            }

            Vector2 targetPos = new Vector2(0f, followTarget.position.y);
            if (_rb != null)
            {
                _rb.position = targetPos;
            }
            transform.position = new Vector3(0f, followTarget.position.y, 0f);
        }
    }
}
