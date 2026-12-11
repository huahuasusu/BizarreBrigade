using System.Collections.Generic;
using BizarreBrigade.Core;
using UnityEngine;
using UnityEngine.Pool;

namespace BizarreBrigade.Gameplay
{
    public sealed class ProjectileManager : MonoBehaviour
    {
        [SerializeField] private ProjectileAgent projectilePrefab;

        private readonly List<ProjectileAgent> _active = new List<ProjectileAgent>(128);
        private ObjectPool<ProjectileAgent> _pool;
        private EnemyManager _enemyManager;

        public int ActiveCount => _active.Count;

        public void Initialize(EnemyManager enemyManager)
        {
            _enemyManager = enemyManager;
            if (projectilePrefab == null)
            {
                var template = new GameObject("Projectile_RuntimeTemplate");
                template.SetActive(false);
                template.transform.SetParent(transform);
                var sr = template.AddComponent<SpriteRenderer>();
                sr.sprite = RuntimeSpriteFactory.GetPixelSprite(PixelSpriteKind.PlayerOrb);
                sr.sortingOrder = 6;
                projectilePrefab = template.AddComponent<ProjectileAgent>();
            }
            _pool = new ObjectPool<ProjectileAgent>(
                createFunc: () =>
                {
                    var p = Instantiate(projectilePrefab, transform);
                    var sr = p.GetComponent<SpriteRenderer>();
                    if (sr != null)
                    {
                        sr.sprite = RuntimeSpriteFactory.GetPixelSprite(PixelSpriteKind.PlayerOrb);
                        sr.sortingOrder = 6;
                    }
                    return p;
                },
                actionOnGet: p => p.gameObject.SetActive(true),
                actionOnRelease: p => p.gameObject.SetActive(false),
                actionOnDestroy: p => { if (p != null) Destroy(p.gameObject); },
                collectionCheck: false,
                defaultCapacity: 64,
                maxSize: 1024);
        }

        public void SpawnProjectile(
            Vector3 pos,
            Vector2 dir,
            float rawDmg,
            float critRate,
            float critDmg,
            int pierce,
            bool appliesSlow = false,
            float speed = 14f,
            ElementType element = ElementType.Physical,
            float anomalyBuildup = 0f,
            float anomalyProficiency = 0f,
            float lifetime = 2.5f)
        {
            if (projectilePrefab == null) return;
            ProjectileAgent proj = _pool.Get();
            proj.transform.position = pos;
            proj.ResetState(dir, rawDmg, critRate, critDmg, pierce, appliesSlow, lifetime: lifetime, speed: speed, element: element, anomalyBuildup: anomalyBuildup, anomalyProficiency: anomalyProficiency);
            var sr = proj.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.color = appliesSlow
                    ? new Color(0.55f, 0.92f, 1f, 1f)
                    : (anomalyBuildup > 0f && element != ElementType.Physical ? AnomalyState.GetElementColor(element) : Color.white);
            }
            _active.Add(proj);
            AudioManager.Instance?.Play(SfxKind.Shoot, 0.15f);
        }

        public void Tick(float dt)
        {
            var enemies = _enemyManager != null ? _enemyManager.ActiveEnemies : null;

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ProjectileAgent p = _active[i];
                p.LifeTimer -= dt;
                if (p.LifeTimer <= 0f)
                {
                    ReleaseAt(i);
                    continue;
                }

                p.transform.position += (Vector3)(p.Direction * (p.Speed * dt));

                if (enemies == null) continue;
                bool exhausted = false;

                for (int eIdx = 0; eIdx < enemies.Count; eIdx++)
                {
                    EnemyAgent enemy = enemies[eIdx];
                    if (enemy.IsDead || enemy.IsFriendlyKind) continue;

                    float hitR = enemy.Radius + 0.2f;
                    if ((enemy.transform.position - p.transform.position).sqrMagnitude <= hitR * hitR)
                    {
                        if (!p.CanHit(enemy.GetInstanceID())) continue;

                        var res = DamageCalculator.Resolve(new DamageRequest(
                            rawDamage: p.RawDamage,
                            critRate: p.CritRate,
                            critDamage: p.CritDamage,
                            canCrit: true,
                            canDodge: false));

                        if (!res.WasIgnored)
                        {
                            enemy.TakeDamage(res.FinalDamage, p.transform.position);
                            if (p.AppliesSlow) enemy.ApplySlow(2.0f);
                            if (p.AnomalyBuildup > 0f && !enemy.IsDead)
                            {
                                enemy.ApplyElementalBuildup(p.Element, p.AnomalyBuildup, p.AnomalyProficiency);
                            }
                            if (!enemy.IsDead && enemy.Anomaly.TryConsumeShockArc())
                            {
                                int shockArcDmg = Mathf.Max(2, Mathf.RoundToInt(res.FinalDamage * 0.40f));
                                enemy.TakeDamage(shockArcDmg, p.transform.position);
                                FloatingTextManager.Instance?.SpawnText(enemy.transform.position + Vector3.right * 0.25f, shockArcDmg.ToString(), AnomalyState.GetElementColor(ElementType.Electric));
                            }
                            if (enemy.Daze.HasDazeBar) _enemyManager.ApplyDaze(enemy, 3f);
                            AudioManager.Instance?.Play(res.IsCrit ? SfxKind.Crit : SfxKind.Hit, res.IsCrit ? 0.35f : 0.22f);
                            FloatingTextManager.Instance?.SpawnText(
                                enemy.transform.position,
                                res.IsCrit ? $"{res.FinalDamage}!" : res.FinalDamage.ToString(),
                                res.IsCrit ? new Color(1f, 0.85f, 0.2f) : Color.white,
                                isBig: res.IsCrit);
                        }

                        if (p.RemainingPierce <= 0)
                        {
                            exhausted = true;
                            break;
                        }
                        p.ConsumePierce();
                    }
                }

                if (exhausted)
                {
                    ReleaseAt(i);
                }
            }
        }

        public void ClearAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ReleaseAt(i);
            }
        }

        private void ReleaseAt(int index)
        {
            ProjectileAgent p = _active[index];
            _active.RemoveAt(index);
            _pool.Release(p);
        }
    }
}
