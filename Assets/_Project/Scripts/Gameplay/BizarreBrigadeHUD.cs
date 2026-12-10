using System.Text;
using BizarreBrigade.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BizarreBrigade.Gameplay
{
    /// <summary>
    /// Bizarre Brigade style HUD:
    /// Top-Left HP/Gold, Top-Center Wave/Timer, Top-Right Score/Synergies,
    /// Bottom Boss HP bar, Physical Shop interaction card, and K-key 3-tab Detail modal.
    /// </summary>
    public sealed class BizarreBrigadeHUD : MonoBehaviour
    {
        private GameManager _gm;
        private PlayerController _player;
        private CompanionManager _companions;
        private EnemyManager _enemies;
        private ShopArenaController _shopArena;
        private DropManager _drops;
        private readonly System.Collections.Generic.List<Vector3> _chestPositions = new System.Collections.Generic.List<Vector3>(4);

        private bool _detailOpen;
        private int _detailTab; // 0: 属性, 1: 旅伴, 2: 遗物
        private Vector2 _detailScroll;
        private string _selectedCharId = "AGong";

        private GUIStyle _titleStyle;
        private GUIStyle _waveTimerStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _centerStyle;
        private Texture2D _solidTex;

        public void Initialize(
            GameManager gm,
            PlayerController player,
            CompanionManager companions,
            EnemyManager enemies,
            ShopArenaController shopArena,
            DropManager drops = null)
        {
            _gm = gm;
            _player = player;
            _companions = companions;
            _enemies = enemies;
            _shopArena = shopArena;
            _drops = drops;
        }

        private void Update()
        {
            if (_gm != null && !_gm.IsRunStarted)
            {
                if (Input.GetKeyDown(KeyCode.J) || Input.GetKeyDown(KeyCode.Return))
                {
                    _gm.StartRun(_selectedCharId);
                }
                return;
            }

            if (Input.GetKeyDown(KeyCode.K))
            {
                _detailOpen = !_detailOpen;
                Time.timeScale = _detailOpen ? 0f : 1f;
            }
        }

        private void EnsureStyles()
        {
            if (_labelStyle != null) return;
            _solidTex = Texture2D.whiteTexture;
            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _waveTimerStyle = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
            _smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
            _buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 15, fontStyle = FontStyle.Bold };
            _centerStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        }

        private void OnGUI()
        {
            if (_gm == null) return;
            EnsureStyles();

            float scale = Mathf.Clamp(Screen.height / 720f, 1.0f, 2.2f);
            float vw = Screen.width / scale;
            float vh = Screen.height / scale;

            Matrix4x4 prev = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

            if (!_gm.IsRunStarted)
            {
                DrawCharacterSelect(vw, vh);
                GUI.matrix = prev;
                return;
            }

            DrawTopHud(vw);

            GamePhase phase = _gm.StateMachine.CurrentPhase;
            if (phase == GamePhase.Combat)
            {
                DrawBossBar(vw, vh);
                DrawOffscreenChestIndicators(vw, vh, scale);
            }
            else if (phase == GamePhase.Shop)
            {
                DrawShopInteractionCard(vw, vh);
            }
            else if (phase == GamePhase.Victory || phase == GamePhase.GameOver)
            {
                DrawEndOverlay(vw, vh, phase == GamePhase.Victory);
            }

            if (_detailOpen)
            {
                DrawDetailModal(vw, vh);
            }

            GUI.matrix = prev;
        }

        private void DrawTopHud(float vw)
        {
            var sm = _gm.StateMachine;

            // Top-Left: HP, Currencies (dynamically driven by currencies.json), Companions
            var currencies = ConfigDatabase.GetOrLoadDefault().Currencies;
            int hudCurrCount = 0;
            for (int i = 0; i < currencies.Count; i++)
            {
                if (currencies[i].showInHud) hudCurrCount++;
            }
            float panelH = Mathf.Max(102f, 60f + hudCurrCount * 24f);
            DrawRect(new Rect(14, 12, 260, panelH), new Color(0.08f, 0.10f, 0.14f, 0.85f));
            int hp = _player != null ? _player.CurrentHP : 0;
            int maxHp = _player != null ? Mathf.Max(1, _player.Stats.GetInt(StatType.MaxHP)) : 15;
            float hpRatio = Mathf.Clamp01((float)hp / maxHp);

            DrawRect(new Rect(22, 20, 244, 24), new Color(0.22f, 0.08f, 0.10f, 1f));
            DrawRect(new Rect(24, 22, 240 * hpRatio, 20), new Color(0.86f, 0.24f, 0.34f, 1f));
            GUI.Label(new Rect(24, 22, 240, 20), $"{hp} / {maxHp}", _centerStyle);

            float cy = 50f;
            if (hudCurrCount > 0)
            {
                for (int i = 0; i < currencies.Count; i++)
                {
                    var cur = currencies[i];
                    if (!cur.showInHud) continue;
                    string rightLabel = i == 0 ? $"    旅伴: {_companions?.Companions.Count ?? 0}/{_player?.Stats.GetInt(StatType.MaxCompanions) ?? 6}" : "";
                    GUI.Label(new Rect(24, cy, 244, 22), $"{cur.displayName}: {_gm.Shop.GetCurrency(cur.id)}{rightLabel}", _labelStyle);
                    cy += 24f;
                }
            }
            else
            {
                GUI.Label(new Rect(24, 52, 240, 24), $"金币: {_gm.Shop.Gold}    旅伴: {_companions?.Companions.Count ?? 0}/{_player?.Stats.GetInt(StatType.MaxCompanions) ?? 6}", _labelStyle);
                GUI.Label(new Rect(24, 78, 240, 24), $"钻石: {_gm.Shop.Diamonds}", _labelStyle);
            }

            // Top-Center: Wave & Timer
            float cx = vw * 0.5f;
            DrawRect(new Rect(cx - 110, 12, 220, 66), new Color(0.08f, 0.10f, 0.14f, 0.85f));
            GUI.Label(new Rect(cx - 105, 16, 210, 24), $"第 {sm.CurrentWave} 波", _titleStyle);
            string sub = sm.CurrentPhase == GamePhase.Shop ? (_gm.Shop.IsBlackMarket ? "黑市商店" : "商店阶段") : $"{Mathf.CeilToInt(sm.WaveTimeRemaining)}";
            GUI.Label(new Rect(cx - 105, 40, 210, 32), sub, _waveTimerStyle);

            // Top-Right: Score Capsule + Visual Synergy Progress Pills (e.g. 2/3, 1/2)
            DrawRect(new Rect(vw - 274, 12, 260, 114), new Color(0.08f, 0.10f, 0.14f, 0.85f));
            DrawRect(new Rect(vw - 262, 20, 236, 28), new Color(0.24f, 0.22f, 0.45f, 1f));
            GUI.Label(new Rect(vw - 262, 22, 236, 24), $"得分: {_gm.Score}", _centerStyle);
            DrawSynergyPills(vw - 262, 54);

            if (GUI.Button(new Rect(vw - 234, vhOrFallback() - 44, 106, 30), AudioManager.Instance != null && AudioManager.Instance.IsMuted ? "[M] 音效:关" : "[M] 音效:开", _smallStyle))
            {
                if (AudioManager.Instance != null) AudioManager.Instance.IsMuted = !AudioManager.Instance.IsMuted;
            }

            if (GUI.Button(new Rect(vw - 120, vhOrFallback() - 44, 106, 30), "[K] 详情", _smallStyle))
            {
                _detailOpen = !_detailOpen;
                Time.timeScale = _detailOpen ? 0f : 1f;
            }
        }

        private float vhOrFallback() => Mathf.Clamp(Screen.height / Mathf.Clamp(Screen.height / 720f, 1.0f, 2.2f), 400f, 1200f);

        private void DrawBossBar(float vw, float vh)
        {
            if (_enemies == null || _enemies.ActiveBoss == null || _enemies.ActiveBoss.IsDead) return;
            EnemyAgent boss = _enemies.ActiveBoss;
            float ratio = Mathf.Clamp01((float)boss.CurrentHP / Mathf.Max(1, boss.MaxHP));

            float bw = Mathf.Min(560f, vw - 120f);
            float bx = (vw - bw) * 0.5f;
            float by = vh - 58f;

            GUI.Label(new Rect(bx, by - 24f, bw, 22f), boss.BossName ?? "暗影梦魇", _labelStyle);
            DrawRect(new Rect(bx, by, bw, 20f), new Color(0.15f, 0.05f, 0.08f, 0.9f));
            DrawRect(new Rect(bx + 2, by + 2, (bw - 4) * ratio, 16f), new Color(0.92f, 0.22f, 0.24f, 1f));
        }

        private void DrawOffscreenChestIndicators(float vw, float vh, float scale)
        {
            if (_drops == null || Camera.main == null) return;
            _drops.FillActiveChestPositions(_chestPositions);
            if (_chestPositions.Count == 0) return;

            Camera cam = Camera.main;
            for (int i = 0; i < _chestPositions.Count; i++)
            {
                Vector3 sp = cam.WorldToScreenPoint(_chestPositions[i]);
                if (sp.z < 0f) continue;

                float gx = sp.x / scale;
                float gy = (Screen.height - sp.y) / scale;
                bool onScreen = gx >= 20f && gx <= vw - 20f && gy >= 20f && gy <= vh - 20f;
                if (onScreen) continue;

                float clampedX = Mathf.Clamp(gx, 46f, vw - 110f);
                float clampedY = Mathf.Clamp(gy, 110f, vh - 56f);
                DrawRect(new Rect(clampedX - 4, clampedY - 4, 86f, 28f), new Color(0.75f, 0.56f, 0.12f, 0.92f));
                GUI.Label(new Rect(clampedX, clampedY - 2, 78f, 24f), "宝箱在此", _smallStyle);
            }
        }

        private void DrawShopInteractionCard(float vw, float vh)
        {
            if (_shopArena == null) return;

            float cw = Mathf.Min(560f, vw - 40f);
            float cx = (vw - cw) * 0.5f;
            float cy = vh - 160f;

            if (_shopArena.CurrentInteractType == ShopInteractType.None)
            {
                DrawRect(new Rect(cx, vh - 54f, cw, 38f), new Color(0.08f, 0.10f, 0.14f, 0.85f));
                string banner = _gm.Shop.IsBlackMarket
                    ? "黑市商人降临：消耗【钻石 / 血量 / 血量上限】购买特殊旅伴与黑市遗物！"
                    : "商店关卡：WASD 走近上方木箱查看/购买，蓝色刷新台刷新，下方绿色传送门进入下一波";
                GUI.Label(new Rect(cx + 10, vh - 48f, cw - 20, 26f), banner, _centerStyle);
                return;
            }

            DrawRect(new Rect(cx, cy, cw, 144f), _gm.Shop.IsBlackMarket ? new Color(0.16f, 0.08f, 0.22f, 0.96f) : new Color(0.10f, 0.12f, 0.17f, 0.95f));

            if (_shopArena.CurrentInteractType == ShopInteractType.OfferSlot)
            {
                ShopOffer offer = _gm.Shop.GetSlot(_shopArena.CurrentSlotIndex);
                if (offer == null) return;
                var entry = _companions?.GetCatalogEntry(offer.Id);
                int price = _gm.Shop.GetOfferFinalPrice(offer, _player.Stats.Get(StatType.ShopDiscount), _gm.StateMachine.CurrentWave);
                var currCfg = ConfigDatabase.GetOrLoadDefault().GetCurrency(offer.CurrencyId);
                string unit = currCfg != null
                    ? currCfg.displayName
                    : offer.Currency switch
                    {
                        CurrencyType.Diamond => "钻石",
                        CurrencyType.CurrentHP => "当前血量",
                        CurrencyType.MaxHP => "血量上限",
                        _ => "金币"
                    };

                string tagPreview = "";
                if (offer.IsCompanion && entry != null && entry.Tags.Length > 0)
                {
                    var parts = new System.Collections.Generic.List<string>(entry.Tags.Length);
                    foreach (var t in entry.Tags)
                    {
                        int cur = _companions.ActiveSynergies.TryGetValue(t, out var st) ? st.Count : 0;
                        int next = st.NextThreshold > 0 ? st.NextThreshold : SynergyCalculator.GetThresholds(t)[0];
                        parts.Add($"{SynergyCalculator.GetTagDisplayName(t)} {cur}/{next}");
                    }
                    tagPreview = $"  [{string.Join(" · ", parts)}]";
                }

                GUI.Label(new Rect(cx + 18, cy + 12, cw - 180, 28), $"{offer.DisplayName}  ({(offer.IsCompanion ? "旅伴" : "道具")}){tagPreview}", _titleStyle);
                GUI.Label(new Rect(cx + 18, cy + 44, cw - 180, 82), entry != null ? entry.Description : "", _labelStyle);

                if (offer.IsPurchased)
                {
                    GUI.enabled = false;
                    GUI.Button(new Rect(cx + cw - 160, cy + 20, 142, 44), "已售罄", _buttonStyle);
                    GUI.enabled = true;
                }
                else
                {
                    if (GUI.Button(new Rect(cx + cw - 160, cy + 20, 142, 44), $"{price} {unit} [J]", _buttonStyle))
                    {
                        _shopArena.TryBuySlot(_shopArena.CurrentSlotIndex);
                    }
                    string lockTxt = offer.IsLocked ? "已锁定" : "锁定";
                    if (GUI.Button(new Rect(cx + cw - 160, cy + 74, 142, 36), lockTxt, _smallStyle))
                    {
                        _gm.Shop.ToggleLock(_shopArena.CurrentSlotIndex);
                    }
                }
            }
            else if (_shopArena.CurrentInteractType == ShopInteractType.RerollStation)
            {
                int cost = _gm.Shop.GetCurrentRerollCost(_player.Stats.Get(StatType.RerollDiscount));
                GUI.Label(new Rect(cx + 20, cy + 22, cw - 40, 32), $"刷新商店商品（本次消耗 {cost} 金币）", _titleStyle);
                if (GUI.Button(new Rect(cx + cw * 0.5f - 100, cy + 74, 200, 44), $"刷新商品 [J]", _buttonStyle))
                {
                    _shopArena.TryReroll();
                }
            }
            else if (_shopArena.CurrentInteractType == ShopInteractType.NextWavePortal)
            {
                GUI.Label(new Rect(cx + 20, cy + 22, cw - 40, 32), $"准备就绪：进入第 {_gm.StateMachine.CurrentWave + 1} 波", _titleStyle);
                if (GUI.Button(new Rect(cx + cw * 0.5f - 110, cy + 74, 220, 44), $"出发下一波 [J]", _buttonStyle))
                {
                    _gm.ContinueToNextWave();
                }
            }
        }

        private void DrawDetailModal(float vw, float vh)
        {
            DrawRect(new Rect(0, 0, vw, vh), new Color(0.02f, 0.04f, 0.08f, 0.78f));
            float w = Mathf.Min(720f, vw - 40f);
            float h = Mathf.Min(580f, vh - 40f);
            float x = (vw - w) * 0.5f, y = (vh - h) * 0.5f;
            DrawRect(new Rect(x, y, w, h), new Color(0.10f, 0.14f, 0.21f, 0.98f));

            // Top 3 official pill tabs: 属性 / 旅伴 / 遗物
            string[] tabTitles = { "属性", "旅伴", "遗物" };
            float tabW = 136f;
            float tabsStartX = x + (w - tabW * 3f - 24f) * 0.5f;
            for (int i = 0; i < 3; i++)
            {
                float tx = tabsStartX + i * (tabW + 12f);
                bool active = _detailTab == i;
                DrawRect(new Rect(tx - 2, y + 14, tabW + 4, 40), active ? new Color(0.45f, 0.85f, 0.98f, 1f) : new Color(0.20f, 0.26f, 0.36f, 1f));
                DrawRect(new Rect(tx, y + 16, tabW, 36), active ? new Color(0.18f, 0.28f, 0.42f, 1f) : new Color(0.12f, 0.16f, 0.24f, 1f));
                if (GUI.Button(new Rect(tx, y + 16, tabW, 36), tabTitles[i], _centerStyle))
                {
                    _detailTab = i;
                    _detailScroll = Vector2.zero;
                }
            }

            if (GUI.Button(new Rect(x + w - 96, y + 18, 80, 32), "关闭 [K]", _smallStyle))
            {
                _detailOpen = false;
                Time.timeScale = 1f;
            }

            Rect contentRect = new Rect(x + 22, y + 68, w - 44, h - 86);
            if (_detailTab == 0) DrawStatsTab(contentRect);
            else if (_detailTab == 1) DrawCompanionsTab(contentRect);
            else DrawRelicsTab(contentRect);
        }

        private void DrawStatsTab(Rect area)
        {
            if (_player == null) return;
            var s = _player.Stats;

            // Top 2x4 Grid matching official Bizarre Brigade layout
            (string name, string val, Color col)[] topGrid =
            {
                ("生命", $"{_player.CurrentHP}/{s.GetInt(StatType.MaxHP)}", new Color(0.35f, 0.88f, 0.42f)),
                ("碰撞伤害", $"{s.GetInt(StatType.CollisionDmg)}", new Color(0.95f, 0.45f, 0.35f)),
                ("生命恢复", $"{s.Get(StatType.HPRegen):F0}", new Color(0.85f, 0.92f, 0.35f)),
                ("攻击范围", $"{s.Get(StatType.AttackRange):F0}", new Color(0.42f, 0.82f, 0.95f)),
                ("穿透数量", $"{s.GetInt(StatType.Pierce)}", new Color(0.65f, 0.72f, 0.95f)),
                ("暴击率", $"{s.Get(StatType.CritRate) * 100f:F0}%", new Color(0.98f, 0.72f, 0.22f)),
                ("分数倍率", $"{s.Get(StatType.ScoreMultiplier) * 100f:F0}%", new Color(0.45f, 0.85f, 0.85f)),
                ("速度", $"{s.Get(StatType.MoveSpeed):F1}", new Color(0.55f, 0.88f, 0.95f))
            };

            float cellW = (area.width - 14f) * 0.5f;
            float cellH = 38f;
            for (int i = 0; i < topGrid.Length; i++)
            {
                int colIdx = i % 2;
                int rowIdx = i / 2;
                float cx = area.x + colIdx * (cellW + 14f);
                float cy = area.y + rowIdx * (cellH + 8f);
                DrawRect(new Rect(cx, cy, cellW, cellH), new Color(0.06f, 0.09f, 0.14f, 0.95f));
                DrawRect(new Rect(cx + 8, cy + 9, 20, 20), topGrid[i].col);
                GUI.Label(new Rect(cx + 36, cy + 8, cellW - 110, 24), topGrid[i].name, _labelStyle);
                GUI.Label(new Rect(cx + cellW - 76, cy + 8, 66, 24), topGrid[i].val, _centerStyle);
            }

            // Bottom scrollable detailed attribute list
            float listTop = area.y + 4 * (cellH + 8f) + 6f;
            Rect scrollViewRect = new Rect(area.x, listTop, area.width, area.yMax - listTop);

            float armor = s.Get(StatType.Armor);
            float dmgReduction = armor >= 0f ? (1f - 100f / (100f + armor * 5f)) * 100f : -(armor * 2f);
            var rows = new System.Collections.Generic.List<(string name, string desc, string val, Color col)>
            {
                ("护甲", $"主角受到的伤害 {(armor >= 0 ? "-" : "+")}{Mathf.Abs(dmgReduction):F0}%", $"{armor:F0}", new Color(0.65f, 0.72f, 0.82f)),
                ("近程伤害", "提升近战旅伴固定伤害，并提升主角击飞伤害", $"+{s.Get(StatType.BrigadeMeleeDmg):F0}", new Color(0.95f, 0.55f, 0.30f)),
                ("远程伤害", "提升远程旅伴固定伤害（包含旅伴、主角）", $"+{s.Get(StatType.BrigadeRangedDmg):F0}", new Color(0.45f, 0.75f, 0.98f)),
                ("额外伤害", "提升所有伤害的百分比（包含主角、旅伴）", $"{s.Get(StatType.DamagePct) * 100f:F0}%", new Color(0.95f, 0.35f, 0.35f)),
                ("寻宝", "提高商店出现的遗物与道具品质", $"{s.Get(StatType.Treasure):F0}", new Color(0.95f, 0.80f, 0.25f)),
                ("幸运", "提高商品品质，并提高掉落心与商店旅伴概率", $"{s.Get(StatType.Luck):F0}", new Color(0.45f, 0.92f, 0.45f)),
                ("闪避", "上限为 60%，即免疫本次受到的伤害", $"{s.Get(StatType.DodgeRate) * 100f:F0}%", new Color(0.55f, 0.85f, 0.95f)),
                ("攻击速度", "降低主角与旅伴的攻击冷却间隔", $"{(s.Get(StatType.AttackSpeed) + s.Get(StatType.BrigadeAttackSpeed)) * 100f:F0}%", new Color(0.95f, 0.65f, 0.25f)),
                ("工资", "每波结束获得等于工资数值的金币", $"{s.Get(StatType.Harvesting):F0}", new Color(0.98f, 0.82f, 0.20f))
            };

            var customStats = ConfigDatabase.GetOrLoadDefault().CustomStats;
            for (int i = 0; i < customStats.Count; i++)
            {
                var cs = customStats[i];
                if (!cs.showInPanel) continue;
                float val = s.GetByKey(cs.id);
                string formatted = cs.isPercent ? $"{val * 100f:F0}%" : $"{val:F1}";
                rows.Add((cs.displayName, $"自定义特化属性 ({cs.id})", formatted, new Color(0.75f, 0.55f, 0.98f)));
            }

            float rowH = 54f;
            Rect viewContent = new Rect(0, 0, area.width - 20f, rows.Count * (rowH + 6f));
            _detailScroll = GUI.BeginScrollView(scrollViewRect, _detailScroll, viewContent);
            for (int i = 0; i < rows.Count; i++)
            {
                float ry = i * (rowH + 6f);
                DrawRect(new Rect(0, ry, viewContent.width, rowH), new Color(0.06f, 0.09f, 0.14f, 0.95f));
                DrawRect(new Rect(10, ry + 11, 24, 24), rows[i].col);
                GUI.Label(new Rect(44, ry + 6, viewContent.width - 130, 22), rows[i].name, _labelStyle);
                GUI.Label(new Rect(44, ry + 28, viewContent.width - 130, 20), rows[i].desc, _smallStyle);
                GUI.Label(new Rect(viewContent.width - 80, ry + 14, 70, 26), rows[i].val, _centerStyle);
            }
            GUI.EndScrollView();
        }

        private void DrawCompanionsTab(Rect area)
        {
            if (_companions == null || _player == null) return;
            Rect viewContent = new Rect(0, 0, area.width - 20f, 520f);
            _detailScroll = GUI.BeginScrollView(area, _detailScroll, viewContent);

            float y = 0f;
            // Section 1: Synergies with progress (e.g. 2/3, 1/2)
            string synText = BuildDetailedSynergyText();
            float synBoxH = Mathf.Max(64f, 24f + (_companions.ActiveSynergies.Count * 22f));
            GUI.Label(new Rect(0, y, viewContent.width, 24), "羁绊", _labelStyle);
            y += 28f;
            DrawRect(new Rect(0, y, viewContent.width, synBoxH), new Color(0.06f, 0.09f, 0.14f, 0.95f));
            GUI.Label(new Rect(14, y + 10, viewContent.width - 28, synBoxH - 16f), synText, _smallStyle);
            y += synBoxH + 12f;

            // Section 2: Protagonist
            GUI.Label(new Rect(0, y, viewContent.width, 24), "主角", _labelStyle);
            y += 28f;
            DrawRect(new Rect(0, y, viewContent.width, 82f), new Color(0.06f, 0.09f, 0.14f, 0.95f));
            DrawRect(new Rect(14, y + 17, 46, 46), new Color(0.35f, 0.85f, 0.45f));
            GUI.Label(new Rect(74, y + 10, viewContent.width - 90, 64f), GetProtagonistSummary(), _smallStyle);
            y += 94f;

            // Section 3: Recruited Companions
            GUI.Label(new Rect(0, y, viewContent.width, 24), $"旅伴 ({_companions.Companions.Count} / {_player.Stats.GetInt(StatType.MaxCompanions)})", _labelStyle);
            y += 28f;

            if (_companions.Companions.Count == 0)
            {
                DrawRect(new Rect(0, y, viewContent.width, 54f), new Color(0.06f, 0.09f, 0.14f, 0.95f));
                GUI.Label(new Rect(14, y + 16, viewContent.width - 28, 24f), "暂未招募旅伴（波次结束可在商店木箱购买）", _smallStyle);
            }
            else
            {
                for (int i = 0; i < _companions.Companions.Count; i++)
                {
                    var c = _companions.Companions[i].Config;
                    DrawRect(new Rect(0, y, viewContent.width, 62f), new Color(0.06f, 0.09f, 0.14f, 0.95f));
                    DrawRect(new Rect(14, y + 13, 36, 36), c.ThemeColor);
                    GUI.Label(new Rect(62, y + 8, viewContent.width - 80, 22f), c.DisplayName, _labelStyle);
                    GUI.Label(new Rect(62, y + 30, viewContent.width - 80, 24f), c.Description.Replace('\n', ' '), _smallStyle);
                    y += 68f;
                }
            }
            GUI.EndScrollView();
        }

        private void DrawRelicsTab(Rect area)
        {
            if (_companions == null) return;
            var items = _companions.PurchasedItemCounts;

            if (items.Count == 0)
            {
                DrawRect(new Rect(area.x, area.y, area.width, 80f), new Color(0.06f, 0.09f, 0.14f, 0.95f));
                GUI.Label(new Rect(area.x + 20, area.y + 26, area.width - 40, 28f), "本局暂未获得遗物道具", _centerStyle);
                return;
            }

            Rect viewContent = new Rect(0, 0, area.width - 20f, items.Count * 70f);
            _detailScroll = GUI.BeginScrollView(area, _detailScroll, viewContent);
            float y = 0f;
            foreach (var kvp in items)
            {
                var entry = _companions.GetCatalogEntry(kvp.Key);
                if (entry == null) continue;
                DrawRect(new Rect(0, y, viewContent.width, 62f), new Color(0.06f, 0.09f, 0.14f, 0.95f));
                DrawRect(new Rect(14, y + 13, 36, 36), entry.ThemeColor);
                GUI.Label(new Rect(62, y + 8, viewContent.width - 140, 22f), $"{entry.DisplayName}   x{kvp.Value}", _labelStyle);
                GUI.Label(new Rect(62, y + 30, viewContent.width - 80, 24f), entry.Description.Replace('\n', ' '), _smallStyle);
                y += 68f;
            }
            GUI.EndScrollView();
        }

        private string BuildDetailedSynergyText()
        {
            if (_companions == null || _companions.ActiveSynergies.Count == 0)
                return "暂无羁绊效果（招募带相同标签的旅伴可激活阶梯加成）";

            StringBuilder sb = new StringBuilder();
            foreach (var kvp in _companions.ActiveSynergies)
            {
                var st = kvp.Value;
                string tagName = SynergyCalculator.GetTagDisplayName(kvp.Key);
                string status = st.ActiveTier > 0 ? $"已激活 {st.ActiveTier} 阶" : "未激活";
                string effect = kvp.Key switch
                {
                    SynergyTag.Primitive => $"原始人攻速 +{SynergyCalculator.GetPrimitiveAttackSpeedBonus(st.Count) * 100f:F0}%",
                    SynergyTag.Economy => $"每波结束 +{SynergyCalculator.GetEconomyWaveGoldBonus(st.Count)} 金币",
                    SynergyTag.Psychic => $"全队伤害 +{SynergyCalculator.GetPsychicDamageBonus(st.Count) * 100f:F0}%",
                    SynergyTag.Blade => $"近战固定伤 +{SynergyCalculator.GetBladeMeleeBonus(st.Count):F0}",
                    SynergyTag.Frost => $"护甲 +{SynergyCalculator.GetFrostArmorBonus(st.Count):F0}，移速加成",
                    SynergyTag.Curse => $"暴击伤害 +{SynergyCalculator.GetCurseCritDmgBonus(st.Count) * 100f:F0}%",
                    _ => ""
                };
                sb.AppendLine($"【{tagName} {st.Count}/{st.NextThreshold}】({status})：{effect}");
            }
            return sb.ToString().TrimEnd();
        }

        private string GetProtagonistSummary()
        {
            if (_player == null) return "";
            if (_player.CharacterConfig != null)
            {
                return $"{_player.CharacterConfig.displayName}：{_player.CharacterConfig.subtitle}";
            }
            return _player.SelectedCharacter switch
            {
                CharacterId.DaiDai => "袋袋（挂机吸金流）：战斗移速锁 0（商店可移动），全图无限吸金，初始护甲 +15、生命 +15、回血 +1.5/s。",
                CharacterId.CardKing => "卡牌国王（共享流）：自身不自动射击，旅伴上限 +2，初始伤害 +25%、暴击 +15% 并赋能全队。",
                _ => "阿工（均衡型）：无属性惩罚，开局自带 1 只眯眼狐，可自由构筑任意流派。"
            };
        }

        private void DrawEndOverlay(float vw, float vh, bool victory)
        {
            DrawRect(new Rect(0, 0, vw, vh), new Color(0f, 0f, 0f, 0.75f));
            float w = 440f, h = 260f;
            Rect box = new Rect((vw - w) * 0.5f, (vh - h) * 0.5f, w, h);
            DrawRect(box, new Color(0.11f, 0.13f, 0.18f, 0.98f));

            GUI.Label(new Rect(box.x + 20, box.y + 24, w - 40, 36),
                victory ? "VICTORY! 通关全部波次" : "DEFEAT! 挑战失败", _titleStyle);
            GUI.Label(new Rect(box.x + 20, box.y + 74, w - 40, 88),
                $"本次成绩: {_gm.Score}\n最好成绩: {_gm.SaveData?.bestScore ?? _gm.Score}\n到达波次: {_gm.StateMachine.CurrentWave} / {_gm.StateMachine.MaxWaves}\n招募旅伴: {_companions?.Companions.Count ?? 0}",
                _centerStyle);

            if (GUI.Button(new Rect(box.x + 110, box.y + 178, w - 220, 46), "重新开始 (Restart)", _buttonStyle))
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
        }

        private void DrawCharacterSelect(float vw, float vh)
        {
            DrawRect(new Rect(0, 0, vw, vh), new Color(0.05f, 0.06f, 0.09f, 0.88f));
            float w = Mathf.Min(800f, vw - 40f);
            float h = Mathf.Min(480f, vh - 40f);
            float x = (vw - w) * 0.5f;
            float y = (vh - h) * 0.5f;

            DrawRect(new Rect(x, y, w, h), new Color(0.11f, 0.13f, 0.18f, 0.98f));
            GUI.Label(new Rect(x + 20, y + 18, w - 40, 32), "选择挥梦者（Character Select）", _titleStyle);

            var chars = ConfigDatabase.GetOrLoadDefault().Characters;
            if (chars.Count == 0)
            {
                if (GUI.Button(new Rect(x + w * 0.5f - 130, y + h - 72, 260, 48), "开始游戏 [J / Enter]", _buttonStyle))
                {
                    _gm.StartRun(_selectedCharId);
                }
                return;
            }

            CharacterConfigDto current = chars[0];
            int cols = Mathf.Min(4, Mathf.Max(1, chars.Count));
            float gap = 10f;
            float btnW = (w - 56f - gap * (cols - 1)) / cols;
            for (int i = 0; i < chars.Count; i++)
            {
                var ch = chars[i];
                int colIdx = i % cols;
                int rowIdx = i / cols;
                float bx = x + 28f + colIdx * (btnW + gap);
                float by = y + 62f + rowIdx * 64f;
                bool selected = string.Equals(_selectedCharId, ch.id, System.StringComparison.OrdinalIgnoreCase);
                if (selected) current = ch;

                if (!ColorUtility.TryParseHtmlString(ch.colorHex, out Color col)) col = new Color(0.35f, 0.80f, 0.45f);
                DrawRect(new Rect(bx, by, btnW, 56), selected ? col : new Color(0.18f, 0.20f, 0.26f, 1f));
                if (GUI.Button(new Rect(bx + 4, by + 4, btnW - 8, 48), ch.displayName, _smallStyle))
                {
                    _selectedCharId = ch.id;
                    current = ch;
                }
            }

            int rowCount = Mathf.CeilToInt((float)chars.Count / cols);
            float detailY = y + 72f + rowCount * 64f;
            float detailH = Mathf.Max(100f, y + h - 86f - detailY);
            DrawRect(new Rect(x + 28, detailY, w - 56, detailH), new Color(0.08f, 0.09f, 0.13f, 0.95f));

            string modSummary = current.modules != null && current.modules.Length > 0
                ? $"\n挂载积木模块: {string.Join(" · ", System.Array.ConvertAll(current.modules, m => Modules.AbilityModuleRegistry.GetMetadata(m.moduleId)?.DisplayName ?? m.moduleId))}"
                : "";
            GUI.Label(new Rect(x + 48, detailY + 14, w - 96, detailH - 24f), $"{current.displayName}\n\n{current.subtitle}{modSummary}", _labelStyle);

            if (GUI.Button(new Rect(x + w * 0.5f - 130, y + h - 72, 260, 48), "开始游戏 [J / Enter]", _buttonStyle))
            {
                _gm.StartRun(_selectedCharId);
            }
        }

        private void DrawSynergyPills(float startX, float startY)
        {
            if (_companions == null || _companions.ActiveSynergies.Count == 0)
            {
                GUI.Label(new Rect(startX, startY, 236, 24), "羁绊: 暂无 (买旅伴激活)", _smallStyle);
                return;
            }

            int idx = 0;
            const float pillW = 76f;
            const float pillH = 26f;
            foreach (var kvp in _companions.ActiveSynergies)
            {
                if (idx >= 6) break;
                int col = idx % 3;
                int row = idx / 3;
                float px = startX + col * (pillW + 4f);
                float py = startY + row * (pillH + 4f);

                var st = kvp.Value;
                Color bg = st.ActiveTier > 0
                    ? new Color(0.20f, 0.56f, 0.34f, 0.95f)
                    : new Color(0.18f, 0.21f, 0.28f, 0.95f);

                DrawRect(new Rect(px, py, pillW, pillH), bg);
                string label = $"{SynergyCalculator.GetTagDisplayName(kvp.Key)} {st.Count}/{st.NextThreshold}";
                GUI.Label(new Rect(px + 2, py + 2, pillW - 4, pillH - 4), label, _smallStyle);
                idx++;
            }
        }

        private void DrawRect(Rect rect, Color col)
        {
            Color prev = GUI.color;
            GUI.color = col;
            GUI.DrawTexture(rect, _solidTex);
            GUI.color = prev;
        }
    }
}
