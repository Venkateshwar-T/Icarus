using UnityEngine;

namespace Icarus.Hazards
{
    /// <summary>
    /// Pooled physics-driven falling hazard with visual tumble rotation and clean pool reset.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(HazardDamage))]
    public class FallingHazard : MonoBehaviour
    {
        [SerializeField] private Rigidbody2D body;
        [SerializeField] private HazardDamage hazardDamage;
        [SerializeField] private Transform visualTransform = null;
        [SerializeField] private float spinSpeedDegrees = 220f;

        private float _spinSign = 1f;

        private void Awake()
        {
            CacheComponents();
        }

        private void Update()
        {
            if (visualTransform != null && body != null && body.simulated)
            {
                visualTransform.Rotate(0f, 0f, _spinSign * spinSpeedDegrees * Time.deltaTime);
            }
        }

        /// <summary>
        /// Launches the falling hazard from above the camera with fresh physics state.
        /// </summary>
        public void Launch(Vector2 spawnPosition, float initialDownwardSpeed, float gravityScale)
        {
            CacheComponents();
            _spinSign = spawnPosition.x >= 0f ? -1f : 1f;

            if (visualTransform != null)
            {
                visualTransform.localRotation = Quaternion.identity;
            }

            if (body != null)
            {
                body.simulated = true;
                body.gravityScale = gravityScale;
                body.linearVelocity = new Vector2(0f, -Mathf.Max(0f, initialDownwardSpeed));
                body.angularVelocity = 0f;
            }

            if (hazardDamage != null)
            {
                hazardDamage.Configure(spawnPosition);
            }
            else
            {
                transform.SetPositionAndRotation(new Vector3(spawnPosition.x, spawnPosition.y, 0f), Quaternion.identity);
            }
        }

        /// <summary>
        /// Stops physics simulation and resets state before returning to the falling hazard pool.
        /// </summary>
        public void ResetForPool()
        {
            CacheComponents();

            if (hazardDamage != null)
            {
                hazardDamage.ResetForPool();
            }

            if (body != null)
            {
                body.linearVelocity = Vector2.zero;
                body.angularVelocity = 0f;
                body.simulated = false;
            }

            if (visualTransform != null)
            {
                visualTransform.localRotation = Quaternion.identity;
            }
        }

        public void RebaseY(float deltaY)
        {
            Vector3 pos = transform.position;
            pos.y += deltaY;
            transform.position = pos;

            if (body != null)
            {
                body.position = new Vector2(pos.x, pos.y);
            }
        }

        private void CacheComponents()
        {
            if (body == null)
            {
                body = GetComponent<Rigidbody2D>();
            }

            if (hazardDamage == null)
            {
                hazardDamage = GetComponent<HazardDamage>();
            }
        }
    }
}
