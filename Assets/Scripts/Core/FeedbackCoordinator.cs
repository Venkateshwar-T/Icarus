using System.Collections.Generic;
using Icarus.CameraControl;
using Icarus.Hazards;
using Icarus.Player;
using Icarus.Powerups;
using Icarus.World;
using UnityEngine;
using UnityEngine.Pool;

namespace Icarus.Core
{
    /// <summary>
    /// Routes gameplay events to proportional 3-tier feedback (squash/stretch, pooled particles, camera trauma, hit-stop).
    /// </summary>
    [DisallowMultipleComponent]
    public class FeedbackCoordinator : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private PlayerMotor playerMotor = null;
        [SerializeField] private PlayerPowerupState powerupState = null;
        [SerializeField] private PlayerDeathReceiver deathReceiver = null;
        [SerializeField] private PlayerVisualFeedback playerVisualFeedback = null;
        [SerializeField] private CameraShake cameraShake = null;
        [SerializeField] private HitStopController hitStop = null;

        [Header("Pooled Particle Bursts")]
        [SerializeField] private ParticleSystem burstParticlePrefab = null;
        [SerializeField] private Material particleMaterial = null;
        [SerializeField] private Transform particleRoot = null;
        [SerializeField, Min(2)] private int particlePoolPrewarm = 8;

        private readonly List<ParticleSystem> _activeParticles = new List<ParticleSystem>(8);
        private ObjectPool<ParticleSystem> _particlePool;
        private bool _poolInitialized;

        private void Awake()
        {
            InitializeParticlePool();
        }

        private void OnEnable()
        {
            if (playerMotor != null)
            {
                playerMotor.Bounced += HandleBounce;
                playerMotor.SpringLaunched += HandleSpringTriggered;
                playerMotor.WindLaunched += HandleWindLaunched;
                playerMotor.BoostLaunched += HandleBoostLaunch;
                playerMotor.StompLaunched += HandleStompLaunched;
            }

            if (powerupState != null)
            {
                powerupState.PowerupActivated += HandlePowerupActivated;
                powerupState.ShieldBroken += HandleShieldBroken;
                powerupState.HazardShattered += HandleHazardShattered;
            }

            if (deathReceiver != null)
            {
                deathReceiver.DeathTriggered += HandleDeath;
            }

            Platform.Broken += HandlePlatformBroken;
            CoinPickup.Collected += HandleCoinCollected;
            AerialFoe.Stomped += HandleAerialFoeStomped;
        }

        private void OnDisable()
        {
            Platform.Broken -= HandlePlatformBroken;
            CoinPickup.Collected -= HandleCoinCollected;
            AerialFoe.Stomped -= HandleAerialFoeStomped;

            if (playerMotor != null)
            {
                playerMotor.Bounced -= HandleBounce;
                playerMotor.SpringLaunched -= HandleSpringTriggered;
                playerMotor.WindLaunched -= HandleWindLaunched;
                playerMotor.BoostLaunched -= HandleBoostLaunch;
                playerMotor.StompLaunched -= HandleStompLaunched;
            }

            if (powerupState != null)
            {
                powerupState.PowerupActivated -= HandlePowerupActivated;
                powerupState.ShieldBroken -= HandleShieldBroken;
                powerupState.HazardShattered -= HandleHazardShattered;
            }

            if (deathReceiver != null)
            {
                deathReceiver.DeathTriggered -= HandleDeath;
            }
        }

        private void Update()
        {
            if (_particlePool == null)
            {
                return;
            }

            for (int i = _activeParticles.Count - 1; i >= 0; i--)
            {
                ParticleSystem ps = _activeParticles[i];
                if (ps == null || !ps.IsAlive(true))
                {
                    _activeParticles.RemoveAt(i);
                    if (ps != null)
                    {
                        _particlePool.Release(ps);
                    }
                }
            }
        }

        /// <summary>
        /// Shifts active feedback particles vertically during a world-origin rebase.
        /// </summary>
        public void RebaseParticles(float deltaY)
        {
            for (int i = 0; i < _activeParticles.Count; i++)
            {
                if (_activeParticles[i] != null)
                {
                    _activeParticles[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
        }

        /// <summary>
        /// Clears active feedback particles, shake, and hit-stop cleanly on run reset.
        /// </summary>
        public void ResetFeedback()
        {
            for (int i = _activeParticles.Count - 1; i >= 0; i--)
            {
                ParticleSystem ps = _activeParticles[i];
                _activeParticles.RemoveAt(i);
                if (ps != null && _particlePool != null)
                {
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    _particlePool.Release(ps);
                }
            }

            if (cameraShake != null) cameraShake.ClearTrauma();
            if (hitStop != null) hitStop.ResetTimeScale();
            if (playerVisualFeedback != null) playerVisualFeedback.ResetVisuals();
        }

        // Small tier: routine platform bounce
        private void HandleBounce(Vector2 position)
        {
            if (playerVisualFeedback != null)
            {
                playerVisualFeedback.PlayBounceSquash();
            }

            EmitParticles(position + new Vector2(0f, -0.45f), new Color(0.85f, 0.9f, 1f, 0.7f), 5);
        }

        // High tier: Double Green Arrows Super Launch
        private void HandleBoostLaunch(Vector2 position)
        {
            if (playerVisualFeedback != null)
            {
                playerVisualFeedback.PlayBoostStretch();
            }

            if (cameraShake != null) cameraShake.AddTrauma(0.45f);
            if (hitStop != null) hitStop.TriggerHitStop(0.045f, 0.12f);
            EmitParticles(position, new Color(0.22f, 1f, 0.55f, 1f), 22);
        }

        // Medium tier: Stomp rebound off aerial foe
        private void HandleStompLaunched(Vector2 position)
        {
            if (playerVisualFeedback != null)
            {
                playerVisualFeedback.PlayBoostStretch();
            }

            if (cameraShake != null) cameraShake.AddTrauma(0.3f);
            if (hitStop != null) hitStop.TriggerHitStop(0.035f, 0.12f);
        }

        private void HandleAerialFoeStomped(Vector2 position)
        {
            EmitParticles(position, new Color(1f, 0.52f, 0.25f, 1f), 16);
        }

        // Medium tier: Shield or Invincibility pickup
        private void HandlePowerupActivated(PowerupType type)
        {
            if (type == PowerupType.BoostJump)
            {
                return; // Handled by HandleBoostLaunch
            }

            Color flashColor = type == PowerupType.Shield
                ? new Color(0.35f, 0.85f, 1f, 1f)
                : new Color(1f, 0.88f, 0.25f, 1f);

            if (playerVisualFeedback != null)
            {
                playerVisualFeedback.PlayPickupPop(flashColor);
            }

            if (cameraShake != null) cameraShake.AddTrauma(0.25f);
            if (playerMotor != null)
            {
                EmitParticles(playerMotor.transform.position, flashColor, 12);
            }
        }

        // Large tier: Shield absorbed hazard hit
        private void HandleShieldBroken(Vector2 hitPosition)
        {
            if (playerVisualFeedback != null)
            {
                playerVisualFeedback.PlayPickupPop(Color.white);
            }

            if (cameraShake != null) cameraShake.AddTrauma(0.65f);
            if (hitStop != null) hitStop.TriggerHitStop(0.07f, 0.05f);
            EmitParticles(hitPosition, new Color(0.45f, 0.9f, 1f, 1f), 20);
        }

        // Medium-large tier: Invincible shatter
        private void HandleHazardShattered(Vector2 hitPosition)
        {
            if (cameraShake != null) cameraShake.AddTrauma(0.42f);
            if (hitStop != null) hitStop.TriggerHitStop(0.045f, 0.08f);
            EmitParticles(hitPosition, new Color(1f, 0.65f, 0.2f, 1f), 16);
        }

        // Small tier: coin pickup
        private void HandleCoinCollected(Vector2 position)
        {
            EmitParticles(position, new Color(1f, 0.86f, 0.22f, 1f), 7);
        }

        // Small-medium tier: breakable platform shatter
        private void HandlePlatformBroken(Vector2 position)
        {
            if (cameraShake != null) cameraShake.AddTrauma(0.14f);
            EmitParticles(position, new Color(0.95f, 0.72f, 0.42f, 1f), 10);
        }

        // Small-medium tier: coil spring pad bounce (distinct from super BoostJump launch)
        private void HandleSpringTriggered(Vector2 position)
        {
            if (playerVisualFeedback != null)
            {
                playerVisualFeedback.PlayBounceSquash();
            }

            if (cameraShake != null) cameraShake.AddTrauma(0.18f);
            EmitParticles(position, new Color(1f, 0.72f, 0.22f, 1f), 9);
        }

        // Medium tier: airy wind column single throw (soft cloud-white mist burst)
        private void HandleWindLaunched(Vector2 position)
        {
            if (playerVisualFeedback != null)
            {
                playerVisualFeedback.PlayPickupPop(new Color(0.96f, 0.96f, 0.94f, 1f));
            }

            if (cameraShake != null) cameraShake.AddTrauma(0.24f);
            EmitParticles(position, new Color(0.96f, 0.97f, 0.98f, 0.85f), 14);
        }

        // Large tier: Death
        private void HandleDeath()
        {
            if (playerVisualFeedback != null)
            {
                playerVisualFeedback.PlayFlash(new Color(1f, 0.25f, 0.3f, 1f), 0.22f);
            }

            if (cameraShake != null) cameraShake.AddTrauma(0.85f);
            if (hitStop != null) hitStop.TriggerHitStop(0.09f, 0.05f);
            if (playerMotor != null)
            {
                EmitParticles(playerMotor.transform.position, new Color(1f, 0.32f, 0.35f, 1f), 24);
            }
        }

        private void EmitParticles(Vector2 position, Color color, int count)
        {
            if (_particlePool == null)
            {
                return;
            }

            ParticleSystem ps = _particlePool.Get();
            if (ps == null)
            {
                return;
            }

            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.transform.position = new Vector3(position.x, position.y, 0f);
            ParticleSystem.MainModule main = ps.main;
            main.startColor = color;
            ps.Emit(count);
            ps.Play();
            _activeParticles.Add(ps);
        }

        private void InitializeParticlePool()
        {
            if (_poolInitialized)
            {
                return;
            }

            if (particleRoot == null)
            {
                particleRoot = transform;
            }

            _particlePool = new ObjectPool<ParticleSystem>(
                createFunc: CreateBurstParticleSystem,
                actionOnGet: ps => { if (ps != null) ps.gameObject.SetActive(true); },
                actionOnRelease: ps => { if (ps != null) ps.gameObject.SetActive(false); },
                actionOnDestroy: ps => { if (ps != null) Destroy(ps.gameObject); },
                collectionCheck: true,
                defaultCapacity: particlePoolPrewarm,
                maxSize: particlePoolPrewarm * 3);

            List<ParticleSystem> prewarmed = new List<ParticleSystem>(particlePoolPrewarm);
            for (int i = 0; i < particlePoolPrewarm; i++)
            {
                prewarmed.Add(_particlePool.Get());
            }
            for (int i = 0; i < prewarmed.Count; i++)
            {
                _particlePool.Release(prewarmed[i]);
            }

            _poolInitialized = true;
        }

        private ParticleSystem CreateBurstParticleSystem()
        {
            if (burstParticlePrefab != null)
            {
                return Instantiate(burstParticlePrefab, particleRoot);
            }

            GameObject go = new GameObject("BurstParticles");
            go.transform.SetParent(particleRoot, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.gravityModifier = 0.55f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.15f;

            if (go.TryGetComponent(out ParticleSystemRenderer psRenderer) && particleMaterial != null)
            {
                psRenderer.sharedMaterial = particleMaterial;
                psRenderer.sortingOrder = 6;
            }

            return ps;
        }
    }
}
