using System;
using System.Collections;
using UnityEngine;

namespace Icarus.World
{
    public enum PlatformBehavior
    {
        Standard = 0,
        Moving = 1,
        Breakable = 2
    }

    public enum PlatformTheme
    {
        DayCloud = 0,
        Dusk = 1,
        Storm = 2,
        MorningCloud = 3
    }

    [Serializable]
    public struct PlatformThemeSprites
    {
        public Sprite leftCap;
        public Sprite midTile;
        public Sprite rightCap;
    }

    /// <summary>
    /// Pooled cloud platform supporting standard, horizontally moving, breakable, 3-slice cloud art, and animated spring pads.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public class Platform : MonoBehaviour
    {
        private const float BounceDipDistance = 0.14f;
        private const float BounceDipDuration = 0.18f;
        private const float SpringExtendedDuration = 0.28f;
        private const float CloudCapWorldWidth = 0.5f;
        private const float CloudVisualScaleY = 0.9f;
        private static readonly WaitForSeconds WaitForSpringExtension = new WaitForSeconds(SpringExtendedDuration);

        [SerializeField] private BoxCollider2D platformCollider;
        [SerializeField] private Transform visualTransform = null;
        [SerializeField] private SpriteRenderer visualRenderer = null;

        [Header("Three-Slice Cloud Visuals")]
        [SerializeField] private SpriteRenderer leftCapRenderer = null;
        [SerializeField] private SpriteRenderer midRenderer = null;
        [SerializeField] private SpriteRenderer rightCapRenderer = null;
        [SerializeField] private PlatformThemeSprites dayTheme = default;
        [SerializeField] private PlatformThemeSprites duskTheme = default;
        [SerializeField] private PlatformThemeSprites stormTheme = default;
        [SerializeField] private PlatformThemeSprites morningTheme = default;

        [Header("Checkpoint Flag Visual")]
        [SerializeField] private GameObject checkpointFlagVisual = null;
        [SerializeField] private SpriteRenderer checkpointFlagRenderer = null;

        [Header("Spring Pad Visuals")]
        [SerializeField] private GameObject springPadVisual = null;
        [SerializeField] private SpriteRenderer springPadRenderer = null;
        [SerializeField] private Sprite springIdleSprite = null;
        [SerializeField] private Sprite springExtendedSprite = null;

        private PlatformBehavior _behavior;
        private Vector2 _anchorPosition;
        private float _moveHalfRange;
        private float _moveSpeed;
        private float _movePhase;
        private float _springBoostMultiplier;
        private float _springHalfTriggerWidth;
        private bool _isBroken;
        private Coroutine _dipCoroutine;
        private Coroutine _springCoroutine;

        public PlatformBehavior Behavior => _behavior;
        public bool HasSpringPad => _springBoostMultiplier > 1f && !_isBroken;
        public float SpringBoostMultiplier => _springBoostMultiplier;
        public float SpringHalfTriggerWidth => _springHalfTriggerWidth;

        public static event Action<Vector2> Broken;
        public static event Action<Vector2> SpringTriggered;

        private void Awake()
        {
            if (platformCollider == null)
            {
                platformCollider = GetComponent<BoxCollider2D>();
            }
        }

        private void FixedUpdate()
        {
            if (_behavior != PlatformBehavior.Moving || _isBroken)
            {
                return;
            }

            _movePhase += Time.fixedDeltaTime * _moveSpeed;
            float offsetX = Mathf.Sin(_movePhase) * _moveHalfRange;
            transform.position = new Vector3(_anchorPosition.x + offsetX, _anchorPosition.y, 0f);
        }

        /// <summary>
        /// Configures position, dimensions, behavior variant, 3-slice cloud sizing, and optional spring pad on pool checkout.
        /// </summary>
        public void Configure(
            Vector2 centerPosition,
            float width,
            float height,
            PlatformBehavior behavior = PlatformBehavior.Standard,
            float moveHalfRange = 0f,
            float moveSpeed = 0f,
            float movePhase = 0f,
            float springBoostMultiplier = 0f,
            PlatformTheme theme = PlatformTheme.DayCloud,
            bool hasCheckpointFlag = false)
        {
            StopDip();
            StopSpringAnim();

            _behavior = behavior;
            _anchorPosition = centerPosition;
            _moveHalfRange = Mathf.Max(0f, moveHalfRange);
            _moveSpeed = Mathf.Max(0f, moveSpeed);
            _movePhase = movePhase;
            _springBoostMultiplier = springBoostMultiplier;
            _springHalfTriggerWidth = Mathf.Min(0.62f, width * 0.45f);
            _isBroken = false;

            transform.SetPositionAndRotation(new Vector3(centerPosition.x, centerPosition.y, 0f), Quaternion.identity);
            transform.localScale = Vector3.one;

            if (platformCollider == null)
            {
                platformCollider = GetComponent<BoxCollider2D>();
            }

            if (platformCollider != null)
            {
                platformCollider.size = new Vector2(width, height);
                platformCollider.enabled = true;
            }

            ApplyThemeSprites(theme);
            ConfigureCloudVisual(width, height);

            if (springPadVisual != null)
            {
                springPadVisual.SetActive(HasSpringPad);
                springPadVisual.transform.localPosition = new Vector3(0f, height * 0.5f + 0.14f, 0f);
                springPadVisual.transform.localScale = new Vector3(1.1f, 1.1f, 1f);
            }

            if (springPadRenderer != null && springIdleSprite != null)
            {
                springPadRenderer.sprite = springIdleSprite;
            }

            if (checkpointFlagVisual != null)
            {
                checkpointFlagVisual.SetActive(hasCheckpointFlag);
                checkpointFlagVisual.transform.localPosition = new Vector3(Mathf.Max(0.2f, width * 0.5f - 0.45f), height * 0.5f + 0.22f, 0f);
                checkpointFlagVisual.transform.localScale = new Vector3(1.15f, 1.15f, 1f);
            }

            if (checkpointFlagRenderer != null)
            {
                checkpointFlagRenderer.enabled = hasCheckpointFlag;
                checkpointFlagRenderer.color = Color.white;
            }

            ApplyBehaviorColor();
        }

        /// <summary>
        /// Shifts this platform vertically during a world-origin rebase.
        /// </summary>
        public void RebaseY(float deltaY)
        {
            _anchorPosition.y += deltaY;
            Vector3 pos = transform.position;
            pos.y += deltaY;
            transform.position = pos;
        }

        /// <summary>
        /// Handles bounce feedback, breaking cleanly on single-use platforms or dipping visually otherwise.
        /// </summary>
        public void OnPlayerBounced(bool triggeredSpring)
        {
            if (_isBroken)
            {
                return;
            }

            if (triggeredSpring)
            {
                TriggerSpringVisualAnimation();
                SpringTriggered?.Invoke(transform.position);
            }

            if (_behavior == PlatformBehavior.Breakable)
            {
                _isBroken = true;
                StopDip();
                StopSpringAnim();
                if (platformCollider != null)
                {
                    platformCollider.enabled = false;
                }
                if (visualTransform != null)
                {
                    visualTransform.gameObject.SetActive(false);
                }
                if (springPadVisual != null)
                {
                    springPadVisual.SetActive(false);
                }
                Broken?.Invoke(transform.position);
                return;
            }

            PlayBounceDip();
        }

        /// <summary>
        /// Animates a brief visual spring dip on the sprite without shifting the physics collider.
        /// </summary>
        public void PlayBounceDip()
        {
            if (visualTransform == null || !gameObject.activeInHierarchy)
            {
                return;
            }

            StopDip();
            _dipCoroutine = StartCoroutine(AnimateBounceDip());
        }

        /// <summary>
        /// Resets runtime state before returning this platform to its pool.
        /// </summary>
        public void ResetForPool()
        {
            StopDip();
            StopSpringAnim();
            _isBroken = false;
            _behavior = PlatformBehavior.Standard;
            _springBoostMultiplier = 0f;

            if (platformCollider != null)
            {
                platformCollider.enabled = false;
            }

            if (springPadRenderer != null && springIdleSprite != null)
            {
                springPadRenderer.sprite = springIdleSprite;
            }

            if (springPadVisual != null)
            {
                springPadVisual.SetActive(false);
            }

            if (checkpointFlagVisual != null)
            {
                checkpointFlagVisual.SetActive(false);
            }
        }

        private void ApplyThemeSprites(PlatformTheme theme)
        {
            PlatformThemeSprites chosen = theme switch
            {
                PlatformTheme.Dusk => duskTheme,
                PlatformTheme.Storm => stormTheme,
                PlatformTheme.MorningCloud => morningTheme,
                _ => dayTheme
            };

            if (chosen.leftCap == null || chosen.midTile == null || chosen.rightCap == null)
            {
                chosen = dayTheme;
            }

            if (leftCapRenderer != null && chosen.leftCap != null) leftCapRenderer.sprite = chosen.leftCap;
            if (midRenderer != null && chosen.midTile != null) midRenderer.sprite = chosen.midTile;
            if (rightCapRenderer != null && chosen.rightCap != null) rightCapRenderer.sprite = chosen.rightCap;
        }

        private void ConfigureCloudVisual(float width, float height)
        {
            if (visualTransform == null)
            {
                return;
            }

            visualTransform.localPosition = Vector3.zero;
            visualTransform.gameObject.SetActive(true);

            bool hasThreeSlice = leftCapRenderer != null && midRenderer != null && rightCapRenderer != null;
            if (!hasThreeSlice)
            {
                visualTransform.localScale = new Vector3(width, height, 1f);
                return;
            }

            visualTransform.localScale = Vector3.one;

            float capWidth = Mathf.Min(CloudCapWorldWidth, width * 0.42f);
            float capScaleX = capWidth / CloudCapWorldWidth;
            float midWidth = Mathf.Max(0.04f, width - capWidth * 2f);

            Transform leftTf = leftCapRenderer.transform;
            leftTf.localPosition = new Vector3(-width * 0.5f + capWidth * 0.5f, 0f, 0f);
            leftTf.localScale = new Vector3(capScaleX, CloudVisualScaleY, 1f);

            Transform rightTf = rightCapRenderer.transform;
            rightTf.localPosition = new Vector3(width * 0.5f - capWidth * 0.5f, 0f, 0f);
            rightTf.localScale = new Vector3(capScaleX, CloudVisualScaleY, 1f);

            Transform midTf = midRenderer.transform;
            midTf.localPosition = Vector3.zero;
            midTf.localScale = new Vector3(1f, CloudVisualScaleY, 1f);
            midRenderer.drawMode = SpriteDrawMode.Tiled;
            midRenderer.size = new Vector2(midWidth, CloudCapWorldWidth);
        }

        private void ApplyBehaviorColor()
        {
            Color tint;
            switch (_behavior)
            {
                case PlatformBehavior.Moving:
                    tint = new Color(0.68f, 0.92f, 1f, 1f);
                    break;
                case PlatformBehavior.Breakable:
                    tint = new Color(0.98f, 0.78f, 0.54f, 1f);
                    break;
                default:
                    tint = Color.white;
                    break;
            }

            if (visualRenderer != null) visualRenderer.color = tint;
            if (leftCapRenderer != null) leftCapRenderer.color = tint;
            if (midRenderer != null) midRenderer.color = tint;
            if (rightCapRenderer != null) rightCapRenderer.color = tint;
        }

        private void TriggerSpringVisualAnimation()
        {
            if (springPadRenderer != null && springExtendedSprite != null)
            {
                springPadRenderer.sprite = springExtendedSprite;
            }

            if (springPadVisual != null && gameObject.activeInHierarchy)
            {
                StopSpringAnim();
                _springCoroutine = StartCoroutine(AnimateSpringExtension());
            }
        }

        private void StopSpringAnim()
        {
            if (_springCoroutine != null)
            {
                StopCoroutine(_springCoroutine);
                _springCoroutine = null;
            }

            if (springPadRenderer != null && springIdleSprite != null)
            {
                springPadRenderer.sprite = springIdleSprite;
            }

            if (springPadVisual != null)
            {
                springPadVisual.transform.localScale = new Vector3(1.1f, 1.1f, 1f);
            }
        }

        private IEnumerator AnimateSpringExtension()
        {
            if (springPadVisual != null)
            {
                springPadVisual.transform.localScale = new Vector3(1.25f, 1.32f, 1f);
            }

            yield return WaitForSpringExtension;

            if (springPadRenderer != null && springIdleSprite != null)
            {
                springPadRenderer.sprite = springIdleSprite;
            }

            if (springPadVisual != null)
            {
                springPadVisual.transform.localScale = new Vector3(1.1f, 1.1f, 1f);
            }

            _springCoroutine = null;
        }

        private void StopDip()
        {
            if (_dipCoroutine != null)
            {
                StopCoroutine(_dipCoroutine);
                _dipCoroutine = null;
            }

            if (visualTransform != null)
            {
                visualTransform.localPosition = Vector3.zero;
            }
        }

        private IEnumerator AnimateBounceDip()
        {
            float elapsed = 0f;
            while (elapsed < BounceDipDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / BounceDipDuration);
                float offsetY = -BounceDipDistance * Mathf.Sin(t * Mathf.PI) * (1f - t * 0.35f);
                visualTransform.localPosition = new Vector3(0f, offsetY, 0f);
                yield return null;
            }

            visualTransform.localPosition = Vector3.zero;
            _dipCoroutine = null;
        }
    }
}
