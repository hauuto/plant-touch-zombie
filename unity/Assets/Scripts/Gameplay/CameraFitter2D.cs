using System;
using System.Collections;
using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>
    /// Frames ~60% of the 1400x600 PvZ lawn (matching original PvZ's 800x600 playable yard),
    /// hiding the house porch on the left and the street on the right, and plays the iconic
    /// PvZ right-to-left intro camera pan before the wave starts.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFitter2D : MonoBehaviour
    {
        [Header("Playable 60% Yard Bounds (1400x600 @ 100 PPU)")]
        public float targetWorldHeight = 5.65f;
        public float playableWorldWidth = 8.4f; // 8.4 / 14.0 = 60% of full PvZ map
        public Vector2 playableCenter = new Vector2(-0.55f, -0.05f);

        [Header("Vertical Framing")]
        [Tooltip("Minimum ortho size so all 5 lanes (top lane zombie + symbol badge down to bottom lane feet) fit.")]
        public float minFrameSize = 2.95f;
        [Header("Background World Bounds (1400x600 @ 100 PPU)")]
        public float backgroundMinX = -7.0f;
        public float backgroundMaxX = 7.0f;
        public float backgroundMinY = -3.0f;
        [Tooltip("World Y of the background's top edge. Camera is pushed up until its top touches this, revealing the top lane.")]
        public float backgroundTopY = 3.0f;

        [Header("PvZ Intro Camera Pan")]
        public float introStartX = 2.45f;
        public float introHoldSeconds = 0.45f;
        public float introPanSeconds = 1.05f;

        public Vector3 BasePosition => new Vector3(_currentCenterX, _centerY, -10f);

        private Camera _cam;
        private int _lastW;
        private int _lastH;
        private float _currentCenterX;
        private float _centerY;
        private Coroutine _panRoutine;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _cam.orthographic = true;
            _currentCenterX = playableCenter.x;
            ApplyFit();
        }

        private void Update()
        {
            if (Screen.width != _lastW || Screen.height != _lastH)
            {
                ApplyFit();
            }
        }

        public void ApplyFit()
        {
            _lastW = Screen.width;
            _lastH = Screen.height;
            float aspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            ApplyFitForAspect(aspect);
        }

        public void ApplyFitForAspect(float aspect)
        {
            if (_cam == null) _cam = GetComponent<Camera>();
            float safeAspect = Mathf.Max(0.5f, aspect);

            float bgHalfW = Mathf.Max(1f, (backgroundMaxX - backgroundMinX) * 0.5f);
            float bgHalfH = Mathf.Max(1f, (backgroundTopY - backgroundMinY) * 0.5f);
            float maxSafeWidthSize = bgHalfW / safeAspect;
            float maxSafeSize = Mathf.Min(bgHalfH, maxSafeWidthSize);

            // Frame ~60% of map width cleanly on mobile Landscape, never exceeding background bounds on either axis.
            float halfW = playableWorldWidth * 0.5f;
            float sizeByWidth = halfW / safeAspect;
            float desiredSize = Mathf.Max(Mathf.Min(targetWorldHeight * 0.5f, sizeByWidth), minFrameSize);
            _cam.orthographicSize = Mathf.Min(Mathf.Clamp(desiredSize, 2.0f, bgHalfH), maxSafeSize);

            float camHalfW = _cam.orthographicSize * safeAspect;
            _currentCenterX = ClampCenterX(playableCenter.x, camHalfW);

            // Raise the view so its top edge sits at the background top while staying strictly within vertical bounds.
            float desiredY = Mathf.Max(playableCenter.y, backgroundTopY - _cam.orthographicSize);
            float minY = backgroundMinY + _cam.orthographicSize;
            float maxY = backgroundTopY - _cam.orthographicSize;
            _centerY = (minY <= maxY) ? Mathf.Clamp(desiredY, minY, maxY) : (backgroundMinY + backgroundTopY) * 0.5f;

            transform.position = BasePosition;
        }

        private float ClampCenterX(float desiredX, float camHalfW)
        {
            float minX = backgroundMinX + camHalfW;
            float maxX = backgroundMaxX - camHalfW;
            if (minX <= maxX) return Mathf.Clamp(desiredX, minX, maxX);
            return (backgroundMinX + backgroundMaxX) * 0.5f;
        }

        public void PlayIntroPan(Action onComplete)
        {
            if (_panRoutine != null) StopCoroutine(_panRoutine);
            _panRoutine = StartCoroutine(IntroPanCoroutine(onComplete));
        }

        private IEnumerator IntroPanCoroutine(Action onComplete)
        {
            // Clamp both startX and endX so neither edge of the 14-unit background ever exposes void.
            float aspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            float camHalfW = _cam.orthographicSize * aspect;
            float endX = ClampCenterX(playableCenter.x, camHalfW);
            float startX = ClampCenterX(introStartX, camHalfW);

            _currentCenterX = startX;
            transform.position = BasePosition;

            if (introHoldSeconds > 0f)
            {
                yield return new WaitForSeconds(introHoldSeconds);
            }

            yield return Ease.Tween(introPanSeconds, u =>
            {
                _currentCenterX = Mathf.Lerp(startX, endX, u);
                transform.position = BasePosition;
            }, Ease.OutCubic, unscaled: false);

            _currentCenterX = endX;
            transform.position = BasePosition;
            _panRoutine = null;
            onComplete?.Invoke();
        }
    }
}
