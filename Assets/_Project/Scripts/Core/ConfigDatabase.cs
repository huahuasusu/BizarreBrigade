using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BizarreBrigade.Core
{
    /// <summary>
    /// Authentic ZZZ five-element attribute system for V2.0 companions and anomalies.
    /// </summary>
    public enum ElementType
    {
        Physical,
        Fire,
        Ice,
        Electric,
        Ether
    }

    public enum EnemyArchetype
    {
        Slime,
        Charger,
        Shooter,
        Bomber,
        ShieldElite,
        Boss
    }

    [Serializable]
    public sealed class ModuleParamDto
    {
        public string key;
        public float value;
        public string textValue;
    }

    [Serializable]
    public sealed class AbilityModuleConfigDto
    {
        public string moduleId;
        public ModuleParamDto[] parameters;

        public float GetFloat(string key, float fallback = 0f)
        {
            if (parameters == null) return fallback;
            for (int i = 0; i < parameters.Length; i++)
            {
                if (string.Equals(parameters[i].key, key, StringComparison.OrdinalIgnoreCase))
                    return parameters[i].value;
            }
            return fallback;
        }

        public int GetInt(string key, int fallback = 0) => Mathf.RoundToInt(GetFloat(key, fallback));

        public string GetString(string key, string fallback = "")
        {
            if (parameters == null) return fallback;
            for (int i = 0; i < parameters.Length; i++)
            {
                if (string.Equals(parameters[i].key, key, StringComparison.OrdinalIgnoreCase))
                    return string.IsNullOrEmpty(parameters[i].textValue) ? fallback : parameters[i].textValue;
            }
            return fallback;
        }
    }

    [Serializable]
    public sealed class CurrencyConfigDto
    {
        public string id;
        public string displayName;
        public string colorHex;
        public bool showInHud;
        public bool isSacrifice;
    }

    [Serializable]
    public sealed class CurrencyConfigTable
    {
        public CurrencyConfigDto[] currencies;
    }

    [Serializable]
    public sealed class StatConfigDto
    {
        public string id;
        public string displayName;
        public float baseValue;
        public float minValue;
        public float maxValue;
        public bool isPercent;
        public bool showInPanel;
    }

    [Serializable]
    public sealed class StatConfigTable
    {
        public StatConfigDto[] stats;
    }

    [Serializable]
    public sealed class CharacterConfigDto
    {
        public string id;
        public string displayName;
        public string subtitle;
        public string spriteKind;
        public string colorHex;
        public bool disableAutoAttack;
        public bool shareStatsToCompanions;
        public float shareRatio;
        public string starterCompanionId;
        public ItemModifierDto[] lockedStats;
        public ItemModifierDto[] modifiers;
        public AbilityModuleConfigDto[] modules;
    }

    [Serializable]
    public sealed class CharacterConfigTable
    {
        public CharacterConfigDto[] characters;
    }

    [Serializable]
    public sealed class CompanionConfigDto
    {
        public string id;
        public string displayName;
        public string description;
        public int basePrice;
        public string colorHex;
        public string[] tags;
        public string element;
        public float baseDamage;
        public float baseCooldown;
        public bool isRanged;
        public string launchEffect;
        public string spriteKind;
        public string currency;
        public string currencyId;
        public bool isBlackMarket;
        public AbilityModuleConfigDto[] modules;

        public string EffectiveCurrencyId => !string.IsNullOrWhiteSpace(currencyId)
            ? currencyId.Trim().ToLowerInvariant()
            : (Enum.TryParse<CurrencyType>(currency, out var ct) ? ShopLogic.ToCurrencyId(ct) : "gold");
    }

    [Serializable]
    public sealed class CompanionConfigTable
    {
        public CompanionConfigDto[] companions;
    }

    [Serializable]
    public sealed class ItemModifierDto
    {
        public string stat;
        public string type;
        public float value;
    }

    [Serializable]
    public sealed class ItemConfigDto
    {
        public string id;
        public string displayName;
        public string description;
        public int basePrice;
        public string colorHex;
        public string spriteKind;
        public string currency;
        public string currencyId;
        public bool isBlackMarket;
        public ItemModifierDto[] modifiers;

        public string EffectiveCurrencyId => !string.IsNullOrWhiteSpace(currencyId)
            ? currencyId.Trim().ToLowerInvariant()
            : (Enum.TryParse<CurrencyType>(currency, out var ct) ? ShopLogic.ToCurrencyId(ct) : "gold");
    }

    [Serializable]
    public sealed class ItemConfigTable
    {
        public ItemConfigDto[] items;
    }

    [Serializable]
    public sealed class EnemyConfigDto
    {
        public string id;
        public string displayName;
        public string archetype;
        public string spriteKind;
        public float hpBase;
        public float hpPerWave;
        public float hpPerWaveSq;
        public float speedBase;
        public float speedPerWave;
        public float contactDamageBase;
        public float contactDamagePerWave;
        public float radius;
        public float scale;
        public float maxDaze;
        public int minWave;
        public int spawnWeight;
        public int rewardScore;
        public int bountyDiamonds;
        public float attackCooldown;
        public float projectileSpeed;
        public float frontDamageReduction;

        public int EvaluateHP(int wave) => Mathf.Max(1, Mathf.RoundToInt(hpBase + wave * hpPerWave + wave * wave * hpPerWaveSq));
        public float EvaluateSpeed(int wave) => Mathf.Max(0.5f, speedBase + wave * speedPerWave);
        public float EvaluateContactDamage(int wave) => Mathf.Max(1f, contactDamageBase + Mathf.Max(0, wave - 1) * contactDamagePerWave);
    }

    [Serializable]
    public sealed class EnemyConfigTable
    {
        public EnemyConfigDto[] enemies;
    }

    [Serializable]
    public sealed class WaveConfigDto
    {
        public int wave;
        public float duration;
        public float spawnInterval;
        public bool hasBoss;
        public string bossName;
        public int eliteCount;
        public float eliteTime;
        public string[] enemyPool;
    }

    [Serializable]
    public sealed class WaveConfigTable
    {
        public WaveConfigDto[] waves;
    }

    /// <summary>
    /// Data-driven JSON configuration loader and cross-table validator for V2.0.
    /// Reads from StreamingAssets/Configs and reports schema/referential errors.
    /// </summary>
    public sealed class ConfigDatabase
    {
        private static ConfigDatabase _default;

        public IReadOnlyList<CurrencyConfigDto> Currencies { get; private set; } = Array.Empty<CurrencyConfigDto>();
        public IReadOnlyList<StatConfigDto> CustomStats { get; private set; } = Array.Empty<StatConfigDto>();
        public IReadOnlyList<CharacterConfigDto> Characters { get; private set; } = Array.Empty<CharacterConfigDto>();
        public IReadOnlyList<CompanionConfigDto> Companions { get; private set; } = Array.Empty<CompanionConfigDto>();
        public IReadOnlyList<ItemConfigDto> Items { get; private set; } = Array.Empty<ItemConfigDto>();
        public IReadOnlyList<EnemyConfigDto> Enemies { get; private set; } = Array.Empty<EnemyConfigDto>();
        public IReadOnlyList<WaveConfigDto> Waves { get; private set; } = Array.Empty<WaveConfigDto>();
        public IReadOnlyList<string> ValidationErrors { get; private set; } = Array.Empty<string>();

        private readonly Dictionary<string, CurrencyConfigDto> _currenciesById = new Dictionary<string, CurrencyConfigDto>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, StatConfigDto> _customStatsById = new Dictionary<string, StatConfigDto>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, CharacterConfigDto> _charactersById = new Dictionary<string, CharacterConfigDto>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, CompanionConfigDto> _companionsById = new Dictionary<string, CompanionConfigDto>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, EnemyConfigDto> _enemiesById = new Dictionary<string, EnemyConfigDto>();
        private readonly Dictionary<int, WaveConfigDto> _wavesByNumber = new Dictionary<int, WaveConfigDto>();

        public static string DefaultConfigDirectory => Path.Combine(Application.streamingAssetsPath, "Configs");

        public static ConfigDatabase GetOrLoadDefault()
        {
            if (_default == null)
            {
                _default = LoadFromDirectory(DefaultConfigDirectory);
            }
            return _default;
        }

        public static void ClearCache() => _default = null;

        public static void SaveAll(
            string configDir,
            List<CompanionConfigDto> companions,
            List<ItemConfigDto> items,
            List<EnemyConfigDto> enemies,
            List<WaveConfigDto> waves,
            List<CharacterConfigDto> characters = null,
            List<CurrencyConfigDto> currencies = null,
            List<StatConfigDto> customStats = null)
        {
            Directory.CreateDirectory(configDir);
            if (currencies != null) WriteJsonTable(configDir, "currencies.json", new CurrencyConfigTable { currencies = currencies.ToArray() });
            if (customStats != null) WriteJsonTable(configDir, "stats.json", new StatConfigTable { stats = customStats.ToArray() });
            if (characters != null) WriteJsonTable(configDir, "characters.json", new CharacterConfigTable { characters = characters.ToArray() });
            if (companions != null) WriteJsonTable(configDir, "companions.json", new CompanionConfigTable { companions = companions.ToArray() });
            if (items != null) WriteJsonTable(configDir, "items.json", new ItemConfigTable { items = items.ToArray() });
            if (enemies != null) WriteJsonTable(configDir, "enemies.json", new EnemyConfigTable { enemies = enemies.ToArray() });
            if (waves != null) WriteJsonTable(configDir, "waves.json", new WaveConfigTable { waves = waves.ToArray() });
            ClearCache();
        }

        private static void WriteJsonTable<T>(string dir, string fileName, T table)
        {
            string path = Path.Combine(dir, fileName);
            string json = JsonUtility.ToJson(table, prettyPrint: true);
            File.WriteAllText(path, json + Environment.NewLine);
        }

        public CurrencyConfigDto GetCurrency(string id) =>
            id != null && _currenciesById.TryGetValue(id, out var dto) ? dto : null;

        public StatConfigDto GetCustomStat(string id) =>
            id != null && _customStatsById.TryGetValue(id, out var dto) ? dto : null;

        public CharacterConfigDto GetCharacter(string id) =>
            id != null && _charactersById.TryGetValue(id, out var dto) ? dto : null;

        public CompanionConfigDto GetCompanion(string id) =>
            id != null && _companionsById.TryGetValue(id, out var dto) ? dto : null;

        public bool IsValidStatKey(string statId)
        {
            if (string.IsNullOrWhiteSpace(statId)) return false;
            return Enum.TryParse<StatType>(statId, true, out _) || _customStatsById.ContainsKey(statId);
        }

        public bool IsValidCurrencyId(string currencyId)
        {
            if (string.IsNullOrWhiteSpace(currencyId)) return false;
            if (_currenciesById.ContainsKey(currencyId)) return true;
            return currencyId.Equals("gold", StringComparison.OrdinalIgnoreCase)
                || currencyId.Equals("diamond", StringComparison.OrdinalIgnoreCase)
                || currencyId.Equals("current_hp", StringComparison.OrdinalIgnoreCase)
                || currencyId.Equals("max_hp", StringComparison.OrdinalIgnoreCase);
        }

        public EnemyConfigDto GetEnemy(string id)
        {
            return id != null && _enemiesById.TryGetValue(id, out var dto) ? dto : null;
        }

        public WaveConfigDto GetWave(int wave)
        {
            return _wavesByNumber.TryGetValue(wave, out var dto) ? dto : null;
        }

        public EnemyConfigDto PickWeightedEnemyForWave(int wave, Func<int, int, int> randomRange = null)
        {
            WaveConfigDto waveCfg = GetWave(wave);
            var candidates = new List<EnemyConfigDto>();
            int totalWeight = 0;

            if (waveCfg != null && waveCfg.enemyPool != null)
            {
                for (int i = 0; i < waveCfg.enemyPool.Length; i++)
                {
                    if (_enemiesById.TryGetValue(waveCfg.enemyPool[i], out var enemy) && enemy.spawnWeight > 0)
                    {
                        candidates.Add(enemy);
                        totalWeight += enemy.spawnWeight;
                    }
                }
            }

            if (candidates.Count == 0 || totalWeight <= 0)
            {
                return GetEnemy("enemy_slime");
            }

            int roll = randomRange != null ? randomRange(0, totalWeight) : UnityEngine.Random.Range(0, totalWeight);
            int acc = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                acc += candidates[i].spawnWeight;
                if (roll < acc) return candidates[i];
            }
            return candidates[0];
        }

        public static ConfigDatabase LoadFromDirectory(string configDir)
        {
            var db = new ConfigDatabase();
            var errors = new List<string>();
            var seenIds = new HashSet<string>();

            // 0. Registries: Currencies, Custom Stats, Characters
            if (File.Exists(Path.Combine(configDir, "currencies.json")))
            {
                var currTable = ReadJsonFile<CurrencyConfigTable>(configDir, "currencies.json", errors);
                if (currTable != null && currTable.currencies != null)
                {
                    db.Currencies = currTable.currencies;
                    ValidateCurrencies(currTable.currencies, db._currenciesById, errors);
                }
            }

            if (File.Exists(Path.Combine(configDir, "stats.json")))
            {
                var statTable = ReadJsonFile<StatConfigTable>(configDir, "stats.json", errors);
                if (statTable != null && statTable.stats != null)
                {
                    db.CustomStats = statTable.stats;
                    ValidateCustomStats(statTable.stats, db._customStatsById, errors);
                }
            }

            if (File.Exists(Path.Combine(configDir, "characters.json")))
            {
                var charTable = ReadJsonFile<CharacterConfigTable>(configDir, "characters.json", errors);
                if (charTable != null && charTable.characters != null)
                {
                    db.Characters = charTable.characters;
                    ValidateCharacters(charTable.characters, db, errors);
                }
            }

            // 1. Companions
            var compTable = ReadJsonFile<CompanionConfigTable>(configDir, "companions.json", errors);
            if (compTable != null && compTable.companions != null)
            {
                db.Companions = compTable.companions;
                ValidateCompanions(compTable.companions, db, seenIds, errors);
            }
            else if (compTable != null)
            {
                errors.Add("[companions.json] 缺少 companions 数组节点");
            }

            // 2. Items
            var itemTable = ReadJsonFile<ItemConfigTable>(configDir, "items.json", errors);
            if (itemTable != null && itemTable.items != null)
            {
                db.Items = itemTable.items;
                ValidateItems(itemTable.items, db, seenIds, errors);
            }
            else if (itemTable != null)
            {
                errors.Add("[items.json] 缺少 items 数组节点");
            }

            // 3. Enemies
            var enemyTable = ReadJsonFile<EnemyConfigTable>(configDir, "enemies.json", errors);
            if (enemyTable != null && enemyTable.enemies != null)
            {
                db.Enemies = enemyTable.enemies;
                ValidateEnemies(enemyTable.enemies, db._enemiesById, errors);
            }
            else if (enemyTable != null)
            {
                errors.Add("[enemies.json] 缺少 enemies 数组节点");
            }

            // 4. Waves (cross-references enemies.json)
            var waveTable = ReadJsonFile<WaveConfigTable>(configDir, "waves.json", errors);
            if (waveTable != null && waveTable.waves != null)
            {
                db.Waves = waveTable.waves;
                ValidateWaves(waveTable.waves, db._wavesByNumber, db._enemiesById, errors);
            }
            else if (waveTable != null)
            {
                errors.Add("[waves.json] 缺少 waves 数组节点");
            }

            db.ValidationErrors = errors;
            return db;
        }

        private static T ReadJsonFile<T>(string dir, string fileName, List<string> errors) where T : class
        {
            string path = Path.Combine(dir, fileName);
            if (!File.Exists(path))
            {
                errors.Add($"[JSON] 缺失配置文件: {path}");
                return null;
            }
            try
            {
                string raw = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(raw))
                {
                    errors.Add($"[{fileName}] 配置文件内容为空");
                    return null;
                }
                T parsed = JsonUtility.FromJson<T>(raw);
                if (parsed == null) errors.Add($"[{fileName}] JSON 解析结果为空");
                return parsed;
            }
            catch (Exception ex)
            {
                errors.Add($"[{fileName}] JSON 语法错误: {ex.Message}");
                return null;
            }
        }

        private static void ValidateCurrencies(CurrencyConfigDto[] list, Dictionary<string, CurrencyConfigDto> byId, List<string> errors)
        {
            for (int i = 0; i < list.Length; i++)
            {
                var c = list[i];
                if (string.IsNullOrWhiteSpace(c.id)) { errors.Add($"[currencies.json] 第 {i} 条缺少 id"); continue; }
                if (byId.ContainsKey(c.id)) { errors.Add($"[currencies.json] 重复货币 ID: {c.id}"); continue; }
                byId[c.id] = c;
                if (string.IsNullOrWhiteSpace(c.displayName)) errors.Add($"[currencies.json] {c.id} 缺少 displayName");
                if (!ColorUtility.TryParseHtmlString(c.colorHex, out _)) errors.Add($"[currencies.json] {c.id} 非法颜色值: {c.colorHex}");
            }
        }

        private static void ValidateCustomStats(StatConfigDto[] list, Dictionary<string, StatConfigDto> byId, List<string> errors)
        {
            for (int i = 0; i < list.Length; i++)
            {
                var s = list[i];
                if (string.IsNullOrWhiteSpace(s.id)) { errors.Add($"[stats.json] 第 {i} 条缺少 id"); continue; }
                if (byId.ContainsKey(s.id)) { errors.Add($"[stats.json] 重复属性 ID: {s.id}"); continue; }
                byId[s.id] = s;
                if (string.IsNullOrWhiteSpace(s.displayName)) errors.Add($"[stats.json] {s.id} 缺少 displayName");
                if (s.minValue > s.maxValue) errors.Add($"[stats.json] {s.id} 最小值大于最大值");
            }
        }

        private static void ValidateCharacters(CharacterConfigDto[] list, ConfigDatabase db, List<string> errors)
        {
            for (int i = 0; i < list.Length; i++)
            {
                var ch = list[i];
                if (string.IsNullOrWhiteSpace(ch.id)) { errors.Add($"[characters.json] 第 {i} 条缺少 id"); continue; }
                if (db._charactersById.ContainsKey(ch.id)) { errors.Add($"[characters.json] 重复角色 ID: {ch.id}"); continue; }
                db._charactersById[ch.id] = ch;

                if (string.IsNullOrWhiteSpace(ch.displayName)) errors.Add($"[characters.json] {ch.id} 缺少 displayName");
                if (!ColorUtility.TryParseHtmlString(ch.colorHex, out _)) errors.Add($"[characters.json] {ch.id} 非法颜色值: {ch.colorHex}");
                ValidateModifierArray("characters.json", ch.id, ch.modifiers, db, errors);
                ValidateModifierArray("characters.json", ch.id, ch.lockedStats, db, errors);
            }
        }

        private static void ValidateCompanions(CompanionConfigDto[] list, ConfigDatabase db, HashSet<string> seenIds, List<string> errors)
        {
            for (int i = 0; i < list.Length; i++)
            {
                var c = list[i];
                if (!ValidateCommonEntry("companions.json", c.id, c.displayName, c.basePrice, c.colorHex, c.EffectiveCurrencyId, c.isBlackMarket, db, seenIds, errors))
                    continue;
                db._companionsById[c.id] = c;
                if (c.baseCooldown < 0.05f) errors.Add($"[companions.json] {c.id} 冷却过低 ({c.baseCooldown}s < 0.05s)");
                if (c.tags == null || c.tags.Length == 0) errors.Add($"[companions.json] {c.id} 缺少羁绊标签 tags");
                else
                {
                    for (int t = 0; t < c.tags.Length; t++)
                    {
                        if (!Enum.TryParse<SynergyTag>(c.tags[t], out _))
                            errors.Add($"[companions.json] {c.id} 无效羁绊标签: {c.tags[t]}");
                    }
                }
                if (!Enum.TryParse<ElementType>(c.element, out _))
                    errors.Add($"[companions.json] {c.id} 无效元素属性: {c.element}");
            }
        }

        private static void ValidateItems(ItemConfigDto[] list, ConfigDatabase db, HashSet<string> seenIds, List<string> errors)
        {
            for (int i = 0; i < list.Length; i++)
            {
                var item = list[i];
                if (!ValidateCommonEntry("items.json", item.id, item.displayName, item.basePrice, item.colorHex, item.EffectiveCurrencyId, item.isBlackMarket, db, seenIds, errors))
                    continue;
                ValidateModifierArray("items.json", item.id, item.modifiers, db, errors);
            }
        }

        private static void ValidateModifierArray(string fileName, string ownerId, ItemModifierDto[] modifiers, ConfigDatabase db, List<string> errors)
        {
            if (modifiers == null) return;
            for (int m = 0; m < modifiers.Length; m++)
            {
                var mod = modifiers[m];
                if (!db.IsValidStatKey(mod.stat))
                    errors.Add($"[{fileName}] {ownerId} 引用了未注册属性: {mod.stat}");
                if (!Enum.TryParse<ModifierType>(mod.type, out _))
                    errors.Add($"[{fileName}] {ownerId} 无效加成类型: {mod.type}");
            }
        }

        private static void ValidateEnemies(EnemyConfigDto[] list, Dictionary<string, EnemyConfigDto> byId, List<string> errors)
        {
            for (int i = 0; i < list.Length; i++)
            {
                var e = list[i];
                if (string.IsNullOrWhiteSpace(e.id))
                {
                    errors.Add($"[enemies.json] 第 {i} 条缺少 id");
                    continue;
                }
                if (byId.ContainsKey(e.id))
                {
                    errors.Add($"[enemies.json] 重复的敌人 ID: {e.id}");
                    continue;
                }
                byId[e.id] = e;

                if (string.IsNullOrWhiteSpace(e.displayName)) errors.Add($"[enemies.json] {e.id} 缺少 displayName");
                if (!Enum.TryParse<EnemyArchetype>(e.archetype, out _)) errors.Add($"[enemies.json] {e.id} 无效原型: {e.archetype}");
                if (e.hpBase <= 0f) errors.Add($"[enemies.json] {e.id} 基础血量非法 ({e.hpBase} <= 0)");
                if (e.radius <= 0f) errors.Add($"[enemies.json] {e.id} 碰撞半径非法 ({e.radius} <= 0)");
                if (e.frontDamageReduction < 0f || e.frontDamageReduction >= 1f)
                    errors.Add($"[enemies.json] {e.id} 正面减伤越界: {e.frontDamageReduction}");
            }
        }

        private static void ValidateWaves(WaveConfigDto[] list, Dictionary<int, WaveConfigDto> byWave, Dictionary<string, EnemyConfigDto> enemiesById, List<string> errors)
        {
            for (int i = 0; i < list.Length; i++)
            {
                var w = list[i];
                if (w.wave <= 0)
                {
                    errors.Add($"[waves.json] 非法波次编号: {w.wave}");
                    continue;
                }
                if (byWave.ContainsKey(w.wave))
                {
                    errors.Add($"[waves.json] 重复的波次号: {w.wave}");
                    continue;
                }
                byWave[w.wave] = w;

                if (w.duration <= 0f) errors.Add($"[waves.json] 第 {w.wave} 波时长非法 ({w.duration} <= 0)");
                if (w.spawnInterval < 0.05f) errors.Add($"[waves.json] 第 {w.wave} 波刷怪间隔过短 ({w.spawnInterval} < 0.05)");
                if (w.enemyPool == null || w.enemyPool.Length == 0)
                {
                    errors.Add($"[waves.json] 第 {w.wave} 波 enemyPool 为空");
                    continue;
                }
                for (int p = 0; p < w.enemyPool.Length; p++)
                {
                    string enemyId = w.enemyPool[p];
                    if (!enemiesById.ContainsKey(enemyId))
                        errors.Add($"[waves.json] 第 {w.wave} 波引用了不存在的敌人 ID: {enemyId}");
                }
            }
        }

        private static bool ValidateCommonEntry(
            string fileName, string id, string displayName, int basePrice,
            string colorHex, string effectiveCurrencyId, bool isBlackMarket, ConfigDatabase db,
            HashSet<string> seenIds, List<string> errors)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                errors.Add($"[{fileName}] 存在空 ID 条目");
                return false;
            }
            if (!seenIds.Add(id))
            {
                errors.Add($"[{fileName}] 重复的商品 ID: {id}");
                return false;
            }
            if (string.IsNullOrWhiteSpace(displayName)) errors.Add($"[{fileName}] {id} 缺少 displayName");
            if (basePrice <= 0) errors.Add($"[{fileName}] {id} 价格非法 ({basePrice} <= 0)");
            if (!ColorUtility.TryParseHtmlString(colorHex, out _)) errors.Add($"[{fileName}] {id} 非法颜色值: {colorHex}");
            if (!db.IsValidCurrencyId(effectiveCurrencyId))
                errors.Add($"[{fileName}] {id} 引用了未注册货币 ID: {effectiveCurrencyId}");
            else if (isBlackMarket && string.Equals(effectiveCurrencyId, "gold", StringComparison.OrdinalIgnoreCase))
                errors.Add($"[{fileName}] 黑市商品 {id} 错误地使用了普通金币");
            return true;
        }
    }
}
