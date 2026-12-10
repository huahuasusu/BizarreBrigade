using System;
using System.Collections.Generic;
using BizarreBrigade.Core;
using BizarreBrigade.Gameplay.Modules;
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
        public ElementType Element { get; }
        public CurrencyType Currency { get; }
        public string CurrencyId { get; }
        public bool IsBlackMarket { get; }
        public StatModifier[] ItemModifiers { get; }
        public ItemModifierDto[] RawModifiers { get; }
        public IReadOnlyList<AbilityModuleConfigDto> Modules { get; }

        public ShopCatalogEntry(
            string id, string displayName, string description, int basePrice,
            bool isCompanion, Color themeColor, SynergyTag[] tags = null,
            float baseDamage = 0f, float baseCooldown = 1f, bool isRanged = true,
            LaunchEffectType launchEffect = LaunchEffectType.StandardBump,
            PixelSpriteKind spriteKind = PixelSpriteKind.CompJungle,
            CurrencyType currency = CurrencyType.Gold,
            bool isBlackMarket = false,
            StatModifier[] itemModifiers = null,
            ElementType element = ElementType.Physical,
            string currencyId = null,
            ItemModifierDto[] rawModifiers = null,
            IReadOnlyList<AbilityModuleConfigDto> modules = null)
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
            Element = element;
            CurrencyId = string.IsNullOrWhiteSpace(currencyId) ? ShopLogic.ToCurrencyId(currency) : currencyId;
            Currency = ShopLogic.ToCurrencyType(CurrencyId);
            IsBlackMarket = isBlackMarket;
            ItemModifiers = itemModifiers ?? Array.Empty<StatModifier>();
            RawModifiers = rawModifiers ?? Array.Empty<ItemModifierDto>();
            Modules = modules ?? Array.Empty<AbilityModuleConfigDto>();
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
        public readonly List<BoundModuleInstance> BoundModules = new List<BoundModuleInstance>();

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
            for (int i = 0; i < _companions.Count; i++)
            {
                var mods = _companions[i].BoundModules;
                for (int m = 0; m < mods.Count; m++) mods[m].Module.OnCleanup(mods[m].Context);
            }
        }

        private void BuildCatalog()
        {
            _catalogList.Clear();
            _normalShopList.Clear();
            _blackMarketList.Clear();
            _catalogById.Clear();

            ConfigDatabase db = ConfigDatabase.GetOrLoadDefault();

            foreach (var c in db.Companions)
            {
                ColorUtility.TryParseHtmlString(c.colorHex, out Color col);
                var tags = new List<SynergyTag>(c.tags != null ? c.tags.Length : 0);
                if (c.tags != null)
                {
                    for (int i = 0; i < c.tags.Length; i++)
                    {
                        if (Enum.TryParse<SynergyTag>(c.tags[i], out var tag)) tags.Add(tag);
                    }
                }

                AddEntry(new ShopCatalogEntry(
                    c.id,
                    c.displayName,
                    c.description,
                    c.basePrice,
                    isCompanion: true,
                    col,
                    tags: tags.ToArray(),
                    baseDamage: c.baseDamage,
                    baseCooldown: c.baseCooldown,
                    isRanged: c.isRanged,
                    launchEffect: ParseEnum(c.launchEffect, LaunchEffectType.StandardBump),
                    spriteKind: ParseEnum(c.spriteKind, PixelSpriteKind.CompJungle),
                    currency: ParseEnum(c.currency, CurrencyType.Gold),
                    isBlackMarket: c.isBlackMarket,
                    element: ParseEnum(c.element, ElementType.Physical),
                    currencyId: c.EffectiveCurrencyId,
                    modules: c.modules));
            }

            foreach (var item in db.Items)
            {
                ColorUtility.TryParseHtmlString(item.colorHex, out Color col);
                var mods = new List<StatModifier>(item.modifiers != null ? item.modifiers.Length : 0);
                if (item.modifiers != null)
                {
                    for (int i = 0; i < item.modifiers.Length; i++)
                    {
                        var m = item.modifiers[i];
                        if (Enum.TryParse<StatType>(m.stat, out var stat) &&
                            Enum.TryParse<ModifierType>(m.type, out var modType))
                        {
                            mods.Add(new StatModifier(stat, modType, m.value));
                        }
                    }
                }

                AddEntry(new ShopCatalogEntry(
                    item.id,
                    item.displayName,
                    item.description,
                    item.basePrice,
                    isCompanion: false,
                    col,
                    spriteKind: ParseEnum(item.spriteKind, PixelSpriteKind.ItemGlove),
                    currency: ParseEnum(item.currency, CurrencyType.Gold),
                    isBlackMarket: item.isBlackMarket,
                    itemModifiers: mods.ToArray(),
                    currencyId: item.EffectiveCurrencyId,
                    rawModifiers: item.modifiers));
            }
        }

        private static T ParseEnum<T>(string raw, T fallback) where T : struct
        {
            return Enum.TryParse<T>(raw, out T parsed) ? parsed : fallback;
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
            return new ShopOffer(entry.Id, entry.DisplayName, entry.BasePrice, entry.IsCompanion, entry.CurrencyId);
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
                if (entry.RawModifiers != null && entry.RawModifiers.Length > 0)
                {
                    for (int i = 0; i < entry.RawModifiers.Length; i++)
                    {
                        var rm = entry.RawModifiers[i];
                        var mt = Enum.TryParse<ModifierType>(rm.type, true, out var parsed) ? parsed : ModifierType.Flat;
                        _player.Stats.AddStatModifierByKey(rm.stat, mt, rm.value);
                    }
                }
                else
                {
                    foreach (var mod in entry.ItemModifiers)
                    {
                        _player.Stats.AddModifier(mod);
                    }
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

            var comp = new CompanionInstance(entry, go);
            if (entry.Modules != null)
            {
                for (int i = 0; i < entry.Modules.Count; i++)
                {
                    var modDto = entry.Modules[i];
                    var modInst = AbilityModuleRegistry.CreateInstance(modDto.moduleId);
                    if (modInst == null) continue;
                    var ctx = new AbilityContext
                    {
                        OwnerTransform = go.transform,
                        Player = _player,
                        Companion = comp,
                        EnemyManager = _enemyManager,
                        ProjectileManager = _projectileManager,
                        DropManager = _dropManager,
                        Config = modDto
                    };
                    comp.BoundModules.Add(new BoundModuleInstance(modInst, ctx));
                }
            }

            _companions.Add(comp);
            RecalculateSynergies();
        }

        public void NotifyEnemyKilled(EnemyAgent killed)
        {
            for (int i = 0; i < _companions.Count; i++)
            {
                var mods = _companions[i].BoundModules;
                for (int m = 0; m < mods.Count; m++)
                {
                    mods[m].Module.OnKillEnemy(mods[m].Context, killed);
                }
            }
        }

        public void NotifyWaveEnd(ShopLogic shop)
        {
            for (int i = 0; i < _companions.Count; i++)
            {
                var mods = _companions[i].BoundModules;
                for (int m = 0; m < mods.Count; m++)
                {
                    mods[m].Module.OnWaveEnd(mods[m].Context, shop);
                }
            }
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
                TickCompanionBoundModules(comp, dt);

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

        private void TickCompanionBoundModules(CompanionInstance comp, float dt)
        {
            if (comp.BoundModules.Count == 0) return;
            float dmgBonus = comp.Config.IsRanged ? _player.Stats.Get(StatType.BrigadeRangedDmg) : _player.Stats.Get(StatType.BrigadeMeleeDmg);
            float baseDmg = (comp.Config.BaseDamage + dmgBonus) * (1f + _player.Stats.Get(StatType.DamagePct));
            float critRate = _player.Stats.Get(StatType.CritRate);
            float critDmg = _player.Stats.Get(StatType.CritDamage);

            for (int i = 0; i < comp.BoundModules.Count; i++)
            {
                var ctx = comp.BoundModules[i].Context;
                ctx.DeltaTime = dt;
                ctx.BaseDamage = baseDmg;
                ctx.CritRate = critRate;
                ctx.CritDamage = critDmg;
                ctx.EnemyManager = _enemyManager;
                ctx.ProjectileManager = _projectileManager;
                ctx.DropManager = _dropManager;
                comp.BoundModules[i].Module.OnTick(ctx);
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
                    enemy.TakeDamage(res.FinalDamage, origin);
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

            bool launchHandledByModule = false;
            float launchBonus = comp.Config.IsRanged ? _player.Stats.Get(StatType.BrigadeRangedDmg) : _player.Stats.Get(StatType.BrigadeMeleeDmg);
            float launchRawDmg = (comp.Config.BaseDamage + launchBonus) * (1f + _player.Stats.Get(StatType.DamagePct));
            for (int i = 0; i < comp.BoundModules.Count; i++)
            {
                var ctx = comp.BoundModules[i].Context;
                ctx.DeltaTime = dt;
                ctx.BaseDamage = launchRawDmg;
                ctx.CritRate = _player.Stats.Get(StatType.CritRate);
                ctx.CritDamage = _player.Stats.Get(StatType.CritDamage);
                if (comp.BoundModules[i].Module.TryExecuteLaunchTick(ctx))
                {
                    launchHandledByModule = true;
                }
            }
            if (launchHandledByModule)
            {
                if (comp.Config.LaunchEffect == LaunchEffectType.WhirlwindSlash) return;
            }
            else if (comp.Config.LaunchEffect == LaunchEffectType.WhirlwindSlash)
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
            else if (comp.Config.LaunchEffect == LaunchEffectType.ArcaneNova)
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
                        enemy.TakeDamage(res.FinalDamage, pos);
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
                    enemy.TakeDamage(res.FinalDamage, center);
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
            if (comp.Config.BaseDamage <= 0f || comp.Config.BaseCooldown >= 50f || _enemyManager == null) return;

            comp.CooldownTimer -= dt;
            if (comp.CooldownTimer > 0f) return;

            if (comp.BoundModules.Count > 0)
            {
                EnemyAgent modTarget = _enemyManager.FindNearestEnemy(comp.ViewObject.transform.position, comp.Config.IsRanged ? range : 1.8f);
                if (modTarget != null)
                {
                    float bonus = comp.Config.IsRanged ? _player.Stats.Get(StatType.BrigadeRangedDmg) : _player.Stats.Get(StatType.BrigadeMeleeDmg);
                    float raw = (comp.Config.BaseDamage + bonus) * (1f + _player.Stats.Get(StatType.DamagePct));
                    bool executedAttack = false;
                    for (int i = 0; i < comp.BoundModules.Count; i++)
                    {
                        var ctx = comp.BoundModules[i].Context;
                        ctx.TargetEnemy = modTarget;
                        ctx.BaseDamage = raw;
                        ctx.CritRate = _player.Stats.Get(StatType.CritRate);
                        ctx.CritDamage = _player.Stats.Get(StatType.CritDamage);
                        if (comp.BoundModules[i].Module.TryExecuteAttack(ctx)) executedAttack = true;
                    }
                    if (executedAttack)
                    {
                        comp.CooldownTimer = DamageCalculator.CalculateCooldown(comp.Config.BaseCooldown, brigadeAspd);
                        return;
                    }
                }
            }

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
                    target.TakeDamage(res.FinalDamage, comp.ViewObject.transform.position);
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
