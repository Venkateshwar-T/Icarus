using System.Collections.Generic;
using Icarus.Configuration;
using Icarus.Hazards;
using Icarus.Powerups;
using UnityEngine;
using UnityEngine.Pool;

namespace Icarus.World
{
    /// <summary>
    /// Manages the active window of procedural chunks ahead of the camera, pools all spawned items, and supports origin rebasing.
    /// </summary>
    [DisallowMultipleComponent]
    public class EndlessWorldGenerator : MonoBehaviour
    {
        [SerializeField] private WorldGenerationTuning tuning;
        [SerializeField] private Platform platformPrefab;
        [SerializeField] private HazardDamage platformHazardPrefab = null;
        [SerializeField] private HazardDamage trapPlatformPrefab = null;
        [SerializeField] private PowerupPickup powerupPrefab = null;
        [SerializeField] private CoinPickup coinPrefab = null;
        [SerializeField] private ThermalColumn thermalColumnPrefab = null;
        [SerializeField] private AerialFoe aerialFoePrefab = null;
        [SerializeField] private Transform worldRoot;
        [SerializeField] private Camera targetCamera;
        [SerializeField] private bool useFixedSeed = false;
        [SerializeField] private int fixedSeed = 12345;

        private readonly PlatformChunkBuilder _chunkBuilder = new PlatformChunkBuilder();
        private readonly List<ChunkInstance> _activeChunks = new List<ChunkInstance>(8);
        private readonly Stack<ChunkInstance> _chunkPool = new Stack<ChunkInstance>(8);

        private ObjectPool<Platform> _platformPool;
        private ObjectPool<HazardDamage> _hazardPool;
        private ObjectPool<HazardDamage> _trapPlatformPool;
        private ObjectPool<PowerupPickup> _powerupPool;
        private ObjectPool<CoinPickup> _coinPool;
        private ObjectPool<ThermalColumn> _thermalPool;
        private ObjectPool<AerialFoe> _aerialFoePool;

        private Platform _startingPlatform;
        private PlatformAnchor _currentAnchor;
        private int _runSeed;
        private int _nextChunkIndex;
        private float _generatedTopY;
        private float _rebasedOffsetY;
        private bool _isRunning;
        private bool _poolInitialized;
        private int _totalCreatedPlatforms;
        private int _totalCreatedPlatformHazards;

        public int ActiveChunkCount => _activeChunks.Count;
        public int CurrentRunSeed => _runSeed;
        public int NextChunkIndex => _nextChunkIndex;
        public float GeneratedTopY => _generatedTopY;
        public int TotalCreatedPlatforms => _totalCreatedPlatforms;
        public int TotalCreatedPlatformHazards => _totalCreatedPlatformHazards;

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

            float camY = targetCamera.transform.position.y;
            float halfHeight = targetCamera.orthographicSize;
            EnsureChunksAhead(camY + halfHeight);
            RecycleChunksBelow(camY - halfHeight);
        }

        /// <summary>
        /// Assigns dependencies at runtime (primarily for tests).
        /// </summary>
        public void Configure(
            WorldGenerationTuning worldTuning,
            Platform prefab,
            Camera cam,
            Transform root = null,
            HazardDamage hazardPrefab = null,
            HazardDamage trapPrefab = null,
            PowerupPickup pickupPrefab = null,
            CoinPickup coinPickupPrefab = null,
            ThermalColumn thermalPrefab = null,
            AerialFoe foePrefab = null)
        {
            tuning = worldTuning;
            platformPrefab = prefab;
            platformHazardPrefab = hazardPrefab;
            trapPlatformPrefab = trapPrefab;
            powerupPrefab = pickupPrefab;
            coinPrefab = coinPickupPrefab;
            thermalColumnPrefab = thermalPrefab;
            aerialFoePrefab = foePrefab;
            targetCamera = cam;
            worldRoot = root != null ? root : transform;
            InitializePools();
        }

        /// <summary>
        /// Resolves the next run seed respecting the fixed-seed debug override.
        /// </summary>
        public int ResolveRunSeed(int fallbackSeed)
        {
            return useFixedSeed ? fixedSeed : fallbackSeed;
        }

        /// <summary>
        /// Starts a new endless run from the safe starting platform and generates initial chunks.
        /// </summary>
        public void InitializeRun(int seed)
        {
            if (!_poolInitialized)
            {
                InitializePools();
            }

            if (tuning == null || _platformPool == null)
            {
                Debug.LogError($"{nameof(EndlessWorldGenerator)} on '{name}' is missing required tuning or prefab references.", this);
                return;
            }

            ResetRun();

            _runSeed = seed;
            _nextChunkIndex = 0;
            _generatedTopY = 0f;
            _rebasedOffsetY = 0f;

            _startingPlatform = AcquirePlatform();
            if (_startingPlatform != null)
            {
                _startingPlatform.Configure(
                    Vector2.zero,
                    tuning.StartingPlatformWidth,
                    tuning.PlatformHeight,
                    PlatformBehavior.Standard,
                    0f,
                    0f,
                    0f,
                    0f,
                    PlatformTheme.DayCloud,
                    hasCheckpointFlag: true);
            }

            _currentAnchor = new PlatformAnchor(Vector2.zero, tuning.StartingPlatformWidth);
            _isRunning = true;

            if (targetCamera != null)
            {
                EnsureChunksAhead(targetCamera.transform.position.y + targetCamera.orthographicSize);
            }
        }

        /// <summary>
        /// Generates deterministic chunks until world coverage exceeds cameraTopY + LookAheadDistance.
        /// </summary>
        public void EnsureChunksAhead(float cameraTopY)
        {
            if (!_isRunning || tuning == null || _platformPool == null)
            {
                return;
            }

            float requiredTopY = cameraTopY + tuning.LookAheadDistance;
            while (_generatedTopY < requiredTopY)
            {
                ChunkInstance chunk = AcquireChunk();
                _chunkBuilder.BuildChunk(
                    chunk,
                    _runSeed,
                    _nextChunkIndex,
                    _currentAnchor,
                    _generatedTopY,
                    tuning,
                    AcquirePlatform,
                    _hazardPool != null ? AcquirePlatformHazard : null,
                    _trapPlatformPool != null ? AcquireTrapPlatform : null,
                    _powerupPool != null ? AcquirePowerup : null,
                    _coinPool != null ? AcquireCoin : null,
                    _thermalPool != null ? AcquireThermal : null,
                    _aerialFoePool != null ? AcquireAerialFoe : null,
                    _rebasedOffsetY,
                    enableCheckpoints: true);

                _activeChunks.Add(chunk);
                _currentAnchor = chunk.ExitAnchor;
                _generatedTopY = chunk.TopY;
                _nextChunkIndex++;
            }
        }

        /// <summary>
        /// Recycles chunks and the starting platform once they fall safely below cameraBottomY - CleanupMargin.
        /// </summary>
        public void RecycleChunksBelow(float cameraBottomY)
        {
            if (tuning == null || _platformPool == null)
            {
                return;
            }

            float cleanupY = cameraBottomY - tuning.CleanupMargin;

            if (_startingPlatform != null && _startingPlatform.transform.position.y < cleanupY)
            {
                ReleasePlatform(_startingPlatform);
                _startingPlatform = null;
            }

            while (_activeChunks.Count > 0 && _activeChunks[0].TopY < cleanupY)
            {
                ChunkInstance oldest = _activeChunks[0];
                _activeChunks.RemoveAt(0);
                oldest.ReleaseAll(ReleasePlatform, ReleasePlatformHazard, ReleaseTrapPlatform, ReleasePowerup, ReleaseCoin, ReleaseThermal, ReleaseAerialFoe);
                _chunkPool.Push(oldest);
            }
        }

        /// <summary>
        /// Shifts all active chunks, anchors, and spawned objects vertically during a world-origin rebase.
        /// </summary>
        public void RebaseWorld(float deltaY)
        {
            _generatedTopY += deltaY;
            _rebasedOffsetY -= deltaY;
            _currentAnchor = new PlatformAnchor(_currentAnchor.Position + new Vector2(0f, deltaY), _currentAnchor.Width);

            if (_startingPlatform != null)
            {
                _startingPlatform.RebaseY(deltaY);
            }

            for (int i = 0; i < _activeChunks.Count; i++)
            {
                _activeChunks[i].RebaseY(deltaY);
            }
        }

        /// <summary>
        /// Returns all active chunks, platforms, hazards, trap platforms, powerups, and coins to their pools.
        /// </summary>
        public void ResetRun()
        {
            _isRunning = false;

            if (_startingPlatform != null)
            {
                ReleasePlatform(_startingPlatform);
                _startingPlatform = null;
            }

            for (int i = 0; i < _activeChunks.Count; i++)
            {
                ChunkInstance chunk = _activeChunks[i];
                chunk.ReleaseAll(ReleasePlatform, ReleasePlatformHazard, ReleaseTrapPlatform, ReleasePowerup, ReleaseCoin, ReleaseThermal, ReleaseAerialFoe);
                _chunkPool.Push(chunk);
            }

            _activeChunks.Clear();
            _nextChunkIndex = 0;
            _generatedTopY = 0f;
            _rebasedOffsetY = 0f;
            _currentAnchor = default;
        }

        private void InitializePools()
        {
            if (_poolInitialized || tuning == null || platformPrefab == null)
            {
                return;
            }

            if (worldRoot == null)
            {
                worldRoot = transform;
            }

            _platformPool = CreatePrewarmedPool(
                CreatePooledPlatform,
                p => { if (p != null) p.gameObject.SetActive(true); },
                p => { if (p != null) { p.ResetForPool(); p.gameObject.SetActive(false); } },
                p => { if (p != null) Destroy(p.gameObject); },
                tuning.PlatformPoolPrewarm,
                tuning.PlatformPoolMaxSize);

            if (platformHazardPrefab != null)
            {
                _hazardPool = CreateHazardPool(platformHazardPrefab, tuning.PlatformHazardPoolPrewarm, tuning.PlatformHazardPoolMaxSize, isSpikeHazard: true);
            }

            if (trapPlatformPrefab != null)
            {
                _trapPlatformPool = CreateHazardPool(trapPlatformPrefab, tuning.TrapPlatformPoolPrewarm, tuning.TrapPlatformPoolMaxSize, isSpikeHazard: false);
            }

            if (powerupPrefab != null)
            {
                _powerupPool = CreateComponentPool(powerupPrefab, tuning.PowerupPoolPrewarm, tuning.PowerupPoolMaxSize, p => p.ResetForPool());
            }

            if (coinPrefab != null)
            {
                _coinPool = CreateComponentPool(coinPrefab, tuning.CoinPoolPrewarm, tuning.CoinPoolMaxSize, c => c.ResetForPool());
            }

            if (thermalColumnPrefab != null)
            {
                _thermalPool = CreateComponentPool(thermalColumnPrefab, tuning.ThermalPoolPrewarm, tuning.ThermalPoolMaxSize, t => t.ResetForPool());
            }

            if (aerialFoePrefab != null)
            {
                _aerialFoePool = CreateComponentPool(aerialFoePrefab, tuning.AerialFoePoolPrewarm, tuning.AerialFoePoolMaxSize, f => f.ResetForPool());
            }

            _poolInitialized = true;
        }

        private ObjectPool<T> CreateComponentPool<T>(T prefab, int prewarm, int maxSize, System.Action<T> onReset) where T : Component
        {
            return CreatePrewarmedPool(
                () => Instantiate(prefab, worldRoot),
                item => { if (item != null) item.gameObject.SetActive(true); },
                item => { if (item != null) { onReset?.Invoke(item); item.gameObject.SetActive(false); } },
                item => { if (item != null) Destroy(item.gameObject); },
                prewarm,
                maxSize);
        }

        private ObjectPool<HazardDamage> CreateHazardPool(HazardDamage prefab, int prewarm, int maxSize, bool isSpikeHazard)
        {
            return CreatePrewarmedPool(
                () =>
                {
                    if (isSpikeHazard)
                    {
                        _totalCreatedPlatformHazards++;
                        if (_poolInitialized && _totalCreatedPlatformHazards > tuning.PlatformHazardPoolPrewarm)
                        {
                            Debug.LogWarning($"{nameof(EndlessWorldGenerator)} expanded platform hazard pool to {_totalCreatedPlatformHazards}.", this);
                        }
                    }
                    return Instantiate(prefab, worldRoot);
                },
                h => { if (h != null) h.gameObject.SetActive(true); },
                h => { if (h != null) { h.ResetForPool(); h.gameObject.SetActive(false); } },
                h => { if (h != null) Destroy(h.gameObject); },
                prewarm,
                maxSize);
        }

        private static ObjectPool<T> CreatePrewarmedPool<T>(
            System.Func<T> createFunc,
            System.Action<T> onGet,
            System.Action<T> onRelease,
            System.Action<T> onDestroy,
            int prewarmCount,
            int maxSize) where T : class
        {
            ObjectPool<T> pool = new ObjectPool<T>(createFunc, onGet, onRelease, onDestroy, true, prewarmCount, maxSize);
            List<T> prewarmed = new List<T>(prewarmCount);
            for (int i = 0; i < prewarmCount; i++)
            {
                prewarmed.Add(pool.Get());
            }
            for (int i = 0; i < prewarmed.Count; i++)
            {
                pool.Release(prewarmed[i]);
            }
            return pool;
        }

        private Platform CreatePooledPlatform()
        {
            _totalCreatedPlatforms++;
            if (_poolInitialized && _totalCreatedPlatforms > tuning.PlatformPoolPrewarm)
            {
                Debug.LogWarning($"{nameof(EndlessWorldGenerator)} expanded platform pool to {_totalCreatedPlatforms} (prewarm was {tuning.PlatformPoolPrewarm}).", this);
            }

            return Instantiate(platformPrefab, worldRoot);
        }

        private Platform AcquirePlatform() => _platformPool?.Get();
        private void ReleasePlatform(Platform platform) { if (platform != null && _platformPool != null) _platformPool.Release(platform); }

        private HazardDamage AcquirePlatformHazard() => _hazardPool?.Get();
        private void ReleasePlatformHazard(HazardDamage hazard) { if (hazard != null && _hazardPool != null) _hazardPool.Release(hazard); }

        private HazardDamage AcquireTrapPlatform() => _trapPlatformPool?.Get();
        private void ReleaseTrapPlatform(HazardDamage trap) { if (trap != null && _trapPlatformPool != null) _trapPlatformPool.Release(trap); }

        private PowerupPickup AcquirePowerup() => _powerupPool?.Get();
        private void ReleasePowerup(PowerupPickup pickup) { if (pickup != null && _powerupPool != null) _powerupPool.Release(pickup); }

        private CoinPickup AcquireCoin() => _coinPool?.Get();
        private void ReleaseCoin(CoinPickup coin) { if (coin != null && _coinPool != null) _coinPool.Release(coin); }

        private ThermalColumn AcquireThermal() => _thermalPool?.Get();
        private void ReleaseThermal(ThermalColumn thermal) { if (thermal != null && _thermalPool != null) _thermalPool.Release(thermal); }

        private AerialFoe AcquireAerialFoe() => _aerialFoePool?.Get();
        private void ReleaseAerialFoe(AerialFoe foe) { if (foe != null && _aerialFoePool != null) _aerialFoePool.Release(foe); }

        private ChunkInstance AcquireChunk() => _chunkPool.Count > 0 ? _chunkPool.Pop() : new ChunkInstance();
    }
}
