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
            public GameObject Marker;
        }

        private struct EnemyBullet
        {
            public Vector3 Direction;
            public float Speed;
            public float Damage;
            public float Life;
            public GameObject View;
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

        public IReadOnlyList<EnemyAgent> ActiveEnemies => _activeEnemies;
        public int ActiveCount => _activeEnemies.Count;
        public EnemyAgent ActiveBoss { get; private set; }
        public event Action<bool> OnEnemyKilled; // param: isBoss
        public event Action<EnemyAgent> OnEnemyDefeated;

        public void Initialize(PlayerController player, DropManager dropManager)
        {
            _player = player;
            _dropManager = dropManager;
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

        public bool SpawnFromConfig(EnemyConfigDto cfg, int wave, bool immediate = false, string bossNameOverride = null, bool? forceDiamond = null)
        {
            if (cfg == null) return TrySpawnAroundPlayer(immediate: immediate, forceDiamond: forceDiamond);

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
                projectileSpeed: cfg.projectileSpeed);
        }

        public bool TrySpawnAroundPlayer(int hp = 25, float speed = 2.4f, float contactDmg = 8f, bool immediate = false, bool isBoss = false, string bossName = "暗影梦魇", bool? forceDiamond = null)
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
                projectileSpeed: 5.8f);
        }

        private bool TrySpawnInternal(
            int hp, float speed, float contactDmg, bool immediate, bool isBoss, string bossName, bool? forceDiamond,
            EnemyArchetype archetype, PixelSpriteKind spriteKind, float radius, float scale,
            int rewardScore, int bountyDiamonds, float frontDamageReduction, float attackCooldown, float projectileSpeed)
        {
            if (_activeEnemies.Count + _pendingSpawns.Count >= MaxActiveEnemies || _player == null || enemyPrefab == null)
                return false;

            bool carriesDiamond = !isBoss && (forceDiamond ?? (bountyDiamonds > 0 || Random.value < 0.08f));
            Vector2 offset = Random.insideUnitCircle.normalized * spawnRadius;
            Vector3 pos = ArenaBounds.ClampPlayable(_player.transform.position + (Vector3)offset);

            var pending = new PendingSpawn
            {
                Position = pos,
                Timer = 0.55f,
                HP = hp,
                Speed = speed,
                ContactDamage = contactDmg,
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
                p.FrontDamageReduction, p.AttackCooldown, p.ProjectileSpeed);
            _activeEnemies.Add(enemy);
            if (p.IsBoss) ActiveBoss = enemy;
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
                Vector3 toPlayer = playerPos - enemy.transform.position;
                float distSq = toPlayer.sqrMagnitude;
                float dist = distSq > 0.0001f ? Mathf.Sqrt(distSq) : 0f;
                Vector3 dirToPlayer = dist > 0.0001f ? toPlayer / dist : Vector3.right;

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

                if (enemy.IsDead) continue;

                float hitR = enemy.Radius + 0.4f;
                if ((playerPos - enemy.transform.position).sqrMagnitude <= hitR * hitR)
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
                if (Random.value < 0.25f)
                {
                    enemy.RecoverTimer = Random.Range(0.18f, 0.36f);
                    return;
                }
            }

            enemy.AnimPhase += dt * 7.2f;
            float hopPulse = Mathf.Abs(Mathf.Sin(enemy.AnimPhase));
            float speedMul = 0.58f + 0.72f * hopPulse;
            Vector3 perp = new Vector3(-dirToPlayer.y, dirToPlayer.x, 0f) * enemy.StrafeSign;
            float weave = Mathf.Sin(Time.time * 2.1f + enemy.NoiseSeed) * 0.34f;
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
                Vector3 pos = enemy.transform.position;
                enemy.ShowTelegraphLine(pos, ArenaBounds.ClampPlayable(pos + enemy.LockedActionDir * 5.2f), new Color(1f, 0.78f, 0.22f, 0.9f));
                // Crouch & coil before dashing
                enemy.transform.localScale = new Vector3(enemy.BaseScale.x * 0.85f, enemy.BaseScale.y * 1.15f, 1f);
                if (enemy.TelegraphTimer <= 0f)
                {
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
                enemy.TelegraphTimer = 0.65f;
                enemy.SetFacingX(dirToPlayer.x);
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

            Vector3 strafe = new Vector3(-dirToPlayer.y, dirToPlayer.x, 0f) * enemy.StrafeSign;
            if (dist > 7.2f)
            {
                MoveAndFace(enemy, (dirToPlayer + strafe * 0.25f).normalized, enemy.EffectiveMoveSpeed, dt);
            }
            else if (dist < 3.4f)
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
                float totalFuse = enemy.AttackCooldown > 0.1f ? enemy.AttackCooldown : 0.85f;
                float progress = 1f - Mathf.Clamp01(enemy.TelegraphTimer / totalFuse);
                float swell = 1f + progress * 0.42f + Mathf.Sin(Time.time * 26f) * 0.06f;
                enemy.transform.localScale = enemy.BaseScale * swell;

                float blastRadius = enemy.ProjectileSpeed > 0.5f ? enemy.ProjectileSpeed : 2.6f;
                float pulse = Mathf.PingPong(Time.time * 8f, 1f);
                enemy.ShowTelegraphCircle(enemy.transform.position, blastRadius, Color.Lerp(new Color(1f, 0.28f, 0.12f, 0.9f), Color.white, pulse * 0.5f));
                if (enemy.TelegraphTimer <= 0f)
                {
                    enemy.HideTelegraph();
                    Vector3 center = enemy.transform.position;
                    if ((_player.transform.position - center).sqrMagnitude <= blastRadius * blastRadius)
                    {
                        _player.ReceiveDamage(enemy.ContactDamage * 2.2f);
                    }
                    VfxManager.Instance?.SpawnBurst(center, new Color(1f, 0.45f, 0.15f), 14);
                    enemy.DidExplode = true;
                    enemy.TakeDamage(999999);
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
                enemy.TelegraphTimer = enemy.AttackCooldown > 0.1f ? enemy.AttackCooldown : 0.85f;
            }
        }

        private void TickShieldElite(EnemyAgent enemy, Vector3 dirToPlayer, float dist, float dt)
        {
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
                float offsetDeg = (enemy.AttackStep % 2 == 0) ? 0f : 45f;
                enemy.AttackStep++;
                FireRadialBullets(enemy.transform.position, 4, enemy.ProjectileSpeed, enemy.ContactDamage * 0.85f, offsetDeg);
            }
        }

        private void TickBoss(EnemyAgent enemy, Vector3 dirToPlayer, float dist, float dt)
        {
            bool enraged = enemy.CurrentHP <= enemy.MaxHP * 0.5f;
            float speedMul = enraged ? 1.28f : 1.0f;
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
                if (enemy.AttackStep % 2 == 0)
                {
                    int ringCount = enraged ? 12 : 9;
                    FireRadialBullets(enemy.transform.position, ringCount, enemy.ProjectileSpeed, enemy.ContactDamage * 0.85f, enemy.AttackStep * 18f);
                }
                else
                {
                    FireFanBullets(enemy.transform.position, dirToPlayer, enraged ? 5 : 3, 52f, enemy.ProjectileSpeed * 1.15f, enemy.ContactDamage * 0.9f);
                }
                enemy.AttackStep++;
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
                if (other == deadBomber || other.IsDead) continue;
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
                if (e.IsDead) continue;
                float dSq = (e.transform.position - origin).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = e;
                }
            }
            return best;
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
                _dropManager.SpawnCoin(pos, coinDrop);

                int diamondDrop = enemy.BountyDiamonds > 0 ? enemy.BountyDiamonds : (enemy.CarriesDiamond ? 1 : 0);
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
