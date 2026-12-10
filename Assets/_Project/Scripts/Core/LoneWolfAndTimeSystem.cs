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

        private float _bulletScale = 0.35f;
        private float _chainScale = 0.20f;

        public bool IsBulletTimeActive => BulletTimeRemaining > 0f;
        public bool IsChainSlowActive => ChainSlowRemaining > 0f;
        public bool IsHitstopActive => HitstopRemaining > 0f;

        public void Reset()
        {
            EnemyTimeScale = 1.0f;
            BulletTimeRemaining = 0f;
            BulletTimeCooldownRemaining = 0f;
            HitstopRemaining = 0f;
            ChainSlowRemaining = 0f;
        }

        public bool TryTriggerBulletTime(float duration = 1.2f, float enemyScale = 0.35f, float cooldown = 4.0f)
        {
            if (BulletTimeCooldownRemaining > 0f) return false;
            BulletTimeRemaining = Mathf.Max(0.1f, duration);
            BulletTimeCooldownRemaining = Mathf.Max(BulletTimeRemaining, cooldown);
            _bulletScale = Mathf.Clamp(enemyScale, 0.05f, 1.0f);
            RecomputeScale();
            return true;
        }

        public void TriggerHitstop(float duration = 0.06f)
        {
            HitstopRemaining = Mathf.Max(HitstopRemaining, Mathf.Clamp(duration, 0f, 0.25f));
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
                playerDt = 0f;
                enemyDt = 0f;
                return;
            }

            if (HitstopRemaining > 0f)
            {
                HitstopRemaining = Mathf.Max(0f, HitstopRemaining - rawDt);
                playerDt = 0f;
                enemyDt = 0f;
                RecomputeScale();
                return;
            }

            RecomputeScale();
            playerDt = rawDt;
            enemyDt = rawDt * EnemyTimeScale;

            if (BulletTimeCooldownRemaining > 0f)
                BulletTimeCooldownRemaining = Mathf.Max(0f, BulletTimeCooldownRemaining - rawDt);

            if (BulletTimeRemaining > 0f)
            {
                // Advance active window against the exact dt that was consumed on this step
                BulletTimeRemaining = Mathf.Max(0f, BulletTimeRemaining - rawDt);
            }

            if (ChainSlowRemaining > 0f)
            {
                ChainSlowRemaining = Mathf.Max(0f, ChainSlowRemaining - rawDt);
            }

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
            EnemyTimeScale = scale;
        }
    }
}
