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

        private struct OverlayEntry
        {
            public SpriteRenderer Renderer;
            public float Timer;
            public float Duration;
            public Vector3 StartScale;
            public Vector3 EndScale;
            public float SpinSpeed;
            public Color BaseColor;
        }

        private readonly List<ParticleEntry> _active = new List<ParticleEntry>(128);
        private readonly List<OverlayEntry> _overlays = new List<OverlayEntry>(48);
        private ObjectPool<SpriteRenderer> _pool;
        private Sprite _pixelSquare;
        private Sprite _shadowSprite;
        private Sprite _ringSprite;
        private Sprite _chevronSprite;
        private Sprite _crossStarSprite;
        private Sprite _shockRingSprite;
        private Sprite _slashBeamSprite;

        private void Awake()
        {
            Instance = this;
            _pixelSquare = CreateSquareSprite(8);
            _shadowSprite = RuntimeSpriteFactory.CreateCircleSprite(32, new Color(0f, 0f, 0f, 0.35f));
            _ringSprite = CreateRingSprite(48);
            _chevronSprite = CreateChevronSprite(20);
            _crossStarSprite = CreateCrossStarSprite(64);
            _shockRingSprite = CreateShockRingSprite(64);
            _slashBeamSprite = CreateSlashBeamSprite(64);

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

        public void SpawnTelegraphCross(Vector3 pos, Color color, float maxScale = 2.6f)
        {
            if (_crossStarSprite == null) return;
            // Blazing X-shaped glint (+45 deg) instead of circular ring
            SpawnOverlay(_crossStarSprite, pos, 45f, Vector3.one * (maxScale * 0.28f), Vector3.one * maxScale, color, 0.28f, spinSpeed: 40f, sortingOrder: 11);
            SpawnOverlay(_slashBeamSprite, pos, 45f, new Vector3(0.4f, 0.4f, 1f), new Vector3(maxScale * 1.15f, 0.9f, 1f), Color.white, 0.22f, spinSpeed: 0f, sortingOrder: 11);
            SpawnOverlay(_slashBeamSprite, pos, -45f, new Vector3(0.4f, 0.4f, 1f), new Vector3(maxScale * 1.15f, 0.9f, 1f), color, 0.22f, spinSpeed: 0f, sortingOrder: 11);
        }

        public void SpawnDodgeCounterVfx(Vector3 pos, Vector2 dir, bool extreme)
        {
            float baseAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            Color primary = extreme ? new Color(0.28f, 0.96f, 1f, 1f) : new Color(0.65f, 0.96f, 1f, 1f);
            Color accent = extreme ? new Color(1f, 0.88f, 0.26f, 1f) : Color.white;
            SpawnOverlay(_slashBeamSprite, pos, baseAngle + 26f, new Vector3(0.9f, 0.55f, 1f), new Vector3(extreme ? 4.8f : 3.4f, 1.25f, 1f), primary, 0.20f, spinSpeed: 0f, sortingOrder: 12);
            SpawnOverlay(_slashBeamSprite, pos, baseAngle - 26f, new Vector3(0.9f, 0.55f, 1f), new Vector3(extreme ? 4.8f : 3.4f, 1.25f, 1f), accent, 0.20f, spinSpeed: 0f, sortingOrder: 12);
            if (_crossStarSprite != null)
            {
                SpawnOverlay(_crossStarSprite, pos, baseAngle, Vector3.one * 0.45f, Vector3.one * (extreme ? 2.6f : 1.9f), Color.white, 0.16f, spinSpeed: 160f, sortingOrder: 12);
            }
            SpawnBurst(pos, primary, extreme ? 12 : 7);
        }

        public void SpawnShockwaveRing(Vector3 pos, Color color, float startScale = 0.4f, float endScale = 3.8f, float duration = 0.28f)
        {
            if (_shockRingSprite == null) return;
            SpawnOverlay(_shockRingSprite, pos, 0f, Vector3.one * startScale, Vector3.one * endScale, color, duration, spinSpeed: 0f, sortingOrder: 10);
        }

        public void SpawnParryClash(Vector3 pos)
        {
            // Blinding white-gold star core + crossed clash beams + double expanding shockwaves + radial sparks
            SpawnOverlay(_crossStarSprite, pos, 18f, Vector3.one * 0.6f, Vector3.one * 3.8f, new Color(1f, 0.96f, 0.68f, 1f), 0.22f, spinSpeed: 240f, sortingOrder: 12);
            SpawnOverlay(_slashBeamSprite, pos, 36f, new Vector3(0.8f, 0.5f, 1f), new Vector3(4.6f, 1.15f, 1f), new Color(1f, 0.90f, 0.26f, 1f), 0.18f, spinSpeed: 0f, sortingOrder: 12);
            SpawnOverlay(_slashBeamSprite, pos, -36f, new Vector3(0.8f, 0.5f, 1f), new Vector3(4.6f, 1.15f, 1f), Color.white, 0.16f, spinSpeed: 0f, sortingOrder: 12);
            SpawnShockwaveRing(pos, Color.white, 0.4f, 3.6f, 0.20f);
            SpawnShockwaveRing(pos, new Color(1f, 0.80f, 0.18f, 0.95f), 0.6f, 5.2f, 0.30f);
            SpawnBurst(pos, new Color(1f, 0.88f, 0.24f), 18);
            SpawnBurst(pos, Color.white, 8);
        }

        public void SpawnExtremeEvasionVfx(Vector3 pos)
        {
            SpawnOverlay(_crossStarSprite, pos, 0f, Vector3.one * 0.4f, Vector3.one * 2.8f, new Color(0.35f, 0.96f, 1f, 1f), 0.22f, spinSpeed: -200f, sortingOrder: 12);
            SpawnBurst(pos, new Color(0.32f, 0.95f, 1f), 10);
        }

        public void SpawnChainFireworks(Vector3 center)
        {
            Color[] palette =
            {
                new Color(0.28f, 0.96f, 1f, 1f),
                new Color(1f, 0.86f, 0.24f, 1f),
                new Color(1f, 0.34f, 0.78f, 1f),
                new Color(0.55f, 1f, 0.45f, 1f),
                Color.white
            };

            for (int i = 0; i < 6; i++)
            {
                float angle = (i * 60f + Random.Range(-15f, 15f)) * Mathf.Deg2Rad;
                float radius = i == 0 ? 0f : Random.Range(1.8f, 3.6f);
                Vector3 burstPos = center + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;
                Color col = palette[i % palette.Length];
                if (_crossStarSprite != null)
                {
                    SpawnOverlay(_crossStarSprite, burstPos, Random.Range(0f, 45f), Vector3.one * 0.45f, Vector3.one * 3.8f, col, 0.48f, spinSpeed: 220f, sortingOrder: 13);
                }
                if (_slashBeamSprite != null)
                {
                    SpawnOverlay(_slashBeamSprite, burstPos, angle * Mathf.Rad2Deg, new Vector3(0.5f, 0.4f, 1f), new Vector3(4.2f, 1.0f, 1f), Color.white, 0.32f, spinSpeed: 0f, sortingOrder: 13);
                }
                SpawnBurst(burstPos, col, 16);
            }
        }

        public void SpawnChainSlashExplosion(Vector3 pos, Color primary, Color accent)
        {
            for (int k = 0; k < 3; k++)
            {
                float ang = Random.Range(-75f, 75f) + k * 55f;
                Color col = k == 1 ? accent : primary;
                SpawnOverlay(_slashBeamSprite, pos, ang, new Vector3(1.2f, 0.6f, 1f), new Vector3(5.8f, 1.45f, 1f), col, 0.24f, spinSpeed: 0f, sortingOrder: 12);
            }
            SpawnOverlay(_crossStarSprite, pos, 0f, Vector3.one * 0.8f, Vector3.one * 4.2f, Color.white, 0.22f, spinSpeed: 180f, sortingOrder: 12);
            SpawnShockwaveRing(pos, primary, 0.6f, 5.6f, 0.32f);
            SpawnShockwaveRing(pos, accent, 0.4f, 4.0f, 0.24f);
            SpawnBurst(pos, primary, 18);
            SpawnBurst(pos, accent, 10);
        }

        public void SpawnDodgeAfterimage(Sprite sprite, Vector3 pos, Vector3 scale, bool flipX, Color tint, float duration = 0.22f)
        {
            if (sprite == null || _overlays.Count >= 44) return;
            var go = new GameObject("VfxAfterimage");
            go.transform.SetParent(transform);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.flipX = flipX;
            sr.color = tint;
            sr.sortingOrder = 3;
            _overlays.Add(new OverlayEntry
            {
                Renderer = sr,
                Timer = duration,
                Duration = duration,
                StartScale = scale,
                EndScale = scale * 1.06f,
                SpinSpeed = 0f,
                BaseColor = tint
            });
        }

        private void SpawnOverlay(Sprite sprite, Vector3 pos, float angleDeg, Vector3 startScale, Vector3 endScale, Color color, float duration, float spinSpeed, int sortingOrder)
        {
            if (sprite == null || _overlays.Count >= 48) return;
            var go = new GameObject("VfxOverlay");
            go.transform.SetParent(transform);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, 0f, angleDeg);
            go.transform.localScale = startScale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = sortingOrder;
            _overlays.Add(new OverlayEntry
            {
                Renderer = sr,
                Timer = duration,
                Duration = duration,
                StartScale = startScale,
                EndScale = endScale,
                SpinSpeed = spinSpeed,
                BaseColor = color
            });
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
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

            for (int i = _overlays.Count - 1; i >= 0; i--)
            {
                var ov = _overlays[i];
                ov.Timer -= dt;
                if (ov.Timer <= 0f || ov.Renderer == null)
                {
                    if (ov.Renderer != null) Destroy(ov.Renderer.gameObject);
                    _overlays.RemoveAt(i);
                    continue;
                }

                float progress = 1f - Mathf.Clamp01(ov.Timer / ov.Duration);
                float ease = 1f - (1f - progress) * (1f - progress);
                ov.Renderer.transform.localScale = Vector3.Lerp(ov.StartScale, ov.EndScale, ease);
                if (Mathf.Abs(ov.SpinSpeed) > 0.1f)
                {
                    ov.Renderer.transform.Rotate(0f, 0f, ov.SpinSpeed * dt);
                }
                Color c = ov.BaseColor;
                c.a = ov.BaseColor.a * (1f - progress * progress);
                ov.Renderer.color = c;
                _overlays[i] = ov;
            }
        }

        private static Sprite CreateCrossStarSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x - half) / half;
                    float dy = Mathf.Abs(y - half) / half;
                    float spikeH = Mathf.Max(0f, 1f - dx) * Mathf.Exp(-dy * 9.5f);
                    float spikeV = Mathf.Max(0f, 1f - dy) * Mathf.Exp(-dx * 9.5f);
                    float core = Mathf.Exp(-(dx * dx + dy * dy) * 14f);
                    float a = Mathf.Clamp01(spikeH + spikeV + core);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size * 0.5f);
        }

        private static Sprite CreateShockRingSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float r = Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) / half;
                    float ring = Mathf.Exp(-Mathf.Pow((r - 0.84f) * 10.5f, 2f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(ring)));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size * 0.5f);
        }

        private static Sprite CreateSlashBeamSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x - half) / half;
                    float dy = Mathf.Abs(y - half) / half;
                    float lenProfile = Mathf.Max(0f, 1f - dx * dx);
                    float beam = lenProfile * Mathf.Exp(-dy * dy * 42f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(beam)));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size * 0.5f);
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
