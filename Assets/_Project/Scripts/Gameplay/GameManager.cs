using System.Collections.Generic;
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
        public DifficultyMode SelectedDifficulty { get; set; } = DifficultyMode.Normal;
        public ActionCombatClock CombatClock { get; } = new ActionCombatClock();

        public bool IsChainQteActive { get; private set; }
        public EnemyAgent ChainQteTarget { get; private set; }
        public CompanionInstance ChainOptionLeft { get; private set; }
        public CompanionInstance ChainOptionRight { get; private set; }
        public string ChainLeftTitle { get; private set; }
        public string ChainRightTitle { get; private set; }
        public float ChainQteRemaining => CombatClock.ChainSlowRemaining;

        public bool IsTrainingMode { get; private set; }
        public int TrainingWaveLevel { get; set; } = 4;
        public UnitPersonality? TrainingPersonalityOverride { get; set; }
        public int TrainingTotalDamage { get; private set; }
        public int TrainingLastHitDamage { get; private set; }
        public int TrainingMaxHitDamage { get; private set; }
        public int TrainingParryCount { get; private set; }
        public int TrainingDodgeCount { get; private set; }
        public IReadOnlyList<ResoniaCard> PendingResoniaChoices => _pendingResoniaChoices;
        public bool HasPendingResonia => _pendingResoniaChoices.Count > 0;
        private readonly List<ResoniaCard> _pendingResoniaChoices = new List<ResoniaCard>(3);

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
                enemyManager.OnEnemyStunned += HandleEnemyStunned;
            }
            if (projectileManager != null) projectileManager.Initialize(enemyManager);
            if (dropManager != null) dropManager.Initialize(player, Shop);
            if (player != null)
            {
                player.Initialize(enemyManager, projectileManager, dropManager);
                player.CombatClock = CombatClock;
            }

            if (companionManager == null) companionManager = GetComponent<CompanionManager>() ?? gameObject.AddComponent<CompanionManager>();
            companionManager.Initialize(player, enemyManager, projectileManager, dropManager);

            if (shopArena == null) shopArena = GetComponent<ShopArenaController>() ?? gameObject.AddComponent<ShopArenaController>();
            shopArena.Initialize(this, player, companionManager);

            if (hud == null) hud = GetComponent<BizarreBrigadeHUD>() ?? gameObject.AddComponent<BizarreBrigadeHUD>();
            hud.Initialize(this, player, companionManager, enemyManager, shopArena, dropManager);
            if (player != null)
            {
                player.IsPointerBlockedByUI = () => hud != null && hud.IsPointerOverBlockingUI;
                player.OnScreenFlashRequested += HandlePlayerScreenFlash;
                player.OnParrySuccess += HandlePlayerParryMetric;
                player.OnExtremeEvasionTriggered += HandlePlayerDodgeMetric;
            }
            EnemyAgent.OnAnyEnemyTookDamage += HandleAnyEnemyTookDamage;
            EnemyAgent.OnAnyDisorderTriggered += HandleAnyDisorderTriggered;
        }

        private void OnDestroy()
        {
            EnemyAgent.OnAnyEnemyTookDamage -= HandleAnyEnemyTookDamage;
            EnemyAgent.OnAnyDisorderTriggered -= HandleAnyDisorderTriggered;
            if (enemyManager != null)
            {
                enemyManager.OnEnemyDefeated -= HandleEnemyDefeated;
                enemyManager.OnEnemyStunned -= HandleEnemyStunned;
            }
            if (player != null)
            {
                player.OnScreenFlashRequested -= HandlePlayerScreenFlash;
                player.OnParrySuccess -= HandlePlayerParryMetric;
                player.OnExtremeEvasionTriggered -= HandlePlayerDodgeMetric;
            }
        }

        private void HandlePlayerScreenFlash(Color col, float duration)
        {
            hud?.TriggerScreenFlash(col, duration);
        }

        private void HandleAnyEnemyTookDamage(EnemyAgent enemy, int dmg)
        {
            if (!IsTrainingMode) return;
            TrainingTotalDamage += dmg;
            TrainingLastHitDamage = dmg;
            if (dmg > TrainingMaxHitDamage) TrainingMaxHitDamage = dmg;
        }

        private void HandlePlayerParryMetric(EnemyAgent _)
        {
            if (IsTrainingMode) TrainingParryCount++;
        }

        private void HandlePlayerDodgeMetric(Vector3 _)
        {
            if (IsTrainingMode) TrainingDodgeCount++;
        }

        private void HandleAnyDisorderTriggered(EnemyAgent source, AnomalyProcResult proc)
        {
            if (player == null || player.Resonia == null) return;
            if (player.Resonia.TotalDisorderHealHp > 0)
            {
                player.Heal(player.Resonia.TotalDisorderHealHp);
            }
            // Anomaly 4-piece core awakening spreads anomaly buildup to surrounding enemies
            if (player.Resonia.IsAwakened(ResoniaCategory.Anomaly) && source != null && enemyManager != null)
            {
                Vector3 center = source.transform.position;
                var list = enemyManager.ActiveEnemies;
                for (int i = 0; i < list.Count; i++)
                {
                    EnemyAgent other = list[i];
                    if (other == source || other.IsDead || other.IsFriendlyKind) continue;
                    if ((other.transform.position - center).sqrMagnitude <= 16f)
                    {
                        other.Anomaly.AddBuildup(proc.Element, 50f, player.Stats.GetByKey("anomaly_mastery"));
                    }
                }
            }
        }

        public void ChooseResoniaCard(int index)
        {
            if (index < 0 || index >= _pendingResoniaChoices.Count) return;
            ResoniaCard picked = _pendingResoniaChoices[index];
            _pendingResoniaChoices.Clear();
            player?.AcquireResonia(picked);
            AudioManager.Instance?.Play(SfxKind.ChestOpen, 0.50f);
            if (player != null)
            {
                FloatingTextManager.Instance?.SpawnText(player.transform.position + Vector3.up * 0.9f, $"获得鸣徽: {picked.Title}", ResoniaWallet.GetCategoryColor(picked.Category), isBig: true);
            }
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

                var bulletFx = Camera.main.GetComponent<BulletTimeVisualEffect>();
                if (bulletFx == null) bulletFx = Camera.main.gameObject.AddComponent<BulletTimeVisualEffect>();
                bulletFx.Configure(CombatClock, player != null ? player.transform : null);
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

        public void StartTrainingRun(string characterId)
        {
            if (IsRunStarted) return;
            StateMachine ??= new WaveStateMachine(maxWaves, waveDuration);
            Shop ??= new ShopLogic(initialGold: 20);
            IsRunStarted = true;
            IsTrainingMode = true;
            _runRecorded = false;
            ResetTrainingMetrics();
            CombatClock.Reset();
            ClearChainQte();
            if (enemyManager != null)
            {
                enemyManager.ResetRunPersonalityCounters();
                enemyManager.HardcoreMode = false;
                enemyManager.FreezeAllEnemyAI = false;
            }

            if (player != null)
            {
                player.ApplyCharacter(characterId);
                player.GodMode = true;
            }

            string starterId = player?.CharacterConfig?.starterCompanionId;
            if (!string.IsNullOrEmpty(starterId)) companionManager?.SpawnStarterCompanion(starterId);
            else if (string.Equals(characterId, "AGong", System.StringComparison.OrdinalIgnoreCase)) companionManager?.SpawnStarterCompanion("comp_fox");
            else if (string.Equals(characterId, "CardKing", System.StringComparison.OrdinalIgnoreCase)) companionManager?.SpawnStarterCompanion("comp_primitive");

            player?.ApplyLoneWolfModifiers(player.Stats.GetInt(StatType.MaxCompanions), companionManager != null ? companionManager.Companions.Count : 0);
            SpawnTrainingEnemy("dummy", isDummy: true, clearExisting: true);
        }

        public void ResetTrainingMetrics()
        {
            TrainingTotalDamage = 0;
            TrainingLastHitDamage = 0;
            TrainingMaxHitDamage = 0;
            TrainingParryCount = 0;
            TrainingDodgeCount = 0;
        }

        public void ClearTrainingEnemies()
        {
            enemyManager?.ClearAll(dropLoot: false);
            projectileManager?.ClearAll();
            ClearChainQte();
            CombatClock.Reset();
        }

        public EnemyAgent SpawnTrainingEnemy(string enemyId, bool isDummy = false, bool clearExisting = true)
        {
            if (enemyManager == null || player == null) return null;
            if (clearExisting)
            {
                ClearTrainingEnemies();
            }

            _configs ??= ConfigDatabase.GetOrLoadDefault();
            EnemyConfigDto cfg = isDummy ? null : _configs?.GetEnemy(enemyId);
            Vector3 spawnPos = player.transform.position + Vector3.right * 4.5f;
            EnemyAgent spawned = enemyManager.SpawnTrainingTarget(
                cfg,
                wave: Mathf.Max(1, TrainingWaveLevel),
                isDummy: isDummy,
                forcePersonality: isDummy ? UnitPersonality.Steady : TrainingPersonalityOverride,
                explicitPos: spawnPos);

            if (spawned != null)
            {
                string label = isDummy
                    ? "测试木桩已就位"
                    : $"单怪投放: {(cfg != null ? cfg.displayName : "目标")} [{spawned.Profile.DisplayName}]";
                FloatingTextManager.Instance?.SpawnText(spawned.transform.position + Vector3.up * 1.0f, label, new Color(0.45f, 0.96f, 1f), isBig: true);
            }
            return spawned;
        }

        public void StartRun(string characterId)
        {
            if (IsRunStarted) return;
            StateMachine ??= new WaveStateMachine(maxWaves, waveDuration);
            Shop ??= new ShopLogic(initialGold: 20);
            IsRunStarted = true;
            IsTrainingMode = false;
            _runRecorded = false;
            CombatClock.Reset();
            ClearChainQte();
            if (enemyManager != null)
            {
                enemyManager.ResetRunPersonalityCounters();
                enemyManager.HardcoreMode = SelectedDifficulty == DifficultyMode.Hardcore;
            }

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

            player?.ApplyLoneWolfModifiers(player.Stats.GetInt(StatType.MaxCompanions), companionManager != null ? companionManager.Companions.Count : 0);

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
                CombatClock.Reset();
                ClearChainQte();
                shopArena?.Tick(dt);
                companionManager?.TickShopIdle(dt);
                projectileManager?.Tick(dt);
                return;
            }

            if (StateMachine.CurrentPhase != GamePhase.Combat) return;

            if (IsChainQteActive)
            {
                if (ChainQteTarget == null || ChainQteTarget.IsDead || !CombatClock.IsChainSlowActive)
                {
                    ClearChainQte();
                }
                else
                {
                    bool pickLeft = Input.GetKeyDown(KeyCode.Q) || (Input.GetMouseButtonDown(0) && !(hud != null && hud.IsPointerOverChainButtons));
                    bool pickRight = Input.GetKeyDown(KeyCode.R) || (Input.GetMouseButtonDown(1) && !(hud != null && hud.IsPointerOverChainButtons));
                    if (pickLeft) TriggerChainQteChoice(0);
                    else if (pickRight) TriggerChainQteChoice(1);
                }
            }

            CombatClock.Step(dt, out float playerDt, out float enemyDt);

            if (!IsChainQteActive)
            {
                player?.Tick(playerDt);
            }
            companionManager?.Tick(playerDt);
            enemyManager?.Tick(enemyDt);
            projectileManager?.Tick(playerDt);
            dropManager?.Tick(playerDt);

            if (IsTrainingMode)
            {
                StateMachine.TickCombat(0f, false);
                return;
            }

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

            bool bossAliveForOvertime = SelectedDifficulty == DifficultyMode.Hardcore
                && enemyManager != null
                && enemyManager.ActiveBoss != null
                && !enemyManager.ActiveBoss.IsDead
                && !enemyManager.ActiveBoss.IsFriendlyKind;

            float waveDt = (bossAliveForOvertime && StateMachine.WaveTimeRemaining - playerDt <= 0.1f)
                ? 0f
                : playerDt;

            GamePhase nextPhase = StateMachine.TickCombat(waveDt, player != null && player.IsDead);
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

        private void HandleEnemyStunned(EnemyAgent stunned)
        {
            if (stunned == null || stunned.IsDead || stunned.Daze.ChainQteConsumed) return;
            if (!stunned.IsBoss && stunned.Archetype != EnemyArchetype.ShieldElite) return;
            if (IsChainQteActive) return;

            stunned.Daze.ChainQteConsumed = true;
            ChainQteTarget = stunned;
            IsChainQteActive = true;
            CombatClock.StartChainSlow(2.5f, 0.20f);
            AudioManager.Instance?.Play(SfxKind.ChainTrigger, 0.62f);
            hud?.TriggerScreenFlash(new Color(1f, 0.84f, 0.22f, 0.28f), 0.14f);

            var comps = companionManager != null ? companionManager.Companions : null;
            if (comps != null && comps.Count > 0)
            {
                ChainOptionLeft = comps[0];
                ChainOptionRight = comps.Count > 1 ? comps[1] : comps[0];
                ChainLeftTitle = ChainOptionLeft.Config.DisplayName;
                ChainRightTitle = comps.Count > 1 ? ChainOptionRight.Config.DisplayName : $"{ChainOptionRight.Config.DisplayName} (连携强化)";
            }
            else
            {
                ChainOptionLeft = null;
                ChainOptionRight = null;
                ChainLeftTitle = "孤狼 · 破军斩";
                ChainRightTitle = "孤狼 · 裂空炮";
            }
        }

        public void TriggerChainQteChoice(int side)
        {
            if (!IsChainQteActive) return;
            EnemyAgent target = ChainQteTarget;
            CompanionInstance chosenComp = side == 0 ? ChainOptionLeft : ChainOptionRight;
            ClearChainQte();

            if (target == null || target.IsDead) return;
            CombatClock.TriggerHitstop(0.055f);
            // Chain Skill finisher cinematic slow-motion close-up (enemies slowed while companion/player execute)
            CombatClock.StartChainSlow(duration: 0.56f, enemyScale: 0.14f);
            if (Camera.main != null)
            {
                Camera.main.GetComponent<CameraFollow2D>()?.TriggerFocusCloseUp(target.transform.position, zoomDelta: -1.45f, duration: 0.56f);
            }
            hud?.TriggerScreenFlash(side == 0 ? new Color(0.28f, 0.94f, 1f, 0.28f) : new Color(1f, 0.84f, 0.24f, 0.28f), 0.12f);
            if (chosenComp != null)
            {
                companionManager?.ExecuteChainSkill(chosenComp, target);
            }
            else
            {
                player?.ExecuteSoloChainSkill(side, target);
            }
        }

        private void ClearChainQte()
        {
            IsChainQteActive = false;
            ChainQteTarget = null;
            ChainOptionLeft = null;
            ChainOptionRight = null;
            CombatClock.EndChainSlow();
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
            _pendingResoniaChoices.Clear();
            if (!IsTrainingMode && player != null)
            {
                _pendingResoniaChoices.AddRange(player.Resonia.RollChoices(3));
            }

            shopArena?.SetVisible(true);
        }

        public void ContinueToNextWave()
        {
            _pendingResoniaChoices.Clear();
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
