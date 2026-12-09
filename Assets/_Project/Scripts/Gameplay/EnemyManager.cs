using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;
using Random = UnityEngine.Random;

namespace BizarreBrigade.Gameplay
{
    /// <summary>
    /// Centralized enemy pool & batch updater with ground spawn warnings,
    /// Boss radial bullet patterns, and MAX_ACTIVE_ENEMIES = 250 cap.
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

        public bool TrySpawnAroundPlayer(int hp = 25, float speed = 2.4f, float contactDmg = 8f, bool immediate = false, bool isBoss = false, string bossName = "暗影梦魇", bool? forceDiamond = null)
        {
            if (_activeEnemies.Count + _pendingSpawns.Count >= MaxActiveEnemies || _player == null || enemyPrefab == null)
                return false;

            bool carriesDiamond = !isBoss && (forceDiamond ?? Random.value < 0.08f);
            Vector2 offset = Random.insideUnitCircle.normalized * spawnRadius;
            Vector3 pos = ArenaBounds.ClampPlayable(_player.transform.position + (Vector3)offset);

            if (immediate)
            {
                SpawnImmediate(pos, hp, speed, contactDmg, isBoss, bossName, carriesDiamond);
                return true;
            }

            var marker = new GameObject("SpawnWarning");
            marker.transform.SetParent(transform);
            marker.transform.position = pos;
            var sr = marker.AddComponent<SpriteRenderer>();
            sr.sprite = _warningSprite;
            sr.sortingOrder = 1;

            _pendingSpawns.Add(new PendingSpawn
            {
                Position = pos,
                Timer = 0.55f,
                HP = hp,
                Speed = speed,
                ContactDamage = contactDmg,
                IsBoss = isBoss,
                CarriesDiamond = carriesDiamond,
                BossName = bossName,
                Marker = marker
            });
            return true;
        }

        private void SpawnImmediate(Vector3 pos, int hp, float speed, float contactDmg, bool isBoss, string bossName, bool carriesDiamond)
        {
            EnemyAgent enemy = _pool.Get();
            enemy.transform.position = pos;
            enemy.ResetState(hp, speed, contactDmg, isBoss, bossName, carriesDiamond);
            _activeEnemies.Add(enemy);
            if (isBoss) ActiveBoss = enemy;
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
                    ReleaseAt(i, dropLoot: true);
                    OnEnemyKilled?.Invoke(wasBoss);
                    continue;
                }

                enemy.TickVisual(dt);
                Vector3 toPlayer = playerPos - enemy.transform.position;
                float distSq = toPlayer.sqrMagnitude;

                if (distSq > 0.001f)
                {
                    float invDist = 1f / Mathf.Sqrt(distSq);
                    enemy.transform.position += toPlayer * (invDist * enemy.EffectiveMoveSpeed * dt);
                    enemy.SetFacingX(toPlayer.x);
                }

                float hitR = enemy.Radius + 0.4f;
                if (distSq <= hitR * hitR)
                {
                    _player.ReceiveDamage(enemy.ContactDamage);
                }

                if (enemy.IsBoss)
                {
                    enemy.ShootTimer -= dt;
                    if (enemy.ShootTimer <= 0f)
                    {
                        enemy.ShootTimer = 1.7f;
                        FireRadialBullets(enemy.transform.position, 10, 5.8f, enemy.ContactDamage * 0.85f);
                    }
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
                    SpawnImmediate(p.Position, p.HP, p.Speed, p.ContactDamage, p.IsBoss, p.BossName, p.CarriesDiamond);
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

        private void FireRadialBullets(Vector3 origin, int count, float speed, float dmg)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = (360f / count) * i * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                var go = new GameObject("EnemyBullet");
                go.transform.SetParent(transform);
                go.transform.position = origin;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _enemyBulletSprite;
                sr.sortingOrder = 6;

                _enemyBullets.Add(new EnemyBullet
                {
                    Direction = dir,
                    Speed = speed,
                    Damage = dmg,
                    Life = 3.5f,
                    View = go
                });
            }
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
            if (ActiveBoss == enemy) ActiveBoss = null;
            if (dropLoot && _dropManager != null)
            {
                Vector3 pos = enemy.transform.position;
                VfxManager.Instance?.SpawnBurst(
                    pos,
                    enemy.CarriesDiamond ? new Color(0.25f, 0.85f, 1f) : new Color(0.85f, 0.32f, 0.36f),
                    enemy.IsBoss ? 18 : 7);
                _dropManager.SpawnCoin(pos, enemy.IsBoss ? 15 : 1);

                if (enemy.CarriesDiamond)
                {
                    _dropManager.SpawnDiamond(pos + new Vector3(0.25f, 0.25f, 0f), 1);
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
