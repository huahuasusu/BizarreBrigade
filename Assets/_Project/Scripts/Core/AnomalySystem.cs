using System;
using UnityEngine;

namespace BizarreBrigade.Core
{
    public readonly struct AnomalyProcResult
    {
        public readonly bool TriggeredAnomaly;
        public readonly ElementType Element;
        public readonly bool TriggeredDisorder;
        public readonly ElementType ClearedElement;
        public readonly int InstantBurstDamage;
        public readonly int DisorderDamage;

        public AnomalyProcResult(
            bool triggeredAnomaly,
            ElementType element,
            bool triggeredDisorder,
            ElementType clearedElement,
            int instantBurstDamage,
            int disorderDamage)
        {
            TriggeredAnomaly = triggeredAnomaly;
            Element = element;
            TriggeredDisorder = triggeredDisorder;
            ClearedElement = clearedElement;
            InstantBurstDamage = instantBurstDamage;
            DisorderDamage = disorderDamage;
        }
    }

    /// <summary>
    /// Pure C# ZZZ five-element anomaly buildup, timed DoT/CC effects, and Disorder detonation pipeline.
    /// Zero MonoBehaviour dependency so EditMode tests can assert exact formulas deterministically.
    /// </summary>
    public sealed class AnomalyState
    {
        public const float DefaultNormalThreshold = 80f;
        public const float DefaultEliteThreshold = 160f;

        private readonly float[] _buildup = new float[5];

        public float Threshold { get; private set; } = DefaultNormalThreshold;
        public int WaveScale { get; private set; } = 1;
        public bool HasActiveDot { get; private set; }
        public ElementType ActiveDotElement { get; private set; }
        public float ActiveDotRemaining { get; private set; }
        public float ActiveDotDps { get; private set; }
        public float FlinchRemaining { get; private set; }

        private float _dotTickAccumulator;
        private float _shockArcCooldown;

        public bool IsFrozen => HasActiveDot && ActiveDotElement == ElementType.Ice && ActiveDotRemaining > 0f;
        public bool IsCorrupted => HasActiveDot && ActiveDotElement == ElementType.Ether && ActiveDotRemaining > 0f;
        public bool IsShocked => HasActiveDot && ActiveDotElement == ElementType.Electric && ActiveDotRemaining > 0f;
        public bool IsBurning => HasActiveDot && ActiveDotElement == ElementType.Fire && ActiveDotRemaining > 0f;
        public bool IsFlinching => FlinchRemaining > 0f;

        public float GetBuildupRatio(ElementType element)
        {
            int idx = (int)element;
            return Threshold > 0.01f ? Mathf.Clamp01(_buildup[idx] / Threshold) : 0f;
        }

        public void Reset(float threshold = DefaultNormalThreshold, int wave = 1)
        {
            Threshold = Mathf.Max(10f, threshold);
            WaveScale = Mathf.Max(1, wave);
            Array.Clear(_buildup, 0, _buildup.Length);
            HasActiveDot = false;
            ActiveDotRemaining = 0f;
            ActiveDotDps = 0f;
            FlinchRemaining = 0f;
            _dotTickAccumulator = 0f;
            _shockArcCooldown = 0f;
        }

        public AnomalyProcResult AddBuildup(
            ElementType element,
            float amount,
            float anomalyProficiency = 0f,
            float dotDpsOverride = 0f)
        {
            if (amount <= 0f)
            {
                return default;
            }

            int idx = (int)element;
            _buildup[idx] += amount;
            if (_buildup[idx] < Threshold)
            {
                return default;
            }

            _buildup[idx] = 0f;
            float profMul = 1f + Mathf.Max(0f, anomalyProficiency);

            bool disorder = false;
            ElementType cleared = default;
            int disorderDmg = 0;

            if (HasActiveDot && ActiveDotElement != element && ActiveDotRemaining > 0f)
            {
                disorder = true;
                cleared = ActiveDotElement;
                float remainingDotTotal = ActiveDotRemaining * ActiveDotDps;
                float baseBonus = (42f + WaveScale * 14f) * profMul;
                disorderDmg = Mathf.Max(1, Mathf.RoundToInt(remainingDotTotal * 1.25f + baseBonus));
                HasActiveDot = false;
                ActiveDotRemaining = 0f;
                ActiveDotDps = 0f;
                _dotTickAccumulator = 0f;
            }

            int instantDmg = 0;
            if (element == ElementType.Physical)
            {
                // Assault: sharp burst + 10s Flinch (+25% Daze vulnerability)
                instantDmg = Mathf.Max(1, Mathf.RoundToInt((30f + WaveScale * 9f) * profMul));
                FlinchRemaining = 10.0f;
            }
            else if (element == ElementType.Ice)
            {
                // Freeze 2.5s (+35% CritDmg taken) + Shatter burst on thaw
                HasActiveDot = true;
                ActiveDotElement = ElementType.Ice;
                ActiveDotRemaining = 2.5f;
                ActiveDotDps = (dotDpsOverride > 0f ? dotDpsOverride : (10f + WaveScale * 3f)) * profMul;
                _dotTickAccumulator = 0f;
                instantDmg = Mathf.Max(1, Mathf.RoundToInt((12f + WaveScale * 4f) * profMul));
            }
            else
            {
                // Fire (Burn 5s), Electric (Shock 5s), Ether (Corruption 5s)
                HasActiveDot = true;
                ActiveDotElement = element;
                ActiveDotRemaining = 5.0f;
                ActiveDotDps = (dotDpsOverride > 0f ? dotDpsOverride : (11f + WaveScale * 3.5f)) * profMul;
                _dotTickAccumulator = 0f;
            }

            return new AnomalyProcResult(
                triggeredAnomaly: true,
                element: element,
                triggeredDisorder: disorder,
                clearedElement: cleared,
                instantBurstDamage: instantDmg,
                disorderDamage: disorderDmg);
        }

        public void Tick(float dt, out int dotTickDamage, out ElementType dotElement, out int shatterDamage)
        {
            dotTickDamage = 0;
            dotElement = default;
            shatterDamage = 0;
            if (dt <= 0f) return;

            if (FlinchRemaining > 0f) FlinchRemaining = Mathf.Max(0f, FlinchRemaining - dt);
            if (_shockArcCooldown > 0f) _shockArcCooldown = Mathf.Max(0f, _shockArcCooldown - dt);

            if (!HasActiveDot) return;

            ActiveDotRemaining -= dt;
            if (ActiveDotElement == ElementType.Fire || ActiveDotElement == ElementType.Electric || ActiveDotElement == ElementType.Ether)
            {
                _dotTickAccumulator += dt;
                if (_dotTickAccumulator >= 0.5f)
                {
                    _dotTickAccumulator -= 0.5f;
                    dotTickDamage = Mathf.Max(1, Mathf.RoundToInt(ActiveDotDps * 0.5f));
                    dotElement = ActiveDotElement;
                }
            }

            if (ActiveDotRemaining <= 0f)
            {
                if (ActiveDotElement == ElementType.Ice)
                {
                    shatterDamage = Mathf.Max(1, Mathf.RoundToInt(ActiveDotDps * 2.2f));
                }
                HasActiveDot = false;
                ActiveDotRemaining = 0f;
                ActiveDotDps = 0f;
            }
        }

        public bool TryConsumeShockArc()
        {
            if (!IsShocked || _shockArcCooldown > 0f) return false;
            _shockArcCooldown = 0.30f;
            return true;
        }

        public float GetCritDamageBonus() => IsFrozen ? 0.35f : 0f;
        public float GetDazeEfficiencyMultiplier() => IsFlinching ? 1.25f : 1.0f;

        public static string GetAnomalyLabel(ElementType element) => element switch
        {
            ElementType.Physical => "强击!",
            ElementType.Fire => "灼烧!",
            ElementType.Ice => "冻结!",
            ElementType.Electric => "感电!",
            ElementType.Ether => "侵蚀!",
            _ => "异常!"
        };

        public static Color GetElementColor(ElementType element) => element switch
        {
            ElementType.Physical => new Color(0.96f, 0.78f, 0.36f),
            ElementType.Fire => new Color(1.00f, 0.42f, 0.20f),
            ElementType.Ice => new Color(0.42f, 0.90f, 1.00f),
            ElementType.Electric => new Color(0.32f, 0.76f, 1.00f),
            ElementType.Ether => new Color(0.84f, 0.42f, 1.00f),
            _ => Color.white
        };
    }
}
