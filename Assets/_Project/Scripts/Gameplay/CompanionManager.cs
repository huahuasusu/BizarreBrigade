using System;
using System.Collections.Generic;
using BizarreBrigade.Core;
using UnityEngine;

namespace BizarreBrigade.Gameplay
{
    public enum LaunchEffectType
    {
        StandardBump,   // 普通：弹飞撞击沿途敌人
        WhirlwindSlash, // 近战剑士：弹飞期间高速旋转一圈挥砍周围敌人
        ArcaneNova      // 法师：弹飞期间旋转向四周发射大量法球
    }

    public sealed class ShopCatalogEntry
    {
        public string Id { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public int BasePrice { get; }
        public bool IsCompanion { get; }
        public Color ThemeColor { get; }
        public SynergyTag[] Tags { get; }
        public float BaseDamage { get; }
        public float BaseCooldown { get; }
        public bool IsRanged { get; }
        public LaunchEffectType LaunchEffect { get; }
        public PixelSpriteKind SpriteKind { get; }
        public CurrencyType Currency { get; }
        public bool IsBlackMarket { get; }
        public StatModifier[] ItemModifiers { get; }

        public ShopCatalogEntry(
            string id, string displayName, string description, int basePrice,
            bool isCompanion, Color themeColor, SynergyTag[] tags = null,
            float baseDamage = 0f, float baseCooldown = 1f, bool isRanged = true,
            LaunchEffectType launchEffect = LaunchEffectType.StandardBump,
            PixelSpriteKind spriteKind = PixelSpriteKind.CompJungle,
            CurrencyType currency = CurrencyType.Gold,
            bool isBlackMarket = false,
            StatModifier[] itemModifiers = null)
        {
            Id = id;
            DisplayName = displayName;
            Description = description;
            BasePrice = basePrice;
            IsCompanion = isCompanion;
            ThemeColor = themeColor;
            Tags = tags ?? Array.Empty<SynergyTag>();
            BaseDamage = baseDamage;
            BaseCooldown = baseCooldown;
            IsRanged = isRanged;
            LaunchEffect = launchEffect;
            SpriteKind = spriteKind;
            Currency = currency;
            IsBlackMarket = isBlackMarket;
            ItemModifiers = itemModifiers ?? Array.Empty<StatModifier>();
        }
    }

    public sealed class CompanionInstance
    {
        public ShopCatalogEntry Config { get; }
        public GameObject ViewObject { get; }
        public float CooldownTimer { get; set; }
        public Vector3 Velocity { get; set; }
        public float BumpActiveTimer { get; set; }
        public float LaunchEffectTimer { get; set; }
        public float LaunchAngleDeg { get; set; }
        public Vector3 WorldWanderTarget { get; set; }
        public float WanderTimer { get; set; }
        public float OutOfRangeTimer { get; set; }
        public float SpecialTimer { get; set; }
        public bool IsReturning { get; set; }
        public readonly HashSet<int> BumpHitEnemies = new HashSet<int>();

        public CompanionInstance(ShopCatalogEntry config, GameObject viewObject)
        {
            Config = config;
            ViewObject = viewObject;
            WorldWanderTarget = viewObject.transform.position;
        }
    }

    /// <summary>
    /// Authentic Bizarre Brigade companion AI:
    /// - Companions autonomously roam, chase/kite, and attack enemies.
    /// - Protagonist bumping into a companion launches them like a pinball,
    ///   dealing collision/knockback damage to enemies along their path.
    /// </summary>
    public sealed class CompanionManager : MonoBehaviour
    {
        private readonly List<CompanionInstance> _companions = new List<CompanionInstance>();
        private readonly Dictionary<string, int> _purchasedItemCounts = new Dictionary<string, int>();
        private readonly Dictionary<string, ShopCatalogEntry> _catalogById = new Dictionary<string, ShopCatalogEntry>();
        private readonly List<ShopCatalogEntry> _catalogList = new List<ShopCatalogEntry>();
        private readonly List<ShopCatalogEntry> _normalShopList = new List<ShopCatalogEntry>();
        private readonly List<ShopCatalogEntry> _blackMarketList = new List<ShopCatalogEntry>();

        private PlayerController _player;
        private EnemyManager _enemyManager;
        private ProjectileManager _projectileManager;
        private DropManager _dropManager;

        public IReadOnlyList<CompanionInstance> Companions => _companions;
        public IReadOnlyDictionary<string, int> PurchasedItemCounts => _purchasedItemCounts;
        public IReadOnlyList<ShopCatalogEntry> Catalog => _catalogList;
        public Dictionary<SynergyTag, SynergyStatus> ActiveSynergies { get; private set; } = new Dictionary<SynergyTag, SynergyStatus>();

        public void Initialize(PlayerController player, EnemyManager enemyManager, ProjectileManager projectileManager, DropManager dropManager = null)
        {
            if (_player != null) _player.OnBumpSwing -= HandlePlayerBumpSwing;
            _player = player;
            if (_player != null) _player.OnBumpSwing += HandlePlayerBumpSwing;
            _enemyManager = enemyManager;
            _projectileManager = projectileManager;
            _dropManager = dropManager;
            BuildCatalog();
        }

        private void OnDestroy()
        {
            if (_player != null) _player.OnBumpSwing -= HandlePlayerBumpSwing;
        }

        private void BuildCatalog()
        {
            _catalogList.Clear();
            _normalShopList.Clear();
            _blackMarketList.Clear();
            _catalogById.Clear();

            AddEntry(new ShopCatalogEntry(
                "comp_primitive", "丛林人", "[原始人/剑士] 自主近战追击\n被敲飞后加速旋转挥砍周围敌人 · 伤 10", 15,
                isCompanion: true, new Color(0.95f, 0.55f, 0.25f, 1f),
                tags: new[] { SynergyTag.Primitive, SynergyTag.Blade }, baseDamage: 10f, baseCooldown: 1.05f, isRanged: false,
                launchEffect: LaunchEffectType.WhirlwindSlash, spriteKind: PixelSpriteKind.CompJungle));

            AddEntry(new ShopCatalogEntry(
                "comp_bull", "牛角勇士", "[原始人/剑士] 重装近战猛撞\n特性：强力击退敌人 · 基础伤 14", 20,
                isCompanion: true, new Color(0.75f, 0.36f, 0.22f, 1f),
                tags: new[] { SynergyTag.Primitive, SynergyTag.Blade }, baseDamage: 14f, baseCooldown: 1.15f, isRanged: false,
                launchEffect: LaunchEffectType.WhirlwindSlash, spriteKind: PixelSpriteKind.CompBull));

            AddEntry(new ShopCatalogEntry(
                "comp_shaman", "丛林萨满", "[原始人/灵能] 图腾双发法球\n特性：每次齐射 2 颗斜向法球 · 伤 7", 24,
                isCompanion: true, new Color(0.35f, 0.85f, 0.45f, 1f),
                tags: new[] { SynergyTag.Primitive, SynergyTag.Psychic }, baseDamage: 7f, baseCooldown: 1.0f, isRanged: true,
                launchEffect: LaunchEffectType.ArcaneNova, spriteKind: PixelSpriteKind.CompShaman));

            AddEntry(new ShopCatalogEntry(
                "comp_fox", "眯眼狐", "[灵能] 自主远程弹幕\n被敲飞后加速旋转连射法球 · 伤 8", 22,
                isCompanion: true, new Color(0.75f, 0.45f, 0.95f, 1f),
                tags: new[] { SynergyTag.Psychic }, baseDamage: 8f, baseCooldown: 0.95f, isRanged: true,
                launchEffect: LaunchEffectType.ArcaneNova, spriteKind: PixelSpriteKind.CompFox));

            AddEntry(new ShopCatalogEntry(
                "comp_snowman", "雪球怪", "[冰霜] 寒冰减速弹幕\n特性：命中敌人减速 50% (2秒) · 伤 7", 18,
                isCompanion: true, new Color(0.45f, 0.82f, 1f, 1f),
                tags: new[] { SynergyTag.Frost }, baseDamage: 7f, baseCooldown: 0.95f, isRanged: true,
                launchEffect: LaunchEffectType.ArcaneNova, spriteKind: PixelSpriteKind.CompSnowman));

            AddEntry(new ShopCatalogEntry(
                "comp_penguin", "企鹅骑士", "[冰霜/剑士] 寒冰近战突刺\n特性：挥砍附带冰霜减速 50% · 伤 11", 22,
                isCompanion: true, new Color(0.32f, 0.62f, 0.95f, 1f),
                tags: new[] { SynergyTag.Frost, SynergyTag.Blade }, baseDamage: 11f, baseCooldown: 1.0f, isRanged: false,
                launchEffect: LaunchEffectType.WhirlwindSlash, spriteKind: PixelSpriteKind.CompPenguin));

            AddEntry(new ShopCatalogEntry(
                "comp_tv", "电视头", "[经济系] 辅助产金\n每波 +8 金币 · 被敲飞撞击沿途敌人", 20,
                isCompanion: true, new Color(0.35f, 0.85f, 0.75f, 1f),
                tags: new[] { SynergyTag.Economy }, baseDamage: 8f, baseCooldown: 99f, isRanged: false,
                launchEffect: LaunchEffectType.StandardBump, spriteKind: PixelSpriteKind.CompTV));

            AddEntry(new ShopCatalogEntry(
                "comp_cat", "招财猫", "[经济系/灵能] 幸运招财\n特性：战斗中每 6s 掉 1 金币，波次 +12 金币", 26,
                isCompanion: true, new Color(0.98f, 0.84f, 0.35f, 1f),
                tags: new[] { SynergyTag.Economy, SynergyTag.Psychic }, baseDamage: 10f, baseCooldown: 99f, isRanged: false,
                launchEffect: LaunchEffectType.StandardBump, spriteKind: PixelSpriteKind.CompCat));

            AddEntry(new ShopCatalogEntry(
                "item_glove", "毛线手套", "移速 -10%\n生命恢复 +2/s", 16,
                isCompanion: false, new Color(0.85f, 0.4f, 0.45f, 1f),
                spriteKind: PixelSpriteKind.ItemGlove,
                itemModifiers: new[]
                {
                    new StatModifier(StatType.MoveSpeed, ModifierType.Percent, -0.10f),
                    new StatModifier(StatType.HPRegen, ModifierType.Flat, 2f)
                }));

            AddEntry(new ShopCatalogEntry(
                "item_collar", "护颈环", "移速 -15%\n护甲 +6", 22,
                isCompanion: false, new Color(0.55f, 0.65f, 0.85f, 1f),
                spriteKind: PixelSpriteKind.ItemCollar,
                itemModifiers: new[]
                {
                    new StatModifier(StatType.MoveSpeed, ModifierType.Percent, -0.15f),
                    new StatModifier(StatType.Armor, ModifierType.Flat, 6f)
                }));

            AddEntry(new ShopCatalogEntry(
                "item_quill", "羽毛笔", "刷新减免 +20%\n旅伴远程伤 +4", 26,
                isCompanion: false, new Color(0.95f, 0.85f, 0.35f, 1f),
                spriteKind: PixelSpriteKind.ItemQuill,
                itemModifiers: new[]
                {
                    new StatModifier(StatType.RerollDiscount, ModifierType.Percent, 0.20f),
                    new StatModifier(StatType.BrigadeRangedDmg, ModifierType.Flat, 4f)
                }));

            AddEntry(new ShopCatalogEntry(
                "item_badge", "力量徽章", "伤害 +15%\n暴击率 +8%", 20,
                isCompanion: false, new Color(0.95f, 0.35f, 0.35f, 1f),
                spriteKind: PixelSpriteKind.ItemBadge,
                itemModifiers: new[]
                {
                    new StatModifier(StatType.DamagePct, ModifierType.Percent, 0.15f),
                    new StatModifier(StatType.CritRate, ModifierType.Percent, 0.08f)
                }));

            AddEntry(new ShopCatalogEntry(
                "item_clover", "幸运四叶草", "闪避率 +8%\n寻宝/幸运 +10", 18,
                isCompanion: false, new Color(0.35f, 0.9f, 0.45f, 1f),
                spriteKind: PixelSpriteKind.ItemClover,
                itemModifiers: new[]
                {
                    new StatModifier(StatType.DodgeRate, ModifierType.Percent, 0.08f),
                    new StatModifier(StatType.Luck, ModifierType.Flat, 10f)
                }));

            AddEntry(new ShopCatalogEntry(
                "item_spike_armor", "尖刺护甲", "护甲 +8\n碰撞伤害 +12", 24,
                isCompanion: false, new Color(0.65f, 0.78f, 0.92f, 1f),
                spriteKind: PixelSpriteKind.ItemSpikeArmor,
                itemModifiers: new[]
                {
                    new StatModifier(StatType.Armor, ModifierType.Flat, 8f),
                    new StatModifier(StatType.CollisionDmg, ModifierType.Flat, 12f)
                }));

            AddEntry(new ShopCatalogEntry(
                "item_boots", "迅捷跑鞋", "移动速度 +18%\n闪避率 +6%", 19,
                isCompanion: false, new Color(0.30f, 0.72f, 0.98f, 1f),
                spriteKind: PixelSpriteKind.ItemBoots,
                itemModifiers: new[]
                {
                    new StatModifier(StatType.MoveSpeed, ModifierType.Percent, 0.18f),
                    new StatModifier(StatType.DodgeRate, ModifierType.Percent, 0.06f)
                }));

            AddEntry(new ShopCatalogEntry(
                "item_prism", "分裂棱镜", "额外弹幕 +1\n穿透次数 +1", 32,
                isCompanion: false, new Color(0.45f, 0.95f, 1f, 1f),
                spriteKind: PixelSpriteKind.ItemPrism,
                itemModifiers: new[]
                {
                    new StatModifier(StatType.ProjectileCount, ModifierType.Flat, 1f),
                    new StatModifier(StatType.Pierce, ModifierType.Flat, 1f)
                }));

            AddEntry(new ShopCatalogEntry(
                "item_goggles", "猎手目镜", "暴击率 +12%\n暴击伤害 +35%", 25,
                isCompanion: false, new Color(0.95f, 0.42f, 0.30f, 1f),
                spriteKind: PixelSpriteKind.ItemGoggles,
                itemModifiers: new[]
                {
                    new StatModifier(StatType.CritRate, ModifierType.Percent, 0.12f),
                    new StatModifier(StatType.CritDamage, ModifierType.Percent, 0.35f)
                }));

            AddEntry(new ShopCatalogEntry(
                "item_horn", "扩编号角", "旅伴上限 +1\n旅伴攻速 +12%", 30,
                isCompanion: false, new Color(0.98f, 0.78f, 0.28f, 1f),
                spriteKind: PixelSpriteKind.ItemHorn,
                itemModifiers: new[]
                {
                    new StatModifier(StatType.MaxCompanions, ModifierType.Flat, 1f),
                    new StatModifier(StatType.BrigadeAttackSpeed, ModifierType.Percent, 0.12f)
                }));

            // Black Market Exclusive Companions & Relics
            AddEntry(new ShopCatalogEntry(
                "bm_assassin", "暗影刺客", "[黑市/灵能/深渊] 暗影突袭刺客\n特性：追击时暗影瞬移闪现 + 旋风斩 · 伤 18", 2,
                isCompanion: true, new Color(0.55f, 0.22f, 0.85f, 1f),
                tags: new[] { SynergyTag.Psychic, SynergyTag.Curse }, baseDamage: 18f, baseCooldown: 0.70f, isRanged: false,
                launchEffect: LaunchEffectType.WhirlwindSlash, spriteKind: PixelSpriteKind.CompShadow,
                currency: CurrencyType.Diamond, isBlackMarket: true));

            AddEntry(new ShopCatalogEntry(
                "bm_abyss_eye", "深渊魔眼", "[黑市/灵能/深渊] 强力穿透魔弹\n特性：弹幕可穿透 3 个敌人 · 伤 13", 2,
                isCompanion: true, new Color(0.75f, 0.20f, 0.65f, 1f),
                tags: new[] { SynergyTag.Psychic, SynergyTag.Curse }, baseDamage: 13f, baseCooldown: 0.80f, isRanged: true,
                launchEffect: LaunchEffectType.ArcaneNova, spriteKind: PixelSpriteKind.CompAbyssEye,
                currency: CurrencyType.Diamond, isBlackMarket: true));

            AddEntry(new ShopCatalogEntry(
                "bm_gold_tooth", "贪婪金牙", "[黑市永久献祭] 每波工资 +15\n得分倍率 +30% · 永久扣生命上限", 2,
                isCompanion: false, new Color(1f, 0.82f, 0.20f, 1f),
                spriteKind: PixelSpriteKind.ItemGoldTooth,
                currency: CurrencyType.MaxHP, isBlackMarket: true,
                itemModifiers: new[]
                {
                    new StatModifier(StatType.Harvesting, ModifierType.Flat, 15f),
                    new StatModifier(StatType.ScoreMultiplier, ModifierType.Percent, 0.30f)
                }));

            AddEntry(new ShopCatalogEntry(
                "bm_demon_pact", "恶魔契约", "[黑市永久献祭] 伤害 +40%\n暴击率 +15% · 永久扣生命上限", 3,
                isCompanion: false, new Color(0.72f, 0.16f, 0.35f, 1f),
                spriteKind: PixelSpriteKind.ItemDemonPact,
                currency: CurrencyType.MaxHP, isBlackMarket: true,
                itemModifiers: new[]
                {
                    new StatModifier(StatType.DamagePct, ModifierType.Percent, 0.40f),
                    new StatModifier(StatType.CritRate, ModifierType.Percent, 0.15f)
                }));

            AddEntry(new ShopCatalogEntry(
                "bm_blood_chalice", "血契圣杯", "[黑市遗物] 生命偷取 +12%\n旅伴近战伤 +8", 2,
                isCompanion: false, new Color(0.90f, 0.22f, 0.28f, 1f),
                spriteKind: PixelSpriteKind.ItemChalice,
                currency: CurrencyType.Diamond, isBlackMarket: true,
                itemModifiers: new[]
                {
                    new StatModifier(StatType.LifeSteal, ModifierType.Percent, 0.12f),
                    new StatModifier(StatType.BrigadeMeleeDmg, ModifierType.Flat, 8f)
                }));

            AddEntry(new ShopCatalogEntry(
                "bm_frenzy_heart", "狂暴之心", "[黑市永久献祭] 全队攻速 +35%\n移动速度 +15% · 永久扣生命上限", 2,
                isCompanion: false, new Color(0.98f, 0.32f, 0.22f, 1f),
                spriteKind: PixelSpriteKind.Heart,
                currency: CurrencyType.MaxHP, isBlackMarket: true,
                itemModifiers: new[]
                {
                    new StatModifier(StatType.AttackSpeed, ModifierType.Percent, 0.35f),
                    new StatModifier(StatType.BrigadeAttackSpeed, ModifierType.Percent, 0.35f),
                    new StatModifier(StatType.MoveSpeed, ModifierType.Percent, 0.15f)
                }));
        }

        private void AddEntry(ShopCatalogEntry entry)
        {
            _catalogList.Add(entry);
            if (entry.IsBlackMarket) _blackMarketList.Add(entry);
            else _normalShopList.Add(entry);
            _catalogById[entry.Id] = entry;
        }

        public ShopCatalogEntry GetCatalogEntry(string id)
        {
            return id != null && _catalogById.TryGetValue(id, out var entry) ? entry : null;
        }

        public ShopOffer GenerateRandomOffer(int slotIndex, bool isBlackMarket = false)
        {
            var pool = isBlackMarket && _blackMarketList.Count > 0 ? _blackMarketList : _normalShopList;
            if (pool.Count == 0) return null;
            var entry = pool[UnityEngine.Random.Range(0, pool.Count)];
            return new ShopOffer(entry.Id, entry.DisplayName, entry.BasePrice, entry.IsCompanion, entry.Currency);
        }

        public void ApplyPurchasedOffer(ShopOffer offer)
        {
            if (offer == null || !_catalogById.TryGetValue(offer.Id, out var entry)) return;

            if (entry.IsCompanion)
            {
                SpawnCompanion(entry);
            }
            else if (_player != null)
            {
                _purchasedItemCounts[entry.Id] = _purchasedItemCounts.TryGetValue(entry.Id, out int c) ? c + 1 : 1;
                foreach (var mod in entry.ItemModifiers)
                {
                    _player.Stats.AddModifier(mod);
                }
            }
        }

        public void SpawnStarterCompanion(string catalogId)
        {
            var entry = GetCatalogEntry(catalogId);
            if (entry != null && entry.IsCompanion)
            {
                SpawnCompanion(entry);
            }
        }

        public void SpawnCompanion(ShopCatalogEntry entry)
        {
            var go = new GameObject($"Companion_{entry.DisplayName}");
            go.transform.SetParent(transform);
            if (_player != null)
            {
                go.transform.position = _player.transform.position + (Vector3)(UnityEngine.Random.insideUnitCircle.normalized * 1.6f);
            }
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = RuntimeSpriteFactory.GetPixelSprite(entry.SpriteKind);
            sr.sortingOrder = 4;
            VfxManager.Instance?.AttachGroundShadow(go.transform, 0.72f, -0.32f);

            _companions.Add(new CompanionInstance(entry, go));
            RecalculateSynergies();
        }

        public int GetEndOfWaveCompanionGold()
        {
            int gold = 0;
            for (int i = 0; i < _companions.Count; i++)
            {
                if (_companions[i].Config.Id == "comp_tv") gold += 8;
                else if (_companions[i].Config.Id == "comp_cat") gold += 12;
            }
            if (ActiveSynergies.TryGetValue(SynergyTag.Economy, out var eco))
            {
                gold += SynergyCalculator.GetEconomyWaveGoldBonus(eco.Count);
            }
            return gold;
        }

        public void ResetLaunchedStates()
        {
            for (int i = 0; i < _companions.Count; i++)
            {
                var comp = _companions[i];
                comp.BumpActiveTimer = 0f;
                comp.LaunchEffectTimer = 0f;
                comp.Velocity = Vector3.zero;
                comp.BumpHitEnemies.Clear();
                comp.ViewObject.transform.localScale = Vector3.one;
                comp.ViewObject.transform.localRotation = Quaternion.identity;
                comp.WorldWanderTarget = comp.ViewObject.transform.position;
            }
        }

        public void TickShopIdle(float dt)
        {
            if (_player == null || _companions.Count == 0) return;
            for (int i = 0; i < _companions.Count; i++)
            {
                TickAutonomousMovement(_companions[i], 6f, dt);
            }
        }

        public void Tick(float dt)
        {
            if (_player == null || _companions.Count == 0) return;

            float brigadeAspd = _player.Stats.Get(StatType.BrigadeAttackSpeed);
            float range = _player.Stats.Get(StatType.AttackRange);

            for (int i = 0; i < _companions.Count; i++)
            {
                var comp = _companions[i];

                // 1. Movement: launched pinball physics vs independent world-space AI
                if (comp.BumpActiveTimer > 0f)
                {
                    TickLaunchedCompanion(comp, dt);
                }
                else
                {
                    TickAutonomousMovement(comp, range, dt);
                    // 2. Autonomous attack only when not in launched overdrive
                    TickAutonomousAttack(comp, range, brigadeAspd, dt);
                }
            }
        }

        private void HandlePlayerBumpSwing(Vector3 origin, Vector2 pushDir, float radius)
        {
            float radiusSq = radius * radius;
            bool hasInputDir = pushDir.sqrMagnitude > 0.01f;

            // Launch companions within swing radius
            bool launchedAny = false;
            for (int i = 0; i < _companions.Count; i++)
            {
                var comp = _companions[i];
                if (comp.BumpActiveTimer > 0.22f) continue;

                Vector3 toComp = comp.ViewObject.transform.position - origin;
                float distSq = toComp.sqrMagnitude;
                if (distSq > radiusSq) continue;

                // If player is actively moving, launch strictly in movement direction;
                // if standing still, launch strictly outward away from player center.
                Vector3 launchDir = hasInputDir
                    ? (Vector3)pushDir.normalized
                    : (distSq > 0.01f ? toComp.normalized : Vector3.right);

                comp.Velocity = launchDir * 23.5f;
                comp.BumpActiveTimer = 0.70f;
                comp.LaunchEffectTimer = 0f;
                comp.LaunchAngleDeg = Mathf.Atan2(launchDir.y, launchDir.x) * Mathf.Rad2Deg;
                comp.BumpHitEnemies.Clear();
                comp.ViewObject.transform.localScale = new Vector3(1.32f, 1.32f, 1f);
                VfxManager.Instance?.SpawnBurst(comp.ViewObject.transform.position, comp.Config.ThemeColor, 7);
                launchedAny = true;
            }

            if (launchedAny && Camera.main != null)
            {
                Camera.main.GetComponent<CameraFollow2D>()?.TriggerShake(0.10f, 0.08f);
            }

            // Also knock back & damage close enemies hit by the J melee swing
            if (_enemyManager == null) return;
            var enemies = _enemyManager.ActiveEnemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyAgent enemy = enemies[i];
                if (enemy.IsDead) continue;
                Vector3 toEnemy = enemy.transform.position - origin;
                if (toEnemy.sqrMagnitude > radiusSq) continue;

                float swingDmg = (5f + _player.Stats.Get(StatType.CollisionDmg)) * (1f + _player.Stats.Get(StatType.DamagePct));
                var res = DamageCalculator.Resolve(new DamageRequest(
                    rawDamage: swingDmg,
                    critRate: _player.Stats.Get(StatType.CritRate),
                    critDamage: _player.Stats.Get(StatType.CritDamage)));

                if (!res.WasIgnored)
                {
                    enemy.TakeDamage(res.FinalDamage);
                    Vector3 knockDir = toEnemy.sqrMagnitude > 0.01f ? toEnemy.normalized : (hasInputDir ? (Vector3)pushDir : Vector3.right);
                    enemy.transform.position += knockDir * 0.70f;
                    FloatingTextManager.Instance?.SpawnText(
                        enemy.transform.position,
                        res.IsCrit ? $"{res.FinalDamage}!" : res.FinalDamage.ToString(),
                        res.IsCrit ? new Color(1f, 0.85f, 0.2f) : Color.white,
                        isBig: res.IsCrit);
                }
            }
        }

        private void TickLaunchedCompanion(CompanionInstance comp, float dt)
        {
            comp.BumpActiveTimer -= dt;
            Vector3 pos = comp.ViewObject.transform.position + comp.Velocity * dt;
            comp.Velocity *= Mathf.Exp(-2.65f * dt);

            // Bounce off arena walls
            if (pos.x < -ArenaBounds.PlayableHalfX || pos.x > ArenaBounds.PlayableHalfX)
            {
                pos.x = Mathf.Clamp(pos.x, -ArenaBounds.PlayableHalfX, ArenaBounds.PlayableHalfX);
                comp.Velocity = new Vector3(-comp.Velocity.x, comp.Velocity.y, 0f);
            }
            if (pos.y < -ArenaBounds.PlayableHalfY || pos.y > ArenaBounds.PlayableHalfY)
            {
                pos.y = Mathf.Clamp(pos.y, -ArenaBounds.PlayableHalfY, ArenaBounds.PlayableHalfY);
                comp.Velocity = new Vector3(comp.Velocity.x, -comp.Velocity.y, 0f);
            }
            comp.ViewObject.transform.position = pos;
            comp.ViewObject.transform.localScale = Vector3.Lerp(comp.ViewObject.transform.localScale, Vector3.one, dt * 8f);
            float spinDegPerSec = comp.Config.LaunchEffect == LaunchEffectType.ArcaneNova ? 1080f : 900f;
            comp.ViewObject.transform.Rotate(0f, 0f, spinDegPerSec * dt);

            if (comp.BumpActiveTimer <= 0f)
            {
                comp.Velocity = Vector3.zero;
                Vector2 nearPlayer = (Vector2)_player.transform.position + UnityEngine.Random.insideUnitCircle * 3.5f;
                comp.WorldWanderTarget = ArenaBounds.ClampPlayable(new Vector3(nearPlayer.x, nearPlayer.y, 0f));
                comp.WanderTimer = 1.2f;
                comp.OutOfRangeTimer = (pos - _player.transform.position).sqrMagnitude > (6.8f * 6.8f) ? 0.6f : 0f;
                comp.ViewObject.transform.localScale = Vector3.one;
                comp.ViewObject.transform.localRotation = Quaternion.identity;
                return;
            }

            if (comp.Config.LaunchEffect == LaunchEffectType.WhirlwindSlash)
            {
                comp.LaunchEffectTimer -= dt;
                while (comp.LaunchEffectTimer <= 0f)
                {
                    comp.LaunchEffectTimer += 0.060f;
                    SpawnSlashVfx(pos, comp.LaunchAngleDeg);
                    PerformWhirlwindSlash(pos, comp.Config.BaseDamage * 0.35f, comp.Config.Id == "comp_penguin", comp.Config.Id == "comp_bull" ? 1.05f : 0.45f);
                    comp.LaunchAngleDeg += 54f;
                }
                return;
            }

            if (comp.Config.LaunchEffect == LaunchEffectType.ArcaneNova)
            {
                comp.LaunchEffectTimer -= dt;
                while (comp.LaunchEffectTimer <= 0f)
                {
                    comp.LaunchEffectTimer += 0.015f;
                    FireSpinningOrb(pos, comp.LaunchAngleDeg, comp.Config.BaseDamage * 0.26f,
                        appliesSlow: comp.Config.Id == "comp_snowman",
                        pierce: comp.Config.Id == "bm_abyss_eye" ? 3 : 1,
                        speed: 12.5f);
                    comp.LaunchAngleDeg += 16.2f;
                }
            }

            // StandardBump (or ArcaneNova body collision): hit enemies along path
            if (_enemyManager == null) return;
            var enemies = _enemyManager.ActiveEnemies;
            for (int eIdx = 0; eIdx < enemies.Count; eIdx++)
            {
                EnemyAgent enemy = enemies[eIdx];
                if (enemy.IsDead || !comp.BumpHitEnemies.Add(enemy.GetInstanceID())) continue;

                float hitR = enemy.Radius + 0.55f;
                if ((enemy.transform.position - pos).sqrMagnitude <= hitR * hitR)
                {
                    float baseBump = Mathf.Max(10f, comp.Config.BaseDamage + _player.Stats.Get(StatType.BrigadeMeleeDmg));
                    float raw = baseBump * (1f + _player.Stats.Get(StatType.DamagePct));
                    var res = DamageCalculator.Resolve(new DamageRequest(
                        rawDamage: raw,
                        critRate: _player.Stats.Get(StatType.CritRate),
                        critDamage: _player.Stats.Get(StatType.CritDamage)));

                    if (!res.WasIgnored)
                    {
                        enemy.TakeDamage(res.FinalDamage);
                        enemy.transform.position += comp.Velocity.normalized * 1.15f;
                        VfxManager.Instance?.SpawnBurst(enemy.transform.position, new Color(1f, 0.85f, 0.3f), 4);
                        FloatingTextManager.Instance?.SpawnText(
                            enemy.transform.position,
                            res.IsCrit ? $"{res.FinalDamage}!" : res.FinalDamage.ToString(),
                            res.IsCrit ? new Color(1f, 0.85f, 0.2f) : Color.white,
                            isBig: res.IsCrit);
                    }
                }
            }
        }

        private void PerformWhirlwindSlash(Vector3 center, float baseDmg, bool appliesSlow = false, float knockback = 0.45f)
        {
            if (_enemyManager == null) return;
            const float slashRadiusSq = 2.1f * 2.1f;
            var enemies = _enemyManager.ActiveEnemies;

            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyAgent enemy = enemies[i];
                if (enemy.IsDead) continue;
                Vector3 toEnemy = enemy.transform.position - center;
                if (toEnemy.sqrMagnitude > slashRadiusSq) continue;

                float raw = (baseDmg + _player.Stats.Get(StatType.BrigadeMeleeDmg)) * (1f + _player.Stats.Get(StatType.DamagePct));
                var res = DamageCalculator.Resolve(new DamageRequest(
                    rawDamage: raw,
                    critRate: _player.Stats.Get(StatType.CritRate),
                    critDamage: _player.Stats.Get(StatType.CritDamage)));

                if (!res.WasIgnored)
                {
                    enemy.TakeDamage(res.FinalDamage);
                    if (appliesSlow) enemy.ApplySlow(2.0f);
                    if (toEnemy.sqrMagnitude > 0.01f) enemy.transform.position += toEnemy.normalized * knockback;
                    FloatingTextManager.Instance?.SpawnText(
                        enemy.transform.position,
                        res.IsCrit ? $"{res.FinalDamage}!" : res.FinalDamage.ToString(),
                        res.IsCrit ? new Color(1f, 0.85f, 0.2f) : new Color(1f, 0.7f, 0.4f),
                        isBig: res.IsCrit);
                }
            }
        }

        private void SpawnSlashVfx(Vector3 center, float angleDeg)
        {
            var go = new GameObject("WhirlwindSlashVFX");
            float rad = angleDeg * Mathf.Deg2Rad;
            Vector3 offset = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * 1.15f;
            go.transform.position = center + offset;
            go.transform.rotation = Quaternion.Euler(0f, 0f, angleDeg - 90f);
            go.transform.localScale = new Vector3(1.6f, 1.3f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = RuntimeSpriteFactory.GetPixelSprite(PixelSpriteKind.SlashArc);
            sr.color = new Color(1f, 0.78f, 0.35f, 0.9f);
            sr.sortingOrder = 7;
            Destroy(go, 0.14f);
        }

        private void FireSpinningOrb(Vector3 origin, float angleDeg, float baseDmg, bool appliesSlow = false, int pierce = 1, float speed = 10.0f)
        {
            if (_projectileManager == null) return;
            float dmg = (baseDmg + _player.Stats.Get(StatType.BrigadeRangedDmg)) * (1f + _player.Stats.Get(StatType.DamagePct));
            float critRate = _player.Stats.Get(StatType.CritRate);
            float critDmg = _player.Stats.Get(StatType.CritDamage);

            float rad = angleDeg * Mathf.Deg2Rad;
            _projectileManager.SpawnProjectile(origin, new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)), dmg, critRate, critDmg, pierce, appliesSlow, speed: speed);
        }

        private void TickAutonomousMovement(CompanionInstance comp, float range, float dt)
        {
            Vector3 current = comp.ViewObject.transform.position;
            Vector3 playerPos = _player.transform.position;
            Vector3 toPlayer = playerPos - current;
            float distFromPlayer = toPlayer.magnitude;

            // Soft leash: if outside player's view/range for > 0.9s, briskly return into range
            const float leashRadius = 6.8f;
            if (distFromPlayer > leashRadius)
            {
                comp.OutOfRangeTimer += dt;
                if (comp.OutOfRangeTimer >= 0.9f)
                {
                    comp.IsReturning = true;
                }
            }
            else
            {
                comp.OutOfRangeTimer = 0f;
                if (comp.IsReturning && distFromPlayer <= 4.0f)
                {
                    comp.IsReturning = false;
                }
            }

            if (comp.IsReturning)
            {
                Vector3 dirBack = distFromPlayer > 0.01f ? toPlayer / distFromPlayer : Vector3.zero;
                current += dirBack * (11.0f * dt);
                comp.ViewObject.transform.position = ArenaBounds.ClampPlayable(current);
                return;
            }

            comp.WanderTimer -= dt;
            if (comp.WanderTimer <= 0f || (comp.WorldWanderTarget - current).sqrMagnitude < 0.35f)
            {
                comp.WanderTimer = UnityEngine.Random.Range(1.5f, 3.2f);
                Vector2 randomSpot = (Vector2)playerPos + UnityEngine.Random.insideUnitCircle * 6.0f;
                comp.WorldWanderTarget = ArenaBounds.ClampPlayable(new Vector3(randomSpot.x, randomSpot.y, 0f));
            }

            Vector3 desiredDir = (comp.WorldWanderTarget - current).normalized;
            float moveSpeed = 2.4f;

            if (_enemyManager != null && comp.Config.BaseCooldown < 50f)
            {
                EnemyAgent nearest = _enemyManager.FindNearestEnemy(current, range * 1.4f);
                if (nearest != null)
                {
                    Vector3 toEnemy = nearest.transform.position - current;
                    float dist = toEnemy.magnitude;
                    if (!comp.Config.IsRanged)
                    {
                        // Melee: aggressively chase enemy
                        desiredDir = dist > 0.1f ? toEnemy / dist : Vector3.zero;
                        moveSpeed = 4.6f;

                        // Signature trait: Shadow Assassin blinks closer on cooldown
                        if (comp.Config.Id == "bm_assassin" && dist > 2.2f && dist < 6.5f)
                        {
                            comp.SpecialTimer -= dt;
                            if (comp.SpecialTimer <= 0f)
                            {
                                comp.SpecialTimer = 3.2f;
                                VfxManager.Instance?.SpawnBurst(current, new Color(0.55f, 0.22f, 0.85f), 5);
                                current = nearest.transform.position - desiredDir * 1.1f;
                                VfxManager.Instance?.SpawnBurst(current, new Color(0.55f, 0.22f, 0.85f), 5);
                            }
                        }
                    }
                    else
                    {
                        // Ranged: kite at mid-range (back away if too close, approach if too far)
                        if (dist < 3.2f && dist > 0.05f)
                        {
                            desiredDir = -toEnemy / dist;
                            moveSpeed = 3.6f;
                        }
                        else if (dist > 6.5f)
                        {
                            desiredDir = toEnemy / dist;
                            moveSpeed = 3.2f;
                        }
                    }
                }
            }

            current += desiredDir * (moveSpeed * dt);
            comp.ViewObject.transform.position = ArenaBounds.ClampPlayable(current);
        }

        private void TickAutonomousAttack(CompanionInstance comp, float range, float brigadeAspd, float dt)
        {
            // Signature trait: Lucky Cat spawns a bonus coin on the floor every 6s
            if (comp.Config.Id == "comp_cat" && _dropManager != null)
            {
                comp.SpecialTimer += dt;
                if (comp.SpecialTimer >= 6.0f)
                {
                    comp.SpecialTimer = 0f;
                    _dropManager.SpawnCoin(comp.ViewObject.transform.position, 1);
                    FloatingTextManager.Instance?.SpawnText(comp.ViewObject.transform.position, "+1 招财!", new Color(1f, 0.85f, 0.2f));
                }
            }

            if (comp.Config.BaseDamage <= 0f || comp.Config.BaseCooldown >= 50f || _enemyManager == null) return;

            comp.CooldownTimer -= dt;
            if (comp.CooldownTimer > 0f) return;

            if (comp.Config.IsRanged)
            {
                if (_projectileManager == null) return;
                EnemyAgent target = _enemyManager.FindNearestEnemy(comp.ViewObject.transform.position, range);
                if (target == null) return;

                comp.CooldownTimer = DamageCalculator.CalculateCooldown(comp.Config.BaseCooldown, brigadeAspd);
                float dmg = (comp.Config.BaseDamage + _player.Stats.Get(StatType.BrigadeRangedDmg)) * (1f + _player.Stats.Get(StatType.DamagePct));
                Vector2 dir = ((Vector2)(target.transform.position - comp.ViewObject.transform.position)).normalized;

                bool slow = comp.Config.Id == "comp_snowman";
                int pierce = comp.Config.Id == "bm_abyss_eye" ? 3 : 1;

                if (comp.Config.Id == "comp_shaman")
                {
                    // Signature trait: Shaman fires 2 spread orbs (-10 deg, +10 deg)
                    Vector2 dirA = Quaternion.Euler(0f, 0f, -10f) * dir;
                    Vector2 dirB = Quaternion.Euler(0f, 0f, 10f) * dir;
                    _projectileManager.SpawnProjectile(comp.ViewObject.transform.position, dirA, dmg, _player.Stats.Get(StatType.CritRate), _player.Stats.Get(StatType.CritDamage), pierce, slow);
                    _projectileManager.SpawnProjectile(comp.ViewObject.transform.position, dirB, dmg, _player.Stats.Get(StatType.CritRate), _player.Stats.Get(StatType.CritDamage), pierce, slow);
                }
                else
                {
                    _projectileManager.SpawnProjectile(
                        comp.ViewObject.transform.position,
                        dir,
                        dmg,
                        _player.Stats.Get(StatType.CritRate),
                        _player.Stats.Get(StatType.CritDamage),
                        pierce,
                        slow);
                }
            }
            else
            {
                // Melee autonomous strike against closest enemy within 1.55 units
                EnemyAgent target = _enemyManager.FindNearestEnemy(comp.ViewObject.transform.position, 1.55f);
                if (target == null) return;

                comp.CooldownTimer = DamageCalculator.CalculateCooldown(comp.Config.BaseCooldown, brigadeAspd);
                float dmg = (comp.Config.BaseDamage + _player.Stats.Get(StatType.BrigadeMeleeDmg)) * (1f + _player.Stats.Get(StatType.DamagePct));
                var res = DamageCalculator.Resolve(new DamageRequest(
                    rawDamage: dmg,
                    critRate: _player.Stats.Get(StatType.CritRate),
                    critDamage: _player.Stats.Get(StatType.CritDamage)));

                if (!res.WasIgnored)
                {
                    target.TakeDamage(res.FinalDamage);
                    if (comp.Config.Id == "comp_penguin") target.ApplySlow(2.0f);
                    float knock = comp.Config.Id == "comp_bull" ? 1.5f : 0.45f;
                    Vector3 pushDir = (target.transform.position - comp.ViewObject.transform.position).normalized;
                    target.transform.position += pushDir * knock;
                    FloatingTextManager.Instance?.SpawnText(
                        target.transform.position,
                        res.IsCrit ? $"{res.FinalDamage}!" : res.FinalDamage.ToString(),
                        res.IsCrit ? new Color(1f, 0.85f, 0.2f) : Color.white,
                        isBig: res.IsCrit);
                }
            }
        }

        private void RecalculateSynergies()
        {
            var tagLists = new List<IEnumerable<SynergyTag>>(_companions.Count);
            for (int i = 0; i < _companions.Count; i++)
            {
                tagLists.Add(_companions[i].Config.Tags);
            }
            ActiveSynergies = SynergyCalculator.Evaluate(tagLists);

            if (_player == null) return;
            _player.Stats.RemoveModifiersFromSource(this);

            if (ActiveSynergies.TryGetValue(SynergyTag.Primitive, out var prim) && prim.ActiveTier > 0)
            {
                _player.Stats.AddModifier(new StatModifier(StatType.BrigadeAttackSpeed, ModifierType.Percent, SynergyCalculator.GetPrimitiveAttackSpeedBonus(prim.Count), this));
            }
            if (ActiveSynergies.TryGetValue(SynergyTag.Psychic, out var psy) && psy.ActiveTier > 0)
            {
                _player.Stats.AddModifier(new StatModifier(StatType.DamagePct, ModifierType.Percent, SynergyCalculator.GetPsychicDamageBonus(psy.Count), this));
                _player.Stats.AddModifier(new StatModifier(StatType.CritRate, ModifierType.Percent, psy.Count >= 4 ? 0.12f : 0.05f, this));
            }
            if (ActiveSynergies.TryGetValue(SynergyTag.Blade, out var blade) && blade.ActiveTier > 0)
            {
                _player.Stats.AddModifier(new StatModifier(StatType.BrigadeMeleeDmg, ModifierType.Flat, SynergyCalculator.GetBladeMeleeBonus(blade.Count), this));
            }
            if (ActiveSynergies.TryGetValue(SynergyTag.Frost, out var frost) && frost.ActiveTier > 0)
            {
                _player.Stats.AddModifier(new StatModifier(StatType.Armor, ModifierType.Flat, SynergyCalculator.GetFrostArmorBonus(frost.Count), this));
                _player.Stats.AddModifier(new StatModifier(StatType.MoveSpeed, ModifierType.Percent, frost.Count >= 4 ? 0.20f : 0.10f, this));
            }
            if (ActiveSynergies.TryGetValue(SynergyTag.Curse, out var curse) && curse.ActiveTier > 0)
            {
                _player.Stats.AddModifier(new StatModifier(StatType.CritDamage, ModifierType.Percent, SynergyCalculator.GetCurseCritDmgBonus(curse.Count), this));
            }
        }
    }
}
