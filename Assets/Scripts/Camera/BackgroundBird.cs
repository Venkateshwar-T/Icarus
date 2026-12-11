using UnityEngine;

namespace Icarus.CameraControl
{
    /// <summary>
    /// Pure visual-only pooled background bird that glides horizontally across the sky with 2-frame wing flapping.
    /// </summary>
    [DisallowMultipleComponent]
    public class BackgroundBird : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer = null;
        [SerializeField] private Sprite wingUpSprite = null;
        [SerializeField] private Sprite wingDownSprite = null;

        private float _speedX;
        private float _baseY;
        private float _bobAmplitude;
        private float _bobFrequency;
        private float _flapInterval = 0.14f;
        private float _despawnHalfWidth = 6.2f;
        private float _age;
        private float _flapTimer;
        private bool _wingsUp = true;

        public void Configure(
            Vector2 startPosition,
            float speedX,
            float bobAmplitude,
            float bobFrequency,
            float flapInterval,
            float uniformScale,
            float despawnHalfWidth = 6.2f)
        {
            _speedX = speedX;
            _baseY = startPosition.y;
            _bobAmplitude = bobAmplitude;
            _bobFrequency = bobFrequency;
            _flapInterval = Mathf.Max(0.05f, flapInterval);
            _despawnHalfWidth = despawnHalfWidth;
            _age = 0f;
            _flapTimer = 0f;
            _wingsUp = true;

            transform.SetPositionAndRotation(new Vector3(startPosition.x, startPosition.y, 0f), Quaternion.identity);
            transform.localScale = new Vector3(uniformScale, uniformScale, 1f);

            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }

            if (spriteRenderer != null)
            {
                spriteRenderer.flipX = speedX < 0f;
                if (wingUpSprite != null)
                {
                    spriteRenderer.sprite = wingUpSprite;
                }
            }
        }

        public bool TickAndShouldRecycle(float dt)
        {
            _age += dt;
            _flapTimer += dt;

            if (_flapTimer >= _flapInterval)
            {
                _flapTimer -= _flapInterval;
                _wingsUp = !_wingsUp;
                if (spriteRenderer != null)
                {
                    Sprite next = _wingsUp ? wingUpSprite : wingDownSprite;
                    if (next != null) spriteRenderer.sprite = next;
                }
            }

            Vector3 pos = transform.position;
            pos.x += _speedX * dt;
            pos.y = _baseY + Mathf.Sin(_age * _bobFrequency) * _bobAmplitude;
            transform.position = pos;

            return (_speedX > 0f && pos.x > _despawnHalfWidth) ||
                   (_speedX < 0f && pos.x < -_despawnHalfWidth);
        }

        public void SetTint(Color ambientTint)
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }

            if (spriteRenderer != null)
            {
                Color c = spriteRenderer.color;
                spriteRenderer.color = new Color(ambientTint.r, ambientTint.g, ambientTint.b, c.a);
            }
        }

        public void RebaseY(float deltaY)
        {
            _baseY += deltaY;
            Vector3 pos = transform.position;
            pos.y += deltaY;
            transform.position = pos;
        }
    }
}
