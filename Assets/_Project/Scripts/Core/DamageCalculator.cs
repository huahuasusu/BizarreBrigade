using System;
using UnityEngine;

namespace BizarreBrigade.Core
{
    public readonly struct DamageRequest
    {
        public float RawDamage { get; }
        public float CritRate { get; }
        public float CritDamage { get; }
        public float TargetArmor { get; }
        public float TargetDodgeRate { get; }
        public float TargetDazeMultiplier { get; }
        public bool TargetIsInvincible { get; }
        public bool TargetIsDead { get; }
        public bool CanCrit { get; }
        public bool CanDodge { get; }

        public DamageRequest(
            float rawDamage,
            float critRate = 0f,
            float critDamage = 2f,
            float targetArmor = 0f,
            float targetDodgeRate = 0f,
            bool targetIsInvincible = false,
            bool targetIsDead = false,
            bool canCrit = true,
            bool canDodge = false,
            float targetDazeMultiplier = 1f)
        {
            RawDamage = rawDamage;
            CritRate = critRate;
            CritDamage = critDamage;
            TargetArmor = targetArmor;
            TargetDodgeRate = targetDodgeRate;
            TargetDazeMultiplier = targetDazeMultiplier;
            TargetIsInvincible = targetIsInvincible;
            TargetIsDead = targetIsDead;
            CanCrit = canCrit;
            CanDodge = canDodge;
        }
    }

    public readonly struct DamageResult
    {
        public bool WasIgnored { get; }
        public bool WasDodged { get; }
        public bool IsCrit { get; }
        public int FinalDamage { get; }

        public DamageResult(bool wasIgnored, bool wasDodged, bool isCrit, int finalDamage)
        {
            WasIgnored = wasIgnored;
            WasDodged = wasDodged;
            IsCrit = isCrit;
            FinalDamage = finalDamage;
        }
    }

    /// <summary>
    /// Deterministic, pure C# combat damage pipeline matching GDD Section 2.4.
    /// </summary>
    public static class DamageCalculator
    {
        public static DamageResult Resolve(in DamageRequest req, Func<float> random01 = null)
        {
            if (req.TargetIsInvincible || req.TargetIsDead || req.RawDamage <= 0f)
            {
                return new DamageResult(wasIgnored: true, wasDodged: false, isCrit: false, finalDamage: 0);
            }

            float NextRand() => random01 != null ? random01() : UnityEngine.Random.value;

            if (req.CanDodge && req.TargetDodgeRate > 0f && NextRand() < Mathf.Clamp(req.TargetDodgeRate, 0f, 0.6f))
            {
                return new DamageResult(wasIgnored: false, wasDodged: true, isCrit: false, finalDamage: 0);
            }

            float dmg = req.RawDamage;
            bool isCrit = false;

            if (req.CanCrit && req.CritRate > 0f && NextRand() < Mathf.Clamp01(req.CritRate))
            {
                dmg *= Mathf.Max(1f, req.CritDamage);
                isCrit = true;
            }

            if (req.TargetDazeMultiplier > 0f && Math.Abs(req.TargetDazeMultiplier - 1f) > 0.0001f)
            {
                dmg *= req.TargetDazeMultiplier;
            }

            // Armor mitigation: 100 / (100 + Armor * 5), clamped against extreme negative armor
            float clampedArmor = Mathf.Max(-50f, req.TargetArmor);
            float armorFactor = clampedArmor >= 0f
                ? 100f / (100f + clampedArmor * 5f)
                : 1f + (-clampedArmor * 0.02f);

            int finalDmg = Mathf.Max(1, Mathf.RoundToInt(dmg * armorFactor));
            return new DamageResult(wasIgnored: false, wasDodged: false, isCrit: isCrit, finalDamage: finalDmg);
        }

        public static float CalculateCooldown(float baseCooldown, float attackSpeedBonus)
        {
            float divisor = Mathf.Max(0.2f, 1f + attackSpeedBonus);
            return Mathf.Max(0.05f, baseCooldown / divisor);
        }
    }
}
