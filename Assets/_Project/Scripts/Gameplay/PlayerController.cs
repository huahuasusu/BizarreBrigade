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
        public Vector2 CurrentVelocity => _moveVelocity;
        public Vector2 FacingDirection => _facingDir;
        public bool IsSpriteFlippedX => _sr != null && _sr.flipX;
        public bool SpriteFacesLeft => _spriteFacesLeft;
        public float DodgeCooldownRemaining => _dodgeCooldownTimer;
        public float ParryCooldownRemaining => _parryCooldownTimer;

        public void ResetActionCooldowns()
        {
            _dodgeCooldownTimer = 0f;
            _parryCooldownTimer = 0f;
            _bumpCooldownTimer = 0f;
            int maxHp = Stats.GetInt(StatType.MaxHP);
            if (CurrentHP < maxHp)
            {
                CurrentHP = maxHp;
                OnHPChanged?.Invoke(CurrentHP, maxHp);
            }
        }
        public bool IsDodgeWindowActive => _dodgeActiveTimer > 0f;
        public bool IsInvincible => _invincibleTimer > 0f;
        public bool IsParryWindowActive => _parryActiveTimer > 0f;
        public bool HasCounterShotReady => _dodgeCounterTimer > 0f;
        public float DodgeCounterTimeRemaining => _dodgeCounterTimer;
        public bool IsExtremeDodgeCounterReady => _dodgeCounterTimer > 0f && _extremeDodgeCounter;
        public ActionCombatClock CombatClock { get; set; }
        public LoneWolfSummary CurrentLoneWolfBonus { get; private set; }
        public ResoniaWallet Resonia { get; private set; } = new ResoniaWallet();
        public float AnomalyBuildupMultiplier => 1f + (Resonia != null ? Resonia.TotalAnomalyBuildupBonus : 0f);
        public delegate bool ChainCandidatePicker(Vector3 worldCursorPos, float pickRadius, ICollection<int> excludedIds, out int chainId, out Vector3 compWorldPos);

        public Func<bool> IsPointerBlockedByUI { get; set; }
        public Func<bool> HasChainableCompanions { get; set; }
        public ChainCandidatePicker TryPickChainCompanion { get; set; }
        public Func<ICollection<int>, int> CountUnchainedCompanions { get; set; }
        public Func<int, Vector3, int, bool> LaunchChainedCompanion { get; set; }
        public Vector3? TestCursorWorldPosOverride { get; set; }

        public int BulletTimeChainCount { get; private set; }
        public int BulletTimeChainTier => BulletTimeChainRules.EvaluateTier(BulletTimeChainCount);
        public bool IsBulletTimeChainTargeting => _chainModeActive && CombatClock != null && CombatClock.IsBulletTimeActive;
        public bool IsChainStrikeReady => IsBulletTimeChainTargeting && _chainStrikeReady;
        public bool HasHoveredChainCompanion => _hoveredChainId != 0;
        public int HoveredChainId => _hoveredChainId;
        public Vector3 HoveredChainCompanionPos => _hoveredChainPos;
        public float LandingDodgeWindowRemaining => _landingDodgeWindowTimer;
        public float ChainEdgeFlashTimer { get; private set; }
        public Color ChainEdgeFlashColor { get; private set; }
        public int ChainEdgeFlashTier { get; private set; }
        public IReadOnlyCollection<int> ChainedCompanionIds => _chainedCompanionIds;

        public event Action<int, int> OnHPChanged;
        public event Action OnPlayerDied;
        public event Action<Vector3, Vector2, float> OnBumpSwing;
        public event Action<EnemyAgent> OnParrySuccess;
        public event Action<Vector3> OnExtremeEvasionTriggered;
        public event Action<Color, float> OnScreenFlashRequested;
        public event Action<int, int, Color> OnChainLinkSucceeded;

        public const float ParrySyncDuration = 0.11f;

        private enum ParrySeqStage { None, RamTarget }
        private ParrySeqStage _parrySeqStage;
        private EnemyAgent _parrySeqTarget;
        private Vector3 _parryStartPos;
        private Vector3 _parryImpactPos;
        private Vector3 _parryPushDir;
        private float _parrySeqTimer;
        private float _parryTotalDaze;

        private bool _chainModeActive;
        private bool _chainStrikeReady;
        private bool _chainDashActive;
        private int _chainDashTargetId;
        private Vector3 _chainDashDest;
        private Vector2 _chainDashDir;
        private float _chainDashTimer;
        private float _chainDashSpeed = 56f;
        private int _hoveredChainId;
        private Vector3 _hoveredChainPos;
        private float _landingDodgeWindowTimer;
        private float _queuedLandingDodgeTimer;
        private float _soloChainKeepTimer;
        private bool _dodgeStartedInLandingWindow;
        private bool _dodgeEvasionTriggeredThisDash;
        private readonly HashSet<int> _chainedCompanionIds = new HashSet<int>();

        private bool _counterDashActive;
        private bool _counterDashExtreme;
        private EnemyAgent _counterDashTarget;
        private Vector3 _counterDashDest;
        private Vector2 _counterDashDir;
        private float _counterDashTimer;
        private float _counterDashSpeed = 52f;

        private float _invincibleTimer;
        private float _attackTimer;
        private float _hurtFeedbackTimer;
        private float _bumpCooldownTimer;
        private float _dodgeCooldownTimer;
        private float _dodgeActiveTimer;
        private float _dodgeDashTimer;
        private float _afterimageTimer;
        private float _parryCooldownTimer;
        private float _parryActiveTimer;
        private float _soloParryHealCooldown;
        private float _dodgeCounterTimer;
        private bool _extremeDodgeCounter;
        private Vector2 _dodgeDashDir;
        private float _qBounceTimer;
        private float _regenAccumulator;
        private const float QBounceDuration = 0.20f;
        private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
        private Vector2 _facingDir = Vector2.right;
        private Vector2 _moveVelocity;
        private bool _spriteFacesLeft;
        private bool _facingRight = true;
        private float _walkPhase;
        private float _idlePhase;
        private float _turnSquashTimer;
        private float _locomotionRotZ;
        private Vector3 _locomotionScale = Vector3.one;
        private readonly object _loneWolfModifierSource = new object();
        private readonly object _resoniaModifierSource = new object();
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
            Stats.RemoveModifiersFromSource(_resoniaModifierSource);
            Resonia = new ResoniaWallet();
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
            PixelSpriteKind kind = PixelSpriteKind.Hero;
            if (cfg != null && Enum.TryParse<PixelSpriteKind>(cfg.spriteKind, true, out var parsed))
            {
                kind = parsed;
            }
            else if (SelectedCharacter == CharacterId.DaiDai) kind = PixelSpriteKind.HeroDaiDai;
            else if (SelectedCharacter == CharacterId.CardKing) kind = PixelSpriteKind.HeroCardKing;

            _spriteFacesLeft = RuntimeSpriteFactory.DoesHeroSpriteFaceLeft(kind);
            _facingRight = true;
            _facingDir = Vector2.right;
            _moveVelocity = Vector2.zero;

            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            if (_sr == null) return;

            _sr.sprite = RuntimeSpriteFactory.GetPixelSprite(kind);
            _baseColor = (cfg != null && ColorUtility.TryParseHtmlString(cfg.colorHex, out var tint)) ? tint : Color.white;
            // Keep dedicated pixel-art sprites at full palette fidelity unless tinting a generic fallback Hero sprite
            if (cfg == null || kind != PixelSpriteKind.Hero || cfg.id == "AGong") _baseColor = Color.white;
            _sr.color = _baseColor;
            _sr.flipX = _spriteFacesLeft;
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

            float realDt = (CombatClock != null && (CombatClock.IsBulletTimeActive || CombatClock.IsParrySlowActive) && CombatClock.LastRawDt > 0f)
                ? CombatClock.LastRawDt
                : dt;

            if (_invincibleTimer > 0f) _invincibleTimer -= dt;
            if (_bumpCooldownTimer > 0f) _bumpCooldownTimer -= dt;
            if (_dodgeCooldownTimer > 0f) _dodgeCooldownTimer -= dt;
            if (_dodgeActiveTimer > 0f)
            {
                _dodgeActiveTimer = Mathf.Max(0f, _dodgeActiveTimer - realDt);
                if (!_dodgeEvasionTriggeredThisDash && _enemyManager != null && _enemyManager.TryConsumeExtremeEvasionThreat(transform.position))
                {
                    ActivateExtremeEvasionSuccess(_dodgeStartedInLandingWindow);
                }
                if (_dodgeActiveTimer <= 0f && _dodgeStartedInLandingWindow)
                {
                    bool missedLandingEvasion = !_dodgeEvasionTriggeredThisDash && _chainModeActive && !_chainStrikeReady;
                    _dodgeStartedInLandingWindow = false;
                    if (missedLandingEvasion)
                    {
                        CombatClock?.EndBulletTime();
                        EndCompanionChainMode();
                    }
                }
            }
            if (_dodgeDashTimer > 0f)
            {
                _dodgeDashTimer = Mathf.Max(0f, _dodgeDashTimer - realDt);
                transform.position = ArenaBounds.ClampPlayable(transform.position + (Vector3)(_dodgeDashDir * (15.5f * realDt)));
                _afterimageTimer -= realDt;
                if (_afterimageTimer <= 0f)
                {
                    _afterimageTimer = 0.036f;
                    VfxManager.Instance?.SpawnDodgeAfterimage(_sr != null ? _sr.sprite : null, transform.position, transform.localScale, IsSpriteFlippedX, new Color(0.28f, 0.92f, 1f, 0.58f), 0.22f);
                }
            }
            if (_parryCooldownTimer > 0f) _parryCooldownTimer -= dt;
            if (_soloParryHealCooldown > 0f) _soloParryHealCooldown -= dt;
            if (_dodgeCounterTimer > 0f) _dodgeCounterTimer = Mathf.Max(0f, _dodgeCounterTimer - realDt);
            if (_landingDodgeWindowTimer > 0f) _landingDodgeWindowTimer = Mathf.Max(0f, _landingDodgeWindowTimer - realDt);
            if (_queuedLandingDodgeTimer > 0f) _queuedLandingDodgeTimer = Mathf.Max(0f, _queuedLandingDodgeTimer - realDt);
            if (ChainEdgeFlashTimer > 0f) ChainEdgeFlashTimer = Mathf.Max(0f, ChainEdgeFlashTimer - realDt);
            if (_soloChainKeepTimer > 0f)
            {
                _soloChainKeepTimer = Mathf.Max(0f, _soloChainKeepTimer - realDt);
                if (_soloChainKeepTimer <= 0f && !_chainModeActive && (CombatClock == null || !CombatClock.IsBulletTimeActive))
                {
                    BulletTimeChainCount = 0;
                }
            }

            if (_parryActiveTimer > 0f)
            {
                _parryActiveTimer -= dt;
                if (TryConsumeActiveParryWindow())
                {
                    _parryActiveTimer = 0f;
                }
            }

            UpdateHPRegen(dt);
            UpdateHurtFeedback(dt);
            UpdateQBounce(dt);

            if (_parrySeqStage != ParrySeqStage.None)
            {
                _invincibleTimer = Mathf.Max(_invincibleTimer, 0.25f);
                UpdateParrySequence(dt);
                TickBoundModules(dt);
                return;
            }

            if (_chainDashActive)
            {
                _invincibleTimer = Mathf.Max(_invincibleTimer, 0.30f);
                CombatClock?.EnsureBulletTimeAtLeast(0.35f);
                bool pointerBlocked = IsPointerBlockedByUI != null && IsPointerBlockedByUI();
                if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift) || (!pointerBlocked && Input.GetMouseButtonDown(1)))
                {
                    _queuedLandingDodgeTimer = 0.25f;
                }
                UpdateCompanionChainDash(realDt);
                TickBoundModules(dt);
                return;
            }

            if (_counterDashActive)
            {
                _invincibleTimer = Mathf.Max(_invincibleTimer, 0.25f);
                UpdateDodgeCounterDash(dt);
                TickBoundModules(dt);
                return;
            }

            if (_chainModeActive)
            {
                if (CombatClock == null || !CombatClock.IsBulletTimeActive)
                {
                    EndCompanionChainMode();
                }
                else if (_chainStrikeReady)
                {
                    UpdateChainCursorHover();
                }
                else
                {
                    _hoveredChainId = 0;
                }
            }

            HandleMovement(dt);
            HandleActionInputs();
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

        public void AcquireResonia(ResoniaCard card)
        {
            if (card == null) return;
            Resonia.Acquire(card);
            if (card.DamagePct != 0f) Stats.AddModifier(new StatModifier(StatType.DamagePct, ModifierType.Flat, card.DamagePct, _resoniaModifierSource));
            if (card.CritRate != 0f) Stats.AddModifier(new StatModifier(StatType.CritRate, ModifierType.Flat, card.CritRate, _resoniaModifierSource));
            if (card.CritDamage != 0f) Stats.AddModifier(new StatModifier(StatType.CritDamage, ModifierType.Flat, card.CritDamage, _resoniaModifierSource));
            if (card.AttackSpeed != 0f) Stats.AddModifier(new StatModifier(StatType.AttackSpeed, ModifierType.Flat, card.AttackSpeed, _resoniaModifierSource));
            if (card.DazeEfficiency != 0f) Stats.AddStatModifierByKey("daze_efficiency", ModifierType.Flat, card.DazeEfficiency, _resoniaModifierSource);
            if (card.AnomalyMastery != 0f) Stats.AddStatModifierByKey("anomaly_mastery", ModifierType.Flat, card.AnomalyMastery, _resoniaModifierSource);
        }

        public void ApplyLoneWolfModifiers(int maxCompanions, int activeCompanions)
        {
            Stats.RemoveModifiersFromSource(_loneWolfModifierSource);
            float mastery = Stats.GetByKey("lone_wolf_mastery");
            CurrentLoneWolfBonus = LoneWolfCalculator.Evaluate(maxCompanions, activeCompanions, mastery);

            if (CurrentLoneWolfBonus.DamagePctBonus > 0f)
                Stats.AddModifier(new StatModifier(StatType.DamagePct, ModifierType.Flat, CurrentLoneWolfBonus.DamagePctBonus, _loneWolfModifierSource));
            if (CurrentLoneWolfBonus.AttackSpeedBonus > 0f)
                Stats.AddModifier(new StatModifier(StatType.AttackSpeed, ModifierType.Flat, CurrentLoneWolfBonus.AttackSpeedBonus, _loneWolfModifierSource));
            if (CurrentLoneWolfBonus.CritRateBonus > 0f)
                Stats.AddModifier(new StatModifier(StatType.CritRate, ModifierType.Flat, CurrentLoneWolfBonus.CritRateBonus, _loneWolfModifierSource));
        }

        private void HandleActionInputs()
        {
            bool pointerBlocked = IsPointerBlockedByUI != null && IsPointerBlockedByUI();
            if (Input.GetKeyDown(KeyCode.J) || (!pointerBlocked && Input.GetMouseButtonDown(0)))
            {
                TryTriggerBump();
            }

            if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift) || (!pointerBlocked && Input.GetMouseButtonDown(1)))
            {
                TryTriggerDodge();
            }

            if (Input.GetKeyDown(KeyCode.Space))
            {
                TryTriggerParry();
            }
        }

        public bool TryTriggerBump(Vector2? explicitDir = null)
        {
            if (IsDead || _chainDashActive) return false;

            if (_chainModeActive && CombatClock != null && CombatClock.IsBulletTimeActive)
            {
                if (!_chainStrikeReady)
                {
                    // Strictly 1 strike per dodge: must trigger a Landing Extreme Evasion to unlock the next strike
                    return false;
                }
                UpdateChainCursorHover();
                if (_hoveredChainId == 0)
                {
                    // Empty-ground click inside Bullet-Time targeting does not break the chain
                    return false;
                }
                _chainStrikeReady = false;
                StartCompanionChainDash(_hoveredChainId, _hoveredChainPos);
                return true;
            }

            if (_bumpCooldownTimer > 0f) return false;

            _bumpCooldownTimer = 0.42f;
            _qBounceTimer = QBounceDuration;
            Vector3 swingOrigin = transform.position;
            Vector2 moveInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            Vector2 pushDir = explicitDir.HasValue && explicitDir.Value.sqrMagnitude > 0.01f
                ? explicitDir.Value.normalized
                : (moveInput.sqrMagnitude > 0.01f ? moveInput.normalized : Vector2.zero);

            // Only lunge forward if character is allowed to move (prevents DaiDai inchworm exploit)
            if (Stats.Get(StatType.MoveSpeed) > 0f)
            {
                Vector2 lungeDir = pushDir != Vector2.zero ? pushDir : (_facingDir.sqrMagnitude > 0.01f ? _facingDir.normalized : Vector2.right);
                UpdateFacing(lungeDir.x);
                transform.position = ArenaBounds.ClampPlayable(transform.position + (Vector3)(lungeDir * 0.32f));
            }
            else if (Mathf.Abs(pushDir.x) > 0.05f)
            {
                UpdateFacing(pushDir.x);
            }

            if (_dodgeCounterTimer > 0f)
            {
                bool extreme = _extremeDodgeCounter;
                _dodgeCounterTimer = 0f;
                _extremeDodgeCounter = false;
                ExecuteDodgeCounter(pushDir, extreme);
                return true;
            }

            OnBumpSwing?.Invoke(swingOrigin, pushDir, 2.2f);
            AudioManager.Instance?.Play(SfxKind.Bump, 0.42f);
            return true;
        }

        private Vector3 ResolveCursorWorldPos()
        {
            if (TestCursorWorldPosOverride.HasValue) return TestCursorWorldPosOverride.Value;
            Camera cam = Camera.main;
            if (cam == null) return transform.position + (Vector3)_facingDir;
            Vector3 mp = Input.mousePosition;
            mp.z = Mathf.Abs(cam.transform.position.z);
            Vector3 w = cam.ScreenToWorldPoint(mp);
            w.z = 0f;
            return w;
        }

        private void UpdateChainCursorHover()
        {
            if (TryPickChainCompanion == null)
            {
                _hoveredChainId = 0;
                return;
            }
            Vector3 cursorWorld = ResolveCursorWorldPos();
            if (!TryPickChainCompanion(cursorWorld, 2.25f, _chainedCompanionIds, out _hoveredChainId, out _hoveredChainPos))
            {
                _hoveredChainId = 0;
            }
        }

        private void StartCompanionChainDash(int targetChainId, Vector3 compPos)
        {
            _dodgeDashTimer = 0f;
            _landingDodgeWindowTimer = 0f;
            _invincibleTimer = Mathf.Max(_invincibleTimer, 0.48f);

            Vector2 dir = ((Vector2)(compPos - transform.position));
            Vector2 dashDir = dir.sqrMagnitude > 0.001f ? dir.normalized : _facingDir;
            if (dashDir.sqrMagnitude <= 0.001f) dashDir = Vector2.right;
            UpdateFacing(dashDir.x);

            float dist = dir.magnitude;
            if (dist <= 0.45f)
            {
                transform.position = ArenaBounds.ClampPlayable(compPos);
                CompleteCompanionChainImpact(targetChainId, dashDir);
                return;
            }

            _chainDashActive = true;
            _chainDashTargetId = targetChainId;
            _chainDashDest = ArenaBounds.ClampPlayable(compPos);
            _chainDashDir = dashDir;
            _chainDashTimer = 0f;
            _chainDashSpeed = Mathf.Max(46f, dist / 0.068f);
            _afterimageTimer = 0f;
            VfxManager.Instance?.SpawnDodgeAfterimage(_sr != null ? _sr.sprite : null, transform.position, transform.localScale, IsSpriteFlippedX, new Color(0.32f, 0.96f, 1f, 0.78f), 0.22f);
        }

        private void UpdateCompanionChainDash(float realDt)
        {
            _chainDashTimer += realDt;
            Vector3 nextPos = Vector3.MoveTowards(transform.position, _chainDashDest, _chainDashSpeed * realDt);
            transform.position = ArenaBounds.ClampPlayable(nextPos);
            _afterimageTimer -= realDt;
            if (_afterimageTimer <= 0f)
            {
                _afterimageTimer = 0.015f;
                VfxManager.Instance?.SpawnDodgeAfterimage(_sr != null ? _sr.sprite : null, transform.position, transform.localScale, IsSpriteFlippedX, new Color(0.32f, 0.96f, 1f, 0.72f), 0.20f);
            }

            if ((transform.position - _chainDashDest).sqrMagnitude <= 0.05f || _chainDashTimer >= 0.09f)
            {
                _chainDashActive = false;
                transform.position = _chainDashDest;
                CompleteCompanionChainImpact(_chainDashTargetId, _chainDashDir);
            }
        }

        private void CompleteCompanionChainImpact(int targetChainId, Vector2 impactDir)
        {
            _qBounceTimer = QBounceDuration;
            _chainedCompanionIds.Add(targetChainId);
            BulletTimeChainCount++;
            _hoveredChainId = 0;
            _chainStrikeReady = false;

            LaunchChainedCompanion?.Invoke(targetChainId, impactDir, BulletTimeChainCount);
            TriggerChainTierFeedback(BulletTimeChainCount, transform.position);

            int unchainedLeft = CountUnchainedCompanions != null ? CountUnchainedCompanions(_chainedCompanionIds) : 0;
            if (unchainedLeft > 0)
            {
                // Strictly 1 strike per dodge: unlock landing dodge with generous 0.90s reaction window
                _dodgeCooldownTimer = 0f;
                _landingDodgeWindowTimer = 0.90f;
                CombatClock?.SetBulletTimeWindow(0.90f);
                if (_queuedLandingDodgeTimer > 0f)
                {
                    _queuedLandingDodgeTimer = 0f;
                    TryTriggerDodge();
                }
            }
            else
            {
                _dodgeCooldownTimer = 0f;
                _landingDodgeWindowTimer = 0f;
                _queuedLandingDodgeTimer = 0f;
                // Entire active brigade linked — brief celebration tail before exiting Bullet Time cleanly
                CombatClock?.SetBulletTimeWindow(0.24f);
            }
        }

        private void EndCompanionChainMode()
        {
            _chainModeActive = false;
            _chainStrikeReady = false;
            _chainDashActive = false;
            _hoveredChainId = 0;
            _landingDodgeWindowTimer = 0f;
            _queuedLandingDodgeTimer = 0f;
            _dodgeStartedInLandingWindow = false;
            _chainedCompanionIds.Clear();
            BulletTimeChainCount = 0;
        }

        private void TriggerChainTierFeedback(int chainCount, Vector3 worldPos)
        {
            int tier = BulletTimeChainRules.EvaluateTier(chainCount);
            Color tierColor = tier switch
            {
                1 => new Color(0.24f, 0.94f, 1f, 0.85f),
                2 => new Color(1f, 0.84f, 0.22f, 0.92f),
                3 => new Color(1f, 0.30f, 0.76f, 0.95f),
                4 => new Color(1f, 0.94f, 0.50f, 1f),
                _ => Color.white
            };

            ChainEdgeFlashColor = tierColor;
            ChainEdgeFlashTier = tier;
            ChainEdgeFlashTimer = tier >= 4 ? 0.85f : 0.42f;
            OnChainLinkSucceeded?.Invoke(chainCount, tier, tierColor);
            AudioManager.Instance?.Play(tier >= 4 ? SfxKind.ChainFinisher : SfxKind.Crit, tier >= 4 ? 0.78f : 0.55f);

            if (tier >= 4)
            {
                // Full-screen 9+ Fireworks Finale!
                VfxManager.Instance?.SpawnChainFireworks(worldPos);
                FloatingTextManager.Instance?.SpawnText(worldPos + Vector3.up * 1.15f, $"🎆 满层烟花! x{chainCount}!!", new Color(1f, 0.88f, 0.25f), isBig: true);
                if (_enemyManager != null)
                {
                    float burstDmg = (48f + baseWeaponDamage * 3.8f) * (1f + Stats.Get(StatType.DamagePct));
                    var enemies = _enemyManager.ActiveEnemies;
                    const float radiusSq = 7.5f * 7.5f;
                    for (int i = 0; i < enemies.Count; i++)
                    {
                        EnemyAgent e = enemies[i];
                        if (e.IsDead || e.IsFriendlyKind) continue;
                        if ((e.transform.position - worldPos).sqrMagnitude > radiusSq) continue;
                        var res = DamageCalculator.Resolve(new DamageRequest(burstDmg, 1f, Stats.Get(StatType.CritDamage)));
                        if (!res.WasIgnored)
                        {
                            e.TakeDamage(res.FinalDamage, worldPos);
                            Vector3 kDir = (e.transform.position - worldPos).sqrMagnitude > 0.01f ? (e.transform.position - worldPos).normalized : Vector3.right;
                            e.ApplyKnockback(kDir * 24f, massIgnore: 0.72f, stackCap: 28f);
                        }
                    }
                }
            }
            else
            {
                string label = BulletTimeChainRules.GetTierLabel(chainCount);
                FloatingTextManager.Instance?.SpawnText(worldPos + Vector3.up * 0.95f, $"{label} x{chainCount}", tierColor, isBig: tier >= 2);
            }
        }

        private void ExecuteDodgeCounter(Vector2 preferredDir, bool extreme)
        {
            if (_enemyManager == null) return;
            EnemyAgent target = _enemyManager.FindNearestEnemy(transform.position, 9.0f);
            Vector2 attackDir = target != null
                ? ((Vector2)(target.transform.position - transform.position)).normalized
                : (preferredDir.sqrMagnitude > 0.01f ? preferredDir.normalized : _facingDir);
            if (attackDir.sqrMagnitude <= 0.01f) attackDir = Vector2.right;

            UpdateFacing(attackDir.x);
            _dodgeDashTimer = 0f;
            _invincibleTimer = Mathf.Max(_invincibleTimer, 0.42f);
            // Early dodge counter cancels Bullet Time immediately so grayscale fades cleanly while rushing in
            CombatClock?.EndBulletTime();

            float faceOffset = target != null ? (target.Radius + 0.65f) : 0f;
            Vector3 dest = target != null
                ? ArenaBounds.ClampPlayable(target.transform.position - (Vector3)(attackDir * faceOffset))
                : ArenaBounds.ClampPlayable(transform.position + (Vector3)(attackDir * 2.4f));

            float distToDest = Vector3.Distance(transform.position, dest);
            if (Stats.Get(StatType.MoveSpeed) <= 0f || distToDest <= 0.50f)
            {
                if (Stats.Get(StatType.MoveSpeed) > 0f) transform.position = dest;
                PerformDodgeCounterStrike(attackDir, extreme, target);
                return;
            }

            // High-speed gap-closing dash straight to enemy's face (~0.07s–0.09s) with cyan afterimages
            _counterDashActive = true;
            _counterDashExtreme = extreme;
            _counterDashTarget = target;
            _counterDashDest = dest;
            _counterDashDir = attackDir;
            _counterDashTimer = 0f;
            _counterDashSpeed = Mathf.Max(46f, distToDest / 0.08f);
            _afterimageTimer = 0f;
            VfxManager.Instance?.SpawnDodgeAfterimage(_sr != null ? _sr.sprite : null, transform.position, transform.localScale, IsSpriteFlippedX, new Color(0.28f, 0.96f, 1f, 0.72f), 0.20f);
        }

        private void UpdateDodgeCounterDash(float dt)
        {
            _counterDashTimer += dt;
            if (_counterDashTarget != null && !_counterDashTarget.IsDead)
            {
                Vector2 liveVec = _counterDashTarget.transform.position - transform.position;
                if (liveVec.sqrMagnitude > 0.01f) _counterDashDir = liveVec.normalized;
                _counterDashDest = ArenaBounds.ClampPlayable(_counterDashTarget.transform.position - (Vector3)(_counterDashDir * (_counterDashTarget.Radius + 0.65f)));
            }

            Vector3 nextPos = Vector3.MoveTowards(transform.position, _counterDashDest, _counterDashSpeed * dt);
            transform.position = ArenaBounds.ClampPlayable(nextPos);
            UpdateFacing(_counterDashDir.x);

            _afterimageTimer -= dt;
            if (_afterimageTimer <= 0f)
            {
                _afterimageTimer = 0.016f;
                VfxManager.Instance?.SpawnDodgeAfterimage(_sr != null ? _sr.sprite : null, transform.position, transform.localScale, IsSpriteFlippedX, new Color(0.28f, 0.96f, 1f, 0.70f), 0.20f);
            }

            if ((transform.position - _counterDashDest).sqrMagnitude <= 0.04f || _counterDashTimer >= 0.11f)
            {
                _counterDashActive = false;
                transform.position = _counterDashDest;
                PerformDodgeCounterStrike(_counterDashDir, _counterDashExtreme, _counterDashTarget);
            }
        }

        private void PerformDodgeCounterStrike(Vector2 attackDir, bool extreme, EnemyAgent target)
        {
            if (_enemyManager == null) return;
            _qBounceTimer = QBounceDuration;
            Vector3 cleaveCenter = target != null && !target.IsDead
                ? Vector3.Lerp(transform.position, target.transform.position, 0.65f)
                : transform.position + (Vector3)(attackDir * 0.95f);
            VfxManager.Instance?.SpawnDodgeCounterVfx(cleaveCenter, attackDir, extreme);
            CombatClock?.TriggerHitstop(extreme ? 0.055f : 0.03f);
            if (_camFollow == null && Camera.main != null) _camFollow = Camera.main.GetComponent<CameraFollow2D>();
            _camFollow?.TriggerDirectionKick(attackDir, extreme ? 0.30f : 0.18f);
            OnScreenFlashRequested?.Invoke(extreme ? new Color(0.32f, 0.96f, 1f, 0.24f) : new Color(0.75f, 0.96f, 1f, 0.14f), 0.09f);
            AudioManager.Instance?.Play(extreme ? SfxKind.ChainFinisher : SfxKind.Crit, 0.62f);

            float raw = (extreme ? 28f : 16f) + baseWeaponDamage * (extreme ? 2.6f : 1.6f) * (1f + Stats.Get(StatType.DamagePct));
            float critRate = extreme ? 1.0f : Mathf.Max(0.45f, Stats.Get(StatType.CritRate));
            float critDmg = Stats.Get(StatType.CritDamage);
            var enemies = _enemyManager.ActiveEnemies;
            const float cleaveRadiusSq = 2.9f * 2.9f;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyAgent e = enemies[i];
                if (e.IsDead || e.IsFriendlyKind) continue;
                if ((e.transform.position - cleaveCenter).sqrMagnitude > cleaveRadiusSq) continue;

                var res = DamageCalculator.Resolve(new DamageRequest(raw, critRate, critDmg));
                if (!res.WasIgnored)
                {
                    e.TakeDamage(res.FinalDamage, transform.position);
                    if (e.Daze.HasDazeBar) _enemyManager.ApplyDaze(e, extreme ? 28f : 16f);
                    Vector3 knockDir = (e.transform.position - transform.position).sqrMagnitude > 0.01f
                        ? (e.transform.position - transform.position).normalized
                        : (Vector3)attackDir;
                    e.ApplyKnockback(knockDir * (extreme ? 14.5f : 9.5f), massIgnore: extreme ? 0.35f : 0.15f, stackCap: 18f);
                    FloatingTextManager.Instance?.SpawnText(
                        e.transform.position + Vector3.up * 0.45f,
                        $"{res.FinalDamage}!",
                        extreme ? new Color(0.38f, 0.96f, 1f) : new Color(1f, 0.90f, 0.35f),
                        isBig: true);
                }
            }

            if (_projectileManager != null)
            {
                int fanCount = extreme ? 3 : 1;
                for (int k = 0; k < fanCount; k++)
                {
                    float offsetDeg = fanCount > 1 ? (k - 1) * 12f : 0f;
                    Vector2 waveDir = Quaternion.Euler(0f, 0f, offsetDeg) * attackDir;
                    _projectileManager.SpawnProjectile(transform.position, waveDir, raw * 0.45f, critRate, critDmg, pierce: 3, speed: 15f);
                }
            }

            FloatingTextManager.Instance?.SpawnText(
                transform.position + Vector3.up * 0.95f,
                extreme ? "⚡ 极限闪避反击!" : "闪避反击!",
                extreme ? new Color(0.35f, 0.96f, 1f) : new Color(1f, 0.90f, 0.40f),
                isBig: true);

            // Pure Lone-Wolf (0 companions): track consecutive Dodge Counter chain count & tiered edge/firework rewards
            if (HasChainableCompanions == null || !HasChainableCompanions())
            {
                BulletTimeChainCount++;
                _soloChainKeepTimer = 4.8f;
                TriggerChainTierFeedback(BulletTimeChainCount, transform.position);
            }
        }

        public bool TryTriggerDodge(Vector2? explicitDir = null)
        {
            if (IsDead || _dodgeCooldownTimer > 0f) return false;

            bool duringLandingWindow = _landingDodgeWindowTimer > 0f && _chainModeActive && CombatClock != null && CombatClock.IsBulletTimeActive;
            _landingDodgeWindowTimer = 0f;
            _queuedLandingDodgeTimer = 0f;

            float cdr = 1f - CurrentLoneWolfBonus.ActionCooldownReduction;
            _dodgeCooldownTimer = 1.10f * Mathf.Clamp(cdr, 0.4f, 1f);
            _dodgeActiveTimer = 0.28f;
            _dodgeStartedInLandingWindow = duringLandingWindow;
            _dodgeEvasionTriggeredThisDash = false;
            _invincibleTimer = Mathf.Max(_invincibleTimer, 0.34f);
            _lastFeedbackWasDodge = true;
            _hurtFeedbackTimer = Mathf.Max(_hurtFeedbackTimer, 0.20f);

            Vector2 dashDir = Vector2.zero;
            if (explicitDir.HasValue && explicitDir.Value.sqrMagnitude > 0.01f)
            {
                dashDir = explicitDir.Value.normalized;
            }
            else if (TestCursorWorldPosOverride.HasValue || Camera.main != null)
            {
                Vector2 toCursor = (Vector2)(ResolveCursorWorldPos() - transform.position);
                if (toCursor.sqrMagnitude > 0.02f)
                {
                    dashDir = toCursor.normalized;
                }
            }

            if (dashDir.sqrMagnitude <= 0.01f)
            {
                Vector2 moveInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
                dashDir = moveInput.sqrMagnitude > 0.01f ? moveInput.normalized : _facingDir;
            }
            if (dashDir.sqrMagnitude <= 0.01f) dashDir = Vector2.right;

            UpdateFacing(dashDir.x);
            if (Stats.Get(StatType.MoveSpeed) > 0f)
            {
                _dodgeDashDir = dashDir;
                _dodgeDashTimer = 0.14f;
                _afterimageTimer = 0f;
            }

            VfxManager.Instance?.SpawnDodgeAfterimage(_sr != null ? _sr.sprite : null, transform.position, transform.localScale, IsSpriteFlippedX, new Color(0.28f, 0.92f, 1f, 0.65f), 0.28f);
            VfxManager.Instance?.SpawnBurst(transform.position, new Color(0.35f, 0.92f, 1f), 7);
            AudioManager.Instance?.Play(SfxKind.DodgeWhoosh, 0.40f);

            if (duringLandingWindow)
            {
                // Hold Bullet Time across the full 0.28s active dodge window so late-frame grazes are never cut off
                CombatClock?.EnsureBulletTimeAtLeast(0.30f);
            }

            if (_enemyManager != null && _enemyManager.TryConsumeExtremeEvasionThreat(transform.position))
            {
                ActivateExtremeEvasionSuccess(duringLandingWindow);
            }
            return true;
        }

        private bool ActivateExtremeEvasionSuccess(bool landingExtend = false)
        {
            if (_dodgeEvasionTriggeredThisDash || CombatClock == null) return false;
            float btDuration = 1.85f + (Resonia != null ? Resonia.TotalBulletTimeBonus : 0f);

            if (landingExtend && _chainModeActive && CombatClock.IsBulletTimeActive)
            {
                _dodgeEvasionTriggeredThisDash = true;
                _dodgeStartedInLandingWindow = false;
                // Landing dodge evaded another un-evaded threat -> unlock next strike & extend Bullet-Time chain!
                _chainStrikeReady = true;
                CombatClock.ExtendBulletTime(1.45f, maxRemaining: 2.25f);
                _invincibleTimer = Mathf.Max(_invincibleTimer, 0.45f);
                VfxManager.Instance?.SpawnExtremeEvasionVfx(transform.position);
                FloatingTextManager.Instance?.SpawnText(transform.position + Vector3.up * 0.85f, "⚡ 落点极闪续链!", new Color(0.35f, 0.96f, 1f), isBig: true);
                AudioManager.Instance?.Play(SfxKind.ExtremeEvasion, 0.65f);
                return true;
            }

            // Slow down player & companions (0.25x) along with enemies (0.08x) so Bullet-Time targeting/dodge reads cleanly
            if (!CombatClock.TryTriggerBulletTime(duration: btDuration, enemyScale: 0.08f, cooldown: 1.45f, playerScale: 0.25f)) return false;

            _dodgeEvasionTriggeredThisDash = true;
            _dodgeStartedInLandingWindow = false;
            if (HasChainableCompanions != null && HasChainableCompanions())
            {
                // Companion-centric Chain Attack mode (strictly 1 strike per dodge)
                _chainModeActive = true;
                _chainStrikeReady = true;
                BulletTimeChainCount = 0;
                _chainedCompanionIds.Clear();
                _hoveredChainId = 0;
                _landingDodgeWindowTimer = 0f;
                _dodgeCounterTimer = 0f;
                _extremeDodgeCounter = false;
            }
            else
            {
                // 0-companion Lone-Wolf mode retains Face-Rush Dodge Counter
                _chainModeActive = false;
                _chainStrikeReady = false;
                _dodgeCounterTimer = btDuration;
                _extremeDodgeCounter = true;
            }

            VfxManager.Instance?.SpawnExtremeEvasionVfx(transform.position);
            OnScreenFlashRequested?.Invoke(new Color(0.24f, 0.95f, 1f, 0.24f), 0.12f);
            FloatingTextManager.Instance?.SpawnText(transform.position + Vector3.up * 0.85f, "⚡ 极限闪避!", new Color(0.35f, 0.95f, 1f), isBig: true);
            AudioManager.Instance?.Play(SfxKind.ExtremeEvasion, 0.65f);
            OnExtremeEvasionTriggered?.Invoke(transform.position);
            return true;
        }

        public bool TryTriggerParry()
        {
            if (IsDead || _parryCooldownTimer > 0f) return false;

            float cdr = 1f - CurrentLoneWolfBonus.ActionCooldownReduction;
            _parryCooldownTimer = 0.80f * Mathf.Clamp(cdr, 0.4f, 1f);
            _parryActiveTimer = 0.28f;
            _invincibleTimer = Mathf.Max(_invincibleTimer, 0.20f);
            _qBounceTimer = QBounceDuration * 0.7f;
            VfxManager.Instance?.SpawnBurst(transform.position, new Color(1f, 0.88f, 0.25f), 5);

            if (TryConsumeActiveParryWindow())
            {
                _parryActiveTimer = 0f;
            }
            return true;
        }

        private bool TryConsumeActiveParryWindow()
        {
            if (_enemyManager == null || _parrySeqStage != ParrySeqStage.None) return false;
            EnemyAgent parried = _enemyManager.FindNearestYellowParryTarget(transform.position, 6.5f);
            if (parried == null) return false;

            float dazeAmount = (parried.IsBoss ? 48f : 65f) * (1f + Stats.GetByKey("daze_efficiency"));
            Vector3 toTarget = parried.transform.position - transform.position;
            Vector3 pushDir = toTarget.sqrMagnitude > 0.01f ? toTarget.normalized : (Vector3)_facingDir;

            // Player enters invincibility, slows time for player & companions (0.40x), and leads the parry clash directly
            _invincibleTimer = Mathf.Max(_invincibleTimer, 1.20f);
            parried.BeginParryStagger(1.80f);
            _enemyManager.ApplyDaze(parried, Mathf.Max(4f, dazeAmount * 0.25f));

            CombatClock?.TriggerHitstop(0.025f);
            CombatClock?.StartParrySlow(duration: 1.20f, enemyScale: 0.14f, playerScale: 0.55f);
            OnScreenFlashRequested?.Invoke(new Color(1f, 0.92f, 0.45f, 0.24f), 0.08f);
            AudioManager.Instance?.Play(SfxKind.ParryClash, 0.45f);
            UpdateFacing(pushDir.x);

            // Up to 2 nearest companions assist from their existing positions and arrive simultaneously
            OnParrySuccess?.Invoke(parried);

            _parrySeqStage = ParrySeqStage.RamTarget;
            _parrySeqTarget = parried;
            _parryPushDir = pushDir;
            _parryStartPos = transform.position;
            _parryImpactPos = ArenaBounds.ClampPlayable(parried.transform.position - pushDir * (parried.Radius + 0.72f));
            _parrySeqTimer = 0f;
            _parryTotalDaze = dazeAmount;
            return true;
        }

        private void UpdateParrySequence(float dt)
        {
            if (_parrySeqTarget == null || _parrySeqTarget.IsDead)
            {
                _parrySeqStage = ParrySeqStage.None;
                CombatClock?.EndParrySlow();
                return;
            }

            _parrySeqTimer += dt;
            Vector3 toTarget = _parrySeqTarget.transform.position - transform.position;
            Vector3 targetDir = toTarget.sqrMagnitude > 0.01f ? toTarget.normalized : _parryPushDir;

            float progress = Mathf.Clamp01(_parrySeqTimer / ParrySyncDuration);
            _parryImpactPos = ArenaBounds.ClampPlayable(_parrySeqTarget.transform.position - _parryPushDir * (_parrySeqTarget.Radius + 0.72f));
            transform.position = ArenaBounds.ClampPlayable(Vector3.Lerp(_parryStartPos, _parryImpactPos, progress));
            _afterimageTimer -= dt;
            if (_afterimageTimer <= 0f)
            {
                _afterimageTimer = 0.022f;
                VfxManager.Instance?.SpawnDodgeAfterimage(_sr != null ? _sr.sprite : null, transform.position, transform.localScale, IsSpriteFlippedX, new Color(1f, 0.90f, 0.38f, 0.68f), 0.20f);
            }

            if (_parrySeqTimer >= ParrySyncDuration)
            {
                _qBounceTimer = QBounceDuration;
                Vector3 bouncePos = ArenaBounds.ClampPlayable(_parrySeqTarget.transform.position - targetDir * (_parrySeqTarget.Radius + 0.78f));
                transform.position = bouncePos;
                CompleteParryCollision(targetDir, Vector3.Lerp(bouncePos, _parrySeqTarget.transform.position, 0.55f));
            }
        }

        private void CompleteParryCollision(Vector3 pushDir, Vector3 clashPos)
        {
            EnemyAgent parried = _parrySeqTarget;
            _parrySeqStage = ParrySeqStage.None;
            _parrySeqTarget = null;

            // Slow-motion finishes ONLY when the collision actually lands!
            CombatClock?.EndParrySlow();
            if (parried == null || parried.IsDead) return;

            CombatClock?.TriggerHitstop(0.055f);
            VfxManager.Instance?.SpawnParryClash(clashPos);
            OnScreenFlashRequested?.Invoke(new Color(1f, 0.90f, 0.42f, 0.26f), 0.09f);
            FloatingTextManager.Instance?.SpawnText(clashPos + Vector3.up * 0.85f, "✦ 支援弹反!", new Color(1f, 0.88f, 0.22f), isBig: true);
            AudioManager.Instance?.Play(SfxKind.ParryClash, 0.72f);

            if (_camFollow == null && Camera.main != null) _camFollow = Camera.main.GetComponent<CameraFollow2D>();
            _camFollow?.TriggerDirectionKick(pushDir, 0.38f);
            _camFollow?.TriggerShake(0.11f, 0.10f);

            // Monster visible reaction: heavy poise-break knockback + remaining Daze
            _enemyManager?.InterruptEnemyFromParry(parried, _parryTotalDaze * 0.75f);
            parried.ApplyKnockback(pushDir * (parried.IsBoss ? 28f : 24f), massIgnore: 0.80f, stackCap: 32f);

            if (CurrentLoneWolfBonus.IsPureSolo)
            {
                float soloDmg = (18f + baseWeaponDamage * 2.2f) * (1f + Stats.Get(StatType.DamagePct));
                var res = DamageCalculator.Resolve(new DamageRequest(soloDmg, Stats.Get(StatType.CritRate) + 0.35f, Stats.Get(StatType.CritDamage)));
                if (!res.WasIgnored)
                {
                    parried.TakeDamage(res.FinalDamage, transform.position);
                    FloatingTextManager.Instance?.SpawnText(parried.transform.position, $"{res.FinalDamage}!", new Color(1f, 0.86f, 0.24f), isBig: true);
                }
                if (_soloParryHealCooldown <= 0f)
                {
                    _soloParryHealCooldown = 5.0f;
                    Heal(1);
                }
            }
        }

        public void ExecuteSoloChainSkill(int optionIndex, EnemyAgent target)
        {
            if (target == null || target.IsDead) return;
            Vector3 center = target.transform.position;
            float dmg = (28f + baseWeaponDamage * 3.0f) * (1f + Stats.Get(StatType.DamagePct));
            var res = DamageCalculator.Resolve(new DamageRequest(dmg, Mathf.Max(0.45f, Stats.Get(StatType.CritRate)), Stats.Get(StatType.CritDamage)));

            if (_camFollow == null && Camera.main != null) _camFollow = Camera.main.GetComponent<CameraFollow2D>();
            _camFollow?.TriggerFocusCloseUp(center, -1.40f, 0.54f);
            _camFollow?.TriggerShake(0.10f, 0.10f);
            OnScreenFlashRequested?.Invoke(new Color(1f, 0.86f, 0.32f, 0.24f), 0.12f);

            if (optionIndex == 0)
            {
                Vector3 dir = (center - transform.position).sqrMagnitude > 0.04f ? (center - transform.position).normalized : (Vector3)_facingDir;
                VfxManager.Instance?.SpawnDodgeAfterimage(_sr != null ? _sr.sprite : null, transform.position, transform.localScale, IsSpriteFlippedX, new Color(1f, 0.84f, 0.25f, 0.72f), 0.28f);
                if (Stats.Get(StatType.MoveSpeed) > 0f)
                {
                    transform.position = ArenaBounds.ClampPlayable(center - dir * 1.0f);
                    UpdateFacing(dir.x);
                }
                VfxManager.Instance?.SpawnChainSlashExplosion(center, new Color(1f, 0.86f, 0.24f), Color.white);
                FloatingTextManager.Instance?.SpawnText(transform.position + Vector3.up * 0.9f, "孤狼 · 破军斩!", new Color(1f, 0.86f, 0.25f), isBig: true);
            }
            else if (_projectileManager != null)
            {
                for (int k = -2; k <= 2; k++)
                {
                    Vector2 fanDir = Quaternion.Euler(0f, 0f, k * 14f) * (Vector2)(center - transform.position).normalized;
                    _projectileManager.SpawnProjectile(transform.position, fanDir, dmg * 0.45f, 0.5f, Stats.Get(StatType.CritDamage), pierce: 3, speed: 15f);
                }
                VfxManager.Instance?.SpawnChainSlashExplosion(center, new Color(0.35f, 0.94f, 1f), new Color(1f, 0.88f, 0.30f));
                FloatingTextManager.Instance?.SpawnText(transform.position + Vector3.up * 0.9f, "孤狼 · 裂空炮!", new Color(0.45f, 0.95f, 1f), isBig: true);
            }

            if (!res.WasIgnored)
            {
                target.TakeDamage(res.FinalDamage, transform.position);
                FloatingTextManager.Instance?.SpawnText(center + Vector3.up * 0.4f, $"{res.FinalDamage}!", new Color(1f, 0.85f, 0.2f), isBig: true);
            }
            AudioManager.Instance?.Play(SfxKind.ChainFinisher, 0.68f);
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
            UpdateQBounce(dt);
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

        public void UpdateFacing(float dirX)
        {
            if (Mathf.Abs(dirX) <= 0.05f) return;
            bool nextRight = dirX > 0f;
            if (nextRight != _facingRight)
            {
                _facingRight = nextRight;
                _turnSquashTimer = 0.12f;
            }
            if (_sr != null)
            {
                // Left-facing art assets require flipX=true when facing right
                _sr.flipX = _facingRight ? _spriteFacesLeft : !_spriteFacesLeft;
            }
        }

        private void HandleMovement(float dt, bool allowShopFallbackSpeed = false)
        {
            float x = Input.GetAxisRaw("Horizontal");
            float y = Input.GetAxisRaw("Vertical");
            TickMovementStep(new Vector2(x, y), dt, allowShopFallbackSpeed);
        }

        public void TickMovementStep(Vector2 rawInput, float dt, bool allowShopFallbackSpeed = false)
        {
            float moveSpeed = Stats.Get(StatType.MoveSpeed);
            if (allowShopFallbackSpeed)
            {
                // Immobile characters (e.g. DaiDai) still move freely inside the Shop stage to avoid soft-lock
                moveSpeed = Mathf.Max(5.5f, moveSpeed);
            }

            Vector2 dir = rawInput;
            if (dir.sqrMagnitude > 1f) dir.Normalize();

            if (_turnSquashTimer > 0f) _turnSquashTimer = Mathf.Max(0f, _turnSquashTimer - dt);

            if (dir.sqrMagnitude > 0.01f)
            {
                _facingDir = dir.normalized;
                UpdateFacing(dir.x);
            }

            if (moveSpeed <= 0f)
            {
                // Stationary heroes (e.g. DaiDai) still pivot, lean playfully on input, and idle-breathe
                _moveVelocity = Vector2.zero;
                _idlePhase += dt * 3.4f;
                float wiggle = dir.sqrMagnitude > 0.01f ? Mathf.Sin(Time.time * 16f) * 5.5f : 0f;
                _locomotionRotZ = Mathf.Lerp(_locomotionRotZ, wiggle - dir.x * 5f, 1f - Mathf.Exp(-16f * dt));
                float breath = Mathf.Sin(_idlePhase) * 0.03f;
                float sx = 1f - breath * 0.65f;
                float sy = 1f + breath;
                if (dir.sqrMagnitude > 0.01f)
                {
                    float squish = Mathf.Abs(Mathf.Sin(Time.time * 12f)) * 0.04f;
                    sx += squish;
                    sy -= squish * 0.8f;
                }
                _locomotionScale = new Vector3(sx, sy, 1f);
                transform.localRotation = Quaternion.Euler(0f, 0f, _locomotionRotZ);
                if (_qBounceTimer <= 0f && _hurtFeedbackTimer <= 0f) transform.localScale = _locomotionScale;
                return;
            }

            Vector2 targetVel = dir * moveSpeed;
            float accel = dir.sqrMagnitude > 0.01f ? 18f : 22f;
            _moveVelocity = Vector2.Lerp(_moveVelocity, targetVel, 1f - Mathf.Exp(-accel * dt));
            if (dir.sqrMagnitude <= 0.01f && _moveVelocity.sqrMagnitude < 0.0025f)
            {
                _moveVelocity = Vector2.zero;
            }

            Vector3 pos = transform.position + (Vector3)(_moveVelocity * dt);
            transform.position = ArenaBounds.ClampPlayable(pos);

            float speedRatio = Mathf.Clamp01(_moveVelocity.magnitude / Mathf.Max(0.1f, moveSpeed));
            float targetScaleX = 1f;
            float targetScaleY = 1f;
            float targetRotZ = 0f;

            if (speedRatio > 0.08f)
            {
                float prevPhase = _walkPhase;
                _walkPhase += dt * (7.5f + 6.5f * speedRatio);
                if (speedRatio > 0.45f && Mathf.FloorToInt(prevPhase / Mathf.PI) != Mathf.FloorToInt(_walkPhase / Mathf.PI))
                {
                    VfxManager.Instance?.SpawnFootstepDust(transform.position, _moveVelocity);
                }

                float hop = Mathf.Abs(Mathf.Sin(_walkPhase));
                targetScaleX = 1f - 0.06f * hop * speedRatio;
                targetScaleY = 1f + 0.09f * hop * speedRatio;
                targetRotZ = (-_moveVelocity.x / Mathf.Max(0.1f, moveSpeed)) * 7.5f + Mathf.Sin(_walkPhase) * 4.5f * speedRatio;
            }
            else
            {
                _idlePhase += dt * 3.2f;
                float breath = Mathf.Sin(_idlePhase) * 0.03f;
                targetScaleX = 1f - breath * 0.65f;
                targetScaleY = 1f + breath;
            }

            if (_turnSquashTimer > 0f)
            {
                float turnT = Mathf.Sin((_turnSquashTimer / 0.12f) * Mathf.PI);
                targetScaleX *= 1f - 0.14f * turnT;
                targetScaleY *= 1f + 0.10f * turnT;
            }

            _locomotionRotZ = Mathf.Lerp(_locomotionRotZ, targetRotZ, 1f - Mathf.Exp(-18f * dt));
            _locomotionScale = new Vector3(targetScaleX, targetScaleY, 1f);
            transform.localRotation = Quaternion.Euler(0f, 0f, _locomotionRotZ);
            if (_qBounceTimer <= 0f && _hurtFeedbackTimer <= 0f)
            {
                transform.localScale = _locomotionScale;
            }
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
            if (_moveVelocity.sqrMagnitude < 0.04f && Mathf.Abs(baseDir.x) > 0.08f)
            {
                UpdateFacing(baseDir.x);
            }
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
            if (IsDead) return;
            if (_dodgeActiveTimer > 0f && !_dodgeEvasionTriggeredThisDash)
            {
                ActivateExtremeEvasionSuccess(_dodgeStartedInLandingWindow);
            }
            if (GodMode) return;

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
            if (!_chainModeActive)
            {
                BulletTimeChainCount = 0;
                _soloChainKeepTimer = 0f;
            }
            CurrentHP = Mathf.Max(0, CurrentHP - result.FinalDamage);
            _hurtFeedbackTimer = 0.22f;
            SetFlash(1f);
            transform.localScale = new Vector3(1.28f, 0.78f, 1f);
            if (_camFollow == null && Camera.main != null) _camFollow = Camera.main.GetComponent<CameraFollow2D>();
            _camFollow?.TriggerShake(0.08f, 0.09f);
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
