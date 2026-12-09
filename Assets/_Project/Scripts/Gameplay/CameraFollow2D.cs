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
        private float _shakeTimer;
        private float _shakeIntensity;

        public void SetTarget(Transform t) => target = t;

        public void TriggerShake(float intensity = 0.22f, float duration = 0.16f)
        {
            _shakeIntensity = Mathf.Max(_shakeIntensity, intensity);
            _shakeTimer = Mathf.Max(_shakeTimer, duration);
        }

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            arenaHalfSize = ArenaBounds.HalfSize;
        }

        private void LateUpdate()
        {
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

            Vector3 pos = Vector3.SmoothDamp(transform.position, desired, ref _velocity, smoothTime);
            if (_shakeTimer > 0f)
            {
                _shakeTimer -= Time.deltaTime;
                Vector2 offset = Random.insideUnitCircle * _shakeIntensity;
                pos.x += offset.x;
                pos.y += offset.y;
                if (_shakeTimer <= 0f) _shakeIntensity = 0f;
            }
            transform.position = pos;
        }
    }
}
