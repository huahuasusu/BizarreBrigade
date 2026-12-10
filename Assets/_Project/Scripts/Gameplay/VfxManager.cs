using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace BizarreBrigade.Gameplay
{
    /// <summary>
    /// Pooled pixel-burst VFX particles and helper for 2D ground drop shadows.
    /// </summary>
    public sealed class VfxManager : MonoBehaviour
    {
        public static VfxManager Instance { get; private set; }

        private struct ParticleEntry
        {
            public SpriteRenderer Renderer;
            public Vector3 Velocity;
            public float Timer;
            public float Duration;
            public float BaseScale;
            public Color BaseColor;
        }

        private readonly List<ParticleEntry> _active = new List<ParticleEntry>(128);
        private ObjectPool<SpriteRenderer> _pool;
        private Sprite _pixelSquare;
        private Sprite _shadowSprite;
        private Sprite _ringSprite;
        private Sprite _chevronSprite;

        private void Awake()
        {
            Instance = this;
            _pixelSquare = CreateSquareSprite(8);
            _shadowSprite = RuntimeSpriteFactory.CreateCircleSprite(32, new Color(0f, 0f, 0f, 0.35f));
            _ringSprite = CreateRingSprite(48);
            _chevronSprite = CreateChevronSprite(20);

            _pool = new ObjectPool<SpriteRenderer>(
                createFunc: () =>
                {
                    var go = new GameObject("VfxParticle");
                    go.transform.SetParent(transform);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = _pixelSquare;
                    sr.sortingOrder = 7;
                    return sr;
                },
                actionOnGet: sr => sr.gameObject.SetActive(true),
                actionOnRelease: sr => sr.gameObject.SetActive(false),
                actionOnDestroy: sr => { if (sr != null) Destroy(sr.gameObject); },
                collectionCheck: false,
                defaultCapacity: 48,
                maxSize: 160);
        }

        public void AttachGroundShadow(Transform parent, float width = 0.85f, float offsetY = -0.38f)
        {
            if (parent == null || parent.Find("GroundShadow") != null) return;
            var shadowGo = new GameObject("GroundShadow");
            shadowGo.transform.SetParent(parent);
            shadowGo.transform.localPosition = new Vector3(0f, offsetY, 0f);
            shadowGo.transform.localScale = new Vector3(width, width * 0.42f, 1f);
            var sr = shadowGo.AddComponent<SpriteRenderer>();
            sr.sprite = _shadowSprite;
            sr.sortingOrder = 1;
        }

        public void AttachAllyAura(Transform parent, Color ringColor, float width = 1.05f, float offsetY = -0.34f, bool showPlayerMarker = false)
        {
            if (parent == null) return;
            if (parent.Find("AllyAura") == null)
            {
                var auraGo = new GameObject("AllyAura");
                auraGo.transform.SetParent(parent);
                auraGo.transform.localPosition = new Vector3(0f, offsetY, 0f);
                auraGo.transform.localScale = new Vector3(width, width * 0.46f, 1f);
                var sr = auraGo.AddComponent<SpriteRenderer>();
                sr.sprite = _ringSprite;
                sr.color = ringColor;
                sr.sortingOrder = 2;
            }

            if (showPlayerMarker && parent.Find("PlayerMarker") == null)
            {
                var markerGo = new GameObject("PlayerMarker");
                markerGo.transform.SetParent(parent);
                markerGo.transform.localPosition = new Vector3(0f, 0.72f, 0f);
                markerGo.transform.localScale = new Vector3(0.45f, 0.45f, 1f);
                var msr = markerGo.AddComponent<SpriteRenderer>();
                msr.sprite = _chevronSprite;
                msr.color = new Color(0.25f, 0.96f, 1f, 0.95f);
                msr.sortingOrder = 9;
            }
        }

        private static Sprite CreateRingSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float half = (size - 1) * 0.5f;
            float outer = size * 0.46f;
            float inner = size * 0.30f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(half, half));
                    if (d > outer || d < inner)
                    {
                        float fill = d <= inner ? 0.14f : 0f;
                        tex.SetPixel(x, y, fill > 0f ? new Color(1f, 1f, 1f, fill) : Color.clear);
                    }
                    else
                    {
                        float mid = (outer + inner) * 0.5f;
                        float norm = 1f - Mathf.Abs(d - mid) / ((outer - inner) * 0.5f);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(norm * 0.85f)));
                    }
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateChevronSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = Mathf.Abs((x - (size - 1) * 0.5f) / (size * 0.42f));
                    float ny = (float)y / (size - 1);
                    bool inside = ny >= 0.18f && ny <= 0.78f && nx <= (ny - 0.14f) * 1.45f;
                    tex.SetPixel(x, y, inside ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        public void SpawnBurst(Vector3 pos, Color color, int count = 6)
        {
            if (_pool == null) return;
            for (int i = 0; i < count; i++)
            {
                if (_active.Count >= 150) break;
                SpriteRenderer sr = _pool.Get();
                sr.transform.position = pos;
                sr.transform.localScale = Vector3.one * Random.Range(0.75f, 1.35f);
                sr.color = color;

                Vector2 dir = Random.insideUnitCircle.normalized * Random.Range(2.5f, 6.2f);
                _active.Add(new ParticleEntry
                {
                    Renderer = sr,
                    Velocity = dir,
                    Timer = 0.28f,
                    Duration = 0.28f,
                    BaseScale = 1f,
                    BaseColor = color
                });
            }
        }

        public void SpawnFootstepDust(Vector3 pos, Vector2 moveDir)
        {
            if (_pool == null || _active.Count >= 150) return;
            SpriteRenderer sr = _pool.Get();
            Vector2 jitter = Random.insideUnitCircle * 0.08f;
            sr.transform.position = pos + new Vector3(jitter.x, -0.34f + jitter.y, 0f);
            Color dustColor = new Color(0.76f, 0.85f, 0.94f, 0.42f);
            sr.color = dustColor;
            sr.transform.localScale = Vector3.one * 0.42f;

            Vector2 kick = (-moveDir.normalized * 0.55f) + new Vector2(Random.Range(-0.35f, 0.35f), Random.Range(0.15f, 0.45f));
            _active.Add(new ParticleEntry
            {
                Renderer = sr,
                Velocity = kick,
                Timer = 0.22f,
                Duration = 0.22f,
                BaseScale = 0.42f,
                BaseColor = dustColor
            });
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var p = _active[i];
                p.Timer -= dt;
                if (p.Timer <= 0f || p.Renderer == null)
                {
                    if (p.Renderer != null) _pool.Release(p.Renderer);
                    _active.RemoveAt(i);
                    continue;
                }

                p.Renderer.transform.position += p.Velocity * dt;
                p.Velocity *= Mathf.Exp(-5f * dt);
                float ratio = p.Timer / p.Duration;
                Color c = p.BaseColor;
                c.a = p.BaseColor.a * ratio;
                p.Renderer.color = c;
                float s = (p.BaseScale > 0f ? p.BaseScale : 1f) * (0.4f + 0.8f * ratio);
                p.Renderer.transform.localScale = Vector3.one * s;
                _active[i] = p;
            }
        }

        private static Sprite CreateSquareSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    tex.SetPixel(x, y, Color.white);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 48f);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
