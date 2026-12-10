using System;
using System.Collections.Generic;
using UnityEngine;

namespace BizarreBrigade.Core
{
    public enum ModifierType
    {
        Flat,
        Percent
    }

    public readonly struct StatModifier
    {
        public StatType Stat { get; }
        public ModifierType Type { get; }
        public float Value { get; }
        public object Source { get; }

        public StatModifier(StatType stat, ModifierType type, float value, object source = null)
        {
            Stat = stat;
            Type = type;
            Value = value;
            Source = source;
        }
    }

    public readonly struct CustomStatModifier
    {
        public string StatId { get; }
        public ModifierType Type { get; }
        public float Value { get; }
        public object Source { get; }

        public CustomStatModifier(string statId, ModifierType type, float value, object source = null)
        {
            StatId = statId;
            Type = type;
            Value = value;
            Source = source;
        }
    }

    public sealed class CustomStatRule
    {
        public float BaseValue;
        public float MinValue;
        public float MaxValue;
        public bool IsPercent;
    }

    /// <summary>
    /// Pure C# stat container supporting built-in StatType enums, dynamic custom stat IDs,
    /// stat locking, and strict SDET boundary clamping.
    /// </summary>
    public sealed class StatContainer
    {
        private readonly Dictionary<StatType, float> _baseStats = new Dictionary<StatType, float>();
        private readonly List<StatModifier> _modifiers = new List<StatModifier>();
        private readonly Dictionary<StatType, float> _lockedStats = new Dictionary<StatType, float>();
        private readonly Dictionary<StatType, float> _cachedValues = new Dictionary<StatType, float>();

        private readonly Dictionary<string, CustomStatRule> _customRules = new Dictionary<string, CustomStatRule>(StringComparer.OrdinalIgnoreCase);
        private readonly List<CustomStatModifier> _customModifiers = new List<CustomStatModifier>();
        private readonly Dictionary<string, float> _lockedCustomStats = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, float> _cachedCustomValues = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

        private bool _isDirty = true;

        public event Action OnStatsChanged;

        public StatContainer()
        {
            InitializeDefaults();
        }

        private void InitializeDefaults()
        {
            _baseStats[StatType.MaxHP] = 15f;
            _baseStats[StatType.HPRegen] = 0f;
            _baseStats[StatType.ConsumableHealPct] = 0f;
            _baseStats[StatType.Armor] = 0f;
            _baseStats[StatType.DodgeRate] = 0f;
            _baseStats[StatType.MoveSpeed] = 5f;
            _baseStats[StatType.InvincibleTime] = 0.5f;

            _baseStats[StatType.DamagePct] = 0f;
            _baseStats[StatType.AttackSpeed] = 0f;
            _baseStats[StatType.AttackRange] = 6f;
            _baseStats[StatType.CritRate] = 0.05f;
            _baseStats[StatType.CritDamage] = 2.0f;
            _baseStats[StatType.ProjectileCount] = 1f;
            _baseStats[StatType.Pierce] = 0f;
            _baseStats[StatType.Knockback] = 1f;
            _baseStats[StatType.LifeSteal] = 0f;
            _baseStats[StatType.CollisionDmg] = 0f;

            _baseStats[StatType.MaxCompanions] = 6f;
            _baseStats[StatType.BrigadeMeleeDmg] = 0f;
            _baseStats[StatType.BrigadeRangedDmg] = 0f;
            _baseStats[StatType.BrigadeAttackSpeed] = 0f;

            _baseStats[StatType.PickupRange] = 2.5f;
            _baseStats[StatType.Harvesting] = 0f;
            _baseStats[StatType.Treasure] = 0f;
            _baseStats[StatType.Luck] = 0f;
            _baseStats[StatType.ShopDiscount] = 0f;
            _baseStats[StatType.RerollDiscount] = 0f;
            _baseStats[StatType.ScoreMultiplier] = 1.0f;
        }

        public void SetBase(StatType stat, float value)
        {
            _baseStats[stat] = value;
            MarkDirty();
        }

        public void LockStat(StatType stat, float lockedValue)
        {
            _lockedStats[stat] = lockedValue;
            MarkDirty();
        }

        public void UnlockStat(StatType stat)
        {
            if (_lockedStats.Remove(stat))
            {
                MarkDirty();
            }
        }

        public void AddModifier(StatModifier modifier)
        {
            _modifiers.Add(modifier);
            MarkDirty();
        }

        public void RemoveModifiersFromSource(object source)
        {
            if (source == null) return;
            int removed = _modifiers.RemoveAll(m => ReferenceEquals(m.Source, source));
            int removedCustom = _customModifiers.RemoveAll(m => ReferenceEquals(m.Source, source));
            if (removed > 0 || removedCustom > 0)
            {
                MarkDirty();
            }
        }

        public void RegisterCustomStat(string statId, float baseValue = 0f, float minValue = -99999f, float maxValue = 99999f, bool isPercent = false)
        {
            if (string.IsNullOrWhiteSpace(statId)) return;
            _customRules[statId] = new CustomStatRule
            {
                BaseValue = baseValue,
                MinValue = minValue,
                MaxValue = maxValue,
                IsPercent = isPercent
            };
            MarkDirty();
        }

        public void SetStatByKey(string statId, float value)
        {
            if (Enum.TryParse<StatType>(statId, true, out var builtIn))
            {
                SetBase(builtIn, value);
                return;
            }
            if (!_customRules.TryGetValue(statId, out var rule))
            {
                rule = new CustomStatRule { MinValue = -99999f, MaxValue = 99999f };
                _customRules[statId] = rule;
            }
            rule.BaseValue = value;
            MarkDirty();
        }

        public void LockStatByKey(string statId, float lockedValue)
        {
            if (Enum.TryParse<StatType>(statId, true, out var builtIn))
            {
                LockStat(builtIn, lockedValue);
                return;
            }
            _lockedCustomStats[statId] = lockedValue;
            MarkDirty();
        }

        public void AddStatModifierByKey(string statId, ModifierType type, float value, object source = null)
        {
            if (Enum.TryParse<StatType>(statId, true, out var builtIn))
            {
                AddModifier(new StatModifier(builtIn, type, value, source));
                return;
            }
            if (!_customRules.ContainsKey(statId))
            {
                _customRules[statId] = new CustomStatRule { MinValue = -99999f, MaxValue = 99999f };
            }
            _customModifiers.Add(new CustomStatModifier(statId, type, value, source));
            MarkDirty();
        }

        public float GetByKey(string statId)
        {
            if (Enum.TryParse<StatType>(statId, true, out var builtIn))
            {
                return Get(builtIn);
            }
            if (_isDirty) RecalculateAll();
            return _cachedCustomValues.TryGetValue(statId, out float val) ? val : 0f;
        }

        public IReadOnlyDictionary<string, float> GetAllCustomValues()
        {
            if (_isDirty) RecalculateAll();
            return _cachedCustomValues;
        }

        public float Get(StatType stat)
        {
            if (_isDirty)
            {
                RecalculateAll();
            }
            return _cachedValues.TryGetValue(stat, out float val) ? val : 0f;
        }

        public int GetInt(StatType stat) => Mathf.RoundToInt(Get(stat));

        private void MarkDirty()
        {
            _isDirty = true;
            OnStatsChanged?.Invoke();
        }

        private void RecalculateAll()
        {
            foreach (StatType stat in Enum.GetValues(typeof(StatType)))
            {
                if (_lockedStats.TryGetValue(stat, out float locked))
                {
                    _cachedValues[stat] = ClampStat(stat, locked);
                    continue;
                }

                float baseVal = _baseStats.TryGetValue(stat, out float b) ? b : 0f;
                float flatSum = 0f;
                float pctSum = 0f;

                for (int i = 0; i < _modifiers.Count; i++)
                {
                    if (_modifiers[i].Stat != stat) continue;
                    if (_modifiers[i].Type == ModifierType.Flat) flatSum += _modifiers[i].Value;
                    else pctSum += _modifiers[i].Value;
                }

                float raw = IsAdditivePercentStat(stat)
                    ? baseVal + flatSum + pctSum
                    : (baseVal + flatSum) * Mathf.Max(0f, 1f + pctSum);

                _cachedValues[stat] = ClampStat(stat, raw);
            }

            _cachedCustomValues.Clear();
            foreach (var kvp in _customRules)
            {
                string key = kvp.Key;
                CustomStatRule rule = kvp.Value;
                if (_lockedCustomStats.TryGetValue(key, out float locked))
                {
                    _cachedCustomValues[key] = Mathf.Clamp(locked, rule.MinValue, rule.MaxValue);
                    continue;
                }

                float flatSum = 0f;
                float pctSum = 0f;
                for (int i = 0; i < _customModifiers.Count; i++)
                {
                    var m = _customModifiers[i];
                    if (!string.Equals(m.StatId, key, StringComparison.OrdinalIgnoreCase)) continue;
                    if (m.Type == ModifierType.Flat) flatSum += m.Value;
                    else pctSum += m.Value;
                }

                float raw = rule.IsPercent
                    ? rule.BaseValue + flatSum + pctSum
                    : (rule.BaseValue + flatSum) * Mathf.Max(0f, 1f + pctSum);
                _cachedCustomValues[key] = Mathf.Clamp(raw, rule.MinValue, rule.MaxValue);
            }

            _isDirty = false;
        }

        private static bool IsAdditivePercentStat(StatType stat)
        {
            return stat switch
            {
                StatType.ConsumableHealPct => true,
                StatType.DodgeRate => true,
                StatType.DamagePct => true,
                StatType.AttackSpeed => true,
                StatType.CritRate => true,
                StatType.CritDamage => true,
                StatType.LifeSteal => true,
                StatType.BrigadeAttackSpeed => true,
                StatType.ShopDiscount => true,
                StatType.RerollDiscount => true,
                _ => false
            };
        }

        /// <summary>
        /// Enforces strict GDD SDET boundary clamps to prevent overflows or broken mechanics.
        /// </summary>
        public static float ClampStat(StatType stat, float value)
        {
            return stat switch
            {
                StatType.MaxHP => Mathf.Max(1f, value),
                StatType.ConsumableHealPct => Mathf.Clamp(value, -0.5f, 3.0f),
                StatType.Armor => Mathf.Max(-50f, value),
                StatType.DodgeRate => Mathf.Clamp(value, 0f, 0.6f), // 60% hard cap
                StatType.MoveSpeed => Mathf.Clamp(value, 0f, 15f),
                StatType.InvincibleTime => Mathf.Max(0.1f, value),
                StatType.DamagePct => Mathf.Max(-0.8f, value),
                StatType.AttackRange => Mathf.Clamp(value, 1f, 20f),
                StatType.CritRate => Mathf.Clamp(value, 0f, 1f),
                StatType.CritDamage => Mathf.Max(1f, value),
                StatType.ProjectileCount => Mathf.Clamp(Mathf.Round(value), 1f, 12f),
                StatType.Pierce => Mathf.Clamp(Mathf.Round(value), 0f, 10f),
                StatType.Knockback => Mathf.Max(0f, value),
                StatType.LifeSteal => Mathf.Clamp(value, 0f, 0.5f),
                StatType.MaxCompanions => Mathf.Clamp(Mathf.Round(value), 1f, 12f),
                StatType.PickupRange => Mathf.Max(1f, value),
                StatType.Harvesting => Mathf.Max(0f, value),
                StatType.Treasure => Mathf.Max(0f, value),
                StatType.Luck => Mathf.Max(0f, value),
                StatType.ShopDiscount => Mathf.Clamp(value, 0f, 0.5f), // 50% hard cap
                StatType.RerollDiscount => Mathf.Clamp(value, 0f, 0.8f),
                StatType.ScoreMultiplier => Mathf.Max(0.1f, value),
                _ => value
            };
        }
    }
}
