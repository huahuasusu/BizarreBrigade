using System;
using System.Collections.Generic;
using System.Reflection;
using BizarreBrigade.Core;
using UnityEngine;

namespace BizarreBrigade.Gameplay.Modules
{
    public enum ModuleCategory
    {
        Attack,
        Launch,
        Passive,
        Trigger
    }

    public enum ModuleParamType
    {
        Float,
        Int,
        Bool,
        StatKey,
        CurrencyId
    }

    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class AbilityModuleAttribute : Attribute
    {
        public string ModuleId { get; }
        public string DisplayName { get; }
        public ModuleCategory Category { get; }
        public string Description { get; }

        public AbilityModuleAttribute(string moduleId, string displayName, ModuleCategory category, string description)
        {
            ModuleId = moduleId;
            DisplayName = displayName;
            Category = category;
            Description = description;
        }
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
    public sealed class ModuleParamAttribute : Attribute
    {
        public string Key { get; }
        public string Label { get; }
        public ModuleParamType ParamType { get; }
        public float DefaultValue { get; }
        public string DefaultText { get; }

        public ModuleParamAttribute(string key, string label, ModuleParamType paramType, float defaultValue = 0f, string defaultText = "")
        {
            Key = key;
            Label = label;
            ParamType = paramType;
            DefaultValue = defaultValue;
            DefaultText = defaultText;
        }
    }

    public sealed class AbilityModuleMetadata
    {
        public string ModuleId { get; }
        public string DisplayName { get; }
        public ModuleCategory Category { get; }
        public string Description { get; }
        public Type ImplementationType { get; }
        public IReadOnlyList<ModuleParamAttribute> Params { get; }

        public AbilityModuleMetadata(AbilityModuleAttribute attr, Type type, ModuleParamAttribute[] parameters)
        {
            ModuleId = attr.ModuleId;
            DisplayName = attr.DisplayName;
            Category = attr.Category;
            Description = attr.Description;
            ImplementationType = type;
            Params = parameters ?? Array.Empty<ModuleParamAttribute>();
        }
    }

    /// <summary>
    /// Shared runtime execution context passed into pluggable AbilityModules.
    /// </summary>
    public sealed class AbilityContext
    {
        public Transform OwnerTransform;
        public PlayerController Player;
        public CompanionInstance Companion;
        public EnemyManager EnemyManager;
        public ProjectileManager ProjectileManager;
        public DropManager DropManager;
        public AbilityModuleConfigDto Config;
        public EnemyAgent TargetEnemy;
        public float BaseDamage;
        public float CritRate;
        public float CritDamage;
        public float DeltaTime;
        public bool HandledAttack;
        public bool HandledLaunch;
        public readonly Dictionary<string, float> State = new Dictionary<string, float>();

        public float GetState(string key, float fallback = 0f) =>
            State.TryGetValue(key, out float v) ? v : fallback;

        public void SetState(string key, float value) => State[key] = value;
    }

    public interface IAbilityModule
    {
        void OnTick(AbilityContext ctx);
        bool TryExecuteAttack(AbilityContext ctx);
        bool TryExecuteLaunchTick(AbilityContext ctx);
        void OnKillEnemy(AbilityContext ctx, EnemyAgent killed);
        void OnWaveEnd(AbilityContext ctx, ShopLogic shop);
        void OnCleanup(AbilityContext ctx);
    }

    public abstract class AbilityModuleBase : IAbilityModule
    {
        public virtual void OnTick(AbilityContext ctx) { }
        public virtual bool TryExecuteAttack(AbilityContext ctx) => false;
        public virtual bool TryExecuteLaunchTick(AbilityContext ctx) => false;
        public virtual void OnKillEnemy(AbilityContext ctx, EnemyAgent killed) { }
        public virtual void OnWaveEnd(AbilityContext ctx, ShopLogic shop) { }
        public virtual void OnCleanup(AbilityContext ctx) { }
    }

    public sealed class BoundModuleInstance
    {
        public IAbilityModule Module { get; }
        public AbilityContext Context { get; }

        public BoundModuleInstance(IAbilityModule module, AbilityContext context)
        {
            Module = module;
            Context = context;
        }
    }

    /// <summary>
    /// Auto-discovers all [AbilityModule] classes via reflection so adding a new C# module
    /// automatically wires Runtime, Content Studio UI, and QA validation without manual registration.
    /// </summary>
    public static class AbilityModuleRegistry
    {
        private static Dictionary<string, AbilityModuleMetadata> _byId;
        private static List<AbilityModuleMetadata> _all;

        public static IReadOnlyList<AbilityModuleMetadata> All
        {
            get
            {
                EnsureInitialized();
                return _all;
            }
        }

        public static void Refresh()
        {
            _byId = null;
            EnsureInitialized();
        }

        public static bool IsRegistered(string moduleId)
        {
            if (string.IsNullOrWhiteSpace(moduleId)) return false;
            EnsureInitialized();
            return _byId.ContainsKey(moduleId);
        }

        public static AbilityModuleMetadata GetMetadata(string moduleId)
        {
            if (string.IsNullOrWhiteSpace(moduleId)) return null;
            EnsureInitialized();
            return _byId.TryGetValue(moduleId, out var meta) ? meta : null;
        }

        public static IAbilityModule CreateInstance(string moduleId)
        {
            var meta = GetMetadata(moduleId);
            if (meta == null) return null;
            return Activator.CreateInstance(meta.ImplementationType) as IAbilityModule;
        }

        public static AbilityModuleConfigDto CreateDefaultConfig(string moduleId)
        {
            var meta = GetMetadata(moduleId);
            if (meta == null) return new AbilityModuleConfigDto { moduleId = moduleId, parameters = Array.Empty<ModuleParamDto>() };

            var list = new ModuleParamDto[meta.Params.Count];
            for (int i = 0; i < meta.Params.Count; i++)
            {
                var p = meta.Params[i];
                list[i] = new ModuleParamDto
                {
                    key = p.Key,
                    value = p.DefaultValue,
                    textValue = p.DefaultText ?? ""
                };
            }
            return new AbilityModuleConfigDto { moduleId = meta.ModuleId, parameters = list };
        }

        private static void EnsureInitialized()
        {
            if (_byId != null) return;
            _byId = new Dictionary<string, AbilityModuleMetadata>(StringComparer.OrdinalIgnoreCase);
            _all = new List<AbilityModuleMetadata>();

            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int a = 0; a < assemblies.Length; a++)
            {
                Type[] types;
                try
                {
                    types = assemblies[a].GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    types = ex.Types;
                }
                if (types == null) continue;

                for (int t = 0; t < types.Length; t++)
                {
                    Type type = types[t];
                    if (type == null || type.IsAbstract || !typeof(IAbilityModule).IsAssignableFrom(type)) continue;
                    var attr = type.GetCustomAttribute<AbilityModuleAttribute>();
                    if (attr == null || string.IsNullOrWhiteSpace(attr.ModuleId)) continue;

                    var paramAttrs = (ModuleParamAttribute[])type.GetCustomAttributes(typeof(ModuleParamAttribute), false);
                    var meta = new AbilityModuleMetadata(attr, type, paramAttrs);
                    _byId[attr.ModuleId] = meta;
                    _all.Add(meta);
                }
            }
            _all.Sort((x, y) => string.Compare(x.ModuleId, y.ModuleId, StringComparison.Ordinal));
        }
    }
}
