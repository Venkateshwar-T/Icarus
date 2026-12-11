using UnityEngine;

namespace Icarus.Configuration
{
    /// <summary>
    /// Designer-editable procedural chunk sizing, airy pacing, platform variants, obstacles, powerups, coins, and pooling settings.
    /// </summary>
    [CreateAssetMenu(fileName = "WorldGenerationTuning", menuName = "Icarus/World Generation Tuning")]
    public class WorldGenerationTuning : ScriptableObject
    {
        [Header("Chunk Streaming & Origin Rebase")]
        [SerializeField, Min(4f)] private float chunkHeight = 16f;
        [SerializeField, Min(4f)] private float lookAheadDistance = 28f;
        [SerializeField, Min(1f)] private float cleanupMargin = 8f;
        [SerializeField, Min(50f)] private float originRebaseThreshold = 500f;

        [Header("Playfield & Platform Dimensions")]
        [SerializeField, Min(1f)] private float playfieldHalfWidth = 4.5f;
        [SerializeField, Min(0f)] private float edgePadding = 0.3f;
        [SerializeField, Min(1f)] private float startingPlatformWidth = 6.5f;
        [SerializeField] private Vector2 platformWidthRange = new Vector2(1.3f, 2.05f);
        [SerializeField, Min(0.1f)] private float platformHeight = 0.24f;

        [Header("Reachability Envelope (Airy Pacing)")]
        [SerializeField] private Vector2 verticalStepRange = new Vector2(3.85f, 4.65f);
        [SerializeField, Min(0.5f)] private float maxHorizontalSeparation = 3.8f;
        [SerializeField, Min(0.2f)] private float minimumHorizontalSpacing = 1.35f;
        [SerializeField, Range(0f, 1f)] private float optionalSecondaryPlatformChance = 0.22f;

        [Header("Platform Varieties & Spring Pads")]
        [SerializeField, Range(0f, 1f)] private float movingPlatformChance = 0.18f;
        [SerializeField] private Vector2 movingPlatformSpeedRange = new Vector2(1.3f, 2.3f);
        [SerializeField, Min(0.5f)] private float movingPlatformHalfRange = 1.5f;
        [SerializeField, Range(0f, 1f)] private float breakablePlatformChance = 0.14f;
        [SerializeField, Range(0f, 1f)] private float springPadChance = 0.12f;
        [SerializeField, Min(1.2f)] private float springPadBoostMultiplier = 1.38f;

        [Header("Thermal Wind Columns & Aerial Foes")]
        [SerializeField, Range(0f, 1f)] private float thermalSpawnChancePerChunk = 0.36f;
        [SerializeField, Min(0.5f)] private float thermalWidth = 1.45f;
        [SerializeField] private Vector2 thermalHeightRange = new Vector2(5.5f, 7.5f);
        [SerializeField, Min(1.1f)] private float thermalThrowMultiplier = 1.75f;
        [SerializeField, Min(0.2f)] private float thermalDissipationDuration = 0.85f;
        [SerializeField, Range(0f, 1f)] private float aerialFoeSpawnChancePerChunk = 0.45f;
        [SerializeField, Min(0.3f)] private float aerialFoePatrolHalfRange = 1.55f;
        [SerializeField] private Vector2 aerialFoePatrolSpeedRange = new Vector2(1.5f, 2.5f);
        [SerializeField, Min(1.1f)] private float aerialFoeStompBounceMultiplier = 1.38f;

        [Header("Platform Hazards & Trap Platforms")]
        [SerializeField, Range(0f, 1f)] private float platformHazardProbability = 0.22f;
        [SerializeField, Range(0f, 1f)] private float maxPlatformHazardProbability = 0.4f;
        [SerializeField, Min(1f)] private float minPlatformWidthForHazard = 1.85f;
        [SerializeField, Min(0.2f)] private float platformHazardWidth = 0.48f;
        [SerializeField, Min(0f)] private float platformHazardYOffset = 0.24f;
        [SerializeField, Min(0f)] private float platformHazardEdgeInset = 0.08f;
        [SerializeField, Range(0f, 1f)] private float twoSpikeProbability = 0.38f;
        [SerializeField] private Vector2 twoSpikePlatformWidthRange = new Vector2(2.35f, 2.65f);
        [SerializeField, Range(0f, 1f)] private float trapPlatformChanceOnSecondary = 0.28f;

        [Header("Falling Hazards")]
        [SerializeField, Range(0f, 1f)] private float fallingHazardSpawnChance = 0.8f;
        [SerializeField] private Vector2 fallingHazardIntervalRange = new Vector2(2.8f, 4.4f);
        [SerializeField, Min(0.1f)] private float fallingWarningDuration = 0.85f;
        [SerializeField, Min(0.1f)] private float fallingWarningTopInset = 0.7f;
        [SerializeField, Min(0.2f)] private float fallingHazardSpawnOffset = 1.2f;
        [SerializeField, Min(0f)] private float fallingHazardInitialSpeed = 3.8f;
        [SerializeField, Min(0.1f)] private float fallingHazardGravityScale = 1.2f;
        [SerializeField, Min(0.5f)] private float fallingHazardMinReactionSpacing = 1.8f;
        [SerializeField, Min(1)] private int maxConcurrentFallingHazards = 2;

        [Header("Powerups & Coins")]
        [SerializeField, Range(0f, 1f)] private float powerupSpawnChancePerChunk = 0.5f;
        [SerializeField, Min(0f)] private float powerupYOffset = 0.6f;
        [SerializeField, Range(0f, 1f)] private float coinSpawnChancePerChunk = 0.75f;

        [Header("Difficulty Ramp")]
        [SerializeField, Min(0f)] private float difficultyRampDistance = 260f;
        [SerializeField, Range(0f, 1f)] private float minStepWeightAtStart = 0.25f;

        [Header("Pooling")]
        [SerializeField, Min(1)] private int platformPoolPrewarm = 22;
        [SerializeField, Min(4)] private int platformPoolMaxSize = 52;
        [SerializeField, Min(1)] private int platformHazardPoolPrewarm = 12;
        [SerializeField, Min(2)] private int platformHazardPoolMaxSize = 32;
        [SerializeField, Min(1)] private int trapPlatformPoolPrewarm = 4;
        [SerializeField, Min(2)] private int trapPlatformPoolMaxSize = 12;
        [SerializeField, Min(1)] private int powerupPoolPrewarm = 4;
        [SerializeField, Min(2)] private int powerupPoolMaxSize = 10;
        [SerializeField, Min(1)] private int coinPoolPrewarm = 12;
        [SerializeField, Min(2)] private int coinPoolMaxSize = 32;
        [SerializeField, Min(1)] private int fallingHazardPoolPrewarm = 4;
        [SerializeField, Min(2)] private int fallingHazardPoolMaxSize = 10;
        [SerializeField, Min(1)] private int thermalPoolPrewarm = 4;
        [SerializeField, Min(2)] private int thermalPoolMaxSize = 10;
        [SerializeField, Min(1)] private int aerialFoePoolPrewarm = 4;
        [SerializeField, Min(2)] private int aerialFoePoolMaxSize = 12;

        public float ChunkHeight => chunkHeight;
        public float LookAheadDistance => lookAheadDistance;
        public float CleanupMargin => cleanupMargin;
        public float OriginRebaseThreshold => originRebaseThreshold;

        public float PlayfieldHalfWidth => playfieldHalfWidth;
        public float EdgePadding => edgePadding;
        public float StartingPlatformWidth => startingPlatformWidth;
        public Vector2 PlatformWidthRange => platformWidthRange;
        public float PlatformHeight => platformHeight;

        public Vector2 VerticalStepRange => verticalStepRange;
        public float MaxHorizontalSeparation => maxHorizontalSeparation;
        public float MinimumHorizontalSpacing => minimumHorizontalSpacing;
        public float OptionalSecondaryPlatformChance => optionalSecondaryPlatformChance;

        public float MovingPlatformChance => movingPlatformChance;
        public Vector2 MovingPlatformSpeedRange => movingPlatformSpeedRange;
        public float MovingPlatformHalfRange => movingPlatformHalfRange;
        public float BreakablePlatformChance => breakablePlatformChance;
        public float SpringPadChance => springPadChance;
        public float SpringPadBoostMultiplier => springPadBoostMultiplier;

        public float ThermalSpawnChancePerChunk => thermalSpawnChancePerChunk;
        public float ThermalWidth => thermalWidth;
        public Vector2 ThermalHeightRange => thermalHeightRange;
        public float ThermalThrowMultiplier => thermalThrowMultiplier;
        public float ThermalDissipationDuration => thermalDissipationDuration;
        public float AerialFoeSpawnChancePerChunk => aerialFoeSpawnChancePerChunk;
        public float AerialFoePatrolHalfRange => aerialFoePatrolHalfRange;
        public Vector2 AerialFoePatrolSpeedRange => aerialFoePatrolSpeedRange;
        public float AerialFoeStompBounceMultiplier => aerialFoeStompBounceMultiplier;

        public float PlatformHazardProbability => platformHazardProbability;
        public float MaxPlatformHazardProbability => maxPlatformHazardProbability;
        public float MinPlatformWidthForHazard => minPlatformWidthForHazard;
        public float PlatformHazardWidth => platformHazardWidth;
        public float PlatformHazardYOffset => platformHazardYOffset;
        public float PlatformHazardEdgeInset => platformHazardEdgeInset;
        public float TwoSpikeProbability => twoSpikeProbability;
        public Vector2 TwoSpikePlatformWidthRange => twoSpikePlatformWidthRange;
        public float TrapPlatformChanceOnSecondary => trapPlatformChanceOnSecondary;

        public float FallingHazardSpawnChance => fallingHazardSpawnChance;
        public Vector2 FallingHazardIntervalRange => fallingHazardIntervalRange;
        public float FallingWarningDuration => fallingWarningDuration;
        public float FallingWarningTopInset => fallingWarningTopInset;
        public float FallingHazardSpawnOffset => fallingHazardSpawnOffset;
        public float FallingHazardInitialSpeed => fallingHazardInitialSpeed;
        public float FallingHazardGravityScale => fallingHazardGravityScale;
        public float FallingHazardMinReactionSpacing => fallingHazardMinReactionSpacing;
        public int MaxConcurrentFallingHazards => maxConcurrentFallingHazards;

        public float PowerupSpawnChancePerChunk => powerupSpawnChancePerChunk;
        public float PowerupYOffset => powerupYOffset;
        public float CoinSpawnChancePerChunk => coinSpawnChancePerChunk;

        public float DifficultyRampDistance => difficultyRampDistance;
        public float MinStepWeightAtStart => minStepWeightAtStart;

        public int PlatformPoolPrewarm => platformPoolPrewarm;
        public int PlatformPoolMaxSize => platformPoolMaxSize;
        public int PlatformHazardPoolPrewarm => platformHazardPoolPrewarm;
        public int PlatformHazardPoolMaxSize => platformHazardPoolMaxSize;
        public int TrapPlatformPoolPrewarm => trapPlatformPoolPrewarm;
        public int TrapPlatformPoolMaxSize => trapPlatformPoolMaxSize;
        public int PowerupPoolPrewarm => powerupPoolPrewarm;
        public int PowerupPoolMaxSize => powerupPoolMaxSize;
        public int CoinPoolPrewarm => coinPoolPrewarm;
        public int CoinPoolMaxSize => coinPoolMaxSize;
        public int FallingHazardPoolPrewarm => fallingHazardPoolPrewarm;
        public int FallingHazardPoolMaxSize => fallingHazardPoolMaxSize;
        public int ThermalPoolPrewarm => thermalPoolPrewarm;
        public int ThermalPoolMaxSize => thermalPoolMaxSize;
        public int AerialFoePoolPrewarm => aerialFoePoolPrewarm;
        public int AerialFoePoolMaxSize => aerialFoePoolMaxSize;

        private void OnValidate()
        {
            chunkHeight = Mathf.Max(4f, chunkHeight);
            lookAheadDistance = Mathf.Max(4f, lookAheadDistance);
            cleanupMargin = Mathf.Max(1f, cleanupMargin);
            originRebaseThreshold = Mathf.Max(50f, originRebaseThreshold);

            playfieldHalfWidth = Mathf.Max(1f, playfieldHalfWidth);
            edgePadding = Mathf.Clamp(edgePadding, 0f, playfieldHalfWidth * 0.4f);
            startingPlatformWidth = Mathf.Clamp(startingPlatformWidth, 1f, playfieldHalfWidth * 2f);

            float minWidth = Mathf.Max(0.5f, platformWidthRange.x);
            float maxWidth = Mathf.Clamp(Mathf.Max(minWidth, platformWidthRange.y), minWidth, (playfieldHalfWidth - edgePadding) * 2f);
            platformWidthRange = new Vector2(minWidth, maxWidth);
            platformHeight = Mathf.Max(0.1f, platformHeight);

            float minStep = Mathf.Max(0.5f, verticalStepRange.x);
            float maxStep = Mathf.Max(minStep, verticalStepRange.y);
            verticalStepRange = new Vector2(minStep, maxStep);

            maxHorizontalSeparation = Mathf.Max(0.5f, maxHorizontalSeparation);
            minimumHorizontalSpacing = Mathf.Max(0.2f, minimumHorizontalSpacing);
            optionalSecondaryPlatformChance = Mathf.Clamp01(optionalSecondaryPlatformChance);

            movingPlatformChance = Mathf.Clamp01(movingPlatformChance);
            float minMoveSpd = Mathf.Max(0.2f, movingPlatformSpeedRange.x);
            float maxMoveSpd = Mathf.Max(minMoveSpd, movingPlatformSpeedRange.y);
            movingPlatformSpeedRange = new Vector2(minMoveSpd, maxMoveSpd);
            movingPlatformHalfRange = Mathf.Max(0.5f, movingPlatformHalfRange);
            breakablePlatformChance = Mathf.Clamp01(breakablePlatformChance);
            springPadChance = Mathf.Clamp01(springPadChance);
            springPadBoostMultiplier = Mathf.Max(1.2f, springPadBoostMultiplier);

            thermalSpawnChancePerChunk = Mathf.Clamp01(thermalSpawnChancePerChunk);
            thermalWidth = Mathf.Max(0.5f, thermalWidth);
            thermalHeightRange = new Vector2(Mathf.Max(2f, thermalHeightRange.x), Mathf.Max(Mathf.Max(2f, thermalHeightRange.x), thermalHeightRange.y));
            thermalThrowMultiplier = Mathf.Max(1.1f, thermalThrowMultiplier);
            thermalDissipationDuration = Mathf.Max(0.2f, thermalDissipationDuration);
            aerialFoeSpawnChancePerChunk = Mathf.Clamp01(aerialFoeSpawnChancePerChunk);
            aerialFoePatrolHalfRange = Mathf.Max(0.3f, aerialFoePatrolHalfRange);
            aerialFoePatrolSpeedRange = new Vector2(Mathf.Max(0.2f, aerialFoePatrolSpeedRange.x), Mathf.Max(Mathf.Max(0.2f, aerialFoePatrolSpeedRange.x), aerialFoePatrolSpeedRange.y));
            aerialFoeStompBounceMultiplier = Mathf.Max(1.1f, aerialFoeStompBounceMultiplier);

            platformHazardProbability = Mathf.Clamp01(platformHazardProbability);
            maxPlatformHazardProbability = Mathf.Clamp(maxPlatformHazardProbability, platformHazardProbability, 1f);
            minPlatformWidthForHazard = Mathf.Max(1f, minPlatformWidthForHazard);
            platformHazardWidth = Mathf.Max(0.2f, platformHazardWidth);
            platformHazardYOffset = Mathf.Max(0f, platformHazardYOffset);
            platformHazardEdgeInset = Mathf.Max(0f, platformHazardEdgeInset);
            twoSpikeProbability = Mathf.Clamp01(twoSpikeProbability);
            float minTwoW = Mathf.Max(1.8f, twoSpikePlatformWidthRange.x);
            twoSpikePlatformWidthRange = new Vector2(minTwoW, Mathf.Clamp(Mathf.Max(minTwoW, twoSpikePlatformWidthRange.y), minTwoW, (playfieldHalfWidth - edgePadding) * 2f));
            trapPlatformChanceOnSecondary = Mathf.Clamp01(trapPlatformChanceOnSecondary);

            fallingHazardSpawnChance = Mathf.Clamp01(fallingHazardSpawnChance);
            float minInt = Mathf.Max(0.5f, fallingHazardIntervalRange.x);
            float maxInt = Mathf.Max(minInt, fallingHazardIntervalRange.y);
            fallingHazardIntervalRange = new Vector2(minInt, maxInt);
            fallingWarningDuration = Mathf.Max(0.1f, fallingWarningDuration);
            fallingWarningTopInset = Mathf.Max(0.1f, fallingWarningTopInset);
            fallingHazardSpawnOffset = Mathf.Max(0.2f, fallingHazardSpawnOffset);
            fallingHazardInitialSpeed = Mathf.Max(0f, fallingHazardInitialSpeed);
            fallingHazardGravityScale = Mathf.Max(0.1f, fallingHazardGravityScale);
            fallingHazardMinReactionSpacing = Mathf.Max(0.5f, fallingHazardMinReactionSpacing);
            maxConcurrentFallingHazards = Mathf.Max(1, maxConcurrentFallingHazards);

            powerupSpawnChancePerChunk = Mathf.Clamp01(powerupSpawnChancePerChunk);
            powerupYOffset = Mathf.Max(0f, powerupYOffset);
            coinSpawnChancePerChunk = Mathf.Clamp01(coinSpawnChancePerChunk);

            difficultyRampDistance = Mathf.Max(0f, difficultyRampDistance);
            minStepWeightAtStart = Mathf.Clamp01(minStepWeightAtStart);
            platformPoolPrewarm = Mathf.Max(1, platformPoolPrewarm);
            platformPoolMaxSize = Mathf.Max(platformPoolPrewarm, platformPoolMaxSize);
            platformHazardPoolPrewarm = Mathf.Max(1, platformHazardPoolPrewarm);
            platformHazardPoolMaxSize = Mathf.Max(platformHazardPoolPrewarm, platformHazardPoolMaxSize);
            trapPlatformPoolPrewarm = Mathf.Max(1, trapPlatformPoolPrewarm);
            trapPlatformPoolMaxSize = Mathf.Max(trapPlatformPoolPrewarm, trapPlatformPoolMaxSize);
            powerupPoolPrewarm = Mathf.Max(1, powerupPoolPrewarm);
            powerupPoolMaxSize = Mathf.Max(powerupPoolPrewarm, powerupPoolMaxSize);
            coinPoolPrewarm = Mathf.Max(1, coinPoolPrewarm);
            coinPoolMaxSize = Mathf.Max(coinPoolPrewarm, coinPoolMaxSize);
            fallingHazardPoolPrewarm = Mathf.Max(1, fallingHazardPoolPrewarm);
            fallingHazardPoolMaxSize = Mathf.Max(fallingHazardPoolPrewarm, fallingHazardPoolMaxSize);
            thermalPoolPrewarm = Mathf.Max(1, thermalPoolPrewarm);
            thermalPoolMaxSize = Mathf.Max(thermalPoolPrewarm, thermalPoolMaxSize);
            aerialFoePoolPrewarm = Mathf.Max(1, aerialFoePoolPrewarm);
            aerialFoePoolMaxSize = Mathf.Max(aerialFoePoolPrewarm, aerialFoePoolMaxSize);
        }
    }
}
