using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    [RequireComponent(typeof(Camera))]
    public class CameraFitter2D : MonoBehaviour
    {
        [Header("Playable Lawn Bounds")]
        public float targetWorldHeight = 6.0f;
        public float minVisibleWorldWidth = 10.6f;
        public Vector2 cameraCenter = new Vector2(0.4f, 0f);

        private Camera _cam;
        private int _lastW;
        private int _lastH;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _cam.orthographic = true;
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
            if (_cam == null) _cam = GetComponent<Camera>();
            _lastW = Screen.width;
            _lastH = Screen.height;

            float aspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            float sizeByHeight = targetWorldHeight * 0.5f;
            float sizeByWidth = (minVisibleWorldWidth / aspect) * 0.5f;

            _cam.orthographicSize = Mathf.Max(sizeByHeight, sizeByWidth);
            transform.position = new Vector3(cameraCenter.x, cameraCenter.y, -10f);
        }
    }
}
