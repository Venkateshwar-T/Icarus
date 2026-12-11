using UnityEngine;

namespace Icarus.CameraControl
{
    /// <summary>
    /// Maintains a fixed 9:16 playfield width by pillarboxing wider screens and scaling ortho size on taller screens.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public class PortraitViewportFitter : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float targetAspectWidth = 9f;
        [SerializeField, Min(0.1f)] private float targetAspectHeight = 16f;
        [SerializeField, Min(1f)] private float referenceOrthographicSize = 8f;

        private Camera _camera;
        private int _lastWidth = -1;
        private int _lastHeight = -1;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            ApplyFraming();
        }

        private void LateUpdate()
        {
            if (Screen.width != _lastWidth || Screen.height != _lastHeight)
            {
                ApplyFraming();
            }
        }

        private void ApplyFraming()
        {
            if (_camera == null || Screen.height <= 0 || Screen.width <= 0)
            {
                return;
            }

            _lastWidth = Screen.width;
            _lastHeight = Screen.height;

            float targetAspect = targetAspectWidth / targetAspectHeight;
            float currentAspect = (float)_lastWidth / _lastHeight;

            if (currentAspect >= targetAspect)
            {
                float viewportWidth = targetAspect / currentAspect;
                float viewportX = (1f - viewportWidth) * 0.5f;
                _camera.rect = new Rect(viewportX, 0f, viewportWidth, 1f);
                _camera.orthographicSize = referenceOrthographicSize;
            }
            else
            {
                _camera.rect = new Rect(0f, 0f, 1f, 1f);
                _camera.orthographicSize = referenceOrthographicSize * (targetAspect / currentAspect);
            }
        }
    }
}
