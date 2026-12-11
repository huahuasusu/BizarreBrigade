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

    public enum CompanionWanderStyle
    {
        MeleeCharger,
        RangedOrbiter,
        ErraticFlutter,
        LootScavenger,
        OrbitBodyguard
    }

    public sealed class CompanionInstance
    {
        public ShopCatalogEntry Config { get; }
        public GameObject ViewObject { get; }
        public SpriteRenderer Renderer { get; }
        public float CooldownTimer { get; set; }
        public Vector3 Velocity { get; set; }
        public Vector3 SmoothVelocity { get; set; }
        public float BumpActiveTimer { get; set; }
        public float FrenzyTimer { get; set; }
        public float ChainOverdriveMultiplier { get; set; } = 1f;
        public int ChainId => ViewObject != null ? ViewObject.GetInstanceID() : 0;
        public float LaunchEffectTimer { get; set; }
        public float LaunchAngleDeg { get; set; }
        public Vector3 WorldWanderTarget { get; set; }
        public float WanderTimer { get; set; }
        public float PauseTimer { get; set; }
        public float DashBurstTimer { get; set; }
        public float OutOfRangeTimer { get; set; }
        public float SpecialTimer { get; set; }
        public float NoiseSeed { get; set; }
        public int StrafeSign { get; set; }
        public float OrbitAngle { get; set; }
        public float OrbitRadius { get; set; }
        public float AnimPhase { get; set; }
        public CompanionWanderStyle WanderStyle { get; set; }
        public UnitPersonality Personality { get; }
        public PersonalityProfile PersonalityProfile { get; }
        public float BaseScaleFactor { get; }
        public int StarLevel { get; set; } = 1;
        public float StarDamageMultiplier => StarLevel >= 3 ? 3.0f : (StarLevel == 2 ? 1.75f : 1.0f);
        public float StarScaleMultiplier => StarLevel >= 3 ? 1.38f : (StarLevel == 2 ? 1.20f : 1.0f);
        public float EffectiveScale => BaseScaleFactor * StarScaleMultiplier;
        public bool IsReturning { get; set; }

        public void RefreshStarVisuals()
        {
            if (ViewObject == null) return;
            ViewObject.transform.localScale = Vector3.one * EffectiveScale;
            var aura = ViewObject.transform.Find("AllyAura");
            if (aura != null)
            {
                var sr = aura.GetComponent<SpriteRenderer>();
                if (sr != null)
                {
                    sr.color = StarLevel >= 3
                        ? new Color(1.00f, 0.84f, 0.22f, 0.92f)
                        : (StarLevel == 2 ? new Color(0.78f, 0.90f, 1.00f, 0.85f) : new Color(0.32f, 0.94f, 0.62f, 0.68f));
                }
                aura.localScale = new Vector3(0.96f * StarScaleMultiplier, 0.44f * StarScaleMultiplier, 1f);
            }
        }
        public readonly HashSet<int> BumpHitEnemies = new HashSet<int>();
        public readonly List<BoundModuleInstance> BoundModules = new List<BoundModuleInstance>();

        public CompanionInstance(ShopCatalogEntry config, GameObject viewObject, UnitPersonality? forcedPersonality = null)
        {
            Config = config;
            ViewObject = viewObject;
            Renderer = viewObject.GetComponent<SpriteRenderer>();
            WorldWanderTarget = viewObject.transform.position;
            NoiseSeed = UnityEngine.Random.Range(0f, 100f);
            StrafeSign = UnityEngine.Random.value > 0.5f ? 1 : -1;
            OrbitAngle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            OrbitRadius = UnityEngine.Random.Range(2.1f, 4.4f);
            AnimPhase = UnityEngine.Random.Range(0f, 6.28f);
            WanderStyle = ResolveStyle(config);
            Personality = forcedPersonality ?? UnitPersonalitySystem.RollCompanionPersonality();
            PersonalityProfile = UnitPersonalitySystem.GetProfile(Personality);
            BaseScaleFactor = PersonalityProfile.SizeMultiplier * UnityEngine.Random.Range(0.96f, 1.04f);
        }

        private static CompanionWanderStyle ResolveStyle(ShopCatalogEntry cfg)
        {
            if (cfg == null) return CompanionWanderStyle.RangedOrbiter;
            if (cfg.BaseCooldown >= 50f || cfg.Id == "comp_cat" || cfg.Id == "comp_tv")
                return CompanionWanderStyle.LootScavenger;
            if (cfg.Id == "bm_assassin" || cfg.Id == "bm_abyss_eye")
                return CompanionWanderStyle.ErraticFlutter;
            if (!cfg.IsRanged)
                return UnityEngine.Random.value > 0.35f ? CompanionWanderStyle.MeleeCharger : CompanionWanderStyle.OrbitBodyguard;
            return UnityEngine.Random.value > 0.25f ? CompanionWanderStyle.RangedOrbiter : CompanionWanderStyle.ErraticFlutter;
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
            if (_player != null)
            {
                _player.OnBumpSwing -= HandlePlayerBumpSwing;
                _player.OnParrySuccess -= HandlePlayerParrySuccess;
                _player.HasChainableCompanions = null;
                _player.TryPickChainCompanion = null;
                _player.CountUnchainedCompanions = null;
                _player.LaunchChainedCompanion = null;
            }
            _player = player;
            if (_player != null)
            {
                _player.OnBumpSwing += HandlePlayerBumpSwing;
                _player.OnParrySuccess += HandlePlayerParrySuccess;
                _player.HasChainableCompanions = () => _companions.Count > 0;
                _player.TryPickChainCompanion = TryPickChainCandidate;
                _player.CountUnchainedCompanions = CountUnchainedCompanions;
                _player.LaunchChainedCompanion = LaunchCompanionFromChain;
            }
            _enemyManager = enemyManager;
            _projectileManager = projectileManager;
            _dropManager = dropManager;
            BuildCatalog();
        }

        private void OnDestroy()
        {
            if (_player != null)
            {
                _player.OnBumpSwing -= HandlePlayerBumpSwing;
                _player.OnParrySuccess -= HandlePlayerParrySuccess;
                _player.HasChainableCompanions = null;
                _player.TryPickChainCompanion = null;
                _player.CountUnchainedCompanions = null;
                _player.LaunchChainedCompanion = null;
            }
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
                _player.ApplyLoneWolfModifiers(_player.Stats.GetInt(StatType.MaxCompanions), _companions.Count);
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

        public void SpawnRandomTrainingCompanion()
        {
            var candidates = new List<ShopCatalogEntry>();
            for (int i = 0; i < _catalogList.Count; i++)
            {
                if (_catalogList[i].IsCompanion) candidates.Add(_catalogList[i]);
            }
            if (candidates.Count == 0) return;
            SpawnCompanion(candidates[UnityEngine.Random.Range(0, candidates.Count)]);
        }

        public void SpawnFullTrainingSquad()
        {
            int maxSlots = _player != null ? Mathf.Max(6, _player.Stats.GetInt(StatType.MaxCompanions)) : 6;
            string[] preferredOrder =
            {
                "comp_fox", "comp_primitive", "comp_shaman", "comp_penguin",
                "comp_snowman", "comp_cat", "comp_bull", "comp_tv",
                "bm_assassin", "bm_abyss_eye"
            };
            for (int i = 0; i < preferredOrder.Length && _companions.Count < maxSlots; i++)
            {
                string cid = preferredOrder[i];
                bool owned = false;
                for (int j = 0; j < _companions.Count; j++)
                {
                    if (_companions[j] != null && _companions[j].Config.Id == cid) { owned = true; break; }
                }
                if (!owned && _catalogById.TryGetValue(cid, out var entry) && entry.IsCompanion)
                {
                    SpawnCompanion(entry);
                }
            }
        }

        public int GetOwnedCopyCount(string companionId, int starFilter = 0)
        {
            if (string.IsNullOrEmpty(companionId)) return 0;
            int count = 0;
            for (int i = 0; i < _companions.Count; i++)
            {
                if (_companions[i].Config.Id == companionId && (starFilter <= 0 || _companions[i].StarLevel == starFilter))
                {
                    count++;
                }
            }
            return count;
        }

        public bool CanMergeCompanionWhenFull(string companionId)
        {
            return GetOwnedCopyCount(companionId, 1) >= 2;
        }

        public void ClearAllCompanions()
        {
            for (int i = _companions.Count - 1; i >= 0; i--)
            {
                var comp = _companions[i];
                for (int m = 0; m < comp.BoundModules.Count; m++)
                {
                    comp.BoundModules[m].Module.OnCleanup(comp.BoundModules[m].Context);
                }
                if (comp.ViewObject != null) Destroy(comp.ViewObject);
            }
            _companions.Clear();
            RecalculateSynergies();
        }

        public void SpawnCompanion(ShopCatalogEntry entry, UnitPersonality? forcedPersonality = null)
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
            VfxManager.Instance?.AttachAllyAura(go.transform, new Color(0.32f, 0.94f, 0.62f, 0.68f), 0.96f, -0.31f, showPlayerMarker: false);

            var comp = new CompanionInstance(entry, go, forcedPersonality);
            sr.color = comp.PersonalityProfile.TintColor;
            go.transform.localScale = Vector3.one * comp.BaseScaleFactor;
            if (comp.Personality != UnitPersonality.Steady)
            {
                FloatingTextManager.Instance?.SpawnText(go.transform.position + Vector3.up * 0.65f, $"[{comp.PersonalityProfile.DisplayName}]", comp.PersonalityProfile.TintColor);
            }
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
            TryMergeCompanions(entry.Id);
            RecalculateSynergies();
        }

        public bool TryMergeCompanions(string catalogId)
        {
            if (string.IsNullOrEmpty(catalogId)) return false;
            bool mergedAny = false;
            for (int star = 1; star <= 2; star++)
            {
                while (true)
                {
                    var matching = new List<CompanionInstance>(3);
                    for (int i = 0; i < _companions.Count; i++)
                    {
                        if (_companions[i].Config.Id == catalogId && _companions[i].StarLevel == star)
                        {
                            matching.Add(_companions[i]);
                            if (matching.Count == 3) break;
                        }
                    }
                    if (matching.Count < 3) break;

                    CompanionInstance keeper = matching[0];
                    keeper.StarLevel = star + 1;
                    keeper.RefreshStarVisuals();

                    for (int k = 1; k < 3; k++)
                    {
                        CompanionInstance sacrifice = matching[k];
                        for (int m = 0; m < sacrifice.BoundModules.Count; m++)
                        {
                            sacrifice.BoundModules[m].Module.OnCleanup(sacrifice.BoundModules[m].Context);
                        }
                        _companions.Remove(sacrifice);
                        if (sacrifice.ViewObject != null) Destroy(sacrifice.ViewObject);
                    }

                    if (keeper.ViewObject != null)
                    {
                        Vector3 pos = keeper.ViewObject.transform.position;
                        Color burstCol = keeper.StarLevel >= 3 ? new Color(1f, 0.85f, 0.22f) : new Color(0.55f, 0.90f, 1f);
                        VfxManager.Instance?.SpawnShockwaveRing(pos, burstCol, 0.4f, 3.2f, 0.30f);
                        VfxManager.Instance?.SpawnBurst(pos, burstCol, 14);
                        string label = keeper.StarLevel >= 3
                            ? $"★★★ {keeper.Config.DisplayName} 满星觉醒!"
                            : $"★★ {keeper.Config.DisplayName} 升星!";
                        FloatingTextManager.Instance?.SpawnText(pos + Vector3.up * 0.9f, label, burstCol, isBig: true);
                    }
                    AudioManager.Instance?.Play(SfxKind.ChestOpen, 0.55f);
                    mergedAny = true;
                }
            }
            return mergedAny;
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
                int mult = _companions[i].StarLevel >= 3 ? 3 : (_companions[i].StarLevel == 2 ? 2 : 1);
                if (_companions[i].Config.Id == "comp_tv") gold += 8 * mult;
                else if (_companions[i].Config.Id == "comp_cat") gold += 12 * mult;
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
                comp.ViewObject.transform.localScale = Vector3.one * comp.EffectiveScale;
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
                if (comp == null || comp.ViewObject == null) continue;
                if (comp.FrenzyTimer > 0f)
                {
                    comp.FrenzyTimer = Mathf.Max(0f, comp.FrenzyTimer - dt);
                    if (comp.Renderer != null)
                    {
                        float p = 0.35f + 0.35f * Mathf.Sin(Time.unscaledTime * 18f + comp.NoiseSeed);
                        comp.Renderer.color = Color.Lerp(Color.white, new Color(1f, 0.42f, 0.22f, 1f), p);
                    }
                    if (comp.FrenzyTimer <= 0f && comp.BumpActiveTimer <= 0f)
                    {
                        comp.ViewObject.transform.localScale = Vector3.one * comp.EffectiveScale;
                        comp.ViewObject.transform.localRotation = Quaternion.identity;
                    }
                }
                else if (comp.Renderer != null && comp.Renderer.color != Color.white)
                {
                    comp.Renderer.color = Color.white;
                }

                TickCompanionBoundModules(comp, dt);

                // 1. Movement & Attack: launched pinball physics vs stationary spin Frenzy vs autonomous AI
                if (comp.BumpActiveTimer > 0f)
                {
                    TickLaunchedCompanion(comp, dt);
                }
                else if (comp.FrenzyTimer > 0f)
                {
                    TickStationaryFrenzy(comp, dt);
                }
                else
                {
                    TickAutonomousMovement(comp, range, dt);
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
            }

            // Also knock back & damage close enemies hit by the J melee swing
            if (_enemyManager == null) return;
            var enemies = _enemyManager.ActiveEnemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyAgent enemy = enemies[i];
                if (enemy.IsDead || enemy.IsFriendlyKind) continue;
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
                    if (enemy.Daze.HasDazeBar) _enemyManager.ApplyDaze(enemy, 28f);
                    Vector3 knockDir = toEnemy.sqrMagnitude > 0.01f ? toEnemy.normalized : (hasInputDir ? (Vector3)pushDir : Vector3.right);
                    enemy.ApplyKnockback(knockDir * 7.5f, massIgnore: 0.20f, stackCap: 12f);
                    FloatingTextManager.Instance?.SpawnText(
                        enemy.transform.position,
                        res.IsCrit ? $"{res.FinalDamage}!" : res.FinalDamage.ToString(),
                        res.IsCrit ? new Color(1f, 0.85f, 0.2f) : Color.white,
                        isBig: res.IsCrit);
                }
            }
        }

        private void TickStationaryFrenzy(CompanionInstance comp, float dt)
        {
            if (comp == null || comp.ViewObject == null || _player == null) return;
            Vector3 pos = comp.ViewObject.transform.position;
            comp.ViewObject.transform.localScale = Vector3.Lerp(comp.ViewObject.transform.localScale, Vector3.one * (comp.EffectiveScale * 1.22f), dt * 16f);
            // 1440 deg/s = 24 deg/frame at 60fps: crisp forward spin without stroboscopic aliasing
            const float spinDegPerSec = 1440f;
            comp.ViewObject.transform.Rotate(0f, 0f, spinDegPerSec * dt);
            comp.AnimPhase += dt;
            if (comp.AnimPhase >= 0.065f)
            {
                comp.AnimPhase = 0f;
                VfxManager.Instance?.SpawnDodgeAfterimage(
                    comp.Renderer != null ? comp.Renderer.sprite : null,
                    pos,
                    comp.ViewObject.transform.localScale,
                    comp.Renderer != null && comp.Renderer.flipX,
                    new Color(1f, 0.56f, 0.20f, 0.58f),
                    0.14f);
            }
            ExecuteSpinLaunchEffect(comp, pos, dt, stationaryFrenzy: true);
        }

        private void TickLaunchedCompanion(CompanionInstance comp, float dt)
        {
            if (comp == null || comp.ViewObject == null || _player == null) return;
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
            comp.ViewObject.transform.localScale = Vector3.Lerp(comp.ViewObject.transform.localScale, Vector3.one * comp.EffectiveScale, dt * 8f);
            float spinDegPerSec = comp.Config.LaunchEffect == LaunchEffectType.ArcaneNova ? 1080f : 900f;
            comp.ViewObject.transform.Rotate(0f, 0f, spinDegPerSec * dt);

            if (comp.BumpActiveTimer <= 0f)
            {
                comp.BumpActiveTimer = 0f;
                comp.Velocity = Vector3.zero;
                comp.ChainOverdriveMultiplier = 1f;
                Vector2 nearPlayer = (Vector2)_player.transform.position + UnityEngine.Random.insideUnitCircle * 3.5f;
                comp.WorldWanderTarget = ArenaBounds.ClampPlayable(new Vector3(nearPlayer.x, nearPlayer.y, 0f));
                comp.WanderTimer = 1.2f;
                comp.OutOfRangeTimer = (pos - _player.transform.position).sqrMagnitude > (6.8f * 6.8f) ? 0.6f : 0f;
                comp.ViewObject.transform.localScale = Vector3.one * comp.EffectiveScale;
                comp.ViewObject.transform.localRotation = Quaternion.identity;
                return;
            }

            if (ExecuteSpinLaunchEffect(comp, pos, dt, stationaryFrenzy: false))
            {
                return;
            }

            // StandardBump (or ArcaneNova body collision): hit enemies along path
            if (_enemyManager == null) return;
            var enemies = _enemyManager.ActiveEnemies;
            for (int eIdx = 0; eIdx < enemies.Count; eIdx++)
            {
                EnemyAgent enemy = enemies[eIdx];
                if (enemy.IsDead || enemy.IsFriendlyKind || !comp.BumpHitEnemies.Add(enemy.GetInstanceID())) continue;

                float hitR = enemy.Radius + 0.55f;
                if ((enemy.transform.position - pos).sqrMagnitude <= hitR * hitR)
                {
                    float frenzyMul = comp.FrenzyTimer > 0f ? 1.35f : 1f;
                    float baseBump = Mathf.Max(10f, comp.Config.BaseDamage * comp.StarDamageMultiplier + _player.Stats.Get(StatType.BrigadeMeleeDmg));
                    float raw = baseBump * comp.ChainOverdriveMultiplier * frenzyMul * (1f + _player.Stats.Get(StatType.DamagePct));
                    var res = DamageCalculator.Resolve(new DamageRequest(
                        rawDamage: raw,
                        critRate: _player.Stats.Get(StatType.CritRate),
                        critDamage: _player.Stats.Get(StatType.CritDamage)));

                    if (!res.WasIgnored)
                    {
                        enemy.TakeDamage(res.FinalDamage, pos);
                        if (!enemy.IsDead)
                        {
                            float buildup = 28f * _player.AnomalyBuildupMultiplier;
                            enemy.ApplyElementalBuildup(comp.Config.Element, buildup, _player.Stats.GetByKey("anomaly_mastery"));
                        }
                        if (enemy.Daze.HasDazeBar) _enemyManager.ApplyDaze(enemy, 32f * (1f + _player.Stats.GetByKey("daze_efficiency")));
                        Vector3 hitDir = (enemy.transform.position - pos).sqrMagnitude > 0.001f ? (enemy.transform.position - pos).normalized : comp.Velocity.normalized;
                        enemy.ApplyKnockback(hitDir * (11.5f * comp.ChainOverdriveMultiplier), massIgnore: 0.35f, stackCap: 16f);
                        if (!enemy.IsDead && comp.Config.LaunchEffect == LaunchEffectType.StandardBump)
                        {
                            // Bounce cleanly off surviving enemies instead of passing through
                            Vector3 hitNorm = (pos - enemy.transform.position).sqrMagnitude > 0.0001f
                                ? (pos - enemy.transform.position).normalized
                                : -comp.Velocity.normalized;
                            pos = ArenaBounds.ClampPlayable(enemy.transform.position + hitNorm * (hitR + 0.08f));
                            comp.ViewObject.transform.position = pos;
                            comp.Velocity = Vector3.Reflect(comp.Velocity, hitNorm) * 0.78f;
                        }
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

        private bool ExecuteSpinLaunchEffect(CompanionInstance comp, Vector3 pos, float dt, bool stationaryFrenzy)
        {
            bool launchHandledByModule = false;
            float launchBonus = comp.Config.IsRanged ? _player.Stats.Get(StatType.BrigadeRangedDmg) : _player.Stats.Get(StatType.BrigadeMeleeDmg);
            float frenzyMul = comp.FrenzyTimer > 0f ? 1.25f : 1f;
            float launchRawDmg = (comp.Config.BaseDamage * comp.StarDamageMultiplier + launchBonus) * frenzyMul * (1f + _player.Stats.Get(StatType.DamagePct));
            float moduleDt = stationaryFrenzy ? dt * 1.35f : dt;
            for (int i = 0; i < comp.BoundModules.Count; i++)
            {
                var ctx = comp.BoundModules[i].Context;
                ctx.DeltaTime = moduleDt;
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
                return stationaryFrenzy || comp.Config.LaunchEffect == LaunchEffectType.WhirlwindSlash;
            }

            if (comp.Config.LaunchEffect == LaunchEffectType.WhirlwindSlash)
            {
                float interval = stationaryFrenzy ? 0.025f : 0.060f;
                float slashStep = stationaryFrenzy ? 22f : 54f;
                float slashDmgScale = stationaryFrenzy ? 0.22f : 0.35f;
                comp.LaunchEffectTimer -= dt;
                while (comp.LaunchEffectTimer <= 0f)
                {
                    comp.LaunchEffectTimer += interval;
                    SpawnSlashVfx(pos, comp.LaunchAngleDeg);
                    PerformWhirlwindSlash(pos, comp.Config.BaseDamage * slashDmgScale * comp.StarDamageMultiplier, comp.Config.Id == "comp_penguin", comp.Config.Id == "comp_bull" ? 1.05f : 0.45f, comp.Config.Element, comp.StarLevel >= 2 ? 2.65f : 2.1f);
                    if (stationaryFrenzy)
                    {
                        FireSpinningOrb(pos, comp.LaunchAngleDeg, comp.Config.BaseDamage * 0.24f * comp.StarDamageMultiplier,
                            appliesSlow: comp.Config.Id == "comp_penguin",
                            pierce: comp.StarLevel >= 2 ? 2 : 1,
                            speed: 11.0f,
                            element: comp.Config.Element,
                            lifetime: 1.25f);
                    }
                    comp.LaunchAngleDeg += slashStep;
                }
                return true;
            }

            if (comp.Config.LaunchEffect == LaunchEffectType.ArcaneNova)
            {
                float interval = stationaryFrenzy ? 0.014f : 0.015f;
                float angleStep = stationaryFrenzy ? 15.0f : 16.2f;
                float orbLifetime = stationaryFrenzy ? 1.55f : 2.5f;
                comp.LaunchEffectTimer -= dt;
                while (comp.LaunchEffectTimer <= 0f)
                {
                    comp.LaunchEffectTimer += interval;
                    float orbDmg = comp.Config.BaseDamage * 0.26f * comp.StarDamageMultiplier;
                    int orbPierce = (comp.Config.Id == "bm_abyss_eye" ? 3 : 1) + (comp.StarLevel >= 3 ? 1 : 0);
                    FireSpinningOrb(pos, comp.LaunchAngleDeg, orbDmg,
                        appliesSlow: comp.Config.Id == "comp_snowman",
                        pierce: orbPierce,
                        speed: 11.8f,
                        element: comp.Config.Element,
                        lifetime: orbLifetime);
                    if (comp.StarLevel >= 2)
                    {
                        FireSpinningOrb(pos, comp.LaunchAngleDeg + 180f, orbDmg,
                            appliesSlow: comp.Config.Id == "comp_snowman",
                            pierce: orbPierce,
                            speed: 11.8f,
                            element: comp.Config.Element,
                            lifetime: orbLifetime);
                    }
                    comp.LaunchAngleDeg += angleStep;
                }
                return stationaryFrenzy;
            }

            if (stationaryFrenzy)
            {
                comp.LaunchEffectTimer -= dt;
                while (comp.LaunchEffectTimer <= 0f)
                {
                    comp.LaunchEffectTimer += 0.018f;
                    FireSpinningOrb(pos, comp.LaunchAngleDeg, comp.Config.BaseDamage * 0.26f * comp.StarDamageMultiplier,
                        appliesSlow: false,
                        pierce: comp.StarLevel >= 2 ? 2 : 1,
                        speed: 11.0f,
                        element: comp.Config.Element,
                        lifetime: 1.55f);
                    comp.LaunchAngleDeg += 18.0f;
                }
                return true;
            }

            return false;
        }

        private void PerformWhirlwindSlash(Vector3 center, float baseDmg, bool appliesSlow = false, float knockback = 0.45f, ElementType element = ElementType.Physical, float slashRadius = 2.1f)
        {
            if (_enemyManager == null) return;
            float slashRadiusSq = slashRadius * slashRadius;
            var enemies = _enemyManager.ActiveEnemies;

            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyAgent enemy = enemies[i];
                if (enemy.IsDead || enemy.IsFriendlyKind) continue;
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
                    if (!enemy.IsDead) enemy.ApplyElementalBuildup(element, 24f * _player.AnomalyBuildupMultiplier, _player.Stats.GetByKey("anomaly_mastery"));
                    if (enemy.Daze.HasDazeBar) _enemyManager.ApplyDaze(enemy, 22f * (1f + _player.Stats.GetByKey("daze_efficiency")));
                    if (appliesSlow) enemy.ApplySlow(2.0f);
                    if (toEnemy.sqrMagnitude > 0.01f) enemy.ApplyKnockback(toEnemy.normalized * (knockback * 2.8f), massIgnore: 0f, stackCap: 8.5f);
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

        private void FireSpinningOrb(Vector3 origin, float angleDeg, float baseDmg, bool appliesSlow = false, int pierce = 1, float speed = 10.0f, ElementType element = ElementType.Ether, float lifetime = 2.5f)
        {
            if (_projectileManager == null) return;
            float dmg = (baseDmg + _player.Stats.Get(StatType.BrigadeRangedDmg)) * (1f + _player.Stats.Get(StatType.DamagePct));
            float critRate = _player.Stats.Get(StatType.CritRate);
            float critDmg = _player.Stats.Get(StatType.CritDamage);

            float rad = angleDeg * Mathf.Deg2Rad;
            _projectileManager.SpawnProjectile(origin, new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)), dmg, critRate, critDmg, pierce, appliesSlow, speed: speed, element: element, anomalyBuildup: 16f * _player.AnomalyBuildupMultiplier, anomalyProficiency: _player.Stats.GetByKey("anomaly_mastery"), lifetime: lifetime);
        }

        private void TickAutonomousMovement(CompanionInstance comp, float range, float dt)
        {
            Vector3 current = comp.ViewObject.transform.position;
            Vector3 playerPos = _player.transform.position;
            Vector3 toPlayer = playerPos - current;
            float distFromPlayer = toPlayer.magnitude;

            // 1. Soft leash: if outside player's view/range for > 0.9s, briskly return to a randomized pocket near player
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
                if (comp.IsReturning && distFromPlayer <= 3.6f)
                {
                    comp.IsReturning = false;
                }
            }

            if (comp.IsReturning)
            {
                Vector2 offset = new Vector2(Mathf.Cos(comp.OrbitAngle), Mathf.Sin(comp.OrbitAngle)) * 2.2f;
                Vector3 returnSpot = playerPos + (Vector3)offset;
                Vector3 toReturn = returnSpot - current;
                Vector3 dirBack = toReturn.sqrMagnitude > 0.01f ? toReturn.normalized : Vector3.zero;
                comp.SmoothVelocity = Vector3.Lerp(comp.SmoothVelocity, dirBack * 10.5f, 1f - Mathf.Exp(-8f * dt));
                current += comp.SmoothVelocity * dt;
                comp.ViewObject.transform.position = ArenaBounds.ClampPlayable(current);
                UpdateCompanionWalkVisuals(comp, dt, isMoving: true);
                return;
            }

            // 2. Occasional playful idle pause & wiggle
            if (comp.PauseTimer > 0f)
            {
                comp.PauseTimer -= dt;
                comp.SmoothVelocity = Vector3.Lerp(comp.SmoothVelocity, Vector3.zero, 1f - Mathf.Exp(-10f * dt));
                current += comp.SmoothVelocity * dt;
                comp.ViewObject.transform.position = ArenaBounds.ClampPlayable(current);
                UpdateCompanionWalkVisuals(comp, dt, isMoving: false);
                return;
            }

            // 3. Re-roll randomized wander destination & personality cadence
            comp.WanderTimer -= dt;
            if (comp.WanderTimer <= 0f || (comp.WorldWanderTarget - current).sqrMagnitude < 0.30f)
            {
                float basePause = comp.WanderStyle == CompanionWanderStyle.LootScavenger ? 0.45f : 0.22f;
                bool shouldPause = UnityEngine.Random.value < Mathf.Clamp01(basePause + comp.PersonalityProfile.PauseChanceBonus);
                if (shouldPause)
                {
                    comp.PauseTimer = comp.Personality == UnitPersonality.Slacker
                        ? UnityEngine.Random.Range(0.55f, 1.15f)
                        : UnityEngine.Random.Range(0.28f, 0.72f);
                }

                if (UnityEngine.Random.value < 0.40f)
                {
                    comp.StrafeSign = -comp.StrafeSign;
                }
                comp.OrbitRadius = Mathf.Clamp(comp.OrbitRadius + UnityEngine.Random.Range(-0.9f, 0.9f), 1.8f, 5.4f);

                comp.WanderTimer = comp.WanderStyle == CompanionWanderStyle.ErraticFlutter
                    ? UnityEngine.Random.Range(0.75f, 1.65f)
                    : UnityEngine.Random.Range(1.30f, 2.85f);

                float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float rad = UnityEngine.Random.Range(1.4f, 6.0f);
                Vector2 randomSpot = (Vector2)playerPos + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * rad;
                comp.WorldWanderTarget = ArenaBounds.ClampPlayable(new Vector3(randomSpot.x, randomSpot.y, 0f));
            }

            Vector3 desiredDir = (comp.WorldWanderTarget - current).sqrMagnitude > 0.02f
                ? (comp.WorldWanderTarget - current).normalized
                : Vector3.zero;
            float moveSpeed = 2.6f;

            // Add organic sinusoidal curve drift scaled by individual personality
            if (desiredDir.sqrMagnitude > 0.01f)
            {
                Vector3 perp = new Vector3(-desiredDir.y, desiredDir.x, 0f);
                float drift = Mathf.Sin(Time.time * 2.4f + comp.NoiseSeed) * 0.48f * comp.PersonalityProfile.CurveDriftMultiplier;
                desiredDir = (desiredDir + perp * drift).normalized;
            }

            // 4. Personality-driven combat / patrol behavior
            EnemyAgent nearest = (_enemyManager != null && comp.Config.BaseCooldown < 50f)
                ? _enemyManager.FindNearestEnemy(current, range * 1.45f)
                : null;

            if (comp.WanderStyle == CompanionWanderStyle.OrbitBodyguard)
            {
                comp.OrbitAngle += comp.StrafeSign * dt * (1.35f + 0.45f * Mathf.Sin(Time.time + comp.NoiseSeed));
                Vector3 orbitTarget = playerPos + new Vector3(Mathf.Cos(comp.OrbitAngle), Mathf.Sin(comp.OrbitAngle) * 0.78f, 0f) * comp.OrbitRadius;
                if (nearest != null && (nearest.transform.position - current).sqrMagnitude < 9f)
                {
                    orbitTarget = Vector3.Lerp(orbitTarget, nearest.transform.position, 0.40f);
                }
                Vector3 toOrbit = orbitTarget - current;
                desiredDir = toOrbit.sqrMagnitude > 0.04f ? toOrbit.normalized : Vector3.zero;
                moveSpeed = 3.8f;
            }
            else if (comp.WanderStyle == CompanionWanderStyle.LootScavenger)
            {
                EnemyAgent threat = _enemyManager != null ? _enemyManager.FindNearestEnemy(current, 2.4f) : null;
                if (threat != null)
                {
                    Vector3 away = current - threat.transform.position;
                    if (away.sqrMagnitude > 0.01f)
                    {
                        desiredDir = (away.normalized * 0.7f + desiredDir * 0.3f).normalized;
                        moveSpeed = 3.9f;
                    }
                }
                else
                {
                    moveSpeed = 2.7f + 0.6f * Mathf.Sin(Time.time * 1.9f + comp.NoiseSeed);
                }
            }
            else if (nearest != null)
            {
                Vector3 toEnemy = nearest.transform.position - current;
                float dist = toEnemy.magnitude;
                Vector3 enemyDir = dist > 0.05f ? toEnemy / dist : Vector3.right;
                Vector3 tangent = new Vector3(-enemyDir.y, enemyDir.x, 0f) * comp.StrafeSign;

                if (!comp.Config.IsRanged || comp.WanderStyle == CompanionWanderStyle.MeleeCharger)
                {
                    // Flank curve approach + random periodic dash burst
                    comp.DashBurstTimer -= dt;
                    if (comp.DashBurstTimer < -1.8f && dist > 1.8f && dist < 5.5f)
                    {
                        comp.DashBurstTimer = 0.28f;
                    }
                    float flankWeight = dist > 1.8f ? 0.36f : 0.10f;
                    desiredDir = (enemyDir + tangent * flankWeight).normalized;
                    moveSpeed = comp.DashBurstTimer > 0f ? 6.8f : 4.5f;

                    if (comp.Config.Id == "bm_assassin" && dist > 2.2f && dist < 6.5f)
                    {
                        comp.SpecialTimer -= dt;
                        if (comp.SpecialTimer <= 0f)
                        {
                            comp.SpecialTimer = 3.2f;
                            VfxManager.Instance?.SpawnBurst(current, new Color(0.55f, 0.22f, 0.85f), 5);
                            current = nearest.transform.position - enemyDir * 1.1f + tangent * 0.45f;
                            VfxManager.Instance?.SpawnBurst(current, new Color(0.55f, 0.22f, 0.85f), 5);
                        }
                    }
                }
                else if (comp.WanderStyle == CompanionWanderStyle.ErraticFlutter)
                {
                    // Dual-wave erratic zig-zag strafing around target
                    float radial = dist < 2.8f ? -0.65f : (dist > 5.8f ? 0.65f : 0.1f);
                    float zig = Mathf.Sin(Time.time * 5.2f + comp.NoiseSeed);
                    desiredDir = (enemyDir * radial + tangent * (0.85f + 0.35f * zig)).normalized;
                    moveSpeed = 4.2f;
                }
                else
                {
                    // RangedOrbiter: lively strafing circle while maintaining mid-range kite distance
                    float radial = dist < 3.0f ? -0.8f : (dist > 6.2f ? 0.8f : Mathf.Sin(Time.time * 1.7f + comp.NoiseSeed) * 0.22f);
                    desiredDir = (enemyDir * radial + tangent * 0.72f).normalized;
                    moveSpeed = 3.5f;
                }
            }

            // 5. Boids companion-to-companion separation so companions never overlap into a clump
            Vector3 separation = Vector3.zero;
            for (int i = 0; i < _companions.Count; i++)
            {
                var other = _companions[i];
                if (other == comp || other.ViewObject == null) continue;
                Vector3 diff = current - other.ViewObject.transform.position;
                float dSq = diff.sqrMagnitude;
                if (dSq > 0.0001f && dSq < 0.90f)
                {
                    float d = Mathf.Sqrt(dSq);
                    separation += (diff / d) * (1.0f - d / 0.95f);
                }
            }

            // Timid/cautious individuals step back slightly earlier when threats close in
            if (comp.PersonalityProfile.RetreatBias > 0.2f && nearest != null)
            {
                Vector3 fromThreat = current - nearest.transform.position;
                float threatDist = fromThreat.magnitude;
                if (threatDist > 0.05f && threatDist < 2.6f)
                {
                    desiredDir = (desiredDir * 0.35f + (fromThreat / threatDist) * (0.65f + comp.PersonalityProfile.RetreatBias * 0.5f)).normalized;
                    moveSpeed *= 1.12f;
                }
            }

            moveSpeed *= comp.PersonalityProfile.SpeedMultiplier * (comp.FrenzyTimer > 0f ? 1.45f : 1f);
            Vector3 targetVel = desiredDir * moveSpeed + separation * 2.8f;
            comp.SmoothVelocity = Vector3.Lerp(comp.SmoothVelocity, targetVel, 1f - Mathf.Exp(-7.5f * dt));
            current += comp.SmoothVelocity * dt;
            comp.ViewObject.transform.position = ArenaBounds.ClampPlayable(current);
            UpdateCompanionWalkVisuals(comp, dt, comp.SmoothVelocity.sqrMagnitude > 0.25f);
        }

        private static void UpdateCompanionWalkVisuals(CompanionInstance comp, float dt, bool isMoving)
        {
            if (comp.ViewObject == null) return;
            comp.AnimPhase += dt * (isMoving ? 10.5f : 3.2f) * comp.PersonalityProfile.SpeedMultiplier;
            float bounce = Mathf.Sin(comp.AnimPhase) * (isMoving ? 0.065f : 0.025f);
            float scale = comp.EffectiveScale;
            comp.ViewObject.transform.localScale = new Vector3((1f - bounce * 0.7f) * scale, (1f + bounce) * scale, 1f);

            if (comp.Renderer != null && Mathf.Abs(comp.SmoothVelocity.x) > 0.25f)
            {
                comp.Renderer.flipX = comp.SmoothVelocity.x < 0f;
            }
        }

        private void TickAutonomousAttack(CompanionInstance comp, float range, float brigadeAspd, float dt)
        {
            if (comp.Config.BaseDamage <= 0f || comp.Config.BaseCooldown >= 50f || _enemyManager == null) return;

            comp.CooldownTimer -= dt;
            if (comp.CooldownTimer > 0f) return;

            float cooldownFactor = comp.PersonalityProfile.CooldownMultiplier;
            float damageFactor = comp.PersonalityProfile.DamageMultiplier * comp.StarDamageMultiplier * (comp.FrenzyTimer > 0f ? 1.35f : 1f);
            float buildup = 20f * _player.AnomalyBuildupMultiplier * (comp.StarLevel >= 2 ? 1.25f : 1f);
            float prof = _player.Stats.GetByKey("anomaly_mastery");

            if (comp.BoundModules.Count > 0)
            {
                EnemyAgent modTarget = _enemyManager.FindNearestEnemy(comp.ViewObject.transform.position, comp.Config.IsRanged ? range : 1.8f);
                if (modTarget != null)
                {
                    float bonus = comp.Config.IsRanged ? _player.Stats.Get(StatType.BrigadeRangedDmg) : _player.Stats.Get(StatType.BrigadeMeleeDmg);
                    float raw = (comp.Config.BaseDamage + bonus) * (1f + _player.Stats.Get(StatType.DamagePct)) * damageFactor;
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
                        comp.CooldownTimer = DamageCalculator.CalculateCooldown(comp.Config.BaseCooldown * cooldownFactor, brigadeAspd);
                        return;
                    }
                }
            }

            if (comp.Config.IsRanged)
            {
                if (_projectileManager == null) return;
                EnemyAgent target = _enemyManager.FindNearestEnemy(comp.ViewObject.transform.position, range);
                if (target == null) return;

                comp.CooldownTimer = DamageCalculator.CalculateCooldown(comp.Config.BaseCooldown * cooldownFactor, brigadeAspd);
                float dmg = (comp.Config.BaseDamage + _player.Stats.Get(StatType.BrigadeRangedDmg)) * (1f + _player.Stats.Get(StatType.DamagePct)) * damageFactor;
                Vector2 dir = ((Vector2)(target.transform.position - comp.ViewObject.transform.position)).normalized;

                bool slow = comp.Config.Id == "comp_snowman";
                int pierce = comp.Config.Id == "bm_abyss_eye" ? 3 : 1;

                if (comp.Config.Id == "comp_shaman")
                {
                    // Signature trait: Shaman fires 2 spread orbs (-10 deg, +10 deg)
                    Vector2 dirA = Quaternion.Euler(0f, 0f, -10f) * dir;
                    Vector2 dirB = Quaternion.Euler(0f, 0f, 10f) * dir;
                    _projectileManager.SpawnProjectile(comp.ViewObject.transform.position, dirA, dmg, _player.Stats.Get(StatType.CritRate), _player.Stats.Get(StatType.CritDamage), pierce, slow, element: comp.Config.Element, anomalyBuildup: buildup, anomalyProficiency: prof);
                    _projectileManager.SpawnProjectile(comp.ViewObject.transform.position, dirB, dmg, _player.Stats.Get(StatType.CritRate), _player.Stats.Get(StatType.CritDamage), pierce, slow, element: comp.Config.Element, anomalyBuildup: buildup, anomalyProficiency: prof);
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
                        slow,
                        element: comp.Config.Element,
                        anomalyBuildup: buildup,
                        anomalyProficiency: prof);
                }
            }
            else
            {
                // Melee autonomous strike against closest enemy within 1.55 units
                EnemyAgent target = _enemyManager.FindNearestEnemy(comp.ViewObject.transform.position, 1.55f);
                if (target == null) return;

                comp.CooldownTimer = DamageCalculator.CalculateCooldown(comp.Config.BaseCooldown * cooldownFactor, brigadeAspd);
                float dmg = (comp.Config.BaseDamage + _player.Stats.Get(StatType.BrigadeMeleeDmg)) * (1f + _player.Stats.Get(StatType.DamagePct)) * damageFactor;
                var res = DamageCalculator.Resolve(new DamageRequest(
                    rawDamage: dmg,
                    critRate: _player.Stats.Get(StatType.CritRate),
                    critDamage: _player.Stats.Get(StatType.CritDamage)));

                if (!res.WasIgnored)
                {
                    target.TakeDamage(res.FinalDamage, comp.ViewObject.transform.position);
                    if (!target.IsDead) target.ApplyElementalBuildup(comp.Config.Element, buildup * 1.3f, prof);
                    if (target.Daze.HasDazeBar) _enemyManager.ApplyDaze(target, 14f * (1f + _player.Stats.GetByKey("daze_efficiency")));
                    if (comp.Config.Id == "comp_penguin") target.ApplySlow(2.0f);
                    float force = comp.Config.Id == "comp_bull" ? 6.8f : 3.2f;
                    Vector3 pushDir = (target.transform.position - comp.ViewObject.transform.position).normalized;
                    target.ApplyKnockback(pushDir * force, massIgnore: comp.Config.Id == "comp_bull" ? 0.18f : 0f, stackCap: 11f);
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
            _player.ApplyLoneWolfModifiers(_player.Stats.GetInt(StatType.MaxCompanions), _companions.Count);
        }

        private void HandlePlayerParrySuccess(EnemyAgent parriedTarget)
        {
            TriggerAllCompanionsCheerFrenzy(0.95f);
        }

        public void TriggerAllCompanionsCheerFrenzy(float duration = 0.95f)
        {
            if (_companions.Count == 0) return;
            for (int i = 0; i < _companions.Count; i++)
            {
                var comp = _companions[i];
                if (comp == null || comp.ViewObject == null) continue;
                comp.FrenzyTimer = Mathf.Max(comp.FrenzyTimer, duration);
                comp.CooldownTimer = 0f;
                comp.LaunchEffectTimer = 0f;
                comp.LaunchAngleDeg = i * 45f;
                Vector3 pos = comp.ViewObject.transform.position;
                VfxManager.Instance?.SpawnBurst(pos, new Color(1f, 0.45f, 0.22f), 6);
                if (i < 3)
                {
                    FloatingTextManager.Instance?.SpawnText(pos + Vector3.up * 0.65f, "旋风狂暴!", new Color(1f, 0.56f, 0.22f), isBig: false);
                }
            }
        }

        public int CountUnchainedCompanions(ICollection<int> excludedChainIds)
        {
            int count = 0;
            for (int i = 0; i < _companions.Count; i++)
            {
                var c = _companions[i];
                if (c == null || c.ViewObject == null) continue;
                if (excludedChainIds != null && excludedChainIds.Contains(c.ChainId)) continue;
                count++;
            }
            return count;
        }

        public bool TryPickChainCandidate(Vector3 worldCursorPos, float pickRadius, ICollection<int> excludedChainIds, out int chainId, out Vector3 compWorldPos)
        {
            float bestDistSq = pickRadius * pickRadius;
            CompanionInstance best = null;
            for (int i = 0; i < _companions.Count; i++)
            {
                var c = _companions[i];
                if (c == null || c.ViewObject == null) continue;
                if (excludedChainIds != null && excludedChainIds.Contains(c.ChainId)) continue;
                float dSq = ((Vector2)(c.ViewObject.transform.position - worldCursorPos)).sqrMagnitude;
                if (dSq <= bestDistSq)
                {
                    bestDistSq = dSq;
                    best = c;
                }
            }

            if (best != null)
            {
                chainId = best.ChainId;
                compWorldPos = best.ViewObject.transform.position;
                return true;
            }
            chainId = 0;
            compWorldPos = Vector3.zero;
            return false;
        }

        public bool LaunchCompanionFromChain(int chainId, Vector3 heroImpactDir, int chainIndex)
        {
            CompanionInstance targetComp = null;
            for (int i = 0; i < _companions.Count; i++)
            {
                if (_companions[i] != null && _companions[i].ChainId == chainId)
                {
                    targetComp = _companions[i];
                    break;
                }
            }
            if (targetComp == null || targetComp.ViewObject == null) return false;

            Vector3 compPos = targetComp.ViewObject.transform.position;
            Vector3 launchDir = heroImpactDir.sqrMagnitude > 0.001f ? heroImpactDir.normalized : Vector3.right;

            // Gentle +/- 28 deg magnetic aim-assist toward nearest enemy so pinball kicks strike cleanly
            EnemyAgent nearestEnemy = _enemyManager != null ? _enemyManager.FindNearestEnemy(compPos, 10f) : null;
            if (nearestEnemy != null)
            {
                Vector3 toEnemy = nearestEnemy.transform.position - compPos;
                if (toEnemy.sqrMagnitude > 0.01f)
                {
                    Vector3 enemyDir = toEnemy.normalized;
                    float signedAngle = Vector2.SignedAngle(launchDir, enemyDir);
                    float clampedAngle = Mathf.Clamp(signedAngle, -28f, 28f);
                    launchDir = (Quaternion.Euler(0f, 0f, clampedAngle) * launchDir).normalized;
                }
            }

            targetComp.Velocity = launchDir * 29.5f;
            targetComp.BumpActiveTimer = 0.90f;
            targetComp.ChainOverdriveMultiplier = 1f + BulletTimeChainRules.GetChainDamageBonusPct(chainIndex);
            targetComp.LaunchEffectTimer = 0f;
            targetComp.LaunchAngleDeg = Mathf.Atan2(launchDir.y, launchDir.x) * Mathf.Rad2Deg;
            targetComp.BumpHitEnemies.Clear();
            targetComp.ViewObject.transform.localScale = new Vector3(1.50f, 1.50f, 1f) * targetComp.BaseScaleFactor;
            if (targetComp.Renderer != null && Mathf.Abs(launchDir.x) > 0.05f) targetComp.Renderer.flipX = launchDir.x < 0f;

            VfxManager.Instance?.SpawnDodgeAfterimage(
                targetComp.Renderer != null ? targetComp.Renderer.sprite : null,
                compPos,
                targetComp.ViewObject.transform.localScale,
                targetComp.Renderer != null && targetComp.Renderer.flipX,
                new Color(0.32f, 0.96f, 1f, 0.78f),
                0.24f);
            VfxManager.Instance?.SpawnBurst(compPos, new Color(0.35f, 0.96f, 1f), 10);
            FloatingTextManager.Instance?.SpawnText(compPos + Vector3.up * 0.70f, $"连携弹射 x{chainIndex}!", new Color(0.38f, 0.96f, 1f), isBig: true);
            return true;
        }

        public void ExecuteChainSkill(CompanionInstance comp, EnemyAgent target)
        {
            if (comp == null || comp.ViewObject == null || target == null || target.IsDead) return;

            Vector3 targetPos = target.transform.position;
            float statDmg = (_player != null ? (_player.Stats.Get(StatType.BrigadeMeleeDmg) + _player.Stats.Get(StatType.BrigadeRangedDmg)) * 0.5f : 0f);
            float raw = (comp.Config.BaseDamage * 3.8f + statDmg + 18f) * (1f + (_player != null ? _player.Stats.Get(StatType.DamagePct) : 0f));
            float critRate = _player != null ? Mathf.Max(0.45f, _player.Stats.Get(StatType.CritRate)) : 0.45f;
            float critDmg = _player != null ? _player.Stats.Get(StatType.CritDamage) : 2f;

            Vector3 dir = (targetPos - comp.ViewObject.transform.position).sqrMagnitude > 0.02f
                ? (targetPos - comp.ViewObject.transform.position).normalized
                : Vector3.right;
            string callout = "连携爆发!";

            switch (comp.Config.Id)
            {
                case "comp_primitive":
                    callout = "狂风居合!";
                    comp.ViewObject.transform.position = ArenaBounds.ClampPlayable(targetPos - dir * 0.9f);
                    for (int s = 0; s < 5; s++) SpawnSlashVfx(targetPos, s * 72f);
                    PerformWhirlwindSlash(targetPos, raw * 0.35f, false, 0.25f);
                    break;
                case "comp_bull":
                    callout = "泰山重撞!";
                    comp.ViewObject.transform.position = ArenaBounds.ClampPlayable(targetPos - dir * 1.4f);
                    comp.Velocity = dir * 28f;
                    comp.BumpActiveTimer = 0.55f;
                    comp.BumpHitEnemies.Clear();
                    comp.ViewObject.transform.localScale = Vector3.one * (1.8f * comp.BaseScaleFactor);
                    VfxManager.Instance?.SpawnBurst(targetPos, new Color(1f, 0.52f, 0.24f), 14);
                    break;
                case "comp_penguin":
                    callout = "绝对零度突刺!";
                    comp.ViewObject.transform.position = ArenaBounds.ClampPlayable(targetPos - dir * 1.0f);
                    PerformWhirlwindSlash(targetPos, raw * 0.38f, appliesSlow: true, 0.2f);
                    VfxManager.Instance?.SpawnBurst(targetPos, new Color(0.55f, 0.92f, 1f), 12);
                    break;
                case "comp_fox":
                    callout = "九尾灵能矩阵!";
                    if (_projectileManager != null)
                    {
                        for (int k = 0; k < 9; k++)
                        {
                            float a = k * 40f * Mathf.Deg2Rad;
                            Vector2 pDir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                            _projectileManager.SpawnProjectile(targetPos - (Vector3)(pDir * 0.4f), pDir, raw * 0.35f, critRate, critDmg, pierce: 2, speed: 12f);
                        }
                    }
                    break;
                case "bm_assassin":
                    callout = "影袭乱舞!";
                    comp.ViewObject.transform.position = ArenaBounds.ClampPlayable(targetPos + dir * 0.9f);
                    for (int s = 0; s < 6; s++) SpawnSlashVfx(targetPos, 30f + s * 60f);
                    VfxManager.Instance?.SpawnBurst(targetPos, new Color(0.72f, 0.34f, 0.98f), 14);
                    break;
                case "bm_abyss_eye":
                    callout = "终焉凝视!";
                    if (_projectileManager != null)
                    {
                        for (int k = -2; k <= 2; k++)
                        {
                            Vector2 laserDir = Quaternion.Euler(0f, 0f, k * 8f) * (Vector2)dir;
                            _projectileManager.SpawnProjectile(comp.ViewObject.transform.position, laserDir, raw * 0.40f, critRate, critDmg, pierce: 5, speed: 16f);
                        }
                    }
                    break;
                case "comp_tv":
                    callout = "超频高压脉冲!";
                    PerformWhirlwindSlash(targetPos, raw * 0.40f, false, 0.3f);
                    VfxManager.Instance?.SpawnBurst(targetPos, new Color(1f, 0.92f, 0.25f), 14);
                    break;
                case "comp_shaman":
                    callout = "焚天图腾阵!";
                    if (_projectileManager != null)
                    {
                        for (int k = 0; k < 6; k++)
                        {
                            float a = k * 60f * Mathf.Deg2Rad;
                            _projectileManager.SpawnProjectile(targetPos, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), raw * 0.36f, critRate, critDmg, pierce: 2, speed: 10.5f);
                        }
                    }
                    break;
                case "comp_cat":
                    callout = "天降横财!";
                    VfxManager.Instance?.SpawnBurst(targetPos, new Color(1f, 0.85f, 0.22f), 16);
                    if (_dropManager != null)
                    {
                        _dropManager.SpawnCoin(targetPos, 3);
                        if (UnityEngine.Random.value < 0.20f) _dropManager.SpawnDiamond(targetPos + Vector3.up * 0.3f, 1);
                    }
                    break;
                default:
                    PerformWhirlwindSlash(targetPos, raw * 0.42f, false, 0.35f);
                    VfxManager.Instance?.SpawnBurst(targetPos, comp.Config.ThemeColor, 12);
                    break;
            }

            Vector3 originPos = comp.ViewObject.transform.position;
            VfxManager.Instance?.SpawnDodgeAfterimage(
                comp.Renderer != null ? comp.Renderer.sprite : null,
                originPos,
                comp.ViewObject.transform.localScale,
                comp.Renderer != null && comp.Renderer.flipX,
                new Color(comp.Config.ThemeColor.r, comp.Config.ThemeColor.g, comp.Config.ThemeColor.b, 0.72f),
                0.30f);

            var camFollow = Camera.main != null ? Camera.main.GetComponent<CameraFollow2D>() : null;
            camFollow?.TriggerFocusCloseUp(targetPos, -1.45f, 0.56f);
            camFollow?.TriggerDirectionKick(dir, 0.40f);
            camFollow?.TriggerShake(0.10f, 0.10f);

            var res = DamageCalculator.Resolve(new DamageRequest(raw, critRate, critDmg));
            if (!res.WasIgnored)
            {
                target.TakeDamage(res.FinalDamage, comp.ViewObject.transform.position);
                target.ApplyKnockback(dir * 16f, massIgnore: 0.45f, stackCap: 20f);
                VfxManager.Instance?.SpawnChainSlashExplosion(targetPos, comp.Config.ThemeColor, new Color(1f, 0.92f, 0.42f));
                FloatingTextManager.Instance?.SpawnText(targetPos + Vector3.up * 0.95f, $"{callout} {res.FinalDamage}!", comp.Config.ThemeColor, isBig: true);
            }
            AudioManager.Instance?.Play(SfxKind.ChainFinisher, 0.68f);
        }
    }
}
