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
            public Color BaseColor;
        }

        private readonly List<ParticleEntry> _active = new List<ParticleEntry>(128);
        private ObjectPool<SpriteRenderer> _pool;
        private Sprite _pixelSquare;
        private Sprite _shadowSprite;

        private void Awake()
        {
            Instance = this;
            _pixelSquare = CreateSquareSprite(8);
            _shadowSprite = RuntimeSpriteFactory.CreateCircleSprite(32, new Color(0f, 0f, 0f, 0.35f));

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
                    BaseColor = color
                });
            }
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
                c.a = ratio;
                p.Renderer.color = c;
                p.Renderer.transform.localScale = Vector3.one * (0.4f + 0.8f * ratio);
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
    }
}
