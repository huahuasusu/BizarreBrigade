using System;
using System.Collections.Generic;
using System.Linq;
using BizarreBrigade.Core;
using BizarreBrigade.Gameplay;
using UnityEditor;
using UnityEngine;

namespace BizarreBrigade.Editor
{
    /// <summary>
    /// Template-driven Content Authoring Studio for Companions, Enemies, Items, and Waves.
    /// Eliminates raw JSON hand-editing, previews wave stat curves live, and enforces QA validation on save.
    /// </summary>
    public sealed class ContentStudioWindow : EditorWindow
    {
        private enum StudioTab { Companions, Enemies, Items, Waves }

        private StudioTab _tab = StudioTab.Companions;
        private readonly List<CompanionConfigDto> _companions = new List<CompanionConfigDto>();
        private readonly List<ItemConfigDto> _items = new List<ItemConfigDto>();
        private readonly List<EnemyConfigDto> _enemies = new List<EnemyConfigDto>();
        private readonly List<WaveConfigDto> _waves = new List<WaveConfigDto>();

        private int _selectedCompanionIdx;
        private int _selectedEnemyIdx;
        private int _selectedItemIdx;
        private int _selectedWaveIdx;
        private Vector2 _listScroll;
        private Vector2 _detailScroll;
        private string _statusMessage = "就绪：可从左侧模板一键生成新角色、怪物或遗物。";
        private MessageType _statusType = MessageType.Info;

        [MenuItem("BizarreBrigade/Tools/模板化内容工坊 (Content Studio)")]
        public static void OpenStudio()
        {
            var win = GetWindow<ContentStudioWindow>("Content Studio");
            win.minSize = new Vector2(860f, 560f);
            win.LoadConfigs();
            win.Show();
        }

        private void OnEnable() => LoadConfigs();

        private void LoadConfigs()
        {
            ConfigDatabase.ClearCache();
            var db = ConfigDatabase.LoadFromDirectory(ConfigDatabase.DefaultConfigDirectory);

            _companions.Clear();
            _companions.AddRange(db.Companions);
            _items.Clear();
            _items.AddRange(db.Items);
            _enemies.Clear();
            _enemies.AddRange(db.Enemies);
            _waves.Clear();
            _waves.AddRange(db.Waves);

            _selectedCompanionIdx = Mathf.Clamp(_selectedCompanionIdx, 0, Mathf.Max(0, _companions.Count - 1));
            _selectedEnemyIdx = Mathf.Clamp(_selectedEnemyIdx, 0, Mathf.Max(0, _enemies.Count - 1));
            _selectedItemIdx = Mathf.Clamp(_selectedItemIdx, 0, Mathf.Max(0, _items.Count - 1));
            _selectedWaveIdx = Mathf.Clamp(_selectedWaveIdx, 0, Mathf.Max(0, _waves.Count - 1));
        }

        private void SaveAndValidate()
        {
            ConfigDatabase.SaveAll(ConfigDatabase.DefaultConfigDirectory, _companions, _items, _enemies, _waves);
            AssetDatabase.Refresh();

            if (ConfigValidatorWindow.RunAllChecks(out var errors, out var passes))
            {
                _statusType = MessageType.Info;
                _statusMessage = $"保存成功！已通过全部 {passes.Count} 项 QA 校验（旅伴 {_companions.Count} | 怪物 {_enemies.Count} | 遗物 {_items.Count}）。";
            }
            else
            {
                _statusType = MessageType.Error;
                _statusMessage = $"已保存但存在 {errors.Count} 项配置错误：{errors[0]}";
            }
        }

        private void OnGUI()
        {
            DrawTopToolbar();
            EditorGUILayout.HelpBox(_statusMessage, _statusType);

            EditorGUILayout.BeginHorizontal();
            switch (_tab)
            {
                case StudioTab.Companions: DrawCompanionsTab(); break;
                case StudioTab.Enemies: DrawEnemiesTab(); break;
                case StudioTab.Items: DrawItemsTab(); break;
                case StudioTab.Waves: DrawWavesTab(); break;
            }
            EditorGUILayout.EndHorizontal();
        }

        private void DrawTopToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            _tab = (StudioTab)GUILayout.Toolbar((int)_tab, new[] { "旅伴开发模板", "怪物开发模板", "遗物道具模板", "波次配置表" }, EditorStyles.toolbarButton);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("重新读取 (Reload)", EditorStyles.toolbarButton, GUILayout.Width(130)))
            {
                LoadConfigs();
                _statusType = MessageType.Info;
                _statusMessage = "已从 StreamingAssets/Configs 重新载入最新配置。";
            }
            if (GUILayout.Button("保存并执行 QA 校验", EditorStyles.toolbarButton, GUILayout.Width(160)))
            {
                SaveAndValidate();
            }
            EditorGUILayout.EndHorizontal();
        }

        // --- TAB 1: COMPANIONS ---
        private void DrawCompanionsTab()
        {
            DrawLeftListPane(
                _companions.Select(c => c.isBlackMarket ? $"[黑市] {c.displayName} ({c.id})" : $"{c.displayName} ({c.id})").ToList(),
                ref _selectedCompanionIdx,
                () =>
                {
                    if (GUILayout.Button("+ 近战旋风剑士模板", GUILayout.Height(24))) CreateCompanionFromTemplate("melee");
                    if (GUILayout.Button("+ 远程螺旋法师模板", GUILayout.Height(24))) CreateCompanionFromTemplate("ranged");
                    if (GUILayout.Button("+ 经济辅助产金模板", GUILayout.Height(24))) CreateCompanionFromTemplate("economy");
                    if (GUILayout.Button("+ 黑市钻石限定模板", GUILayout.Height(24))) CreateCompanionFromTemplate("blackmarket");
                });

            _detailScroll = EditorGUILayout.BeginScrollView(_detailScroll);
            if (_selectedCompanionIdx >= 0 && _selectedCompanionIdx < _companions.Count)
            {
                var c = _companions[_selectedCompanionIdx];
                DrawSpritePreview(c.spriteKind);

                c.id = EditorGUILayout.TextField("唯一 ID", c.id);
                c.displayName = EditorGUILayout.TextField("显示名称", c.displayName);
                EditorGUILayout.LabelField("技能描述");
                c.description = EditorGUILayout.TextArea(c.description, GUILayout.Height(46));

                c.element = DrawEnumDropdown("元素属性 (ZZZ五系)", c.element, ElementType.Physical).ToString();
                c.launchEffect = DrawEnumDropdown("敲飞过载技", c.launchEffect, LaunchEffectType.WhirlwindSlash).ToString();
                c.spriteKind = DrawEnumDropdown("像素精灵图", c.spriteKind, PixelSpriteKind.CompJungle).ToString();
                c.currency = DrawEnumDropdown("购买货币", c.currency, CurrencyType.Gold).ToString();
                c.isBlackMarket = EditorGUILayout.Toggle("黑市专属", c.isBlackMarket);
                c.basePrice = EditorGUILayout.IntField("基础价格", c.basePrice);
                c.colorHex = DrawColorHexField("主题色", c.colorHex);

                c.isRanged = EditorGUILayout.Toggle("是否远程攻击", c.isRanged);
                c.baseDamage = EditorGUILayout.FloatField("基础伤害", c.baseDamage);
                c.baseCooldown = EditorGUILayout.FloatField("攻击冷却 (秒)", c.baseCooldown);

                DrawTagCheckboxes(c);
                GUILayout.Space(12);
                DrawDeleteButton("删除当前旅伴", () => _companions.RemoveAt(_selectedCompanionIdx), ref _selectedCompanionIdx, _companions.Count);
            }
            EditorGUILayout.EndScrollView();
        }

        private void CreateCompanionFromTemplate(string kind)
        {
            string suffix = (_companions.Count + 1).ToString();
            var dto = kind switch
            {
                "ranged" => new CompanionConfigDto
                {
                    id = $"comp_mage_{suffix}", displayName = $"新远程法师_{suffix}",
                    description = "[灵能] 新建远程模板\n敲飞后旋转发射螺旋弹幕", basePrice = 22, colorHex = "#9966FF",
                    tags = new[] { "Psychic" }, element = "Ether", baseDamage = 8f, baseCooldown = 0.95f,
                    isRanged = true, launchEffect = "ArcaneNova", spriteKind = "CompFox", currency = "Gold", isBlackMarket = false
                },
                "economy" => new CompanionConfigDto
                {
                    id = $"comp_eco_{suffix}", displayName = $"新产金辅助_{suffix}",
                    description = "[经济系] 新建产金辅助模板\n每波提供额外金币收益", basePrice = 20, colorHex = "#59D9BF",
                    tags = new[] { "Economy" }, element = "Electric", baseDamage = 8f, baseCooldown = 99f,
                    isRanged = false, launchEffect = "StandardBump", spriteKind = "CompTV", currency = "Gold", isBlackMarket = false
                },
                "blackmarket" => new CompanionConfigDto
                {
                    id = $"bm_unit_{suffix}", displayName = $"新黑市旅伴_{suffix}",
                    description = "[黑市/深渊] 钻石限定强力单位", basePrice = 2, colorHex = "#8C38D9",
                    tags = new[] { "Psychic", "Curse" }, element = "Ether", baseDamage = 15f, baseCooldown = 0.8f,
                    isRanged = false, launchEffect = "WhirlwindSlash", spriteKind = "CompShadow", currency = "Diamond", isBlackMarket = true
                },
                _ => new CompanionConfigDto
                {
                    id = $"comp_warrior_{suffix}", displayName = $"新近战剑士_{suffix}",
                    description = "[原始人/剑士] 新建近战模板\n敲飞后高速旋风斩", basePrice = 18, colorHex = "#F28C40",
                    tags = new[] { "Primitive", "Blade" }, element = "Physical", baseDamage = 11f, baseCooldown = 1.0f,
                    isRanged = false, launchEffect = "WhirlwindSlash", spriteKind = "CompJungle", currency = "Gold", isBlackMarket = false
                }
            };
            _companions.Add(dto);
            _selectedCompanionIdx = _companions.Count - 1;
        }

        // --- TAB 2: ENEMIES ---
        private void DrawEnemiesTab()
        {
            DrawLeftListPane(
                _enemies.Select(e => $"[{e.archetype}] {e.displayName}").ToList(),
                ref _selectedEnemyIdx,
                () =>
                {
                    if (GUILayout.Button("+ 追击史莱姆模板", GUILayout.Height(24))) CreateEnemyFromTemplate(EnemyArchetype.Slime);
                    if (GUILayout.Button("+ 黄光冲锋怪模板", GUILayout.Height(24))) CreateEnemyFromTemplate(EnemyArchetype.Charger);
                    if (GUILayout.Button("+ 远程炮台模板", GUILayout.Height(24))) CreateEnemyFromTemplate(EnemyArchetype.Shooter);
                    if (GUILayout.Button("+ 红光自爆虫模板", GUILayout.Height(24))) CreateEnemyFromTemplate(EnemyArchetype.Bomber);
                    if (GUILayout.Button("+ 重甲精英模板", GUILayout.Height(24))) CreateEnemyFromTemplate(EnemyArchetype.ShieldElite);
                });

            _detailScroll = EditorGUILayout.BeginScrollView(_detailScroll);
            if (_selectedEnemyIdx >= 0 && _selectedEnemyIdx < _enemies.Count)
            {
                var e = _enemies[_selectedEnemyIdx];
                DrawSpritePreview(e.spriteKind);

                e.id = EditorGUILayout.TextField("唯一 ID", e.id);
                e.displayName = EditorGUILayout.TextField("怪物名称", e.displayName);
                e.archetype = DrawEnumDropdown("行为原型 (AI Archetype)", e.archetype, EnemyArchetype.Slime).ToString();
                e.spriteKind = DrawEnumDropdown("像素精灵图", e.spriteKind, PixelSpriteKind.EnemySlime).ToString();

                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField("波次成长公式参数", EditorStyles.boldLabel);
                e.hpBase = EditorGUILayout.FloatField("基础血量 (hpBase)", e.hpBase);
                e.hpPerWave = EditorGUILayout.FloatField("每波线性增长 (hpPerWave)", e.hpPerWave);
                e.hpPerWaveSq = EditorGUILayout.FloatField("每波平方增长 (hpPerWaveSq)", e.hpPerWaveSq);
                e.speedBase = EditorGUILayout.FloatField("基础移速", e.speedBase);
                e.speedPerWave = EditorGUILayout.FloatField("每波移速增长", e.speedPerWave);
                e.contactDamageBase = EditorGUILayout.FloatField("基础碰撞伤", e.contactDamageBase);
                e.contactDamagePerWave = EditorGUILayout.FloatField("每波伤害增长", e.contactDamagePerWave);

                EditorGUILayout.HelpBox(
                    $"【实时曲线预览】  Wave 1: {e.EvaluateHP(1)} HP / 伤 {e.EvaluateContactDamage(1):F1}   |   " +
                    $"Wave 5: {e.EvaluateHP(5)} HP / 伤 {e.EvaluateContactDamage(5):F1}   |   " +
                    $"Wave 10: {e.EvaluateHP(10)} HP / 伤 {e.EvaluateContactDamage(10):F1}",
                    MessageType.None);

                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField("机制与掉落参数", EditorStyles.boldLabel);
                e.radius = EditorGUILayout.FloatField("碰撞半径", e.radius);
                e.scale = EditorGUILayout.FloatField("渲染缩放", e.scale);
                e.maxDaze = EditorGUILayout.FloatField("失衡上限 (V2失衡条)", e.maxDaze);
                e.frontDamageReduction = EditorGUILayout.Slider("正面护盾减伤", e.frontDamageReduction, 0f, 0.9f);
                e.attackCooldown = EditorGUILayout.FloatField("技能/读条冷却 (秒)", e.attackCooldown);
                e.projectileSpeed = EditorGUILayout.FloatField("弹速 / 冲锋速 / 爆圈半径", e.projectileSpeed);
                e.minWave = EditorGUILayout.IntField("最早出现波次", e.minWave);
                e.spawnWeight = EditorGUILayout.IntField("随机刷怪权重 (0=仅脚本刷)", e.spawnWeight);
                e.rewardScore = EditorGUILayout.IntField("击杀得分", e.rewardScore);
                e.bountyDiamonds = EditorGUILayout.IntField("必掉悬赏钻石数", e.bountyDiamonds);

                DrawWaveMembershipToggles(e.id);
                GUILayout.Space(12);
                DrawDeleteButton("删除当前怪物", () => _enemies.RemoveAt(_selectedEnemyIdx), ref _selectedEnemyIdx, _enemies.Count);
            }
            EditorGUILayout.EndScrollView();
        }

        private void CreateEnemyFromTemplate(EnemyArchetype archetype)
        {
            string id = $"enemy_{archetype.ToString().ToLowerInvariant()}_{_enemies.Count + 1}";
            var dto = archetype switch
            {
                EnemyArchetype.Charger => new EnemyConfigDto
                {
                    id = id, displayName = "新冲锋怪", archetype = "Charger", spriteKind = "EnemyCharger",
                    hpBase = 30f, hpPerWave = 11f, hpPerWaveSq = 2.4f, speedBase = 2.7f, speedPerWave = 0.16f,
                    contactDamageBase = 4f, contactDamagePerWave = 1.45f, radius = 0.48f, scale = 1.08f,
                    maxDaze = 60f, minWave = 2, spawnWeight = 20, rewardScore = 140, attackCooldown = 2.6f, projectileSpeed = 11.5f
                },
                EnemyArchetype.Shooter => new EnemyConfigDto
                {
                    id = id, displayName = "新远程射手", archetype = "Shooter", spriteKind = "EnemyShooter",
                    hpBase = 18f, hpPerWave = 8f, hpPerWaveSq = 1.8f, speedBase = 2.0f, speedPerWave = 0.12f,
                    contactDamageBase = 2.5f, contactDamagePerWave = 1.1f, radius = 0.44f, scale = 1.0f,
                    minWave = 3, spawnWeight = 18, rewardScore = 130, attackCooldown = 2.2f, projectileSpeed = 6.4f
                },
                EnemyArchetype.Bomber => new EnemyConfigDto
                {
                    id = id, displayName = "新自爆虫", archetype = "Bomber", spriteKind = "EnemyBomber",
                    hpBase = 16f, hpPerWave = 7.5f, hpPerWaveSq = 1.6f, speedBase = 3.1f, speedPerWave = 0.18f,
                    contactDamageBase = 5f, contactDamagePerWave = 1.6f, radius = 0.44f, scale = 0.96f,
                    maxDaze = 40f, minWave = 4, spawnWeight = 14, rewardScore = 150, attackCooldown = 0.85f, projectileSpeed = 2.6f
                },
                EnemyArchetype.ShieldElite => new EnemyConfigDto
                {
                    id = id, displayName = "新护盾精英", archetype = "ShieldElite", spriteKind = "EnemyShieldElite",
                    hpBase = 120f, hpPerWave = 38f, hpPerWaveSq = 4.2f, speedBase = 1.85f, speedPerWave = 0.09f,
                    contactDamageBase = 5f, contactDamagePerWave = 1.1f, radius = 0.72f, scale = 1.42f,
                    maxDaze = 120f, minWave = 3, spawnWeight = 0, rewardScore = 450, bountyDiamonds = 1,
                    attackCooldown = 2.8f, projectileSpeed = 5.2f, frontDamageReduction = 0.5f
                },
                _ => new EnemyConfigDto
                {
                    id = id, displayName = "新追击怪", archetype = "Slime", spriteKind = "EnemySlime",
                    hpBase = 22f, hpPerWave = 10f, hpPerWaveSq = 2.2f, speedBase = 2.3f, speedPerWave = 0.16f,
                    contactDamageBase = 3f, contactDamagePerWave = 1.35f, radius = 0.45f, scale = 1.0f,
                    minWave = 1, spawnWeight = 40, rewardScore = 100
                }
            };
            _enemies.Add(dto);
            _selectedEnemyIdx = _enemies.Count - 1;
        }

        // --- TAB 3: ITEMS ---
        private void DrawItemsTab()
        {
            DrawLeftListPane(
                _items.Select(i => i.isBlackMarket ? $"[黑市] {i.displayName}" : i.displayName).ToList(),
                ref _selectedItemIdx,
                () =>
                {
                    if (GUILayout.Button("+ 常规遗物模板", GUILayout.Height(24))) CreateItemFromTemplate(false);
                    if (GUILayout.Button("+ 黑市献祭模板", GUILayout.Height(24))) CreateItemFromTemplate(true);
                });

            _detailScroll = EditorGUILayout.BeginScrollView(_detailScroll);
            if (_selectedItemIdx >= 0 && _selectedItemIdx < _items.Count)
            {
                var item = _items[_selectedItemIdx];
                DrawSpritePreview(item.spriteKind);

                item.id = EditorGUILayout.TextField("唯一 ID", item.id);
                item.displayName = EditorGUILayout.TextField("遗物名称", item.displayName);
                EditorGUILayout.LabelField("效果描述");
                item.description = EditorGUILayout.TextArea(item.description, GUILayout.Height(40));
                item.spriteKind = DrawEnumDropdown("像素图标", item.spriteKind, PixelSpriteKind.ItemBadge).ToString();
                item.currency = DrawEnumDropdown("购买货币", item.currency, CurrencyType.Gold).ToString();
                item.isBlackMarket = EditorGUILayout.Toggle("黑市专属", item.isBlackMarket);
                item.basePrice = EditorGUILayout.IntField("基础价格", item.basePrice);
                item.colorHex = DrawColorHexField("主题色", item.colorHex);

                EditorGUILayout.Space(8);
                EditorGUILayout.LabelField("属性词条列表 (StatModifiers)", EditorStyles.boldLabel);
                var modList = item.modifiers != null ? new List<ItemModifierDto>(item.modifiers) : new List<ItemModifierDto>();
                for (int m = 0; m < modList.Count; m++)
                {
                    EditorGUILayout.BeginHorizontal();
                    modList[m].stat = DrawEnumDropdown(GUIContent.none, modList[m].stat, StatType.DamagePct).ToString();
                    modList[m].type = DrawEnumDropdown(GUIContent.none, modList[m].type, ModifierType.Percent).ToString();
                    modList[m].value = EditorGUILayout.FloatField(modList[m].value, GUILayout.Width(70));
                    if (GUILayout.Button("删", GUILayout.Width(32)))
                    {
                        modList.RemoveAt(m);
                        m--;
                    }
                    EditorGUILayout.EndHorizontal();
                }
                if (GUILayout.Button("+ 添加一条属性词条", GUILayout.Height(24)))
                {
                    modList.Add(new ItemModifierDto { stat = "DamagePct", type = "Percent", value = 0.15f });
                }
                item.modifiers = modList.ToArray();

                GUILayout.Space(12);
                DrawDeleteButton("删除当前遗物", () => _items.RemoveAt(_selectedItemIdx), ref _selectedItemIdx, _items.Count);
            }
            EditorGUILayout.EndScrollView();
        }

        private void CreateItemFromTemplate(bool isBlackMarket)
        {
            string suffix = (_items.Count + 1).ToString();
            var dto = isBlackMarket
                ? new ItemConfigDto
                {
                    id = $"bm_relic_{suffix}", displayName = $"新黑市遗物_{suffix}",
                    description = "[黑市献祭] 高回报词条 · 永久扣生命上限", basePrice = 2,
                    colorHex = "#D93355", spriteKind = "ItemDemonPact", currency = "MaxHP", isBlackMarket = true,
                    modifiers = new[] { new ItemModifierDto { stat = "DamagePct", type = "Percent", value = 0.30f } }
                }
                : new ItemConfigDto
                {
                    id = $"item_relic_{suffix}", displayName = $"新遗物_{suffix}",
                    description = "伤害 +15%\n暴击 +5%", basePrice = 20,
                    colorHex = "#F28C40", spriteKind = "ItemBadge", currency = "Gold", isBlackMarket = false,
                    modifiers = new[] { new ItemModifierDto { stat = "DamagePct", type = "Percent", value = 0.15f } }
                };
            _items.Add(dto);
            _selectedItemIdx = _items.Count - 1;
        }

        // --- TAB 4: WAVES ---
        private void DrawWavesTab()
        {
            DrawLeftListPane(
                _waves.Select(w => w.hasBoss ? $"Wave {w.wave} [BOSS: {w.bossName}]" : $"Wave {w.wave} ({w.duration}s)").ToList(),
                ref _selectedWaveIdx,
                null);

            _detailScroll = EditorGUILayout.BeginScrollView(_detailScroll);
            if (_selectedWaveIdx >= 0 && _selectedWaveIdx < _waves.Count)
            {
                var w = _waves[_selectedWaveIdx];
                w.wave = EditorGUILayout.IntField("波次编号", w.wave);
                w.duration = EditorGUILayout.FloatField("持续时长 (秒)", w.duration);
                w.spawnInterval = EditorGUILayout.FloatField("刷怪间隔 (秒)", w.spawnInterval);
                w.hasBoss = EditorGUILayout.Toggle("本波刷出 Boss", w.hasBoss);
                if (w.hasBoss) w.bossName = EditorGUILayout.TextField("Boss 名称", w.bossName);
                w.eliteCount = EditorGUILayout.IntField("盾卫精英数量", w.eliteCount);
                w.eliteTime = EditorGUILayout.FloatField("精英登场时间 (开波后秒数)", w.eliteTime);

                EditorGUILayout.Space(8);
                EditorGUILayout.LabelField("本波随机刷怪池 (勾选 enemies.json 中的怪物)", EditorStyles.boldLabel);
                var pool = w.enemyPool != null ? new HashSet<string>(w.enemyPool) : new HashSet<string>();
                foreach (var enemy in _enemies)
                {
                    if (enemy.spawnWeight <= 0) continue;
                    bool inPool = pool.Contains(enemy.id);
                    bool next = EditorGUILayout.ToggleLeft($"{enemy.displayName} ({enemy.id}) · 权重 {enemy.spawnWeight}", inPool);
                    if (next && !inPool) pool.Add(enemy.id);
                    else if (!next && inPool) pool.Remove(enemy.id);
                }
                w.enemyPool = pool.ToArray();
            }
            EditorGUILayout.EndScrollView();
        }

        // --- UI HELPERS ---
        private void DrawLeftListPane(List<string> labels, ref int selectedIdx, Action drawTemplates)
        {
            EditorGUILayout.BeginVertical("box", GUILayout.Width(250));
            if (drawTemplates != null)
            {
                EditorGUILayout.LabelField("从模板一键创建", EditorStyles.boldLabel);
                drawTemplates();
                EditorGUILayout.Space(6);
            }

            _listScroll = EditorGUILayout.BeginScrollView(_listScroll);
            for (int i = 0; i < labels.Count; i++)
            {
                GUI.backgroundColor = i == selectedIdx ? new Color(0.55f, 0.85f, 1f) : Color.white;
                if (GUILayout.Button(labels[i], EditorStyles.miniButton, GUILayout.Height(24)))
                {
                    selectedIdx = i;
                    GUI.FocusControl(null);
                }
            }
            GUI.backgroundColor = Color.white;
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private static void DrawSpritePreview(string spriteKindStr)
        {
            if (!Enum.TryParse<PixelSpriteKind>(spriteKindStr, out var kind)) return;
            Sprite spr = RuntimeSpriteFactory.GetPixelSprite(kind);
            if (spr == null || spr.texture == null) return;
            Rect r = GUILayoutUtility.GetRect(56, 56, GUILayout.Width(56), GUILayout.Height(56));
            EditorGUI.DrawRect(r, new Color(0.14f, 0.16f, 0.22f, 1f));
            GUI.DrawTexture(r, spr.texture, ScaleMode.ScaleToFit);
        }

        private static void DrawTagCheckboxes(CompanionConfigDto c)
        {
            EditorGUILayout.LabelField("羁绊标签 (Tags)", EditorStyles.boldLabel);
            var set = c.tags != null ? new HashSet<string>(c.tags) : new HashSet<string>();
            EditorGUILayout.BeginHorizontal();
            foreach (SynergyTag tag in Enum.GetValues(typeof(SynergyTag)))
            {
                string key = tag.ToString();
                bool has = set.Contains(key);
                bool next = GUILayout.Toggle(has, SynergyCalculator.GetTagDisplayName(tag), "Button", GUILayout.Height(24));
                if (next && !has) set.Add(key);
                else if (!next && has) set.Remove(key);
            }
            EditorGUILayout.EndHorizontal();
            c.tags = set.ToArray();
        }

        private void DrawWaveMembershipToggles(string enemyId)
        {
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("一键挂载到指定波次 (waves.json)", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            for (int i = 0; i < _waves.Count; i++)
            {
                var w = _waves[i];
                var pool = w.enemyPool != null ? new HashSet<string>(w.enemyPool) : new HashSet<string>();
                bool has = pool.Contains(enemyId);
                bool next = GUILayout.Toggle(has, $"W{w.wave}", "Button", GUILayout.Width(40), GUILayout.Height(22));
                if (next && !has) { pool.Add(enemyId); w.enemyPool = pool.ToArray(); }
                else if (!next && has) { pool.Remove(enemyId); w.enemyPool = pool.ToArray(); }
            }
            EditorGUILayout.EndHorizontal();
        }

        private static string DrawColorHexField(string label, string currentHex)
        {
            if (!ColorUtility.TryParseHtmlString(currentHex, out Color col)) col = Color.white;
            Color next = EditorGUILayout.ColorField(label, col);
            return "#" + ColorUtility.ToHtmlStringRGB(next);
        }

        private static T DrawEnumDropdown<T>(string label, string currentRaw, T fallback) where T : struct, Enum
        {
            T parsed = Enum.TryParse<T>(currentRaw, out var p) ? p : fallback;
            return (T)EditorGUILayout.EnumPopup(label, parsed);
        }

        private static T DrawEnumDropdown<T>(GUIContent label, string currentRaw, T fallback) where T : struct, Enum
        {
            T parsed = Enum.TryParse<T>(currentRaw, out var p) ? p : fallback;
            return (T)EditorGUILayout.EnumPopup(label, parsed);
        }

        private static void DrawDeleteButton(string label, Action removeAction, ref int selectedIdx, int currentCount)
        {
            GUI.backgroundColor = new Color(0.95f, 0.45f, 0.45f);
            if (currentCount > 1 && GUILayout.Button(label, GUILayout.Height(28)))
            {
                removeAction();
                selectedIdx = Mathf.Clamp(selectedIdx, 0, currentCount - 2);
            }
            GUI.backgroundColor = Color.white;
        }
    }
}
