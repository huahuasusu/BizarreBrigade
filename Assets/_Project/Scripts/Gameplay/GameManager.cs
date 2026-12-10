using BizarreBrigade.Core;
using UnityEngine;

namespace BizarreBrigade.Gameplay
{
    /// <summary>
    /// Top-level orchestrator for combat wave loop, Boss spawns, physical shop stage,
    /// and state machine transitions.
    /// </summary>
    public sealed class GameManager : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private PlayerController player;
        [SerializeField] private EnemyManager enemyManager;
        [SerializeField] private ProjectileManager projectileManager;
        [SerializeField] private DropManager dropManager;
        [SerializeField] private CompanionManager companionManager;
        [SerializeField] private ShopArenaController shopArena;
        [SerializeField] private BizarreBrigadeHUD hud;

        [Header("Wave Config")]
        [SerializeField] private int maxWaves = 10;
        [SerializeField] private float waveDuration = 22f;
        [SerializeField] private float spawnInterval = 0.65f;

        public WaveStateMachine StateMachine { get; private set; }
        public ShopLogic Shop { get; private set; }
        public int Score { get; private set; }
        public bool IsRunStarted { get; private set; }
        public bool ForceNextBlackMarket { get; set; }
        public PlayerSaveData SaveData { get; private set; }

        private float _spawnTimer;
        private float _chestTimer = 10f;
        private int _chestsSpawnedThisWave;
        private bool _bossSpawnedThisWave;
        private bool _elitesSpawnedThisWave;
        private bool _runRecorded;
        private bool _isVacuumingLoot;
        private float _vacuumTimer;
        private ConfigDatabase _configs;

        public float GetWaveDuration(int wave)
        {
            _configs ??= ConfigDatabase.GetOrLoadDefault();
            var cfg = _configs.GetWave(wave);
            return cfg != null ? cfg.duration : waveDuration + (Mathf.Max(1, wave) - 1) * 3f;
        }

        private void Awake()
        {
            _configs = ConfigDatabase.GetOrLoadDefault();
            if (GetComponent<FloatingTextManager>() == null && FloatingTextManager.Instance == null)
            {
                gameObject.AddComponent<FloatingTextManager>();
            }
            if (GetComponent<AudioManager>() == null && AudioManager.Instance == null)
            {
                gameObject.AddComponent<AudioManager>();
            }
            if (GetComponent<VfxManager>() == null && VfxManager.Instance == null)
            {
                gameObject.AddComponent<VfxManager>();
            }

            StateMachine = new WaveStateMachine(maxWaves, waveDuration);
            Shop = new ShopLogic(initialGold: 20);
            SaveData = SaveManager.Load();

            if (enemyManager != null)
            {
                enemyManager.Initialize(player, dropManager, projectileManager);
                enemyManager.OnEnemyDefeated += HandleEnemyDefeated;
            }
            if (projectileManager != null) projectileManager.Initialize(enemyManager);
            if (dropManager != null) dropManager.Initialize(player, Shop);
            if (player != null) player.Initialize(enemyManager, projectileManager, dropManager);

            if (companionManager == null) companionManager = GetComponent<CompanionManager>() ?? gameObject.AddComponent<CompanionManager>();
            companionManager.Initialize(player, enemyManager, projectileManager, dropManager);

            if (shopArena == null) shopArena = GetComponent<ShopArenaController>() ?? gameObject.AddComponent<ShopArenaController>();
            shopArena.Initialize(this, player, companionManager);

            if (hud == null) hud = GetComponent<BizarreBrigadeHUD>() ?? gameObject.AddComponent<BizarreBrigadeHUD>();
            hud.Initialize(this, player, companionManager, enemyManager, shopArena, dropManager);
        }

        private void Start()
        {
            if (Camera.main != null)
            {
                Camera.main.orthographic = true;
                Camera.main.orthographicSize = 5.5f;
                var camFollow = Camera.main.GetComponent<CameraFollow2D>();
                if (camFollow == null) camFollow = Camera.main.gameObject.AddComponent<CameraFollow2D>();
                if (player != null) camFollow.SetTarget(player.transform);
            }

            if (FindObjectOfType<ArenaBackground>() == null)
            {
                new GameObject("ArenaBackground").AddComponent<ArenaBackground>();
            }
        }

        public void StartRun(CharacterId character)
        {
            StartRun(character.ToString());
        }

        public void StartRun(string characterId)
        {
            if (IsRunStarted) return;
            IsRunStarted = true;
            _runRecorded = false;
            enemyManager?.ResetRunPersonalityCounters();

            if (player != null) player.ApplyCharacter(characterId);

            string starterId = player?.CharacterConfig?.starterCompanionId;
            if (!string.IsNullOrEmpty(starterId))
            {
                companionManager?.SpawnStarterCompanion(starterId);
            }
            else if (string.Equals(characterId, "AGong", System.StringComparison.OrdinalIgnoreCase))
            {
                companionManager?.SpawnStarterCompanion("comp_fox");
            }
            else if (string.Equals(characterId, "CardKing", System.StringComparison.OrdinalIgnoreCase))
            {
                companionManager?.SpawnStarterCompanion("comp_primitive");
            }

            for (int i = 0; i < 4; i++)
            {
                enemyManager?.TrySpawnAroundPlayer(hp: 24, speed: 2.3f, contactDmg: 3f, immediate: true);
            }
        }

        private void Update()
        {
            if (!IsRunStarted) return;
            float dt = Time.deltaTime;

            if (_isVacuumingLoot)
            {
                _vacuumTimer -= dt;
                companionManager?.TickShopIdle(dt);
                bool done = dropManager == null || dropManager.VacuumAll(dt) || _vacuumTimer <= 0f;
                if (done)
                {
                    _isVacuumingLoot = false;
                    OpenShopAfterVacuum();
                }
                return;
            }

            if (StateMachine.CurrentPhase == GamePhase.Shop)
            {
                shopArena?.Tick(dt);
                companionManager?.TickShopIdle(dt);
                projectileManager?.Tick(dt);
                return;
            }

            if (StateMachine.CurrentPhase != GamePhase.Combat) return;

            player?.Tick(dt);
            companionManager?.Tick(dt);
            enemyManager?.Tick(dt);
            projectileManager?.Tick(dt);
            dropManager?.Tick(dt);

            int wave = StateMachine.CurrentWave;
            WaveConfigDto waveCfg = _configs?.GetWave(wave);

            bool shouldSpawnBoss = waveCfg != null ? waveCfg.hasBoss : (wave == 4 || wave == 10);
            if (!_bossSpawnedThisWave && shouldSpawnBoss)
            {
                _bossSpawnedThisWave = true;
                string bossName = waveCfg != null && !string.IsNullOrEmpty(waveCfg.bossName)
                    ? waveCfg.bossName
                    : (wave == 4 ? "暗影梦魇" : "终焉梦魇");
                EnemyConfigDto bossCfg = _configs?.GetEnemy("enemy_boss");
                if (bossCfg != null)
                {
                    enemyManager?.SpawnFromConfig(bossCfg, wave, immediate: false, bossNameOverride: bossName);
                }
                else
                {
                    enemyManager?.TrySpawnAroundPlayer(
                        hp: 420 + wave * 110,
                        speed: 2.0f + wave * 0.08f,
                        contactDmg: 5f + wave * 0.7f,
                        immediate: false,
                        isBoss: true,
                        bossName: bossName);
                }
            }

            if (!_elitesSpawnedThisWave && waveCfg != null && waveCfg.eliteCount > 0 && StateMachine.WaveTimeRemaining <= GetWaveDuration(wave) - waveCfg.eliteTime)
            {
                _elitesSpawnedThisWave = true;
                EnemyConfigDto eliteCfg = _configs?.GetEnemy("enemy_shield_elite");
                if (eliteCfg != null)
                {
                    for (int e = 0; e < waveCfg.eliteCount; e++)
                    {
                        enemyManager?.SpawnFromConfig(eliteCfg, wave, immediate: false);
                    }
                }
            }

            _spawnTimer -= dt;
            if (_spawnTimer <= 0f)
            {
                _spawnTimer = waveCfg != null
                    ? waveCfg.spawnInterval
                    : Mathf.Max(0.12f, spawnInterval - (wave - 1) * 0.05f);

                EnemyConfigDto picked = _configs?.PickWeightedEnemyForWave(wave);
                if (picked != null)
                {
                    enemyManager?.SpawnFromConfig(picked, wave);
                }
                else
                {
                    int enemyHp = Mathf.RoundToInt(22 + wave * 10 + wave * wave * 2.2f);
                    float enemySpeed = 2.3f + wave * 0.16f;
                    float enemyDmg = 3f + (wave - 1) * 1.35f;
                    enemyManager?.TrySpawnAroundPlayer(hp: enemyHp, speed: enemySpeed, contactDmg: enemyDmg);
                }
            }

            if (_chestsSpawnedThisWave < 2)
            {
                _chestTimer -= dt;
                if (_chestTimer <= 0f)
                {
                    _chestTimer = 10f;
                    _chestsSpawnedThisWave++;
                    SpawnChestOutsideCamera();
                }
            }

            GamePhase nextPhase = StateMachine.TickCombat(dt, player != null && player.IsDead);
            if (nextPhase == GamePhase.Shop)
            {
                StartWaveEndVacuum();
            }
            else if ((nextPhase == GamePhase.GameOver || nextPhase == GamePhase.Victory) && !_runRecorded)
            {
                _runRecorded = true;
                SaveManager.RecordRun(Score, StateMachine.CurrentWave);
                SaveData = SaveManager.Load();
            }
        }

        private void SpawnChestOutsideCamera()
        {
            if (dropManager == null) return;
            Camera cam = Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;
            float halfH = cam != null && cam.orthographic ? cam.orthographicSize : 5.5f;
            float halfW = cam != null && cam.orthographic ? halfH * cam.aspect : 9.8f;

            Vector3 chosen = Vector3.zero;
            bool found = false;
            for (int attempt = 0; attempt < 20; attempt++)
            {
                Vector3 candidate = new Vector3(
                    Random.Range(-ArenaBounds.PlayableHalfX + 2f, ArenaBounds.PlayableHalfX - 2f),
                    Random.Range(-ArenaBounds.PlayableHalfY + 2f, ArenaBounds.PlayableHalfY - 2f),
                    0f);

                bool outsideX = Mathf.Abs(candidate.x - camPos.x) > halfW + 1.2f;
                bool outsideY = Mathf.Abs(candidate.y - camPos.y) > halfH + 1.2f;
                if (outsideX || outsideY)
                {
                    chosen = candidate;
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                float farX = camPos.x >= 0f ? -ArenaBounds.PlayableHalfX + 2.5f : ArenaBounds.PlayableHalfX - 2.5f;
                float farY = camPos.y >= 0f ? -ArenaBounds.PlayableHalfY + 2.5f : ArenaBounds.PlayableHalfY - 2.5f;
                chosen = new Vector3(farX, farY, 0f);
            }

            dropManager.SpawnChest(chosen);
        }

        private void HandleEnemyDefeated(EnemyAgent enemy)
        {
            float mult = player != null ? player.Stats.Get(StatType.ScoreMultiplier) : 1f;
            int basePts = enemy != null ? enemy.RewardScore : 100;
            Score += Mathf.RoundToInt(basePts * mult);
            player?.NotifyEnemyKilled(enemy);
            companionManager?.NotifyEnemyKilled(enemy);
        }

        public void ForceEndCurrentWave()
        {
            if (StateMachine.CurrentPhase != GamePhase.Combat) return;
            GamePhase next = StateMachine.TickCombat(StateMachine.WaveTimeRemaining + 0.1f, false);
            if (next == GamePhase.Shop)
            {
                StartWaveEndVacuum();
            }
        }

        private void StartWaveEndVacuum()
        {
            companionManager?.ResetLaunchedStates();
            enemyManager?.ClearAll(dropLoot: false);
            projectileManager?.ClearAll();
            _isVacuumingLoot = true;
            _vacuumTimer = 0.85f;
        }

        private void OpenShopAfterVacuum()
        {
            dropManager?.CollectAllAtWaveEnd();
            player?.HealFull();

            int harvesting = player != null ? player.Stats.GetInt(StatType.Harvesting) : 0;
            int companionGold = companionManager != null ? companionManager.GetEndOfWaveCompanionGold() : 0;
            Shop.AddGold(harvesting + companionGold);
            player?.NotifyWaveEnd(Shop);
            companionManager?.NotifyWaveEnd(Shop);

            bool isBlackMarket = ForceNextBlackMarket || (StateMachine.CurrentWave >= 2 && Random.value < 0.35f);
            ForceNextBlackMarket = false;
            Shop.OnNewWaveShopOpened(idx => companionManager.GenerateRandomOffer(idx, isBlackMarket), isBlackMarket);

            shopArena?.SetVisible(true);
        }

        public void ContinueToNextWave()
        {
            shopArena?.SetVisible(false);
            _bossSpawnedThisWave = false;
            _elitesSpawnedThisWave = false;
            _chestsSpawnedThisWave = 0;
            _chestTimer = 9f;
            int nextWave = StateMachine.CurrentWave + 1;
            StateMachine.TryStartNextWave(GetWaveDuration(nextWave));
        }
    }
}
