using System;
using System.Collections.Generic;
using BizarreBrigade.Core;
using BizarreBrigade.Gameplay.Modules;
using UnityEngine;

namespace BizarreBrigade.Gameplay
{
    public enum CharacterId
    {
        AGong,    // 阿工：均衡型
        DaiDai,   // 袋袋：移动锁定0，全图吸金，高护甲
        CardKing  // 卡牌国王：自身不自动射击，共享属性给旅伴
    }

    public sealed class PlayerController : MonoBehaviour
    {
        [Header("Arena Bounds")]
        [SerializeField] private Vector2 arenaHalfSize = new Vector2(15f, 9f);

        [Header("Combat")]
        [SerializeField] private float baseAttackCooldown = 0.68f;
        [SerializeField] private float baseWeaponDamage = 8f;

        public StatContainer Stats { get; } = new StatContainer();
        public CharacterId SelectedCharacter { get; private set; } = CharacterId.AGong;
        public string SelectedCharacterId { get; private set; } = "AGong";
        public CharacterConfigDto CharacterConfig { get; private set; }
        public bool DisableAutoAttack { get; private set; }
        public bool ShareStatsToCompanions { get; private set; }
        public int CurrentHP { get; private set; }
        public bool IsDead => CurrentHP <= 0;
        public bool GodMode { get; set; }

        public event Action<int, int> OnHPChanged;
        public event Action OnPlayerDied;
        public event Action<Vector3, Vector2, float> OnBumpSwing;

        private float _invincibleTimer;
        private float _attackTimer;
        private float _hurtFeedbackTimer;
        private float _bumpCooldownTimer;
        private float _qBounceTimer;
        private float _regenAccumulator;
        private const float QBounceDuration = 0.20f;
        private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
        private Vector2 _facingDir = Vector2.right;
        private SpriteRenderer _sr;
        private MaterialPropertyBlock _mpb;
        private Material _hitFlashMat;
        private Color _baseColor = Color.white;
        private bool _lastFeedbackWasDodge;
        private EnemyManager _enemyManager;
        private ProjectileManager _projectileManager;
        private DropManager _dropManager;
        private CameraFollow2D _camFollow;
        private readonly List<BoundModuleInstance> _boundModules = new List<BoundModuleInstance>();

        public void ApplyCharacter(CharacterId character)
        {
            ApplyCharacter(character.ToString());
        }

        public void ApplyCharacter(string characterId)
        {
            SelectedCharacterId = string.IsNullOrWhiteSpace(characterId) ? "AGong" : characterId;
            if (Enum.TryParse<CharacterId>(SelectedCharacterId, true, out var enumChar))
            {
                SelectedCharacter = enumChar;
            }
            else
            {
                SelectedCharacter = CharacterId.AGong;
            }

            CleanupBoundModules();
            Stats.UnlockStat(StatType.MoveSpeed);
            Stats.RemoveModifiersFromSource(this);
            DisableAutoAttack = false;
            ShareStatsToCompanions = false;

            var db = ConfigDatabase.GetOrLoadDefault();
            foreach (var cs in db.CustomStats)
            {
                Stats.RegisterCustomStat(cs.id, cs.baseValue, cs.minValue, cs.maxValue, cs.isPercent);
            }

            CharacterConfigDto cfg = db.GetCharacter(SelectedCharacterId);
            CharacterConfig = cfg;

            if (cfg != null)
            {
                DisableAutoAttack = cfg.disableAutoAttack;
                ShareStatsToCompanions = cfg.shareStatsToCompanions;

                if (cfg.lockedStats != null)
                {
                    for (int i = 0; i < cfg.lockedStats.Length; i++)
                    {
                        Stats.LockStatByKey(cfg.lockedStats[i].stat, cfg.lockedStats[i].value);
                    }
                }
                if (cfg.modifiers != null)
                {
                    for (int i = 0; i < cfg.modifiers.Length; i++)
                    {
                        var m = cfg.modifiers[i];
                        ModifierType mt = Enum.TryParse<ModifierType>(m.type, true, out var parsed) ? parsed : ModifierType.Flat;
                        Stats.AddStatModifierByKey(m.stat, mt, m.value, this);
                    }
                }
                if (cfg.modules != null)
                {
                    for (int i = 0; i < cfg.modules.Length; i++)
                    {
                        var modDto = cfg.modules[i];
                        var instance = AbilityModuleRegistry.CreateInstance(modDto.moduleId);
                        if (instance == null) continue;
                        var ctx = new AbilityContext
                        {
                            OwnerTransform = transform,
                            Player = this,
                            EnemyManager = _enemyManager,
                            ProjectileManager = _projectileManager,
                            DropManager = _dropManager,
                            Config = modDto
                        };
                        _boundModules.Add(new BoundModuleInstance(instance, ctx));
                    }
                }
            }
            else if (SelectedCharacter == CharacterId.DaiDai)
            {
                Stats.LockStat(StatType.MoveSpeed, 0f);
                Stats.SetBase(StatType.PickupRange, 999f);
                Stats.AddModifier(new StatModifier(StatType.Armor, ModifierType.Flat, 15f, this));
                Stats.AddModifier(new StatModifier(StatType.MaxHP, ModifierType.Flat, 15f, this));
                Stats.AddModifier(new StatModifier(StatType.HPRegen, ModifierType.Flat, 1.5f, this));
            }
            else if (SelectedCharacter == CharacterId.CardKing)
            {
                DisableAutoAttack = true;
                ShareStatsToCompanions = true;
                Stats.SetBase(StatType.MaxCompanions, 8f);
                Stats.AddModifier(new StatModifier(StatType.DamagePct, ModifierType.Percent, 0.25f, this));
                Stats.AddModifier(new StatModifier(StatType.CritRate, ModifierType.Percent, 0.15f, this));
            }

            CurrentHP = Stats.GetInt(StatType.MaxHP);
            OnHPChanged?.Invoke(CurrentHP, CurrentHP);
            ApplyCharacterSprite(cfg);
        }

        private void ApplyCharacterSprite(CharacterConfigDto cfg)
        {
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            if (_sr == null) return;

            PixelSpriteKind kind = PixelSpriteKind.Hero;
            if (cfg != null && Enum.TryParse<PixelSpriteKind>(cfg.spriteKind, true, out var parsed))
            {
                kind = parsed;
            }
            else if (SelectedCharacter == CharacterId.DaiDai) kind = PixelSpriteKind.HeroDaiDai;
            else if (SelectedCharacter == CharacterId.CardKing) kind = PixelSpriteKind.HeroCardKing;

            _sr.sprite = RuntimeSpriteFactory.GetPixelSprite(kind);
            _baseColor = (cfg != null && ColorUtility.TryParseHtmlString(cfg.colorHex, out var tint)) ? tint : Color.white;
            // Keep dedicated pixel-art sprites at full palette fidelity unless tinting a generic fallback Hero sprite
            if (cfg == null || kind != PixelSpriteKind.Hero || cfg.id == "AGong") _baseColor = Color.white;
            _sr.color = _baseColor;
        }

        public void Initialize(EnemyManager enemyManager, ProjectileManager projectileManager, DropManager dropManager = null)
        {
            _enemyManager = enemyManager;
            _projectileManager = projectileManager;
            _dropManager = dropManager;
            var db = ConfigDatabase.GetOrLoadDefault();
            foreach (var cs in db.CustomStats)
            {
                Stats.RegisterCustomStat(cs.id, cs.baseValue, cs.minValue, cs.maxValue, cs.isPercent);
            }
            for (int i = 0; i < _boundModules.Count; i++)
            {
                _boundModules[i].Context.EnemyManager = _enemyManager;
                _boundModules[i].Context.ProjectileManager = _projectileManager;
                _boundModules[i].Context.DropManager = _dropManager;
            }

            ApplyCharacterSprite(CharacterConfig);
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            if (_sr != null && _hitFlashMat == null)
            {
                Shader flashShader = Resources.Load<Shader>("Shaders/SpriteHitFlash") ?? Shader.Find("BizarreBrigade/SpriteHitFlash");
                if (flashShader != null)
                {
                    _hitFlashMat = new Material(flashShader);
                    _sr.sharedMaterial = _hitFlashMat;
                }
            }
            SetFlash(0f);
            VfxManager.Instance?.AttachGroundShadow(transform, 0.85f, -0.40f);
        VfxManager.Instance?.AttachAllyAura(transform, new Color(0.28f, 0.94f, 1f, 0.78f), 1.15f, -0.38f, showPlayerMarker: true);
            _camFollow = Camera.main != null ? Camera.main.GetComponent<CameraFollow2D>() : null;
            CurrentHP = Stats.GetInt(StatType.MaxHP);
            OnHPChanged?.Invoke(CurrentHP, Stats.GetInt(StatType.MaxHP));
        }

        private void OnDestroy() => CleanupBoundModules();

        private void CleanupBoundModules()
        {
            for (int i = 0; i < _boundModules.Count; i++)
            {
                _boundModules[i].Module.OnCleanup(_boundModules[i].Context);
            }
            _boundModules.Clear();
        }

        public void NotifyEnemyKilled(EnemyAgent killed)
        {
            for (int i = 0; i < _boundModules.Count; i++)
            {
                _boundModules[i].Module.OnKillEnemy(_boundModules[i].Context, killed);
            }
        }

        public void NotifyWaveEnd(ShopLogic shop)
        {
            for (int i = 0; i < _boundModules.Count; i++)
            {
                _boundModules[i].Module.OnWaveEnd(_boundModules[i].Context, shop);
            }
        }

        public void Tick(float dt)
        {
            if (IsDead) return;

            if (_invincibleTimer > 0f) _invincibleTimer -= dt;
            if (_bumpCooldownTimer > 0f) _bumpCooldownTimer -= dt;

            UpdateHPRegen(dt);
            UpdateHurtFeedback(dt);
            UpdateQBounce(dt);
            HandleMovement(dt);
            HandleBumpInput();
            TickBoundModules(dt);
            HandleAutoAttack(dt);
        }

        private void TickBoundModules(float dt)
        {
            float baseDmg = baseWeaponDamage * (1f + Stats.Get(StatType.DamagePct));
            float critRate = Stats.Get(StatType.CritRate);
            float critDmg = Stats.Get(StatType.CritDamage);
            for (int i = 0; i < _boundModules.Count; i++)
            {
                var ctx = _boundModules[i].Context;
                ctx.DeltaTime = dt;
                ctx.BaseDamage = baseDmg;
                ctx.CritRate = critRate;
                ctx.CritDamage = critDmg;
                ctx.EnemyManager = _enemyManager;
                ctx.ProjectileManager = _projectileManager;
                ctx.DropManager = _dropManager;
                _boundModules[i].Module.OnTick(ctx);
            }
        }

        private void UpdateHPRegen(float dt)
        {
            float regen = Stats.Get(StatType.HPRegen);
            if (regen <= 0f || CurrentHP >= Stats.GetInt(StatType.MaxHP))
            {
                _regenAccumulator = 0f;
                return;
            }
            _regenAccumulator += regen * dt;
            if (_regenAccumulator >= 1f)
            {
                int healAmt = Mathf.FloorToInt(_regenAccumulator);
                _regenAccumulator -= healAmt;
                Heal(healAmt);
            }
        }

        private void HandleBumpInput()
        {
            if (_bumpCooldownTimer > 0f) return;
            if (!Input.GetKeyDown(KeyCode.J)) return;

            _bumpCooldownTimer = 0.42f;
            _qBounceTimer = QBounceDuration;
            Vector3 swingOrigin = transform.position;
            Vector2 moveInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            Vector2 pushDir = moveInput.sqrMagnitude > 0.01f ? moveInput.normalized : Vector2.zero;

            // Only lunge forward if character is allowed to move (prevents DaiDai inchworm exploit)
            if (Stats.Get(StatType.MoveSpeed) > 0f)
            {
                Vector2 lungeDir = pushDir != Vector2.zero ? pushDir : (_facingDir.sqrMagnitude > 0.01f ? _facingDir.normalized : Vector2.right);
                transform.position = ArenaBounds.ClampPlayable(transform.position + (Vector3)(lungeDir * 0.32f));
            }

            OnBumpSwing?.Invoke(swingOrigin, pushDir, 2.2f);
            AudioManager.Instance?.Play(SfxKind.Bump, 0.42f);
        }

        private void UpdateQBounce(float dt)
        {
            if (_qBounceTimer <= 0f) return;
            _qBounceTimer -= dt;
            if (_qBounceTimer <= 0f)
            {
                transform.localScale = Vector3.one;
                return;
            }

            // Two-phase jelly Q-bounce: wide squash -> tall pop -> settle to 1
            float t = 1f - (_qBounceTimer / QBounceDuration);
            if (t < 0.4f)
            {
                float k = t / 0.4f;
                transform.localScale = Vector3.Lerp(Vector3.one, new Vector3(1.42f, 0.72f, 1f), k);
            }
            else
            {
                float k = (t - 0.4f) / 0.6f;
                transform.localScale = Vector3.Lerp(new Vector3(0.84f, 1.28f, 1f), Vector3.one, k);
            }
        }

        public void TickMovementOnly(float dt)
        {
            if (IsDead) return;
            UpdateHurtFeedback(dt);
            HandleMovement(dt, allowShopFallbackSpeed: true);
        }

        private void UpdateHurtFeedback(float dt)
        {
            if (_hurtFeedbackTimer <= 0f) return;
            _hurtFeedbackTimer -= dt;
            if (_hurtFeedbackTimer <= 0f)
            {
                if (_sr != null) _sr.color = _baseColor;
                SetFlash(0f);
                if (_qBounceTimer <= 0f) transform.localScale = Vector3.one;
                _lastFeedbackWasDodge = false;
            }
            else
            {
                if (_qBounceTimer <= 0f)
                {
                    transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one, dt * 12f);
                }

                if (_lastFeedbackWasDodge)
                {
                    if (_sr != null) _sr.color = new Color(0.7f, 0.92f, 1f, 0.55f);
                }
                else
                {
                    SetFlash(Mathf.Clamp01(_hurtFeedbackTimer / 0.12f));
                    if (_sr != null)
                    {
                        bool flash = Mathf.FloorToInt(_hurtFeedbackTimer * 30f) % 2 == 0;
                        _sr.color = flash ? new Color(1f, 0.38f, 0.38f, 1f) : _baseColor;
                    }
                }
            }
        }

        private void SetFlash(float amount)
        {
            if (_sr == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _sr.GetPropertyBlock(_mpb);
            _mpb.SetFloat(FlashAmountId, amount);
            _sr.SetPropertyBlock(_mpb);
        }

        private void HandleMovement(float dt, bool allowShopFallbackSpeed = false)
        {
            float moveSpeed = Stats.Get(StatType.MoveSpeed);
            if (allowShopFallbackSpeed)
            {
                // Immobile characters (e.g. DaiDai) still move freely inside the Shop stage to avoid soft-lock
                moveSpeed = Mathf.Max(5.5f, moveSpeed);
            }
            if (moveSpeed <= 0f) return;

            float x = Input.GetAxisRaw("Horizontal");
            float y = Input.GetAxisRaw("Vertical");
            Vector2 dir = new Vector2(x, y);
            if (dir.sqrMagnitude > 1f) dir.Normalize();
            if (dir.sqrMagnitude > 0.01f)
            {
                _facingDir = dir.normalized;
                if (_sr != null && Mathf.Abs(dir.x) > 0.05f) _sr.flipX = dir.x < 0f;
                transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 18f) * 6f);
            }
            else
            {
                transform.localRotation = Quaternion.identity;
            }

            Vector3 pos = transform.position + (Vector3)(dir * (moveSpeed * dt));
            transform.position = ArenaBounds.ClampPlayable(pos);
        }

        private void HandleAutoAttack(float dt)
        {
            if (DisableAutoAttack || _enemyManager == null || _projectileManager == null) return;

            _attackTimer -= dt;
            if (_attackTimer > 0f) return;

            float range = Stats.Get(StatType.AttackRange);
            EnemyAgent target = _enemyManager.FindNearestEnemy(transform.position, range);
            if (target == null) return;

            _attackTimer = DamageCalculator.CalculateCooldown(baseAttackCooldown, Stats.Get(StatType.AttackSpeed));
            float dmg = baseWeaponDamage * (1f + Stats.Get(StatType.DamagePct));
            float critRate = Stats.Get(StatType.CritRate);
            float critDmg = Stats.Get(StatType.CritDamage);

            bool handledByModule = false;
            for (int i = 0; i < _boundModules.Count; i++)
            {
                var ctx = _boundModules[i].Context;
                ctx.TargetEnemy = target;
                ctx.BaseDamage = dmg;
                ctx.CritRate = critRate;
                ctx.CritDamage = critDmg;
                if (_boundModules[i].Module.TryExecuteAttack(ctx))
                {
                    handledByModule = true;
                }
            }
            if (handledByModule) return;

            Vector2 baseDir = ((Vector2)(target.transform.position - transform.position)).normalized;
            int count = Stats.GetInt(StatType.ProjectileCount);
            int pierce = Stats.GetInt(StatType.Pierce);

            for (int i = 0; i < count; i++)
            {
                float angleOffset = count > 1 ? (i - (count - 1) * 0.5f) * 10f : 0f;
                Vector2 dir = Quaternion.Euler(0f, 0f, angleOffset) * baseDir;
                _projectileManager.SpawnProjectile(
                    transform.position,
                    dir,
                    dmg,
                    critRate,
                    critDmg,
                    pierce);
            }
        }

        public void ReceiveDamage(float rawDamage)
        {
            if (IsDead || GodMode) return;

            var result = DamageCalculator.Resolve(new DamageRequest(
                rawDamage: rawDamage,
                targetArmor: Stats.Get(StatType.Armor),
                targetDodgeRate: Stats.Get(StatType.DodgeRate),
                targetIsInvincible: _invincibleTimer > 0f,
                targetIsDead: IsDead,
                canCrit: false,
                canDodge: true));

            if (result.WasIgnored) return;

            _invincibleTimer = Stats.Get(StatType.InvincibleTime);
            if (result.WasDodged)
            {
                _lastFeedbackWasDodge = true;
                if (_sr != null) _sr.color = new Color(0.7f, 0.92f, 1f, 0.55f);
                _hurtFeedbackTimer = 0.18f;
                FloatingTextManager.Instance?.SpawnText(transform.position + Vector3.up * 0.5f, "闪避!", new Color(0.45f, 0.92f, 1f), isBig: false);
                return;
            }

            _lastFeedbackWasDodge = false;
            CurrentHP = Mathf.Max(0, CurrentHP - result.FinalDamage);
            _hurtFeedbackTimer = 0.22f;
            SetFlash(1f);
            transform.localScale = new Vector3(1.28f, 0.78f, 1f);
            if (_camFollow == null && Camera.main != null) _camFollow = Camera.main.GetComponent<CameraFollow2D>();
            _camFollow?.TriggerShake(0.24f, 0.16f);
            AudioManager.Instance?.Play(SfxKind.PlayerHurt, 0.45f);

            OnHPChanged?.Invoke(CurrentHP, Stats.GetInt(StatType.MaxHP));

            if (CurrentHP <= 0)
            {
                OnPlayerDied?.Invoke();
            }
        }

        public void Heal(int amount)
        {
            if (IsDead || amount <= 0) return;
            int maxHp = Stats.GetInt(StatType.MaxHP);
            CurrentHP = Mathf.Min(maxHp, CurrentHP + amount);
            OnHPChanged?.Invoke(CurrentHP, maxHp);
        }

        public void HealFull()
        {
            if (IsDead) return;
            int maxHp = Stats.GetInt(StatType.MaxHP);
            CurrentHP = maxHp;
            OnHPChanged?.Invoke(CurrentHP, maxHp);
        }

        public void SpendHP(int amount)
        {
            if (IsDead || amount <= 0) return;
            CurrentHP = Mathf.Max(1, CurrentHP - amount);
            OnHPChanged?.Invoke(CurrentHP, Stats.GetInt(StatType.MaxHP));
        }

        public void SpendMaxHP(int amount)
        {
            if (IsDead || amount <= 0) return;
            Stats.AddModifier(new StatModifier(StatType.MaxHP, ModifierType.Flat, -amount));
            int maxHp = Stats.GetInt(StatType.MaxHP);
            CurrentHP = Mathf.Clamp(CurrentHP, 1, maxHp);
            OnHPChanged?.Invoke(CurrentHP, maxHp);
        }
    }
}
