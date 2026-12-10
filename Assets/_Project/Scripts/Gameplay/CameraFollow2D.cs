using UnityEngine;

namespace BizarreBrigade.Gameplay
{
    /// <summary>
    /// Smooth 2D follow camera with arena boundary clamping.
    /// </summary>
    public sealed class CameraFollow2D : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private float smoothTime = 0.12f;
        [SerializeField] private Vector2 arenaHalfSize = new Vector2(24f, 15f);

        private Vector3 _velocity;
        private Camera _cam;
        private float _baseOrthoSize = 5.5f;
        private float _zoomOffset;
        private float _zoomTimer;
        private float _zoomDuration;
        private Vector2 _dirKick;
        private float _shakeTimer;
        private float _shakeIntensity;

        public void SetTarget(Transform t) => target = t;

        public void TriggerShake(float intensity = 0.22f, float duration = 0.16f)
        {
            _shakeIntensity = Mathf.Max(_shakeIntensity, intensity);
            _shakeTimer = Mathf.Max(_shakeTimer, duration);
        }

        public void TriggerPunchZoom(float zoomDelta = -0.75f, float duration = 0.24f)
        {
            _zoomOffset = zoomDelta;
            _zoomDuration = Mathf.Max(0.08f, duration);
            _zoomTimer = _zoomDuration;
        }

        public void TriggerDirectionKick(Vector2 dir, float strength = 0.42f)
        {
            if (dir.sqrMagnitude > 0.001f)
            {
                _dirKick = dir.normalized * strength;
            }
        }

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            if (_cam != null && _cam.orthographic) _baseOrthoSize = _cam.orthographicSize;
            arenaHalfSize = ArenaBounds.HalfSize;
        }

        private void LateUpdate()
        {
            float udt = Time.unscaledDeltaTime;
            if (_cam != null && _cam.orthographic)
            {
                if (_zoomTimer > 0f)
                {
                    _zoomTimer -= udt;
                    float ratio = Mathf.Clamp01(_zoomTimer / _zoomDuration);
                    _cam.orthographicSize = Mathf.Max(3.6f, _baseOrthoSize + _zoomOffset * (ratio * ratio));
                }
                else if (Mathf.Abs(_cam.orthographicSize - _baseOrthoSize) > 0.002f)
                {
                    _cam.orthographicSize = Mathf.Lerp(_cam.orthographicSize, _baseOrthoSize, 1f - Mathf.Exp(-14f * udt));
                }
            }

            if (target == null) return;

            Vector3 desired = new Vector3(target.position.x, target.position.y, -10f);
            if (_cam != null && _cam.orthographic)
            {
                float halfH = _cam.orthographicSize;
                float halfW = halfH * _cam.aspect;
                float maxX = Mathf.Max(0f, arenaHalfSize.x - halfW);
                float maxY = Mathf.Max(0f, arenaHalfSize.y - halfH);
                desired.x = Mathf.Clamp(desired.x, -maxX, maxX);
                desired.y = Mathf.Clamp(desired.y, -maxY, maxY);
            }

            Vector3 pos = Vector3.SmoothDamp(transform.position, desired, ref _velocity, smoothTime, Mathf.Infinity, udt);
            if (_dirKick.sqrMagnitude > 0.0001f)
            {
                pos.x += _dirKick.x;
                pos.y += _dirKick.y;
                _dirKick *= Mathf.Exp(-18f * udt);
            }
            if (_shakeTimer > 0f)
            {
                _shakeTimer -= udt;
                Vector2 offset = Random.insideUnitCircle * _shakeIntensity;
                pos.x += offset.x;
                pos.y += offset.y;
                if (_shakeTimer <= 0f) _shakeIntensity = 0f;
            }
            transform.position = pos;
        }
    }
}
