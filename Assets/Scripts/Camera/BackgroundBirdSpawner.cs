using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace Icarus.CameraControl
{
    /// <summary>
    /// Spawns and recycles non-interactive pooled flying background birds across the viewport.
    /// </summary>
    [DisallowMultipleComponent]
    public class BackgroundBirdSpawner : MonoBehaviour
    {
        [SerializeField] private BackgroundBird birdPrefab = null;
        [SerializeField] private Camera targetCamera = null;
        [SerializeField] private Transform birdRoot = null;
        [SerializeField] private Vector2 spawnIntervalRange = new Vector2(2.6f, 4.8f);
        [SerializeField] private Vector2 speedRange = new Vector2(1.6f, 2.7f);
        [SerializeField, Min(1)] private int maxConcurrentBirds = 3;

        private readonly List<BackgroundBird> _activeBirds = new List<BackgroundBird>(4);
        private ObjectPool<BackgroundBird> _birdPool;
        private System.Random _rng;
        private float _spawnTimer;
        private bool _poolsInitialized;
        private bool _isRunning;
        private Color _ambientTint = Color.white;

        private void Awake()
        {
            InitializePool();
        }

        private void Update()
        {
            if (!_isRunning || _birdPool == null || targetCamera == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            float camY = targetCamera.transform.position.y;
            float halfH = targetCamera.orthographicSize;

            for (int i = _activeBirds.Count - 1; i >= 0; i--)
            {
                BackgroundBird bird = _activeBirds[i];
                if (bird == null ||
                    bird.transform.position.y < camY - halfH - 2f ||
                    bird.TickAndShouldRecycle(dt))
                {
                    _activeBirds.RemoveAt(i);
                    if (bird != null) _birdPool.Release(bird);
                }
            }

            if (_activeBirds.Count >= maxConcurrentBirds)
            {
                return;
            }

            _spawnTimer -= dt;
            if (_spawnTimer <= 0f)
            {
                SpawnBird(camY, halfH);
                _spawnTimer = NextRange(spawnIntervalRange.x, spawnIntervalRange.y);
            }
        }

        public void BeginRun(int seed)
        {
            InitializePool();
            StopAndClear();

            if (_birdPool == null)
            {
                return;
            }

            _rng = new System.Random(unchecked(seed ^ 0x3B1D9A21));
            _spawnTimer = 0.8f;
            _isRunning = true;
        }

        public void StopAndClear()
        {
            _isRunning = false;
            for (int i = 0; i < _activeBirds.Count; i++)
            {
                if (_activeBirds[i] != null && _birdPool != null)
                {
                    _birdPool.Release(_activeBirds[i]);
                }
            }
            _activeBirds.Clear();
        }

        public void SetAmbientTint(Color tint)
        {
            _ambientTint = tint;
            for (int i = 0; i < _activeBirds.Count; i++)
            {
                if (_activeBirds[i] != null)
                {
                    _activeBirds[i].SetTint(tint);
                }
            }
        }

        public void RebaseBirds(float deltaY)
        {
            for (int i = 0; i < _activeBirds.Count; i++)
            {
                if (_activeBirds[i] != null)
                {
                    _activeBirds[i].RebaseY(deltaY);
                }
            }
        }

        private void SpawnBird(float camY, float halfHeight)
        {
            BackgroundBird bird = _birdPool.Get();
            if (bird == null)
            {
                return;
            }

            bool fromLeft = _rng == null || _rng.NextDouble() < 0.5;
            float startX = fromLeft ? -5.8f : 5.8f;
            float speed = NextRange(speedRange.x, speedRange.y) * (fromLeft ? 1f : -1f);
            float startY = camY + NextRange(-halfHeight * 0.25f, halfHeight * 0.85f);
            float scale = NextRange(0.86f, 1.14f);
            float bobAmp = NextRange(0.14f, 0.28f);
            float bobFreq = NextRange(2.2f, 3.6f);
            float flapInterval = NextRange(0.12f, 0.18f);

            bird.Configure(new Vector2(startX, startY), speed, bobAmp, bobFreq, flapInterval, scale);
            bird.SetTint(_ambientTint);
            _activeBirds.Add(bird);
        }

        private float NextRange(float min, float max)
        {
            if (_rng == null) return (min + max) * 0.5f;
            return min + (float)_rng.NextDouble() * (max - min);
        }

        private void InitializePool()
        {
            if (_poolsInitialized || birdPrefab == null)
            {
                return;
            }

            if (birdRoot == null)
            {
                birdRoot = transform;
            }

            _birdPool = new ObjectPool<BackgroundBird>(
                createFunc: () => Instantiate(birdPrefab, birdRoot),
                actionOnGet: b => { if (b != null) b.gameObject.SetActive(true); },
                actionOnRelease: b => { if (b != null) b.gameObject.SetActive(false); },
                actionOnDestroy: b => { if (b != null) Destroy(b.gameObject); },
                collectionCheck: true,
                defaultCapacity: 4,
                maxSize: 8);

            List<BackgroundBird> prewarm = new List<BackgroundBird>(4);
            for (int i = 0; i < 4; i++) prewarm.Add(_birdPool.Get());
            for (int i = 0; i < prewarm.Count; i++) _birdPool.Release(prewarm[i]);

            _poolsInitialized = true;
        }
    }
}
