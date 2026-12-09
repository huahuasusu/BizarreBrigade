using UnityEngine;

namespace BizarreBrigade.Gameplay
{
    public sealed class EnemyAgent : MonoBehaviour
    {
        private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");

        public int MaxHP { get; private set; }
        public int CurrentHP { get; private set; }
        public float MoveSpeed { get; private set; }
        public float ContactDamage { get; private set; }
        public float Radius { get; private set; } = 0.45f;
        public bool IsDead { get; private set; }
        public bool IsBoss { get; private set; }
        public bool CarriesDiamond { get; private set; }
        public string BossName { get; private set; }
        public float ShootTimer { get; set; }

        private SpriteRenderer _sr;
        private MaterialPropertyBlock _mpb;
        private float _flashTimer;
        private float _slowTimer;
        private float _glowPhase;
        private Vector3 _baseScale = Vector3.one;

        public float EffectiveMoveSpeed => _slowTimer > 0f ? MoveSpeed * 0.5f : MoveSpeed;

        public void SetFacingX(float deltaX)
        {
            if (_sr != null && Mathf.Abs(deltaX) > 0.05f)
            {
                _sr.flipX = deltaX < 0f;
            }
        }

        public void ApplySlow(float duration = 2.0f)
        {
            _slowTimer = Mathf.Max(_slowTimer, duration);
        }

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            _mpb = new MaterialPropertyBlock();
        }

        public void ResetState(int maxHp, float moveSpeed, float contactDamage, bool isBoss = false, string bossName = null, bool carriesDiamond = false)
        {
            MaxHP = maxHp;
            CurrentHP = maxHp;
            MoveSpeed = moveSpeed;
            ContactDamage = contactDamage;
            IsBoss = isBoss;
            BossName = bossName;
            CarriesDiamond = carriesDiamond;
            Radius = isBoss ? 1.05f : 0.45f;
            ShootTimer = isBoss ? 2.0f : 999f;
            _baseScale = isBoss ? Vector3.one * 1.9f : Vector3.one;
            transform.localScale = _baseScale;
            if (_sr != null)
            {
                _sr.sprite = RuntimeSpriteFactory.GetPixelSprite(isBoss ? PixelSpriteKind.EnemyBoss : PixelSpriteKind.EnemySlime);
                _sr.color = Color.white;
                _sr.flipX = false;
            }
            IsDead = false;
            _flashTimer = 0f;
            _slowTimer = 0f;
            _glowPhase = 0f;
            SetFlash(0f);
        }

        public void TickVisual(float dt)
        {
            if (_flashTimer > 0f)
            {
                _flashTimer -= dt;
                SetFlash(Mathf.Clamp01(_flashTimer / 0.08f));
            }

            if (transform.localScale != _baseScale)
            {
                transform.localScale = Vector3.Lerp(transform.localScale, _baseScale, dt * 16f);
            }

            if (_slowTimer > 0f)
            {
                _slowTimer -= dt;
            }

            if (_sr != null)
            {
                if (CarriesDiamond)
                {
                    _glowPhase += dt * 9f;
                    float t = 0.5f + 0.5f * Mathf.Sin(_glowPhase);
                    _sr.color = Color.Lerp(Color.white, new Color(0.25f, 0.82f, 1f, 1f), t);
                }
                else
                {
                    _sr.color = _slowTimer > 0f ? new Color(0.55f, 0.85f, 1f, 1f) : Color.white;
                }
            }
        }

        public bool TakeDamage(int damage)
        {
            if (IsDead) return false;
            CurrentHP -= damage;
            _flashTimer = 0.08f;
            SetFlash(1f);
            transform.localScale = new Vector3(_baseScale.x * 1.15f, _baseScale.y * 0.85f, 1f);

            if (CurrentHP <= 0)
            {
                IsDead = true;
                return true;
            }
            return false;
        }

        private void SetFlash(float amount)
        {
            if (_sr == null) return;
            _sr.GetPropertyBlock(_mpb);
            _mpb.SetFloat(FlashAmountId, amount);
            _sr.SetPropertyBlock(_mpb);
        }
    }
}
