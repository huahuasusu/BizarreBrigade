using BizarreBrigade.Core;
using UnityEngine;

namespace BizarreBrigade.Gameplay
{
    /// <summary>
    /// Full-screen post-process controller for Extreme Evasion Bullet Time:
    /// expands a high-contrast monochrome sphere outward from the player's world position
    /// to fill the viewport, holds while Bullet Time is active, and retracts back into the player on completion.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class BulletTimeVisualEffect : MonoBehaviour
    {
        private static readonly int CenterUVId = Shader.PropertyToID("_CenterUV");
        private static readonly int RadiusId = Shader.PropertyToID("_Radius");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private static readonly int DistortId = Shader.PropertyToID("_Distort");

        private const float ExpandDuration = 0.18f;
        private const float FadeOutWindow = 0.14f;

        private Camera _cam;
        private Material _mat;
        private Transform _playerTransform;
        private ActionCombatClock _clock;

        private float _activeElapsed;
        private bool _wasActiveLastFrame;
        private float _currentRadius;
        private float _currentIntensity;
        private Vector2 _centerUV = new Vector2(0.5f, 0.5f);

        public bool IsEffectVisible => _currentIntensity > 0.01f && _currentRadius > 0.01f;
        public float CurrentNormalizedRadius => _currentRadius;

        public void Configure(ActionCombatClock clock, Transform playerTransform)
        {
            _clock = clock;
            _playerTransform = playerTransform;
        }

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            Shader shader = Resources.Load<Shader>("Shaders/BulletTimeGrayscaleRipple")
                ?? Shader.Find("BizarreBrigade/BulletTimeGrayscaleRipple");
            if (shader != null)
            {
                _mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
        }

        private void OnDestroy()
        {
            if (_mat != null)
            {
                Destroy(_mat);
                _mat = null;
            }
        }

        private void LateUpdate()
        {
            if (_cam == null) _cam = GetComponent<Camera>();
            if (_playerTransform != null && _cam != null)
            {
                Vector3 vp = _cam.WorldToViewportPoint(_playerTransform.position);
                _centerUV = new Vector2(Mathf.Clamp(vp.x, 0.05f, 0.95f), Mathf.Clamp(vp.y, 0.05f, 0.95f));
            }

            if (_clock == null)
            {
                _currentRadius = 0f;
                _currentIntensity = 0f;
                return;
            }

            bool active = _clock.IsBulletTimeActive;
            if (active && !_wasActiveLastFrame)
            {
                _activeElapsed = 0f;
            }
            _wasActiveLastFrame = active;

            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 1.777f;
            float maxCornerRadius = Mathf.Sqrt(aspect * aspect + 1f) * 1.10f;

            if (active)
            {
                _activeElapsed += Time.unscaledDeltaTime;
                float remaining = _clock.BulletTimeRemaining;

                if (_activeElapsed < ExpandDuration)
                {
                    float t = Mathf.Clamp01(_activeElapsed / ExpandDuration);
                    float expandProgress = 1f - Mathf.Pow(1f - t, 3f);
                    _currentRadius = maxCornerRadius * expandProgress;
                    _currentIntensity = Mathf.Clamp01(expandProgress * 1.4f);
                }
                else
                {
                    _currentRadius = maxCornerRadius;
                    _currentIntensity = remaining < FadeOutWindow ? Mathf.Clamp01(remaining / FadeOutWindow) : 1f;
                }
            }
            else if (_currentIntensity > 0.005f)
            {
                // Clean fade-out in place instead of shrinking circle returning inward
                _currentRadius = maxCornerRadius;
                _currentIntensity = Mathf.MoveTowards(_currentIntensity, 0f, Time.unscaledDeltaTime * 9.0f);
            }
            else
            {
                _currentRadius = 0f;
                _currentIntensity = 0f;
            }
        }

        private void OnRenderImage(RenderTexture src, RenderTexture dest)
        {
            if (_mat == null || _currentIntensity <= 0.001f || _currentRadius <= 0.001f)
            {
                Graphics.Blit(src, dest);
                return;
            }

            _mat.SetVector(CenterUVId, new Vector4(_centerUV.x, _centerUV.y, 0f, 0f));
            _mat.SetFloat(RadiusId, _currentRadius);
            _mat.SetFloat(IntensityId, _currentIntensity);
            _mat.SetFloat(DistortId, 0.015f);
            Graphics.Blit(src, dest, _mat);
        }
    }
}
