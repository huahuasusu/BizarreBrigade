using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BizarreBrigade.Core;
using BizarreBrigade.Gameplay;
using BizarreBrigade.Gameplay.Modules;
using UnityEditor;
using UnityEngine;

namespace BizarreBrigade.Editor
{
    /// <summary>
    /// High-freedom Modular Content Authoring Studio:
    /// - Visual authoring for Characters, Companions, Enemies, Items, Waves, Custom Currencies, and Custom Stats.
    /// - Reflection-driven Behavior Module slot editor (auto-discovers all [AbilityModule] classes).
    /// - One-click C# AbilityModule script scaffolder for instant zero-boilerplate expansion.
    /// </summary>
    public sealed class ContentStudioWindow : EditorWindow
    {
        private enum StudioTab { Characters, Companions, Enemies, Items, Waves, RegistryAndCode }

        private StudioTab _tab = StudioTab.Characters;
        private readonly List<CharacterConfigDto> _characters = new List<CharacterConfigDto>();
        private readonly List<CompanionConfigDto> _companions = new List<CompanionConfigDto>();
        private readonly List<ItemConfigDto> _items = new List<ItemConfigDto>();
        private readonly List<EnemyConfigDto> _enemies = new List<EnemyConfigDto>();
        private readonly List<WaveConfigDto> _waves = new List<WaveConfigDto>();
        private readonly List<CurrencyConfigDto> _currencies = new List<CurrencyConfigDto>();
        private readonly List<StatConfigDto> _customStats = new List<StatConfigDto>();

        private int _selectedCharIdx;
        private int _selectedCompanionIdx;
        private int _selectedEnemyIdx;
        private int _selectedItemIdx;
        private int _selectedWaveIdx;
        private int _addModulePickerIdx;
        private Vector2 _listScroll;
        private Vector2 _detailScroll;
        private string _statusMessage = "就绪：支持自由新增基础货币、特化属性、角色与可插拔行为积木。";
        private MessageType _statusType = MessageType.Info;

        // C# Module Scaffolder fields
        private string _scaffClassName = "CustomPulseModule";
        private string _scaffModuleId = "custom_pulse";
        private string _scaffDisplayName = "自定义脉冲";
        private ModuleCategory _scaffCategory = ModuleCategory.Attack;
        private string _scaffParamKey = "power";
        private string _scaffParamLabel = "效果强度";
        private float _scaffParamDefault = 1.5f;

        [MenuItem("BizarreBrigade/Tools/模板化内容工坊 (Content Studio)")]
        public static void OpenStudio()
        {
            var win = GetWindow<ContentStudioWindow>("Content Studio");
            win.minSize = new Vector2(920f, 600f);
            win.LoadConfigs();
            win.Show();
        }

        private void OnEnable() => LoadConfigs();

        private void LoadConfigs()
        {
            ConfigDatabase.ClearCache();
            AbilityModuleRegistry.Refresh();
            var db = ConfigDatabase.LoadFromDirectory(ConfigDatabase.DefaultConfigDirectory);

            _characters.Clear();
            _characters.AddRange(db.Characters);
            _companions.Clear();
            _companions.AddRange(db.Companions);
            _items.Clear();
            _items.AddRange(db.Items);
            _enemies.Clear();
            _enemies.AddRange(db.Enemies);
            _waves.Clear();
            _waves.AddRange(db.Waves);
            _currencies.Clear();
            _currencies.AddRange(db.Currencies);
            _customStats.Clear();
            _customStats.AddRange(db.CustomStats);

            _selectedCharIdx = Mathf.Clamp(_selectedCharIdx, 0, Mathf.Max(0, _characters.Count - 1));
            _selectedCompanionIdx = Mathf.Clamp(_selectedCompanionIdx, 0, Mathf.Max(0, _companions.Count - 1));
            _selectedEnemyIdx = Mathf.Clamp(_selectedEnemyIdx, 0, Mathf.Max(0, _enemies.Count - 1));
            _selectedItemIdx = Mathf.Clamp(_selectedItemIdx, 0, Mathf.Max(0, _items.Count - 1));
            _selectedWaveIdx = Mathf.Clamp(_selectedWaveIdx, 0, Mathf.Max(0, _waves.Count - 1));
        }

        private void SaveAndValidate()
        {
            ConfigDatabase.SaveAll(
                ConfigDatabase.DefaultConfigDirectory,
                _companions, _items, _enemies, _waves,
                _characters, _currencies, _customStats);
            AssetDatabase.Refresh();

            if (ConfigValidatorWindow.RunAllChecks(out var errors, out var passes))
            {
                _statusType = MessageType.Info;
                _statusMessage = $"保存成功！通过全部 {passes.Count} 项 QA 校验（主角 {_characters.Count} | 旅伴 {_companions.Count} | 货币 {_currencies.Count} | 特化属性 {_customStats.Count} | 积木 {AbilityModuleRegistry.All.Count}）。";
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
                case StudioTab.Characters: DrawCharactersTab(); break;
                case StudioTab.Companions: DrawCompanionsTab(); break;
                case StudioTab.Enemies: DrawEnemiesTab(); break;
                case StudioTab.Items: DrawItemsTab(); break;
                case StudioTab.Waves: DrawWavesTab(); break;
                case StudioTab.RegistryAndCode: DrawRegistryAndScaffolderTab(); break;
            }
            EditorGUILayout.EndHorizontal();
        }

        private void DrawTopToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            _tab = (StudioTab)GUILayout.Toolbar((int)_tab,
                new[] { "主角工坊", "旅伴积木", "怪物工坊", "遗物词条", "波次配置", "货币/属性/脚本生成" },
                EditorStyles.toolbarButton);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("重新读取", EditorStyles.toolbarButton, GUILayout.Width(80)))
            {
                LoadConfigs();
                _statusType = MessageType.Info;
                _statusMessage = "已重新载入全部 JSON 注册表并刷新反射模块列表。";
            }
            if (GUILayout.Button("保存并执行 QA 校验", EditorStyles.toolbarButton, GUILayout.Width(150)))
            {
                SaveAndValidate();
            }
            EditorGUILayout.EndHorizontal();
        }

        // --- TAB 0: CHARACTERS ---
        private void DrawCharactersTab()
        {
            DrawLeftListPane(
                _characters.Select(ch => $"{ch.displayName} ({ch.id})").ToList(),
                ref _selectedCharIdx,
                () =>
                {
                    if (GUILayout.Button("+ 模块化新主角模板", GUILayout.Height(24))) CreateCharacterTemplate("modular");
                    if (GUILayout.Button("+ 孤狼动作特化模板", GUILayout.Height(24))) CreateCharacterTemplate("solo");
                });

            _detailScroll = EditorGUILayout.BeginScrollView(_detailScroll);
            if (_selectedCharIdx >= 0 && _selectedCharIdx < _characters.Count)
            {
                var ch = _characters[_selectedCharIdx];
                DrawSpritePreview(ch.spriteKind);
                ch.id = EditorGUILayout.TextField("唯一 ID", ch.id);
                ch.displayName = EditorGUILayout.TextField("角色名称", ch.displayName);
                EditorGUILayout.LabelField("流派简介");
                ch.subtitle = EditorGUILayout.TextArea(ch.subtitle, GUILayout.Height(38));
                ch.spriteKind = DrawEnumDropdown("像素外观", ch.spriteKind, PixelSpriteKind.Hero).ToString();
                ch.colorHex = DrawColorHexField("主题色", ch.colorHex);
                ch.disableAutoAttack = EditorGUILayout.Toggle("禁用默认普攻", ch.disableAutoAttack);
                ch.shareStatsToCompanions = EditorGUILayout.Toggle("属性共享给旅伴", ch.shareStatsToCompanions);
                if (ch.shareStatsToCompanions) ch.shareRatio = EditorGUILayout.Slider("共享比例", ch.shareRatio, 0f, 1.5f);
                ch.starterCompanionId = EditorGUILayout.TextField("开局赠送旅伴 ID (可空)", ch.starterCompanionId);

                EditorGUILayout.Space(6);
                ch.lockedStats = DrawModifierListEditor("锁定属性 (如袋袋锁 MoveSpeed = 0)", ch.lockedStats);
                EditorGUILayout.Space(6);
                ch.modifiers = DrawModifierListEditor("初始属性加成 (含自定义特化属性)", ch.modifiers);
                EditorGUILayout.Space(6);
                ch.modules = DrawModulesSlotEditor(ch.modules);

                GUILayout.Space(12);
                DrawDeleteButton("删除当前主角", () => _characters.RemoveAt(_selectedCharIdx), ref _selectedCharIdx, _characters.Count);
            }
            EditorGUILayout.EndScrollView();
        }

        private void CreateCharacterTemplate(string kind)
        {
            string idx = (_characters.Count + 1).ToString();
            var dto = kind == "solo"
                ? new CharacterConfigDto
                {
                    id = $"SoloHero_{idx}", displayName = $"孤狼试炼者_{idx}",
                    subtitle = "高机动动作向 · 每杀怪永久叠加特化属性", spriteKind = "Hero", colorHex = "#FF6B6B",
                    lockedStats = Array.Empty<ItemModifierDto>(),
                    modifiers = new[]
                    {
                        new ItemModifierDto { stat = "MoveSpeed", type = "Percent", value = 0.2f },
                        new ItemModifierDto { stat = "CritRate", type = "Percent", value = 0.15f }
                    },
                    modules = new[] { AbilityModuleRegistry.CreateDefaultConfig("on_kill_stack") }
                }
                : new CharacterConfigDto
                {
                    id = $"CustomHero_{idx}", displayName = $"自定义主角_{idx}",
                    subtitle = "自由拼装专属攻击与被动积木", spriteKind = "Hero", colorHex = "#4CE0FF",
                    lockedStats = Array.Empty<ItemModifierDto>(),
                    modifiers = new[] { new ItemModifierDto { stat = "anomaly_mastery", type = "Percent", value = 0.25f } },
                    modules = new[] { AbilityModuleRegistry.CreateDefaultConfig("fan_spread") }
                };
            _characters.Add(dto);
            _selectedCharIdx = _characters.Count - 1;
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
                    if (GUILayout.Button("+ 远程连锁闪电模板", GUILayout.Height(24))) CreateCompanionFromTemplate("lightning");
                    if (GUILayout.Button("+ 经济产自定义币模板", GUILayout.Height(24))) CreateCompanionFromTemplate("economy");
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
                c.launchEffect = DrawEnumDropdown("默认敲飞技 (无敲飞积木时兜底)", c.launchEffect, LaunchEffectType.WhirlwindSlash).ToString();
                c.spriteKind = DrawEnumDropdown("像素精灵图", c.spriteKind, PixelSpriteKind.CompJungle).ToString();
                c.currencyId = DrawCurrencyDropdown("购买货币 (含自定义货币)", c.EffectiveCurrencyId);
                c.currency = ShopLogic.ToCurrencyType(c.currencyId).ToString();
                c.isBlackMarket = EditorGUILayout.Toggle("黑市专属", c.isBlackMarket);
                c.basePrice = EditorGUILayout.IntField("基础价格", c.basePrice);
                c.colorHex = DrawColorHexField("主题色", c.colorHex);

                c.isRanged = EditorGUILayout.Toggle("远程走位倾向 (true=风筝)", c.isRanged);
                c.baseDamage = EditorGUILayout.FloatField("基础伤害", c.baseDamage);
                c.baseCooldown = EditorGUILayout.FloatField("攻击冷却 (秒)", c.baseCooldown);

                DrawTagCheckboxes(c);
                EditorGUILayout.Space(6);
                c.modules = DrawModulesSlotEditor(c.modules);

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
                "lightning" => new CompanionConfigDto
                {
                    id = $"comp_thunder_{suffix}", displayName = $"闪电法灵_{suffix}",
                    description = "[灵能] 攻击发射连锁闪电\n敲飞释放螺旋弹幕", basePrice = 24, colorHex = "#66D9FF",
                    tags = new[] { "Psychic" }, element = "Electric", baseDamage = 9f, baseCooldown = 1.0f,
                    isRanged = true, launchEffect = "ArcaneNova", spriteKind = "CompFox",
                    currency = "Gold", currencyId = "gold", isBlackMarket = false,
                    modules = new[] { AbilityModuleRegistry.CreateDefaultConfig("chain_lightning") }
                },
                "economy" => new CompanionConfigDto
                {
                    id = $"comp_void_miner_{suffix}", displayName = $"晶核矿工_{suffix}",
                    description = "[经济系] 每 8 秒掉落 1 颗空洞晶核", basePrice = 22, colorHex = "#C86BFF",
                    tags = new[] { "Economy" }, element = "Electric", baseDamage = 8f, baseCooldown = 99f,
                    isRanged = false, launchEffect = "StandardBump", spriteKind = "CompTV",
                    currency = "Gold", currencyId = "gold", isBlackMarket = false,
                    modules = new[]
                    {
                        new AbilityModuleConfigDto
                        {
                            moduleId = "periodic_drop_currency",
                            parameters = new[]
                            {
                                new ModuleParamDto { key = "interval", value = 8f, textValue = "" },
                                new ModuleParamDto { key = "amount", value = 1f, textValue = "" },
                                new ModuleParamDto { key = "currencyId", value = 0f, textValue = "void_token" }
                            }
                        }
                    }
                },
                "blackmarket" => new CompanionConfigDto
                {
                    id = $"bm_unit_{suffix}", displayName = $"新黑市旅伴_{suffix}",
                    description = "[黑市/深渊] 晶核或钻石兑换强力单位", basePrice = 2, colorHex = "#8C38D9",
                    tags = new[] { "Psychic", "Curse" }, element = "Ether", baseDamage = 15f, baseCooldown = 0.8f,
                    isRanged = false, launchEffect = "WhirlwindSlash", spriteKind = "CompShadow",
                    currency = "Diamond", currencyId = "diamond", isBlackMarket = true,
                    modules = new[] { AbilityModuleRegistry.CreateDefaultConfig("piercing_laser") }
                },
                _ => new CompanionConfigDto
                {
                    id = $"comp_warrior_{suffix}", displayName = $"新近战剑士_{suffix}",
                    description = "[原始人/剑士] 近战模板 + 敲飞旋风斩", basePrice = 18, colorHex = "#F28C40",
                    tags = new[] { "Primitive", "Blade" }, element = "Physical", baseDamage = 11f, baseCooldown = 1.0f,
                    isRanged = false, launchEffect = "WhirlwindSlash", spriteKind = "CompJungle",
                    currency = "Gold", currencyId = "gold", isBlackMarket = false,
                    modules = new[] { AbilityModuleRegistry.CreateDefaultConfig("melee_cleave") }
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
                e.hpBase = EditorGUILayout.FloatField("基础血量", e.hpBase);
                e.hpPerWave = EditorGUILayout.FloatField("线性成长", e.hpPerWave);
                e.hpPerWaveSq = EditorGUILayout.FloatField("平方成长", e.hpPerWaveSq);
                e.speedBase = EditorGUILayout.FloatField("基础移速", e.speedBase);
                e.speedPerWave = EditorGUILayout.FloatField("波次移速成长", e.speedPerWave);
                e.contactDamageBase = EditorGUILayout.FloatField("基础碰撞伤", e.contactDamageBase);
                e.contactDamagePerWave = EditorGUILayout.FloatField("波次伤害成长", e.contactDamagePerWave);

                EditorGUILayout.HelpBox(
                    $"【实时曲线预览】  Wave 1: {e.EvaluateHP(1)} HP / 伤 {e.EvaluateContactDamage(1):F1}   |   " +
                    $"Wave 5: {e.EvaluateHP(5)} HP / 伤 {e.EvaluateContactDamage(5):F1}   |   " +
                    $"Wave 10: {e.EvaluateHP(10)} HP / 伤 {e.EvaluateContactDamage(10):F1}",
                    MessageType.None);

                e.radius = EditorGUILayout.FloatField("碰撞半径", e.radius);
                e.scale = EditorGUILayout.FloatField("渲染缩放", e.scale);
                e.maxDaze = EditorGUILayout.FloatField("失衡上限", e.maxDaze);
                e.frontDamageReduction = EditorGUILayout.Slider("正面护盾减伤", e.frontDamageReduction, 0f, 0.9f);
                e.attackCooldown = EditorGUILayout.FloatField("技能/读条冷却", e.attackCooldown);
                e.projectileSpeed = EditorGUILayout.FloatField("弹速/冲锋速/爆圈", e.projectileSpeed);
                e.minWave = EditorGUILayout.IntField("最早出现波次", e.minWave);
                e.spawnWeight = EditorGUILayout.IntField("刷怪权重", e.spawnWeight);
                e.rewardScore = EditorGUILayout.IntField("击杀得分", e.rewardScore);
                e.bountyDiamonds = EditorGUILayout.IntField("悬赏钻石数", e.bountyDiamonds);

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
                    if (GUILayout.Button("+ 黑市/自定义币遗物模板", GUILayout.Height(24))) CreateItemFromTemplate(true);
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
                item.currencyId = DrawCurrencyDropdown("购买货币 (含自定义货币)", item.EffectiveCurrencyId);
                item.currency = ShopLogic.ToCurrencyType(item.currencyId).ToString();
                item.isBlackMarket = EditorGUILayout.Toggle("黑市专属", item.isBlackMarket);
                item.basePrice = EditorGUILayout.IntField("基础价格", item.basePrice);
                item.colorHex = DrawColorHexField("主题色", item.colorHex);

                EditorGUILayout.Space(8);
                item.modifiers = DrawModifierListEditor("属性词条列表 (内置 + 自定义特化属性)", item.modifiers);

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
                    description = "[黑市] 使用空洞晶核/钻石购买的高回报遗物", basePrice = 2,
                    colorHex = "#C86BFF", spriteKind = "ItemDemonPact", currency = "Custom", currencyId = "void_token", isBlackMarket = true,
                    modifiers = new[] { new ItemModifierDto { stat = "anomaly_mastery", type = "Percent", value = 0.35f } }
                }
                : new ItemConfigDto
                {
                    id = $"item_relic_{suffix}", displayName = $"新遗物_{suffix}",
                    description = "伤害 +15%\n异常精通 +15%", basePrice = 20,
                    colorHex = "#F28C40", spriteKind = "ItemBadge", currency = "Gold", currencyId = "gold", isBlackMarket = false,
                    modifiers = new[]
                    {
                        new ItemModifierDto { stat = "DamagePct", type = "Percent", value = 0.15f },
                        new ItemModifierDto { stat = "anomaly_mastery", type = "Percent", value = 0.15f }
                    }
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
                w.eliteTime = EditorGUILayout.FloatField("精英登场时间", w.eliteTime);

                EditorGUILayout.Space(8);
                EditorGUILayout.LabelField("本波随机刷怪池", EditorStyles.boldLabel);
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

        // --- TAB 5: REGISTRIES (CURRENCIES + CUSTOM STATS) + C# MODULE SCAFFOLDER ---
        private void DrawRegistryAndScaffolderTab()
        {
            _detailScroll = EditorGUILayout.BeginScrollView(_detailScroll);

            // Section 1: Custom Currencies
            EditorGUILayout.LabelField("1. 开放基础货币注册表 (currencies.json — 保存后 HUD 与商店自动识别)", EditorStyles.boldLabel);
            for (int i = 0; i < _currencies.Count; i++)
            {
                var c = _currencies[i];
                EditorGUILayout.BeginHorizontal("box");
                c.id = EditorGUILayout.TextField(c.id, GUILayout.Width(130));
                c.displayName = EditorGUILayout.TextField(c.displayName, GUILayout.Width(120));
                c.colorHex = DrawColorHexField("", c.colorHex, 70f);
                c.showInHud = EditorGUILayout.ToggleLeft("HUD显示", c.showInHud, GUILayout.Width(80));
                c.isSacrifice = EditorGUILayout.ToggleLeft("献祭类", c.isSacrifice, GUILayout.Width(70));
                if (_currencies.Count > 1 && GUILayout.Button("删", GUILayout.Width(32))) { _currencies.RemoveAt(i); i--; }
                EditorGUILayout.EndHorizontal();
            }
            if (GUILayout.Button("+ 新增基础货币", GUILayout.Width(160), GUILayout.Height(24)))
            {
                _currencies.Add(new CurrencyConfigDto { id = $"token_{_currencies.Count + 1}", displayName = "新代币", colorHex = "#59FFA6", showInHud = true });
            }

            EditorGUILayout.Space(12);
            // Section 2: Custom Specialized Stats
            EditorGUILayout.LabelField("2. 开放特化属性注册表 (stats.json — 保存后自动接入 StatContainer 与 K 键详情面板)", EditorStyles.boldLabel);
            for (int i = 0; i < _customStats.Count; i++)
            {
                var s = _customStats[i];
                EditorGUILayout.BeginHorizontal("box");
                s.id = EditorGUILayout.TextField(s.id, GUILayout.Width(140));
                s.displayName = EditorGUILayout.TextField(s.displayName, GUILayout.Width(110));
                s.baseValue = EditorGUILayout.FloatField("初值", s.baseValue, GUILayout.Width(110));
                s.minValue = EditorGUILayout.FloatField("下限", s.minValue, GUILayout.Width(110));
                s.maxValue = EditorGUILayout.FloatField("上限", s.maxValue, GUILayout.Width(110));
                s.isPercent = EditorGUILayout.ToggleLeft("百分比", s.isPercent, GUILayout.Width(65));
                s.showInPanel = EditorGUILayout.ToggleLeft("K面板", s.showInPanel, GUILayout.Width(65));
                if (GUILayout.Button("删", GUILayout.Width(32))) { _customStats.RemoveAt(i); i--; }
                EditorGUILayout.EndHorizontal();
            }
            if (GUILayout.Button("+ 新增特化属性", GUILayout.Width(160), GUILayout.Height(24)))
            {
                _customStats.Add(new StatConfigDto { id = $"custom_stat_{_customStats.Count + 1}", displayName = "新特化属性", minValue = 0f, maxValue = 10f, isPercent = true, showInPanel = true });
            }

            EditorGUILayout.Space(16);
            // Section 3: C# Module Script Scaffolder
            EditorGUILayout.LabelField("3. 自动化 C# 机制积木脚本生成器 (生成后编译即自动出现在主角/旅伴积木下拉框)", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical("box");
            _scaffClassName = EditorGUILayout.TextField("C# 类名 (须以 Module 结尾)", _scaffClassName);
            _scaffModuleId = EditorGUILayout.TextField("模块唯一 ID (moduleId)", _scaffModuleId);
            _scaffDisplayName = EditorGUILayout.TextField("中文显示名", _scaffDisplayName);
            _scaffCategory = (ModuleCategory)EditorGUILayout.EnumPopup("模块分类", _scaffCategory);
            _scaffParamKey = EditorGUILayout.TextField("示例参数 Key", _scaffParamKey);
            _scaffParamLabel = EditorGUILayout.TextField("示例参数显示名", _scaffParamLabel);
            _scaffParamDefault = EditorGUILayout.FloatField("示例参数默认值", _scaffParamDefault);

            if (GUILayout.Button("一键生成可编译 C# 积木模块脚本", GUILayout.Height(30)))
            {
                GenerateModuleScript();
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.EndScrollView();
        }

        private void GenerateModuleScript()
        {
            string safeClass = string.IsNullOrWhiteSpace(_scaffClassName) ? "CustomAbilityModule" : _scaffClassName.Trim();
            string dir = "Assets/_Project/Scripts/Gameplay/Modules";
            Directory.CreateDirectory(dir);
            string filePath = Path.Combine(dir, $"{safeClass}.cs");
            if (File.Exists(filePath))
            {
                _statusType = MessageType.Error;
                _statusMessage = $"生成失败：脚本 {filePath} 已存在！";
                return;
            }

            string hookMethod = _scaffCategory switch
            {
                ModuleCategory.Attack => "public override bool TryExecuteAttack(AbilityContext ctx)\n        {\n            if (ctx.TargetEnemy == null) return false;\n            float val = ctx.Config.GetFloat(\"" + _scaffParamKey + "\", " + _scaffParamDefault + "f);\n            ModuleCombatHelper.DealResolvedDamage(ctx.TargetEnemy, ctx.BaseDamage * val, ctx.CritRate, ctx.CritDamage, ctx.OwnerTransform.position);\n            return true;\n        }",
                ModuleCategory.Launch => "public override bool TryExecuteLaunchTick(AbilityContext ctx)\n        {\n            // 在被 J 敲飞期间每帧调用\n            return false;\n        }",
                ModuleCategory.Trigger => "public override void OnKillEnemy(AbilityContext ctx, EnemyAgent killed)\n        {\n            float val = ctx.Config.GetFloat(\"" + _scaffParamKey + "\", " + _scaffParamDefault + "f);\n            // TODO: 编写击杀/事件触发逻辑\n        }",
                _ => "public override void OnTick(AbilityContext ctx)\n        {\n            float val = ctx.Config.GetFloat(\"" + _scaffParamKey + "\", " + _scaffParamDefault + "f);\n            // TODO: 编写每帧被动逻辑\n        }"
            };

            string code = $@"using BizarreBrigade.Core;
using UnityEngine;

namespace BizarreBrigade.Gameplay.Modules
{{
    [AbilityModule(""{_scaffModuleId}"", ""{_scaffDisplayName}"", ModuleCategory.{_scaffCategory}, ""由 Content Studio 自动生成的扩展积木模块"")]
    [ModuleParam(""{_scaffParamKey}"", ""{_scaffParamLabel}"", ModuleParamType.Float, {_scaffParamDefault}f)]
    public sealed class {safeClass} : AbilityModuleBase
    {{
        {hookMethod}
    }}
}}
";
            File.WriteAllText(filePath, code);
            AssetDatabase.Refresh();
            _statusType = MessageType.Info;
            _statusMessage = $"已自动生成模块脚本 {filePath}，待 Unity 编译完成后即可直接在角色/旅伴积木下拉框挂载！";
        }

        // --- MODULAR UI HELPERS ---
        private AbilityModuleConfigDto[] DrawModulesSlotEditor(AbilityModuleConfigDto[] rawModules)
        {
            var list = rawModules != null ? new List<AbilityModuleConfigDto>(rawModules) : new List<AbilityModuleConfigDto>();
            var allMeta = AbilityModuleRegistry.All;

            EditorGUILayout.LabelField($"行为积木插槽 ({list.Count} 个 — 通过反射自动读取所有 [AbilityModule])", EditorStyles.boldLabel);
            for (int i = 0; i < list.Count; i++)
            {
                var mod = list[i];
                var meta = AbilityModuleRegistry.GetMetadata(mod.moduleId);
                string header = meta != null ? $"[{meta.Category}] {meta.DisplayName} ({meta.ModuleId})" : $"[未识别模块] {mod.moduleId}";

                EditorGUILayout.BeginVertical("box");
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(header, EditorStyles.boldLabel);
                if (GUILayout.Button("移除积木", GUILayout.Width(72)))
                {
                    list.RemoveAt(i);
                    i--;
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.EndVertical();
                    continue;
                }
                EditorGUILayout.EndHorizontal();

                if (meta != null)
                {
                    EditorGUILayout.LabelField(meta.Description, EditorStyles.miniLabel);
                    mod.parameters = SyncAndDrawModuleParams(meta, mod.parameters);
                }
                EditorGUILayout.EndVertical();
            }

            if (allMeta.Count > 0)
            {
                EditorGUILayout.BeginHorizontal();
                string[] options = allMeta.Select(m => $"[{m.Category}] {m.DisplayName} ({m.ModuleId})").ToArray();
                _addModulePickerIdx = Mathf.Clamp(_addModulePickerIdx, 0, options.Length - 1);
                _addModulePickerIdx = EditorGUILayout.Popup(_addModulePickerIdx, options);
                if (GUILayout.Button("+ 挂载行为积木", GUILayout.Width(130), GUILayout.Height(22)))
                {
                    list.Add(AbilityModuleRegistry.CreateDefaultConfig(allMeta[_addModulePickerIdx].ModuleId));
                }
                EditorGUILayout.EndHorizontal();
            }
            return list.ToArray();
        }

        private ModuleParamDto[] SyncAndDrawModuleParams(AbilityModuleMetadata meta, ModuleParamDto[] existing)
        {
            var map = new Dictionary<string, ModuleParamDto>(StringComparer.OrdinalIgnoreCase);
            if (existing != null)
            {
                for (int i = 0; i < existing.Length; i++) map[existing[i].key] = existing[i];
            }

            var result = new ModuleParamDto[meta.Params.Count];
            for (int i = 0; i < meta.Params.Count; i++)
            {
                var pMeta = meta.Params[i];
                if (!map.TryGetValue(pMeta.Key, out var dto))
                {
                    dto = new ModuleParamDto { key = pMeta.Key, value = pMeta.DefaultValue, textValue = pMeta.DefaultText ?? "" };
                }

                switch (pMeta.ParamType)
                {
                    case ModuleParamType.Int:
                        dto.value = EditorGUILayout.IntField(pMeta.Label, Mathf.RoundToInt(dto.value));
                        break;
                    case ModuleParamType.Bool:
                        bool b = EditorGUILayout.Toggle(pMeta.Label, dto.value > 0.5f);
                        dto.value = b ? 1f : 0f;
                        break;
                    case ModuleParamType.CurrencyId:
                        dto.textValue = DrawCurrencyDropdown(pMeta.Label, string.IsNullOrEmpty(dto.textValue) ? "gold" : dto.textValue);
                        break;
                    case ModuleParamType.StatKey:
                        dto.textValue = DrawStatKeyDropdown(pMeta.Label, string.IsNullOrEmpty(dto.textValue) ? "DamagePct" : dto.textValue);
                        break;
                    default:
                        dto.value = EditorGUILayout.FloatField(pMeta.Label, dto.value);
                        break;
                }
                result[i] = dto;
            }
            return result;
        }

        private ItemModifierDto[] DrawModifierListEditor(string title, ItemModifierDto[] rawMods)
        {
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            var list = rawMods != null ? new List<ItemModifierDto>(rawMods) : new List<ItemModifierDto>();
            for (int i = 0; i < list.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                list[i].stat = DrawStatKeyDropdown("", list[i].stat);
                list[i].type = DrawEnumDropdown(GUIContent.none, list[i].type, ModifierType.Percent).ToString();
                list[i].value = EditorGUILayout.FloatField(list[i].value, GUILayout.Width(72));
                if (GUILayout.Button("删", GUILayout.Width(32))) { list.RemoveAt(i); i--; }
                EditorGUILayout.EndHorizontal();
            }
            if (GUILayout.Button($"+ 添加一条 ({title.Split(' ')[0]})", GUILayout.Height(22)))
            {
                list.Add(new ItemModifierDto { stat = "DamagePct", type = "Percent", value = 0.15f });
            }
            return list.ToArray();
        }

        private string DrawCurrencyDropdown(string label, string currentId)
        {
            if (_currencies.Count == 0) return EditorGUILayout.TextField(label, currentId);
            string[] ids = _currencies.Select(c => c.id).ToArray();
            string[] labels = _currencies.Select(c => $"{c.displayName} ({c.id})").ToArray();
            int idx = Mathf.Max(0, Array.FindIndex(ids, x => string.Equals(x, currentId, StringComparison.OrdinalIgnoreCase)));
            idx = string.IsNullOrEmpty(label) ? EditorGUILayout.Popup(idx, labels) : EditorGUILayout.Popup(label, idx, labels);
            return ids[idx];
        }

        private string DrawStatKeyDropdown(string label, string currentStat)
        {
            var keys = new List<string>(Enum.GetNames(typeof(StatType)));
            var labels = new List<string>(keys);
            foreach (var cs in _customStats)
            {
                keys.Add(cs.id);
                labels.Add($"[自定义] {cs.displayName} ({cs.id})");
            }
            int idx = Mathf.Max(0, keys.FindIndex(k => string.Equals(k, currentStat, StringComparison.OrdinalIgnoreCase)));
            idx = string.IsNullOrEmpty(label) ? EditorGUILayout.Popup(idx, labels.ToArray()) : EditorGUILayout.Popup(label, idx, labels.ToArray());
            return keys[idx];
        }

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

        private static string DrawColorHexField(string label, string currentHex, float width = 0f)
        {
            if (!ColorUtility.TryParseHtmlString(currentHex, out Color col)) col = Color.white;
            Color next = width > 0f
                ? EditorGUILayout.ColorField(GUIContent.none, col, true, false, false, GUILayout.Width(width))
                : EditorGUILayout.ColorField(label, col);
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
