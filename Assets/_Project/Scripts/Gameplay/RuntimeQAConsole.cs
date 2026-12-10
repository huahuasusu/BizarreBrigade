using System;
using System.IO;
using BizarreBrigade.Core;
using UnityEngine;
using UnityEngine.Profiling;

namespace BizarreBrigade.Gameplay
{
    /// <summary>
    /// Built-in Runtime QA & SDET Console (F1 or ~ to toggle) with DPI scaling
    /// and an always-visible minimal combat HUD.
    /// </summary>
    public sealed class RuntimeQAConsole : MonoBehaviour
    {
        [SerializeField] private GameManager gameManager;
        [SerializeField] private PlayerController player;
        [SerializeField] private EnemyManager enemyManager;
        [SerializeField] private DropManager dropManager;

        private bool _isOpen = false;
        private float _fpsSmooth;
        private int _jumpWaveInput = 5;
        private bool _isBenchmarking;
        private float _benchTimer;
        private int _benchFrames;
        private float _benchMinFps = float.MaxValue;
        private float _benchMaxFps;
        private float _benchStartMonoMb;
        private string _benchSummary = "尚未运行 250 怪性能基线";
        private GUIStyle _labelStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _activeButtonStyle;
        private GUIStyle _boxStyle;
        private Vector2 _scrollPos;

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F1) || Input.GetKeyDown(KeyCode.BackQuote))
            {
                _isOpen = !_isOpen;
            }

            if (gameManager != null && gameManager.StateMachine != null && gameManager.StateMachine.CurrentPhase == GamePhase.Shop && Input.GetKeyDown(KeyCode.Space))
            {
                gameManager.ContinueToNextWave();
            }

            float dt = Time.unscaledDeltaTime;
            float currentFps = dt > 0f ? 1f / dt : 0f;
            _fpsSmooth = Mathf.Lerp(_fpsSmooth, currentFps, 0.1f);

            if (_isBenchmarking)
            {
                _benchTimer -= dt;
                _benchFrames++;
                if (currentFps > 0.1f)
                {
                    if (currentFps < _benchMinFps) _benchMinFps = currentFps;
                    if (currentFps > _benchMaxFps) _benchMaxFps = currentFps;
                }
                if (_benchTimer <= 0f)
                {
                    FinishBenchmark();
                }
            }
        }

        private void StartBenchmark()
        {
            SpawnBatch(250);
            _isBenchmarking = true;
            _benchTimer = 5.0f;
            _benchFrames = 0;
            _benchMinFps = float.MaxValue;
            _benchMaxFps = 0f;
            _benchStartMonoMb = Profiler.GetMonoUsedSizeLong() / (1024f * 1024f);
            _benchSummary = "正在采样 250 怪 5 秒基线...";
        }

        private void FinishBenchmark()
        {
            _isBenchmarking = false;
            float avgFps = _benchFrames / 5.0f;
            float endMonoMb = Profiler.GetMonoUsedSizeLong() / (1024f * 1024f);
            float monoDelta = endMonoMb - _benchStartMonoMb;
            float minFps = _benchMinFps < float.MaxValue ? _benchMinFps : avgFps;
            _benchSummary = $"[5s压测] Avg:{avgFps:F1} Min:{minFps:F1} FPS | Mono:{monoDelta:+0.0;-0.0;0.0}MB";

            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "QALogs");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, $"perf_baseline_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
                string report =
                    $"=== BizarreBrigade 250-Enemy Performance Baseline ===\n" +
                    $"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n" +
                    $"Screen: {Screen.width}x{Screen.height}\n" +
                    $"Active Enemies: {enemyManager?.ActiveCount ?? 0}\n" +
                    $"Avg FPS: {avgFps:F2}\n" +
                    $"Min FPS: {minFps:F2}\n" +
                    $"Max FPS: {_benchMaxFps:F2}\n" +
                    $"Mono Start/End (MB): {_benchStartMonoMb:F2} -> {endMonoMb:F2} (Delta {monoDelta:+0.00;-0.00;0.00})\n" +
                    $"Session Errors: {ErrorLogger.SessionErrorCount}\n";
                File.WriteAllText(path, report);
                Debug.Log($"[QA Benchmark] 性能压测报告已导出: {path}\n{_benchSummary}");
            }
            catch
            {
                // Ignore non-critical benchmark disk error
            }
        }

        private void EnsureStyles()
        {
            if (_labelStyle != null) return;
            var t = ProceduralUITheme.Instance;
            _labelStyle = new GUIStyle(t.SmallStyle) { fontSize = 14, wordWrap = true };
            _buttonStyle = t.ButtonStyle;
            _activeButtonStyle = t.TabActiveStyle;
            _boxStyle = new GUIStyle(t.ModalStyle)
            {
                padding = new RectOffset(14, 14, 12, 12)
            };
        }

        private void OnGUI()
        {
            EnsureStyles();

            float uiScale = Mathf.Clamp(Screen.height / 720f, 1.0f, 2.2f);
            float vh = Screen.height / uiScale;
            Matrix4x4 prevMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(uiScale, uiScale, 1f));

            if (_isOpen)
            {
                DrawConsoleWindow(vh);
            }
            else if (GUI.Button(new Rect(14, vh - 46, 224, 32), $"[F1] QA 控制台 (FPS:{_fpsSmooth:F0})", _buttonStyle))
            {
                _isOpen = true;
            }

            GUI.matrix = prevMatrix;
        }

        private void DrawConsoleWindow(float vh)
        {
            float winY = 166f;
            float winH = Mathf.Clamp(vh - winY - 16f, 260f, 520f);
            Rect winRect = new Rect(14, winY, 412, winH);
            ProceduralUITheme.Instance.DrawPanel(winRect, _boxStyle);

            GUILayout.BeginArea(new Rect(winRect.x + 14, winRect.y + 10, winRect.width - 28, winRect.height - 20));

            GUILayout.BeginHorizontal();
            GUILayout.Label("QA / SDET Console", ProceduralUITheme.Instance.SubTitleStyle, GUILayout.Height(26));
            if (GUILayout.Button("收起 [F1]", _buttonStyle, GUILayout.Width(84), GUILayout.Height(26)))
            {
                _isOpen = false;
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(6);

            _scrollPos = GUILayout.BeginScrollView(_scrollPos);
            float monoMb = Profiler.GetMonoUsedSizeLong() / (1024f * 1024f);
            float totalMb = Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f);
            if (gameManager != null)
            {
                GUILayout.Label($"金币: {gameManager.Shop?.Gold ?? 0} | 敌人: {enemyManager?.ActiveCount ?? 0} | 掉落: {dropManager?.ActiveCoinCount ?? 0} | 异常: {ErrorLogger.SessionErrorCount}", _labelStyle);
            }
            GUILayout.Label($"FPS: {_fpsSmooth:F0} | Mono: {monoMb:F1}MB | Total: {totalMb:F1}MB", _labelStyle);

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+1000 金币", _buttonStyle, GUILayout.Height(30)))
                gameManager?.Shop?.AddGold(1000);
            if (GUILayout.Button("+5 钻石", _buttonStyle, GUILayout.Height(30)))
                gameManager?.Shop?.AddDiamonds(5);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("刷随机宝箱", _buttonStyle, GUILayout.Height(28)) && player != null)
                dropManager?.SpawnChest(player.transform.position + new Vector3(2f, 0f, 0f));
            if (GUILayout.Button("刷蓝光携钻怪", _buttonStyle, GUILayout.Height(28)))
                enemyManager?.TrySpawnAroundPlayer(hp: 20, speed: 2.2f, contactDmg: 3f, immediate: true, forceDiamond: true);
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            if (gameManager != null)
            {
                string bmState = gameManager.ForceNextBlackMarket ? "已开启" : "关闭";
                if (GUILayout.Button($"下次黑市: {bmState}", gameManager.ForceNextBlackMarket ? _activeButtonStyle : _buttonStyle, GUILayout.Height(28)))
                    gameManager.ForceNextBlackMarket = !gameManager.ForceNextBlackMarket;
            }
            if (player != null)
            {
                string godState = player.GodMode ? "已开启" : "关闭";
                if (GUILayout.Button($"无敌模式: {godState}", player.GodMode ? _activeButtonStyle : _buttonStyle, GUILayout.Height(28)))
                    player.GodMode = !player.GodMode;
            }
            GUILayout.EndHorizontal();

            if (player != null)
            {
                if (GUILayout.Button("回满血 (Heal Full HP)", _buttonStyle, GUILayout.Height(30)))
                    player.Heal(9999);
            }

            if (gameManager != null && gameManager.StateMachine.CurrentPhase == GamePhase.Combat)
            {
                if (GUILayout.Button("立刻结束本波 (测全图吸金+商店)", _buttonStyle, GUILayout.Height(30)))
                    gameManager.ForceEndCurrentWave();
            }

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("刷 10 只怪", _buttonStyle, GUILayout.Height(30))) SpawnBatch(10);
            if (GUILayout.Button("刷 50 只怪", _buttonStyle, GUILayout.Height(30))) SpawnBatch(50);
            if (GUILayout.Button("压测 250 怪", _buttonStyle, GUILayout.Height(30))) SpawnBatch(250);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("冲锋怪", _buttonStyle, GUILayout.Height(26))) SpawnArchetype("enemy_charger");
            if (GUILayout.Button("射手", _buttonStyle, GUILayout.Height(26))) SpawnArchetype("enemy_shooter");
            if (GUILayout.Button("自爆虫", _buttonStyle, GUILayout.Height(26))) SpawnArchetype("enemy_bomber");
            if (GUILayout.Button("盾卫精英", _buttonStyle, GUILayout.Height(26))) SpawnArchetype("enemy_shield_elite");
            GUILayout.EndHorizontal();

            if (GUILayout.Button("一键清屏 (Clear Enemies)", _buttonStyle, GUILayout.Height(30)))
                enemyManager?.ClearAll(dropLoot: false);

            if (GUILayout.Button(_isBenchmarking ? $"正在压测采样 ({_benchTimer:F1}s)..." : "一键 250 怪 5s 性能基线并导出报告", _buttonStyle, GUILayout.Height(30)) && !_isBenchmarking)
            {
                StartBenchmark();
            }
            GUILayout.Label(_benchSummary, _labelStyle);

            GUILayout.Space(4);
            GUILayout.Label($"时间倍速: {Time.timeScale:F1}x", _labelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("0.5x", _buttonStyle, GUILayout.Height(28))) Time.timeScale = 0.5f;
            if (GUILayout.Button("1x", _buttonStyle, GUILayout.Height(28))) Time.timeScale = 1f;
            if (GUILayout.Button("2x", _buttonStyle, GUILayout.Height(28))) Time.timeScale = 2f;
            if (GUILayout.Button("5x", _buttonStyle, GUILayout.Height(28))) Time.timeScale = 5f;
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button($"跳至第 {_jumpWaveInput} 波", _buttonStyle, GUILayout.Height(30)))
            {
                gameManager?.StateMachine.ForceJumpToWave(_jumpWaveInput, 20f);
            }
            if (GUILayout.Button("+", _buttonStyle, GUILayout.Width(42), GUILayout.Height(30)))
                _jumpWaveInput = Mathf.Min(10, _jumpWaveInput + 1);
            if (GUILayout.Button("-", _buttonStyle, GUILayout.Width(42), GUILayout.Height(30)))
                _jumpWaveInput = Mathf.Max(1, _jumpWaveInput - 1);
            GUILayout.EndHorizontal();

            if (gameManager != null && gameManager.StateMachine.CurrentPhase == GamePhase.Shop)
            {
                GUILayout.Space(6);
                if (GUILayout.Button("进入下一波 (Next Wave)", _buttonStyle, GUILayout.Height(34)))
                {
                    gameManager.ContinueToNextWave();
                }
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void SpawnBatch(int count)
        {
            if (enemyManager == null) return;
            for (int i = 0; i < count; i++)
            {
                if (!enemyManager.TrySpawnAroundPlayer()) break;
            }
        }

        private void SpawnArchetype(string enemyId)
        {
            if (enemyManager == null) return;
            int wave = gameManager != null ? gameManager.StateMachine.CurrentWave : 1;
            var cfg = ConfigDatabase.GetOrLoadDefault().GetEnemy(enemyId);
            if (cfg != null) enemyManager.SpawnFromConfig(cfg, wave);
        }
    }
}
