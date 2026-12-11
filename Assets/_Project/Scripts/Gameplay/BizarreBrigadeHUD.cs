using System;
using System.Collections.Generic;
using System.Text;
using BizarreBrigade.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BizarreBrigade.Gameplay
{
    /// <summary>
    /// Bizarre Brigade Handheld Arcade HUD:
    /// Deep navy console shell, recessed obsidian text wells, purple portrait slots,
    /// cyan-white active highlights, and semantic rich-text stat coloring.
    /// </summary>
    public sealed class BizarreBrigadeHUD : MonoBehaviour
    {
        private GameManager _gm;
        private PlayerController _player;
        private CompanionManager _companions;
        private EnemyManager _enemies;
        private ShopArenaController _shopArena;
        private DropManager _drops;
        private readonly List<Vector3> _chestPositions = new List<Vector3>(4);

        private bool _detailOpen;
        private int _detailTab; // 0: 属性, 1: 旅伴, 2: 遗物
        private Vector2 _detailScroll;
        private Vector2 _trainingScroll;
        private bool _trainingPanelOpen = true;
        private string _selectedCharId = "AGong";
        private float _screenFlashTimer;
        private float _screenFlashDuration = 0.12f;
        private Color _screenFlashColor;

        public bool IsPointerOverBlockingUI { get; private set; }
        public bool IsPointerOverChainButtons { get; private set; }

        public void TriggerScreenFlash(Color color, float duration = 0.12f)
        {
            _screenFlashColor = color;
            _screenFlashDuration = Mathf.Max(0.04f, duration);
            _screenFlashTimer = _screenFlashDuration;
        }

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
            if (_screenFlashTimer > 0f)
            {
                _screenFlashTimer = Mathf.Max(0f, _screenFlashTimer - Time.unscaledDeltaTime);
            }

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

            if (_gm != null && _gm.IsTrainingMode)
            {
                if (Input.GetKeyDown(KeyCode.T))
                {
                    _trainingPanelOpen = !_trainingPanelOpen;
                }
                if (_gm.StateMachine != null && _gm.StateMachine.CurrentPhase == GamePhase.Combat)
                {
                    if (Input.GetKeyDown(KeyCode.Alpha1)) _gm.TriggerTrainingTelegraph(TelegraphWarningKind.YellowParry);
                    if (Input.GetKeyDown(KeyCode.Alpha2)) _gm.TriggerTrainingTelegraph(TelegraphWarningKind.RedDodge);
                    if (Input.GetKeyDown(KeyCode.Alpha3)) _gm.ResetTrainingCooldownsAndVitals();
                }
            }
        }

        private void OnGUI()
        {
            var t = ProceduralUITheme.Instance;
            if (_gm == null || t == null) return;

            float scale = Mathf.Clamp(Screen.height / 720f, 1.0f, 2.2f);
            float vw = Screen.width / scale;
            float vh = Screen.height / scale;

            Matrix4x4 prev = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

            if (!_gm.IsRunStarted)
            {
                DrawCharacterSelect(t, vw, vh);
                GUI.matrix = prev;
                return;
            }

            if (_gm.StateMachine == null)
            {
                GUI.matrix = prev;
                return;
            }

            DrawTopHud(t, vw, vh);

            GamePhase phase = _gm.StateMachine.CurrentPhase;
            if (phase == GamePhase.Combat)
            {
                DrawCombatVignette(t, vw, vh, scale);
                DrawActionControlPills(t, vw, vh);
                DrawBossBar(t, vw, vh);
                DrawOffscreenChestIndicators(t, vw, vh, scale);
                if (_gm.IsTrainingMode)
                {
                    DrawTrainingControlPanel(t, vw, vh);
                }
            }
            else if (phase == GamePhase.Shop)
            {
                if (_gm.HasPendingResonia)
                {
                    DrawResoniaChoiceOverlay(t, vw, vh);
                }
                else
                {
                    DrawShopInteractionCard(t, vw, vh);
                }
            }
            else if (phase == GamePhase.Victory || phase == GamePhase.GameOver)
            {
                DrawEndOverlay(t, vw, vh, phase == GamePhase.Victory);
            }

            if (_detailOpen)
            {
                DrawDetailModal(t, vw, vh);
            }

            if (_screenFlashTimer > 0f)
            {
                Color prevCol = GUI.color;
                Color c = _screenFlashColor;
                c.a = _screenFlashColor.a * (_screenFlashTimer / _screenFlashDuration);
                GUI.color = c;
                GUI.DrawTexture(new Rect(0, 0, vw, vh), Texture2D.whiteTexture);
                GUI.color = prevCol;
            }

            GUI.matrix = prev;
        }

        private PixelSpriteKind GetActiveHeroSpriteKind()
        {
            if (_player == null) return PixelSpriteKind.Hero;
            if (_player.CharacterConfig != null)
                return ProceduralUITheme.ParseCharacterSpriteKind(_player.CharacterConfig.spriteKind);
            return _player.SelectedCharacter switch
            {
                CharacterId.DaiDai => PixelSpriteKind.HeroDaiDai,
                CharacterId.CardKing => PixelSpriteKind.HeroCardKing,
                _ => PixelSpriteKind.Hero
            };
        }

        private void DrawTopHud(ProceduralUITheme t, float vw, float vh)
        {
            if (_gm == null || _gm.StateMachine == null || t == null) return;
            var sm = _gm.StateMachine;
            var shop = _gm.Shop;

            // --- Top-Left: Circular Avatar + Attached Capsule HP Bar + Floating Currencies (Bizarre Brigade official HUD) ---
            int hp = _player != null ? _player.CurrentHP : 0;
            int maxHp = _player != null ? Mathf.Max(1, _player.Stats.GetInt(StatType.MaxHP)) : 15;
            float hpRatio = Mathf.Clamp01((float)hp / maxHp);
            bool lowHp = hpRatio <= 0.30f;

            // Draw HP capsule bar first so circular hero frame sits cleanly overlapping its left end
            t.DrawCapsuleHPBar(new Rect(62, 26, 178, 28), hpRatio, $"{hp} / {maxHp}", lowHp);
            Texture2D avatarTex = RuntimeSpriteFactory.GetPortraitTexture(GetActiveHeroSpriteKind());
            t.DrawCircularAvatar(new Rect(18, 12, 56, 56), avatarTex);

            var currencies = ConfigDatabase.GetOrLoadDefault().Currencies;
            int hudCurrCount = 0;
            for (int i = 0; i < currencies.Count; i++)
            {
                if (currencies[i].showInHud) hudCurrCount++;
            }

            float cy = 74f;
            if (hudCurrCount > 0)
            {
                bool firstRow = true;
                for (int i = 0; i < currencies.Count; i++)
                {
                    var cur = currencies[i];
                    if (!cur.showInHud) continue;

                    Texture2D icon = t.GetCurrencyIconTexture(cur.id);
                    if (icon != null)
                    {
                        GUI.DrawTexture(new Rect(24, cy + 2, 22, 22), icon, ScaleMode.ScaleToFit, true);
                    }

                    string valStr = (shop != null ? shop.GetCurrency(cur.id) : 0).ToString();
                    ProceduralUITheme.DrawOutlinedText(
                        new Rect(52, cy, 84, 26),
                        valStr,
                        t.SubTitleStyle,
                        Color.white,
                        Color.black,
                        1.6f);

                    if (firstRow)
                    {
                        int compCnt = _companions?.Companions.Count ?? 0;
                        int compMax = _player?.Stats.GetInt(StatType.MaxCompanions) ?? 6;
                        t.DrawPanel(new Rect(128, cy + 2, 92, 22), t.SlotPurpleStyle);
                        ProceduralUITheme.DrawShadowText(
                            new Rect(128, cy + 2, 92, 22),
                            $"旅伴 {compCnt}/{compMax}",
                            t.BadgeTextStyle,
                            new Color(0.92f, 0.96f, 1f),
                            Color.black);
                        firstRow = false;
                    }
                    cy += 28f;
                }
            }
            else
            {
                int compCnt = _companions?.Companions.Count ?? 0;
                int compMax = _player?.Stats.GetInt(StatType.MaxCompanions) ?? 6;
                ProceduralUITheme.DrawOutlinedText(new Rect(24, cy, 100, 24), $"金币 {(shop != null ? shop.Gold : 0)}", t.LabelStyle, Color.white, Color.black, 1.5f);
                ProceduralUITheme.DrawShadowText(new Rect(128, cy + 2, 92, 22), $"旅伴 {compCnt}/{compMax}", t.BadgeTextStyle, Color.white, Color.black);
                ProceduralUITheme.DrawOutlinedText(new Rect(24, cy + 28, 100, 24), $"钻石 {(shop != null ? shop.Diamonds : 0)}", t.LabelStyle, ProceduralUITheme.CyanText, Color.black, 1.5f);
            }

            // --- Top-Center: Clean Floating Wave & Countdown ---
            float cx = vw * 0.5f;
            ProceduralUITheme.DrawOutlinedText(
                new Rect(cx - 100, 12, 200, 28),
                _gm.IsTrainingMode ? "木桩训练场" : $"第 {sm.CurrentWave} 波",
                t.TitleStyle,
                _gm.IsTrainingMode ? ProceduralUITheme.CyanText : Color.white,
                Color.black,
                1.8f);

            if (sm.CurrentPhase == GamePhase.Shop)
            {
                bool isBm = shop != null && shop.IsBlackMarket;
                string sub = isBm ? "蚀梦黑市" : "商店整备";
                Color subCol = isBm ? new Color(0.88f, 0.58f, 1f) : ProceduralUITheme.GreenText;
                ProceduralUITheme.DrawOutlinedText(new Rect(cx - 100, 40, 200, 34), sub, t.TitleStyle, subCol, Color.black, 1.8f);
            }
            else if (_gm.IsTrainingMode)
            {
                int chainCnt = _player != null ? _player.BulletTimeChainCount : 0;
                int chainTier = _player != null ? _player.BulletTimeChainTier : 0;
                string immortalTag = _gm.TrainingImmortalTargets ? "锁血:开" : "锁血:关";
                ProceduralUITheme.DrawOutlinedText(
                    new Rect(cx - 210, 40, 420, 26),
                    $"总伤:{_gm.TrainingTotalDamage}  最近:{_gm.TrainingLastHitDamage}  最高:{_gm.TrainingMaxHitDamage}  |  弹反:{_gm.TrainingParryCount} 闪避:{_gm.TrainingDodgeCount} 连携:{chainCnt}(T{chainTier})  [{immortalTag}]",
                    t.BadgeTextStyle,
                    ProceduralUITheme.AmberText,
                    Color.black,
                    1.2f);
            }
            else
            {
                int sec = Mathf.CeilToInt(sm.WaveTimeRemaining);
                bool urgent = sec <= 5 && sec > 0;
                Color timerCol = urgent ? ProceduralUITheme.RedText : Color.white;
                ProceduralUITheme.DrawOutlinedText(new Rect(cx - 100, 38, 200, 38), sec.ToString(), t.WaveTimerStyle, timerCol, Color.black, 2.0f);
            }

            // --- Top-Right: Single Purple Score Capsule + Compact Synergies Underneath ---
            t.DrawPanel(new Rect(vw - 166, 16, 148, 32), t.ScoreCapsuleStyle);
            ProceduralUITheme.DrawOutlinedText(new Rect(vw - 166, 16, 148, 32), _gm.Score.ToString(), t.NumericCenterStyle, Color.white, Color.black, 1.5f);

            DrawSynergyPills(t, vw - 266, 56);

            // Bottom-Right Quick Controls & blocking-UI pointer tracking
            Vector2 guiMouse = Event.current != null ? Event.current.mousePosition : new Vector2(-9999f, -9999f);
            bool overRightControls = guiMouse.x >= vw - 252f && guiMouse.y >= vh - 56f;
            bool overLeftQaPill = guiMouse.x <= 242f && guiMouse.y >= vh - 56f;
            bool overTrainingPanel = _gm.IsTrainingMode && _gm.StateMachine.CurrentPhase == GamePhase.Combat
                && (_trainingPanelOpen
                    ? new Rect(14f, 112f, 250f, Mathf.Min(496f, vh - 172f)).Contains(guiMouse)
                    : new Rect(14f, 112f, 196f, 34f).Contains(guiMouse));
            IsPointerOverBlockingUI = _detailOpen || _gm.IsChainQteActive || overRightControls || overLeftQaPill || overTrainingPanel;

            string muteLabel = AudioManager.Instance != null && AudioManager.Instance.IsMuted ? "[M] 音效: 关" : "[M] 音效: 开";
            if (GUI.Button(new Rect(vw - 242, vh - 46, 110, 32), muteLabel, t.ButtonStyle))
            {
                if (AudioManager.Instance != null) AudioManager.Instance.IsMuted = !AudioManager.Instance.IsMuted;
            }

            if (GUI.Button(new Rect(vw - 124, vh - 46, 110, 32), "[K] 详情", t.TabActiveStyle))
            {
                _detailOpen = !_detailOpen;
                Time.timeScale = _detailOpen ? 0f : 1f;
            }
        }

        private void DrawBossBar(ProceduralUITheme t, float vw, float vh)
        {
            if (_enemies == null || _enemies.ActiveBoss == null || _enemies.ActiveBoss.IsDead) return;
            EnemyAgent boss = _enemies.ActiveBoss;
            float ratio = Mathf.Clamp01((float)boss.CurrentHP / Mathf.Max(1, boss.MaxHP));

            float bw = Mathf.Min(580f, vw - 120f);
            float bx = (vw - bw) * 0.5f;
            float by = vh - 118f;

            float panelH = 64f;
            t.DrawPanel(new Rect(bx - 12f, by - 10f, bw + 24f, panelH), t.PanelStyle);

            Texture2D bossTex = RuntimeSpriteFactory.GetPixelSprite(PixelSpriteKind.EnemyBoss)?.texture;
            t.DrawFramedSpriteBadge(new Rect(bx - 2f, by - 2f, 48f, 48f), bossTex, ProceduralUITheme.RedText, ProceduralUITheme.RecessedWellBg);

            float barX = bx + 56f;
            float barW = bw - 62f;
            bool friendlyBoss = boss.IsFriendlyKind;
            string bossTitle = friendlyBoss ? $"友军助阵 · {boss.BossName ?? "善良梦魇"}" : (boss.BossName ?? "暗影梦魇");
            Color titleCol = friendlyBoss ? new Color(1f, 0.76f, 0.92f) : new Color(1f, 0.85f, 0.88f);
            Color hpCol = friendlyBoss ? new Color(1f, 0.56f, 0.84f) : ProceduralUITheme.RedText;
            Color fillCol = friendlyBoss ? new Color(0.95f, 0.44f, 0.76f, 1f) : new Color(0.94f, 0.24f, 0.30f, 1f);
            Color fillEndCol = friendlyBoss ? new Color(1.0f, 0.72f, 0.45f, 1f) : new Color(0.60f, 0.20f, 0.28f, 1f);

            ProceduralUITheme.DrawOutlinedText(new Rect(barX, by - 4f, barW * 0.65f, 22f), bossTitle, t.SubTitleStyle, titleCol, Color.black, 1.3f);
            ProceduralUITheme.DrawOutlinedText(new Rect(barX, by - 2f, barW, 20f), $"{boss.CurrentHP} / {boss.MaxHP}", t.NumericRightStyle, hpCol, Color.black, 1.2f);

            t.DrawProgressBar(
                new Rect(barX, by + 20f, barW, 22f),
                ratio,
                fillCol,
                fillEndCol,
                friendlyBoss ? "助阵中 ♥" : $"{ratio * 100f:F0}%",
                t.BadgeTextStyle);
        }

        private void DrawCombatVignette(ProceduralUITheme t, float vw, float vh, float uiScale)
        {
            // 1. Tiered screen-edge flash for Bullet-Time Chain / Lone-Wolf consecutive streak
            if (_player != null && _player.ChainEdgeFlashTimer > 0f)
            {
                int tier = _player.ChainEdgeFlashTier;
                float dur = tier >= 4 ? 0.85f : 0.42f;
                float fade = Mathf.Clamp01(_player.ChainEdgeFlashTimer / dur);
                float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * (tier >= 4 ? 26f : 18f));
                Color edgeCol = _player.ChainEdgeFlashColor;
                if (tier >= 4)
                {
                    float hue = Mathf.Repeat(Time.unscaledTime * 2.2f, 1f);
                    edgeCol = Color.HSVToRGB(hue, 0.85f, 1f);
                }
                edgeCol.a = (0.36f + tier * 0.14f) * fade * pulse;

                float border = 8f + tier * 5f;
                Color prev = GUI.color;
                GUI.color = edgeCol;
                GUI.DrawTexture(new Rect(0f, 0f, vw, border), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0f, vh - border, vw, border), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0f, border, border, vh - border * 2f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(vw - border, border, border, vh - border * 2f), Texture2D.whiteTexture);
                GUI.color = prev;
            }

            if (_gm.CombatClock.IsBulletTimeActive)
            {
                float pulse = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 16f);
                Color prev = GUI.color;
                GUI.color = new Color(0.55f, 0.98f, 1f, 0.24f * pulse);
                for (int s = 0; s < 5; s++)
                {
                    float offset = ((Time.unscaledTime * 580f + s * 160f) % (vw + 220f)) - 110f;
                    GUI.DrawTexture(new Rect(offset, 18f + s * 10f, 120f, 2f), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(vw - offset - 120f, vh - 20f - s * 10f, 120f, 2f), Texture2D.whiteTexture);
                }
                GUI.color = prev;

                bool chainMode = _player != null && _player.IsBulletTimeChainTargeting;
                bool strikeReady = _player != null && _player.IsChainStrikeReady;
                int chainCnt = _player != null ? _player.BulletTimeChainCount : 0;
                int totalComps = _companions != null ? _companions.Companions.Count : 0;
                string banner = chainMode
                    ? (strikeReady
                        ? $"⚡ 子弹时间连携 ({chainCnt}/{totalComps}) · 左键点选旅伴"
                        : $"⚡ 连携 x{chainCnt} · 右键闪避续链!")
                    : $"⚡ EXTREME EVASION · 敌慢放 {_gm.CombatClock.EnemyTimeScale:F2}x";
                t.DrawPanel(new Rect(vw * 0.5f - 185f, 82f, 370f, 28f), strikeReady || !chainMode ? t.PillActiveStyle : t.PillGoldStyle);
                ProceduralUITheme.DrawOutlinedText(
                    new Rect(vw * 0.5f - 185f, 82f, 370f, 28f),
                    banner,
                    t.BadgeTextStyle,
                    strikeReady || !chainMode ? new Color(0.42f, 0.96f, 1f) : ProceduralUITheme.AmberText,
                    Color.black,
                    1.2f);

                if (chainMode && _player.LandingDodgeWindowRemaining > 0f)
                {
                    t.DrawPanel(new Rect(vw * 0.5f - 135f, 114f, 270f, 24f), t.PillGoldStyle);
                    ProceduralUITheme.DrawOutlinedText(
                        new Rect(vw * 0.5f - 135f, 114f, 270f, 24f),
                        $"[右键] 落点可闪避续链 ({_player.LandingDodgeWindowRemaining:F1}s)",
                        t.BadgeTextStyle,
                        ProceduralUITheme.AmberText,
                        Color.black,
                        1.1f);
                }

                if (chainMode && Camera.main != null)
                {
                    DrawBulletTimeChainOverlay(t, vw, vh, uiScale);
                }
            }
            else if (_gm.SelectedDifficulty == DifficultyMode.Hardcore
                && _enemies != null && _enemies.ActiveBoss != null
                && !_enemies.ActiveBoss.IsDead && !_enemies.ActiveBoss.IsFriendlyKind
                && _gm.StateMachine.WaveTimeRemaining <= 0.15f)
            {
                t.DrawPanel(new Rect(vw * 0.5f - 140f, 82f, 280f, 26f), t.RecessedStyle);
                ProceduralUITheme.DrawOutlinedText(
                    new Rect(vw * 0.5f - 140f, 82f, 280f, 26f),
                    "硬核讨伐：击败 Boss 方可过关！",
                    t.BadgeTextStyle,
                    ProceduralUITheme.RedText,
                    Color.black,
                    1.1f);
            }
        }

        private void DrawBulletTimeChainOverlay(ProceduralUITheme t, float vw, float vh, float uiScale)
        {
            Camera cam = Camera.main;
            if (cam == null || _player == null) return;

            Vector2 guiMouse = Event.current != null
                ? Event.current.mousePosition
                : new Vector2(Input.mousePosition.x / uiScale, (Screen.height - Input.mousePosition.y) / uiScale);

            // 1. Tactical cursor circle ("鼠标圈圈") — active targeting reticle when strike charge is ready
            float ringSize = _player.IsChainStrikeReady ? 68f : 44f;
            Color prev = GUI.color;
            Color reticleCol = !_player.IsChainStrikeReady
                ? new Color(1f, 0.78f, 0.25f, 0.58f)
                : (_player.HasHoveredChainCompanion ? new Color(1f, 0.88f, 0.25f, 0.95f) : new Color(0.32f, 0.96f, 1f, 0.88f));
            GUI.color = reticleCol;
            DrawHudCircleOutline(guiMouse, ringSize * 0.5f, 2.2f);
            if (_player.IsChainStrikeReady)
            {
                GUI.DrawTexture(new Rect(guiMouse.x - 10f, guiMouse.y - 1f, 20f, 2f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(guiMouse.x - 1f, guiMouse.y - 10f, 2f, 20f), Texture2D.whiteTexture);
            }

            // 2. Highlight companion candidates & already-chained marks
            Vector3 heroScreenRaw = cam.WorldToScreenPoint(_player.transform.position);
            Vector2 heroGui = new Vector2(heroScreenRaw.x / uiScale, (Screen.height - heroScreenRaw.y) / uiScale);

            if (_companions != null)
            {
                var comps = _companions.Companions;
                var used = _player.ChainedCompanionIds;
                for (int i = 0; i < comps.Count; i++)
                {
                    var c = comps[i];
                    if (c == null || c.ViewObject == null) continue;
                    Vector3 cs = cam.WorldToScreenPoint(c.ViewObject.transform.position);
                    if (cs.z <= 0f) continue;
                    Vector2 cGui = new Vector2(cs.x / uiScale, (Screen.height - cs.y) / uiScale);

                    bool alreadyUsed = false;
                    foreach (int id in used)
                    {
                        if (id == c.ChainId) { alreadyUsed = true; break; }
                    }

                    if (alreadyUsed)
                    {
                        GUI.color = new Color(0.6f, 0.7f, 0.78f, 0.65f);
                        ProceduralUITheme.DrawShadowText(new Rect(cGui.x - 24f, cGui.y - 38f, 48f, 20f), "已连", t.BadgeTextStyle, new Color(0.68f, 0.78f, 0.85f), Color.black);
                        continue;
                    }

                    bool isHovered = _player.HasHoveredChainCompanion && (c.ViewObject.transform.position - _player.HoveredChainCompanionPos).sqrMagnitude < 0.04f;
                    if (isHovered)
                    {
                        // Aim vector dots from Hero -> Locked Companion
                        GUI.color = new Color(1f, 0.90f, 0.28f, 0.92f);
                        const int dotCount = 10;
                        for (int d = 1; d < dotCount; d++)
                        {
                            Vector2 p = Vector2.Lerp(heroGui, cGui, d / (float)dotCount);
                            GUI.DrawTexture(new Rect(p.x - 2.5f, p.y - 2.5f, 5f, 5f), Texture2D.whiteTexture);
                        }
                        DrawHudCircleOutline(cGui, 28f, 3f);
                        ProceduralUITheme.DrawOutlinedText(new Rect(cGui.x - 36f, cGui.y - 46f, 72f, 22f), "锁定!", t.BadgeTextStyle, ProceduralUITheme.AmberText, Color.black, 1.3f);
                    }
                    else
                    {
                        GUI.color = new Color(0.32f, 0.95f, 1f, 0.62f);
                        DrawHudCircleOutline(cGui, 22f, 1.6f);
                    }
                }
            }
            GUI.color = prev;
        }

        private static void DrawHudCircleOutline(Vector2 center, float radius, float thickness)
        {
            const int segs = 20;
            float step = Mathf.PI * 2f / segs;
            float segLen = 2f * radius * Mathf.Sin(step * 0.5f) + 1.5f;
            for (int i = 0; i < segs; i++)
            {
                float mid = (i + 0.5f) * step;
                Vector2 pt = center + new Vector2(Mathf.Cos(mid), Mathf.Sin(mid)) * radius;
                Matrix4x4 old = GUI.matrix;
                GUIUtility.RotateAroundPivot(mid * Mathf.Rad2Deg + 90f, pt);
                GUI.DrawTexture(new Rect(pt.x - segLen * 0.5f, pt.y - thickness * 0.5f, segLen, thickness), Texture2D.whiteTexture);
                GUI.matrix = old;
            }
        }

        private void DrawActionControlPills(ProceduralUITheme t, float vw, float vh)
        {
            if (_player == null) return;
            float baseX = 248f;
            float baseY = vh - 46f;

            string dodgeTxt = _player.IsBulletTimeChainTargeting
                ? (_player.IsChainStrikeReady
                    ? $"[左键] 连携旅伴 x{_player.BulletTimeChainCount}"
                    : $"[右键] 落点续链 {_player.LandingDodgeWindowRemaining:F1}s")
                : (_player.HasCounterShotReady
                    ? $"[左键/J] 闪反 {_player.DodgeCounterTimeRemaining:F1}s"
                    : (_player.DodgeCooldownRemaining > 0.05f
                        ? $"[右键/Shift] 闪避 {_player.DodgeCooldownRemaining:F1}s"
                        : "[右键/Shift] 闪避"));
            bool dodgeHighlight = _player.DodgeCooldownRemaining <= 0.05f || _player.HasCounterShotReady || _player.IsBulletTimeChainTargeting;
            t.DrawPanel(new Rect(baseX, baseY, 162f, 32f), dodgeHighlight ? t.PillActiveStyle : t.RecessedStyle);
            ProceduralUITheme.DrawShadowText(new Rect(baseX, baseY, 162f, 32f), dodgeTxt, t.BadgeTextStyle, (_player.HasCounterShotReady || _player.IsBulletTimeChainTargeting) ? ProceduralUITheme.CyanText : Color.white, Color.black);

            string parryTxt = _player.ParryCooldownRemaining > 0.05f
                ? $"[Space] 弹反 {_player.ParryCooldownRemaining:F1}s"
                : "[Space] 弹反";
            t.DrawPanel(new Rect(baseX + 170f, baseY, 118f, 32f), _player.ParryCooldownRemaining <= 0.05f ? t.PillGoldStyle : t.RecessedStyle);
            ProceduralUITheme.DrawShadowText(new Rect(baseX + 170f, baseY, 118f, 32f), parryTxt, t.BadgeTextStyle, Color.white, Color.black);

            if (_player.CurrentLoneWolfBonus.EmptySlots > 0)
            {
                string lwTxt = _player.CurrentLoneWolfBonus.IsPureSolo
                    ? $"孤狼单通 +{_player.CurrentLoneWolfBonus.DamagePctBonus * 100f:F0}%伤"
                    : $"空槽×{_player.CurrentLoneWolfBonus.EmptySlots} +{_player.CurrentLoneWolfBonus.DamagePctBonus * 100f:F0}%伤";
                t.DrawPanel(new Rect(baseX + 296f, baseY, 146f, 32f), t.SlotPurpleStyle);
                ProceduralUITheme.DrawShadowText(new Rect(baseX + 296f, baseY, 146f, 32f), lwTxt, t.BadgeTextStyle, new Color(0.92f, 0.84f, 1f), Color.black);
            }
        }

        private void DrawTrainingControlPanel(ProceduralUITheme t, float vw, float vh)
        {
            const float px = 14f;
            const float py = 112f;
            if (!_trainingPanelOpen)
            {
                if (GUI.Button(new Rect(px, py, 196f, 34f), "[T] 展开木桩测试台", t.TabActiveStyle))
                {
                    _trainingPanelOpen = true;
                }
                return;
            }

            const float pw = 250f;
            float ph = Mathf.Min(496f, vh - 172f);
            Rect box = new Rect(px, py, pw, ph);
            t.DrawPanel(box, t.ModalStyle);

            if (GUI.Button(new Rect(px + 8f, py + 8f, pw - 16f, 28f), "训练场操控台 ([T] 折叠)", t.TabActiveStyle))
            {
                _trainingPanelOpen = false;
            }

            Rect viewOuter = new Rect(px + 8f, py + 42f, pw - 16f, ph - 50f);
            Rect viewContent = new Rect(0f, 0f, pw - 34f, 640f);
            _trainingScroll = GUI.BeginScrollView(viewOuter, _trainingScroll, viewContent);
            float y = 0f;
            float colW = (viewContent.width - 6f) * 0.5f;

            ProceduralUITheme.DrawShadowText(new Rect(0f, y, viewContent.width, 20f), "目标投放（不死靶 · 单怪测招）", t.BadgeTextStyle, ProceduralUITheme.CyanText, Color.black);
            y += 22f;

            if (GUI.Button(new Rect(0f, y, viewContent.width, 30f), "全能陪练靶 (不死 · 黄/红轮招)", t.PrimaryButtonStyle))
                _gm.SpawnTrainingEnemy("sparring", isDummy: false, clearExisting: true);
            y += 34f;

            if (GUI.Button(new Rect(0f, y, viewContent.width, 26f), "测试木桩 (回血静止 · 测DPS)", t.ButtonStyle))
                _gm.SpawnTrainingEnemy("dummy", isDummy: true, clearExisting: true);
            y += 30f;

            if (GUI.Button(new Rect(0f, y, colW, 28f), "史莱姆", t.ButtonStyle))
                _gm.SpawnTrainingEnemy("enemy_slime");
            if (GUI.Button(new Rect(colW + 6f, y, colW, 28f), "冲锋怪 (黄光)", t.ButtonStyle))
                _gm.SpawnTrainingEnemy("enemy_charger");
            y += 32f;

            if (GUI.Button(new Rect(0f, y, colW, 28f), "射手", t.ButtonStyle))
                _gm.SpawnTrainingEnemy("enemy_shooter");
            if (GUI.Button(new Rect(colW + 6f, y, colW, 28f), "自爆虫 (红光)", t.ButtonStyle))
                _gm.SpawnTrainingEnemy("enemy_bomber");
            y += 32f;

            if (GUI.Button(new Rect(0f, y, colW, 28f), "盾卫精英", t.ButtonStyle))
                _gm.SpawnTrainingEnemy("enemy_shield_elite");
            if (GUI.Button(new Rect(colW + 6f, y, colW, 28f), "Boss 暗影梦魇", t.AccentButtonStyle))
                _gm.SpawnTrainingEnemy("enemy_boss");
            y += 36f;

            ProceduralUITheme.DrawShadowText(new Rect(0f, y, viewContent.width, 20f), "动作演练快捷键 ([1] [2] [3])", t.BadgeTextStyle, ProceduralUITheme.AmberText, Color.black);
            y += 22f;

            if (GUI.Button(new Rect(0f, y, colW, 28f), "[1] 出黄光(弹刀)", t.PillGoldStyle))
                _gm.TriggerTrainingTelegraph(TelegraphWarningKind.YellowParry);
            if (GUI.Button(new Rect(colW + 6f, y, colW, 28f), "[2] 出红光(极闪)", t.AccentButtonStyle))
                _gm.TriggerTrainingTelegraph(TelegraphWarningKind.RedDodge);
            y += 32f;

            if (GUI.Button(new Rect(0f, y, colW, 28f), "[3] 重置技能CD", t.ButtonStyle))
                _gm.ResetTrainingCooldownsAndVitals();
            bool immortal = _gm.TrainingImmortalTargets;
            if (GUI.Button(new Rect(colW + 6f, y, colW, 28f), immortal ? "目标锁血: 开" : "目标锁血: 关", immortal ? t.TabActiveStyle : t.ButtonStyle))
                _gm.SetTrainingImmortalTargets(!immortal);
            y += 36f;

            ProceduralUITheme.DrawShadowText(new Rect(0f, y, viewContent.width, 20f), "目标性格指定（下次投放生效）", t.BadgeTextStyle, ProceduralUITheme.AmberText, Color.black);
            y += 22f;

            string pLabel = _gm.TrainingPersonalityOverride.HasValue
                ? $"指定性格: {UnitPersonalitySystem.GetProfile(_gm.TrainingPersonalityOverride.Value).DisplayName}"
                : "指定性格: 随机分布";
            ProceduralUITheme.DrawShadowText(new Rect(0f, y, viewContent.width, 18f), pLabel, t.MutedSmallStyle, Color.white, Color.black);
            y += 20f;

            float triW = (viewContent.width - 8f) / 3f;
            if (GUI.Button(new Rect(0f, y, triW, 26f), "随机", !_gm.TrainingPersonalityOverride.HasValue ? t.TabActiveStyle : t.ButtonStyle))
                _gm.TrainingPersonalityOverride = null;
            if (GUI.Button(new Rect(triW + 4f, y, triW, 26f), "善良", _gm.TrainingPersonalityOverride == UnitPersonality.KindHearted ? t.TabActiveStyle : t.ButtonStyle))
                _gm.TrainingPersonalityOverride = UnitPersonality.KindHearted;
            if (GUI.Button(new Rect((triW + 4f) * 2f, y, triW, 26f), "摸鱼", _gm.TrainingPersonalityOverride == UnitPersonality.Slacker ? t.TabActiveStyle : t.ButtonStyle))
                _gm.TrainingPersonalityOverride = UnitPersonality.Slacker;
            y += 30f;

            if (GUI.Button(new Rect(0f, y, triW, 26f), "急躁", _gm.TrainingPersonalityOverride == UnitPersonality.Reckless ? t.TabActiveStyle : t.ButtonStyle))
                _gm.TrainingPersonalityOverride = UnitPersonality.Reckless;
            if (GUI.Button(new Rect(triW + 4f, y, triW, 26f), "社恐", _gm.TrainingPersonalityOverride == UnitPersonality.Timid ? t.TabActiveStyle : t.ButtonStyle))
                _gm.TrainingPersonalityOverride = UnitPersonality.Timid;
            if (GUI.Button(new Rect((triW + 4f) * 2f, y, triW, 26f), "稳重", _gm.TrainingPersonalityOverride == UnitPersonality.Steady ? t.TabActiveStyle : t.ButtonStyle))
                _gm.TrainingPersonalityOverride = UnitPersonality.Steady;
            y += 34f;

            ProceduralUITheme.DrawShadowText(new Rect(0f, y, viewContent.width, 20f), $"强度波次: Wave {_gm.TrainingWaveLevel}", t.BadgeTextStyle, Color.white, Color.black);
            y += 22f;
            if (GUI.Button(new Rect(0f, y, colW, 26f), "强度 +1", t.ButtonStyle))
                _gm.TrainingWaveLevel = Mathf.Clamp(_gm.TrainingWaveLevel + 1, 1, 15);
            if (GUI.Button(new Rect(colW + 6f, y, colW, 26f), "强度 -1", t.ButtonStyle))
                _gm.TrainingWaveLevel = Mathf.Clamp(_gm.TrainingWaveLevel - 1, 1, 15);
            y += 32f;

            bool frozen = _enemies != null && _enemies.FreezeAllEnemyAI;
            if (GUI.Button(new Rect(0f, y, colW, 28f), frozen ? "AI: 已冻结" : "AI: 正常行动", frozen ? t.TabActiveStyle : t.ButtonStyle))
                if (_enemies != null) _enemies.FreezeAllEnemyAI = !frozen;

            bool god = _player != null && _player.GodMode;
            if (GUI.Button(new Rect(colW + 6f, y, colW, 28f), god ? "无敌: 开" : "无敌: 关", god ? t.TabActiveStyle : t.ButtonStyle))
                if (_player != null) _player.GodMode = !god;
            y += 32f;

            if (GUI.Button(new Rect(0f, y, colW, 28f), "清空旅伴(孤狼)", t.ButtonStyle))
                _companions?.ClearAllCompanions();
            if (GUI.Button(new Rect(colW + 6f, y, colW, 28f), "+1 随机旅伴", t.ButtonStyle))
                _companions?.SpawnRandomTrainingCompanion();
            y += 32f;

            if (GUI.Button(new Rect(0f, y, viewContent.width, 28f), "一键满编 6 旅伴 (测多段连携)", t.PrimaryButtonStyle))
                _companions?.SpawnFullTrainingSquad();
            y += 32f;

            if (GUI.Button(new Rect(0f, y, colW, 28f), "清空场怪", t.ButtonStyle))
                _gm.ClearTrainingEnemies();
            if (GUI.Button(new Rect(colW + 6f, y, colW, 28f), "清零统计", t.ButtonStyle))
                _gm.ResetTrainingMetrics();
            y += 34f;

            if (GUI.Button(new Rect(0f, y, viewContent.width, 30f), "退出训练场 (返回选角)", t.AccentButtonStyle))
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }

            GUI.EndScrollView();
        }

        private void DrawOffscreenChestIndicators(ProceduralUITheme t, float vw, float vh, float scale)
        {
            if (_drops == null || Camera.main == null) return;
            _drops.FillActiveChestPositions(_chestPositions);
            if (_chestPositions.Count == 0) return;

            Camera cam = Camera.main;
            Texture2D chestTex = RuntimeSpriteFactory.GetPixelSprite(PixelSpriteKind.Chest)?.texture;
            for (int i = 0; i < _chestPositions.Count; i++)
            {
                Vector3 sp = cam.WorldToScreenPoint(_chestPositions[i]);
                if (sp.z < 0f) continue;

                float gx = sp.x / scale;
                float gy = (Screen.height - sp.y) / scale;
                bool onScreen = gx >= 20f && gx <= vw - 20f && gy >= 20f && gy <= vh - 20f;
                if (onScreen) continue;

                float clampedX = Mathf.Clamp(gx, 24f, vw - 112f);
                float clampedY = Mathf.Clamp(gy, 108f, vh - 58f);
                t.DrawPanel(new Rect(clampedX, clampedY, 90f, 32f), t.PillGoldStyle);
                if (chestTex != null)
                {
                    GUI.DrawTexture(new Rect(clampedX + 7f, clampedY + 5f, 22f, 22f), chestTex, ScaleMode.ScaleToFit, true);
                }
                ProceduralUITheme.DrawOutlinedText(new Rect(clampedX + 30f, clampedY + 5f, 54f, 22f), "宝箱", t.BadgeTextStyle, ProceduralUITheme.AmberText, Color.black, 1.2f);
            }
        }

        private void DrawShopInteractionCard(ProceduralUITheme t, float vw, float vh)
        {
            if (_shopArena == null) return;

            float cw = Mathf.Min(610f, vw - 40f);
            float cx = (vw - cw) * 0.5f;
            float cy = vh - 168f;
            bool isBm = _gm.Shop.IsBlackMarket;

            if (_shopArena.CurrentInteractType == ShopInteractType.None)
            {
                t.DrawPanel(new Rect(cx, vh - 56f, cw, 40f), isBm ? t.BlackMarketStyle : t.PanelStyle);
                string banner = isBm
                    ? "蚀梦黑市：消耗 <color=#6BEBF5>钻石</color> / <color=#ED4D52>血量</color> 兑换特殊旅伴与黑市遗物"
                    : "商店整备：WASD 走近上方货箱购买，蓝色刷新台刷新，下方传送门继续";
                ProceduralUITheme.DrawShadowText(
                    new Rect(cx + 14, vh - 49f, cw - 28, 26f),
                    banner,
                    t.CenterStyle,
                    new Color(0.88f, 0.92f, 0.98f),
                    Color.black);
                return;
            }

            t.DrawPanel(new Rect(cx, cy, cw, 152f), isBm ? t.BlackMarketStyle : t.ModalStyle);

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

                Texture2D itemTex = entry != null ? RuntimeSpriteFactory.GetPixelSprite(entry.SpriteKind)?.texture : null;
                Color slotBorder = offer.IsCompanion ? ProceduralUITheme.SlotPurpleBorder : ProceduralUITheme.AmberText;
                t.DrawFramedSpriteBadge(new Rect(cx + 16, cy + 18, 86, 86), itemTex, slotBorder, ProceduralUITheme.RecessedWellBg);

                t.DrawPanel(new Rect(cx + 16, cy + 112, 86, 24), offer.IsCompanion ? t.PillPurpleStyle : t.PillGoldStyle);
                ProceduralUITheme.DrawShadowText(new Rect(cx + 16, cy + 112, 86, 24), offer.IsCompanion ? "旅伴" : "遗物道具", t.BadgeTextStyle, Color.white, Color.black);

                float infoX = cx + 116f;
                float infoW = cw - 292f;
                string mergeHint = "";
                if (offer.IsCompanion && _companions != null)
                {
                    int oneStarCopies = _companions.GetOwnedCopyCount(offer.Id, 1);
                    if (oneStarCopies >= 2) mergeHint = "  [可3合1升★★!]";
                    else if (oneStarCopies == 1) mergeHint = "  [已有1/3]";
                }
                ProceduralUITheme.DrawOutlinedText(new Rect(infoX, cy + 14, infoW, 26), offer.DisplayName + mergeHint, t.SubTitleStyle, ProceduralUITheme.AmberText, Color.black, 1.3f);

                float descTop = cy + 44f;
                if (offer.IsCompanion && entry != null && entry.Tags.Length > 0)
                {
                    float tagX = infoX;
                    for (int i = 0; i < entry.Tags.Length; i++)
                    {
                        var tag = entry.Tags[i];
                        int cur = _companions.ActiveSynergies.TryGetValue(tag, out var st) ? st.Count : 0;
                        int next = st.NextThreshold > 0 ? st.NextThreshold : SynergyCalculator.GetThresholds(tag)[0];
                        string tagStr = $"{SynergyCalculator.GetTagDisplayName(tag)} {cur}/{next}";
                        float tw = Mathf.Max(78f, tagStr.Length * 11f + 16f);
                        if (tagX + tw <= infoX + infoW)
                        {
                            t.DrawPanel(new Rect(tagX, cy + 44, tw, 22), st.ActiveTier > 0 ? t.PillActiveStyle : t.RecessedStyle);
                            ProceduralUITheme.DrawShadowText(new Rect(tagX, cy + 44, tw, 22), tagStr, t.BadgeTextStyle, Color.white, Color.black);
                            tagX += tw + 6f;
                        }
                    }
                    descTop = cy + 72f;
                }

                t.DrawPanel(new Rect(infoX, descTop, infoW, cy + 138f - descTop), t.RecessedStyle);
                ProceduralUITheme.DrawShadowText(
                    new Rect(infoX + 10, descTop + 6, infoW - 20, cy + 132f - descTop),
                    entry != null ? entry.Description : "",
                    t.SmallStyle,
                    new Color(0.88f, 0.92f, 0.98f),
                    Color.black);

                float btnX = cx + cw - 162f;
                if (offer.IsPurchased)
                {
                    GUI.enabled = false;
                    GUI.Button(new Rect(btnX, cy + 24, 144, 48), "已售罄", t.ButtonStyle);
                    GUI.enabled = true;
                }
                else
                {
                    Texture2D curTex = t.GetCurrencyIconTexture(offer.CurrencyId);
                    if (GUI.Button(new Rect(btnX, cy + 20, 144, 52), $"   {price} {unit} [J]", t.PrimaryButtonStyle))
                    {
                        _shopArena.TryBuySlot(_shopArena.CurrentSlotIndex);
                    }
                    if (curTex != null)
                    {
                        GUI.DrawTexture(new Rect(btnX + 10, cy + 36, 20, 20), curTex, ScaleMode.ScaleToFit, true);
                    }

                    string lockTxt = offer.IsLocked ? "已锁定 (点击解锁)" : "锁定商品";
                    if (GUI.Button(new Rect(btnX, cy + 84, 144, 42), lockTxt, offer.IsLocked ? t.AccentButtonStyle : t.ButtonStyle))
                    {
                        _gm.Shop.ToggleLock(_shopArena.CurrentSlotIndex);
                    }
                }
            }
            else if (_shopArena.CurrentInteractType == ShopInteractType.RerollStation)
            {
                int cost = _gm.Shop.GetCurrentRerollCost(_player.Stats.Get(StatType.RerollDiscount));
                Texture2D rerollTex = RuntimeSpriteFactory.GetPixelSprite(PixelSpriteKind.RerollButton)?.texture;
                t.DrawFramedSpriteBadge(new Rect(cx + 24, cy + 32, 84, 84), rerollTex, ProceduralUITheme.CyanText, ProceduralUITheme.RecessedWellBg);
                ProceduralUITheme.DrawShadowText(new Rect(cx + 126, cy + 26, cw - 150, 30), $"刷新商店商品（消耗 <color=#F5AB3D>{cost}</color> 金币）", t.SubTitleStyle, Color.white, Color.black, 1.3f, 1.5f);
                ProceduralUITheme.DrawShadowText(new Rect(cx + 126, cy + 60, cw - 150, 22), "已锁定的商品槽位将在刷新时保留", t.MutedSmallStyle, new Color(0.68f, 0.76f, 0.90f), Color.black);
                if (GUI.Button(new Rect(cx + 126, cy + 92, 210, 44), "刷新商品 [J]", t.AccentButtonStyle))
                {
                    _shopArena.TryReroll();
                }
            }
            else if (_shopArena.CurrentInteractType == ShopInteractType.NextWavePortal)
            {
                Texture2D portalTex = RuntimeSpriteFactory.GetPixelSprite(PixelSpriteKind.NextPortal)?.texture;
                t.DrawFramedSpriteBadge(new Rect(cx + 24, cy + 32, 84, 84), portalTex, ProceduralUITheme.GreenText, ProceduralUITheme.RecessedWellBg);
                ProceduralUITheme.DrawShadowText(new Rect(cx + 126, cy + 26, cw - 150, 30), $"整备完毕：进入第 <color=#52E65C>{_gm.StateMachine.CurrentWave + 1}</color> 波", t.SubTitleStyle, Color.white, Color.black, 1.3f, 1.5f);
                ProceduralUITheme.DrawShadowText(new Rect(cx + 126, cy + 60, cw - 150, 22), "进入新波次后将自动回满生命并开启战斗计时", t.MutedSmallStyle, new Color(0.68f, 0.76f, 0.90f), Color.black);
                if (GUI.Button(new Rect(cx + 126, cy + 92, 220, 44), "按 [J] 键继续下一波", t.PrimaryButtonStyle))
                {
                    _gm.ContinueToNextWave();
                }
            }
        }

        private void DrawDetailModal(ProceduralUITheme t, float vw, float vh)
        {
            Color prev = GUI.color;
            GUI.color = new Color(0.01f, 0.02f, 0.05f, 0.80f);
            GUI.DrawTexture(new Rect(0, 0, vw, vh), Texture2D.whiteTexture);
            GUI.color = prev;

            float w = Mathf.Min(760f, vw - 40f);
            float h = Mathf.Min(600f, vh - 40f);
            float x = (vw - w) * 0.5f, y = (vh - h) * 0.5f;
            t.DrawPanel(new Rect(x, y, w, h), t.ModalStyle);

            string[] tabTitles = { "属性总览", "旅伴与羁绊", "遗物图鉴" };
            float tabW = 148f;
            float tabsStartX = x + (w - tabW * 3f - 24f) * 0.5f;
            for (int i = 0; i < 3; i++)
            {
                float tx = tabsStartX + i * (tabW + 12f);
                bool active = _detailTab == i;
                if (GUI.Button(new Rect(tx, y + 16, tabW, 36), tabTitles[i], active ? t.TabActiveStyle : t.TabNormalStyle))
                {
                    _detailTab = i;
                    _detailScroll = Vector2.zero;
                }
            }

            if (GUI.Button(new Rect(x + w - 104, y + 16, 86, 34), "关闭 [K]", t.ButtonStyle))
            {
                _detailOpen = false;
                Time.timeScale = 1f;
            }

            Rect contentRect = new Rect(x + 22, y + 66, w - 44, h - 84);
            if (_detailTab == 0) DrawStatsTab(t, contentRect);
            else if (_detailTab == 1) DrawCompanionsTab(t, contentRect);
            else DrawRelicsTab(t, contentRect);
        }

        private void DrawStatsTab(ProceduralUITheme t, Rect area)
        {
            if (_player == null) return;
            var s = _player.Stats;

            (string glyph, string name, string val, Color col)[] topGrid =
            {
                ("♥", "生命", $"{_player.CurrentHP}/{s.GetInt(StatType.MaxHP)}", ProceduralUITheme.GreenText),
                ("⚔", "碰撞伤害", $"{s.GetInt(StatType.CollisionDmg)}", ProceduralUITheme.AmberText),
                ("+", "生命恢复", $"{s.Get(StatType.HPRegen):F1}/s", new Color(0.84f, 0.94f, 0.36f)),
                ("◎", "攻击范围", $"{s.Get(StatType.AttackRange):F1}", ProceduralUITheme.CyanText),
                ("»", "穿透数量", $"{s.GetInt(StatType.Pierce)}", new Color(0.68f, 0.76f, 0.98f)),
                ("✦", "暴击率", $"{s.Get(StatType.CritRate) * 100f:F0}%", ProceduralUITheme.AmberText),
                ("★", "分数倍率", $"{s.Get(StatType.ScoreMultiplier) * 100f:F0}%", ProceduralUITheme.CyanText),
                ("⚡", "移动速度", $"{s.Get(StatType.MoveSpeed):F1}", ProceduralUITheme.GreenText)
            };

            float cellW = (area.width - 14f) * 0.5f;
            float cellH = 40f;
            for (int i = 0; i < topGrid.Length; i++)
            {
                int colIdx = i % 2;
                int rowIdx = i / 2;
                float cx = area.x + colIdx * (cellW + 14f);
                float cy = area.y + rowIdx * (cellH + 8f);
                t.DrawPanel(new Rect(cx, cy, cellW, cellH), t.RecessedStyle);

                t.DrawRoundedBadge(new Rect(cx + 8, cy + 6, 28, 28), topGrid[i].col * 0.25f, topGrid[i].col, 6f);
                ProceduralUITheme.DrawOutlinedText(new Rect(cx + 8, cy + 6, 28, 28), topGrid[i].glyph, t.BadgeTextStyle, topGrid[i].col, Color.black, 1.1f);

                ProceduralUITheme.DrawShadowText(new Rect(cx + 44, cy + 10, cellW - 134, 22), topGrid[i].name, t.LabelStyle, new Color(0.90f, 0.94f, 0.99f), Color.black);
                ProceduralUITheme.DrawOutlinedText(new Rect(cx + cellW - 92, cy + 8, 80, 24), topGrid[i].val, t.NumericRightStyle, topGrid[i].col, Color.black, 1.3f);
            }

            float listTop = area.y + 4 * (cellH + 8f) + 8f;
            Rect scrollViewRect = new Rect(area.x, listTop, area.width, area.yMax - listTop);

            float armor = s.Get(StatType.Armor);
            float dmgReduction = armor >= 0f ? (1f - 100f / (100f + armor * 5f)) * 100f : -(armor * 2f);
            var rows = new List<(string glyph, string name, string desc, string val, Color col)>
            {
                ("◈", "护甲", $"主角受到的伤害 {(armor >= 0 ? "-" : "+")}{Mathf.Abs(dmgReduction):F0}%", $"{armor:F0}", new Color(0.68f, 0.76f, 0.88f)),
                ("⚔", "近程伤害", "提升近战旅伴固定伤害，并提升主角击飞伤害", $"+{s.Get(StatType.BrigadeMeleeDmg):F0}", ProceduralUITheme.AmberText),
                ("❖", "远程伤害", "提升远程旅伴固定伤害（包含旅伴、主角）", $"+{s.Get(StatType.BrigadeRangedDmg):F0}", ProceduralUITheme.CyanText),
                ("▲", "额外伤害", "提升所有伤害的百分比（包含主角、旅伴）", $"{s.Get(StatType.DamagePct) * 100f:F0}%", ProceduralUITheme.RedText),
                ("♛", "寻宝", "提高商店出现的遗物与道具品质", $"{s.Get(StatType.Treasure):F0}", ProceduralUITheme.AmberText),
                ("✦", "幸运", "提高商品品质，并提高掉落心与商店旅伴概率", $"{s.Get(StatType.Luck):F0}", ProceduralUITheme.GreenText),
                ("✧", "闪避", "上限为 60%，触发时免疫本次受到的伤害", $"{s.Get(StatType.DodgeRate) * 100f:F0}%", ProceduralUITheme.CyanText),
                ("⚡", "攻击速度", "降低主角与旅伴的攻击冷却间隔", $"{(s.Get(StatType.AttackSpeed) + s.Get(StatType.BrigadeAttackSpeed)) * 100f:F0}%", ProceduralUITheme.AmberText),
                ("●", "工资", "每波结束获得等于工资数值的金币", $"{s.Get(StatType.Harvesting):F0}", ProceduralUITheme.AmberText)
            };

            var customStats = ConfigDatabase.GetOrLoadDefault().CustomStats;
            for (int i = 0; i < customStats.Count; i++)
            {
                var cs = customStats[i];
                if (!cs.showInPanel) continue;
                float val = s.GetByKey(cs.id);
                string formatted = cs.isPercent ? $"{val * 100f:F0}%" : $"{val:F1}";
                rows.Add(("◆", cs.displayName, $"特化扩展属性 · {cs.id}", formatted, ProceduralUITheme.SlotPurpleBorder));
            }

            float rowH = 54f;
            Rect viewContent = new Rect(0, 0, area.width - 20f, rows.Count * (rowH + 6f));
            _detailScroll = GUI.BeginScrollView(scrollViewRect, _detailScroll, viewContent);
            for (int i = 0; i < rows.Count; i++)
            {
                float ry = i * (rowH + 6f);
                t.DrawPanel(new Rect(0, ry, viewContent.width, rowH), t.RecessedStyle);
                t.DrawRoundedBadge(new Rect(10, ry + 12, 30, 30), rows[i].col * 0.25f, rows[i].col, 6f);
                ProceduralUITheme.DrawOutlinedText(new Rect(10, ry + 12, 30, 30), rows[i].glyph, t.BadgeTextStyle, rows[i].col, Color.black, 1.1f);

                ProceduralUITheme.DrawShadowText(new Rect(50, ry + 7, viewContent.width - 140, 22), rows[i].name, t.LabelStyle, Color.white, Color.black);
                ProceduralUITheme.DrawShadowText(new Rect(50, ry + 29, viewContent.width - 140, 20), rows[i].desc, t.MutedSmallStyle, new Color(0.64f, 0.72f, 0.85f), Color.black);
                ProceduralUITheme.DrawOutlinedText(new Rect(viewContent.width - 94, ry + 14, 80, 26), rows[i].val, t.NumericRightStyle, rows[i].col, Color.black, 1.3f);
            }
            GUI.EndScrollView();
        }

        private void DrawCompanionsTab(ProceduralUITheme t, Rect area)
        {
            if (_companions == null || _player == null) return;
            float contentH = Mathf.Max(area.height, 260f + _companions.Companions.Count * 74f + _companions.ActiveSynergies.Count * 24f);
            Rect viewContent = new Rect(0, 0, area.width - 20f, contentH);
            _detailScroll = GUI.BeginScrollView(area, _detailScroll, viewContent);

            float y = 0f;
            ProceduralUITheme.DrawOutlinedText(new Rect(0, y, viewContent.width, 24), "激活羁绊", t.SubTitleStyle, ProceduralUITheme.AmberText, Color.black, 1.2f);
            y += 28f;

            string synText = BuildDetailedSynergyText();
            float synBoxH = Mathf.Max(60f, 24f + (_companions.ActiveSynergies.Count * 22f));
            t.DrawPanel(new Rect(0, y, viewContent.width, synBoxH), t.RecessedStyle);
            ProceduralUITheme.DrawShadowText(new Rect(14, y + 10, viewContent.width - 28, synBoxH - 16f), synText, t.SmallStyle, new Color(0.88f, 0.94f, 1f), Color.black);
            y += synBoxH + 14f;

            ProceduralUITheme.DrawOutlinedText(new Rect(0, y, viewContent.width, 24), "当前挥梦者", t.SubTitleStyle, ProceduralUITheme.AmberText, Color.black, 1.2f);
            y += 28f;
            t.DrawPanel(new Rect(0, y, viewContent.width, 82f), t.RecessedStyle);

            Texture2D heroTex = RuntimeSpriteFactory.GetPortraitTexture(GetActiveHeroSpriteKind());
            t.DrawFramedSpriteBadge(new Rect(14, y + 13, 56, 56), heroTex, ProceduralUITheme.SlotSelectedBorder, ProceduralUITheme.SubCardBg);
            ProceduralUITheme.DrawShadowText(new Rect(82, y + 12, viewContent.width - 96, 62f), GetProtagonistSummary(), t.SmallStyle, Color.white, Color.black);
            y += 96f;

            ProceduralUITheme.DrawOutlinedText(
                new Rect(0, y, viewContent.width, 24),
                $"已招募旅伴 ({_companions.Companions.Count} / {_player.Stats.GetInt(StatType.MaxCompanions)})",
                t.SubTitleStyle,
                ProceduralUITheme.AmberText,
                Color.black,
                1.2f);
            y += 28f;

            if (_companions.Companions.Count == 0)
            {
                t.DrawPanel(new Rect(0, y, viewContent.width, 58f), t.RecessedStyle);
                ProceduralUITheme.DrawShadowText(new Rect(14, y + 18, viewContent.width - 28, 24f), "暂未招募旅伴（波次结束可在商店货箱购买）", t.MutedSmallStyle, new Color(0.68f, 0.76f, 0.90f), Color.black);
            }
            else
            {
                for (int i = 0; i < _companions.Companions.Count; i++)
                {
                    var compInst = _companions.Companions[i];
                    var c = compInst.Config;
                    t.DrawPanel(new Rect(0, y, viewContent.width, 66f), t.RecessedStyle);
                    Texture2D compTex = RuntimeSpriteFactory.GetPixelSprite(c.SpriteKind)?.texture;
                    t.DrawFramedSpriteBadge(new Rect(12, y + 11, 44, 44), compTex, ProceduralUITheme.SlotPurpleBorder, ProceduralUITheme.SubCardBg);
                    string starBadge = new string('★', Mathf.Clamp(compInst.StarLevel, 1, 3)) + " ";
                    string personalityTag = $" [{compInst.PersonalityProfile.DisplayName}]";
                    ProceduralUITheme.DrawOutlinedText(new Rect(68, y + 9, viewContent.width - 90, 22f), starBadge + c.DisplayName + personalityTag, t.LabelStyle, compInst.StarLevel >= 3 ? ProceduralUITheme.AmberText : c.ThemeColor, Color.black, 1.1f);
                    ProceduralUITheme.DrawShadowText(new Rect(68, y + 33, viewContent.width - 90, 24f), c.Description.Replace('\n', ' '), t.MutedSmallStyle, new Color(0.78f, 0.86f, 0.96f), Color.black);
                    y += 72f;
                }
            }
            GUI.EndScrollView();
        }

        private void DrawRelicsTab(ProceduralUITheme t, Rect area)
        {
            if (_companions == null) return;
            var items = _companions.PurchasedItemCounts;

            if (items.Count == 0)
            {
                t.DrawPanel(new Rect(area.x, area.y, area.width, 84f), t.RecessedStyle);
                ProceduralUITheme.DrawShadowText(new Rect(area.x + 20, area.y + 28, area.width - 40, 28f), "本局暂未获得遗物道具", t.CenterStyle, new Color(0.68f, 0.76f, 0.90f), Color.black);
                return;
            }

            Rect viewContent = new Rect(0, 0, area.width - 20f, items.Count * 74f);
            _detailScroll = GUI.BeginScrollView(area, _detailScroll, viewContent);
            float y = 0f;
            foreach (var kvp in items)
            {
                var entry = _companions.GetCatalogEntry(kvp.Key);
                if (entry == null) continue;
                t.DrawPanel(new Rect(0, y, viewContent.width, 66f), t.RecessedStyle);

                Texture2D itemTex = RuntimeSpriteFactory.GetPixelSprite(entry.SpriteKind)?.texture;
                t.DrawFramedSpriteBadge(new Rect(12, y + 11, 44, 44), itemTex, ProceduralUITheme.SlotPurpleBorder, ProceduralUITheme.SubCardBg);

                ProceduralUITheme.DrawOutlinedText(new Rect(68, y + 9, viewContent.width - 160, 22f), entry.DisplayName, t.LabelStyle, entry.ThemeColor, Color.black, 1.1f);
                ProceduralUITheme.DrawShadowText(new Rect(68, y + 33, viewContent.width - 150, 24f), entry.Description.Replace('\n', ' '), t.MutedSmallStyle, new Color(0.78f, 0.86f, 0.96f), Color.black);

                t.DrawPanel(new Rect(viewContent.width - 74, y + 18, 60, 28), t.PillGoldStyle);
                ProceduralUITheme.DrawOutlinedText(new Rect(viewContent.width - 74, y + 18, 60, 28), $"x{kvp.Value}", t.NumericCenterStyle, ProceduralUITheme.AmberText, Color.black, 1.2f);
                y += 72f;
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
                return $"{_player.CharacterConfig.displayName}\n{_player.CharacterConfig.subtitle}";
            }
            return _player.SelectedCharacter switch
            {
                CharacterId.DaiDai => "袋袋（挂机吸金流）：战斗移速锁 0（商店可移动），全图无限吸金，初始护甲 +15、生命 +15、回血 +1.5/s。",
                CharacterId.CardKing => "卡牌国王（共享流）：自身不自动射击，旅伴上限 +2，初始伤害 +25%、暴击 +15% 并赋能全队。",
                _ => "阿工（均衡型）：无属性惩罚，开局自带 1 只眯眼狐，可自由构筑任意流派。"
            };
        }

        private void DrawEndOverlay(ProceduralUITheme t, float vw, float vh, bool victory)
        {
            Color prev = GUI.color;
            GUI.color = new Color(0.01f, 0.02f, 0.05f, 0.80f);
            GUI.DrawTexture(new Rect(0, 0, vw, vh), Texture2D.whiteTexture);
            GUI.color = prev;

            float w = 460f, h = 300f;
            float bx = (vw - w) * 0.5f, by = (vh - h) * 0.5f;
            Rect modalRect = new Rect(bx, by, w, h);
            t.DrawPanel(modalRect, t.ModalStyle);
            t.DrawConsoleHeader(modalRect, victory ? "挑战成功 · VICTORY" : "挑战结束 · DEFEAT");

            t.DrawPanel(new Rect(bx + 28, by + 58, w - 56, 152), t.RecessedStyle);
            string summary =
                $"本次得分：<color=#F5AB3D>{_gm.Score:N0}</color>\n" +
                $"历史最佳：<color=#52E65C>{_gm.SaveData?.bestScore ?? _gm.Score:N0}</color>\n" +
                $"到达波次：<color=#6BEBF5>{_gm.StateMachine.CurrentWave} / {_gm.StateMachine.MaxWaves}</color>\n" +
                $"招募旅伴：{_companions?.Companions.Count ?? 0}";
            ProceduralUITheme.DrawShadowText(new Rect(bx + 42, by + 74, w - 84, 120), summary, t.CenterStyle, new Color(0.92f, 0.96f, 1f), Color.black);

            if (GUI.Button(new Rect(bx + 42, by + 228, w - 84, 46), "重新开始 (Restart)", t.PrimaryButtonStyle))
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
        }

        private void DrawCharacterSelect(ProceduralUITheme t, float vw, float vh)
        {
            Color prev = GUI.color;
            GUI.color = new Color(0.02f, 0.03f, 0.07f, 0.86f);
            GUI.DrawTexture(new Rect(0, 0, vw, vh), Texture2D.whiteTexture);
            GUI.color = prev;

            // Authentic Bizarre Brigade centered handheld cabinet frame
            float w = Mathf.Min(650f, vw - 40f);
            float h = Mathf.Min(545f, vh - 32f);
            float x = (vw - w) * 0.5f;
            float y = (vh - h) * 0.5f;
            Rect modalRect = new Rect(x, y, w, h);

            t.DrawPanel(modalRect, t.ModalStyle);
            t.DrawConsoleHeader(modalRect, "选择挥梦者");

            var chars = ConfigDatabase.GetOrLoadDefault().Characters;
            if (chars.Count == 0)
            {
                if (GUI.Button(new Rect(x + 36, y + h - 68, w - 72, 46), "按 [J] 键继续", t.PrimaryButtonStyle))
                {
                    _gm.StartRun(_selectedCharId);
                }
                return;
            }

            // Square purple-bordered portrait grid (up to 6 per row, cyan highlight on selected)
            CharacterConfigDto current = chars[0];
            int cols = Mathf.Min(6, Mathf.Max(4, chars.Count));
            float gap = 12f;
            float slotSize = Mathf.Clamp((w - 72f - gap * (cols - 1)) / cols, 68f, 84f);
            float gridW = cols * slotSize + (cols - 1) * gap;
            float startX = x + (w - gridW) * 0.5f;
            float startY = y + 58f;

            for (int i = 0; i < chars.Count; i++)
            {
                var ch = chars[i];
                int colIdx = i % cols;
                int rowIdx = i / cols;
                float sx = startX + colIdx * (slotSize + gap);
                float sy = startY + rowIdx * (slotSize + 10f);

                bool selected = string.Equals(_selectedCharId, ch.id, StringComparison.OrdinalIgnoreCase);
                if (selected) current = ch;

                t.DrawPanel(new Rect(sx, sy, slotSize, slotSize), selected ? t.SelectedCardStyle : t.SlotPurpleStyle);

                Texture2D chTex = RuntimeSpriteFactory.GetPortraitTexture(ProceduralUITheme.ParseCharacterSpriteKind(ch.spriteKind));
                if (chTex != null)
                {
                    float pad = selected ? 9f : 11f;
                    GUI.DrawTexture(new Rect(sx + pad, sy + pad, slotSize - pad * 2f, slotSize - pad * 2f), chTex, ScaleMode.ScaleToFit, true);
                }

                if (GUI.Button(new Rect(sx, sy, slotSize, slotSize), GUIContent.none, GUIStyle.none))
                {
                    _selectedCharId = ch.id;
                    current = ch;
                }
            }

            int rowCount = Mathf.CeilToInt((float)chars.Count / cols);
            float wellTop = startY + rowCount * (slotSize + 10f) + 12f;
            float growthRowH = 38f;
            float footerBtnH = 44f;
            float wellH = Mathf.Max(150f, y + h - 22f - footerBtnH - 12f - growthRowH - 12f - wellTop);

            // Deep obsidian recessed description well
            Rect wellRect = new Rect(x + 28f, wellTop, w - 56f, wellH);
            t.DrawPanel(wellRect, t.RecessedStyle);

            // Character name (amber gold) + right module/companion counter
            ProceduralUITheme.DrawOutlinedText(new Rect(wellRect.x + 18f, wellRect.y + 14f, wellRect.width - 170f, 28f), current.displayName, t.SubTitleStyle, ProceduralUITheme.AmberText, Color.black, 1.3f);

            int modCount = current.modules != null ? current.modules.Length : 0;
            string rightBadge = modCount > 0 ? $"<color=#6BEBF5>◆ {modCount} 个积木模块</color>" : (!string.IsNullOrEmpty(current.starterCompanionId) ? "<color=#52E65C>♥ 自带初始旅伴</color>" : "<color=#F5AB3D>✦ 特殊流派</color>");
            ProceduralUITheme.DrawShadowText(new Rect(wellRect.xMax - 175f, wellRect.y + 16f, 155f, 24f), rightBadge, t.NumericRightStyle, Color.white, Color.black);

            string bodyText = BuildCharacterRichDescription(current);
            ProceduralUITheme.DrawShadowText(
                new Rect(wellRect.x + 18f, wellRect.y + 52f, wellRect.width - 36f, wellRect.height - 64f),
                bodyText,
                t.LabelStyle,
                new Color(0.91f, 0.94f, 0.98f),
                Color.black);

            // Bottom 2-column recessed trait pills (matching "生命成长 / 幸运成长" bar in official screen)
            float growthY = wellRect.yMax + 10f;
            float pillW = (wellRect.width - 12f) * 0.5f;
            (string leftTrait, string rightTrait) = BuildCharacterTraitPills(current);

            t.DrawPanel(new Rect(wellRect.x, growthY, pillW, growthRowH), t.RecessedStyle);
            ProceduralUITheme.DrawShadowText(new Rect(wellRect.x + 14f, growthY + 8f, pillW - 28f, 22f), leftTrait, t.LabelStyle, Color.white, Color.black);

            t.DrawPanel(new Rect(wellRect.x + pillW + 12f, growthY, pillW, growthRowH), t.RecessedStyle);
            ProceduralUITheme.DrawShadowText(new Rect(wellRect.x + pillW + 26f, growthY + 8f, pillW - 28f, 22f), rightTrait, t.LabelStyle, Color.white, Color.black);

            // Difficulty Mode Toggle + Training Room + Start Button
            float btnY = growthY + growthRowH + 12f;
            float diffW = 198f;
            float trainW = 136f;
            bool isHardcore = _gm.SelectedDifficulty == DifficultyMode.Hardcore;
            string diffTxt = isHardcore ? "硬核模式 (Boss必杀)" : "普通模式 (倒计时)";
            if (GUI.Button(new Rect(x + 32f, btnY, diffW, footerBtnH), diffTxt, isHardcore ? t.AccentButtonStyle : t.ButtonStyle))
            {
                _gm.SelectedDifficulty = isHardcore ? DifficultyMode.Normal : DifficultyMode.Hardcore;
            }
            if (GUI.Button(new Rect(x + 32f + diffW + 8f, btnY, trainW, footerBtnH), "木桩训练场", t.TabActiveStyle))
            {
                _gm.StartTrainingRun(_selectedCharId);
            }
            if (GUI.Button(new Rect(x + 32f + diffW + trainW + 16f, btnY, w - 64f - diffW - trainW - 16f, footerBtnH), "开始冒险 [J / Enter]", t.PrimaryButtonStyle))
            {
                _gm.StartRun(_selectedCharId);
            }
        }

        private string BuildCharacterRichDescription(CharacterConfigDto current)
        {
            var sb = new StringBuilder();
            sb.AppendLine(current.subtitle);
            sb.AppendLine();

            if (!string.IsNullOrEmpty(current.starterCompanionId))
            {
                var compCfg = ConfigDatabase.GetOrLoadDefault().GetCompanion(current.starterCompanionId);
                string compName = compCfg != null ? compCfg.displayName : current.starterCompanionId;
                sb.AppendLine($"开局自动携行旅伴：<color=#52E65C>{compName}</color>");
            }

            if (current.modifiers != null && current.modifiers.Length > 0)
            {
                var parts = new List<string>(current.modifiers.Length);
                for (int i = 0; i < current.modifiers.Length; i++)
                {
                    var m = current.modifiers[i];
                    string valStr = string.Equals(m.type, "Percent", StringComparison.OrdinalIgnoreCase)
                        ? $"{(m.value >= 0 ? "+" : "")}{m.value * 100f:F0}%"
                        : $"{(m.value >= 0 ? "+" : "")}{m.value:F0}";
                    string col = m.value >= 0 ? "#52E65C" : "#ED4D52";
                    parts.Add($"{m.stat} <color={col}>{valStr}</color>");
                }
                sb.AppendLine("初始属性：" + string.Join("  ·  ", parts));
            }

            if (current.modules != null && current.modules.Length > 0)
            {
                var modNames = new List<string>(current.modules.Length);
                for (int i = 0; i < current.modules.Length; i++)
                {
                    string name = Modules.AbilityModuleRegistry.GetMetadata(current.modules[i].moduleId)?.DisplayName ?? current.modules[i].moduleId;
                    modNames.Add($"<color=#6BEBF5>[{name}]</color>");
                }
                sb.AppendLine("挂载机制：" + string.Join("  ", modNames));
            }

            return sb.ToString().TrimEnd();
        }

        private (string left, string right) BuildCharacterTraitPills(CharacterConfigDto current)
        {
            if (current.disableAutoAttack)
                return ("<color=#ED4D52>✦</color> 自身射击：<color=#ED4D52>关闭</color>", $"<color=#F5AB3D>⚔</color> 战力共享：<color=#52E65C>{current.shareRatio * 100f:F0}%</color>");
            if (current.lockedStats != null && current.lockedStats.Length > 0)
                return ("<color=#F5AB3D>✦</color> 战斗移动：<color=#ED4D52>锁定 0</color>", "<color=#52E65C>♥</color> 全图吸金：<color=#52E65C>开启</color>");
            if (current.modules != null && current.modules.Length > 0)
                return ($"<color=#6BEBF5>◆</color> 行为模块：<color=#6BEBF5>{current.modules.Length}</color>", "<color=#F5AB3D>✦</color> 构筑模式：<color=#52E65C>积木驱动</color>");
            return ("<color=#52E65C>♥</color> 初始定位：<color=#52E65C>全能均衡</color>", "<color=#F5AB3D>✦</color> 流派限制：<color=#52E65C>自由构筑</color>");
        }

        private void DrawSynergyPills(ProceduralUITheme t, float startX, float startY)
        {
            if (_companions == null || _companions.ActiveSynergies.Count == 0)
            {
                return;
            }

            int idx = 0;
            const float pillW = 80f;
            const float pillH = 26f;
            foreach (var kvp in _companions.ActiveSynergies)
            {
                if (idx >= 6) break;
                int col = idx % 3;
                int row = idx / 3;
                float px = startX + col * (pillW + 4f);
                float py = startY + row * (pillH + 4f);

                var st = kvp.Value;
                t.DrawPanel(new Rect(px, py, pillW, pillH), st.ActiveTier > 0 ? t.PillActiveStyle : t.SlotPurpleStyle);
                string label = $"{SynergyCalculator.GetTagDisplayName(kvp.Key)} {st.Count}/{st.NextThreshold}";
                ProceduralUITheme.DrawShadowText(
                    new Rect(px + 2, py + 2, pillW - 4, pillH - 4),
                    label,
                    t.BadgeTextStyle,
                    st.ActiveTier > 0 ? new Color(0.84f, 1f, 0.88f) : new Color(0.84f, 0.88f, 0.96f),
                    Color.black);
                idx++;
            }
        }

        private void DrawResoniaChoiceOverlay(ProceduralUITheme t, float vw, float vh)
        {
            var choices = _gm.PendingResoniaChoices;
            if (choices == null || choices.Count == 0) return;

            Color prev = GUI.color;
            GUI.color = new Color(0.01f, 0.02f, 0.06f, 0.82f);
            GUI.DrawTexture(new Rect(0, 0, vw, vh), Texture2D.whiteTexture);
            GUI.color = prev;

            float w = Mathf.Min(760f, vw - 40f);
            float h = 340f;
            float x = (vw - w) * 0.5f;
            float y = (vh - h) * 0.5f;

            t.DrawPanel(new Rect(x, y, w, h), t.ModalStyle);
            ProceduralUITheme.DrawOutlinedText(
                new Rect(x, y + 18f, w, 30f),
                "波次胜利 · 鸣徽三选一 (ZZZ Resonia)",
                t.TitleStyle,
                ProceduralUITheme.AmberText,
                Color.black,
                1.6f);

            float cardGap = 16f;
            float cardW = (w - 56f - cardGap * 2f) / 3f;
            float cardH = 216f;
            float cardY = y + 66f;

            for (int i = 0; i < choices.Count && i < 3; i++)
            {
                ResoniaCard card = choices[i];
                float cx = x + 28f + i * (cardW + cardGap);
                Rect cr = new Rect(cx, cardY, cardW, cardH);
                t.DrawPanel(cr, t.SlotPurpleStyle);

                Color catCol = ResoniaWallet.GetCategoryColor(card.Category);
                int ownedCat = _player != null && _player.Resonia != null ? _player.Resonia.GetCount(card.Category) : 0;
                string catLabel = $"{ResoniaWallet.GetCategoryTitle(card.Category)} ({ownedCat}/4)";

                t.DrawPanel(new Rect(cx + 12f, cardY + 12f, cardW - 24f, 26f), t.RecessedStyle);
                ProceduralUITheme.DrawShadowText(new Rect(cx + 12f, cardY + 12f, cardW - 24f, 26f), catLabel, t.BadgeTextStyle, catCol, Color.black);
                ProceduralUITheme.DrawOutlinedText(new Rect(cx + 12f, cardY + 48f, cardW - 24f, 44f), card.Title, t.SubTitleStyle, Color.white, Color.black, 1.2f);
                ProceduralUITheme.DrawShadowText(new Rect(cx + 14f, cardY + 98f, cardW - 28f, 68f), card.Description, t.SmallStyle, new Color(0.88f, 0.94f, 1f), Color.black);

                if (GUI.Button(new Rect(cx + 18f, cardY + cardH - 44f, cardW - 36f, 34f), "选择此鸣徽", t.PrimaryButtonStyle))
                {
                    _gm.ChooseResoniaCard(i);
                    break;
                }
            }

            ProceduralUITheme.DrawShadowText(
                new Rect(x, y + h - 38f, w, 24f),
                "同系集齐 4 枚自动激活【核心鸣徽觉醒】",
                t.CenterStyle,
                ProceduralUITheme.CyanText,
                Color.black);
        }
    }
}
