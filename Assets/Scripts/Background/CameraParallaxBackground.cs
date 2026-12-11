using System;
using System.Collections.Generic;
using Icarus.CameraControl;
using Icarus.Core;
using UnityEngine;

namespace Icarus.Background
{
    /// <summary>
    /// Drives camera-relative sky sizing, 1200m Time-of-Day sky/sun/moon/cloud transitions,
    /// and three-layer parallax cloud band recycling with zero per-frame allocations.
    /// </summary>
    [DefaultExecutionOrder(50)]
    [DisallowMultipleComponent]
    public class CameraParallaxBackground : MonoBehaviour
    {
        private struct CachedBandRenderer
        {
            public SpriteRenderer Renderer;
            public Color BaseColor;
        }

        [Serializable]
        public struct CloudLayer
        {
            public string name;
            public Transform layerRoot;
            [Range(0f, 1f)] public float scrollFactor;
            [Min(1f)] public float bandHeight;
            public Transform[] bands;
        }

        private static readonly int TopColorId = Shader.PropertyToID("_TopColor");
        private static readonly int MiddleColorId = Shader.PropertyToID("_MiddleColor");
        private static readonly int BottomColorId = Shader.PropertyToID("_BottomColor");
        private static readonly int SunColorId = Shader.PropertyToID("_SunColor");
        private static readonly int MoonColorId = Shader.PropertyToID("_MoonColor");
        private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");

        [Header("Camera & Rig Elements")]
        [SerializeField] private Camera targetCamera = null;
        [SerializeField] private RunScoreTracker scoreTracker = null;
        [SerializeField] private BackgroundBirdSpawner birdSpawner = null;
        [SerializeField] private Transform skyBaseTransform = null;
        [SerializeField] private MeshRenderer skyBaseRenderer = null;
        [SerializeField] private Transform sunTransform = null;
        [SerializeField] private MeshRenderer sunRenderer = null;
        [SerializeField] private Transform moonTransform = null;
        [SerializeField] private MeshRenderer moonRenderer = null;

        [Header("Framing & Celestial Size")]
        [SerializeField] private Vector2 skyViewportPadding = new Vector2(1.5f, 1.5f);
        [SerializeField, Min(0.5f)] private float sunSizeRatioToHalfWidth = 0.72f;
        [SerializeField, Min(0.5f)] private float moonSizeRatioToHalfWidth = 0.66f;
        [SerializeField, Min(0f)] private float wrapMargin = 1.5f;

        [Header("Parallax Cloud Layers")]
        [SerializeField] private CloudLayer[] layers = Array.Empty<CloudLayer>();
        [SerializeField] private bool allowBandHorizontalFlip = true;
        [SerializeField] private int variationSeed = 7919;

        private readonly List<CachedBandRenderer> _cachedCloudRenderers = new List<CachedBandRenderer>(48);
        private Transform _cameraTransform;
        private float _previousCameraY;
        private float _lastOrthoSize = -1f;
        private float _lastAspect = -1f;
        private float _manualAltitude = -1f;
        private float _lastAppliedAltitude = -999f;
        private Color _lastCloudTint = new Color(-1f, -1f, -1f, -1f);
        private System.Random _variationRandom;
        private MaterialPropertyBlock _skyBlock;
        private MaterialPropertyBlock _sunBlock;
        private MaterialPropertyBlock _moonBlock;
        private bool _isInitialized;

        public CloudLayer[] Layers => layers;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void Start()
        {
            EnsureInitialized();
            ResetParallax();
        }

        private void LateUpdate()
        {
            if (!_isInitialized)
            {
                EnsureInitialized();
            }

            if (targetCamera == null || _cameraTransform == null)
            {
                return;
            }

            bool viewportChanged = RefreshViewportLayoutIfNeeded();

            float altitude = _manualAltitude >= 0f
                ? _manualAltitude
                : (scoreTracker != null ? scoreTracker.ContinuousAltitudeMeters : 0f);

            if (viewportChanged || !Mathf.Approximately(altitude, _lastAppliedAltitude))
            {
                ApplyTimeOfDay(altitude);
            }

            float currentCameraY = _cameraTransform.position.y;
            float deltaY = currentCameraY - _previousCameraY;
            _previousCameraY = currentCameraY;

            if (!Mathf.Approximately(deltaY, 0f))
            {
                AdvanceLayers(deltaY);
            }
        }

        /// <summary>
        /// Programmatic setup entry point for runtime tests.
        /// </summary>
        public void Initialize(
            Camera cam,
            Transform skyBase,
            Transform sun,
            CloudLayer[] parallaxLayers,
            int seed = 7919,
            Transform moon = null)
        {
            targetCamera = cam;
            skyBaseTransform = skyBase;
            skyBaseRenderer = skyBase != null ? skyBase.GetComponent<MeshRenderer>() : null;
            sunTransform = sun;
            sunRenderer = sun != null ? sun.GetComponent<MeshRenderer>() : null;
            moonTransform = moon;
            moonRenderer = moon != null ? moon.GetComponent<MeshRenderer>() : null;
            layers = parallaxLayers ?? Array.Empty<CloudLayer>();
            variationSeed = seed;
            _isInitialized = false;
            EnsureInitialized();
            ResetParallax();
        }

        /// <summary>
        /// Overrides altitude lookup for deterministic tests. Pass negative to resume reading RunScoreTracker.
        /// </summary>
        public void SetLogicalAltitude(float altitudeMeters)
        {
            _manualAltitude = altitudeMeters;
            EnsureInitialized();
            RefreshViewportLayoutIfNeeded();
            ApplyTimeOfDay(Mathf.Max(0f, altitudeMeters));
        }

        /// <summary>
        /// Aligns camera sample, band positions, and 0m afternoon sky on run start or reset with zero snap.
        /// </summary>
        public void ResetParallax()
        {
            EnsureInitialized();

            if (_cameraTransform != null)
            {
                _previousCameraY = _cameraTransform.position.y;
            }

            _manualAltitude = -1f;
            _lastAppliedAltitude = -999f;
            _lastCloudTint = new Color(-1f, -1f, -1f, -1f);
            _variationRandom = new System.Random(variationSeed);
            _lastOrthoSize = -1f;
            _lastAspect = -1f;
            RefreshViewportLayoutIfNeeded();
            ApplyTimeOfDay(0f);

            if (layers == null)
            {
                return;
            }

            for (int i = 0; i < layers.Length; i++)
            {
                CloudLayer layer = layers[i];
                if (layer.bands == null || layer.bands.Length == 0)
                {
                    continue;
                }

                float height = Mathf.Max(1f, layer.bandHeight);
                float startY = -height;
                for (int b = 0; b < layer.bands.Length; b++)
                {
                    Transform band = layer.bands[b];
                    if (band == null)
                    {
                        continue;
                    }

                    band.localPosition = new Vector3(0f, startY + b * height, 0f);
                    band.localScale = Vector3.one;
                }
            }
        }

        /// <summary>
        /// Adjusts previous camera Y sample during world-origin rebasing so parallax stays seamless.
        /// </summary>
        public void NotifyOriginRebase(float deltaY)
        {
            _previousCameraY += deltaY;
        }

        private void EnsureInitialized()
        {
            if (_isInitialized)
            {
                return;
            }

            if (targetCamera == null)
            {
                targetCamera = GetComponentInParent<Camera>();
            }

            if (targetCamera != null)
            {
                _cameraTransform = targetCamera.transform;
                _previousCameraY = _cameraTransform.position.y;
            }

            if (skyBaseRenderer == null && skyBaseTransform != null)
            {
                skyBaseRenderer = skyBaseTransform.GetComponent<MeshRenderer>();
            }

            if (sunRenderer == null && sunTransform != null)
            {
                sunRenderer = sunTransform.GetComponent<MeshRenderer>();
            }

            if (moonRenderer == null && moonTransform != null)
            {
                moonRenderer = moonTransform.GetComponent<MeshRenderer>();
            }

            _skyBlock ??= new MaterialPropertyBlock();
            _sunBlock ??= new MaterialPropertyBlock();
            _moonBlock ??= new MaterialPropertyBlock();

            CacheCloudRenderers();
            _variationRandom = new System.Random(variationSeed);
            _isInitialized = true;
        }

        private void CacheCloudRenderers()
        {
            _cachedCloudRenderers.Clear();
            if (layers == null)
            {
                return;
            }

            for (int i = 0; i < layers.Length; i++)
            {
                Transform[] bands = layers[i].bands;
                if (bands == null)
                {
                    continue;
                }

                for (int b = 0; b < bands.Length; b++)
                {
                    if (bands[b] == null)
                    {
                        continue;
                    }

                    SpriteRenderer[] renderers = bands[b].GetComponentsInChildren<SpriteRenderer>(includeInactive: true);
                    for (int r = 0; r < renderers.Length; r++)
                    {
                        if (renderers[r] != null)
                        {
                            _cachedCloudRenderers.Add(new CachedBandRenderer
                            {
                                Renderer = renderers[r],
                                BaseColor = renderers[r].color
                            });
                        }
                    }
                }
            }
        }

        private bool RefreshViewportLayoutIfNeeded()
        {
            if (targetCamera == null)
            {
                return false;
            }

            float orthoSize = targetCamera.orthographicSize;
            float aspect = targetCamera.aspect;
            if (Mathf.Approximately(orthoSize, _lastOrthoSize) && Mathf.Approximately(aspect, _lastAspect))
            {
                return false;
            }

            _lastOrthoSize = orthoSize;
            _lastAspect = aspect;

            float halfHeight = orthoSize;
            float halfWidth = orthoSize * Mathf.Max(0.1f, aspect);

            if (skyBaseTransform != null)
            {
                Vector3 localPos = skyBaseTransform.localPosition;
                skyBaseTransform.localPosition = new Vector3(0f, 0f, localPos.z);
                skyBaseTransform.localScale = new Vector3(
                    halfWidth * 2f + skyViewportPadding.x,
                    halfHeight * 2f + skyViewportPadding.y,
                    1f);
            }

            if (sunTransform != null)
            {
                float sunDiameter = Mathf.Max(1.8f, halfWidth * sunSizeRatioToHalfWidth);
                sunTransform.localScale = new Vector3(sunDiameter, sunDiameter, 1f);
            }

            if (moonTransform != null)
            {
                float moonDiameter = Mathf.Max(1.6f, halfWidth * moonSizeRatioToHalfWidth);
                moonTransform.localScale = new Vector3(moonDiameter, moonDiameter, 1f);
            }

            return true;
        }

        private void ApplyTimeOfDay(float altitudeMeters)
        {
            _lastAppliedAltitude = altitudeMeters;
            TimeOfDaySample sample = SkyTimeOfDayCycle.Sample(altitudeMeters);

            if (skyBaseRenderer != null)
            {
                _skyBlock.SetColor(TopColorId, sample.TopColor);
                _skyBlock.SetColor(MiddleColorId, sample.MidColor);
                _skyBlock.SetColor(BottomColorId, sample.BottomColor);
                skyBaseRenderer.SetPropertyBlock(_skyBlock);
            }

            float halfHeight = targetCamera != null ? targetCamera.orthographicSize : 8f;
            float halfWidth = targetCamera != null ? halfHeight * Mathf.Max(0.1f, targetCamera.aspect) : 4.5f;

            ApplyCelestialBody(
                sunTransform,
                sunRenderer,
                _sunBlock,
                SunColorId,
                sample.SunColor,
                sample.SunGlow,
                sample.SunIntensity,
                sample.SunAlpha,
                sample.SunNormalizedPos,
                halfWidth,
                halfHeight);

            ApplyCelestialBody(
                moonTransform,
                moonRenderer,
                _moonBlock,
                MoonColorId,
                sample.MoonColor,
                sample.MoonGlow,
                sample.MoonIntensity,
                sample.MoonAlpha,
                sample.MoonNormalizedPos,
                halfWidth,
                halfHeight);

            if (ColorsDiffer(sample.CloudTint, _lastCloudTint))
            {
                _lastCloudTint = sample.CloudTint;
                for (int i = 0; i < _cachedCloudRenderers.Count; i++)
                {
                    CachedBandRenderer item = _cachedCloudRenderers[i];
                    if (item.Renderer != null)
                    {
                        item.Renderer.color = new Color(
                            item.BaseColor.r * sample.CloudTint.r,
                            item.BaseColor.g * sample.CloudTint.g,
                            item.BaseColor.b * sample.CloudTint.b,
                            item.BaseColor.a);
                    }
                }

                if (birdSpawner != null)
                {
                    birdSpawner.SetAmbientTint(sample.CloudTint);
                }
            }
        }

        private static void ApplyCelestialBody(
            Transform bodyTransform,
            MeshRenderer bodyRenderer,
            MaterialPropertyBlock block,
            int primaryColorId,
            Color primaryColor,
            Color glowColor,
            float intensity,
            float alpha,
            Vector2 normalizedPos,
            float halfWidth,
            float halfHeight)
        {
            if (bodyTransform != null)
            {
                Vector3 pos = bodyTransform.localPosition;
                bodyTransform.localPosition = new Vector3(normalizedPos.x * halfWidth, normalizedPos.y * halfHeight, pos.z);
            }

            if (bodyRenderer != null)
            {
                bool visible = alpha > 0.005f;
                bodyRenderer.enabled = visible;
                if (visible)
                {
                    primaryColor.a = alpha;
                    block.SetColor(primaryColorId, primaryColor);
                    block.SetColor(GlowColorId, glowColor);
                    block.SetFloat(IntensityId, intensity);
                    bodyRenderer.SetPropertyBlock(block);
                }
            }
        }

        private static bool ColorsDiffer(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) > 0.003f ||
                   Mathf.Abs(a.g - b.g) > 0.003f ||
                   Mathf.Abs(a.b - b.b) > 0.003f;
        }

        private void AdvanceLayers(float cameraDeltaY)
        {
            if (layers == null || targetCamera == null)
            {
                return;
            }

            float halfHeight = targetCamera.orthographicSize;

            for (int i = 0; i < layers.Length; i++)
            {
                CloudLayer layer = layers[i];
                if (layer.bands == null || layer.bands.Length == 0 || layer.scrollFactor <= 0f)
                {
                    continue;
                }

                float height = Mathf.Max(1f, layer.bandHeight);
                float shiftY = -cameraDeltaY * layer.scrollFactor;
                float wrapBottom = -halfHeight - height * 0.55f - wrapMargin;
                float wrapTop = halfHeight + height * 0.55f + wrapMargin;

                for (int b = 0; b < layer.bands.Length; b++)
                {
                    Transform band = layer.bands[b];
                    if (band == null)
                    {
                        continue;
                    }

                    Vector3 pos = band.localPosition;
                    pos.y += shiftY;
                    band.localPosition = pos;
                }

                for (int b = 0; b < layer.bands.Length; b++)
                {
                    Transform band = layer.bands[b];
                    if (band == null)
                    {
                        continue;
                    }

                    int guard = 0;
                    while (band.localPosition.y < wrapBottom && guard < layer.bands.Length)
                    {
                        guard++;
                        float highestY = FindHighestBandY(layer.bands);
                        Vector3 pos = band.localPosition;
                        pos.y = highestY + height;
                        band.localPosition = pos;
                        ApplyDeterministicVariation(band);
                    }

                    guard = 0;
                    while (band.localPosition.y > wrapTop && guard < layer.bands.Length)
                    {
                        guard++;
                        float lowestY = FindLowestBandY(layer.bands);
                        Vector3 pos = band.localPosition;
                        pos.y = lowestY - height;
                        band.localPosition = pos;
                    }
                }
            }
        }

        private void ApplyDeterministicVariation(Transform band)
        {
            if (!allowBandHorizontalFlip || _variationRandom == null)
            {
                return;
            }

            float signX = _variationRandom.Next(0, 2) == 0 ? 1f : -1f;
            band.localScale = new Vector3(signX, 1f, 1f);
        }

        private static float FindHighestBandY(Transform[] bands)
        {
            float highest = float.MinValue;
            for (int i = 0; i < bands.Length; i++)
            {
                if (bands[i] != null && bands[i].localPosition.y > highest)
                {
                    highest = bands[i].localPosition.y;
                }
            }

            return highest > float.MinValue ? highest : 0f;
        }

        private static float FindLowestBandY(Transform[] bands)
        {
            float lowest = float.MaxValue;
            for (int i = 0; i < bands.Length; i++)
            {
                if (bands[i] != null && bands[i].localPosition.y < lowest)
                {
                    lowest = bands[i].localPosition.y;
                }
            }

            return lowest < float.MaxValue ? lowest : 0f;
        }
    }
}
