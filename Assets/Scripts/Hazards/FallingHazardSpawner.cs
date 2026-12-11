using System.Collections.Generic;
using Icarus.Configuration;
using UnityEngine;
using UnityEngine.Pool;

namespace Icarus.Hazards
{
    /// <summary>
    /// Independently tracks, telegraphs with pulsing lane warnings, spawns, and recycles pooled falling hazards.
    /// </summary>
    [DisallowMultipleComponent]
    public class FallingHazardSpawner : MonoBehaviour
    {
        private struct PendingWarning
        {
            public float SpawnX;
            public float RemainingTime;
            public Transform Indicator;
            public SpriteRenderer Renderer;
        }

        [SerializeField] private WorldGenerationTuning tuning;
        [SerializeField] private FallingHazard fallingHazardPrefab;
        [SerializeField] private Transform warningIndicatorPrefab = null;
        [SerializeField] private Camera targetCamera;
        [SerializeField] private Transform hazardRoot;
        [SerializeField] private Transform playerTransform = null;

        private readonly List<PendingWarning> _pendingWarnings = new List<PendingWarning>(4);
        private readonly List<FallingHazard> _activeHazards = new List<FallingHazard>(8);

        private ObjectPool<FallingHazard> _hazardPool;
        private ObjectPool<Transform> _warningPool;
        private System.Random _rng;
        private float _spawnCooldown;
        private float _lastSpawnX;
        private bool _hasLastSpawnX;
        private bool _isRunning;
        private bool _poolsInitialized;
        private int _totalCreatedHazards;

        public int ActiveHazardCount => _activeHazards.Count;
        public int PendingWarningCount => _pendingWarnings.Count;
        public int TotalCreatedHazards => _totalCreatedHazards;

        private void Awake()
        {
            InitializePools();
        }

        private void Update()
        {
            if (!_isRunning || targetCamera == null || tuning == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            float camY = targetCamera.transform.position.y;
            float halfHeight = targetCamera.orthographicSize;
            float cameraTop = camY + halfHeight;
            float cameraBottom = camY - halfHeight;

            UpdatePendingWarnings(dt, cameraTop);
            RecycleHazardsBelow(cameraBottom - tuning.CleanupMargin);
            TickSpawnTimer(dt, camY);
        }

        /// <summary>
        /// Assigns dependencies at runtime (primarily for tests).
        /// </summary>
        public void Configure(
            WorldGenerationTuning worldTuning,
            FallingHazard hazardPrefab,
            Transform warningPrefab,
            Camera cam,
            Transform root = null,
            Transform player = null)
        {
            tuning = worldTuning;
            fallingHazardPrefab = hazardPrefab;
            warningIndicatorPrefab = warningPrefab;
            targetCamera = cam;
            hazardRoot = root != null ? root : transform;
            playerTransform = player;
            InitializePools();
        }

        /// <summary>
        /// Begins spawning falling hazards for a new seeded run.
        /// </summary>
        public void BeginRun(int runSeed)
        {
            if (!_poolsInitialized)
            {
                InitializePools();
            }

            StopAndClear();

            if (tuning == null || _hazardPool == null)
            {
                return;
            }

            _rng = new System.Random(unchecked(runSeed ^ 0x51F15E55));
            _hasLastSpawnX = false;
            _spawnCooldown = ComputeNextSpawnInterval(0f);
            _isRunning = true;
        }

        /// <summary>
        /// Immediately returns all active warnings and falling hazards to their pools.
        /// </summary>
        public void StopAndClear()
        {
            _isRunning = false;

            for (int i = 0; i < _pendingWarnings.Count; i++)
            {
                if (_pendingWarnings[i].Indicator != null && _warningPool != null)
                {
                    _warningPool.Release(_pendingWarnings[i].Indicator);
                }
            }
            _pendingWarnings.Clear();

            for (int i = 0; i < _activeHazards.Count; i++)
            {
                if (_activeHazards[i] != null && _hazardPool != null)
                {
                    _hazardPool.Release(_activeHazards[i]);
                }
            }
            _activeHazards.Clear();
        }

        /// <summary>
        /// Shifts active falling hazards vertically during a world-origin rebase.
        /// </summary>
        public void RebaseHazards(float deltaY)
        {
            for (int i = 0; i < _activeHazards.Count; i++)
            {
                if (_activeHazards[i] != null)
                {
                    _activeHazards[i].RebaseY(deltaY);
                }
            }
        }

        /// <summary>
        /// Recycles any falling hazards that have dropped below cleanupY or been neutralized by invincibility.
        /// </summary>
        public void RecycleHazardsBelow(float cleanupY)
        {
            for (int i = _activeHazards.Count - 1; i >= 0; i--)
            {
                FallingHazard hazard = _activeHazards[i];
                if (hazard == null || !hazard.gameObject.activeSelf || hazard.transform.position.y < cleanupY)
                {
                    _activeHazards.RemoveAt(i);
                    if (hazard != null && _hazardPool != null)
                    {
                        _hazardPool.Release(hazard);
                    }
                }
            }
        }

        private void TickSpawnTimer(float dt, float climbHeight)
        {
            if (_activeHazards.Count + _pendingWarnings.Count >= tuning.MaxConcurrentFallingHazards)
            {
                return;
            }

            _spawnCooldown -= dt;
            if (_spawnCooldown > 0f)
            {
                return;
            }

            _spawnCooldown = ComputeNextSpawnInterval(climbHeight);

            if (_rng != null && _rng.NextDouble() <= tuning.FallingHazardSpawnChance)
            {
                QueueHazardWarning();
            }
        }

        private void QueueHazardWarning()
        {
            float spawnX = ChooseFairSpawnX();
            Transform indicator = _warningPool != null ? _warningPool.Get() : null;

            if (indicator != null && targetCamera != null)
            {
                float topY = targetCamera.transform.position.y + targetCamera.orthographicSize - tuning.FallingWarningTopInset;
                indicator.SetPositionAndRotation(new Vector3(spawnX, topY, 0f), Quaternion.identity);
                indicator.localScale = new Vector3(0.78f, 0.78f, 1f);
            }

            SpriteRenderer sr = indicator != null ? indicator.GetComponent<SpriteRenderer>() : null;
            if (sr != null)
            {
                sr.color = new Color(1f, 0.92f, 0.14f, 1f);
            }

            _pendingWarnings.Add(new PendingWarning
            {
                SpawnX = spawnX,
                RemainingTime = tuning.FallingWarningDuration,
                Indicator = indicator,
                Renderer = sr
            });
        }

        private void UpdatePendingWarnings(float dt, float cameraTop)
        {
            float warningY = cameraTop - tuning.FallingWarningTopInset;
            float spawnY = cameraTop + tuning.FallingHazardSpawnOffset;

            for (int i = _pendingWarnings.Count - 1; i >= 0; i--)
            {
                PendingWarning warning = _pendingWarnings[i];
                warning.RemainingTime -= dt;

                if (warning.Indicator != null)
                {
                    warning.Indicator.position = new Vector3(warning.SpawnX, warningY, 0f);
                    float pulse = 0.75f + 0.18f * Mathf.Abs(Mathf.Sin(Time.time * 18f));
                    warning.Indicator.localScale = new Vector3(pulse, pulse, 1f);
                }

                if (warning.Renderer != null)
                {
                    bool blinkOn = Mathf.Sin(Time.time * 24f) >= -0.2f;
                    Color c = warning.Renderer.color;
                    c.a = blinkOn ? 1f : 0.18f;
                    warning.Renderer.color = c;
                }

                if (warning.RemainingTime <= 0f)
                {
                    _pendingWarnings.RemoveAt(i);
                    if (warning.Indicator != null && _warningPool != null)
                    {
                        _warningPool.Release(warning.Indicator);
                    }

                    SpawnHazardAt(new Vector2(warning.SpawnX, spawnY));
                }
                else
                {
                    _pendingWarnings[i] = warning;
                }
            }
        }

        private void SpawnHazardAt(Vector2 position)
        {
            if (_hazardPool == null)
            {
                return;
            }

            FallingHazard hazard = _hazardPool.Get();
            if (hazard != null)
            {
                hazard.Launch(position, tuning.FallingHazardInitialSpeed, tuning.FallingHazardGravityScale);
                _activeHazards.Add(hazard);
            }
        }

        private float ChooseFairSpawnX()
        {
            float minX = -tuning.PlayfieldHalfWidth + tuning.EdgePadding + 0.55f;
            float maxX = tuning.PlayfieldHalfWidth - tuning.EdgePadding - 0.55f;

            if (_rng == null)
            {
                return 0f;
            }

            float candidateX = minX + (float)_rng.NextDouble() * (maxX - minX);
            for (int attempt = 0; attempt < 5; attempt++)
            {
                bool tooCloseToPrevious = _hasLastSpawnX &&
                    Mathf.Abs(candidateX - _lastSpawnX) < tuning.FallingHazardMinReactionSpacing;

                // Keep a fair escape margin relative to the player's current lane too
                bool directlyAbovePlayer = playerTransform != null &&
                    Mathf.Abs(candidateX - playerTransform.position.x) < 0.7f;

                if (!tooCloseToPrevious && !directlyAbovePlayer)
                {
                    break;
                }

                candidateX = minX + (float)_rng.NextDouble() * (maxX - minX);
            }

            _lastSpawnX = candidateX;
            _hasLastSpawnX = true;
            return candidateX;
        }

        private float ComputeNextSpawnInterval(float climbHeight)
        {
            float minInterval = tuning.FallingHazardIntervalRange.x;
            float maxInterval = tuning.FallingHazardIntervalRange.y;

            if (tuning.DifficultyRampDistance > 0f)
            {
                float t = Mathf.Clamp01(Mathf.Max(0f, climbHeight) / tuning.DifficultyRampDistance);
                maxInterval = Mathf.Lerp(maxInterval, minInterval, t * 0.5f);
            }

            float roll = _rng != null ? (float)_rng.NextDouble() : 0.5f;
            return Mathf.Lerp(minInterval, maxInterval, roll);
        }

        private void InitializePools()
        {
            if (_poolsInitialized || tuning == null || fallingHazardPrefab == null)
            {
                return;
            }

            if (hazardRoot == null)
            {
                hazardRoot = transform;
            }

            _hazardPool = new ObjectPool<FallingHazard>(
                createFunc: CreateFallingHazard,
                actionOnGet: h => { if (h != null) h.gameObject.SetActive(true); },
                actionOnRelease: h =>
                {
                    if (h != null)
                    {
                        h.ResetForPool();
                        h.gameObject.SetActive(false);
                    }
                },
                actionOnDestroy: h => { if (h != null) Destroy(h.gameObject); },
                collectionCheck: true,
                defaultCapacity: tuning.FallingHazardPoolPrewarm,
                maxSize: tuning.FallingHazardPoolMaxSize);

            List<FallingHazard> prewarmed = new List<FallingHazard>(tuning.FallingHazardPoolPrewarm);
            for (int i = 0; i < tuning.FallingHazardPoolPrewarm; i++)
            {
                prewarmed.Add(_hazardPool.Get());
            }
            for (int i = 0; i < prewarmed.Count; i++)
            {
                _hazardPool.Release(prewarmed[i]);
            }

            if (warningIndicatorPrefab != null)
            {
                _warningPool = new ObjectPool<Transform>(
                    createFunc: () => Instantiate(warningIndicatorPrefab, hazardRoot),
                    actionOnGet: w => { if (w != null) w.gameObject.SetActive(true); },
                    actionOnRelease: w => { if (w != null) w.gameObject.SetActive(false); },
                    actionOnDestroy: w => { if (w != null) Destroy(w.gameObject); },
                    collectionCheck: true,
                    defaultCapacity: tuning.MaxConcurrentFallingHazards,
                    maxSize: tuning.MaxConcurrentFallingHazards * 2);

                List<Transform> prewarmWarnings = new List<Transform>(tuning.MaxConcurrentFallingHazards);
                for (int i = 0; i < tuning.MaxConcurrentFallingHazards; i++)
                {
                    prewarmWarnings.Add(_warningPool.Get());
                }
                for (int i = 0; i < prewarmWarnings.Count; i++)
                {
                    _warningPool.Release(prewarmWarnings[i]);
                }
            }

            _poolsInitialized = true;
        }

        private FallingHazard CreateFallingHazard()
        {
            _totalCreatedHazards++;
            if (_poolsInitialized && _totalCreatedHazards > tuning.FallingHazardPoolPrewarm)
            {
                Debug.LogWarning($"{nameof(FallingHazardSpawner)} expanded falling hazard pool to {_totalCreatedHazards} (prewarm was {tuning.FallingHazardPoolPrewarm}).", this);
            }

            return Instantiate(fallingHazardPrefab, hazardRoot);
        }
    }
}
