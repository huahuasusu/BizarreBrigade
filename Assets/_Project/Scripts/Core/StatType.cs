namespace BizarreBrigade.Core
{
    /// <summary>
    /// All 28 core character and brigade stats defined in the GDD.
    /// </summary>
    public enum StatType
    {
        // 1. Survival & Mobility
        MaxHP,
        HPRegen,
        ConsumableHealPct,
        Armor,
        DodgeRate,
        MoveSpeed,
        InvincibleTime,

        // 2. Protagonist Offense
        DamagePct,
        AttackSpeed,
        AttackRange,
        CritRate,
        CritDamage,
        ProjectileCount,
        Pierce,
        Knockback,
        LifeSteal,
        CollisionDmg,

        // 3. Companion / Brigade Specific
        MaxCompanions,
        BrigadeMeleeDmg,
        BrigadeRangedDmg,
        BrigadeAttackSpeed,

        // 4. Economy & Exploration
        PickupRange,
        Harvesting,
        Treasure,
        Luck,
        ShopDiscount,
        RerollDiscount,
        ScoreMultiplier
    }
}
