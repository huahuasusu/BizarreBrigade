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
        private Vector3 _focusWorldPos;
        private float _focusTimer;
        private float _focusDuration;
        private bool _bulletTimeHold;
        private Vector3 _holdAnchorPos;
        private Vector2 _cursorPanOffset;

        public void SetTarget(Transform t) => target = t;

        public void SetBulletTimeHold(bool active)
        {
            if (active && !_bulletTimeHold)
            {
                _holdAnchorPos = transform.position;
            }
            _bulletTimeHold = active;
        }

        public void TriggerShake(float intensity = 0.10f, float duration = 0.10f)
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

        public void TriggerFocusCloseUp(Vector3 focusWorldPos, float zoomDelta = -1.40f, float duration = 0.55f)
        {
            _focusWorldPos = focusWorldPos;
            _focusDuration = Mathf.Max(0.12f, duration);
            _focusTimer = _focusDuration;
            TriggerPunchZoom(zoomDelta, duration);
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
                    float progress = 1f - Mathf.Clamp01(_zoomTimer / _zoomDuration);
                    float bell = Mathf.Sin(progress * Mathf.PI);
                    float targetOrtho = Mathf.Max(3.6f, _baseOrthoSize + _zoomOffset * bell);
                    _cam.orthographicSize = Mathf.Lerp(_cam.orthographicSize, targetOrtho, 1f - Mathf.Exp(-14f * udt));
                }
                else
                {
                    // Gently widen view slightly during Bullet-Time targeting so companions stay comfortably clickable
                    float desiredOrtho = _bulletTimeHold ? _baseOrthoSize + 0.65f : _baseOrthoSize;
                    if (Mathf.Abs(_cam.orthographicSize - desiredOrtho) > 0.002f)
                    {
                        _cam.orthographicSize = Mathf.Lerp(_cam.orthographicSize, desiredOrtho, 1f - Mathf.Exp(-10f * udt));
                    }
                }
            }

            if (target == null) return;

            Vector3 followCenter = target.position;
            if (_bulletTimeHold)
            {
                // Keep anchor tethered smoothly to hero while panning viewport cleanly toward mouse cursor
                _holdAnchorPos = Vector3.Lerp(_holdAnchorPos, new Vector3(target.position.x, target.position.y, _holdAnchorPos.z), 1f - Mathf.Exp(-6.5f * udt));
                Vector2 targetPan = Vector2.zero;
                if (Screen.width > 1 && Screen.height > 1 && _cam != null && _cam.orthographic)
                {
                    float nx = Mathf.Clamp((Input.mousePosition.x / Screen.width) - 0.5f, -0.5f, 0.5f);
                    float ny = Mathf.Clamp((Input.mousePosition.y / Screen.height) - 0.5f, -0.5f, 0.5f);
                    const float deadzone = 0.06f;
                    float ax = Mathf.Max(0f, Mathf.Abs(nx) - deadzone) / (0.5f - deadzone);
                    float ay = Mathf.Max(0f, Mathf.Abs(ny) - deadzone) / (0.5f - deadzone);
                    float halfH = _cam.orthographicSize;
                    float halfW = halfH * _cam.aspect;
                    targetPan.x = Mathf.Sign(nx) * ax * (halfW * 0.62f);
                    targetPan.y = Mathf.Sign(ny) * ay * (halfH * 0.62f);
                }
                _cursorPanOffset = Vector2.Lerp(_cursorPanOffset, targetPan, 1f - Mathf.Exp(-8.5f * udt));
                followCenter = _holdAnchorPos + (Vector3)_cursorPanOffset;
            }
            else
            {
                if (_cursorPanOffset.sqrMagnitude > 0.0001f)
                {
                    _cursorPanOffset = Vector2.Lerp(_cursorPanOffset, Vector2.zero, 1f - Mathf.Exp(-10f * udt));
                }
                if (_focusTimer > 0f)
                {
                    _focusTimer -= udt;
                    float fRatio = Mathf.Clamp01(_focusTimer / _focusDuration);
                    followCenter = Vector3.Lerp(target.position, _focusWorldPos, 0.52f * fRatio);
                }
                followCenter += (Vector3)_cursorPanOffset;
            }

            Vector3 desired = new Vector3(followCenter.x, followCenter.y, -10f);
            if (_cam != null && _cam.orthographic)
            {
                float halfH = _cam.orthographicSize;
                float halfW = halfH * _cam.aspect;
                float maxX = Mathf.Max(0f, arenaHalfSize.x - halfW);
                float maxY = Mathf.Max(0f, arenaHalfSize.y - halfH);
                desired.x = Mathf.Clamp(desired.x, -maxX, maxX);
                desired.y = Mathf.Clamp(desired.y, -maxY, maxY);
            }

            float activeSmooth = _bulletTimeHold ? 0.08f : smoothTime;
            Vector3 pos = Vector3.SmoothDamp(transform.position, desired, ref _velocity, activeSmooth, Mathf.Infinity, udt);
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
