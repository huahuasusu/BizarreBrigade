using System;
using System.Collections.Generic;
using UnityEngine;

namespace BizarreBrigade.Gameplay
{
    /// <summary>
    /// Bizarre Brigade Handheld Arcade Theme:
    /// Deep navy console shell (#171C2E), recessed obsidian text wells (#0B0E18),
    /// purple slot borders (#7B42D6), cyan-white active selection glow (#8BF5EE),
    /// crisp dynamic OS typography, and pixel-sprite icon helpers.
    /// </summary>
    public sealed class ProceduralUITheme
    {
        private static ProceduralUITheme _instance;
        public static ProceduralUITheme Instance
        {
            get
            {
                if (_instance == null) _instance = new ProceduralUITheme();
                _instance.EnsureInitialized();
                return _instance;
            }
        }

        // Core Bizarre Brigade Palette
        public static readonly Color ConsoleShellBg = new Color(0.098f, 0.118f, 0.192f, 0.98f);   // #191E31
        public static readonly Color ConsoleShellBorder = new Color(0.21f, 0.27f, 0.42f, 1.00f); // #36456B
        public static readonly Color RecessedWellBg = new Color(0.043f, 0.055f, 0.094f, 0.98f);  // #0B0E18
        public static readonly Color RecessedWellBorder = new Color(0.14f, 0.17f, 0.27f, 1.00f); // #242B45
        public static readonly Color SubCardBg = new Color(0.125f, 0.153f, 0.247f, 0.97f);       // #20273F
        public static readonly Color SlotPurpleBorder = new Color(0.49f, 0.26f, 0.85f, 1.00f);   // #7D42D9
        public static readonly Color SlotSelectedBorder = new Color(0.55f, 0.96f, 0.93f, 1.00f); // #8CF5ED
        public static readonly Color AmberText = new Color(0.96f, 0.67f, 0.24f, 1.00f);          // #F5AB3D
        public static readonly Color GreenText = new Color(0.32f, 0.90f, 0.36f, 1.00f);          // #52E65C
        public static readonly Color RedText = new Color(0.93f, 0.30f, 0.32f, 1.00f);            // #ED4D52
        public static readonly Color CyanText = new Color(0.42f, 0.92f, 0.96f, 1.00f);           // #6BEBF5

        public Font UIFont { get; private set; }

        public GUIStyle PanelStyle { get; private set; }
        public GUIStyle ModalStyle { get; private set; }
        public GUIStyle BlackMarketStyle { get; private set; }
        public GUIStyle SubCardStyle { get; private set; }
        public GUIStyle RecessedStyle { get; private set; }
        public GUIStyle SelectedCardStyle { get; private set; }
        public GUIStyle SlotPurpleStyle { get; private set; }

        public GUIStyle PillDarkStyle { get; private set; }
        public GUIStyle PillActiveStyle { get; private set; }
        public GUIStyle PillGoldStyle { get; private set; }
        public GUIStyle PillPurpleStyle { get; private set; }
        public GUIStyle ScoreCapsuleStyle { get; private set; }

        public GUIStyle ButtonStyle { get; private set; }
        public GUIStyle PrimaryButtonStyle { get; private set; }
        public GUIStyle AccentButtonStyle { get; private set; }
        public GUIStyle TabNormalStyle { get; private set; }
        public GUIStyle TabActiveStyle { get; private set; }

        public GUIStyle TitleStyle { get; private set; }
        public GUIStyle SubTitleStyle { get; private set; }
        public GUIStyle WaveTimerStyle { get; private set; }
        public GUIStyle NumericLargeStyle { get; private set; }
        public GUIStyle NumericRightStyle { get; private set; }
        public GUIStyle NumericCenterStyle { get; private set; }
        public GUIStyle LabelStyle { get; private set; }
        public GUIStyle SmallStyle { get; private set; }
        public GUIStyle MutedSmallStyle { get; private set; }
        public GUIStyle CenterStyle { get; private set; }
        public GUIStyle BadgeTextStyle { get; private set; }

        private Texture2D _whiteTex;
        private Texture2D _voidCrystalTex;
        private Texture2D _barTrackTex;
        private Texture2D _barFillTex;
        private Texture2D _screwTex;
        private Texture2D _circleRingTex;
        private Texture2D _circleBgTex;
        private Texture2D _hpCapsuleTrackTex;
        private Texture2D _hpCapsuleFillTex;
        private GUIStyle _hpCapsuleTrackStyle;
        private readonly Dictionary<Color32, GUIStyle> _roundedBadgeStyleCache = new Dictionary<Color32, GUIStyle>();
        private readonly List<Texture2D> _ownedTextures = new List<Texture2D>();
        private bool _initialized;

        private void EnsureInitialized()
        {
            if (_initialized && _whiteTex != null && PanelStyle != null) return;
            _initialized = true;

            _whiteTex = Texture2D.whiteTexture;
            LoadDynamicFont();
            BuildStyles();
            BuildCustomIcons();
        }

        private void LoadDynamicFont()
        {
            try
            {
                string[] preferred =
                {
                    "Microsoft YaHei UI",
                    "Microsoft YaHei",
                    "PingFang SC",
                    "Noto Sans CJK SC",
                    "SimHei",
                    "Segoe UI"
                };
                UIFont = Font.CreateDynamicFontFromOSFont(preferred, 18);
            }
            catch
            {
                UIFont = null;
            }
        }

        private void BuildStyles()
        {
            const int rPanel = 10;
            const int rCard = 8;
            const int rPill = 7;

            Texture2D panelTex = MakeRounded9Slice(32, 32, rPanel, 2f,
                ConsoleShellBg,
                new Color(0.082f, 0.098f, 0.160f, 0.98f),
                ConsoleShellBorder,
                new Color(1f, 1f, 1f, 0.08f));

            Texture2D modalTex = MakeRounded9Slice(36, 36, 12, 2.5f,
                ConsoleShellBg,
                new Color(0.086f, 0.105f, 0.172f, 0.99f),
                new Color(0.28f, 0.36f, 0.56f, 1f),
                new Color(1f, 1f, 1f, 0.10f));

            Texture2D blackMarketTex = MakeRounded9Slice(36, 36, 12, 2.5f,
                new Color(0.16f, 0.09f, 0.24f, 0.99f),
                new Color(0.10f, 0.05f, 0.16f, 0.99f),
                new Color(0.72f, 0.34f, 0.96f, 1f),
                new Color(1f, 0.75f, 1f, 0.14f));

            Texture2D subCardTex = MakeRounded9Slice(28, 28, rCard, 1.5f,
                SubCardBg,
                new Color(0.105f, 0.128f, 0.210f, 0.98f),
                new Color(0.23f, 0.29f, 0.44f, 0.95f),
                new Color(1f, 1f, 1f, 0.05f));

            Texture2D recessedTex = MakeRounded9Slice(28, 28, rCard, 1.5f,
                RecessedWellBg,
                RecessedWellBg,
                RecessedWellBorder,
                Color.clear);

            Texture2D slotPurpleTex = MakeRounded9Slice(28, 28, rCard, 2.2f,
                new Color(0.14f, 0.16f, 0.26f, 0.98f),
                new Color(0.11f, 0.13f, 0.21f, 0.98f),
                SlotPurpleBorder,
                new Color(1f, 1f, 1f, 0.05f));

            Texture2D selectedCardTex = MakeRounded9Slice(28, 28, rCard, 2.8f,
                new Color(0.18f, 0.24f, 0.36f, 1.00f),
                new Color(0.13f, 0.18f, 0.28f, 1.00f),
                SlotSelectedBorder,
                new Color(0.75f, 1f, 0.98f, 0.22f));

            Texture2D pillDarkTex = MakeRounded9Slice(24, 22, rPill, 1.5f,
                new Color(0.08f, 0.10f, 0.17f, 0.98f),
                new Color(0.06f, 0.08f, 0.14f, 0.98f),
                new Color(0.20f, 0.25f, 0.38f, 0.95f),
                Color.clear);

            Texture2D pillActiveTex = MakeRounded9Slice(24, 22, rPill, 1.5f,
                new Color(0.12f, 0.36f, 0.22f, 0.98f),
                new Color(0.09f, 0.26f, 0.16f, 0.98f),
                GreenText,
                new Color(1f, 1f, 1f, 0.12f));

            Texture2D pillGoldTex = MakeRounded9Slice(24, 22, rPill, 1.5f,
                new Color(0.34f, 0.24f, 0.08f, 0.98f),
                new Color(0.24f, 0.16f, 0.05f, 0.98f),
                AmberText,
                new Color(1f, 1f, 1f, 0.12f));

            Texture2D pillPurpleTex = MakeRounded9Slice(24, 22, rPill, 1.5f,
                new Color(0.21f, 0.14f, 0.38f, 0.98f),
                new Color(0.15f, 0.10f, 0.28f, 0.98f),
                SlotPurpleBorder,
                new Color(1f, 1f, 1f, 0.10f));

            _barTrackTex = MakeRounded9Slice(28, 24, 7, 1.5f,
                RecessedWellBg,
                new Color(0.07f, 0.08f, 0.13f, 0.98f),
                new Color(0.24f, 0.29f, 0.42f, 1f),
                Color.clear);

            _barFillTex = MakeGlossyBarTexture(24, 24, 5);

            PanelStyle = MakeBoxStyle(panelTex, new RectOffset(rPanel, rPanel, rPanel, rPanel));
            ModalStyle = MakeBoxStyle(modalTex, new RectOffset(12, 12, 12, 12));
            BlackMarketStyle = MakeBoxStyle(blackMarketTex, new RectOffset(12, 12, 12, 12));
            SubCardStyle = MakeBoxStyle(subCardTex, new RectOffset(rCard, rCard, rCard, rCard));
            RecessedStyle = MakeBoxStyle(recessedTex, new RectOffset(rCard, rCard, rCard, rCard));
            SelectedCardStyle = MakeBoxStyle(selectedCardTex, new RectOffset(rCard, rCard, rCard, rCard));
            SlotPurpleStyle = MakeBoxStyle(slotPurpleTex, new RectOffset(rCard, rCard, rCard, rCard));

            PillDarkStyle = MakeBoxStyle(pillDarkTex, new RectOffset(rPill, rPill, rPill, rPill));
            PillActiveStyle = MakeBoxStyle(pillActiveTex, new RectOffset(rPill, rPill, rPill, rPill));
            PillGoldStyle = MakeBoxStyle(pillGoldTex, new RectOffset(rPill, rPill, rPill, rPill));
            PillPurpleStyle = MakeBoxStyle(pillPurpleTex, new RectOffset(rPill, rPill, rPill, rPill));

            Texture2D scoreCapsuleTex = MakeRounded9Slice(32, 28, 13, 2.2f,
                new Color(0.16f, 0.11f, 0.30f, 0.94f),
                new Color(0.11f, 0.08f, 0.22f, 0.96f),
                SlotPurpleBorder,
                new Color(1f, 1f, 1f, 0.08f));
            ScoreCapsuleStyle = MakeBoxStyle(scoreCapsuleTex, new RectOffset(13, 13, 13, 13));

            _hpCapsuleTrackTex = MakeRounded9Slice(32, 28, 13, 2.2f,
                new Color(0.22f, 0.08f, 0.14f, 0.96f),
                new Color(0.14f, 0.05f, 0.10f, 0.98f),
                SlotPurpleBorder,
                Color.clear);
            _hpCapsuleTrackStyle = MakeBoxStyle(_hpCapsuleTrackTex, new RectOffset(13, 13, 13, 13));
            _hpCapsuleFillTex = MakeGlossyBarTexture(28, 28, 10);

            ButtonStyle = MakeButtonStyle(
                new Color(0.14f, 0.17f, 0.27f, 0.98f), new Color(0.10f, 0.12f, 0.20f, 0.98f), new Color(0.28f, 0.34f, 0.50f, 1f),
                new Color(0.19f, 0.24f, 0.36f, 1.00f), new Color(0.13f, 0.17f, 0.27f, 1.00f), SlotSelectedBorder,
                new Color(0.09f, 0.12f, 0.19f, 1.00f), new Color(0.07f, 0.09f, 0.15f, 1.00f), CyanText,
                14);

            PrimaryButtonStyle = MakeButtonStyle(
                new Color(0.17f, 0.23f, 0.36f, 0.98f), new Color(0.12f, 0.17f, 0.28f, 0.98f), new Color(0.34f, 0.44f, 0.65f, 1f),
                new Color(0.20f, 0.34f, 0.46f, 1.00f), new Color(0.14f, 0.24f, 0.36f, 1.00f), SlotSelectedBorder,
                new Color(0.12f, 0.20f, 0.30f, 1.00f), new Color(0.09f, 0.15f, 0.24f, 1.00f), GreenText,
                15, FontStyle.Bold);

            AccentButtonStyle = MakeButtonStyle(
                new Color(0.78f, 0.48f, 0.14f, 0.98f), new Color(0.58f, 0.34f, 0.08f, 0.98f), AmberText,
                new Color(0.90f, 0.60f, 0.18f, 1.00f), new Color(0.68f, 0.42f, 0.12f, 1.00f), Color.white,
                new Color(0.50f, 0.28f, 0.06f, 1.00f), new Color(0.40f, 0.22f, 0.05f, 1.00f), AmberText,
                15, FontStyle.Bold);

            TabNormalStyle = MakeButtonStyle(
                new Color(0.08f, 0.10f, 0.17f, 0.98f), new Color(0.06f, 0.08f, 0.14f, 0.98f), new Color(0.22f, 0.27f, 0.40f, 1f),
                new Color(0.14f, 0.18f, 0.29f, 0.98f), new Color(0.10f, 0.13f, 0.22f, 0.98f), SlotSelectedBorder,
                new Color(0.07f, 0.09f, 0.15f, 1.00f), new Color(0.05f, 0.07f, 0.12f, 1.00f), CyanText,
                14, FontStyle.Bold);

            TabActiveStyle = MakeButtonStyle(
                new Color(0.20f, 0.28f, 0.44f, 1.00f), new Color(0.14f, 0.20f, 0.34f, 1.00f), SlotSelectedBorder,
                new Color(0.24f, 0.34f, 0.52f, 1.00f), new Color(0.16f, 0.24f, 0.40f, 1.00f), Color.white,
                new Color(0.16f, 0.22f, 0.36f, 1.00f), new Color(0.12f, 0.17f, 0.28f, 1.00f), SlotSelectedBorder,
                14, FontStyle.Bold);

            TitleStyle = MakeTextStyle(19, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.92f, 0.95f, 1f));
            SubTitleStyle = MakeTextStyle(17, FontStyle.Bold, TextAnchor.MiddleLeft, AmberText);
            WaveTimerStyle = MakeTextStyle(26, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.98f, 0.95f, 0.80f));
            NumericLargeStyle = MakeTextStyle(18, FontStyle.Bold, TextAnchor.MiddleRight, AmberText);
            NumericRightStyle = MakeTextStyle(15, FontStyle.Bold, TextAnchor.MiddleRight, Color.white);
            NumericCenterStyle = MakeTextStyle(15, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            LabelStyle = MakeTextStyle(14, FontStyle.Bold, TextAnchor.UpperLeft, new Color(0.92f, 0.95f, 0.99f), wordWrap: true);
            SmallStyle = MakeTextStyle(13, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.86f, 0.90f, 0.97f), wordWrap: true);
            MutedSmallStyle = MakeTextStyle(12, FontStyle.Normal, TextAnchor.MiddleLeft, new Color(0.64f, 0.72f, 0.85f), wordWrap: true);
            CenterStyle = MakeTextStyle(14, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.90f, 0.94f, 0.99f), wordWrap: true);
            BadgeTextStyle = MakeTextStyle(12, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
        }

        private void BuildCustomIcons()
        {
            string[] pattern =
            {
                "......PPPP......",
                ".....PWWWWP.....",
                "....PWWLLWWP....",
                "...PWWLLLLWWP...",
                "..PWWLLCCLLWWP..",
                ".PWWLLCCCCLLWWP.",
                ".PWWLLCCCCLLWWP.",
                "..PWWLLCCLLWWP..",
                "...PWWLLLLWWP...",
                "....PWWLLWWP....",
                ".....PWWWWP.....",
                "......PPPP......"
            };
            int h = pattern.Length;
            int w = pattern[0].Length;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                hideFlags = HideFlags.HideAndDontSave
            };
            for (int y = 0; y < h; y++)
            {
                string row = pattern[h - 1 - y];
                for (int x = 0; x < w; x++)
                {
                    Color col = row[x] switch
                    {
                        'P' => new Color(0.45f, 0.16f, 0.72f),
                        'W' => new Color(0.82f, 0.56f, 1.00f),
                        'L' => new Color(0.62f, 0.28f, 0.96f),
                        'C' => new Color(0.96f, 0.88f, 1.00f),
                        _ => Color.clear
                    };
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            _voidCrystalTex = tex;
            _ownedTextures.Add(tex);

            // Recessed console screw hole texture
            var screw = new Texture2D(16, 16, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            Vector2 c = new Vector2(7.5f, 7.5f);
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), c);
                    if (d > 6.5f) screw.SetPixel(x, y, Color.clear);
                    else if (d > 5.0f) screw.SetPixel(x, y, new Color(0.18f, 0.22f, 0.34f, 0.95f));
                    else screw.SetPixel(x, y, new Color(0.05f, 0.06f, 0.11f, 0.98f));
                }
            }
            screw.Apply();
            _screwTex = screw;
            _ownedTextures.Add(screw);

            // Circular purple-bordered avatar frame & dark navy fill (64x64 smooth AA)
            const int cs = 64;
            _circleBgTex = new Texture2D(cs, cs, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            _circleRingTex = new Texture2D(cs, cs, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            float cc = (cs - 1) * 0.5f;
            float outerR = cs * 0.47f;
            float innerR = outerR - 3.2f;
            for (int y = 0; y < cs; y++)
            {
                for (int x = 0; x < cs; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(cc, cc));
                    float bgA = Mathf.Clamp01(innerR + 0.8f - d);
                    _circleBgTex.SetPixel(x, y, new Color(0.11f, 0.14f, 0.23f, 0.96f * bgA));

                    float ringOuter = Mathf.Clamp01(outerR + 0.8f - d);
                    float ringInner = Mathf.Clamp01(d - (innerR - 0.6f));
                    float ringA = Mathf.Min(ringOuter, ringInner);
                    _circleRingTex.SetPixel(x, y, new Color(SlotPurpleBorder.r, SlotPurpleBorder.g, SlotPurpleBorder.b, ringA));
                }
            }
            _circleBgTex.Apply();
            _circleRingTex.Apply();
            _ownedTextures.Add(_circleBgTex);
            _ownedTextures.Add(_circleRingTex);
        }

        public Texture2D GetCurrencyIconTexture(string currencyId)
        {
            EnsureInitialized();
            if (string.Equals(currencyId, "gold", StringComparison.OrdinalIgnoreCase))
                return RuntimeSpriteFactory.GetPixelSprite(PixelSpriteKind.Coin)?.texture;
            if (string.Equals(currencyId, "diamond", StringComparison.OrdinalIgnoreCase))
                return RuntimeSpriteFactory.GetPixelSprite(PixelSpriteKind.Diamond)?.texture;
            if (string.Equals(currencyId, "current_hp", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(currencyId, "max_hp", StringComparison.OrdinalIgnoreCase))
                return RuntimeSpriteFactory.GetPixelSprite(PixelSpriteKind.Heart)?.texture;
            return _voidCrystalTex;
        }

        public static PixelSpriteKind ParseCharacterSpriteKind(string spriteKind)
        {
            if (!string.IsNullOrEmpty(spriteKind) &&
                Enum.TryParse<PixelSpriteKind>(spriteKind, true, out var parsed))
            {
                return parsed;
            }
            return PixelSpriteKind.Hero;
        }

        public void DrawPanel(Rect rect, GUIStyle style)
        {
            EnsureInitialized();
            GUI.Box(rect, GUIContent.none, style);
        }

        public void DrawConsoleHeader(Rect modalRect, string title)
        {
            EnsureInitialized();
            float screwSize = 12f;
            if (_screwTex != null)
            {
                GUI.DrawTexture(new Rect(modalRect.x + 26f, modalRect.y + 20f, screwSize, screwSize), _screwTex);
                GUI.DrawTexture(new Rect(modalRect.xMax - 38f, modalRect.y + 20f, screwSize, screwSize), _screwTex);
            }

            float barW = Mathf.Min(360f, modalRect.width - 120f);
            Rect bar = new Rect(modalRect.x + (modalRect.width - barW) * 0.5f, modalRect.y + 13f, barW, 28f);
            GUI.Box(bar, GUIContent.none, PillDarkStyle);
            DrawShadowText(bar, title, TitleStyle, new Color(0.84f, 0.88f, 0.96f), Color.black, 1f, 1.2f);
        }

        public void DrawRoundedBadge(Rect rect, Color fillColor, Color borderColor, float radius = 7f)
        {
            EnsureInitialized();
            Color32 key = new Color32(
                (byte)Mathf.RoundToInt(fillColor.r * 255f),
                (byte)Mathf.RoundToInt(fillColor.g * 255f),
                (byte)Mathf.RoundToInt(fillColor.b * 255f),
                (byte)Mathf.RoundToInt((borderColor.r * 0.34f + borderColor.g * 0.33f + borderColor.b * 0.33f) * 255f));
            if (!_roundedBadgeStyleCache.TryGetValue(key, out GUIStyle style) || style.normal.background == null)
            {
                int rad = Mathf.Clamp(Mathf.RoundToInt(radius), 4, 10);
                Texture2D tex = MakeRounded9Slice(24, 24, rad, 1.6f, fillColor, fillColor * 0.9f, borderColor, new Color(1f, 1f, 1f, 0.12f));
                style = new GUIStyle
                {
                    normal = { background = tex },
                    border = new RectOffset(7, 7, 7, 7)
                };
                _roundedBadgeStyleCache[key] = style;
            }

            GUI.Box(rect, GUIContent.none, style);
        }

        public void DrawCircularAvatar(Rect rect, Texture portraitTex)
        {
            EnsureInitialized();
            if (_circleBgTex != null) GUI.DrawTexture(rect, _circleBgTex);
            if (portraitTex != null)
            {
                float pad = rect.width * 0.14f;
                GUI.DrawTexture(new Rect(rect.x + pad, rect.y + pad, rect.width - pad * 2f, rect.height - pad * 2f), portraitTex, ScaleMode.ScaleToFit, true);
            }
            if (_circleRingTex != null) GUI.DrawTexture(rect, _circleRingTex);
        }

        public void DrawCapsuleHPBar(Rect rect, float ratio, string text, bool lowHp = false)
        {
            EnsureInitialized();
            ratio = Mathf.Clamp01(ratio);

            GUI.Box(rect, GUIContent.none, _hpCapsuleTrackStyle);

            if (ratio > 0.005f)
            {
                float innerW = Mathf.Max(14f, (rect.width - 6f) * ratio);
                Rect fillRect = new Rect(rect.x + 3f, rect.y + 3f, innerW, rect.height - 6f);
                Color prev = GUI.color;
                Color tint = lowHp ? new Color(0.98f, 0.24f, 0.30f, 1f) : new Color(0.92f, 0.24f, 0.36f, 1f);
                if (lowHp)
                {
                    float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 8f);
                    tint = new Color(tint.r * pulse, tint.g * pulse, tint.b * pulse, 1f);
                }
                GUI.color = tint;
                GUI.DrawTexture(fillRect, _hpCapsuleFillTex, ScaleMode.StretchToFill, true);
                GUI.color = prev;
            }

            if (!string.IsNullOrEmpty(text))
            {
                DrawOutlinedText(rect, text, NumericCenterStyle, Color.white, Color.black, 1.5f);
            }
        }

        public void DrawFramedSpriteBadge(Rect rect, Texture tex, Color accentColor, Color bgColor = default)
        {
            EnsureInitialized();
            if (bgColor.a <= 0.01f) bgColor = SubCardBg;
            DrawRoundedBadge(rect, bgColor, accentColor, 8f);
            if (tex != null)
            {
                float pad = Mathf.Clamp(rect.width * 0.12f, 3f, 8f);
                Rect inner = new Rect(rect.x + pad, rect.y + pad, rect.width - pad * 2f, rect.height - pad * 2f);
                GUI.DrawTexture(inner, tex, ScaleMode.ScaleToFit, true);
            }
        }

        public void DrawProgressBar(
            Rect rect,
            float ratio,
            Color fillTint,
            Color borderTint,
            string overlayText,
            GUIStyle textStyle,
            bool showHighlightPulse = false)
        {
            EnsureInitialized();
            ratio = Mathf.Clamp01(ratio);

            Color prev = GUI.color;
            GUI.color = borderTint;
            GUI.DrawTextureWithTexCoords(rect, _barTrackTex, new Rect(0, 0, 1, 1));
            GUI.color = prev;

            if (ratio > 0.005f)
            {
                float innerW = Mathf.Max(8f, (rect.width - 4f) * ratio);
                Rect fillRect = new Rect(rect.x + 2f, rect.y + 2f, innerW, rect.height - 4f);
                Color tint = fillTint;
                if (showHighlightPulse)
                {
                    float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 8f);
                    tint = new Color(fillTint.r * pulse, fillTint.g * pulse, fillTint.b * pulse, fillTint.a);
                }
                GUI.color = tint;
                GUI.DrawTexture(fillRect, _barFillTex, ScaleMode.StretchToFill, true);
                GUI.color = prev;
            }

            if (!string.IsNullOrEmpty(overlayText))
            {
                DrawOutlinedText(rect, overlayText, textStyle ?? NumericCenterStyle, Color.white, new Color(0.02f, 0.03f, 0.06f, 0.98f), 1.4f);
            }
        }

        public static void DrawOutlinedText(Rect rect, string text, GUIStyle style, Color textColor, Color outlineColor, float offset = 1.4f)
        {
            if (string.IsNullOrEmpty(text) || style == null) return;
            Color prevColor = GUI.color;
            Color prevText = style.normal.textColor;

            style.normal.textColor = outlineColor;
            GUI.Label(new Rect(rect.x - offset, rect.y, rect.width, rect.height), text, style);
            GUI.Label(new Rect(rect.x + offset, rect.y, rect.width, rect.height), text, style);
            GUI.Label(new Rect(rect.x, rect.y - offset, rect.width, rect.height), text, style);
            GUI.Label(new Rect(rect.x, rect.y + offset, rect.width, rect.height), text, style);

            style.normal.textColor = textColor;
            GUI.Label(rect, text, style);

            style.normal.textColor = prevText;
            GUI.color = prevColor;
        }

        public static void DrawShadowText(Rect rect, string text, GUIStyle style, Color textColor, Color shadowColor, float offsetX = 1.2f, float offsetY = 1.4f)
        {
            if (string.IsNullOrEmpty(text) || style == null) return;
            Color prevText = style.normal.textColor;

            string shadowStr = text.IndexOf('<') >= 0 ? StripColorTags(text) : text;
            style.normal.textColor = shadowColor;
            GUI.Label(new Rect(rect.x + offsetX, rect.y + offsetY, rect.width, rect.height), shadowStr, style);

            style.normal.textColor = textColor;
            GUI.Label(rect, text, style);

            style.normal.textColor = prevText;
        }

        private static string StripColorTags(string s)
        {
            return System.Text.RegularExpressions.Regex.Replace(s, "</?color[^>]*>", string.Empty);
        }

        public void DrawHorizontalDivider(Rect rect, Color color)
        {
            EnsureInitialized();
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, _whiteTex);
            GUI.color = prev;
        }

        private GUIStyle MakeBoxStyle(Texture2D bg, RectOffset border)
        {
            return new GUIStyle
            {
                normal = { background = bg },
                border = border,
                margin = new RectOffset(0, 0, 0, 0),
                padding = new RectOffset(0, 0, 0, 0)
            };
        }

        private GUIStyle MakeTextStyle(int size, FontStyle fontStyle, TextAnchor align, Color color, bool wordWrap = false)
        {
            var s = new GUIStyle
            {
                font = UIFont,
                fontSize = size,
                fontStyle = fontStyle,
                alignment = align,
                wordWrap = wordWrap,
                richText = true
            };
            s.normal.textColor = color;
            return s;
        }

        private GUIStyle MakeButtonStyle(
            Color nTop, Color nBot, Color nBorder,
            Color hTop, Color hBot, Color hBorder,
            Color aTop, Color aBot, Color aBorder,
            int fontSize, FontStyle fontStyle = FontStyle.Bold)
        {
            const int r = 8;
            Texture2D normalTex = MakeRounded9Slice(28, 28, r, 1.8f, nTop, nBot, nBorder, new Color(1f, 1f, 1f, 0.12f));
            Texture2D hoverTex = MakeRounded9Slice(28, 28, r, 2.2f, hTop, hBot, hBorder, new Color(1f, 1f, 1f, 0.22f));
            Texture2D activeTex = MakeRounded9Slice(28, 28, r, 2.0f, aTop, aBot, aBorder, new Color(0f, 0f, 0f, 0.15f));

            var s = new GUIStyle
            {
                font = UIFont,
                fontSize = fontSize,
                fontStyle = fontStyle,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                border = new RectOffset(r, r, r, r),
                padding = new RectOffset(8, 8, 4, 4),
                contentOffset = Vector2.zero
            };
            s.normal.background = normalTex;
            s.normal.textColor = new Color(0.92f, 0.95f, 1f);
            s.hover.background = hoverTex;
            s.hover.textColor = Color.white;
            s.active.background = activeTex;
            s.active.textColor = new Color(0.86f, 0.94f, 1f);
            return s;
        }

        private Texture2D MakeRounded9Slice(
            int w, int h, int radius, float borderWidth,
            Color topFill, Color bottomFill, Color borderColor, Color topHighlight)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            float half = radius;
            for (int y = 0; y < h; y++)
            {
                float ty = 1f - (float)y / Mathf.Max(1, h - 1);
                Color grad = Color.Lerp(topFill, bottomFill, ty);
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - w * 0.5f) - (w * 0.5f - half));
                    float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - h * 0.5f) - (h * 0.5f - half));
                    float distFromCenterCorner = Mathf.Sqrt(dx * dx + dy * dy);
                    float signedDist = distFromCenterCorner - half;

                    if (signedDist > 0.75f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float aa = Mathf.Clamp01(0.75f - signedDist);
                    Color pixel;
                    if (signedDist >= -borderWidth)
                    {
                        pixel = borderColor;
                    }
                    else
                    {
                        pixel = grad;
                        if (y >= h - 3 && topHighlight.a > 0f)
                        {
                            pixel = Color.Lerp(pixel, new Color(topHighlight.r, topHighlight.g, topHighlight.b, pixel.a), topHighlight.a);
                        }
                    }

                    pixel.a *= aa;
                    tex.SetPixel(x, y, pixel);
                }
            }

            tex.Apply();
            _ownedTextures.Add(tex);
            return tex;
        }

        private Texture2D MakeGlossyBarTexture(int w, int h, int radius)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / Mathf.Max(1, h - 1);
                float shade = ny > 0.62f
                    ? Mathf.Lerp(1.00f, 1.15f, (ny - 0.62f) / 0.38f)
                    : Mathf.Lerp(0.78f, 1.00f, ny / 0.62f);

                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - w * 0.5f) - (w * 0.5f - radius));
                    float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - h * 0.5f) - (h * 0.5f - radius));
                    float signedDist = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    float aa = Mathf.Clamp01(0.7f - signedDist);
                    tex.SetPixel(x, y, new Color(Mathf.Min(1f, shade), Mathf.Min(1f, shade), Mathf.Min(1f, shade), aa));
                }
            }

            tex.Apply();
            _ownedTextures.Add(tex);
            return tex;
        }
    }
}
