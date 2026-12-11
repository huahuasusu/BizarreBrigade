using UnityEngine;

namespace BizarreBrigade.Core
{
    public readonly struct LoneWolfSummary
    {
        public readonly int EmptySlots;
        public readonly bool IsPureSolo;
        public readonly float DamagePctBonus;
        public readonly float AttackSpeedBonus;
        public readonly float CritRateBonus;
        public readonly float ActionCooldownReduction;

        public LoneWolfSummary(
            int emptySlots,
            bool isPureSolo,
            float damagePctBonus,
            float attackSpeedBonus,
            float critRateBonus,
            float actionCooldownReduction)
        {
            EmptySlots = emptySlots;
            IsPureSolo = isPureSolo;
            DamagePctBonus = damagePctBonus;
            AttackSpeedBonus = attackSpeedBonus;
            CritRateBonus = critRateBonus;
            ActionCooldownReduction = actionCooldownReduction;
        }
    }

    /// <summary>
    /// Computes empty-slot Lone-Wolf bonuses with ZERO hard locks:
    /// full teams and expanded-slot hybrid builds (e.g., 10 max - 4 companions = 6 empty slots) work seamlessly.
    /// </summary>
    public static class LoneWolfCalculator
    {
        public static LoneWolfSummary Evaluate(int maxCompanions, int activeCompanions, float loneWolfMastery = 0f)
        {
            int safeMax = Mathf.Max(0, maxCompanions);
            int safeActive = Mathf.Max(0, activeCompanions);
            int empty = Mathf.Max(0, safeMax - safeActive);
            bool pureSolo = safeActive == 0;

            float scale = 1f + Mathf.Max(0f, loneWolfMastery);
            float perSlotDmg = 0.08f * scale;
            float perSlotAspd = 0.05f * scale;
            float perSlotCrit = 0.025f * scale;

            float dmgBonus = empty * perSlotDmg + (pureSolo ? 0.25f * scale : 0f);
            float aspdBonus = empty * perSlotAspd + (pureSolo ? 0.15f * scale : 0f);
            float critBonus = empty * perSlotCrit + (pureSolo ? 0.08f * scale : 0f);
            float cdr = Mathf.Min(0.50f, empty * 0.05f * scale + (pureSolo ? 0.12f : 0f));

            return new LoneWolfSummary(empty, pureSolo, dmgBonus, aspdBonus, critBonus, cdr);
        }
    }

    /// <summary>
    /// Decoupled combat clock managing Enemy Bullet-Time (Extreme Evasion), Hitstop freezes,
    /// and Chain-Attack QTE slow-motion without mutating Unity's global Time.timeScale.
    /// </summary>
    public sealed class ActionCombatClock
    {
        public float EnemyTimeScale { get; private set; } = 1.0f;
        public float BulletTimeRemaining { get; private set; }
        public float BulletTimeCooldownRemaining { get; private set; }
        public float HitstopRemaining { get; private set; }
        public float ChainSlowRemaining { get; private set; }
        public float ParrySlowRemaining { get; private set; }
        public float DodgeSlowRemaining { get; private set; }
        public float LastRawDt { get; private set; }

        private float _bulletScale = 0.35f;
        private float _bulletPlayerScale = 1.0f;
        private float _chainScale = 0.20f;
        private float _parryEnemyScale = 0.18f;
        private float _parryPlayerScale = 0.55f;
        private float _dodgeMicroScale = 0.45f;

        public bool IsBulletTimeActive => BulletTimeRemaining > 0f;
        public bool IsChainSlowActive => ChainSlowRemaining > 0f;
        public bool IsParrySlowActive => ParrySlowRemaining > 0f;
        public bool IsHitstopActive => HitstopRemaining > 0f;

        public void Reset()
        {
            EnemyTimeScale = 1.0f;
            BulletTimeRemaining = 0f;
            BulletTimeCooldownRemaining = 0f;
            HitstopRemaining = 0f;
            ChainSlowRemaining = 0f;
            ParrySlowRemaining = 0f;
            DodgeSlowRemaining = 0f;
            LastRawDt = 0f;
            _bulletPlayerScale = 1.0f;
        }

        public bool TryTriggerBulletTime(float duration = 1.2f, float enemyScale = 0.35f, float cooldown = 4.0f, float playerScale = 1.0f)
        {
            if (BulletTimeCooldownRemaining > 0f) return false;
            BulletTimeRemaining = Mathf.Max(0.1f, duration);
            BulletTimeCooldownRemaining = Mathf.Max(BulletTimeRemaining, cooldown);
            _bulletScale = Mathf.Clamp(enemyScale, 0.05f, 1.0f);
            _bulletPlayerScale = Mathf.Clamp(playerScale, 0.10f, 1.0f);
            RecomputeScale();
            return true;
        }

        public void EndBulletTime()
        {
            BulletTimeRemaining = 0f;
            _bulletPlayerScale = 1.0f;
            BulletTimeCooldownRemaining = Mathf.Min(BulletTimeCooldownRemaining, 0.45f);
            RecomputeScale();
        }

        public void ExtendBulletTime(float extraDuration, float maxRemaining = 2.40f)
        {
            if (extraDuration <= 0f) return;
            if (BulletTimeRemaining <= 0f)
            {
                BulletTimeRemaining = Mathf.Clamp(extraDuration, 0.1f, maxRemaining);
                _bulletScale = 0.08f;
                _bulletPlayerScale = 0.25f;
            }
            else
            {
                BulletTimeRemaining = Mathf.Min(maxRemaining, BulletTimeRemaining + extraDuration);
            }
            RecomputeScale();
        }

        public void SetBulletTimeWindow(float duration)
        {
            if (duration <= 0f)
            {
                EndBulletTime();
                return;
            }
            BulletTimeRemaining = duration;
            _bulletScale = 0.08f;
            _bulletPlayerScale = 0.25f;
            RecomputeScale();
        }

        public void EnsureBulletTimeAtLeast(float minRemaining)
        {
            if (minRemaining <= 0f || BulletTimeRemaining >= minRemaining) return;
            BulletTimeRemaining = minRemaining;
            _bulletScale = 0.08f;
            _bulletPlayerScale = 0.25f;
            RecomputeScale();
        }

        public void TriggerHitstop(float duration = 0.06f)
        {
            HitstopRemaining = Mathf.Max(HitstopRemaining, Mathf.Clamp(duration, 0f, 0.25f));
            RecomputeScale();
        }

        public void StartParrySlow(float duration = 0.45f, float enemyScale = 0.18f, float playerScale = 0.38f)
        {
            ParrySlowRemaining = Mathf.Max(ParrySlowRemaining, Mathf.Clamp(duration, 0.05f, 3.0f));
            _parryEnemyScale = Mathf.Clamp(enemyScale, 0.05f, 1.0f);
            _parryPlayerScale = Mathf.Clamp(playerScale, 0.15f, 1.0f);
            RecomputeScale();
        }

        public void EndParrySlow()
        {
            ParrySlowRemaining = 0f;
            RecomputeScale();
        }

        public void StartDodgeMicroSlow(float duration = 0.26f, float enemyScale = 0.45f)
        {
            DodgeSlowRemaining = Mathf.Max(DodgeSlowRemaining, Mathf.Clamp(duration, 0.05f, 1.0f));
            _dodgeMicroScale = Mathf.Clamp(enemyScale, 0.1f, 1.0f);
            RecomputeScale();
        }

        public void StartChainSlow(float duration = 2.5f, float enemyScale = 0.20f)
        {
            ChainSlowRemaining = Mathf.Max(0.2f, duration);
            _chainScale = Mathf.Clamp(enemyScale, 0.05f, 1.0f);
            RecomputeScale();
        }

        public void EndChainSlow()
        {
            ChainSlowRemaining = 0f;
            RecomputeScale();
        }

        public void Step(float rawDt, out float playerDt, out float enemyDt)
        {
            if (rawDt <= 0f)
            {
                LastRawDt = 0f;
                playerDt = 0f;
                enemyDt = 0f;
                return;
            }

            LastRawDt = rawDt;
            if (HitstopRemaining > 0f)
            {
                HitstopRemaining = Mathf.Max(0f, HitstopRemaining - rawDt);
                playerDt = 0f;
                enemyDt = 0f;
                RecomputeScale();
                return;
            }

            RecomputeScale();
            float playerScale = 1.0f;
            if (ParrySlowRemaining > 0f) playerScale = Mathf.Min(playerScale, _parryPlayerScale);
            if (BulletTimeRemaining > 0f) playerScale = Mathf.Min(playerScale, _bulletPlayerScale);
            playerDt = rawDt * playerScale;
            enemyDt = rawDt * EnemyTimeScale;

            if (BulletTimeCooldownRemaining > 0f)
                BulletTimeCooldownRemaining = Mathf.Max(0f, BulletTimeCooldownRemaining - rawDt);

            if (BulletTimeRemaining > 0f)
                BulletTimeRemaining = Mathf.Max(0f, BulletTimeRemaining - rawDt);

            if (ChainSlowRemaining > 0f)
                ChainSlowRemaining = Mathf.Max(0f, ChainSlowRemaining - rawDt);

            if (ParrySlowRemaining > 0f)
                ParrySlowRemaining = Mathf.Max(0f, ParrySlowRemaining - rawDt);

            if (DodgeSlowRemaining > 0f)
                DodgeSlowRemaining = Mathf.Max(0f, DodgeSlowRemaining - rawDt);

            RecomputeScale();
        }

        private void RecomputeScale()
        {
            if (HitstopRemaining > 0f)
            {
                EnemyTimeScale = 0f;
                return;
            }

            float scale = 1.0f;
            if (BulletTimeRemaining > 0f) scale = Mathf.Min(scale, _bulletScale);
            if (ChainSlowRemaining > 0f) scale = Mathf.Min(scale, _chainScale);
            if (ParrySlowRemaining > 0f) scale = Mathf.Min(scale, _parryEnemyScale);
            if (DodgeSlowRemaining > 0f) scale = Mathf.Min(scale, _dodgeMicroScale);
            EnemyTimeScale = scale;
        }
    }

    /// <summary>
    /// Tiered payoff rules for Bullet-Time Companion Pinball Chains (and Lone-Wolf consecutive Dodge Counters).
    /// Tiers: 1-3 -> Tier 1, 4-5 -> Tier 2, 6-8 -> Tier 3, 9+ -> Tier 4 (Max Fireworks).
    /// </summary>
    public static class BulletTimeChainRules
    {
        public static int EvaluateTier(int chainCount)
        {
            if (chainCount <= 0) return 0;
            if (chainCount <= 3) return 1;
            if (chainCount <= 5) return 2;
            if (chainCount <= 8) return 3;
            return 4;
        }

        public static float GetChainDamageBonusPct(int chainCount)
        {
            return EvaluateTier(chainCount) switch
            {
                1 => 0.25f * chainCount,
                2 => 0.35f * chainCount,
                3 => 0.50f * chainCount,
                4 => 0.70f * chainCount,
                _ => 0f
            };
        }

        public static string GetTierLabel(int chainCount)
        {
            return EvaluateTier(chainCount) switch
            {
                1 => "第一层 · 协同连携",
                2 => "第二层 · 炽金连携",
                3 => "第三层 · 爆裂连携",
                4 => "满层 · 烟花终结!",
                _ => string.Empty
            };
        }
    }
}
