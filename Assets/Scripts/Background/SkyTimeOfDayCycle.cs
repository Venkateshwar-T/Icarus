using UnityEngine;

namespace Icarus.Background
{
    /// <summary>
    /// Interpolated atmospheric and celestial state sampled along the repeating 1200m day-night cycle.
    /// </summary>
    public readonly struct TimeOfDaySample
    {
        public readonly Color TopColor;
        public readonly Color MidColor;
        public readonly Color BottomColor;
        public readonly Color CloudTint;
        public readonly Color SunColor;
        public readonly Color SunGlow;
        public readonly float SunIntensity;
        public readonly float SunAlpha;
        public readonly Vector2 SunNormalizedPos;
        public readonly Color MoonColor;
        public readonly Color MoonGlow;
        public readonly float MoonIntensity;
        public readonly float MoonAlpha;
        public readonly Vector2 MoonNormalizedPos;

        public TimeOfDaySample(
            Color topColor,
            Color midColor,
            Color bottomColor,
            Color cloudTint,
            Color sunColor,
            Color sunGlow,
            float sunIntensity,
            float sunAlpha,
            Vector2 sunNormalizedPos,
            Color moonColor,
            Color moonGlow,
            float moonIntensity,
            float moonAlpha,
            Vector2 moonNormalizedPos)
        {
            TopColor = topColor;
            MidColor = midColor;
            BottomColor = bottomColor;
            CloudTint = cloudTint;
            SunColor = sunColor;
            SunGlow = sunGlow;
            SunIntensity = sunIntensity;
            SunAlpha = sunAlpha;
            SunNormalizedPos = sunNormalizedPos;
            MoonColor = moonColor;
            MoonGlow = moonGlow;
            MoonIntensity = moonIntensity;
            MoonAlpha = moonAlpha;
            MoonNormalizedPos = moonNormalizedPos;
        }
    }

    /// <summary>
    /// Pure altitude-to-atmosphere sampler driving continuous Afternoon -> Dusk -> Night -> Dawn transitions every 1200m.
    /// </summary>
    public static class SkyTimeOfDayCycle
    {
        private readonly struct TimeOfDayKeyframe
        {
            public readonly float T;
            public readonly Color TopColor;
            public readonly Color MidColor;
            public readonly Color BottomColor;
            public readonly Color CloudTint;
            public readonly Color SunColor;
            public readonly Color SunGlow;
            public readonly float SunIntensity;
            public readonly float SunAlpha;
            public readonly Vector2 SunNormalizedPos;
            public readonly Color MoonColor;
            public readonly Color MoonGlow;
            public readonly float MoonIntensity;
            public readonly float MoonAlpha;
            public readonly Vector2 MoonNormalizedPos;

            public TimeOfDayKeyframe(
                float t,
                Color top,
                Color mid,
                Color bottom,
                Color cloudTint,
                Color sunColor,
                Color sunGlow,
                float sunIntensity,
                float sunAlpha,
                Vector2 sunPos,
                Color moonColor,
                Color moonGlow,
                float moonIntensity,
                float moonAlpha,
                Vector2 moonPos)
            {
                T = t;
                TopColor = top;
                MidColor = mid;
                BottomColor = bottom;
                CloudTint = cloudTint;
                SunColor = sunColor;
                SunGlow = sunGlow;
                SunIntensity = sunIntensity;
                SunAlpha = sunAlpha;
                SunNormalizedPos = sunPos;
                MoonColor = moonColor;
                MoonGlow = moonGlow;
                MoonIntensity = moonIntensity;
                MoonAlpha = moonAlpha;
                MoonNormalizedPos = moonPos;
            }
        }

        public const float CycleLengthMeters = 1200f;

        private static readonly TimeOfDayKeyframe[] Keyframes =
        {
            // 0m (0.00): Afternoon
            new TimeOfDayKeyframe(
                0.00f,
                new Color(0.24f, 0.58f, 0.90f, 1f),
                new Color(0.49f, 0.78f, 0.96f, 1f),
                new Color(0.84f, 0.94f, 1.00f, 1f),
                new Color(1.00f, 1.00f, 1.00f, 1f),
                new Color(1.00f, 0.95f, 0.80f, 1f),
                new Color(1.00f, 0.90f, 0.66f, 1f),
                2.30f, 1.00f, new Vector2(-0.61f, 0.54f),
                new Color(0.90f, 0.94f, 1.00f, 1f),
                new Color(0.62f, 0.80f, 1.00f, 1f),
                0.00f, 0.00f, new Vector2(0.75f, 0.10f)),

            // ~216m (0.18): Late Afternoon warming into Dusk
            new TimeOfDayKeyframe(
                0.18f,
                new Color(0.25f, 0.48f, 0.82f, 1f),
                new Color(0.64f, 0.68f, 0.87f, 1f),
                new Color(0.96f, 0.81f, 0.72f, 1f),
                new Color(1.00f, 0.93f, 0.87f, 1f),
                new Color(1.00f, 0.83f, 0.54f, 1f),
                new Color(1.00f, 0.74f, 0.46f, 1f),
                1.95f, 1.00f, new Vector2(-0.36f, 0.36f),
                new Color(0.90f, 0.94f, 1.00f, 1f),
                new Color(0.62f, 0.80f, 1.00f, 1f),
                0.00f, 0.00f, new Vector2(0.72f, 0.14f)),

            // ~336m (0.28): Crossing 300m -> Evening Dusk
            new TimeOfDayKeyframe(
                0.28f,
                new Color(0.22f, 0.25f, 0.54f, 1f),
                new Color(0.68f, 0.38f, 0.46f, 1f),
                new Color(0.98f, 0.63f, 0.41f, 1f),
                new Color(1.00f, 0.76f, 0.65f, 1f),
                new Color(1.00f, 0.62f, 0.30f, 1f),
                new Color(0.98f, 0.48f, 0.24f, 1f),
                1.40f, 0.92f, new Vector2(-0.04f, 0.08f),
                new Color(0.90f, 0.94f, 1.00f, 1f),
                new Color(0.62f, 0.80f, 1.00f, 1f),
                0.00f, 0.00f, new Vector2(0.68f, 0.18f)),

            // ~504m (0.42): Deep Twilight -> Sun setting, Moon beginning ascent
            new TimeOfDayKeyframe(
                0.42f,
                new Color(0.11f, 0.14f, 0.33f, 1f),
                new Color(0.28f, 0.22f, 0.46f, 1f),
                new Color(0.56f, 0.33f, 0.47f, 1f),
                new Color(0.74f, 0.68f, 0.84f, 1f),
                new Color(0.95f, 0.42f, 0.20f, 1f),
                new Color(0.92f, 0.32f, 0.16f, 1f),
                0.65f, 0.28f, new Vector2(0.26f, -0.34f),
                new Color(0.90f, 0.94f, 1.00f, 1f),
                new Color(0.62f, 0.80f, 1.00f, 1f),
                1.25f, 0.62f, new Vector2(0.58f, 0.28f)),

            // ~660m (0.55): Crossing 600m -> Moonlight Night (readable indigo)
            new TimeOfDayKeyframe(
                0.55f,
                new Color(0.07f, 0.11f, 0.24f, 1f),
                new Color(0.13f, 0.20f, 0.39f, 1f),
                new Color(0.23f, 0.33f, 0.55f, 1f),
                new Color(0.64f, 0.76f, 0.96f, 1f),
                new Color(0.95f, 0.42f, 0.20f, 1f),
                new Color(0.92f, 0.32f, 0.16f, 1f),
                0.00f, 0.00f, new Vector2(0.42f, -0.58f),
                new Color(0.92f, 0.96f, 1.00f, 1f),
                new Color(0.62f, 0.82f, 1.00f, 1f),
                1.95f, 1.00f, new Vector2(0.22f, 0.56f)),

            // ~816m (0.68): Late Night gliding toward Dawn
            new TimeOfDayKeyframe(
                0.68f,
                new Color(0.10f, 0.15f, 0.32f, 1f),
                new Color(0.22f, 0.26f, 0.48f, 1f),
                new Color(0.45f, 0.38f, 0.58f, 1f),
                new Color(0.78f, 0.80f, 0.94f, 1f),
                new Color(1.00f, 0.68f, 0.44f, 1f),
                new Color(1.00f, 0.56f, 0.34f, 1f),
                0.00f, 0.00f, new Vector2(-0.78f, -0.22f),
                new Color(0.90f, 0.94f, 1.00f, 1f),
                new Color(0.60f, 0.78f, 0.98f, 1f),
                1.45f, 0.86f, new Vector2(-0.32f, 0.42f)),

            // ~912m (0.76): Crossing 900m -> Dawn into Early Morning
            new TimeOfDayKeyframe(
                0.76f,
                new Color(0.25f, 0.44f, 0.74f, 1f),
                new Color(0.66f, 0.64f, 0.82f, 1f),
                new Color(0.98f, 0.80f, 0.72f, 1f),
                new Color(1.00f, 0.90f, 0.86f, 1f),
                new Color(1.00f, 0.82f, 0.58f, 1f),
                new Color(1.00f, 0.74f, 0.48f, 1f),
                1.35f, 0.82f, new Vector2(-0.74f, 0.16f),
                new Color(0.88f, 0.92f, 0.98f, 1f),
                new Color(0.60f, 0.76f, 0.96f, 1f),
                0.75f, 0.22f, new Vector2(-0.62f, 0.24f)),

            // ~1056m (0.88): Fresh Early Morning
            new TimeOfDayKeyframe(
                0.88f,
                new Color(0.27f, 0.62f, 0.92f, 1f),
                new Color(0.58f, 0.83f, 0.98f, 1f),
                new Color(0.90f, 0.96f, 1.00f, 1f),
                new Color(1.00f, 0.98f, 0.98f, 1f),
                new Color(1.00f, 0.92f, 0.74f, 1f),
                new Color(1.00f, 0.86f, 0.60f, 1f),
                1.95f, 1.00f, new Vector2(-0.66f, 0.40f),
                new Color(0.90f, 0.94f, 1.00f, 1f),
                new Color(0.62f, 0.80f, 1.00f, 1f),
                0.00f, 0.00f, new Vector2(-0.74f, 0.08f)),

            // 1200m (1.00): Back to Afternoon
            new TimeOfDayKeyframe(
                1.00f,
                new Color(0.24f, 0.58f, 0.90f, 1f),
                new Color(0.49f, 0.78f, 0.96f, 1f),
                new Color(0.84f, 0.94f, 1.00f, 1f),
                new Color(1.00f, 1.00f, 1.00f, 1f),
                new Color(1.00f, 0.95f, 0.80f, 1f),
                new Color(1.00f, 0.90f, 0.66f, 1f),
                2.30f, 1.00f, new Vector2(-0.61f, 0.54f),
                new Color(0.90f, 0.94f, 1.00f, 1f),
                new Color(0.62f, 0.80f, 1.00f, 1f),
                0.00f, 0.00f, new Vector2(0.75f, 0.10f))
        };

        /// <summary>
        /// Samples sky gradient, cloud tint, and sun/moon transforms smoothly for a logical altitude in meters.
        /// </summary>
        public static TimeOfDaySample Sample(float altitudeMeters)
        {
            float cycleT = altitudeMeters > 0f ? (altitudeMeters % CycleLengthMeters) / CycleLengthMeters : 0f;
            SampleSegment(cycleT, out TimeOfDayKeyframe a, out TimeOfDayKeyframe b, out float lerpT);

            return new TimeOfDaySample(
                Color.LerpUnclamped(a.TopColor, b.TopColor, lerpT),
                Color.LerpUnclamped(a.MidColor, b.MidColor, lerpT),
                Color.LerpUnclamped(a.BottomColor, b.BottomColor, lerpT),
                Color.LerpUnclamped(a.CloudTint, b.CloudTint, lerpT),
                Color.LerpUnclamped(a.SunColor, b.SunColor, lerpT),
                Color.LerpUnclamped(a.SunGlow, b.SunGlow, lerpT),
                Mathf.Lerp(a.SunIntensity, b.SunIntensity, lerpT),
                Mathf.Lerp(a.SunAlpha, b.SunAlpha, lerpT),
                Vector2.LerpUnclamped(a.SunNormalizedPos, b.SunNormalizedPos, lerpT),
                Color.LerpUnclamped(a.MoonColor, b.MoonColor, lerpT),
                Color.LerpUnclamped(a.MoonGlow, b.MoonGlow, lerpT),
                Mathf.Lerp(a.MoonIntensity, b.MoonIntensity, lerpT),
                Mathf.Lerp(a.MoonAlpha, b.MoonAlpha, lerpT),
                Vector2.LerpUnclamped(a.MoonNormalizedPos, b.MoonNormalizedPos, lerpT));
        }

        private static void SampleSegment(
            float cycleT,
            out TimeOfDayKeyframe keyA,
            out TimeOfDayKeyframe keyB,
            out float smoothT)
        {
            for (int i = 0; i < Keyframes.Length - 1; i++)
            {
                if (cycleT <= Keyframes[i + 1].T)
                {
                    keyA = Keyframes[i];
                    keyB = Keyframes[i + 1];
                    float span = Mathf.Max(0.0001f, keyB.T - keyA.T);
                    float raw = Mathf.Clamp01((cycleT - keyA.T) / span);
                    smoothT = raw * raw * (3f - 2f * raw);
                    return;
                }
            }

            keyA = Keyframes[Keyframes.Length - 1];
            keyB = Keyframes[Keyframes.Length - 1];
            smoothT = 0f;
        }
    }
}
