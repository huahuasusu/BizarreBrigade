using System.Collections.Generic;

namespace BizarreBrigade.Core
{
    public enum SynergyTag
    {
        Primitive,  // 原始人 (2/4/6)
        Economy,    // 经济系 (2/4)
        Psychic,    // 灵能 (2/4)
        Blade,      // 剑士 (2/4)
        Frost,      // 冰霜 (2/4)
        Curse       // 深渊 (2/3)
    }

    public readonly struct SynergyStatus
    {
        public SynergyTag Tag { get; }
        public int Count { get; }
        public int ActiveTier { get; }
        public int NextThreshold { get; }

        public SynergyStatus(SynergyTag tag, int count, int activeTier, int nextThreshold)
        {
            Tag = tag;
            Count = count;
            ActiveTier = activeTier;
            NextThreshold = nextThreshold;
        }
    }

    /// <summary>
    /// Pure C# synergy counter and multi-tier buff evaluator for companions.
    /// </summary>
    public static class SynergyCalculator
    {
        private static readonly Dictionary<SynergyTag, int[]> Thresholds = new Dictionary<SynergyTag, int[]>
        {
            [SynergyTag.Primitive] = new[] { 2, 4, 6 },
            [SynergyTag.Economy] = new[] { 2, 4 },
            [SynergyTag.Psychic] = new[] { 2, 4 },
            [SynergyTag.Blade] = new[] { 2, 4 },
            [SynergyTag.Frost] = new[] { 2, 4 },
            [SynergyTag.Curse] = new[] { 2, 3 }
        };

        public static Dictionary<SynergyTag, SynergyStatus> Evaluate(IEnumerable<IEnumerable<SynergyTag>> companionTagsList)
        {
            var counts = new Dictionary<SynergyTag, int>();
            if (companionTagsList != null)
            {
                foreach (var tags in companionTagsList)
                {
                    if (tags == null) continue;
                    foreach (var tag in tags)
                    {
                        counts[tag] = counts.TryGetValue(tag, out int c) ? c + 1 : 1;
                    }
                }
            }

            var result = new Dictionary<SynergyTag, SynergyStatus>();
            foreach (var kvp in counts)
            {
                int[] tiers = GetThresholds(kvp.Key);
                int activeTier = 0;
                int nextThreshold = tiers[tiers.Length - 1];

                for (int i = 0; i < tiers.Length; i++)
                {
                    if (kvp.Value >= tiers[i])
                    {
                        activeTier = i + 1;
                    }
                    else
                    {
                        nextThreshold = tiers[i];
                        break;
                    }
                }
                result[kvp.Key] = new SynergyStatus(kvp.Key, kvp.Value, activeTier, nextThreshold);
            }
            return result;
        }

        public static int[] GetThresholds(SynergyTag tag)
        {
            return Thresholds.TryGetValue(tag, out int[] t) ? t : new[] { 2, 4 };
        }

        public static string GetTagDisplayName(SynergyTag tag)
        {
            return tag switch
            {
                SynergyTag.Primitive => "原始人",
                SynergyTag.Economy => "经济系",
                SynergyTag.Psychic => "灵能",
                SynergyTag.Blade => "剑士",
                SynergyTag.Frost => "冰霜",
                SynergyTag.Curse => "深渊",
                _ => tag.ToString()
            };
        }

        public static float GetPrimitiveAttackSpeedBonus(int count)
        {
            if (count >= 6) return 0.70f;
            if (count >= 4) return 0.35f;
            if (count >= 2) return 0.15f;
            return 0f;
        }

        public static int GetEconomyWaveGoldBonus(int count)
        {
            if (count >= 4) return 40;
            if (count >= 2) return 15;
            return 0;
        }

        public static float GetPsychicDamageBonus(int count) => count >= 4 ? 0.40f : count >= 2 ? 0.15f : 0f;
        public static float GetBladeMeleeBonus(int count) => count >= 4 ? 12f : count >= 2 ? 5f : 0f;
        public static float GetFrostArmorBonus(int count) => count >= 4 ? 10f : count >= 2 ? 4f : 0f;
        public static float GetCurseCritDmgBonus(int count) => count >= 3 ? 0.80f : count >= 2 ? 0.35f : 0f;
    }
}
