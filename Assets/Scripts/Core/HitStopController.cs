using System.Collections;
using UnityEngine;

namespace Icarus.Core
{
    /// <summary>
    /// Runs brief real-time hit-stop freeze frames safely across overlapping triggers.
    /// </summary>
    [DisallowMultipleComponent]
    public class HitStopController : MonoBehaviour
    {
        private int _hitStopId;
        private Coroutine _activeCoroutine;

        private void OnDisable()
        {
            ResetTimeScale();
        }

        /// <summary>
        /// Briefly scales Time.timeScale and restores it after a real-time delay.
        /// </summary>
        public void TriggerHitStop(float duration, float timeScale = 0.05f)
        {
            if (duration <= 0f || !gameObject.activeInHierarchy)
            {
                return;
            }

            _hitStopId++;
            if (_activeCoroutine != null)
            {
                StopCoroutine(_activeCoroutine);
            }

            _activeCoroutine = StartCoroutine(HitStopRoutine(_hitStopId, duration, Mathf.Clamp(timeScale, 0.01f, 1f)));
        }

        /// <summary>
        /// Cancels any active hit-stop and restores Time.timeScale to 1.
        /// </summary>
        public void ResetTimeScale()
        {
            _hitStopId++;
            if (_activeCoroutine != null)
            {
                StopCoroutine(_activeCoroutine);
                _activeCoroutine = null;
            }

            Time.timeScale = 1f;
        }

        private IEnumerator HitStopRoutine(int ownerId, float duration, float slowScale)
        {
            Time.timeScale = slowScale;
            yield return new WaitForSecondsRealtime(duration);

            if (ownerId == _hitStopId)
            {
                Time.timeScale = 1f;
                _activeCoroutine = null;
            }
        }
    }
}
