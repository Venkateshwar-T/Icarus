using System;
using Icarus.Configuration;
using Icarus.Hazards;
using Icarus.Powerups;
using UnityEngine;

namespace Icarus.World
{
    /// <summary>
    /// Deterministic candidate placement produced for a single platform inside a chunk.
    /// </summary>
    public readonly struct PlatformPlacement
    {
        public readonly Vector2 Position;
        public readonly float Width;

        public PlatformPlacement(Vector2 position, float width)
        {
            Position = position;
            Width = width;
        }
    }

    /// <summary>
    /// Instantiates deterministic, reachability-validated platforms, hazards, powerups, and coins for one vertical chunk.
    /// </summary>
    public class PlatformChunkBuilder
    {
        private struct StepContext
        {
            public int RunSeed;
            public int ChunkIndex;
            public float LogicalOffsetY;
            public bool EnableCheckpoints;
            public bool TryPowerup;
            public bool SpawnedPowerup;
            public bool TryCoins;
            public int CoinsSpawned;
            public bool TryThermal;
            public bool SpawnedThermal;
            public bool TryAerialFoe;
            public int AerialFoesSpawned;
        }

        public static int ComputeChunkSeed(int runSeed, int chunkIndex) =>
            PlatformPlacementSolver.ComputeChunkSeed(runSeed, chunkIndex);

        public static PlatformTheme ResolveThemeForLogicalY(float logicalY) =>
            PlatformPlacementSolver.ResolveThemeForLogicalY(logicalY);

        public static bool IsCandidateReachable(PlatformAnchor anchor, PlatformPlacement candidate, WorldGenerationTuning tuning) =>
            PlatformPlacementSolver.IsCandidateReachable(anchor, candidate, tuning);

        public static PlatformPlacement BuildFallbackPlacement(PlatformAnchor anchor, WorldGenerationTuning tuning) =>
            PlatformPlacementSolver.BuildFallbackPlacement(anchor, tuning);

        public static bool CanPlaceStationaryHazardSafely(PlatformPlacement platform, WorldGenerationTuning tuning) =>
            PlatformPlacementSolver.CanPlaceStationaryHazardSafely(platform, tuning);

        /// <summary>
        /// Populates a ChunkInstance with validated reachable platforms, variants, obstacles, powerups, and coins.
        /// </summary>
        public void BuildChunk(
            ChunkInstance chunk,
            int runSeed,
            int chunkIndex,
            PlatformAnchor entryAnchor,
            float chunkBottomY,
            WorldGenerationTuning tuning,
            Func<Platform> acquirePlatform,
            Func<HazardDamage> acquireHazard = null,
            Func<HazardDamage> acquireTrapPlatform = null,
            Func<PowerupPickup> acquirePowerup = null,
            Func<CoinPickup> acquireCoin = null,
            Func<ThermalColumn> acquireThermal = null,
            Func<AerialFoe> acquireAerialFoe = null,
            float logicalOffsetY = 0f,
            bool enableCheckpoints = false)
        {
            if (chunk == null || tuning == null || acquirePlatform == null)
            {
                return;
            }

            chunk.BeginChunk(chunkIndex, chunkBottomY);
            System.Random rng = new System.Random(ComputeChunkSeed(runSeed, chunkIndex));

            float targetChunkTopY = chunkBottomY + tuning.ChunkHeight;
            PlatformAnchor currentAnchor = entryAnchor;
            int stepIndex = 0;

            StepContext context = new StepContext
            {
                RunSeed = runSeed,
                ChunkIndex = chunkIndex,
                LogicalOffsetY = logicalOffsetY,
                EnableCheckpoints = enableCheckpoints,
                TryPowerup = acquirePowerup != null && rng.NextDouble() <= tuning.PowerupSpawnChancePerChunk,
                TryCoins = acquireCoin != null && rng.NextDouble() <= tuning.CoinSpawnChancePerChunk,
                TryThermal = chunkIndex >= 1 && acquireThermal != null && rng.NextDouble() <= tuning.ThermalSpawnChancePerChunk,
                TryAerialFoe = chunkIndex >= 2 && acquireAerialFoe != null && rng.NextDouble() <= tuning.AerialFoeSpawnChancePerChunk
            };

            while (currentAnchor.Position.y < targetChunkTopY)
            {
                BuildPrimaryStep(
                    chunk, rng, ref context, currentAnchor, stepIndex, tuning,
                    acquirePlatform, acquireHazard,
                    out PlatformPlacement primary, out PlatformBehavior primaryBehavior,
                    out bool isCheckpointStep, out bool hasSpring, out bool hasHazard);

                PopulatePrimaryRewardsAndThreats(
                    chunk, rng, ref context, currentAnchor, primary, primaryBehavior,
                    stepIndex, isCheckpointStep, hasSpring, hasHazard, tuning,
                    acquirePowerup, acquireCoin, acquireThermal, acquireAerialFoe);

                TryBuildSecondaryStep(
                    chunk, rng, ref context, primary, stepIndex, isCheckpointStep, tuning,
                    acquirePlatform, acquireTrapPlatform, acquireCoin);

                currentAnchor = new PlatformAnchor(primary.Position, primary.Width);
                stepIndex++;
            }

            chunk.CompleteChunk(currentAnchor, currentAnchor.Position.y);
        }

        private static void BuildPrimaryStep(
            ChunkInstance chunk,
            System.Random rng,
            ref StepContext context,
            PlatformAnchor currentAnchor,
            int stepIndex,
            WorldGenerationTuning tuning,
            Func<Platform> acquirePlatform,
            Func<HazardDamage> acquireHazard,
            out PlatformPlacement primary,
            out PlatformBehavior primaryBehavior,
            out bool isCheckpointStep,
            out bool primaryHasSpring,
            out bool primaryHasHazard)
        {
            float anchorLogicalY = currentAnchor.Position.y + context.LogicalOffsetY;
            float nextCheckpointLogicalY = (Mathf.Floor(Mathf.Max(0f, anchorLogicalY + 0.01f) / 300f) + 1f) * 300f;
            float distToCheckpoint = nextCheckpointLogicalY - anchorLogicalY;

            isCheckpointStep = context.EnableCheckpoints &&
                               distToCheckpoint > 0.05f &&
                               distToCheckpoint <= tuning.VerticalStepRange.y + 0.05f;

            primaryHasSpring = false;
            primaryHasHazard = false;
            Vector2 spikePosA = default;
            Vector2 spikePosB = default;
            int spikeCount = 0;

            if (isCheckpointStep)
            {
                primary = new PlatformPlacement(
                    new Vector2(0f, nextCheckpointLogicalY - context.LogicalOffsetY),
                    tuning.StartingPlatformWidth);
                primaryBehavior = PlatformBehavior.Standard;
            }
            else
            {
                primary = PlatformPlacementSolver.GenerateValidatedPlacement(rng, context.RunSeed, context.ChunkIndex, currentAnchor, tuning);
                if (context.EnableCheckpoints &&
                    distToCheckpoint > tuning.VerticalStepRange.y + 0.05f &&
                    distToCheckpoint < tuning.VerticalStepRange.y + 2.0f)
                {
                    float halfStep = Mathf.Clamp(distToCheckpoint * 0.5f, 1.8f, tuning.VerticalStepRange.y);
                    primary = new PlatformPlacement(
                        new Vector2(primary.Position.x, currentAnchor.Position.y + halfStep),
                        primary.Width);
                }

                bool isFirstStepOfRun = context.ChunkIndex == 0 && stepIndex == 0;
                primaryBehavior = PlatformPlacementSolver.ChoosePrimaryBehavior(rng, isFirstStepOfRun, tuning);
                primaryHasSpring = primaryBehavior == PlatformBehavior.Standard &&
                                   !isFirstStepOfRun &&
                                   rng.NextDouble() < tuning.SpringPadChance;

                if (!isFirstStepOfRun && primaryBehavior == PlatformBehavior.Standard && !primaryHasSpring &&
                    acquireHazard != null &&
                    PlatformPlacementSolver.TryGenerateStationarySpikes(rng, ref primary, tuning, out spikeCount, out spikePosA, out spikePosB))
                {
                    primaryHasHazard = spikeCount > 0;
                }
            }

            PlatformTheme primaryTheme = ResolveThemeForLogicalY(primary.Position.y + context.LogicalOffsetY);
            SpawnPlatform(chunk, rng, acquirePlatform, primary, tuning, primaryBehavior, primaryHasSpring, primaryTheme, isCheckpointStep);

            if (primaryHasHazard)
            {
                SpawnHazard(chunk, acquireHazard, spikePosA);
                if (spikeCount >= 2)
                {
                    SpawnHazard(chunk, acquireHazard, spikePosB);
                }
            }
        }

        private static void PopulatePrimaryRewardsAndThreats(
            ChunkInstance chunk,
            System.Random rng,
            ref StepContext context,
            PlatformAnchor currentAnchor,
            PlatformPlacement primary,
            PlatformBehavior primaryBehavior,
            int stepIndex,
            bool isCheckpointStep,
            bool primaryHasSpring,
            bool primaryHasHazard,
            WorldGenerationTuning tuning,
            Func<PowerupPickup> acquirePowerup,
            Func<CoinPickup> acquireCoin,
            Func<ThermalColumn> acquireThermal,
            Func<AerialFoe> acquireAerialFoe)
        {
            if (isCheckpointStep)
            {
                return;
            }

            if (!context.SpawnedPowerup && context.TryPowerup && !primaryHasHazard && !primaryHasSpring &&
                primaryBehavior == PlatformBehavior.Standard && stepIndex >= 1)
            {
                SpawnRandomPowerup(chunk, rng, acquirePowerup, primary.Position + new Vector2(0f, tuning.PowerupYOffset));
                context.SpawnedPowerup = true;
            }
            else if (context.TryCoins && context.CoinsSpawned < 3 && !primaryHasHazard && !primaryHasSpring && stepIndex >= 1)
            {
                SpawnCoin(chunk, acquireCoin, primary.Position + new Vector2(0f, tuning.PowerupYOffset));
                context.CoinsSpawned++;
            }

            if (!context.SpawnedThermal && context.TryThermal && stepIndex == 1)
            {
                SpawnThermalColumn(chunk, rng, acquireThermal, acquireCoin, primary, tuning);
                context.SpawnedThermal = true;
            }
            else if (context.TryAerialFoe && context.AerialFoesSpawned < 1 && stepIndex >= 1 && primaryBehavior != PlatformBehavior.Moving)
            {
                Vector2 midAirPos = new Vector2(
                    Mathf.Clamp((currentAnchor.Position.x + primary.Position.x) * 0.5f, -tuning.PlayfieldHalfWidth + 1.8f, tuning.PlayfieldHalfWidth - 1.8f),
                    (currentAnchor.Position.y + primary.Position.y) * 0.5f);
                SpawnAerialFoe(chunk, rng, acquireAerialFoe, midAirPos, tuning);
                context.AerialFoesSpawned++;
            }
        }

        private static void TryBuildSecondaryStep(
            ChunkInstance chunk,
            System.Random rng,
            ref StepContext context,
            PlatformPlacement primary,
            int stepIndex,
            bool isCheckpointStep,
            WorldGenerationTuning tuning,
            Func<Platform> acquirePlatform,
            Func<HazardDamage> acquireTrapPlatform,
            Func<CoinPickup> acquireCoin)
        {
            if (isCheckpointStep ||
                rng.NextDouble() >= tuning.OptionalSecondaryPlatformChance ||
                !PlatformPlacementSolver.TryGenerateSecondaryPlacement(rng, primary, tuning, out PlatformPlacement secondary))
            {
                return;
            }

            bool isFirstRunStep = context.ChunkIndex == 0 && stepIndex == 0;
            bool spawnAsTrap = !isFirstRunStep && acquireTrapPlatform != null &&
                               rng.NextDouble() < tuning.TrapPlatformChanceOnSecondary;

            if (spawnAsTrap)
            {
                SpawnTrapPlatform(chunk, acquireTrapPlatform, secondary, tuning.PlatformHeight);
                return;
            }

            PlatformBehavior secondaryBehavior = rng.NextDouble() < 0.45 ? PlatformBehavior.Breakable : PlatformBehavior.Standard;
            PlatformTheme secondaryTheme = ResolveThemeForLogicalY(secondary.Position.y + context.LogicalOffsetY);
            SpawnPlatform(chunk, rng, acquirePlatform, secondary, tuning, secondaryBehavior, hasSpringPad: false, secondaryTheme, hasCheckpointFlag: false);

            if (context.TryCoins && context.CoinsSpawned < 3)
            {
                SpawnCoin(chunk, acquireCoin, secondary.Position + new Vector2(0f, tuning.PowerupYOffset));
                context.CoinsSpawned++;
            }
        }

        private static void SpawnRandomPowerup(
            ChunkInstance chunk,
            System.Random rng,
            Func<PowerupPickup> acquirePowerup,
            Vector2 position)
        {
            PowerupPickup pickup = acquirePowerup();
            if (pickup == null)
            {
                return;
            }

            double roll = rng.NextDouble();
            PowerupType type = roll < 0.42
                ? PowerupType.BoostJump
                : (roll < 0.74 ? PowerupType.Shield : PowerupType.Invincibility);

            // Lift BoostJump higher off the platform so it reads clearly as an aerial super-launch.
            Vector2 finalPos = type == PowerupType.BoostJump
                ? position + new Vector2(0f, 0.35f)
                : position;

            pickup.Configure(type, finalPos);
            chunk.AddPowerup(pickup);
        }

        private static void SpawnThermalColumn(
            ChunkInstance chunk,
            System.Random rng,
            Func<ThermalColumn> acquireThermal,
            Func<CoinPickup> acquireCoin,
            PlatformPlacement anchor,
            WorldGenerationTuning tuning)
        {
            ThermalColumn thermal = acquireThermal();
            if (thermal == null)
            {
                return;
            }

            float height = PlatformPlacementSolver.Lerp(tuning.ThermalHeightRange.x, tuning.ThermalHeightRange.y, PlatformPlacementSolver.NextFloat(rng));
            float minX = -tuning.PlayfieldHalfWidth + tuning.ThermalWidth * 0.5f + 0.35f;
            float maxX = tuning.PlayfieldHalfWidth - tuning.ThermalWidth * 0.5f - 0.35f;
            float sideBias = anchor.Position.x >= 0f
                ? PlatformPlacementSolver.Lerp(minX, -0.5f, PlatformPlacementSolver.NextFloat(rng))
                : PlatformPlacementSolver.Lerp(0.5f, maxX, PlatformPlacementSolver.NextFloat(rng));
            float x = Mathf.Clamp(sideBias, minX, maxX);
            float centerY = anchor.Position.y + height * 0.45f;

            thermal.Configure(
                new Vector2(x, centerY),
                tuning.ThermalWidth,
                height,
                tuning.ThermalThrowMultiplier,
                tuning.ThermalDissipationDuration);
            chunk.AddThermal(thermal);

            if (acquireCoin != null)
            {
                int coinCount = rng.Next(3, 5);
                float bottomY = centerY - height * 0.04f;
                float topY = centerY + height * 0.38f;
                for (int c = 0; c < coinCount; c++)
                {
                    float t = coinCount > 1 ? (float)c / (coinCount - 1) : 0.5f;
                    float coinY = Mathf.Lerp(bottomY, topY, t);
                    SpawnCoin(chunk, acquireCoin, new Vector2(x, coinY));
                }
            }
        }

        private static void SpawnAerialFoe(
            ChunkInstance chunk,
            System.Random rng,
            Func<AerialFoe> acquireAerialFoe,
            Vector2 position,
            WorldGenerationTuning tuning)
        {
            AerialFoe foe = acquireAerialFoe();
            if (foe == null)
            {
                return;
            }

            float halfRange = Mathf.Min(
                tuning.AerialFoePatrolHalfRange,
                Mathf.Max(0.4f, tuning.PlayfieldHalfWidth - Mathf.Abs(position.x) - 0.75f));
            float speed = PlatformPlacementSolver.Lerp(tuning.AerialFoePatrolSpeedRange.x, tuning.AerialFoePatrolSpeedRange.y, PlatformPlacementSolver.NextFloat(rng));
            float phase = PlatformPlacementSolver.NextFloat(rng) * Mathf.PI * 2f;

            foe.Configure(position, halfRange, speed, phase, tuning.AerialFoeStompBounceMultiplier);
            chunk.AddAerialFoe(foe);
        }

        private static void SpawnCoin(ChunkInstance chunk, Func<CoinPickup> acquireCoin, Vector2 position)
        {
            CoinPickup coin = acquireCoin();
            if (coin == null)
            {
                return;
            }

            coin.Configure(position);
            chunk.AddCoin(coin);
        }

        private static void SpawnPlatform(
            ChunkInstance chunk,
            System.Random rng,
            Func<Platform> acquirePlatform,
            PlatformPlacement placement,
            WorldGenerationTuning tuning,
            PlatformBehavior behavior,
            bool hasSpringPad,
            PlatformTheme theme,
            bool hasCheckpointFlag)
        {
            Platform platform = acquirePlatform();
            if (platform == null)
            {
                return;
            }

            float moveHalfRange = 0f;
            float moveSpeed = 0f;
            float movePhase = 0f;

            if (behavior == PlatformBehavior.Moving)
            {
                float minX = -tuning.PlayfieldHalfWidth + tuning.EdgePadding + placement.Width * 0.5f;
                float maxX = tuning.PlayfieldHalfWidth - tuning.EdgePadding - placement.Width * 0.5f;
                float maxSafeRange = Mathf.Min(placement.Position.x - minX, maxX - placement.Position.x);
                moveHalfRange = Mathf.Min(tuning.MovingPlatformHalfRange, Mathf.Max(0.4f, maxSafeRange));
                moveSpeed = PlatformPlacementSolver.Lerp(tuning.MovingPlatformSpeedRange.x, tuning.MovingPlatformSpeedRange.y, PlatformPlacementSolver.NextFloat(rng));
                movePhase = PlatformPlacementSolver.NextFloat(rng) * Mathf.PI * 2f;
            }

            float springMult = hasSpringPad ? tuning.SpringPadBoostMultiplier : 0f;
            platform.Configure(
                placement.Position,
                placement.Width,
                tuning.PlatformHeight,
                behavior,
                moveHalfRange,
                moveSpeed,
                movePhase,
                springMult,
                theme,
                hasCheckpointFlag);

            chunk.AddPlatform(platform);
        }

        private static void SpawnHazard(ChunkInstance chunk, Func<HazardDamage> acquireHazard, Vector2 position)
        {
            HazardDamage hazard = acquireHazard();
            if (hazard == null)
            {
                return;
            }

            hazard.Configure(position, topOnly: true);
            chunk.AddHazard(hazard);
        }

        private static void SpawnTrapPlatform(ChunkInstance chunk, Func<HazardDamage> acquireTrapPlatform, PlatformPlacement placement, float height)
        {
            HazardDamage trap = acquireTrapPlatform();
            if (trap == null)
            {
                return;
            }

            trap.ConfigureSized(placement.Position, placement.Width, height, topOnly: true);
            chunk.AddTrapPlatform(trap);
        }
    }
}
