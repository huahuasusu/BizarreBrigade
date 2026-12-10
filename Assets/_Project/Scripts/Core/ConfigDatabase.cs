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
        public bool isBlackMarket;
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
        public bool isBlackMarket;
        public ItemModifierDto[] modifiers;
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

        public IReadOnlyList<CompanionConfigDto> Companions { get; private set; } = Array.Empty<CompanionConfigDto>();
        public IReadOnlyList<ItemConfigDto> Items { get; private set; } = Array.Empty<ItemConfigDto>();
        public IReadOnlyList<EnemyConfigDto> Enemies { get; private set; } = Array.Empty<EnemyConfigDto>();
        public IReadOnlyList<WaveConfigDto> Waves { get; private set; } = Array.Empty<WaveConfigDto>();
        public IReadOnlyList<string> ValidationErrors { get; private set; } = Array.Empty<string>();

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
            List<WaveConfigDto> waves)
        {
            Directory.CreateDirectory(configDir);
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

            // 1. Companions
            var compTable = ReadJsonFile<CompanionConfigTable>(configDir, "companions.json", errors);
            if (compTable != null && compTable.companions != null)
            {
                db.Companions = compTable.companions;
                ValidateCompanions(compTable.companions, seenIds, errors);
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
                ValidateItems(itemTable.items, seenIds, errors);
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

        private static void ValidateCompanions(CompanionConfigDto[] list, HashSet<string> seenIds, List<string> errors)
        {
            for (int i = 0; i < list.Length; i++)
            {
                var c = list[i];
                if (!ValidateCommonEntry("companions.json", c.id, c.displayName, c.basePrice, c.colorHex, c.currency, c.isBlackMarket, seenIds, errors))
                    continue;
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

        private static void ValidateItems(ItemConfigDto[] list, HashSet<string> seenIds, List<string> errors)
        {
            for (int i = 0; i < list.Length; i++)
            {
                var item = list[i];
                if (!ValidateCommonEntry("items.json", item.id, item.displayName, item.basePrice, item.colorHex, item.currency, item.isBlackMarket, seenIds, errors))
                    continue;
                if (item.modifiers == null) continue;
                for (int m = 0; m < item.modifiers.Length; m++)
                {
                    var mod = item.modifiers[m];
                    if (!Enum.TryParse<StatType>(mod.stat, out _))
                        errors.Add($"[items.json] {item.id} 无效属性枚举: {mod.stat}");
                    if (!Enum.TryParse<ModifierType>(mod.type, out _))
                        errors.Add($"[items.json] {item.id} 无效加成类型: {mod.type}");
                }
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
            string colorHex, string currencyStr, bool isBlackMarket,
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
            if (!Enum.TryParse<CurrencyType>(currencyStr, out var currency))
                errors.Add($"[{fileName}] {id} 无效货币枚举: {currencyStr}");
            else if (isBlackMarket && currency == CurrencyType.Gold)
                errors.Add($"[{fileName}] 黑市商品 {id} 错误地使用了普通金币");
            return true;
        }
    }
}
