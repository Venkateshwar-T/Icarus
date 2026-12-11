using System.Collections.Generic;
using Icarus.Configuration;
using UnityEngine;

namespace Icarus.Player
{
    /// <summary>
    /// Detects whether the player is standing on a valid platform while ignoring upward pass-through motion.
    /// </summary>
    [DisallowMultipleComponent]
    public class GroundCheck : MonoBehaviour
    {
        [SerializeField] private LayerMask platformLayerMask;
        [SerializeField] private Transform checkOrigin = null;

        private readonly List<Collider2D> _overlapResults = new List<Collider2D>(4);
        private ContactFilter2D _platformFilter;
        private bool _filterInitialized;

        public bool IsGrounded { get; private set; }
        public Collider2D LastLandedCollider { get; private set; }

        private void Awake()
        {
            InitializeFilter();
        }

        /// <summary>
        /// Configures the layer mask at runtime (primarily for tests).
        /// </summary>
        public void SetPlatformLayerMask(LayerMask mask)
        {
            platformLayerMask = mask;
            InitializeFilter();
        }

        /// <summary>
        /// Evaluates grounded state using a platform-filtered overlap box and upward velocity guard.
        /// </summary>
        public bool Evaluate(PlayerTuning tuning, float verticalVelocity)
        {
            if (tuning == null)
            {
                IsGrounded = false;
                LastLandedCollider = null;
                return false;
            }

            // Rising through a one-way platform must never count as grounded.
            if (verticalVelocity > tuning.UpwardPassThroughVelocityThreshold)
            {
                IsGrounded = false;
                LastLandedCollider = null;
                return false;
            }

            if (!_filterInitialized)
            {
                InitializeFilter();
            }

            Vector2 origin = checkOrigin != null ? (Vector2)checkOrigin.position : (Vector2)transform.position;
            Vector2 boxCenter = origin + tuning.GroundCheckOffset;

            _overlapResults.Clear();
            int hitCount = Physics2D.OverlapBox(boxCenter, tuning.GroundCheckSize, 0f, _platformFilter, _overlapResults);
            Collider2D validLanded = null;
            for (int i = 0; i < hitCount; i++)
            {
                Collider2D hit = _overlapResults[i];
                if (hit != null && boxCenter.y >= hit.bounds.min.y)
                {
                    validLanded = hit;
                    break;
                }
            }

            IsGrounded = validLanded != null;
            LastLandedCollider = validLanded;
            return IsGrounded;
        }

        private void InitializeFilter()
        {
            _platformFilter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = platformLayerMask,
                useTriggers = false
            };
            _filterInitialized = true;
        }

        private void OnValidate()
        {
            InitializeFilter();
        }
    }
}
