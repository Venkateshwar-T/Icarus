using System;
using Icarus.Hazards;
using Icarus.Powerups;
using UnityEngine;

namespace Icarus.Core
{
    public readonly struct RunSummary
    {
        public readonly int AltitudeMeters;
        public readonly int BestAltitudeMeters;
        public readonly int CoinsCollected;
        public readonly bool IsNewBest;

        public RunSummary(int altitudeMeters, int bestAltitudeMeters, int coinsCollected, bool isNewBest)
        {
            AltitudeMeters = altitudeMeters;
            BestAltitudeMeters = bestAltitudeMeters;
            CoinsCollected = coinsCollected;
            IsNewBest = isNewBest;
        }
    }

    /// <summary>
    /// Tracks logical climb altitude across origin rebases, collected coins, and persistent best height.
    /// </summary>
    [DisallowMultipleComponent]
    public class RunScoreTracker : MonoBehaviour
    {
        private const string BestAltitudePrefsKey = "Icarus_BestAltitude";

        [SerializeField] private Transform playerTransform = null;
        [SerializeField] private float startOriginY = 0.85f;
        [SerializeField] private bool persistBestAltitude = true;

        private float _rebasedOffsetY;
        private float _highestLogicalY;
        private int _displayedMeters;
        private int _coinsCollected;
        private int _bestMeters;
        private bool _isTracking;

        public int CurrentAltitudeMeters => _displayedMeters;
        public float ContinuousAltitudeMeters => Mathf.Max(0f, _highestLogicalY);
        public int BestAltitudeMeters => _bestMeters;
        public int CoinsCollected => _coinsCollected;
        public float RebasedOffsetY => _rebasedOffsetY;

        public event Action<int> AltitudeChanged;
        public event Action<int> CoinsChanged;
        public event Action<int> BestAltitudeChanged;

        private void Awake()
        {
            _bestMeters = persistBestAltitude ? Mathf.Max(0, PlayerPrefs.GetInt(BestAltitudePrefsKey, 0)) : 0;
        }

        private void OnEnable()
        {
            CoinPickup.Collected -= HandleCoinCollected;
            CoinPickup.Collected += HandleCoinCollected;
            AerialFoe.Stomped -= HandleAerialFoeStomped;
            AerialFoe.Stomped += HandleAerialFoeStomped;
        }

        private void OnDisable()
        {
            CoinPickup.Collected -= HandleCoinCollected;
            AerialFoe.Stomped -= HandleAerialFoeStomped;
        }

        private void LateUpdate()
        {
            if (!_isTracking || playerTransform == null)
            {
                return;
            }

            float logicalY = (playerTransform.position.y - startOriginY) + _rebasedOffsetY;
            if (logicalY > _highestLogicalY)
            {
                _highestLogicalY = logicalY;
                int meters = Mathf.Max(0, Mathf.FloorToInt(_highestLogicalY));
                if (meters != _displayedMeters)
                {
                    _displayedMeters = meters;
                    AltitudeChanged?.Invoke(_displayedMeters);
                }
            }
        }

        public void Initialize(Transform player, bool persist = true)
        {
            playerTransform = player;
            persistBestAltitude = persist;
            if (!persist)
            {
                _bestMeters = 0;
            }
        }

        public void BeginRun()
        {
            _rebasedOffsetY = 0f;
            _highestLogicalY = 0f;
            _displayedMeters = 0;
            _coinsCollected = 0;
            _isTracking = true;

            AltitudeChanged?.Invoke(0);
            CoinsChanged?.Invoke(0);
            BestAltitudeChanged?.Invoke(_bestMeters);
        }

        public void OnOriginRebased(float positiveOffsetMeters)
        {
            _rebasedOffsetY += positiveOffsetMeters;
        }

        public RunSummary FinalizeRun()
        {
            _isTracking = false;
            bool isNewBest = _displayedMeters > _bestMeters;
            if (isNewBest)
            {
                _bestMeters = _displayedMeters;
                if (persistBestAltitude)
                {
                    PlayerPrefs.SetInt(BestAltitudePrefsKey, _bestMeters);
                    PlayerPrefs.Save();
                }
                BestAltitudeChanged?.Invoke(_bestMeters);
            }

            return new RunSummary(_displayedMeters, _bestMeters, _coinsCollected, isNewBest);
        }

        private void HandleCoinCollected(Vector2 _)
        {
            if (!_isTracking)
            {
                return;
            }

            _coinsCollected++;
            CoinsChanged?.Invoke(_coinsCollected);
        }

        private void HandleAerialFoeStomped(Vector2 _)
        {
            if (!_isTracking)
            {
                return;
            }

            _coinsCollected += 2;
            CoinsChanged?.Invoke(_coinsCollected);
        }
    }
}
