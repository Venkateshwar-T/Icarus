using System;
using UnityEngine;

namespace Icarus.Player
{
    /// <summary>
    /// Receives lethal contact or fall events and ensures death is handled once per run.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerDeathReceiver : MonoBehaviour
    {
        [SerializeField] private bool invincible = false;

        public bool IsDead { get; private set; }
        public bool IsInvincibleMode => invincible;

        public event Action DeathTriggered;

        /// <summary>
        /// Triggers player death once; duplicate calls while dead, resetting, or invincible are ignored.
        /// </summary>
        public void RequestDeath()
        {
            if (IsDead || invincible)
            {
                return;
            }

            IsDead = true;
            DeathTriggered?.Invoke();
        }

        /// <summary>
        /// Clears the death lock when a fresh run begins.
        /// </summary>
        public void ResetDeathState()
        {
            IsDead = false;
        }
    }
}
