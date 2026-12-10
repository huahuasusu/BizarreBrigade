using System;
using UnityEngine;

namespace BizarreBrigade.Core
{
    public enum UnitPersonality
    {
        Steady = 0,      // ~38%: Balanced baseline
        Reckless = 1,    // ~18%: Fast, aggressive, fragile/overcommits
        Slacker = 2,     // ~15%: Lazy, frequent idle pauses, hits harder when awake
        Timid = 3,       // ~13%: Cautious, backs off easily, nimble dodger
        Eccentric = 4,   // ~11%: Chaotic zig-zag weaving & quirky scale
        KindHearted = 5  // Rare (~4.5% enemy, ~1.5% boss): Friendly Easter egg helper!
    }

    public readonly struct PersonalityProfile
    {
        public readonly UnitPersonality Personality;
        public readonly string DisplayName;
        public readonly float SpeedMultiplier;
        public readonly float CooldownMultiplier;
        public readonly float DamageMultiplier;
        public readonly float SizeMultiplier;
        public readonly float PauseChanceBonus;
        public readonly float CurveDriftMultiplier;
        public readonly float RetreatBias;
        public readonly Color TintColor;

        public PersonalityProfile(
            UnitPersonality personality,
            string displayName,
            float speedMultiplier,
            float cooldownMultiplier,
            float damageMultiplier,
            float sizeMultiplier,
            float pauseChanceBonus,
            float curveDriftMultiplier,
            float retreatBias,
            Color tintColor)
        {
            Personality = personality;
            DisplayName = displayName;
            SpeedMultiplier = speedMultiplier;
            CooldownMultiplier = cooldownMultiplier;
            DamageMultiplier = damageMultiplier;
            SizeMultiplier = sizeMultiplier;
            PauseChanceBonus = pauseChanceBonus;
            CurveDriftMultiplier = curveDriftMultiplier;
            RetreatBias = retreatBias;
            TintColor = tintColor;
        }
    }

    /// <summary>
    /// Population-weighted individual personality generator for companions and enemies.
    /// Keeps expected combat DPS balanced across variants while allowing rare KindHearted
    /// Easter-egg monsters and Bosses that fight alongside the player under strict spawn caps.
    /// </summary>
    public static class UnitPersonalitySystem
    {
        public const int MaxFriendlyEnemiesPerWave = 2;

        // Weighted population thresholds (excluding KindHearted): 0.40 / 0.19 / 0.16 / 0.13 / 0.12 = 1.00
        private const float AllySteadyMax = 0.40f;
        private const float AllyRecklessMax = 0.59f;
        private const float AllySlackerMax = 0.75f;
        private const float AllyTimidMax = 0.88f;

        // Enemy population thresholds when KindHearted is eligible (~4.5% normal, ~1.5% boss)
        public const float NormalKindHeartedChance = 0.045f;
        public const float BossKindHeartedChance = 0.015f;

        public static PersonalityProfile GetProfile(UnitPersonality personality)
        {
            return personality switch
            {
                // Note for allies: CooldownMultiplier * DamageMultiplier ~= 1.0f to preserve DPS balance
                UnitPersonality.Reckless => new PersonalityProfile(
                    UnitPersonality.Reckless, "急躁",
                    speedMultiplier: 1.18f, cooldownMultiplier: 0.88f, damageMultiplier: 0.88f,
                    sizeMultiplier: 0.96f, pauseChanceBonus: -0.18f, curveDriftMultiplier: 0.65f,
                    retreatBias: -0.25f, new Color(1.00f, 0.88f, 0.84f, 1f)),

                UnitPersonality.Slacker => new PersonalityProfile(
                    UnitPersonality.Slacker, "摸鱼",
                    speedMultiplier: 0.82f, cooldownMultiplier: 1.16f, damageMultiplier: 1.16f,
                    sizeMultiplier: 1.08f, pauseChanceBonus: 0.35f, curveDriftMultiplier: 0.70f,
                    retreatBias: 0.05f, new Color(0.88f, 0.94f, 1.00f, 1f)),

                UnitPersonality.Timid => new PersonalityProfile(
                    UnitPersonality.Timid, "社恐",
                    speedMultiplier: 1.08f, cooldownMultiplier: 1.00f, damageMultiplier: 0.96f,
                    sizeMultiplier: 0.90f, pauseChanceBonus: 0.08f, curveDriftMultiplier: 1.15f,
                    retreatBias: 0.45f, new Color(0.86f, 0.98f, 0.96f, 1f)),

                UnitPersonality.Eccentric => new PersonalityProfile(
                    UnitPersonality.Eccentric, "脱线",
                    speedMultiplier: 1.05f, cooldownMultiplier: 0.94f, damageMultiplier: 0.94f,
                    sizeMultiplier: 1.04f, pauseChanceBonus: 0.12f, curveDriftMultiplier: 1.85f,
                    retreatBias: 0.10f, new Color(0.96f, 0.88f, 1.00f, 1f)),

                UnitPersonality.KindHearted => new PersonalityProfile(
                    UnitPersonality.KindHearted, "善良",
                    speedMultiplier: 1.12f, cooldownMultiplier: 0.95f, damageMultiplier: 1.00f,
                    sizeMultiplier: 1.05f, pauseChanceBonus: 0.05f, curveDriftMultiplier: 1.10f,
                    retreatBias: -0.10f, new Color(1.00f, 0.86f, 0.96f, 1f)),

                _ => new PersonalityProfile(
                    UnitPersonality.Steady, "稳重",
                    speedMultiplier: 1.00f, cooldownMultiplier: 1.00f, damageMultiplier: 1.00f,
                    sizeMultiplier: 1.00f, pauseChanceBonus: 0.00f, curveDriftMultiplier: 1.00f,
                    retreatBias: 0.00f, Color.white)
            };
        }

        public static UnitPersonality RollCompanionPersonality(float? fixedRoll01 = null)
        {
            float r = Mathf.Clamp01(fixedRoll01 ?? UnityEngine.Random.value);
            return MapCommonPersonality(r);
        }

        public static UnitPersonality RollEnemyPersonality(
            bool isBoss,
            bool allowKindHearted,
            int activeFriendlyCount,
            bool friendlyBossTriggeredThisRun,
            float? fixedRoll01 = null)
        {
            float r = Mathf.Clamp01(fixedRoll01 ?? UnityEngine.Random.value);
            float kindChance = isBoss ? BossKindHeartedChance : NormalKindHeartedChance;

            bool kindAllowed = allowKindHearted &&
                (isBoss ? !friendlyBossTriggeredThisRun : activeFriendlyCount < MaxFriendlyEnemiesPerWave);

            if (kindAllowed && r < kindChance)
            {
                return UnitPersonality.KindHearted;
            }

            // Remap remaining range [kindChance..1] cleanly across the 5 common personalities
            float remapped = kindAllowed
                ? Mathf.Clamp01((r - kindChance) / Mathf.Max(0.0001f, 1f - kindChance))
                : r;
            return MapCommonPersonality(remapped);
        }

        private static UnitPersonality MapCommonPersonality(float r)
        {
            if (r < AllySteadyMax) return UnitPersonality.Steady;
            if (r < AllyRecklessMax) return UnitPersonality.Reckless;
            if (r < AllySlackerMax) return UnitPersonality.Slacker;
            if (r < AllyTimidMax) return UnitPersonality.Timid;
            return UnitPersonality.Eccentric;
        }
    }
}
