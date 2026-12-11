using UnityEngine;

namespace Icarus.UI
{
    /// <summary>
    /// Insets a RectTransform to Screen.safeArea so HUD and touch controls clear notches and rounded corners.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform _rectTransform;
        private Rect _lastSafeArea;
        private int _lastWidth = -1;
        private int _lastHeight = -1;

        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
            ApplySafeArea();
        }

        private void LateUpdate()
        {
            if (_lastSafeArea != Screen.safeArea || _lastWidth != Screen.width || _lastHeight != Screen.height)
            {
                ApplySafeArea();
            }
        }

        private void ApplySafeArea()
        {
            if (_rectTransform == null || Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            Rect safeArea = Screen.safeArea;
            _lastSafeArea = safeArea;
            _lastWidth = Screen.width;
            _lastHeight = Screen.height;

            Vector2 anchorMin = new Vector2(safeArea.xMin / _lastWidth, safeArea.yMin / _lastHeight);
            Vector2 anchorMax = new Vector2(safeArea.xMax / _lastWidth, safeArea.yMax / _lastHeight);

            _rectTransform.anchorMin = anchorMin;
            _rectTransform.anchorMax = anchorMax;
            _rectTransform.offsetMin = Vector2.zero;
            _rectTransform.offsetMax = Vector2.zero;
        }
    }
}
