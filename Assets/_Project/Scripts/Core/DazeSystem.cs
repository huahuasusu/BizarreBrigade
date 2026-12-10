using UnityEngine;

namespace BizarreBrigade.Core
{
    public enum DifficultyMode
    {
        Normal = 0,
        Hardcore = 1
    }

    public enum TelegraphWarningKind
    {
        None = 0,
        YellowParry = 1,
        RedDodge = 2
    }

    /// <summary>
    /// Pure C# ZZZ-inspired Daze/Stun meter for Elite enemies and Bosses.
    /// Reaches 100% -> 5.0s Stunned state granting 150% (1.50x) vulnerability multiplier.
    /// </summary>
    public sealed class DazeState
    {
        public const float DefaultStunDuration = 5.0f;
        public const float DefaultStunnedDamageMultiplier = 1.50f;

        public float MaxDaze { get; private set; }
        public float CurrentDaze { get; private set; }
        public bool IsStunned { get; private set; }
        public float StunRemaining { get; private set; }
        public bool ChainQteConsumed { get; set; }

        public bool HasDazeBar => MaxDaze > 0.01f;
        public float DazeRatio => !HasDazeBar
            ? 0f
            : (IsStunned
                ? Mathf.Clamp01(StunRemaining / DefaultStunDuration)
                : Mathf.Clamp01(CurrentDaze / MaxDaze));

        public void Reset(float maxDaze)
        {
            MaxDaze = Mathf.Max(0f, maxDaze);
            CurrentDaze = 0f;
            IsStunned = false;
            StunRemaining = 0f;
            ChainQteConsumed = false;
        }

        /// <summary>
        /// Accumulates daze value. Returns true on the exact hit that triggers Stunned.
        /// </summary>
        public bool AddDaze(float amount, float stunDuration = DefaultStunDuration)
        {
            if (!HasDazeBar || IsStunned || amount <= 0f) return false;

            CurrentDaze = Mathf.Min(MaxDaze, CurrentDaze + amount);
            if (CurrentDaze >= MaxDaze)
            {
                IsStunned = true;
                StunRemaining = stunDuration > 0.1f ? stunDuration : DefaultStunDuration;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Ticks Stun recovery countdown. Returns true on the tick Stunned ends and resets to 0.
        /// </summary>
        public bool Tick(float dt)
        {
            if (!IsStunned || dt <= 0f) return false;

            StunRemaining -= dt;
            if (StunRemaining <= 0f)
            {
                IsStunned = false;
                CurrentDaze = 0f;
                StunRemaining = 0f;
                ChainQteConsumed = false;
                return true;
            }
            return false;
        }

        public float GetDamageMultiplier(float bonusStunVulnerability = 0f)
        {
            return IsStunned ? DefaultStunnedDamageMultiplier + Mathf.Max(0f, bonusStunVulnerability) : 1.0f;
        }
    }
}
