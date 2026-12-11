using System;
using BizarreBrigade.Core;
using UnityEngine;
using Random = UnityEngine.Random;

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

        public EnemyArchetype Archetype { get; private set; } = EnemyArchetype.Slime;
        public int RewardScore { get; private set; } = 100;
        public int BountyDiamonds { get; private set; }
        public float FrontDamageReduction { get; private set; }
        public float AttackCooldown { get; private set; } = 2.0f;
        public float ProjectileSpeed { get; private set; } = 6.0f;
        public float WeightMass { get; private set; } = 1.0f;
        public UnitPersonality Personality { get; private set; } = UnitPersonality.Steady;
        public PersonalityProfile Profile { get; private set; }
        public bool IsFriendlyKind => Personality == UnitPersonality.KindHearted;
        public bool IsTrainingDummy { get; private set; }
        public bool ImmortalInTraining { get; set; }
        public bool IsTrainingSparringBot { get; set; }
        public float FriendlyAttackTimer { get; set; }
        public static event Action<EnemyAgent, int> OnAnyEnemyTookDamage;
        public static event Action<EnemyAgent, AnomalyProcResult> OnAnyDisorderTriggered;
        public DazeState Daze { get; } = new DazeState();
        public AnomalyState Anomaly { get; } = new AnomalyState();
        private TelegraphWarningKind _warningKind;
        public TelegraphWarningKind WarningKind
        {
            get => _warningKind;
            set
            {
                if (_warningKind != value)
                {
                    RedTelegraphEvaded = false;
                }
                _warningKind = value;
            }
        }
        public bool RedTelegraphEvaded { get; set; }
        public float ContactEvadeCooldown { get; set; }
        public float FlashTelegraphTimer { get; set; }
        public Vector3 FacingDirection { get; set; } = Vector3.right;
        public float BehaviorTimer { get; set; }
        public float TelegraphTimer { get; set; }
        public float ActionTimer { get; set; }
        public float RecoverTimer { get; set; }
        public float AnimPhase { get; set; }
        public float NoiseSeed { get; set; }
        public int StrafeSign { get; set; } = 1;
        public int AttackStep { get; set; }
        public Vector3 LockedActionDir { get; set; }
        public bool DidExplode { get; set; }

        private SpriteRenderer _sr;
        private MaterialPropertyBlock _mpb;
        private LineRenderer _telegraphLine;
        private LineRenderer _telegraphLineB;
        private float _flashTimer;
        private float _slowTimer;
        private float _glowPhase;
        private Vector3 _baseScale = Vector3.one;
        public Vector3 BaseScale => _baseScale;
        public Vector3 KnockbackVelocity { get; set; }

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

        public void ResetState(
            int maxHp,
            float moveSpeed,
            float contactDamage,
            bool isBoss = false,
            string bossName = null,
            bool carriesDiamond = false,
            EnemyArchetype archetype = EnemyArchetype.Slime,
            PixelSpriteKind spriteKind = PixelSpriteKind.EnemySlime,
            float radius = 0.45f,
            float scale = 1f,
            int rewardScore = 100,
            int bountyDiamonds = 0,
            float frontDamageReduction = 0f,
            float attackCooldown = 2.0f,
            float projectileSpeed = 6.0f,
            UnitPersonality personality = UnitPersonality.Steady,
            bool isTrainingDummy = false)
        {
            Personality = personality;
            IsTrainingDummy = isTrainingDummy;
            ImmortalInTraining = false;
            IsTrainingSparringBot = false;
            Profile = UnitPersonalitySystem.GetProfile(personality);
            float microScale = isBoss ? 1f : Random.Range(0.94f, 1.07f);
            float microSpeed = isBoss ? 1f : Random.Range(0.93f, 1.08f);

            MaxHP = maxHp;
            CurrentHP = maxHp;
            MoveSpeed = moveSpeed * Profile.SpeedMultiplier * microSpeed;
            ContactDamage = contactDamage * Profile.DamageMultiplier;
            IsBoss = isBoss;
            BossName = bossName;
            CarriesDiamond = carriesDiamond;
            Archetype = isBoss ? EnemyArchetype.Boss : archetype;
            WeightMass = Archetype switch
            {
                EnemyArchetype.Boss => 4.6f,
                EnemyArchetype.ShieldElite => 2.4f,
                EnemyArchetype.Charger => 1.45f,
                _ => 1.0f
            };
            RewardScore = rewardScore;
            BountyDiamonds = bountyDiamonds;
            FrontDamageReduction = frontDamageReduction;
            AttackCooldown = (attackCooldown > 0.05f ? attackCooldown : 2.0f) * Profile.CooldownMultiplier;
            ProjectileSpeed = projectileSpeed > 0.1f ? projectileSpeed : 6.0f;
            Radius = isBoss ? 1.05f : radius;
            ShootTimer = isBoss ? 2.0f : AttackCooldown * 0.6f;
            FriendlyAttackTimer = 0.2f;
            WarningKind = TelegraphWarningKind.None;
            RedTelegraphEvaded = false;
            ContactEvadeCooldown = 0f;
            FlashTelegraphTimer = 0f;
            float maxDaze = isTrainingDummy
                ? 120f
                : (isBoss
                    ? Mathf.Max(120f, 100f + maxHp * 0.08f)
                    : (Archetype == EnemyArchetype.ShieldElite ? Mathf.Max(70f, 55f + maxHp * 0.12f) : 0f));
            Daze.Reset(maxDaze);
            float anomThreshold = isBoss ? Mathf.Max(140f, 90f + maxHp * 0.12f) : (Archetype == EnemyArchetype.ShieldElite ? 115f : 72f);
            Anomaly.Reset(anomThreshold, wave: 1);
            BehaviorTimer = Random.Range(0.45f, 1.35f);
            TelegraphTimer = 0f;
            ActionTimer = 0f;
            RecoverTimer = 0f;
            AnimPhase = Random.Range(0f, 6.28f);
            NoiseSeed = Random.Range(0f, 100f);
            StrafeSign = Random.value > 0.5f ? 1 : -1;
            AttackStep = 0;
            LockedActionDir = Vector3.right;
            FacingDirection = Vector3.left;
            DidExplode = false;
            KnockbackVelocity = Vector3.zero;

            float finalScale = (isBoss ? 1.9f : scale) * Profile.SizeMultiplier * microScale;
            _baseScale = Vector3.one * finalScale;
            transform.localScale = _baseScale;
            if (_sr != null)
            {
                PixelSpriteKind finalKind = isBoss ? PixelSpriteKind.EnemyBoss : spriteKind;
                _sr.sprite = RuntimeSpriteFactory.GetPixelSprite(finalKind);
                _sr.color = Profile.TintColor;
                _sr.flipX = false;
            }
            var auraTransform = transform.Find("AllyAura");
            if (IsFriendlyKind)
            {
                float auraWidth = isBoss ? 1.55f : 1.05f;
                float auraOffsetY = isBoss ? -0.45f : -0.32f;
                Color kindColor = new Color(1.0f, 0.56f, 0.84f, 0.86f);
                if (auraTransform == null)
                {
                    VfxManager.Instance?.AttachAllyAura(transform, kindColor, auraWidth, auraOffsetY, showPlayerMarker: false);
                    auraTransform = transform.Find("AllyAura");
                }
                if (auraTransform != null)
                {
                    auraTransform.gameObject.SetActive(true);
                    auraTransform.localPosition = new Vector3(0f, auraOffsetY, 0f);
                    auraTransform.localScale = new Vector3(auraWidth, auraWidth * 0.46f, 1f);
                    var auraSr = auraTransform.GetComponent<SpriteRenderer>();
                    if (auraSr != null) auraSr.color = kindColor;
                }
            }
            else if (auraTransform != null)
            {
                auraTransform.gameObject.SetActive(false);
            }
            IsDead = false;
            _flashTimer = 0f;
            _slowTimer = 0f;
            _glowPhase = 0f;
            SetFlash(0f);
            HideTelegraph();
        }

        public void ShowTelegraphX(Vector3 center, float halfSize, Color color, float width = 0.16f)
        {
            EnsureTelegraphLines();
            _telegraphLine.enabled = true;
            _telegraphLine.loop = false;
            _telegraphLine.positionCount = 2;
            _telegraphLine.startWidth = width;
            _telegraphLine.endWidth = width;
            _telegraphLine.startColor = color;
            _telegraphLine.endColor = color;
            _telegraphLine.SetPosition(0, center + new Vector3(-halfSize, -halfSize, 0f));
            _telegraphLine.SetPosition(1, center + new Vector3(halfSize, halfSize, 0f));

            _telegraphLineB.enabled = true;
            _telegraphLineB.loop = false;
            _telegraphLineB.positionCount = 2;
            _telegraphLineB.startWidth = width;
            _telegraphLineB.endWidth = width;
            _telegraphLineB.startColor = color;
            _telegraphLineB.endColor = color;
            _telegraphLineB.SetPosition(0, center + new Vector3(-halfSize, halfSize, 0f));
            _telegraphLineB.SetPosition(1, center + new Vector3(halfSize, -halfSize, 0f));
        }

        public void ShowTelegraphLine(Vector3 start, Vector3 end, Color color, float width = 0.14f)
        {
            EnsureTelegraphLines();
            if (_telegraphLineB != null) _telegraphLineB.enabled = false;
            _telegraphLine.enabled = true;
            _telegraphLine.loop = false;
            _telegraphLine.positionCount = 2;
            _telegraphLine.startWidth = width;
            _telegraphLine.endWidth = width * 0.5f;
            _telegraphLine.startColor = color;
            _telegraphLine.endColor = color;
            _telegraphLine.SetPosition(0, start);
            _telegraphLine.SetPosition(1, end);
        }

        public void ShowTelegraphCircle(Vector3 center, float circleRadius, Color color, float width = 0.10f)
        {
            EnsureTelegraphLines();
            if (_telegraphLineB != null) _telegraphLineB.enabled = false;
            const int segments = 24;
            _telegraphLine.enabled = true;
            _telegraphLine.loop = true;
            _telegraphLine.positionCount = segments;
            _telegraphLine.startWidth = width;
            _telegraphLine.endWidth = width;
            _telegraphLine.startColor = color;
            _telegraphLine.endColor = color;
            for (int i = 0; i < segments; i++)
            {
                float rad = (360f / segments) * i * Mathf.Deg2Rad;
                _telegraphLine.SetPosition(i, center + new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * circleRadius);
            }
        }

        public void HideTelegraph()
        {
            if (_telegraphLine != null) _telegraphLine.enabled = false;
            if (_telegraphLineB != null) _telegraphLineB.enabled = false;
        }

        private void EnsureTelegraphLines()
        {
            if (_telegraphLine == null)
            {
                var go = new GameObject("TelegraphLine");
                go.transform.SetParent(transform);
                go.transform.localPosition = Vector3.zero;
                _telegraphLine = go.AddComponent<LineRenderer>();
                _telegraphLine.useWorldSpace = true;
                _telegraphLine.sortingOrder = 10;
                _telegraphLine.material = new Material(Shader.Find("Sprites/Default"));
            }
            if (_telegraphLineB == null)
            {
                var goB = new GameObject("TelegraphLineB");
                goB.transform.SetParent(transform);
                goB.transform.localPosition = Vector3.zero;
                _telegraphLineB = goB.AddComponent<LineRenderer>();
                _telegraphLineB.useWorldSpace = true;
                _telegraphLineB.sortingOrder = 10;
                _telegraphLineB.material = new Material(Shader.Find("Sprites/Default"));
            }
        }

        public bool ApplyDaze(float amount)
        {
            if (IsDead || IsFriendlyKind || !Daze.HasDazeBar) return false;
            bool stunnedNow = Daze.AddDaze(amount * Anomaly.GetDazeEfficiencyMultiplier());
            if (stunnedNow)
            {
                WarningKind = TelegraphWarningKind.None;
                TelegraphTimer = 0f;
                ActionTimer = 0f;
                HideTelegraph();
                VfxManager.Instance?.SpawnBurst(transform.position, new Color(1f, 0.72f, 0.18f), IsBoss ? 14 : 8);
                FloatingTextManager.Instance?.SpawnText(transform.position + Vector3.up * 0.85f, "失衡!", new Color(1f, 0.76f, 0.20f), isBig: true);
            }
            return stunnedNow;
        }

        public void BeginParryStagger(float lockDuration = 1.45f)
        {
            if (IsDead || IsFriendlyKind) return;
            TelegraphTimer = 0f;
            ActionTimer = 0f;
            WarningKind = TelegraphWarningKind.None;
            RecoverTimer = Mathf.Max(RecoverTimer, lockDuration);
            HideTelegraph();
            _flashTimer = 0.12f;
            SetFlash(1f);
        }

        public void ApplyKnockback(Vector3 impulse, float massIgnore = 0f, float stackCap = 12f)
        {
            if (IsDead || IsFriendlyKind || IsTrainingDummy) return;
            float effMass = Mathf.Lerp(Mathf.Max(0.5f, WeightMass), 1.0f, Mathf.Clamp01(massIgnore));
            Vector3 delta = impulse / effMass;
            float maxSpeed = Mathf.Max(1.0f, stackCap / effMass);
            KnockbackVelocity = Vector3.ClampMagnitude(KnockbackVelocity + delta, maxSpeed);
            _flashTimer = Mathf.Max(_flashTimer, 0.10f);
            SetFlash(1f);
            transform.localScale = new Vector3(_baseScale.x * 1.22f, _baseScale.y * 0.80f, 1f);
        }

        public bool InterruptFromParry(float dazeAmount)
        {
            if (IsDead || IsFriendlyKind) return false;
            TelegraphTimer = 0f;
            ActionTimer = 0f;
            WarningKind = TelegraphWarningKind.None;
            RecoverTimer = Mathf.Max(RecoverTimer, 1.35f);
            HideTelegraph();
            return ApplyDaze(dazeAmount);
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
                if (IsFriendlyKind)
                {
                    _glowPhase += dt * 5f;
                    float t = 0.5f + 0.5f * Mathf.Sin(_glowPhase);
                    _sr.color = Color.Lerp(new Color(1f, 0.84f, 0.94f, 1f), new Color(1f, 0.96f, 0.74f, 1f), t);
                }
                else if (Daze.IsStunned)
                {
                    _glowPhase += dt * 12f;
                    float t = 0.5f + 0.5f * Mathf.Sin(_glowPhase);
                    _sr.color = Color.Lerp(Profile.TintColor, new Color(1f, 0.80f, 0.28f, 1f), 0.35f + 0.35f * t);
                }
                else if (WarningKind == TelegraphWarningKind.YellowParry)
                {
                    _glowPhase += dt * 22f;
                    float t = 0.5f + 0.5f * Mathf.Sin(_glowPhase);
                    _sr.color = Color.Lerp(Profile.TintColor, new Color(1f, 0.90f, 0.22f, 1f), 0.45f + 0.45f * t);
                }
                else if (WarningKind == TelegraphWarningKind.RedDodge)
                {
                    _glowPhase += dt * 24f;
                    float t = 0.5f + 0.5f * Mathf.Sin(_glowPhase);
                    _sr.color = Color.Lerp(Profile.TintColor, new Color(1f, 0.24f, 0.30f, 1f), 0.45f + 0.45f * t);
                }
                else if (CarriesDiamond)
                {
                    _glowPhase += dt * 9f;
                    float t = 0.5f + 0.5f * Mathf.Sin(_glowPhase);
                    _sr.color = Color.Lerp(Profile.TintColor, new Color(0.25f, 0.82f, 1f, 1f), t);
                }
                else if (Anomaly.IsFrozen)
                {
                    _sr.color = new Color(0.55f, 0.92f, 1f, 1f);
                }
                else if (Anomaly.HasActiveDot)
                {
                    Color ec = AnomalyState.GetElementColor(Anomaly.ActiveDotElement);
                    _sr.color = Color.Lerp(Profile.TintColor, ec, 0.42f);
                }
                else
                {
                    _sr.color = _slowTimer > 0f ? new Color(0.55f, 0.85f, 1f, 1f) : Profile.TintColor;
                }
            }
        }

        public void ApplyElementalBuildup(ElementType element, float amount, float anomalyProficiency = 0f)
        {
            if (IsDead || IsFriendlyKind || amount <= 0f) return;
            var proc = Anomaly.AddBuildup(element, amount, anomalyProficiency);
            if (!proc.TriggeredAnomaly) return;

            Color ec = AnomalyState.GetElementColor(element);
            if (proc.TriggeredDisorder)
            {
                Color prevCol = AnomalyState.GetElementColor(proc.ClearedElement);
                VfxManager.Instance?.SpawnChainSlashExplosion(transform.position, prevCol, ec);
                FloatingTextManager.Instance?.SpawnText(transform.position + Vector3.up * 0.95f, $"紊乱! {proc.DisorderDamage}", new Color(1f, 0.72f, 0.28f), isBig: true);
                TakeDamage(proc.DisorderDamage, transform.position);
                OnAnyDisorderTriggered?.Invoke(this, proc);
            }
            else
            {
                VfxManager.Instance?.SpawnShockwaveRing(transform.position, ec, 0.35f, 2.2f, 0.25f);
                FloatingTextManager.Instance?.SpawnText(transform.position + Vector3.up * 0.75f, AnomalyState.GetAnomalyLabel(element), ec, isBig: true);
            }

            if (proc.InstantBurstDamage > 0 && !IsDead)
            {
                TakeDamage(proc.InstantBurstDamage, transform.position);
                FloatingTextManager.Instance?.SpawnText(transform.position + Vector3.up * 0.4f, proc.InstantBurstDamage.ToString(), ec, isBig: true);
            }
        }

        public bool TakeDamage(int damage, Vector3? hitSourcePos = null)
        {
            if (IsDead || IsFriendlyKind) return false;
            float dmgFloat = Daze.IsStunned ? damage * Daze.GetDamageMultiplier() : damage;
            if (Anomaly.IsFrozen) dmgFloat *= 1.35f;
            int finalDamage = Mathf.Max(1, Mathf.RoundToInt(dmgFloat));
            if (!Daze.IsStunned && FrontDamageReduction > 0f && hitSourcePos.HasValue)
            {
                Vector3 toSource = hitSourcePos.Value - transform.position;
                if (toSource.sqrMagnitude > 0.01f && Vector3.Dot(toSource.normalized, FacingDirection) > 0.15f)
                {
                    finalDamage = Mathf.Max(1, Mathf.RoundToInt(finalDamage * (1f - FrontDamageReduction)));
                    VfxManager.Instance?.SpawnBurst(transform.position + FacingDirection * (Radius * 0.6f), new Color(0.75f, 0.90f, 1f), 2);
                }
            }

            CurrentHP -= finalDamage;
            OnAnyEnemyTookDamage?.Invoke(this, finalDamage);
            _flashTimer = 0.08f;
            SetFlash(1f);
            transform.localScale = new Vector3(_baseScale.x * 1.15f, _baseScale.y * 0.85f, 1f);

            if (IsTrainingDummy || ImmortalInTraining)
            {
                if (CurrentHP <= Mathf.Max(1, Mathf.RoundToInt(MaxHP * 0.15f))) CurrentHP = MaxHP;
                return false;
            }

            if (CurrentHP <= 0)
            {
                IsDead = true;
                HideTelegraph();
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
