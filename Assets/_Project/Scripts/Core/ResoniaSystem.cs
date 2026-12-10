using System;
using System.Collections.Generic;
using UnityEngine;

namespace BizarreBrigade.Core
{
    public enum ResoniaCategory
    {
        Attacker,
        Stunner,
        Anomaly,
        Evader
    }

    public sealed class ResoniaCard
    {
        public string Id { get; }
        public string Title { get; }
        public string Description { get; }
        public ResoniaCategory Category { get; }
        public float DamagePct { get; }
        public float CritRate { get; }
        public float CritDamage { get; }
        public float AttackSpeed { get; }
        public float DazeEfficiency { get; }
        public float AnomalyMastery { get; }
        public float AnomalyBuildupBonus { get; }
        public float StunVulnBonus { get; }
        public float BulletTimeBonus { get; }
        public float DisorderHealHp { get; }

        public ResoniaCard(
            string id,
            string title,
            string description,
            ResoniaCategory category,
            float damagePct = 0f,
            float critRate = 0f,
            float critDamage = 0f,
            float attackSpeed = 0f,
            float dazeEfficiency = 0f,
            float anomalyMastery = 0f,
            float anomalyBuildupBonus = 0f,
            float stunVulnBonus = 0f,
            float bulletTimeBonus = 0f,
            float disorderHealHp = 0f)
        {
            Id = id;
            Title = title;
            Description = description;
            Category = category;
            DamagePct = damagePct;
            CritRate = critRate;
            CritDamage = critDamage;
            AttackSpeed = attackSpeed;
            DazeEfficiency = dazeEfficiency;
            AnomalyMastery = anomalyMastery;
            AnomalyBuildupBonus = anomalyBuildupBonus;
            StunVulnBonus = stunVulnBonus;
            BulletTimeBonus = bulletTimeBonus;
            DisorderHealHp = disorderHealHp;
        }
    }

    /// <summary>
    /// Post-wave ZZZ Resonia 3-choose-1 deck & 4-piece awakening aggregator.
    /// </summary>
    public sealed class ResoniaWallet
    {
        private static readonly List<ResoniaCard> Catalog = new List<ResoniaCard>
        {
            new ResoniaCard("res_atk_blade", "[强攻] 疾风锐刃", "暴击率 +10%，全伤害 +10%", ResoniaCategory.Attacker, damagePct: 0.10f, critRate: 0.10f),
            new ResoniaCard("res_atk_cresc", "[强攻] 致命共振", "暴击伤害 +35%，攻击速度 +12%", ResoniaCategory.Attacker, critDamage: 0.35f, attackSpeed: 0.12f),
            new ResoniaCard("res_atk_over", "[强攻] 过载碰撞", "全伤害 +18%，敲飞/连携爆发提升", ResoniaCategory.Attacker, damagePct: 0.18f),

            new ResoniaCard("res_stn_impact", "[击破] 重锤压制", "失衡效率 +28%，弹反积累更快打晕精英/Boss", ResoniaCategory.Stunner, dazeEfficiency: 0.28f),
            new ResoniaCard("res_stn_vuln", "[击破] 弱点贯穿", "敌人失衡易伤额外 +25% (总 175% 易伤)", ResoniaCategory.Stunner, stunVulnBonus: 0.25f),
            new ResoniaCard("res_stn_tempo", "[击破] 战意加速", "攻速 +15%，失衡效率 +15%", ResoniaCategory.Stunner, attackSpeed: 0.15f, dazeEfficiency: 0.15f),

            new ResoniaCard("res_ano_surge", "[异常] 积蓄增幅", "全队属性异常积蓄效率 +32%", ResoniaCategory.Anomaly, anomalyBuildupBonus: 0.32f),
            new ResoniaCard("res_ano_prof", "[异常] 紊乱秘术", "异常精通 +40%，显著提高强击/紊乱爆发伤害", ResoniaCategory.Anomaly, anomalyMastery: 0.40f),
            new ResoniaCard("res_ano_siphon", "[异常] 异能汲取", "触发紊乱时回复 2 HP，异常精通 +15%", ResoniaCategory.Anomaly, anomalyMastery: 0.15f, disorderHealHp: 2f),

            new ResoniaCard("res_evd_chrono", "[闪避] 时空延展", "极限视域子弹时间延长 +0.6s，闪避手感更宽裕", ResoniaCategory.Evader, bulletTimeBonus: 0.60f),
            new ResoniaCard("res_evd_focus", "[闪避] 孤狼锋芒", "暴击伤害 +45%，全伤害 +12%", ResoniaCategory.Evader, damagePct: 0.12f, critDamage: 0.45f),
            new ResoniaCard("res_evd_rush", "[闪避] 迅影步伐", "攻速 +16%，暴击率 +8%", ResoniaCategory.Evader, critRate: 0.08f, attackSpeed: 0.16f)
        };

        private readonly List<ResoniaCard> _owned = new List<ResoniaCard>();
        private readonly Dictionary<ResoniaCategory, int> _counts = new Dictionary<ResoniaCategory, int>();

        public IReadOnlyList<ResoniaCard> OwnedCards => _owned;
        public float TotalAnomalyBuildupBonus { get; private set; }
        public float TotalStunVulnBonus { get; private set; }
        public float TotalBulletTimeBonus { get; private set; }
        public int TotalDisorderHealHp { get; private set; }

        public bool IsAwakened(ResoniaCategory cat) => GetCount(cat) >= 4;
        public int GetCount(ResoniaCategory cat) => _counts.TryGetValue(cat, out int c) ? c : 0;

        public void Acquire(ResoniaCard card)
        {
            if (card == null) return;
            _owned.Add(card);
            _counts[card.Category] = GetCount(card.Category) + 1;
            TotalAnomalyBuildupBonus += card.AnomalyBuildupBonus;
            TotalStunVulnBonus += card.StunVulnBonus;
            TotalBulletTimeBonus += card.BulletTimeBonus;
            TotalDisorderHealHp += Mathf.RoundToInt(card.DisorderHealHp);
        }

        public List<ResoniaCard> RollChoices(int count = 3)
        {
            var pool = new List<ResoniaCard>(Catalog);
            var picked = new List<ResoniaCard>(count);
            for (int i = 0; i < count && pool.Count > 0; i++)
            {
                int idx = UnityEngine.Random.Range(0, pool.Count);
                picked.Add(pool[idx]);
                pool.RemoveAt(idx);
            }
            return picked;
        }

        public static string GetCategoryTitle(ResoniaCategory cat) => cat switch
        {
            ResoniaCategory.Attacker => "强攻鸣徽",
            ResoniaCategory.Stunner => "击破鸣徽",
            ResoniaCategory.Anomaly => "异常鸣徽",
            ResoniaCategory.Evader => "闪避鸣徽",
            _ => "鸣徽"
        };

        public static Color GetCategoryColor(ResoniaCategory cat) => cat switch
        {
            ResoniaCategory.Attacker => new Color(1.00f, 0.42f, 0.36f),
            ResoniaCategory.Stunner => new Color(1.00f, 0.78f, 0.24f),
            ResoniaCategory.Anomaly => new Color(0.82f, 0.46f, 1.00f),
            ResoniaCategory.Evader => new Color(0.32f, 0.94f, 1.00f),
            _ => Color.white
        };
    }
}
