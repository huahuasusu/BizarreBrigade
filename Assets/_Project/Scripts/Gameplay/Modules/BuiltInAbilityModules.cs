using System.Collections.Generic;
using BizarreBrigade.Core;
using UnityEngine;

namespace BizarreBrigade.Gameplay.Modules
{
    internal static class ModuleCombatHelper
    {
        public static void DealResolvedDamage(EnemyAgent enemy, float rawDmg, float critRate, float critDmg, Vector3 sourcePos, Color? textColor = null)
        {
            if (enemy == null || enemy.IsDead) return;
            var res = DamageCalculator.Resolve(new DamageRequest(rawDmg, critRate, critDmg));
            if (res.WasIgnored) return;

            enemy.TakeDamage(res.FinalDamage, sourcePos);
            FloatingTextManager.Instance?.SpawnText(
                enemy.transform.position,
                res.IsCrit ? $"{res.FinalDamage}!" : res.FinalDamage.ToString(),
                res.IsCrit ? new Color(1f, 0.85f, 0.2f) : (textColor ?? Color.white),
                isBig: res.IsCrit);
        }

        public static void SpawnTransientLine(Vector3[] points, Color color, float width, float duration)
        {
            if (points == null || points.Length < 2) return;
            var go = new GameObject("ModuleLineVFX");
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = points.Length;
            lr.SetPositions(points);
            lr.startWidth = width;
            lr.endWidth = width * 0.5f;
            lr.sortingOrder = 8;
            lr.material = new Material(Shader.Find("Sprites/Default"));
            lr.startColor = color;
            lr.endColor = color;
            Object.Destroy(go, duration);
        }
    }

    [AbilityModule("single_orb", "单发追踪法球", ModuleCategory.Attack, "向最近敌人发射 1 颗法球")]
    [ModuleParam("pierce", "穿透次数", ModuleParamType.Int, 0f)]
    [ModuleParam("appliesSlow", "是否附带减速(0/1)", ModuleParamType.Bool, 0f)]
    [ModuleParam("speed", "弹幕速度", ModuleParamType.Float, 14f)]
    public sealed class SingleOrbAttackModule : AbilityModuleBase
    {
        public override bool TryExecuteAttack(AbilityContext ctx)
        {
            if (ctx.ProjectileManager == null || ctx.TargetEnemy == null || ctx.OwnerTransform == null) return false;
            Vector2 dir = (ctx.TargetEnemy.transform.position - ctx.OwnerTransform.position).normalized;
            int pierce = ctx.Config.GetInt("pierce", 0) + (ctx.Player != null ? ctx.Player.Stats.GetInt(StatType.Pierce) : 0);
            bool slow = ctx.Config.GetFloat("appliesSlow", 0f) > 0.5f;
            float speed = ctx.Config.GetFloat("speed", 14f);
            ctx.ProjectileManager.SpawnProjectile(ctx.OwnerTransform.position, dir, ctx.BaseDamage, ctx.CritRate, ctx.CritDamage, pierce, slow, speed);
            return true;
        }
    }

    [AbilityModule("fan_spread", "扇形多发散射", ModuleCategory.Attack, "按散射总角齐射多发投射物")]
    [ModuleParam("count", "弹幕数量", ModuleParamType.Int, 3f)]
    [ModuleParam("spreadDeg", "总散射角度", ModuleParamType.Float, 30f)]
    [ModuleParam("pierce", "额外穿透", ModuleParamType.Int, 0f)]
    [ModuleParam("appliesSlow", "是否减速(0/1)", ModuleParamType.Bool, 0f)]
    public sealed class FanSpreadAttackModule : AbilityModuleBase
    {
        public override bool TryExecuteAttack(AbilityContext ctx)
        {
            if (ctx.ProjectileManager == null || ctx.TargetEnemy == null || ctx.OwnerTransform == null) return false;
            int count = Mathf.Max(1, ctx.Config.GetInt("count", 3));
            float spread = ctx.Config.GetFloat("spreadDeg", 30f);
            int pierce = ctx.Config.GetInt("pierce", 0) + (ctx.Player != null ? ctx.Player.Stats.GetInt(StatType.Pierce) : 0);
            bool slow = ctx.Config.GetFloat("appliesSlow", 0f) > 0.5f;
            Vector2 baseDir = (ctx.TargetEnemy.transform.position - ctx.OwnerTransform.position).normalized;
            float step = count > 1 ? spread / (count - 1) : 0f;

            for (int i = 0; i < count; i++)
            {
                float angle = count > 1 ? (-spread * 0.5f + i * step) : 0f;
                Vector2 dir = Quaternion.Euler(0f, 0f, angle) * baseDir;
                ctx.ProjectileManager.SpawnProjectile(ctx.OwnerTransform.position, dir, ctx.BaseDamage, ctx.CritRate, ctx.CritDamage, pierce, slow);
            }
            return true;
        }
    }

    [AbilityModule("chain_lightning", "连锁闪电链", ModuleCategory.Attack, "命中首目标后在敌人间弹跳连锁电击")]
    [ModuleParam("bounces", "最大弹跳次数", ModuleParamType.Int, 3f)]
    [ModuleParam("range", "跳跃搜索半径", ModuleParamType.Float, 4.2f)]
    [ModuleParam("decay", "每次弹跳保留倍率", ModuleParamType.Float, 0.8f)]
    public sealed class ChainLightningAttackModule : AbilityModuleBase
    {
        public override bool TryExecuteAttack(AbilityContext ctx)
        {
            if (ctx.EnemyManager == null || ctx.TargetEnemy == null || ctx.OwnerTransform == null) return false;
            int bounces = Mathf.Clamp(ctx.Config.GetInt("bounces", 3), 1, 10);
            float jumpRangeSq = Mathf.Pow(Mathf.Max(1f, ctx.Config.GetFloat("range", 4.2f)), 2f);
            float decay = Mathf.Clamp(ctx.Config.GetFloat("decay", 0.8f), 0.2f, 1.5f);

            var hitSet = new HashSet<int>();
            var linePoints = new List<Vector3>(bounces + 1) { ctx.OwnerTransform.position };
            EnemyAgent current = ctx.TargetEnemy;
            float dmg = ctx.BaseDamage;

            for (int b = 0; b < bounces && current != null && !current.IsDead; b++)
            {
                hitSet.Add(current.GetInstanceID());
                linePoints.Add(current.transform.position);
                ModuleCombatHelper.DealResolvedDamage(current, dmg, ctx.CritRate, ctx.CritDamage, linePoints[linePoints.Count - 2], new Color(0.45f, 0.92f, 1f));
                dmg *= decay;

                EnemyAgent next = null;
                float bestDistSq = jumpRangeSq;
                var all = ctx.EnemyManager.ActiveEnemies;
                for (int i = 0; i < all.Count; i++)
                {
                    EnemyAgent candidate = all[i];
                    if (candidate.IsDead || hitSet.Contains(candidate.GetInstanceID())) continue;
                    float dSq = (candidate.transform.position - current.transform.position).sqrMagnitude;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        next = candidate;
                    }
                }
                current = next;
            }

            ModuleCombatHelper.SpawnTransientLine(linePoints.ToArray(), new Color(0.45f, 0.92f, 1f, 0.95f), 0.14f, 0.14f);
            AudioManager.Instance?.Play(SfxKind.Crit, 0.25f);
            return true;
        }
    }

    [AbilityModule("piercing_laser", "直线贯穿激光", ModuleCategory.Attack, "瞬发全穿透高能光束横扫整条射线")]
    [ModuleParam("length", "激光长度", ModuleParamType.Float, 9.5f)]
    [ModuleParam("width", "判定宽度", ModuleParamType.Float, 0.65f)]
    public sealed class PiercingLaserAttackModule : AbilityModuleBase
    {
        public override bool TryExecuteAttack(AbilityContext ctx)
        {
            if (ctx.EnemyManager == null || ctx.TargetEnemy == null || ctx.OwnerTransform == null) return false;
            float length = Mathf.Max(2f, ctx.Config.GetFloat("length", 9.5f));
            float halfW = Mathf.Max(0.2f, ctx.Config.GetFloat("width", 0.65f) * 0.5f);
            Vector3 start = ctx.OwnerTransform.position;
            Vector3 dir = (ctx.TargetEnemy.transform.position - start).normalized;
            Vector3 end = start + dir * length;

            var enemies = ctx.EnemyManager.ActiveEnemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyAgent e = enemies[i];
                if (e.IsDead) continue;
                Vector3 toE = e.transform.position - start;
                float proj = Vector3.Dot(toE, dir);
                if (proj < -0.2f || proj > length) continue;
                Vector3 closest = start + dir * proj;
                float r = halfW + e.Radius;
                if ((e.transform.position - closest).sqrMagnitude <= r * r)
                {
                    ModuleCombatHelper.DealResolvedDamage(e, ctx.BaseDamage, ctx.CritRate, ctx.CritDamage, start, new Color(1f, 0.45f, 0.95f));
                }
            }

            ModuleCombatHelper.SpawnTransientLine(new[] { start, end }, new Color(1f, 0.4f, 0.95f, 0.92f), halfW * 0.9f, 0.12f);
            AudioManager.Instance?.Play(SfxKind.Shoot, 0.28f);
            return true;
        }
    }

    [AbilityModule("melee_cleave", "近战重击挥砍", ModuleCategory.Attack, "贴身追击斩击并击退敌人")]
    [ModuleParam("range", "近战距离", ModuleParamType.Float, 1.6f)]
    [ModuleParam("knockback", "击退距离", ModuleParamType.Float, 0.55f)]
    [ModuleParam("appliesSlow", "冰霜减速(0/1)", ModuleParamType.Bool, 0f)]
    public sealed class MeleeCleaveAttackModule : AbilityModuleBase
    {
        public override bool TryExecuteAttack(AbilityContext ctx)
        {
            if (ctx.EnemyManager == null || ctx.OwnerTransform == null) return false;
            float range = Mathf.Max(0.8f, ctx.Config.GetFloat("range", 1.6f));
            EnemyAgent target = ctx.EnemyManager.FindNearestEnemy(ctx.OwnerTransform.position, range);
            if (target == null) return false;

            float knock = ctx.Config.GetFloat("knockback", 0.55f);
            bool slow = ctx.Config.GetFloat("appliesSlow", 0f) > 0.5f;
            ModuleCombatHelper.DealResolvedDamage(target, ctx.BaseDamage, ctx.CritRate, ctx.CritDamage, ctx.OwnerTransform.position);
            if (slow) target.ApplySlow(2.0f);
            Vector3 pushDir = (target.transform.position - ctx.OwnerTransform.position).normalized;
            target.ApplyKnockback(pushDir * (knock * 6.0f), massIgnore: 0.10f, stackCap: 11f);
            return true;
        }
    }

    [AbilityModule("orbit_satellite", "环绕卫星护刃", ModuleCategory.Passive, "在自身周围生成持续旋转的卫星体碰撞杀敌")]
    [ModuleParam("count", "卫星数量", ModuleParamType.Int, 2f)]
    [ModuleParam("radius", "环绕半径", ModuleParamType.Float, 1.8f)]
    [ModuleParam("orbitSpeed", "旋转角速度", ModuleParamType.Float, 220f)]
    [ModuleParam("damageScale", "碰撞伤害倍率", ModuleParamType.Float, 0.7f)]
    public sealed class OrbitSatelliteModule : AbilityModuleBase
    {
        private readonly List<GameObject> _orbitViews = new List<GameObject>();

        public override void OnTick(AbilityContext ctx)
        {
            if (ctx.OwnerTransform == null || ctx.EnemyManager == null) return;
            int count = Mathf.Clamp(ctx.Config.GetInt("count", 2), 1, 6);
            float radius = Mathf.Max(0.8f, ctx.Config.GetFloat("radius", 1.8f));
            float speed = ctx.Config.GetFloat("orbitSpeed", 220f);
            float dmgScale = Mathf.Max(0.1f, ctx.Config.GetFloat("damageScale", 0.7f));

            EnsureViews(count);
            float baseAngle = ctx.GetState("angle") + speed * ctx.DeltaTime;
            ctx.SetState("angle", baseAngle);
            float hitCooldown = ctx.GetState("hitCd") - ctx.DeltaTime;

            bool dealtHit = false;
            var enemies = ctx.EnemyManager.ActiveEnemies;
            for (int i = 0; i < count; i++)
            {
                float rad = (baseAngle + (360f / count) * i) * Mathf.Deg2Rad;
                Vector3 pos = ctx.OwnerTransform.position + new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * radius;
                _orbitViews[i].transform.position = pos;

                if (hitCooldown > 0f) continue;
                for (int e = 0; e < enemies.Count; e++)
                {
                    EnemyAgent enemy = enemies[e];
                    if (enemy.IsDead) continue;
                    float hitR = enemy.Radius + 0.35f;
                    if ((enemy.transform.position - pos).sqrMagnitude <= hitR * hitR)
                    {
                        float dmg = Mathf.Max(4f, ctx.BaseDamage * dmgScale);
                        ModuleCombatHelper.DealResolvedDamage(enemy, dmg, ctx.CritRate, ctx.CritDamage, ctx.OwnerTransform.position, new Color(0.6f, 0.95f, 1f));
                        dealtHit = true;
                        break;
                    }
                }
            }
            ctx.SetState("hitCd", dealtHit ? 0.25f : hitCooldown);
        }

        public override void OnCleanup(AbilityContext ctx)
        {
            for (int i = 0; i < _orbitViews.Count; i++)
            {
                if (_orbitViews[i] != null) Object.Destroy(_orbitViews[i]);
            }
            _orbitViews.Clear();
        }

        private void EnsureViews(int count)
        {
            while (_orbitViews.Count < count)
            {
                var go = new GameObject("OrbitSatellite");
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = RuntimeSpriteFactory.GetPixelSprite(PixelSpriteKind.PlayerOrb);
                sr.color = new Color(0.55f, 0.95f, 1f, 0.95f);
                sr.sortingOrder = 6;
                go.transform.localScale = Vector3.one * 1.15f;
                _orbitViews.Add(go);
            }
        }
    }

    [AbilityModule("launch_whirlwind", "敲飞旋风斩", ModuleCategory.Launch, "被敲飞高速自转期间持续挥出旋风斩弧光")]
    [ModuleParam("interval", "挥砍间隔(秒)", ModuleParamType.Float, 0.06f)]
    [ModuleParam("radius", "斩击半径", ModuleParamType.Float, 2.1f)]
    [ModuleParam("damageScale", "单次伤害倍率", ModuleParamType.Float, 0.35f)]
    [ModuleParam("knockback", "击退距离", ModuleParamType.Float, 0.45f)]
    [ModuleParam("appliesSlow", "冰霜减速(0/1)", ModuleParamType.Bool, 0f)]
    public sealed class LaunchWhirlwindModule : AbilityModuleBase
    {
        public override bool TryExecuteLaunchTick(AbilityContext ctx)
        {
            if (ctx.Companion == null || ctx.EnemyManager == null || ctx.OwnerTransform == null) return false;
            float interval = Mathf.Max(0.03f, ctx.Config.GetFloat("interval", 0.06f));
            float radius = Mathf.Max(0.8f, ctx.Config.GetFloat("radius", 2.1f));
            float dmgScale = Mathf.Max(0.1f, ctx.Config.GetFloat("damageScale", 0.35f));
            float knockback = ctx.Config.GetFloat("knockback", 0.45f);
            bool slow = ctx.Config.GetFloat("appliesSlow", 0f) > 0.5f;

            ctx.Companion.LaunchEffectTimer -= ctx.DeltaTime;
            while (ctx.Companion.LaunchEffectTimer <= 0f)
            {
                ctx.Companion.LaunchEffectTimer += interval;
                SpawnSlashArc(ctx.OwnerTransform.position, ctx.Companion.LaunchAngleDeg);
                float radiusSq = radius * radius;
                var enemies = ctx.EnemyManager.ActiveEnemies;
                for (int i = 0; i < enemies.Count; i++)
                {
                    EnemyAgent enemy = enemies[i];
                    if (enemy.IsDead) continue;
                    Vector3 toEnemy = enemy.transform.position - ctx.OwnerTransform.position;
                    if (toEnemy.sqrMagnitude > radiusSq) continue;
                    ModuleCombatHelper.DealResolvedDamage(enemy, ctx.BaseDamage * dmgScale, ctx.CritRate, ctx.CritDamage, ctx.OwnerTransform.position, new Color(1f, 0.7f, 0.4f));
                    if (slow) enemy.ApplySlow(2.0f);
                    if (toEnemy.sqrMagnitude > 0.01f) enemy.ApplyKnockback(toEnemy.normalized * (knockback * 3.0f), massIgnore: 0f, stackCap: 8.5f);
                }
                ctx.Companion.LaunchAngleDeg += 54f;
            }
            return true;
        }

        private static void SpawnSlashArc(Vector3 center, float angleDeg)
        {
            var go = new GameObject("WhirlwindSlashVFX");
            float rad = angleDeg * Mathf.Deg2Rad;
            go.transform.position = center + new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * 1.15f;
            go.transform.rotation = Quaternion.Euler(0f, 0f, angleDeg - 90f);
            go.transform.localScale = new Vector3(1.6f, 1.3f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = RuntimeSpriteFactory.GetPixelSprite(PixelSpriteKind.SlashArc);
            sr.color = new Color(1f, 0.78f, 0.35f, 0.9f);
            sr.sortingOrder = 7;
            Object.Destroy(go, 0.14f);
        }
    }

    [AbilityModule("launch_spiral_nova", "敲飞螺旋法球", ModuleCategory.Launch, "被敲飞旋转期间沿连续步进角扫出螺旋弹幕")]
    [ModuleParam("interval", "发射间隔(秒)", ModuleParamType.Float, 0.015f)]
    [ModuleParam("angleStep", "步进角度", ModuleParamType.Float, 16.2f)]
    [ModuleParam("damageScale", "单颗伤害倍率", ModuleParamType.Float, 0.26f)]
    [ModuleParam("orbSpeed", "弹幕飞速", ModuleParamType.Float, 12.5f)]
    [ModuleParam("pierce", "穿透次数", ModuleParamType.Int, 1f)]
    [ModuleParam("appliesSlow", "冰霜减速(0/1)", ModuleParamType.Bool, 0f)]
    public sealed class LaunchSpiralNovaModule : AbilityModuleBase
    {
        public override bool TryExecuteLaunchTick(AbilityContext ctx)
        {
            if (ctx.Companion == null || ctx.ProjectileManager == null || ctx.OwnerTransform == null) return false;
            float interval = Mathf.Max(0.01f, ctx.Config.GetFloat("interval", 0.015f));
            float stepDeg = ctx.Config.GetFloat("angleStep", 16.2f);
            float dmgScale = Mathf.Max(0.08f, ctx.Config.GetFloat("damageScale", 0.26f));
            float speed = ctx.Config.GetFloat("orbSpeed", 12.5f);
            int pierce = ctx.Config.GetInt("pierce", 1);
            bool slow = ctx.Config.GetFloat("appliesSlow", 0f) > 0.5f;

            ctx.Companion.LaunchEffectTimer -= ctx.DeltaTime;
            while (ctx.Companion.LaunchEffectTimer <= 0f)
            {
                ctx.Companion.LaunchEffectTimer += interval;
                float rad = ctx.Companion.LaunchAngleDeg * Mathf.Deg2Rad;
                ctx.ProjectileManager.SpawnProjectile(
                    ctx.OwnerTransform.position,
                    new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)),
                    ctx.BaseDamage * dmgScale,
                    ctx.CritRate,
                    ctx.CritDamage,
                    pierce,
                    slow,
                    speed);
                ctx.Companion.LaunchAngleDeg += stepDeg;
            }
            return true;
        }
    }

    [AbilityModule("shadow_blink", "暗影瞬移突袭", ModuleCategory.Passive, "追击较远敌人时直接瞬移到敌人身侧")]
    [ModuleParam("cooldown", "瞬移冷却(秒)", ModuleParamType.Float, 2.2f)]
    [ModuleParam("minDist", "最小触发距", ModuleParamType.Float, 2.6f)]
    [ModuleParam("maxDist", "最大搜索距", ModuleParamType.Float, 8.5f)]
    public sealed class ShadowBlinkModule : AbilityModuleBase
    {
        public override void OnTick(AbilityContext ctx)
        {
            if (ctx.Companion == null || ctx.Companion.BumpActiveTimer > 0f || ctx.EnemyManager == null || ctx.OwnerTransform == null) return;
            float timer = ctx.GetState("cd") - ctx.DeltaTime;
            if (timer > 0f) { ctx.SetState("cd", timer); return; }

            float maxD = ctx.Config.GetFloat("maxDist", 8.5f);
            float minD = ctx.Config.GetFloat("minDist", 2.6f);
            EnemyAgent target = ctx.EnemyManager.FindNearestEnemy(ctx.OwnerTransform.position, maxD);
            if (target == null) return;

            float dSq = (target.transform.position - ctx.OwnerTransform.position).sqrMagnitude;
            if (dSq > minD * minD)
            {
                VfxManager.Instance?.SpawnBurst(ctx.OwnerTransform.position, new Color(0.65f, 0.25f, 0.95f), 5);
                Vector3 blinkSpot = target.transform.position + (Vector3)(Random.insideUnitCircle.normalized * 0.9f);
                ctx.OwnerTransform.position = ArenaBounds.ClampPlayable(blinkSpot);
                VfxManager.Instance?.SpawnBurst(ctx.OwnerTransform.position, new Color(0.85f, 0.45f, 1f), 5);
                ctx.SetState("cd", ctx.Config.GetFloat("cooldown", 2.2f));
            }
        }
    }

    [AbilityModule("periodic_drop_currency", "定时掉落指定货币", ModuleCategory.Trigger, "战斗中每隔 N 秒自动在脚下掉落任意注册表货币")]
    [ModuleParam("interval", "掉落间隔(秒)", ModuleParamType.Float, 6.0f)]
    [ModuleParam("amount", "每次掉落数量", ModuleParamType.Int, 1f)]
    [ModuleParam("currencyId", "货币 ID", ModuleParamType.CurrencyId, 0f, "gold")]
    public sealed class PeriodicDropCurrencyModule : AbilityModuleBase
    {
        public override void OnTick(AbilityContext ctx)
        {
            if (ctx.DropManager == null || ctx.OwnerTransform == null) return;
            float interval = Mathf.Max(1f, ctx.Config.GetFloat("interval", 6f));
            float timer = ctx.GetState("timer") + ctx.DeltaTime;
            if (timer >= interval)
            {
                timer -= interval;
                string cid = ctx.Config.GetString("currencyId", "gold");
                int amt = Mathf.Max(1, ctx.Config.GetInt("amount", 1));
                ctx.DropManager.SpawnCurrency(cid, ctx.OwnerTransform.position, amt);
            }
            ctx.SetState("timer", timer);
        }
    }

    [AbilityModule("on_kill_stack", "击杀成长叠层", ModuleCategory.Trigger, "每击杀 N 只怪永久提升玩家指定属性（支持自定义属性）")]
    [ModuleParam("killsPerStack", "每叠层所需击杀", ModuleParamType.Int, 10f)]
    [ModuleParam("bonusPerStack", "每层属性增幅", ModuleParamType.Float, 0.02f)]
    [ModuleParam("statId", "目标属性 ID", ModuleParamType.StatKey, 0f, "DamagePct")]
    public sealed class OnKillStackStatModule : AbilityModuleBase
    {
        public override void OnKillEnemy(AbilityContext ctx, EnemyAgent killed)
        {
            if (ctx.Player == null) return;
            int req = Mathf.Max(1, ctx.Config.GetInt("killsPerStack", 10));
            float count = ctx.GetState("kills") + 1f;
            if (count >= req)
            {
                count -= req;
                string statId = ctx.Config.GetString("statId", "DamagePct");
                float bonus = ctx.Config.GetFloat("bonusPerStack", 0.02f);
                ctx.Player.Stats.AddStatModifierByKey(statId, ModifierType.Percent, bonus, this);
                FloatingTextManager.Instance?.SpawnText(ctx.Player.transform.position + Vector3.up * 0.6f, $"{statId}+{bonus * 100f:F0}%", new Color(0.8f, 0.6f, 1f), false);
            }
            ctx.SetState("kills", count);
        }
    }

    [AbilityModule("wave_end_income", "波末固定产币", ModuleCategory.Trigger, "每波战斗结束自动发放任意指定货币")]
    [ModuleParam("amount", "每波产出数量", ModuleParamType.Int, 8f)]
    [ModuleParam("currencyId", "货币 ID", ModuleParamType.CurrencyId, 0f, "gold")]
    public sealed class WaveEndIncomeModule : AbilityModuleBase
    {
        public override void OnWaveEnd(AbilityContext ctx, ShopLogic shop)
        {
            if (shop == null) return;
            string cid = ctx.Config.GetString("currencyId", "gold");
            int amt = Mathf.Max(1, ctx.Config.GetInt("amount", 8));
            shop.AddCurrency(cid, amt);
        }
    }
}
