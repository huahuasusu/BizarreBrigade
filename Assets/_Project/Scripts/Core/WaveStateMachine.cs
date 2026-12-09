namespace BizarreBrigade.Core
{
    public enum GamePhase
    {
        Combat,
        Shop,
        GameOver,
        Victory
    }

    /// <summary>
    /// Pure C# wave state machine resolving frame-level race conditions
    /// (e.g., player death and wave timer expiration on the same frame).
    /// </summary>
    public sealed class WaveStateMachine
    {
        public GamePhase CurrentPhase { get; private set; } = GamePhase.Combat;
        public int CurrentWave { get; private set; } = 1;
        public int MaxWaves { get; }
        public float WaveTimeRemaining { get; private set; }

        public WaveStateMachine(int maxWaves = 10, float initialWaveDuration = 20f)
        {
            MaxWaves = maxWaves > 0 ? maxWaves : 10;
            WaveTimeRemaining = initialWaveDuration > 0f ? initialWaveDuration : 20f;
        }

        /// <summary>
        /// Advances combat state. Player death strictly takes priority over wave completion
        /// if both occur on the exact same tick (TC-06).
        /// </summary>
        public GamePhase TickCombat(float deltaTime, bool isPlayerDead)
        {
            if (CurrentPhase != GamePhase.Combat) return CurrentPhase;

            if (isPlayerDead)
            {
                CurrentPhase = GamePhase.GameOver;
                return CurrentPhase;
            }

            WaveTimeRemaining -= deltaTime;
            if (WaveTimeRemaining <= 0f)
            {
                WaveTimeRemaining = 0f;
                CurrentPhase = CurrentWave >= MaxWaves ? GamePhase.Victory : GamePhase.Shop;
            }
            return CurrentPhase;
        }

        public bool TryStartNextWave(float nextWaveDuration)
        {
            if (CurrentPhase != GamePhase.Shop) return false;
            CurrentWave++;
            WaveTimeRemaining = nextWaveDuration > 0f ? nextWaveDuration : 20f;
            CurrentPhase = GamePhase.Combat;
            return true;
        }

        public void ForceJumpToWave(int wave, float duration)
        {
            CurrentWave = wave < 1 ? 1 : (wave > MaxWaves ? MaxWaves : wave);
            WaveTimeRemaining = duration > 0f ? duration : 20f;
            CurrentPhase = GamePhase.Combat;
        }
    }
}
