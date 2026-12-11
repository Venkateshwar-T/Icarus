using System;
using Icarus.Configuration;
using UnityEngine;

namespace Icarus.World
{
    /// <summary>
    /// Stateless deterministic placement, reachability, theme, and spike-layout rules for vertical chunks.
    /// </summary>
    public static class PlatformPlacementSolver
    {
        private const int MaxCandidateAttempts = 6;
        private const float MinSafeLandingZoneWidth = 1.1f;

        /// <summary>
        /// Derives a deterministic per-chunk seed from the run seed and chunk index.
        /// </summary>
        public static int ComputeChunkSeed(int runSeed, int chunkIndex)
        {
            unchecked
            {
                uint h = (uint)runSeed * 747796405u + 2891336453u;
                h ^= (uint)chunkIndex * 277803737u;
                h = ((h >> 16) ^ h) * 0x45d9f3bu;
                h = ((h >> 16) ^ h) * 0x45d9f3bu;
                h = (h >> 16) ^ h;
                return (int)h;
            }
        }

        /// <summary>
        /// Resolves the repeating 300m visual platform theme cycle (0-300 Day, 300-600 Dusk, 600-900 Storm, 900-1200 Morning, repeating).
        /// </summary>
        public static PlatformTheme ResolveThemeForLogicalY(float logicalY)
        {
            if (logicalY < 0f)
            {
                return PlatformTheme.DayCloud;
            }

            float wrapped = logicalY % 1200f;
            if (wrapped < 300f) return PlatformTheme.DayCloud;
            if (wrapped < 600f) return PlatformTheme.Dusk;
            if (wrapped < 900f) return PlatformTheme.Storm;
            return PlatformTheme.MorningCloud;
        }

        /// <summary>
        /// Validates that a candidate platform sits inside playfield bounds and within the safe jump envelope.
        /// </summary>
        public static bool IsCandidateReachable(
            PlatformAnchor anchor,
            PlatformPlacement candidate,
            WorldGenerationTuning tuning)
        {
            if (tuning == null)
            {
                return false;
            }

            float minAllowedX = -tuning.PlayfieldHalfWidth + tuning.EdgePadding + candidate.Width * 0.5f;
            float maxAllowedX = tuning.PlayfieldHalfWidth - tuning.EdgePadding - candidate.Width * 0.5f;
            if (candidate.Position.x < minAllowedX - 0.001f || candidate.Position.x > maxAllowedX + 0.001f)
            {
                return false;
            }

            float dy = candidate.Position.y - anchor.Position.y;
            if (dy < tuning.VerticalStepRange.x - 0.001f || dy > tuning.VerticalStepRange.y + 0.001f)
            {
                return false;
            }

            float dx = Mathf.Abs(candidate.Position.x - anchor.Position.x);
            return dx <= tuning.MaxHorizontalSeparation + 0.001f;
        }

        /// <summary>
        /// Builds a guaranteed-safe fallback placement stepping toward the playfield center.
        /// </summary>
        public static PlatformPlacement BuildFallbackPlacement(PlatformAnchor anchor, WorldGenerationTuning tuning)
        {
            float width = tuning.PlatformWidthRange.y;
            float minX = -tuning.PlayfieldHalfWidth + tuning.EdgePadding + width * 0.5f;
            float maxX = tuning.PlayfieldHalfWidth - tuning.EdgePadding - width * 0.5f;

            float stepToCenter = Mathf.Clamp(-anchor.Position.x, -tuning.MaxHorizontalSeparation * 0.5f, tuning.MaxHorizontalSeparation * 0.5f);
            float safeX = Mathf.Clamp(anchor.Position.x + stepToCenter, minX, maxX);
            float safeY = anchor.Position.y + tuning.VerticalStepRange.x;

            return new PlatformPlacement(new Vector2(safeX, safeY), width);
        }

        /// <summary>
        /// Checks whether a stationary hazard placed on a platform leaves a wide enough safe landing zone.
        /// </summary>
        public static bool CanPlaceStationaryHazardSafely(PlatformPlacement platform, WorldGenerationTuning tuning)
        {
            if (tuning == null || platform.Width < tuning.MinPlatformWidthForHazard)
            {
                return false;
            }

            float remainingSafeWidth = platform.Width - tuning.PlatformHazardWidth - tuning.PlatformHazardEdgeInset;
            return remainingSafeWidth >= MinSafeLandingZoneWidth;
        }

        public static PlatformBehavior ChoosePrimaryBehavior(System.Random rng, bool isFirstStep, WorldGenerationTuning tuning)
        {
            if (isFirstStep)
            {
                return PlatformBehavior.Standard;
            }

            double roll = rng.NextDouble();
            if (roll < tuning.MovingPlatformChance)
            {
                return PlatformBehavior.Moving;
            }

            if (roll < tuning.MovingPlatformChance + tuning.BreakablePlatformChance)
            {
                return PlatformBehavior.Breakable;
            }

            return PlatformBehavior.Standard;
        }

        public static PlatformPlacement GenerateValidatedPlacement(
            System.Random rng,
            int runSeed,
            int chunkIndex,
            PlatformAnchor anchor,
            WorldGenerationTuning tuning)
        {
            float rampProgress = tuning.DifficultyRampDistance > 0f
                ? Mathf.Clamp01(Mathf.Max(0f, anchor.Position.y) / tuning.DifficultyRampDistance)
                : 0f;

            for (int attempt = 0; attempt < MaxCandidateAttempts; attempt++)
            {
                float width = Lerp(tuning.PlatformWidthRange.x, tuning.PlatformWidthRange.y, NextFloat(rng));
                width = Mathf.Lerp(width, tuning.PlatformWidthRange.x, rampProgress * 0.35f);

                float stepT = Mathf.Lerp(tuning.MinStepWeightAtStart, 1f, rampProgress);
                float maxStepForClimb = Mathf.Lerp(tuning.VerticalStepRange.x, tuning.VerticalStepRange.y, stepT);
                float dy = Lerp(tuning.VerticalStepRange.x, maxStepForClimb, NextFloat(rng));
                float y = anchor.Position.y + dy;

                float playfieldMinX = -tuning.PlayfieldHalfWidth + tuning.EdgePadding + width * 0.5f;
                float playfieldMaxX = tuning.PlayfieldHalfWidth - tuning.EdgePadding - width * 0.5f;
                float reachMinX = Mathf.Max(playfieldMinX, anchor.Position.x - tuning.MaxHorizontalSeparation);
                float reachMaxX = Mathf.Min(playfieldMaxX, anchor.Position.x + tuning.MaxHorizontalSeparation);

                if (reachMinX <= reachMaxX)
                {
                    float x = Lerp(reachMinX, reachMaxX, NextFloat(rng));
                    PlatformPlacement candidate = new PlatformPlacement(new Vector2(x, y), width);
                    if (IsCandidateReachable(anchor, candidate, tuning))
                    {
                        return candidate;
                    }
                }
            }

            Debug.LogWarning($"Fallback platform placement used (runSeed={runSeed}, chunkIndex={chunkIndex}, anchor={anchor.Position}).");
            return BuildFallbackPlacement(anchor, tuning);
        }

        public static bool TryGenerateSecondaryPlacement(
            System.Random rng,
            PlatformPlacement primary,
            WorldGenerationTuning tuning,
            out PlatformPlacement secondary)
        {
            float width = Lerp(tuning.PlatformWidthRange.x, tuning.PlatformWidthRange.y, NextFloat(rng));
            float minX = -tuning.PlayfieldHalfWidth + tuning.EdgePadding + width * 0.5f;
            float maxX = tuning.PlayfieldHalfWidth - tuning.EdgePadding - width * 0.5f;

            float halfGap = primary.Width * 0.5f + width * 0.5f + tuning.MinimumHorizontalSpacing;
            bool placeRight = primary.Position.x < 0f;

            float candidateMinX = placeRight ? primary.Position.x + halfGap : minX;
            float candidateMaxX = placeRight ? maxX : primary.Position.x - halfGap;

            if (candidateMinX > candidateMaxX)
            {
                secondary = default;
                return false;
            }

            float x = Lerp(candidateMinX, candidateMaxX, NextFloat(rng));
            float yJitter = (NextFloat(rng) - 0.5f) * 0.5f;
            secondary = new PlatformPlacement(new Vector2(x, primary.Position.y + yJitter), width);
            return true;
        }

        public static bool TryGenerateStationarySpikes(
            System.Random rng,
            ref PlatformPlacement platform,
            WorldGenerationTuning tuning,
            out int spikeCount,
            out Vector2 firstPos,
            out Vector2 secondPos)
        {
            spikeCount = 0;
            firstPos = default;
            secondPos = default;

            if (!CanPlaceStationaryHazardSafely(platform, tuning))
            {
                return false;
            }

            float rampProgress = tuning.DifficultyRampDistance > 0f
                ? Mathf.Clamp01(Mathf.Max(0f, platform.Position.y) / tuning.DifficultyRampDistance)
                : 0f;

            float probability = Mathf.Lerp(tuning.PlatformHazardProbability, tuning.MaxPlatformHazardProbability, rampProgress);
            if (rng.NextDouble() > probability)
            {
                return false;
            }

            bool useTwoSpikes = rng.NextDouble() < tuning.TwoSpikeProbability;
            if (useTwoSpikes)
            {
                float targetWidth = Lerp(tuning.TwoSpikePlatformWidthRange.x, tuning.TwoSpikePlatformWidthRange.y, NextFloat(rng));
                float maxAllowedWidth = (tuning.PlayfieldHalfWidth - tuning.EdgePadding) * 2f;
                float widenedWidth = Mathf.Min(maxAllowedWidth, Mathf.Max(platform.Width, targetWidth));
                float minX = -tuning.PlayfieldHalfWidth + tuning.EdgePadding + widenedWidth * 0.5f;
                float maxX = tuning.PlayfieldHalfWidth - tuning.EdgePadding - widenedWidth * 0.5f;
                platform = new PlatformPlacement(
                    new Vector2(Mathf.Clamp(platform.Position.x, minX, maxX), platform.Position.y),
                    widenedWidth);
            }

            float edgeOffset = Mathf.Max(0.45f, platform.Width * 0.5f - tuning.PlatformHazardWidth * 0.5f - tuning.PlatformHazardEdgeInset);
            float y = platform.Position.y + tuning.PlatformHazardYOffset;

            // Slots: 0 = Left, 1 = Center, 2 = Right (pick 1 or 2, never all 3 together).
            if (!useTwoSpikes)
            {
                int slot = rng.Next(3);
                float offsetX = slot == 0 ? -edgeOffset : (slot == 2 ? edgeOffset : 0f);
                spikeCount = 1;
                firstPos = new Vector2(platform.Position.x + offsetX, y);
                return true;
            }

            int omittedSlot = rng.Next(3);
            int slotA = omittedSlot == 0 ? 1 : 0;
            int slotB = omittedSlot == 2 ? 1 : 2;
            float offsetA = slotA == 0 ? -edgeOffset : (slotA == 2 ? edgeOffset : 0f);
            float offsetB = slotB == 0 ? -edgeOffset : (slotB == 2 ? edgeOffset : 0f);
            spikeCount = 2;
            firstPos = new Vector2(platform.Position.x + offsetA, y);
            secondPos = new Vector2(platform.Position.x + offsetB, y);
            return true;
        }

        public static float NextFloat(System.Random rng) => (float)rng.NextDouble();

        public static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
