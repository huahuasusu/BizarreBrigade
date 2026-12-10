using System;
using System.Collections.Generic;
using BizarreBrigade.Core;
using BizarreBrigade.Gameplay;
using BizarreBrigade.Gameplay.Modules;
using UnityEditor;
using UnityEngine;

namespace BizarreBrigade.Editor
{
    /// <summary>
    /// Editor QA tool (GDD TC-09) that validates catalog entries, prefabs, and scene setup
    /// to catch designer misconfigurations before runtime or build.
    /// </summary>
    public sealed class ConfigValidatorWindow : EditorWindow
    {
        private readonly List<string> _errors = new List<string>();
        private readonly List<string> _passes = new List<string>();
        private Vector2 _scroll;

        [MenuItem("BizarreBrigade/QA/Validate Project Configs")]
        public static void OpenAndValidate()
        {
            var win = GetWindow<ConfigValidatorWindow>("QA Config Validator");
            win.RunValidation();
            win.Show();
        }

        private void OnEnable()
        {
            RunValidation();
        }

        public static bool RunAllChecks(out List<string> errors, out List<string> passes)
        {
            var tempWin = CreateInstance<ConfigValidatorWindow>();
            try
            {
                tempWin.RunValidation();
                errors = new List<string>(tempWin._errors);
                passes = new List<string>(tempWin._passes);
                return errors.Count == 0;
            }
            finally
            {
                DestroyImmediate(tempWin);
            }
        }

        private void OnGUI()
        {
            GUILayout.Space(8);
            if (GUILayout.Button("重新校验全部配置 (Run Validation)", GUILayout.Height(32)))
            {
                RunValidation();
            }

            GUILayout.Space(8);
            EditorGUILayout.HelpBox($"通过项: {_passes.Count}   |   错误项: {_errors.Count}",
                _errors.Count > 0 ? MessageType.Error : MessageType.Info);

            _scroll = GUILayout.BeginScrollView(_scroll);
            foreach (string err in _errors)
            {
                EditorGUILayout.HelpBox(err, MessageType.Error);
            }
            foreach (string pass in _passes)
            {
                EditorGUILayout.LabelField($"[PASS] {pass}");
            }
            GUILayout.EndScrollView();
        }

        private void RunValidation()
        {
            _errors.Clear();
            _passes.Clear();

            ValidateJsonConfigs();
            ValidateCatalog();
            ValidatePrefab<EnemyAgent>("Assets/_Project/Prefabs/Enemy.prefab");
            ValidatePrefab<ProjectileAgent>("Assets/_Project/Prefabs/Projectile.prefab");
            ValidatePrefab<DropItem>("Assets/_Project/Prefabs/Coin.prefab");
            ValidateShaderAndScene();
        }

        private void ValidateJsonConfigs()
        {
            ConfigDatabase.ClearCache();
            AbilityModuleRegistry.Refresh();
            var db = ConfigDatabase.LoadFromDirectory(ConfigDatabase.DefaultConfigDirectory);
            int beforeCount = _errors.Count;

            for (int i = 0; i < db.ValidationErrors.Count; i++)
            {
                _errors.Add(db.ValidationErrors[i]);
            }

            foreach (var ch in db.Characters)
            {
                if (!Enum.TryParse<PixelSpriteKind>(ch.spriteKind, out _))
                    _errors.Add($"[characters.json] {ch.id} 无效精灵枚举: {ch.spriteKind}");
                ValidateModuleConfigs("characters.json", ch.id, ch.modules);
            }

            foreach (var c in db.Companions)
            {
                if (!Enum.TryParse<PixelSpriteKind>(c.spriteKind, out _))
                    _errors.Add($"[companions.json] {c.id} 无效精灵枚举: {c.spriteKind}");
                if (!Enum.TryParse<LaunchEffectType>(c.launchEffect, out _))
                    _errors.Add($"[companions.json] {c.id} 无效敲飞效果枚举: {c.launchEffect}");
                ValidateModuleConfigs("companions.json", c.id, c.modules);
            }
            foreach (var item in db.Items)
            {
                if (!Enum.TryParse<PixelSpriteKind>(item.spriteKind, out _))
                    _errors.Add($"[items.json] {item.id} 无效精灵枚举: {item.spriteKind}");
            }
            foreach (var e in db.Enemies)
            {
                if (!Enum.TryParse<PixelSpriteKind>(e.spriteKind, out _))
                    _errors.Add($"[enemies.json] {e.id} 无效精灵枚举: {e.spriteKind}");
            }

            if (_errors.Count == beforeCount)
            {
                _passes.Add($"JSON 7表联动 & 反射模块校验通过（货币 {db.Currencies.Count} | 自定义属性 {db.CustomStats.Count} | 主角 {db.Characters.Count} | 旅伴 {db.Companions.Count} | 遗物 {db.Items.Count} | 敌人 {db.Enemies.Count} | 波次 {db.Waves.Count} | 注册积木 {AbilityModuleRegistry.All.Count}）");
            }
        }

        private void ValidateModuleConfigs(string fileName, string ownerId, AbilityModuleConfigDto[] modules)
        {
            if (modules == null) return;
            for (int i = 0; i < modules.Length; i++)
            {
                var m = modules[i];
                if (!AbilityModuleRegistry.IsRegistered(m.moduleId))
                {
                    _errors.Add($"[{fileName}] {ownerId} 引用了未注册的积木模块 ID: {m.moduleId}");
                }
            }
        }

        private void ValidateShaderAndScene()
        {
            Shader flashShader = Resources.Load<Shader>("Shaders/SpriteHitFlash") ?? Shader.Find("BizarreBrigade/SpriteHitFlash");
            if (flashShader == null)
            {
                _errors.Add("[TA/Shader] 缺失核心受击闪白着色器 BizarreBrigade/SpriteHitFlash");
            }
            else if (!flashShader.isSupported)
            {
                _errors.Add("[TA/Shader] SpriteHitFlash 在当前平台不被支持");
            }
            else
            {
                _passes.Add("TA 着色器校验通过 (BizarreBrigade/SpriteHitFlash 已加载且受支持)");
            }

            const string arenaPath = "Assets/_Project/Scenes/CombatArena.unity";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(arenaPath) == null)
            {
                _errors.Add($"[Scene] 缺失主战斗场景: {arenaPath}");
            }
            else
            {
                _passes.Add($"主场景资产校验通过 ({arenaPath})");
            }
        }

        private void ValidateCatalog()
        {
            var tempGo = new GameObject("TempValidator_CompanionMgr");
            var mgr = tempGo.AddComponent<CompanionManager>();
            mgr.Initialize(null, null, null);

            var seenIds = new HashSet<string>();
            int issueCount = 0;

            foreach (var entry in mgr.Catalog)
            {
                if (string.IsNullOrWhiteSpace(entry.Id))
                {
                    _errors.Add("[Catalog] 存在空 ID 的商品条目");
                    issueCount++;
                }
                else if (!seenIds.Add(entry.Id))
                {
                    _errors.Add($"[Catalog] 重复的商品 ID: {entry.Id}");
                    issueCount++;
                }

                if (string.IsNullOrWhiteSpace(entry.DisplayName))
                {
                    _errors.Add($"[Catalog] {entry.Id} 缺少显示名称");
                    issueCount++;
                }
                if (entry.BasePrice <= 0)
                {
                    _errors.Add($"[Catalog] {entry.Id} 价格非法 ({entry.BasePrice} <= 0)");
                    issueCount++;
                }
                if (entry.IsCompanion && entry.BaseCooldown < 0.05f)
                {
                    _errors.Add($"[Catalog] 旅伴 {entry.Id} 攻击冷却过低 ({entry.BaseCooldown}s < 0.05s)");
                    issueCount++;
                }
                if (entry.IsCompanion && (entry.Tags == null || entry.Tags.Length == 0))
                {
                    _errors.Add($"[Catalog] 旅伴 {entry.Id} 未配置羁绊标签 (Tags)");
                    issueCount++;
                }
                if (entry.IsBlackMarket && entry.Currency == Core.CurrencyType.Gold)
                {
                    _errors.Add($"[Catalog] 黑市商品 {entry.Id} 错误地使用了普通金币作为货币");
                    issueCount++;
                }
            }

            DestroyImmediate(tempGo);
            if (issueCount == 0)
            {
                _passes.Add($"商品与旅伴配置校验通过（共 {seenIds.Count} 条，无空字段、重复 ID 或负价格）");
            }
        }

        private void ValidatePrefab<T>(string path) where T : Component
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                _errors.Add($"[Prefab] 缺失预制体: {path}");
                return;
            }
            if (prefab.GetComponent<T>() == null)
            {
                _errors.Add($"[Prefab] {path} 缺少核心组件 {typeof(T).Name}");
                return;
            }
            var sr = prefab.GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null)
            {
                _errors.Add($"[Prefab] {path} 缺少 SpriteRenderer 或未绑定 Sprite");
                return;
            }
            _passes.Add($"预制体 {path} 校验通过 ({typeof(T).Name} + Sprite 完整)");
        }
    }
}
