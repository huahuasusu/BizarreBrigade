using System;
using System.Collections.Generic;
using BizarreBrigade.Core;
using UnityEngine;
using UnityEngine.Pool;
using Random = UnityEngine.Random;

namespace BizarreBrigade.Gameplay
{
    /// <summary>
    /// Centralized enemy pool & batch updater with ground spawn warnings,
    /// multi-archetype AI (Slime, Charger, Shooter, Bomber, ShieldElite, Boss),
    /// and MAX_ACTIVE_ENEMIES = 250 cap.
    /// </summary>
    public sealed class EnemyManager : MonoBehaviour
    {
        public const int MaxActiveEnemies = 250;

        private struct PendingSpawn
        {
            public Vector3 Position;
            public float Timer;
            public int HP;
            public float Speed;
            public float ContactDamage;
            public bool IsBoss;
            public bool CarriesDiamond;
            public string BossName;
            public EnemyArchetype Archetype;
            public PixelSpriteKind SpriteKind;
            public float Radius;
            public float Scale;
            public int RewardScore;
            public int BountyDiamonds;
            public float FrontDamageReduction;
            public float AttackCooldown;
            public float ProjectileSpeed;
            public UnitPersonality Personality;
            public bool IsTrainingDummy;
            public GameObject Marker;
        }

        private struct EnemyBullet
        {
            public Vector3 Direction;
            public float Speed;
            public float Damage;
            public float Life;
            public GameObject View;
            public bool ExtremeEvaded;
        }

        [SerializeField] private EnemyAgent enemyPrefab;
        [SerializeField] private float spawnRadius = 9f;

        private readonly List<EnemyAgent> _activeEnemies = new List<EnemyAgent>(MaxActiveEnemies);
        private readonly List<PendingSpawn> _pendingSpawns = new List<PendingSpawn>(64);
        private readonly List<EnemyBullet> _enemyBullets = new List<EnemyBullet>(64);

        private ObjectPool<EnemyAgent> _pool;
        private Sprite _warningSprite;
        private Sprite _enemyBulletSprite;
        private Material _hitFlashMat;
        private PlayerController _player;
        private DropManager _dropManager;
        private ProjectileManager _projectileManager;
        private bool _friendlyBossTriggeredThisRun;

        public IReadOnlyList<EnemyAgent> ActiveEnemies => _activeEnemies;
        public int ActiveCount => _activeEnemies.Count;
        public EnemyAgent ActiveBoss { get; private set; }
        public bool HardcoreMode { get; set; }
        public bool FreezeAllEnemyAI { get; set; }
        public event Action<bool> OnEnemyKilled; // param: isBoss
        public event Action<EnemyAgent> OnEnemyDefeated;
        public event Action<EnemyAgent> OnEnemyStunned;

        public void ResetRunPersonalityCounters()
        {
            _friendlyBossTriggeredThisRun = false;
        }

        public void Initialize(PlayerController player, DropManager dropManager, ProjectileManager projectileManager = null)
        {
            _player = player;
            _dropManager = dropManager;
            _projectileManager = projectileManager;
            _friendlyBossTriggeredThisRun = false;
            _warningSprite = RuntimeSpriteFactory.GetPixelSprite(PixelSpriteKind.SpawnWarning);
            _enemyBulletSprite = RuntimeSpriteFactory.GetPixelSprite(PixelSpriteKind.EnemyOrb);
            Shader flashShader = Resources.Load<Shader>("Shaders/SpriteHitFlash") ?? Shader.Find("BizarreBrigade/SpriteHitFlash");
            if (flashShader != null) _hitFlashMat = new Material(flashShader);

            if (enemyPrefab == null)
            {
                var template = new GameObject("Enemy_RuntimeTemplate");
                template.SetActive(false);
                template.transform.SetParent(transform);
                var sr = template.AddComponent<SpriteRenderer>();
                sr.sprite = RuntimeSpriteFactory.GetPixelSprite(PixelSpriteKind.EnemySlime);
                sr.sortingOrder = 3;
                if (_hitFlashMat != null) sr.sharedMaterial = _hitFlashMat;
                enemyPrefab = template.AddComponent<EnemyAgent>();
            }
            _pool = new ObjectPool<EnemyAgent>(
                createFunc: () =>
                {
                    var e = Instantiate(enemyPrefab, transform);
                    var sr = e.GetComponent<SpriteRenderer>();
                    if (sr != null && _hitFlashMat != null) sr.sharedMaterial = _hitFlashMat;
                    VfxManager.Instance?.AttachGroundShadow(e.transform, 0.8f, -0.35f);
                    return e;
                },
                actionOnGet: e => e.gameObject.SetActive(true),
                actionOnRelease: e => e.gameObject.SetActive(false),
                actionOnDestroy: e => { if (e != null) Destroy(e.gameObject); },
                collectionCheck: false,
                defaultCapacity: 64,
                maxSize: MaxActiveEnemies);
        }

        public bool TrySpawnFromConfig(EnemyConfigDto cfg, int wave, bool immediate = false, string bossNameOverride = null, bool? forceDiamond = null, UnitPersonality? forcePersonality = null)
            => SpawnFromConfig(cfg, wave, immediate, bossNameOverride, forceDiamond, forcePersonality);

        public bool SpawnFromConfig(EnemyConfigDto cfg, int wave, bool immediate = false, string bossNameOverride = null, bool? forceDiamond = null, UnitPersonality? forcePersonality = null)
        {
            if (cfg == null) return TrySpawnAroundPlayer(immediate: immediate, forceDiamond: forceDiamond, forcePersonality: forcePersonality);

            EnemyArchetype archetype = Enum.TryParse<EnemyArchetype>(cfg.archetype, out var a) ? a : EnemyArchetype.Slime;
            PixelSpriteKind spriteKind = Enum.TryParse<PixelSpriteKind>(cfg.spriteKind, out var s) ? s : PixelSpriteKind.EnemySlime;
            bool isBoss = archetype == EnemyArchetype.Boss;
            string finalBossName = !string.IsNullOrEmpty(bossNameOverride) ? bossNameOverride : cfg.displayName;

            return TrySpawnInternal(
                hp: cfg.EvaluateHP(wave),
                speed: cfg.EvaluateSpeed(wave),
                contactDmg: cfg.EvaluateContactDamage(wave),
                immediate: immediate,
                isBoss: isBoss,
                bossName: finalBossName,
                forceDiamond: forceDiamond,
                archetype: archetype,
                spriteKind: spriteKind,
                radius: cfg.radius > 0f ? cfg.radius : 0.45f,
                scale: cfg.scale > 0f ? cfg.scale : 1f,
                rewardScore: cfg.rewardScore > 0 ? cfg.rewardScore : 100,
                bountyDiamonds: cfg.bountyDiamonds,
                frontDamageReduction: cfg.frontDamageReduction,
                attackCooldown: cfg.attackCooldown,
                projectileSpeed: cfg.projectileSpeed,
                forcePersonality: forcePersonality);
        }

        public bool TrySpawnAroundPlayer(int hp = 25, float speed = 2.4f, float contactDmg = 8f, bool immediate = false, bool isBoss = false, string bossName = "暗影梦魇", bool? forceDiamond = null, UnitPersonality? forcePersonality = null)
        {
            return TrySpawnInternal(
                hp: hp,
                speed: speed,
                contactDmg: contactDmg,
                immediate: immediate,
                isBoss: isBoss,
                bossName: bossName,
                forceDiamond: forceDiamond,
                archetype: isBoss ? EnemyArchetype.Boss : EnemyArchetype.Slime,
                spriteKind: isBoss ? PixelSpriteKind.EnemyBoss : PixelSpriteKind.EnemySlime,
                radius: isBoss ? 1.05f : 0.45f,
                scale: isBoss ? 1.9f : 1f,
                rewardScore: isBoss ? 1500 : 100,
                bountyDiamonds: isBoss ? 2 : 0,
                frontDamageReduction: 0f,
                attackCooldown: 1.7f,
                projectileSpeed: 5.8f,
                forcePersonality: forcePersonality);
        }

        public EnemyAgent SpawnTrainingTarget(EnemyConfigDto cfg, int wave = 4, bool isDummy = false, UnitPersonality? forcePersonality = null, Vector3? explicitPos = null, bool immortal = false, bool isSparringBot = false)
        {
            if (isSparringBot)
            {
                bool ok = TrySpawnInternal(
                    hp: 999999,
                    speed: 1.35f,
                    contactDmg: 4f,
                    immediate: true,
                    isBoss: true,
                    bossName: "陪练教官 (不死)",
                    forceDiamond: false,
                    archetype: EnemyArchetype.Boss,
                    spriteKind: PixelSpriteKind.EnemyShieldElite,
                    radius: 0.85f,
                    scale: 1.45f,
                    rewardScore: 0,
                    bountyDiamonds: 0,
                    frontDamageReduction: 0f,
                    attackCooldown: 1.05f,
                    projectileSpeed: 5.5f,
                    forcePersonality: UnitPersonality.Steady,
                    explicitPos: explicitPos,
                    isTrainingDummy: false);
                if (ok && _activeEnemies.Count > 0)
                {
                    var bot = _activeEnemies[_activeEnemies.Count - 1];
                    bot.ImmortalInTraining = true;
                    bot.IsTrainingSparringBot = true;
                    bot.ShootTimer = 0.65f;
                    return bot;
                }
                return null;
            }

            if (isDummy)
            {
                bool ok = TrySpawnInternal(
                    hp: 999999,
                    speed: 0f,
                    contactDmg: 0f,
                    immediate: true,
                    isBoss: false,
                    bossName: "测试木桩",
                    forceDiamond: false,
                    archetype: EnemyArchetype.ShieldElite,
                    spriteKind: PixelSpriteKind.EnemyShieldElite,
                    radius: 0.65f,
                    scale: 1.25f,
                    rewardScore: 0,
                    bountyDiamonds: 0,
                    frontDamageReduction: 0f,
                    attackCooldown: 99f,
                    projectileSpeed: 0f,
                    forcePersonality: UnitPersonality.Steady,
                    explicitPos: explicitPos,
                    isTrainingDummy: true);
                return ok && _activeEnemies.Count > 0 ? _activeEnemies[_activeEnemies.Count - 1] : null;
            }

            if (cfg == null)
            {
                bool ok = TrySpawnAroundPlayer(hp: 150, speed: 2.5f, contactDmg: 8f, immediate: true, forceDiamond: false, forcePersonality: forcePersonality);
                if (ok && explicitPos.HasValue && _activeEnemies.Count > 0)
                    _activeEnemies[_activeEnemies.Count - 1].transform.position = ArenaBounds.ClampPlayable(explicitPos.Value);
                if (ok && _activeEnemies.Count > 0)
                {
                    var spawnedFallback = _activeEnemies[_activeEnemies.Count - 1];
                    spawnedFallback.ImmortalInTraining = immortal;
                    return spawnedFallback;
                }
                return null;
            }

            EnemyArchetype archetype = Enum.TryParse<EnemyArchetype>(cfg.archetype, out var a) ? a : EnemyArchetype.Slime;
            PixelSpriteKind spriteKind = Enum.TryParse<PixelSpriteKind>(cfg.spriteKind, out var s) ? s : PixelSpriteKind.EnemySlime;
            bool isBoss = archetype == EnemyArchetype.Boss;
            bool spawned = TrySpawnInternal(
                hp: cfg.EvaluateHP(wave),
                speed: cfg.EvaluateSpeed(wave),
                contactDmg: cfg.EvaluateContactDamage(wave),
                immediate: true,
                isBoss: isBoss,
                bossName: cfg.displayName,
                forceDiamond: false,
                archetype: archetype,
                spriteKind: spriteKind,
                radius: cfg.radius > 0f ? cfg.radius : 0.45f,
                scale: cfg.scale > 0f ? cfg.scale : 1f,
                rewardScore: cfg.rewardScore > 0 ? cfg.rewardScore : 100,
                bountyDiamonds: cfg.bountyDiamonds,
                frontDamageReduction: cfg.frontDamageReduction,
                attackCooldown: cfg.attackCooldown,
                projectileSpeed: cfg.projectileSpeed,
                forcePersonality: forcePersonality,
                explicitPos: explicitPos,
                isTrainingDummy: false);
            if (spawned && _activeEnemies.Count > 0)
            {
                var target = _activeEnemies[_activeEnemies.Count - 1];
                target.ImmortalInTraining = immortal;
                return target;
            }
            return null;
        }

        public void SetAllImmortalInTraining(bool immortal)
        {
            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                var e = _activeEnemies[i];
                if (e == null || e.IsDead || e.IsFriendlyKind) continue;
                if (e.IsTrainingDummy || e.IsTrainingSparringBot)
                {
                    e.ImmortalInTraining = true;
                }
                else
                {
                    e.ImmortalInTraining = immortal;
                }
            }
        }

        public EnemyAgent ForceTriggerTrainingTelegraph(TelegraphWarningKind kind)
        {
            if (_player == null) return null;
            EnemyAgent target = FindNearestEnemy(_player.transform.position, 40f);
            if (target == null) return null;

            target.RecoverTimer = 0f;
            if (target.Daze.IsStunned) target.Daze.Reset(target.Daze.MaxDaze);
            target.WarningKind = kind;
            target.RedTelegraphEvaded = false;
            target.TelegraphTimer = 1.15f;
            target.LockedActionDir = (_player.transform.position - target.transform.position).sqrMagnitude > 0.01f
                ? (_player.transform.position - target.transform.position).normalized
                : Vector3.left;

            bool isParry = kind == TelegraphWarningKind.YellowParry;
            Color xCol = isParry ? new Color(1f, 0.90f, 0.22f, 1f) : new Color(1f, 0.22f, 0.28f, 1f);
            target.ShowTelegraphX(target.transform.position + Vector3.up * 0.35f, target.IsBoss ? 1.55f : 1.15f, xCol, 0.22f);
            VfxManager.Instance?.SpawnTelegraphCross(target.transform.position + Vector3.up * 0.35f, xCol, target.IsBoss ? 3.4f : 2.5f);
            AudioManager.Instance?.Play(isParry ? SfxKind.ParryPrompt : SfxKind.RedPrompt, 0.55f);
            FloatingTextManager.Instance?.SpawnText(
                target.transform.position + Vector3.up * 1.0f,
                isParry ? "✦ 黄光演练 (按空格弹刀)" : "⚡ 红光演练 (按右键闪避)",
                xCol,
                isBig: true);
            return target;
        }

        private bool TrySpawnInternal(
            int hp, float speed, float contactDmg, bool immediate, bool isBoss, string bossName, bool? forceDiamond,
            EnemyArchetype archetype, PixelSpriteKind spriteKind, float radius, float scale,
            int rewardScore, int bountyDiamonds, float frontDamageReduction, float attackCooldown, float projectileSpeed,
            UnitPersonality? forcePersonality = null,
            Vector3? explicitPos = null,
            bool isTrainingDummy = false)
        {
            if (_activeEnemies.Count + _pendingSpawns.Count >= MaxActiveEnemies || _player == null || enemyPrefab == null)
                return false;

            bool carriesDiamond = !isBoss && !isTrainingDummy && (forceDiamond ?? (bountyDiamonds > 0 || Random.value < 0.08f));
            bool allowKind = !isTrainingDummy && (forcePersonality.HasValue || (!immediate && !carriesDiamond));
            UnitPersonality personality = forcePersonality ?? UnitPersonalitySystem.RollEnemyPersonality(
                isBoss: isBoss,
                allowKindHearted: allowKind,
                activeFriendlyCount: CountActiveFriendlyRegular(),
                friendlyBossTriggeredThisRun: _friendlyBossTriggeredThisRun);
            if (personality == UnitPersonality.KindHearted && isBoss)
            {
                _friendlyBossTriggeredThisRun = true;
            }

            Vector2 offset = Random.insideUnitCircle.normalized * spawnRadius;
            Vector3 pos = explicitPos.HasValue
                ? ArenaBounds.ClampPlayable(explicitPos.Value)
                : ArenaBounds.ClampPlayable(_player.transform.position + (Vector3)offset);

            int finalHp = (HardcoreMode && !immediate && !isTrainingDummy) ? Mathf.RoundToInt(hp * 1.35f) : hp;
            float finalSpeed = (HardcoreMode && !immediate && !isTrainingDummy) ? speed * 1.15f : speed;
            float finalDmg = (HardcoreMode && !immediate && !isTrainingDummy) ? contactDmg * 1.25f : contactDmg;

            var pending = new PendingSpawn
            {
                Position = pos,
                Timer = 0.55f,
                HP = finalHp,
                Speed = finalSpeed,
                ContactDamage = finalDmg,
                IsBoss = isBoss,
                CarriesDiamond = carriesDiamond,
                BossName = bossName,
                Archetype = archetype,
                SpriteKind = spriteKind,
                Radius = radius,
                Scale = scale,
                RewardScore = rewardScore,
                BountyDiamonds = bountyDiamonds,
                FrontDamageReduction = frontDamageReduction,
                AttackCooldown = attackCooldown,
                ProjectileSpeed = projectileSpeed,
                Personality = personality,
                IsTrainingDummy = isTrainingDummy,
                Marker = null
            };

            if (immediate)
            {
                SpawnImmediate(pending);
                return true;
            }

            var marker = new GameObject("SpawnWarning");
            marker.transform.SetParent(transform);
            marker.transform.position = pos;
            var sr = marker.AddComponent<SpriteRenderer>();
            sr.sprite = _warningSprite;
            sr.sortingOrder = 1;
            pending.Marker = marker;
            _pendingSpawns.Add(pending);
            return true;
        }

        private void SpawnImmediate(PendingSpawn p)
        {
            EnemyAgent enemy = _pool.Get();
            enemy.transform.position = p.Position;
            enemy.ResetState(
                p.HP, p.Speed, p.ContactDamage, p.IsBoss, p.BossName, p.CarriesDiamond,
                p.Archetype, p.SpriteKind, p.Radius, p.Scale, p.RewardScore, p.BountyDiamonds,
                p.FrontDamageReduction, p.AttackCooldown, p.ProjectileSpeed, p.Personality, p.IsTrainingDummy);
            _activeEnemies.Add(enemy);
            if (p.IsBoss) ActiveBoss = enemy;

            if (p.Personality == UnitPersonality.KindHearted)
            {
                string tag = p.IsBoss ? "善良 Boss 助阵!" : "善良小怪 助阵!";
                FloatingTextManager.Instance?.SpawnText(p.Position + Vector3.up * 0.9f, tag, new Color(1f, 0.62f, 0.88f), isBig: true);
                VfxManager.Instance?.SpawnBurst(p.Position, new Color(1f, 0.62f, 0.88f), p.IsBoss ? 14 : 7);
            }
        }

        private int CountActiveFriendlyRegular()
        {
            int count = 0;
            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                EnemyAgent e = _activeEnemies[i];
                if (!e.IsDead && !e.IsBoss && e.IsFriendlyKind) count++;
            }
            for (int i = 0; i < _pendingSpawns.Count; i++)
            {
                if (!_pendingSpawns[i].IsBoss && _pendingSpawns[i].Personality == UnitPersonality.KindHearted) count++;
            }
            return count;
        }

        public void Tick(float dt)
        {
            if (_player == null) return;

            TickPendingSpawns(dt);
            TickEnemyBullets(dt);

            Vector3 playerPos = _player.transform.position;
            for (int i = _activeEnemies.Count - 1; i >= 0; i--)
            {
                EnemyAgent enemy = _activeEnemies[i];
                if (enemy.IsDead)
                {
                    bool wasBoss = enemy.IsBoss;
                    bool dropLoot = !enemy.DidExplode;
                    ReleaseAt(i, dropLoot: dropLoot);
                    if (dropLoot)
                    {
                        OnEnemyKilled?.Invoke(wasBoss);
                        OnEnemyDefeated?.Invoke(enemy);
                    }
                    continue;
                }

                enemy.TickVisual(dt);
                if (enemy.ContactEvadeCooldown > 0f) enemy.ContactEvadeCooldown = Mathf.Max(0f, enemy.ContactEvadeCooldown - dt);
                if (enemy.IsTrainingDummy)
                {
                    if (enemy.Daze.IsStunned) enemy.Daze.Tick(dt);
                    TickManualTrainingTelegraph(enemy, dt);
                    continue;
                }

                if (enemy.IsFriendlyKind)
                {
                    TickFriendlyAlly(enemy, playerPos, dt);
                    continue;
                }

                if (FreezeAllEnemyAI)
                {
                    if (enemy.Daze.IsStunned) enemy.Daze.Tick(dt);
                    if (enemy.TelegraphTimer > 0f) TickManualTrainingTelegraph(enemy, dt);
                    else enemy.HideTelegraph();
                    continue;
                }

                enemy.Anomaly.Tick(dt, out int dotDmg, out ElementType dotElem, out int shatterDmg);
                if (dotDmg > 0)
                {
                    Color ec = AnomalyState.GetElementColor(dotElem);
                    enemy.TakeDamage(dotDmg);
                    FloatingTextManager.Instance?.SpawnText(enemy.transform.position + Vector3.up * 0.35f, dotDmg.ToString(), ec);
                    if (dotElem == ElementType.Ether)
                    {
                        SplashEtherCorruption(enemy, Mathf.Max(1, Mathf.RoundToInt(dotDmg * 0.7f)));
                    }
                    if (enemy.IsDead) continue;
                }
                if (shatterDmg > 0)
                {
                    enemy.TakeDamage(shatterDmg);
                    FloatingTextManager.Instance?.SpawnText(enemy.transform.position + Vector3.up * 0.6f, $"碎冰! {shatterDmg}", AnomalyState.GetElementColor(ElementType.Ice), isBig: true);
                    VfxManager.Instance?.SpawnBurst(enemy.transform.position, AnomalyState.GetElementColor(ElementType.Ice), 8);
                    if (enemy.IsDead) continue;
                }

                if (enemy.Anomaly.IsFrozen)
                {
                    if (enemy.Daze.IsStunned) enemy.Daze.Tick(dt);
                    enemy.HideTelegraph();
                    continue;
                }

                if (enemy.KnockbackVelocity.sqrMagnitude > 0.01f)
                {
                    enemy.transform.position = ArenaBounds.ClampPlayable(enemy.transform.position + enemy.KnockbackVelocity * dt);
                    enemy.KnockbackVelocity *= Mathf.Exp(-9.5f * dt);
                    if (enemy.KnockbackVelocity.sqrMagnitude < 0.04f) enemy.KnockbackVelocity = Vector3.zero;
                }

                if (enemy.Daze.IsStunned)
                {
                    enemy.Daze.Tick(dt);
                    enemy.HideTelegraph();
                    float dizzy = Mathf.Sin(Time.time * 22f + enemy.NoiseSeed) * 0.05f;
                    enemy.transform.localScale = new Vector3(enemy.BaseScale.x * (1f + dizzy), enemy.BaseScale.y * (1f - dizzy), 1f);
                    continue;
                }

                Vector3 toPlayer = playerPos - enemy.transform.position;
                float distSq = toPlayer.sqrMagnitude;
                float dist = distSq > 0.0001f ? Mathf.Sqrt(distSq) : 0f;
                Vector3 dirToPlayer = dist > 0.0001f ? toPlayer / dist : Vector3.right;

                if (enemy.IsTrainingSparringBot)
                {
                    TickTrainingSparringBot(enemy, dirToPlayer, dist, dt);
                }
                else
                {
                    switch (enemy.Archetype)
                    {
                        case EnemyArchetype.Charger:
                            TickCharger(enemy, dirToPlayer, dist, dt);
                            break;
                        case EnemyArchetype.Shooter:
                            TickShooter(enemy, dirToPlayer, dist, dt);
                            break;
                        case EnemyArchetype.Bomber:
                            TickBomber(enemy, dirToPlayer, dist, dt);
                            break;
                        case EnemyArchetype.ShieldElite:
                            TickShieldElite(enemy, dirToPlayer, dist, dt);
                            break;
                        case EnemyArchetype.Boss:
                            TickBoss(enemy, dirToPlayer, dist, dt);
                            break;
                        default:
                            TickSlime(enemy, dirToPlayer, dt);
                            break;
                    }
                }

                if (enemy.IsDead) continue;

                float hitR = enemy.Radius + 0.4f;
                if (enemy.RecoverTimer <= 0f && enemy.KnockbackVelocity.sqrMagnitude < 1.5f && (playerPos - enemy.transform.position).sqrMagnitude <= hitR * hitR)
                {
                    _player.ReceiveDamage(enemy.ContactDamage);
                }
            }
        }

        private static void MoveAndFace(EnemyAgent enemy, Vector3 moveDir, float speed, float dt)
        {
            if (moveDir.sqrMagnitude <= 0.0001f) return;
            Vector3 next = enemy.transform.position + moveDir * (speed * dt);
            enemy.transform.position = ArenaBounds.ClampPlayable(next);
            enemy.FacingDirection = moveDir.normalized;
            enemy.SetFacingX(moveDir.x);
        }

        private void TickSlime(EnemyAgent enemy, Vector3 dirToPlayer, float dt)
        {
            if (enemy.RecoverTimer > 0f)
            {
                enemy.RecoverTimer -= dt;
                enemy.AnimPhase += dt * 4f;
                float idleSquash = 1f + Mathf.Sin(enemy.AnimPhase) * 0.05f;
                enemy.transform.localScale = new Vector3(enemy.BaseScale.x * idleSquash, enemy.BaseScale.y / idleSquash, 1f);
                return;
            }

            enemy.BehaviorTimer -= dt;
            if (enemy.BehaviorTimer <= 0f)
            {
                enemy.BehaviorTimer = Random.Range(2.4f, 4.8f);
                if (Random.value < 0.35f) enemy.StrafeSign = -enemy.StrafeSign;
                float pauseChance = Mathf.Clamp01(0.25f + enemy.Profile.PauseChanceBonus);
                if (Random.value < pauseChance)
                {
                    enemy.RecoverTimer = enemy.Personality == UnitPersonality.Slacker
                        ? Random.Range(0.35f, 0.72f)
                        : Random.Range(0.18f, 0.36f);
                    return;
                }
            }

            enemy.AnimPhase += dt * 7.2f;
            float hopPulse = Mathf.Abs(Mathf.Sin(enemy.AnimPhase));
            float speedMul = 0.58f + 0.72f * hopPulse;
            Vector3 perp = new Vector3(-dirToPlayer.y, dirToPlayer.x, 0f) * enemy.StrafeSign;
            float weave = Mathf.Sin(Time.time * 2.1f + enemy.NoiseSeed) * 0.34f * enemy.Profile.CurveDriftMultiplier;
            Vector3 moveDir = (dirToPlayer + perp * weave).normalized;

            MoveAndFace(enemy, moveDir, enemy.EffectiveMoveSpeed * speedMul, dt);
            enemy.transform.localScale = new Vector3(
                enemy.BaseScale.x * (1.06f - 0.12f * hopPulse),
                enemy.BaseScale.y * (0.94f + 0.14f * hopPulse),
                1f);
        }

        private void TickCharger(EnemyAgent enemy, Vector3 dirToPlayer, float dist, float dt)
        {
            if (enemy.RecoverTimer > 0f)
            {
                // Panting dizzy pause after finishing a charge
                enemy.RecoverTimer -= dt;
                float pant = Mathf.Sin(Time.time * 14f + enemy.NoiseSeed) * 0.07f;
                enemy.transform.localScale = new Vector3(enemy.BaseScale.x * (1f + pant), enemy.BaseScale.y * (1f - pant), 1f);
                return;
            }

            if (enemy.ActionTimer > 0f)
            {
                enemy.WarningKind = TelegraphWarningKind.None;
                enemy.ActionTimer -= dt;
                MoveAndFace(enemy, enemy.LockedActionDir, enemy.ProjectileSpeed, dt);
                enemy.transform.localScale = new Vector3(enemy.BaseScale.x * 1.22f, enemy.BaseScale.y * 0.84f, 1f);
                if (enemy.ActionTimer <= 0f)
                {
                    enemy.RecoverTimer = 0.60f;
                    enemy.BehaviorTimer = enemy.AttackCooldown;
                }
                return;
            }

            if (enemy.TelegraphTimer > 0f)
            {
                enemy.TelegraphTimer -= dt;
                enemy.WarningKind = TelegraphWarningKind.YellowParry;
                float pulse = 0.85f + 0.25f * Mathf.Sin(Time.unscaledTime * 24f);
                enemy.ShowTelegraphX(enemy.transform.position + Vector3.up * 0.26f, 0.92f * pulse, Color.Lerp(new Color(1f, 0.84f, 0.16f, 1f), Color.white, 0.35f * (pulse - 0.8f)), 0.17f);
                // Crouch & coil before dashing
                enemy.transform.localScale = new Vector3(enemy.BaseScale.x * 0.85f, enemy.BaseScale.y * 1.15f, 1f);
                if (enemy.TelegraphTimer <= 0f)
                {
                    enemy.WarningKind = TelegraphWarningKind.None;
                    enemy.HideTelegraph();
                    enemy.ActionTimer = 0.42f;
                }
                return;
            }

            enemy.BehaviorTimer -= dt;
            MoveAndFace(enemy, dirToPlayer, enemy.EffectiveMoveSpeed, dt);
            if (enemy.BehaviorTimer <= 0f && dist <= 6.2f && dist >= 1.2f)
            {
                enemy.LockedActionDir = dirToPlayer;
                enemy.WarningKind = TelegraphWarningKind.YellowParry;
                enemy.TelegraphTimer = 0.72f;
                enemy.SetFacingX(dirToPlayer.x);
                VfxManager.Instance?.SpawnTelegraphCross(enemy.transform.position + Vector3.up * 0.26f, new Color(1f, 0.88f, 0.22f), 2.5f);
                AudioManager.Instance?.Play(SfxKind.ParryPrompt, 0.45f);
            }
        }

        private void TickShooter(EnemyAgent enemy, Vector3 dirToPlayer, float dist, float dt)
        {
            enemy.BehaviorTimer -= dt;
            if (enemy.BehaviorTimer <= 0f)
            {
                enemy.BehaviorTimer = Random.Range(1.6f, 3.0f);
                if (Random.value < 0.6f) enemy.StrafeSign = -enemy.StrafeSign;
            }

            float panicThreshold = Mathf.Clamp(3.4f + enemy.Profile.RetreatBias * 2.0f, 2.5f, 4.6f);
            Vector3 strafe = new Vector3(-dirToPlayer.y, dirToPlayer.x, 0f) * enemy.StrafeSign;
            if (dist > 7.2f)
            {
                MoveAndFace(enemy, (dirToPlayer + strafe * 0.25f).normalized, enemy.EffectiveMoveSpeed, dt);
            }
            else if (dist < panicThreshold)
            {
                // Panicked backpedal + lateral evade when player closes in
                float retreatMul = dist < 2.4f ? 1.15f : 0.72f;
                MoveAndFace(enemy, (-dirToPlayer + strafe * 0.5f).normalized, enemy.EffectiveMoveSpeed * retreatMul, dt);
                enemy.FacingDirection = dirToPlayer;
                enemy.SetFacingX(dirToPlayer.x);
            }
            else
            {
                // Lateral circling strafe at comfortable shooting distance
                MoveAndFace(enemy, strafe, enemy.EffectiveMoveSpeed * 0.62f, dt);
                enemy.FacingDirection = dirToPlayer;
                enemy.SetFacingX(dirToPlayer.x);
            }

            enemy.ShootTimer -= dt;
            if (enemy.ShootTimer <= 0f)
            {
                enemy.ShootTimer = enemy.AttackCooldown;
                SpawnEnemyBullet(enemy.transform.position, dirToPlayer, enemy.ProjectileSpeed, enemy.ContactDamage * 0.9f);
            }
        }

        private void TickBomber(EnemyAgent enemy, Vector3 dirToPlayer, float dist, float dt)
        {
            if (enemy.TelegraphTimer > 0f)
            {
                enemy.TelegraphTimer -= dt;
                enemy.WarningKind = TelegraphWarningKind.RedDodge;
                float totalFuse = enemy.AttackCooldown > 0.1f ? enemy.AttackCooldown : 0.85f;
                float progress = 1f - Mathf.Clamp01(enemy.TelegraphTimer / totalFuse);
                float swell = 1f + progress * 0.42f + Mathf.Sin(Time.time * 26f) * 0.06f;
                enemy.transform.localScale = enemy.BaseScale * swell;

                float blastRadius = enemy.ProjectileSpeed > 0.5f ? enemy.ProjectileSpeed : 2.6f;
                float pulse = Mathf.PingPong(Time.unscaledTime * 8f, 1f);
                enemy.ShowTelegraphX(enemy.transform.position + Vector3.up * 0.24f, 1.05f + pulse * 0.22f, Color.Lerp(new Color(1f, 0.20f, 0.26f, 1f), Color.white, pulse * 0.45f), 0.19f);
                if (enemy.TelegraphTimer <= 0f)
                {
                    enemy.WarningKind = TelegraphWarningKind.None;
                    enemy.HideTelegraph();
                    Vector3 center = enemy.transform.position;
                    if ((_player.transform.position - center).sqrMagnitude <= blastRadius * blastRadius)
                    {
                        _player.ReceiveDamage(enemy.ContactDamage * 2.2f);
                    }
                    VfxManager.Instance?.SpawnBurst(center, new Color(1f, 0.45f, 0.15f), 14);
                    if (enemy.ImmortalInTraining)
                    {
                        enemy.transform.localScale = enemy.BaseScale;
                        enemy.RecoverTimer = 0.9f;
                    }
                    else
                    {
                        enemy.DidExplode = true;
                        enemy.TakeDamage(999999);
                    }
                }
                return;
            }

            // Frantic surge when close
            float surge = dist < 4.5f ? 1.24f : 1.0f;
            enemy.AnimPhase += dt * (dist < 4.5f ? 16f : 9f);
            float jitter = 1f + Mathf.Sin(enemy.AnimPhase) * 0.09f;
            MoveAndFace(enemy, dirToPlayer, enemy.EffectiveMoveSpeed * surge, dt);
            enemy.transform.localScale = new Vector3(enemy.BaseScale.x * jitter, enemy.BaseScale.y / jitter, 1f);

            if (dist <= 2.1f)
            {
                enemy.WarningKind = TelegraphWarningKind.RedDodge;
                enemy.TelegraphTimer = enemy.AttackCooldown > 0.1f ? enemy.AttackCooldown : 0.85f;
                VfxManager.Instance?.SpawnTelegraphCross(enemy.transform.position + Vector3.up * 0.22f, new Color(1f, 0.22f, 0.28f), 2.5f);
                AudioManager.Instance?.Play(SfxKind.RedPrompt, 0.44f);
            }
        }

        private void TickShieldElite(EnemyAgent enemy, Vector3 dirToPlayer, float dist, float dt)
        {
            if (enemy.RecoverTimer > 0f)
            {
                enemy.RecoverTimer -= dt;
                return;
            }

            if (enemy.TelegraphTimer > 0f)
            {
                enemy.TelegraphTimer -= dt;
                enemy.WarningKind = TelegraphWarningKind.YellowParry;
                float pulse = 0.85f + 0.25f * Mathf.Sin(Time.unscaledTime * 24f);
                enemy.ShowTelegraphX(enemy.transform.position + Vector3.up * 0.30f, 1.15f * pulse, new Color(1f, 0.88f, 0.20f, 1f), 0.19f);
                if (enemy.TelegraphTimer <= 0f)
                {
                    enemy.WarningKind = TelegraphWarningKind.None;
                    enemy.HideTelegraph();
                    float offsetDeg = (enemy.AttackStep % 2 == 0) ? 0f : 45f;
                    enemy.AttackStep++;
                    FireRadialBullets(enemy.transform.position, 4, enemy.ProjectileSpeed, enemy.ContactDamage * 0.85f, offsetDeg);
                }
                return;
            }

            if (dist > 0.001f)
            {
                enemy.AnimPhase += dt * 4.0f;
                float stomp = Mathf.Abs(Mathf.Sin(enemy.AnimPhase));
                MoveAndFace(enemy, dirToPlayer, enemy.EffectiveMoveSpeed * (0.75f + 0.45f * stomp), dt);
            }

            enemy.ShootTimer -= dt;
            if (enemy.ShootTimer <= 0f)
            {
                enemy.ShootTimer = enemy.AttackCooldown;
                enemy.WarningKind = TelegraphWarningKind.YellowParry;
                enemy.TelegraphTimer = 0.60f;
                VfxManager.Instance?.SpawnTelegraphCross(enemy.transform.position + Vector3.up * 0.25f, new Color(1f, 0.88f, 0.22f), 2.6f);
                AudioManager.Instance?.Play(SfxKind.ParryPrompt, 0.46f);
            }
        }

        private void TickBoss(EnemyAgent enemy, Vector3 dirToPlayer, float dist, float dt)
        {
            bool enraged = enemy.CurrentHP <= enemy.MaxHP * 0.5f;
            float speedMul = enraged ? 1.28f : 1.0f;

            if (enemy.RecoverTimer > 0f)
            {
                enemy.RecoverTimer -= dt;
                return;
            }

            if (enemy.ActionTimer > 0f)
            {
                enemy.WarningKind = TelegraphWarningKind.None;
                enemy.ActionTimer -= dt;
                MoveAndFace(enemy, enemy.LockedActionDir, enemy.ProjectileSpeed * 1.45f, dt);
                if (enemy.ActionTimer <= 0f) enemy.RecoverTimer = 0.45f;
                return;
            }

            if (enemy.TelegraphTimer > 0f)
            {
                enemy.TelegraphTimer -= dt;
                float pulse = 0.85f + 0.25f * Mathf.Sin(Time.unscaledTime * 24f);
                if (enemy.WarningKind == TelegraphWarningKind.YellowParry)
                {
                    enemy.ShowTelegraphX(enemy.transform.position + Vector3.up * 0.45f, 1.65f * pulse, new Color(1f, 0.88f, 0.20f, 1f), 0.24f);
                    if (enemy.TelegraphTimer <= 0f)
                    {
                        enemy.WarningKind = TelegraphWarningKind.None;
                        enemy.HideTelegraph();
                        enemy.ActionTimer = 0.42f;
                    }
                }
                else
                {
                    enemy.ShowTelegraphX(enemy.transform.position + Vector3.up * 0.45f, 1.65f * pulse, new Color(1f, 0.22f, 0.28f, 1f), 0.24f);
                    if (enemy.TelegraphTimer <= 0f)
                    {
                        enemy.WarningKind = TelegraphWarningKind.None;
                        enemy.HideTelegraph();
                        FireFanBullets(enemy.transform.position, enemy.LockedActionDir, enraged ? 7 : 5, 68f, enemy.ProjectileSpeed * 1.2f, enemy.ContactDamage * 0.95f);
                        FireRadialBullets(enemy.transform.position, enraged ? 12 : 8, enemy.ProjectileSpeed, enemy.ContactDamage * 0.85f, enemy.AttackStep * 15f);
                    }
                }
                return;
            }

            if (dist > 0.001f)
            {
                Vector3 strafe = new Vector3(-dirToPlayer.y, dirToPlayer.x, 0f) * Mathf.Sin(Time.time * 0.9f + enemy.NoiseSeed);
                Vector3 moveDir = (dirToPlayer + strafe * 0.32f).normalized;
                MoveAndFace(enemy, moveDir, enemy.EffectiveMoveSpeed * speedMul, dt);
            }

            enemy.ShootTimer -= dt;
            if (enemy.ShootTimer <= 0f)
            {
                enemy.ShootTimer = enraged ? enemy.AttackCooldown * 0.72f : enemy.AttackCooldown;
                int phase = enemy.AttackStep % 3;
                enemy.AttackStep++;
                if (phase == 0)
                {
                    int ringCount = enraged ? 12 : 9;
                    FireRadialBullets(enemy.transform.position, ringCount, enemy.ProjectileSpeed, enemy.ContactDamage * 0.85f, enemy.AttackStep * 18f);
                }
                else if (phase == 1)
                {
                    enemy.LockedActionDir = dirToPlayer;
                    enemy.WarningKind = TelegraphWarningKind.YellowParry;
                    enemy.TelegraphTimer = 0.72f;
                    VfxManager.Instance?.SpawnTelegraphCross(enemy.transform.position + Vector3.up * 0.35f, new Color(1f, 0.90f, 0.22f), 3.6f);
                    AudioManager.Instance?.Play(SfxKind.ParryPrompt, 0.55f);
                }
                else
                {
                    enemy.LockedActionDir = dirToPlayer;
                    enemy.WarningKind = TelegraphWarningKind.RedDodge;
                    enemy.TelegraphTimer = 0.65f;
                    VfxManager.Instance?.SpawnTelegraphCross(enemy.transform.position + Vector3.up * 0.35f, new Color(1f, 0.20f, 0.28f), 3.6f);
                    AudioManager.Instance?.Play(SfxKind.RedPrompt, 0.55f);
                }
            }
        }

        private void TickManualTrainingTelegraph(EnemyAgent enemy, float dt)
        {
            if (enemy.TelegraphTimer <= 0f) return;
            enemy.TelegraphTimer -= dt;
            if (enemy.TelegraphTimer <= 0f)
            {
                enemy.WarningKind = TelegraphWarningKind.None;
                enemy.HideTelegraph();
                return;
            }
            bool isParry = enemy.WarningKind == TelegraphWarningKind.YellowParry;
            float pulse = 0.90f + 0.25f * Mathf.Sin(Time.unscaledTime * 24f);
            Color xCol = isParry ? new Color(1f, 0.90f, 0.22f, 1f) : new Color(1f, 0.22f, 0.28f, 1f);
            enemy.ShowTelegraphX(enemy.transform.position + Vector3.up * 0.35f, (enemy.IsBoss ? 1.55f : 1.15f) * pulse, xCol, 0.22f);
        }

        private void TickTrainingSparringBot(EnemyAgent enemy, Vector3 dirToPlayer, float dist, float dt)
        {
            if (enemy.RecoverTimer > 0f)
            {
                enemy.RecoverTimer -= dt;
                return;
            }

            if (enemy.TelegraphTimer > 0f)
            {
                enemy.TelegraphTimer -= dt;
                bool isParry = enemy.WarningKind == TelegraphWarningKind.YellowParry;
                float pulse = 0.90f + 0.25f * Mathf.Sin(Time.unscaledTime * 24f);
                Color xCol = isParry ? new Color(1f, 0.90f, 0.22f, 1f) : new Color(1f, 0.22f, 0.28f, 1f);
                enemy.ShowTelegraphX(enemy.transform.position + Vector3.up * 0.40f, 1.55f * pulse, xCol, 0.22f);
                if (enemy.TelegraphTimer <= 0f)
                {
                    enemy.WarningKind = TelegraphWarningKind.None;
                    enemy.HideTelegraph();
                    if (isParry)
                    {
                        FireFanBullets(enemy.transform.position, dirToPlayer, 3, 40f, 5.5f, enemy.ContactDamage);
                    }
                    else
                    {
                        FireRadialBullets(enemy.transform.position, 6, 5.5f, enemy.ContactDamage, enemy.AttackStep * 15f);
                    }
                    enemy.RecoverTimer = 0.55f;
                }
                return;
            }

            // Keep comfortable sparring distance (2.0..3.6u) without running away
            if (dist > 3.6f)
            {
                MoveAndFace(enemy, dirToPlayer, enemy.EffectiveMoveSpeed, dt);
            }
            else if (dist < 1.9f && dist > 0.001f)
            {
                MoveAndFace(enemy, -dirToPlayer, enemy.EffectiveMoveSpeed * 0.65f, dt);
            }
            else if (dist > 0.001f)
            {
                enemy.FacingDirection = dirToPlayer;
                enemy.SetFacingX(dirToPlayer.x);
            }

            enemy.ShootTimer -= dt;
            if (enemy.ShootTimer <= 0f)
            {
                enemy.ShootTimer = 1.05f;
                bool yellowTurn = (enemy.AttackStep % 2) == 0;
                enemy.AttackStep++;
                enemy.LockedActionDir = dirToPlayer;
                enemy.WarningKind = yellowTurn ? TelegraphWarningKind.YellowParry : TelegraphWarningKind.RedDodge;
                enemy.TelegraphTimer = 0.95f;
                Color xCol = yellowTurn ? new Color(1f, 0.90f, 0.22f, 1f) : new Color(1f, 0.22f, 0.28f, 1f);
                VfxManager.Instance?.SpawnTelegraphCross(enemy.transform.position + Vector3.up * 0.40f, xCol, 3.4f);
                AudioManager.Instance?.Play(yellowTurn ? SfxKind.ParryPrompt : SfxKind.RedPrompt, 0.50f);
            }
        }

        private void SplashEtherCorruption(EnemyAgent source, int splashDmg)
        {
            Vector3 center = source.transform.position;
            const float radiusSq = 2.5f * 2.5f;
            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                EnemyAgent other = _activeEnemies[i];
                if (other == source || other.IsDead || other.IsFriendlyKind) continue;
                if ((other.transform.position - center).sqrMagnitude <= radiusSq)
                {
                    other.TakeDamage(splashDmg, center);
                }
            }
        }

        private void TriggerBomberChainBlast(EnemyAgent deadBomber)
        {
            Vector3 center = deadBomber.transform.position;
            const float radiusSq = 2.8f * 2.8f;
            int blastDamage = Mathf.RoundToInt(18f + deadBomber.MaxHP * 0.6f);
            VfxManager.Instance?.SpawnBurst(center, new Color(1f, 0.55f, 0.18f), 14);

            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                EnemyAgent other = _activeEnemies[i];
                if (other == deadBomber || other.IsDead || other.IsFriendlyKind) continue;
                if ((other.transform.position - center).sqrMagnitude <= radiusSq)
                {
                    other.TakeDamage(blastDamage, center);
                }
            }
        }

        private void TickPendingSpawns(float dt)
        {
            for (int i = _pendingSpawns.Count - 1; i >= 0; i--)
            {
                var p = _pendingSpawns[i];
                p.Timer -= dt;
                if (p.Timer <= 0f)
                {
                    if (p.Marker != null) Destroy(p.Marker);
                    SpawnImmediate(p);
                    _pendingSpawns.RemoveAt(i);
                }
                else
                {
                    if (p.Marker != null)
                    {
                        float pulse = 0.7f + 0.5f * Mathf.Sin(p.Timer * 18f);
                        p.Marker.transform.localScale = Vector3.one * pulse;
                    }
                    _pendingSpawns[i] = p;
                }
            }
        }

        private void FireRadialBullets(Vector3 origin, int count, float speed, float dmg, float angleOffsetDeg = 0f)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = (angleOffsetDeg + (360f / count) * i) * Mathf.Deg2Rad;
                SpawnEnemyBullet(origin, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f), speed, dmg);
            }
        }

        private void FireFanBullets(Vector3 origin, Vector3 centerDir, int count, float totalSpreadDeg, float speed, float dmg)
        {
            float baseAngle = Mathf.Atan2(centerDir.y, centerDir.x) * Mathf.Rad2Deg;
            float start = baseAngle - totalSpreadDeg * 0.5f;
            float step = count > 1 ? totalSpreadDeg / (count - 1) : 0f;
            for (int i = 0; i < count; i++)
            {
                float rad = (start + step * i) * Mathf.Deg2Rad;
                SpawnEnemyBullet(origin, new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f), speed, dmg);
            }
        }

        private void SpawnEnemyBullet(Vector3 origin, Vector3 dir, float speed, float dmg)
        {
            var go = new GameObject("EnemyBullet");
            go.transform.SetParent(transform);
            go.transform.position = origin;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _enemyBulletSprite;
            sr.sortingOrder = 6;

            _enemyBullets.Add(new EnemyBullet
            {
                Direction = dir.normalized,
                Speed = speed,
                Damage = dmg,
                Life = 3.5f,
                View = go
            });
        }

        private void TickEnemyBullets(float dt)
        {
            Vector3 pPos = _player.transform.position;
            const float hitSq = 0.55f * 0.55f;

            for (int i = _enemyBullets.Count - 1; i >= 0; i--)
            {
                var b = _enemyBullets[i];
                b.Life -= dt;
                if (b.Life <= 0f || b.View == null)
                {
                    if (b.View != null) Destroy(b.View);
                    _enemyBullets.RemoveAt(i);
                    continue;
                }

                b.View.transform.position += b.Direction * (b.Speed * dt);
                if ((b.View.transform.position - pPos).sqrMagnitude <= hitSq)
                {
                    _player.ReceiveDamage(b.Damage);
                    Destroy(b.View);
                    _enemyBullets.RemoveAt(i);
                    continue;
                }
                _enemyBullets[i] = b;
            }
        }

        public EnemyAgent FindNearestEnemy(Vector3 origin, float maxRange)
        {
            float bestDistSq = maxRange * maxRange;
            EnemyAgent best = null;

            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                EnemyAgent e = _activeEnemies[i];
                if (e.IsDead || e.IsFriendlyKind) continue;
                float dSq = (e.transform.position - origin).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = e;
                }
            }
            return best;
        }

        public bool ApplyDaze(EnemyAgent enemy, float amount)
        {
            if (enemy == null || enemy.IsDead || enemy.IsFriendlyKind) return false;
            bool stunnedNow = enemy.ApplyDaze(amount);
            if (stunnedNow)
            {
                OnEnemyStunned?.Invoke(enemy);
            }
            return stunnedNow;
        }

        public bool InterruptEnemyFromParry(EnemyAgent enemy, float dazeAmount)
        {
            if (enemy == null || enemy.IsDead || enemy.IsFriendlyKind) return false;
            bool stunnedNow = enemy.InterruptFromParry(dazeAmount);
            if (stunnedNow)
            {
                OnEnemyStunned?.Invoke(enemy);
            }
            return stunnedNow;
        }

        public EnemyAgent FindNearestYellowParryTarget(Vector3 origin, float maxRange = 6.5f)
        {
            float bestDistSq = float.MaxValue;
            EnemyAgent best = null;
            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                EnemyAgent e = _activeEnemies[i];
                if (e.IsDead || e.IsFriendlyKind || e.WarningKind != TelegraphWarningKind.YellowParry) continue;
                float effR = maxRange + e.Radius;
                float dSq = (e.transform.position - origin).sqrMagnitude;
                if (dSq <= effR * effR && dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = e;
                }
            }
            return best;
        }

        public bool HasIncomingRedThreatNear(Vector3 origin, float radius = 2.6f)
        {
            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                EnemyAgent e = _activeEnemies[i];
                if (e.IsDead || e.IsFriendlyKind || e.WarningKind != TelegraphWarningKind.RedDodge || e.RedTelegraphEvaded) continue;
                float r = e.Radius + radius;
                if ((e.transform.position - origin).sqrMagnitude <= r * r) return true;
            }

            float bulletSq = radius * radius;
            for (int i = 0; i < _enemyBullets.Count; i++)
            {
                var b = _enemyBullets[i];
                if (!b.ExtremeEvaded && b.View != null && (b.View.transform.position - origin).sqrMagnitude <= bulletSq) return true;
            }
            return false;
        }

        /// <summary>
        /// Evaluates & consumes a single un-evaded threat during an active Dodge window:
        /// 1. Un-evaded Red-flash telegraph (e.Radius + 1.65f);
        /// 2. Un-evaded enemy bullet (1.65f);
        /// 3. Close-range body-contact graze on approaching enemies (e.Radius + 1.05f).
        /// </summary>
        public bool TryConsumeExtremeEvasionThreat(Vector3 origin)
        {
            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                EnemyAgent e = _activeEnemies[i];
                if (e.IsDead || e.IsFriendlyKind || e.WarningKind != TelegraphWarningKind.RedDodge || e.RedTelegraphEvaded) continue;
                float r = e.Radius + 1.65f;
                if ((e.transform.position - origin).sqrMagnitude <= r * r)
                {
                    e.RedTelegraphEvaded = true;
                    e.ContactEvadeCooldown = Mathf.Max(e.ContactEvadeCooldown, 0.35f);
                    return true;
                }
            }

            const float bulletSq = 1.65f * 1.65f;
            for (int i = 0; i < _enemyBullets.Count; i++)
            {
                var b = _enemyBullets[i];
                if (b.ExtremeEvaded || b.View == null) continue;
                if ((b.View.transform.position - origin).sqrMagnitude <= bulletSq)
                {
                    b.ExtremeEvaded = true;
                    _enemyBullets[i] = b;
                    return true;
                }
            }

            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                EnemyAgent e = _activeEnemies[i];
                if (e.IsDead || e.IsFriendlyKind || e.IsTrainingDummy || e.Daze.IsStunned || e.RecoverTimer > 0f || e.ContactEvadeCooldown > 0f) continue;
                if (e.ContactDamage <= 0f || e.WarningKind == TelegraphWarningKind.RedDodge || e.WarningKind == TelegraphWarningKind.YellowParry) continue;
                float r = e.Radius + 1.05f;
                if ((e.transform.position - origin).sqrMagnitude <= r * r)
                {
                    e.ContactEvadeCooldown = 0.35f;
                    return true;
                }
            }

            return false;
        }

        private void TickFriendlyAlly(EnemyAgent ally, Vector3 playerPos, float dt)
        {
            ally.HideTelegraph();
            ally.FriendlyAttackTimer -= dt;
            ally.AnimPhase += dt * 7.5f;
            float hop = Mathf.Sin(ally.AnimPhase) * 0.06f;
            ally.transform.localScale = new Vector3(ally.BaseScale.x * (1f - hop), ally.BaseScale.y * (1f + hop), 1f);

            EnemyAgent target = FindNearestEnemy(ally.transform.position, 14f);
            if (target == null)
            {
                Vector3 toPlayer = playerPos - ally.transform.position;
                float pDist = toPlayer.magnitude;
                if (pDist > 3.2f)
                {
                    MoveAndFace(ally, toPlayer / pDist, ally.EffectiveMoveSpeed, dt);
                }
                return;
            }

            Vector3 toTarget = target.transform.position - ally.transform.position;
            float dist = toTarget.magnitude;
            Vector3 dir = dist > 0.02f ? toTarget / dist : Vector3.right;

            if (ally.IsBoss)
            {
                // KindHearted Boss escorts player, weaves toward threats, fires 3-bolt fan & bumps hostiles
                if (dist > 2.6f)
                {
                    Vector3 strafe = new Vector3(-dir.y, dir.x, 0f) * Mathf.Sin(Time.time * 1.4f + ally.NoiseSeed);
                    MoveAndFace(ally, (dir + strafe * 0.35f).normalized, ally.EffectiveMoveSpeed * 1.15f, dt);
                }
                else
                {
                    ally.SetFacingX(dir.x);
                }

                if (ally.FriendlyAttackTimer <= 0f)
                {
                    ally.FriendlyAttackTimer = 0.85f;
                    _projectileManager ??= GetComponent<ProjectileManager>() ?? FindObjectOfType<ProjectileManager>();
                    float dmg = Mathf.Max(8f, ally.ContactDamage * 1.4f);
                    if (_projectileManager != null)
                    {
                        for (int k = -1; k <= 1; k++)
                        {
                            Vector2 fanDir = Quaternion.Euler(0f, 0f, k * 14f) * (Vector2)dir;
                            _projectileManager.SpawnProjectile(ally.transform.position, fanDir, dmg, 0.10f, 1.6f, pierce: 1, appliesSlow: false, speed: 12f);
                        }
                    }
                    else
                    {
                        int hitDmg = Mathf.Max(6, Mathf.RoundToInt(dmg));
                        target.TakeDamage(hitDmg, ally.transform.position);
                        FloatingTextManager.Instance?.SpawnText(target.transform.position, hitDmg.ToString(), new Color(1f, 0.72f, 0.92f));
                    }
                }
                return;
            }

            if (ally.Archetype == EnemyArchetype.Shooter)
            {
                float moveSpeed = ally.EffectiveMoveSpeed;
                if (dist > 6.0f) MoveAndFace(ally, dir, moveSpeed, dt);
                else if (dist < 2.6f) MoveAndFace(ally, -dir, moveSpeed * 0.8f, dt);
                else ally.SetFacingX(dir.x);

                if (ally.FriendlyAttackTimer <= 0f)
                {
                    ally.FriendlyAttackTimer = Mathf.Max(0.75f, ally.AttackCooldown * 0.85f);
                    _projectileManager ??= GetComponent<ProjectileManager>() ?? FindObjectOfType<ProjectileManager>();
                    float dmg = Mathf.Max(5f, ally.ContactDamage * 0.95f);
                    if (_projectileManager != null)
                    {
                        _projectileManager.SpawnProjectile(ally.transform.position, dir, dmg, 0.08f, 1.5f, pierce: 1, appliesSlow: false, speed: 11f);
                    }
                    else
                    {
                        int hitDmg = Mathf.Max(4, Mathf.RoundToInt(dmg));
                        target.TakeDamage(hitDmg, ally.transform.position);
                    }
                }
                return;
            }

            // Regular melee KindHearted monster chases & bumps nearest hostile enemy
            float chaseSpeed = ally.EffectiveMoveSpeed * 1.18f;
            if (dist > 0.05f) MoveAndFace(ally, dir, chaseSpeed, dt);

            float hitRange = ally.Radius + target.Radius + 0.45f;
            if (dist <= hitRange && ally.FriendlyAttackTimer <= 0f)
            {
                ally.FriendlyAttackTimer = 0.65f;
                int hitDmg = Mathf.Max(4, Mathf.RoundToInt(ally.ContactDamage * 1.25f));
                target.TakeDamage(hitDmg, ally.transform.position);
                target.transform.position = ArenaBounds.ClampPlayable(target.transform.position + dir * 0.65f);
                VfxManager.Instance?.SpawnBurst(target.transform.position, new Color(1f, 0.62f, 0.88f), 4);
                FloatingTextManager.Instance?.SpawnText(target.transform.position, hitDmg.ToString(), new Color(1f, 0.72f, 0.92f));
            }
        }

        public void ClearAll(bool dropLoot = false)
        {
            for (int i = _activeEnemies.Count - 1; i >= 0; i--)
            {
                ReleaseAt(i, dropLoot);
            }
            for (int i = 0; i < _pendingSpawns.Count; i++)
            {
                if (_pendingSpawns[i].Marker != null) Destroy(_pendingSpawns[i].Marker);
            }
            _pendingSpawns.Clear();
            for (int i = 0; i < _enemyBullets.Count; i++)
            {
                if (_enemyBullets[i].View != null) Destroy(_enemyBullets[i].View);
            }
            _enemyBullets.Clear();
            ActiveBoss = null;
        }

        private void ReleaseAt(int index, bool dropLoot)
        {
            EnemyAgent enemy = _activeEnemies[index];
            _activeEnemies.RemoveAt(index);
            enemy.HideTelegraph();
            if (ActiveBoss == enemy) ActiveBoss = null;
            if (dropLoot && _dropManager != null)
            {
                if (enemy.Archetype == EnemyArchetype.Bomber && !enemy.DidExplode)
                {
                    TriggerBomberChainBlast(enemy);
                }

                Vector3 pos = enemy.transform.position;
                VfxManager.Instance?.SpawnBurst(
                    pos,
                    enemy.CarriesDiamond ? new Color(0.25f, 0.85f, 1f) : new Color(0.85f, 0.32f, 0.36f),
                    enemy.IsBoss ? 18 : 7);

                int coinDrop = enemy.IsBoss ? 15 : (enemy.Archetype == EnemyArchetype.ShieldElite ? 6 : 1);
                if (HardcoreMode) coinDrop = Mathf.Max(1, Mathf.RoundToInt(coinDrop * 1.5f));
                _dropManager.SpawnCoin(pos, coinDrop);

                int diamondDrop = enemy.BountyDiamonds > 0 ? enemy.BountyDiamonds : (enemy.CarriesDiamond ? 1 : 0);
                if (HardcoreMode && (enemy.IsBoss || enemy.Archetype == EnemyArchetype.ShieldElite)) diamondDrop++;
                if (diamondDrop > 0)
                {
                    _dropManager.SpawnDiamond(pos + new Vector3(0.25f, 0.25f, 0f), diamondDrop);
                }

                float luck = _player != null ? _player.Stats.Get(Core.StatType.Luck) : 0f;
                float heartChance = Mathf.Min(0.15f, 0.06f + luck * 0.003f);
                if (Random.value < heartChance)
                {
                    _dropManager.SpawnHeart(pos + new Vector3(-0.25f, 0.2f, 0f), 3);
                }
            }
            _pool.Release(enemy);
        }
    }
}
